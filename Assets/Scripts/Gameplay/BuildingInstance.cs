using System;
using System.Collections;
using UnityEngine;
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
        public bool IsDestroyed { get; private set; }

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

        private BuildingVisualRefs _visuals;
        private int _lastStageIndex = -1;
        private float _animPhase;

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
            CurrentHp = Spec.MaxHp;

            if (type == BuildingType.Woodcutter) OutputType = ResourceType.Wood;
            else if (type == BuildingType.StoneQuarry) OutputType = ResourceType.Stone;
            else if (type == BuildingType.HunterLodge) OutputType = ResourceType.Food;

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
            RefreshStageVisuals(true);
            FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 1.0f, Palette.ValidMint, 14, 3.8f, 0.18f);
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
                RefreshStageVisuals(true);
                FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 1.8f, Palette.AccentGold, 18, 4.5f, 0.20f);
                FloatingFeedback.SpawnText(transform.position + Vector3.up * 2.2f, $"{Spec.DisplayName} Built!", Palette.GetFactionColor(Owner, true), 1.05f);
                justCompleted = true;
            }
            return true;
        }

        public void AddProducedOutput(int amount = 1)
        {
            OutputAvailable += amount;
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

        public void TickBarracksTraining(float dt, FactionEconomy economy, int currentSoldiers, Action<BuildingInstance> onSoldierTrained)
        {
            if (Type != BuildingType.Barracks || State != BuildingState.Complete || IsDestroyed) return;
            if (currentSoldiers >= GameConfig.MaxSoldiersPerFaction)
            {
                IsTrainingSoldier = false;
                return;
            }

            if (!IsTrainingSoldier)
            {
                if (economy.TryConsumeImmediate(GameConfig.SoldierTrainWoodCost, 0, GameConfig.SoldierTrainFoodCost))
                {
                    IsTrainingSoldier = true;
                    TrainTimer = 0f;
                }
                return;
            }

            TrainTimer += dt;
            if (TrainTimer >= GameConfig.SoldierTrainDuration)
            {
                IsTrainingSoldier = false;
                TrainTimer = 0f;
                onSoldierTrained?.Invoke(this);
            }
        }

        public Vector3 GetWorkCorner(int index)
        {
            float d = Spec.FootprintRadius * 0.85f;
            Vector3[] offsets =
            {
                new Vector3(-d, 0f, -d),
                new Vector3(d, 0f, -d),
                new Vector3(d, 0f, d),
                new Vector3(-d, 0f, d)
            };
            return transform.position + offsets[Mathf.Abs(index) % offsets.Length];
        }

        public Vector3 GetFrontEntryPoint()
        {
            return transform.position + new Vector3(0f, 0f, -(Spec.FootprintRadius + 0.9f));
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
            if (_visuals == null || IsDestroyed) return;
            _animPhase += Time.deltaTime;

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
                    float speed = IsTrainingSoldier ? 160f : 28f;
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
