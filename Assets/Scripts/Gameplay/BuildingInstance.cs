using System;
using System.Collections;
using UnityEngine;
using SunnySettlers.Audio;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Live building instance handling blueprint, material delivery, multi-stage construction,
    /// production output queues, barracks soldier training, and ambient toy animations.
    /// </summary>
    public class BuildingInstance : MonoBehaviour
    {
        public BuildingType Type { get; private set; }
        public Faction Owner { get; private set; }
        public BuildingState State { get; private set; }
        public BuildingSpec Spec { get; private set; }

        public int RequiredWood { get; private set; }
        public int RequiredStone { get; private set; }
        public int DeliveredWood { get; private set; }
        public int DeliveredStone { get; private set; }
        public int InTransitWood { get; private set; }
        public int InTransitStone { get; private set; }

        public float BuildProgress { get; private set; }
        public float CurrentHp { get; private set; }
        public float MaxHp { get; private set; }
        public bool IsDestroyed { get; private set; }
        public Vector2Int ZoneCoord { get; set; }

        // Production output queue waiting for Carrier pickup
        public ResourceType OutputType { get; private set; }
        public int OutputAvailable { get; private set; }
        public int OutputReservedForPickup { get; private set; }

        // Barracks soldier training progress
        public float TrainTimer { get; private set; }
        public bool IsTrainingSoldier { get; private set; }

        // Attached worker / assault tracking
        public bool HasAssignedProducer { get; set; }
        public AssaultOperation ActiveAssault { get; set; }
        public BuildingAlertKind AlertKind { get; private set; } = BuildingAlertKind.None;
        public bool HasResourceAlert => AlertKind != BuildingAlertKind.None;
        public string ResourceAlertReason { get; private set; } = "";
        public int NetworkId { get; set; }
        public bool IsNetworkReplica { get; set; }

        private BuildingVisualRefs _visuals;
        private int _lastStageIndex = -1;
        private float _animPhase;
        private float _towerDefenseCooldown;
        private GameObject _hpBarRoot;
        private Transform _hpBarFill;
        private GameObject _alertBadgeRoot;
        private GameObject _waitBadgeRoot;
        private float _alertBaseY;
        private Camera _mainCam;
        private bool _isFogVisible = true;

        public bool NeedsWoodDelivery =>
            (State == BuildingState.Blueprint || State == BuildingState.UnderConstruction)
            && (DeliveredWood + InTransitWood < RequiredWood);

        public bool NeedsStoneDelivery =>
            (State == BuildingState.Blueprint || State == BuildingState.UnderConstruction)
            && (DeliveredStone + InTransitStone < RequiredStone);

        public bool HasAllMaterialsDelivered =>
            DeliveredWood >= RequiredWood && DeliveredStone >= RequiredStone;

        public bool CanBeWorkedByBuilder =>
            (State == BuildingState.Blueprint || State == BuildingState.UnderConstruction)
            && (HasAllMaterialsDelivered || DeliveredWood > 0 || DeliveredStone > 0 || (RequiredWood == 0 && RequiredStone == 0));

        public bool HasPickupReady =>
            State == BuildingState.Complete && OutputAvailable > OutputReservedForPickup;

        public void Initialize(BuildingType type, Faction owner, BuildingState initialState, Vector3 pos)
        {
            Type = type;
            Owner = owner;
            State = initialState;
            Spec = GameConfig.GetSpec(type);

            transform.position = pos;
            RequiredWood = Spec.WoodCost;
            RequiredStone = Spec.StoneCost;
            MaxHp = initialState == BuildingState.Complete ? Spec.MaxHp : GameConfig.UnfinishedTowerDemolitionHp;
            CurrentHp = MaxHp;

            if (type == BuildingType.Woodcutter) OutputType = ResourceType.Wood;
            else if (type == BuildingType.StoneQuarry) OutputType = ResourceType.Stone;
            else if (type == BuildingType.HunterLodge || type == BuildingType.Farm || type == BuildingType.FishermanHut) OutputType = ResourceType.Food;

            var col = gameObject.AddComponent<BoxCollider>();
            float r = Spec.FootprintRadius;
            col.size = new Vector3(r * 1.4f, 2.4f, r * 1.4f);
            col.center = new Vector3(0f, 1.2f, 0f);

            _visuals = ToyBuildingFactory.Build(type, owner, transform);

            if (initialState == BuildingState.Complete)
            {
                DeliveredWood = RequiredWood;
                DeliveredStone = RequiredStone;
                BuildProgress = 1f;
            }

            RefreshStageVisuals(false);
        }

        public void ReserveIncomingMaterial(ResourceType res)
        {
            if (res == ResourceType.Wood) InTransitWood++;
            else if (res == ResourceType.Stone) InTransitStone++;
        }

        public void CancelIncomingMaterial(ResourceType res)
        {
            if (res == ResourceType.Wood) InTransitWood = Mathf.Max(0, InTransitWood - 1);
            else if (res == ResourceType.Stone) InTransitStone = Mathf.Max(0, InTransitStone - 1);
        }

        public void DeliverMaterial(ResourceType res)
        {
            if (res == ResourceType.Wood)
            {
                InTransitWood = Mathf.Max(0, InTransitWood - 1);
                DeliveredWood = Mathf.Min(RequiredWood, DeliveredWood + 1);
            }
            else if (res == ResourceType.Stone)
            {
                InTransitStone = Mathf.Max(0, InTransitStone - 1);
                DeliveredStone = Mathf.Min(RequiredStone, DeliveredStone + 1);
            }

            if (State == BuildingState.Blueprint)
            {
                State = BuildingState.UnderConstruction;
                RefreshStageVisuals(true);
            }
        }

        public void BeginBuildFromAssault()
        {
            if (State != BuildingState.AssaultContested) return;
            State = BuildingState.Blueprint;
            MaxHp = GameConfig.UnfinishedTowerDemolitionHp;
            CurrentHp = MaxHp;
            RefreshStageVisuals(true);
            FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 1.0f, Palette.ValidMint, 14, 3.8f, 0.18f);
        }

        public void MarkUnderDemolition()
        {
            if (IsDestroyed || State == BuildingState.Complete) return;
            State = BuildingState.UnderDemolition;
            MaxHp = GameConfig.UnfinishedTowerDemolitionHp;
            CurrentHp = MaxHp;
            UpdateHpBarVisual();
        }

        public void TakeSiegeDamage(float dmg, Vector3 fromPos, out bool justDestroyed)
        {
            justDestroyed = false;
            if (IsDestroyed) return;

            CurrentHp = Mathf.Max(0f, CurrentHp - dmg);
            UpdateHpBarVisual();

            Color burstColor = Type == BuildingType.TownHall || Type == BuildingType.DefenseTower ? Palette.StoneLight : Palette.TimberLight;
            FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 1.3f, burstColor, 7, 3.0f, 0.15f);

            if (CurrentHp <= 0f)
            {
                justDestroyed = true;
                ToyAudioManager.Instance?.PlayBuildingCollapse(transform.position);
                FloatingFeedback.SpawnText(transform.position + Vector3.up * 2.5f, $"{Spec.DisplayName} Destroyed!", Palette.AlertCoral, 1.1f);
                DestroyBuilding(true);
            }
        }

        private void UpdateHpBarVisual()
        {
            if (_hpBarRoot == null)
            {
                _hpBarRoot = new GameObject("SiegeHpBar");
                _hpBarRoot.transform.SetParent(transform, false);
                _hpBarRoot.transform.localPosition = new Vector3(0f, Type == BuildingType.TownHall ? 6.8f : (Type == BuildingType.DefenseTower ? 6.2f : 3.6f), 0f);

                ToyBuildingFactory.AddPart(_hpBarRoot.transform, PrimitiveType.Cube, "Bg", Vector3.zero, new Vector3(2.2f, 0.24f, 0.10f), Vector3.zero, Palette.GetUnlit("HpBg", Palette.ShadowSlate));
                _hpBarFill = ToyBuildingFactory.AddPart(_hpBarRoot.transform, PrimitiveType.Cube, "Fill", new Vector3(0f, 0f, -0.02f), new Vector3(2.08f, 0.16f, 0.10f), Vector3.zero, Palette.GetUnlit("HpFill", Palette.GetFactionColor(Owner))).transform;
            }

            float ratio = Mathf.Clamp01(CurrentHp / Mathf.Max(1f, MaxHp));
            if (_hpBarFill != null)
            {
                _hpBarFill.localScale = new Vector3(Mathf.Max(0.02f, 2.08f * ratio), 0.16f, 0.10f);
                _hpBarFill.localPosition = new Vector3(-(1f - ratio) * 1.04f, 0f, -0.02f);
            }
            if (_hpBarRoot != null)
            {
                _hpBarRoot.SetActive(_isFogVisible && ratio < 1f && State != BuildingState.Complete);
            }
        }

        public bool AdvanceBuildWork(float deltaWorkSeconds, out bool justCompleted)
        {
            justCompleted = false;
            if (State != BuildingState.Blueprint && State != BuildingState.UnderConstruction) return false;
            if (!HasAllMaterialsDelivered) return false;

            State = BuildingState.UnderConstruction;
            BuildProgress = Mathf.Clamp01(BuildProgress + deltaWorkSeconds / Mathf.Max(1f, Spec.BuildWorkSeconds));

            RefreshStageVisuals(true);

            if (BuildProgress >= 1f)
            {
                State = BuildingState.Complete;
                MaxHp = Spec.MaxHp;
                CurrentHp = MaxHp;
                if (_hpBarRoot != null) _hpBarRoot.SetActive(false);
                RefreshStageVisuals(true);
                FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 1.8f, Palette.AccentGold, 18, 4.5f, 0.20f);
                FloatingFeedback.SpawnText(transform.position + Vector3.up * 2.2f, $"{Spec.DisplayName} Built!", Palette.GetFactionColor(Owner, true), 1.05f);
                justCompleted = true;
            }
            return true;
        }

        public void AddProducedOutput(int amount = 1)
        {
            OutputAvailable = Mathf.Min(3, OutputAvailable + amount);
        }

        public bool TryReservePickup()
        {
            if (!HasPickupReady) return false;
            OutputReservedForPickup++;
            return true;
        }

        public void ReleasePickupReservation()
        {
            OutputReservedForPickup = Mathf.Max(0, OutputReservedForPickup - 1);
        }

        public bool TakeProducedOutput()
        {
            if (OutputAvailable <= 0) return false;
            OutputAvailable--;
            OutputReservedForPickup = Mathf.Max(0, OutputReservedForPickup - 1);
            return true;
        }

        public bool TickBarracksTraining(float dt, FactionEconomy economy, int currentSoldiers)
        {
            return TickBarracksTraining(dt, economy, currentSoldiers, 0);
        }

        public bool TickBarracksTraining(float dt, FactionEconomy economy, int currentSoldiers, int otherActiveTrainingCount)
        {
            if (Type != BuildingType.Barracks || State != BuildingState.Complete || IsDestroyed) return false;

            int maxSoldiers = GameConfig.GetMaxSoldiers(Owner);
            float trainDuration = GameConfig.GetSoldierTrainDuration(Owner);

            if (!IsTrainingSoldier)
            {
                if (currentSoldiers + Mathf.Max(0, otherActiveTrainingCount) >= maxSoldiers)
                {
                    return false;
                }
                if (economy != null && economy.TryConsumeImmediate(GameConfig.SoldierTrainWoodCost, 0, GameConfig.SoldierTrainFoodCost))
                {
                    IsTrainingSoldier = true;
                    TrainTimer = 0f;
                }
                return false;
            }

            TrainTimer = Mathf.Min(trainDuration, TrainTimer + dt);
            if (TrainTimer >= trainDuration)
            {
                if (currentSoldiers >= maxSoldiers)
                {
                    // Hold ready soldier at completion without losing spent resources until army cap opens
                    return false;
                }
                IsTrainingSoldier = false;
                TrainTimer = 0f;
                return true;
            }
            return false;
        }

        public void TickBarracksTraining(float dt, FactionEconomy economy, int currentSoldiers, Action<BuildingInstance> onSoldierTrained)
        {
            if (TickBarracksTraining(dt, economy, currentSoldiers))
            {
                onSoldierTrained?.Invoke(this);
            }
        }

        public void TickTowerDefense(float dt, SettlementDirector director)
        {
            if (IsDestroyed || State != BuildingState.Complete) return;
            if (Type != BuildingType.DefenseTower && Type != BuildingType.TownHall) return;

            _towerDefenseCooldown = Mathf.Max(0f, _towerDefenseCooldown - dt);
            if (_towerDefenseCooldown > 0f || director == null) return;

            float range = Type == BuildingType.TownHall ? GameConfig.TownHallDefenseRange : GameConfig.TowerDefenseRange;
            SettlerUnit target = director.FindNearestEnemySoldierInZoneOrRange(Owner, transform.position, ZoneCoord, range);
            if (target == null) return;

            _towerDefenseCooldown = GameConfig.TowerArrowCooldown;
            Vector3 start = transform.position + Vector3.up * (Type == BuildingType.TownHall ? 5.2f : 4.5f);
            Vector3 end = target.transform.position + Vector3.up * 0.85f;
            director.NotifyCombatEvent(target.transform.position);
            director.NotifyArrowVisual(start, end);
            ToyAudioManager.Instance?.PlayBowTwang(start);
            ArrowProjectile.Spawn(start, end, 22f, () =>
            {
                if (target != null && target.IsAlive)
                {
                    ToyAudioManager.Instance?.PlayArrowHit(target.transform.position);
                    target.TakeDamage(GameConfig.TowerArrowDamage, start);
                }
            });
        }

        private static readonly Vector2[] CornerSigns =
        {
            new Vector2(-1f, -1f),
            new Vector2(1f, -1f),
            new Vector2(1f, 1f),
            new Vector2(-1f, 1f)
        };

        private Vector3 ClampWorkPointToWalkable(Vector3 pt)
        {
            if (SettlementDirector.Instance != null && SettlementDirector.Instance.World != null)
            {
                var world = SettlementDirector.Instance.World;
                pt = world.ClampInsidePlayableIsland(pt, 1.55f);
                pt = world.ClampOutOfRiverWater(pt, world.GetRiverSignedDistance(transform.position));
                pt.y = world.SampleWalkHeight(pt.x, pt.z);
            }
            return pt;
        }

        public Vector3 GetWorkCorner(int index)
        {
            float d = Spec.FootprintRadius * 0.85f;
            Vector2 sign = CornerSigns[Mathf.Abs(index) % CornerSigns.Length];
            Vector3 localOffset = new Vector3(sign.x * d, 0f, sign.y * d);
            Vector3 worldOffset = transform.rotation * localOffset;
            worldOffset.y = 0f;
            return ClampWorkPointToWalkable(transform.position + worldOffset);
        }

        public Vector3 GetFrontEntryPoint()
        {
            Vector3 frontDir = -transform.forward;
            frontDir.y = 0f;
            if (frontDir.sqrMagnitude < 0.001f) frontDir = Vector3.back;
            else frontDir.Normalize();

            return ClampWorkPointToWalkable(transform.position + frontDir * (Spec.FootprintRadius + 0.9f));
        }

        public void SetResourceAlert(bool active, string reason = "")
        {
            SetResourceAlert(active ? BuildingAlertKind.Exhausted : BuildingAlertKind.None, reason);
        }

        public void SetResourceAlert(BuildingAlertKind kind, string reason = "")
        {
            AlertKind = kind;
            ResourceAlertReason = kind != BuildingAlertKind.None ? reason : "";
            _alertBaseY = (Type == BuildingType.StoneQuarry || Type == BuildingType.PathfinderLodge) ? 4.85f : 3.95f;

            if (kind == BuildingAlertKind.None)
            {
                if (_alertBadgeRoot != null) _alertBadgeRoot.SetActive(false);
                if (_waitBadgeRoot != null) _waitBadgeRoot.SetActive(false);
                return;
            }

            if (kind == BuildingAlertKind.Exhausted)
            {
                if (_waitBadgeRoot != null) _waitBadgeRoot.SetActive(false);
                if (_alertBadgeRoot == null)
                {
                    _alertBadgeRoot = new GameObject("ResourceAlertBadge");
                    _alertBadgeRoot.transform.SetParent(transform, false);
                    _alertBadgeRoot.transform.localPosition = new Vector3(0f, _alertBaseY, 0f);

                    Material rimMat = Palette.GetUnlit("AlertBadgeRim", Palette.AccentGold);
                    Material bgMat = Palette.GetUnlit("AlertBadgeBg", Palette.AlertCoral);
                    Material exclamMat = Palette.GetUnlit("AlertExclam", Palette.PureWhitePreserve);

                    ToyBuildingFactory.AddPart(_alertBadgeRoot.transform, PrimitiveType.Cube, "DiamondRim", Vector3.zero, new Vector3(1.04f, 1.04f, 0.08f), new Vector3(0f, 0f, 45f), rimMat);
                    ToyBuildingFactory.AddPart(_alertBadgeRoot.transform, PrimitiveType.Cube, "DiamondBg", Vector3.zero, new Vector3(0.90f, 0.90f, 0.10f), new Vector3(0f, 0f, 45f), bgMat);
                    ToyBuildingFactory.AddPart(_alertBadgeRoot.transform, PrimitiveType.Cube, "ExclamStem", new Vector3(0f, 0.14f, -0.07f), new Vector3(0.18f, 0.44f, 0.06f), Vector3.zero, exclamMat);
                    ToyBuildingFactory.AddPart(_alertBadgeRoot.transform, PrimitiveType.Cube, "ExclamDot", new Vector3(0f, -0.24f, -0.07f), new Vector3(0.18f, 0.18f, 0.06f), Vector3.zero, exclamMat);
                }
                _alertBadgeRoot.SetActive(_isFogVisible);
                return;
            }

            // BuildingAlertKind.WaitingRespawn — calm cerulean-blue hourglass medallion
            if (_alertBadgeRoot != null) _alertBadgeRoot.SetActive(false);
            if (_waitBadgeRoot == null)
            {
                _waitBadgeRoot = new GameObject("ResourceWaitBadge");
                _waitBadgeRoot.transform.SetParent(transform, false);
                _waitBadgeRoot.transform.localPosition = new Vector3(0f, _alertBaseY, 0f);

                Material rimMat = Palette.GetUnlit("AlertBadgeRim", Palette.AccentGold);
                Material bgMat = Palette.GetUnlit("AlertWaitBg", Palette.AlertWaitBg);
                Material frameMat = Palette.GetUnlit("AlertWaitFrame", Palette.TimberLight);
                Material sandMat = Palette.GetUnlit("AlertWaitSand", Palette.AlertWaitSand);

                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cylinder, "DiskRim", Vector3.zero, new Vector3(1.08f, 0.04f, 1.08f), new Vector3(90f, 0f, 0f), rimMat);
                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cylinder, "DiskBg", Vector3.zero, new Vector3(0.94f, 0.05f, 0.94f), new Vector3(90f, 0f, 0f), bgMat);

                // Hourglass frame (top/bottom caps + vertical side posts)
                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cube, "TopCap", new Vector3(0f, 0.28f, -0.065f), new Vector3(0.50f, 0.07f, 0.06f), Vector3.zero, frameMat);
                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cube, "BotCap", new Vector3(0f, -0.28f, -0.065f), new Vector3(0.50f, 0.07f, 0.06f), Vector3.zero, frameMat);
                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cube, "PostL", new Vector3(-0.21f, 0f, -0.06f), new Vector3(0.05f, 0.56f, 0.05f), Vector3.zero, frameMat);
                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cube, "PostR", new Vector3(0.21f, 0f, -0.06f), new Vector3(0.05f, 0.56f, 0.05f), Vector3.zero, frameMat);

                // Upper & lower sand chambers meeting at the center waist
                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cube, "SandTopA", new Vector3(0f, 0.19f, -0.075f), new Vector3(0.34f, 0.09f, 0.05f), Vector3.zero, sandMat);
                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cube, "SandTopB", new Vector3(0f, 0.10f, -0.075f), new Vector3(0.20f, 0.09f, 0.05f), Vector3.zero, sandMat);
                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cube, "SandPinch", new Vector3(0f, 0.00f, -0.075f), new Vector3(0.07f, 0.11f, 0.05f), Vector3.zero, sandMat);
                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cube, "SandBotB", new Vector3(0f, -0.10f, -0.075f), new Vector3(0.20f, 0.09f, 0.05f), Vector3.zero, sandMat);
                ToyBuildingFactory.AddPart(_waitBadgeRoot.transform, PrimitiveType.Cube, "SandBotA", new Vector3(0f, -0.19f, -0.075f), new Vector3(0.34f, 0.09f, 0.05f), Vector3.zero, sandMat);
            }
            _waitBadgeRoot.SetActive(_isFogVisible);
        }

        public void SetFogVisible(bool visible)
        {
            _isFogVisible = visible;
            if (_visuals != null && _visuals.Root != null && _visuals.Root.activeSelf != visible)
            {
                _visuals.Root.SetActive(visible);
            }
            if (!visible)
            {
                if (_hpBarRoot != null) _hpBarRoot.SetActive(false);
                if (_alertBadgeRoot != null) _alertBadgeRoot.SetActive(false);
                if (_waitBadgeRoot != null) _waitBadgeRoot.SetActive(false);
            }
            else
            {
                if (_alertBadgeRoot != null) _alertBadgeRoot.SetActive(AlertKind == BuildingAlertKind.Exhausted);
                if (_waitBadgeRoot != null) _waitBadgeRoot.SetActive(AlertKind == BuildingAlertKind.WaitingRespawn);
                if (_hpBarRoot != null) _hpBarRoot.SetActive(CurrentHp < MaxHp && State == BuildingState.UnderDemolition);
            }
        }

        public void ApplyNetworkState(
            BuildingState state,
            float buildProgress,
            float currentHp,
            float maxHp,
            int deliveredWood,
            int deliveredStone,
            BuildingAlertKind alertKind,
            bool isTrainingSoldier = false,
            float trainProgress01 = 0f)
        {
            bool stateChanged = state != State || Mathf.Abs(buildProgress - BuildProgress) > 0.04f;
            DeliveredWood = deliveredWood;
            DeliveredStone = deliveredStone;
            BuildProgress = buildProgress;
            MaxHp = Mathf.Max(1f, maxHp);
            CurrentHp = Mathf.Clamp(currentHp, 0f, MaxHp);
            State = state;

            if (Type == BuildingType.Barracks && State == BuildingState.Complete && isTrainingSoldier)
            {
                IsTrainingSoldier = true;
                TrainTimer = Mathf.Clamp01(trainProgress01) * GameConfig.GetSoldierTrainDuration(Owner);
            }
            else
            {
                IsTrainingSoldier = false;
                TrainTimer = 0f;
            }

            if (stateChanged)
            {
                RefreshStageVisuals(true);
            }

            if (State == BuildingState.UnderDemolition || (State != BuildingState.Complete && CurrentHp < MaxHp))
            {
                UpdateHpBarVisual();
            }
            else if (_hpBarRoot != null)
            {
                _hpBarRoot.SetActive(false);
            }

            if (alertKind != AlertKind)
            {
                string reason = alertKind == BuildingAlertKind.Exhausted
                    ? "Resource exhausted"
                    : (alertKind == BuildingAlertKind.WaitingRespawn ? "Waiting for regrowth" : "");
                SetResourceAlert(alertKind, reason);
            }
        }

        public void DestroyBuilding(bool playBurst = true)
        {
            if (IsDestroyed) return;
            IsDestroyed = true;
            if (playBurst)
            {
                FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 1.2f, Palette.TimberLight, 18, 4.4f, 0.22f);
            }
            Destroy(gameObject);
        }

        private void RefreshStageVisuals(bool popScale)
        {
            if (_visuals == null) return;
            int stageIndex = State == BuildingState.AssaultContested ? -1
                : State == BuildingState.Blueprint ? 0
                : State == BuildingState.Complete ? 3
                : (BuildProgress < 0.45f ? 1 : 2);

            ToyBuildingFactory.SetVisibleStage(_visuals, State, BuildProgress);

            if (popScale && stageIndex != _lastStageIndex)
            {
                StartCoroutine(PopScaleRoutine());
            }
            _lastStageIndex = stageIndex;
        }

        private IEnumerator PopScaleRoutine()
        {
            if (_visuals == null || _visuals.Root == null) yield break;
            Transform t = _visuals.Root.transform;
            yield return Ease.Tween(0.24f, p =>
            {
                if (t != null)
                {
                    float s = 1f + Mathf.Sin(p * Mathf.PI) * 0.14f;
                    t.localScale = new Vector3(s, 1f + Mathf.Sin(p * Mathf.PI) * 0.18f, s);
                }
            }, Ease.OutBack, false);
            if (t != null) t.localScale = Vector3.one;
        }

        private void Update()
        {
            if (!_isFogVisible || _visuals == null || IsDestroyed) return;
            _animPhase += Time.deltaTime;

            if (_hpBarRoot != null && _hpBarRoot.activeSelf)
            {
                if (_mainCam == null) _mainCam = Camera.main;
                if (_mainCam != null) _hpBarRoot.transform.rotation = Quaternion.LookRotation(_hpBarRoot.transform.position - _mainCam.transform.position);
            }

            if (_alertBadgeRoot != null && _alertBadgeRoot.activeSelf)
            {
                if (_mainCam == null) _mainCam = Camera.main;
                if (_mainCam != null) _alertBadgeRoot.transform.rotation = Quaternion.LookRotation(_alertBadgeRoot.transform.position - _mainCam.transform.position);
                float bob = Mathf.Sin(_animPhase * 4.2f) * 0.14f;
                float pulse = 1f + Mathf.Sin(_animPhase * 4.2f) * 0.06f;
                _alertBadgeRoot.transform.localPosition = new Vector3(0f, _alertBaseY + bob, 0f);
                _alertBadgeRoot.transform.localScale = Vector3.one * pulse;
            }

            if (_waitBadgeRoot != null && _waitBadgeRoot.activeSelf)
            {
                if (_mainCam == null) _mainCam = Camera.main;
                if (_mainCam != null)
                {
                    Quaternion look = Quaternion.LookRotation(_waitBadgeRoot.transform.position - _mainCam.transform.position);
                    _waitBadgeRoot.transform.rotation = look * Quaternion.Euler(0f, 0f, Mathf.Sin(_animPhase * 1.6f) * 6f);
                }
                float bob = Mathf.Sin(_animPhase * 2.2f) * 0.11f;
                _waitBadgeRoot.transform.localPosition = new Vector3(0f, _alertBaseY + bob, 0f);
            }

            if (_visuals.PennantPivot != null)
            {
                float wave = Mathf.Sin(_animPhase * 4.2f) * 14f;
                _visuals.PennantPivot.localRotation = Quaternion.Euler(0f, wave, 0f);
            }

            if (State == BuildingState.Complete)
            {
                if (_visuals.CranePivot != null)
                {
                    _visuals.CranePivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_animPhase * 0.65f) * 35f, 0f);
                }

                if (_visuals.TrainingDummyPivot != null)
                {
                    bool showActiveDummySpin = IsTrainingSoldier
                        && (SettlementDirector.Instance == null || Owner == SettlementDirector.Instance.LocalFaction);
                    float speed = showActiveDummySpin ? 160f : 28f;
                    _visuals.TrainingDummyPivot.Rotate(Vector3.up, speed * Time.deltaTime, Space.Self);
                }
            }
            else if (State == BuildingState.AssaultContested && _visuals.AssaultFlagRoot != null)
            {
                float pulse = 1f + Mathf.Sin(_animPhase * 5f) * 0.08f;
                _visuals.AssaultFlagRoot.transform.localScale = new Vector3(pulse, 1f, pulse);
            }
        }
    }
}
