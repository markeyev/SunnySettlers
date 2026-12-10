using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Audio;
using SunnySettlers.Core;
using SunnySettlers.UI;
using SunnySettlers.Visuals;
using SunnySettlers.World;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// FPS-independent progress tracker that enables collision bypass when a unit stays
    /// within a small radius for more than GameConfig.UnitCollisionBypassTriggerTicks ticks.
    /// </summary>
    public struct StuckCollisionBypassState
    {
        public int StuckTicks;
        public float TickAccum;
        public Vector3 Anchor;
        public bool Initialized;
        public bool IsBypassing;
        public float BypassElapsed;
        public bool JustFlippedAvoidSign;

        public void Reset(Vector3 pos)
        {
            Anchor = pos;
            Initialized = true;
            StuckTicks = 0;
            TickAccum = 0f;
            IsBypassing = false;
            BypassElapsed = 0f;
            JustFlippedAvoidSign = false;
        }

        public bool Advance(Vector3 currentPos, float dt, bool isClearOfObstacles)
        {
            JustFlippedAvoidSign = false;
            if (!Initialized)
            {
                Anchor = currentPos;
                Initialized = true;
            }

            float dx = currentPos.x - Anchor.x;
            float dz = currentPos.z - Anchor.z;
            float sqrDist = dx * dx + dz * dz;
            float radius = GameConfig.UnitStuckProgressRadius;

            if (!IsBypassing)
            {
                if (sqrDist >= radius * radius)
                {
                    Anchor = currentPos;
                    StuckTicks = 0;
                    TickAccum = 0f;
                }
                else if (dt > 0f)
                {
                    TickAccum += dt;
                    while (TickAccum >= GameConfig.UnitStuckTickInterval)
                    {
                        TickAccum -= GameConfig.UnitStuckTickInterval;
                        StuckTicks++;
                        if (StuckTicks == 5)
                        {
                            JustFlippedAvoidSign = true;
                        }
                    }

                    if (StuckTicks > GameConfig.UnitCollisionBypassTriggerTicks)
                    {
                        IsBypassing = true;
                        BypassElapsed = 0f;
                        StuckTicks = 0;
                        TickAccum = 0f;
                        Anchor = currentPos;
                    }
                }
            }
            else
            {
                BypassElapsed += Mathf.Max(0f, dt);
                bool clearReady = BypassElapsed >= GameConfig.UnitCollisionBypassMinDuration && isClearOfObstacles;
                bool maxReady = BypassElapsed >= GameConfig.UnitCollisionBypassMaxDuration && isClearOfObstacles;
                bool hardCap = BypassElapsed >= GameConfig.UnitCollisionBypassHardCapDuration;
                if (clearReady || maxReady || hardCap)
                {
                    IsBypassing = false;
                    BypassElapsed = 0f;
                    StuckTicks = 0;
                    TickAccum = 0f;
                    Anchor = currentPos;
                }
            }

            return IsBypassing;
        }
    }

    /// <summary>
    /// Autonomous Settler brain for all 5 unit types: Carrier, Builder, Gatherer, Hunter, Soldier.
    /// Drives smooth obstacle-avoiding movement, job execution, combat, and expressive animations.
    /// </summary>
    public class SettlerUnit : MonoBehaviour
    {
        public UnitType Type { get; private set; }
        public Faction Owner { get; private set; }
        public GathererRole GatherRole { get; private set; }
        public bool IsAlive { get; private set; } = true;
        public float Health { get; private set; }
        public float MaxHealth { get; private set; }
        public BuildingInstance HomeBuilding { get; private set; }
        public AssaultOperation AssignedAssault { get; private set; }
        public ZoneFenceSiegeOperation AssignedFenceSiege { get; private set; }
        public bool IsAssaultAttacker => _isAssaultAttacker;
        public bool IsInCombat => IsAlive && Type == UnitType.Soldier && _combatEnemy != null && _combatEnemy.IsAlive;
        public bool IsPathfinderForaging => _isForaging;
        public float ForageCooldown => _forageCooldown;
        public ResourceType? ForagedResource => _foragedResource;
        public Vector3 CurrentMoveTarget => _moveTarget;
        public int NetworkId { get; set; }
        public bool IsNetworkReplica { get; set; }
        public ResourceType? CarriedResource => _carryingResource ?? _foragedResource;
        public UnitActionAnim CurrentActionAnim => _anim != null ? _anim.CurrentAnim : UnitActionAnim.Idle;

        private bool _isAssaultAttacker;
        private ToyUnitRig _rig;
        private ToyUnitAnimator _anim;
        private SettlementDirector _director;
        private Faction LocalFaction => _director != null ? _director.LocalFaction : Faction.Blue;
        private Vector3 _netTargetPos;
        private float _netTargetYaw;
        private bool _hasNetTarget;
        private ResourceType? _lastReplicaCarried;

        private enum SubPhase
        {
            Idle,
            MoveToTarget,
            PerformAction,
            ReturnHome
        }

        private SubPhase _phase = SubPhase.Idle;
        private Vector3 _moveTarget;
        private float _jobTimer;
        private float _attackCooldown;
        private float _patrolWait;
        private float _stuckTimer;
        private float _noProgressTimer;
        private Vector3 _noProgressAnchor;
        private bool _stallCornerSwitched;
        private float _waitRepositionTimer;
        private Vector3 _stuckAnchorPos;
        private StuckCollisionBypassState _collisionBypass;
        private float _scoutStallTimer;
        private Vector3 _scoutStallAnchor;

        // Carrier job state
        private BuildingInstance _haulSourceBuilding;
        private BuildingInstance _haulTargetBuilding;
        private ResourceType? _carryingResource;
        private bool _deliveringToConstruction;

        // Builder job state
        private BuildingInstance _buildTarget;
        private int _buildCornerIdx;

        // Gatherer job state
        private ResourceNode _gatherNode;

        // Hunter job state
        private WildlifeAgent _huntTarget;
        private bool _arrowShotFired;

        // Farmer & Fisherman job state
        private FertileFieldNode _fieldTarget;
        private int _fieldSpotIndex;
        private FishShoalNode _fishTarget;
        private int _fishingStage; // 0=cast, 1=wait, 2=reel

        // Pathfinder scout state
        private Vector2Int _scoutTargetZone;
        private Vector2Int _scoutFromZone;
        private Vector3 _scoutLookTarget;
        private bool _hasScoutTarget;
        private bool _isForaging;
        private float _forageCooldown;
        private ResourceType? _foragedResource;

        // Soldier combat state
        private SettlerUnit _combatEnemy;
        private int _unitSeed;
        private float _avoidSign = 1f;
        private float _lastDamagedTime = -99f;
        private bool _isFogVisible = true;
        private GameObject _hpBarRoot;
        private Transform _hpBarFill;

        // Cached fog visibility state (updated only when zone changes)
        internal Vector2Int LastFogZone = new Vector2Int(int.MinValue, int.MinValue);
        internal bool HasCachedFogState;

        public void Initialize(
            UnitType type,
            Faction owner,
            Vector3 spawnPos,
            BuildingInstance home,
            SettlementDirector director,
            GathererRole gatherRole = GathererRole.Woodcutter)
        {
            Type = type;
            Owner = owner;
            HomeBuilding = home;
            _director = director;
            GatherRole = gatherRole;
            _unitSeed = Random.Range(0, 10000);
            _avoidSign = (_unitSeed & 1) == 0 ? 1f : -1f;
            _lastDamagedTime = -99f;
            _isFogVisible = true;
            LastFogZone = new Vector2Int(int.MinValue, int.MinValue);
            HasCachedFogState = false;
            _collisionBypass.Reset(spawnPos);
            _stuckTimer = 0f;
            _stuckAnchorPos = spawnPos;
            _noProgressTimer = 0f;
            _noProgressAnchor = spawnPos;

            transform.position = spawnPos;
            MaxHealth = type == UnitType.Soldier ? GameConfig.SoldierMaxHp : 50f;
            Health = MaxHealth;

            _rig = ToyUnitFactory.Build(type, owner, transform);
            _anim = gameObject.AddComponent<ToyUnitAnimator>();
            _anim.Initialize(_rig);
            _anim.OnActionImpact += HandleAnimImpact;

            if (type == UnitType.Gatherer)
            {
                ToyUnitFactory.SetGathererKit(_rig, gatherRole);
            }

            FloatingFeedback.SpawnBurst(spawnPos + Vector3.up * 0.6f, Palette.GetFactionColor(owner, true), 8, 2.6f, 0.14f);
        }

        public void AssignToAssault(AssaultOperation op, bool asAttacker)
        {
            AssignedAssault = op;
            AssignedFenceSiege = null;
            _isAssaultAttacker = asAttacker;
            _combatEnemy = null;
        }

        public void AssignToFenceSiege(ZoneFenceSiegeOperation siege)
        {
            AssignedFenceSiege = siege;
            _combatEnemy = null;
        }

        public void ClearFenceSiege()
        {
            AssignedFenceSiege = null;
        }

        public string DebugPhase => _phase.ToString();
        private Vector3 _dbgNav;
        private string _dbgNote = "";
        public string DebugNav => $"nav={_dbgNav:F1} note={_dbgNote} bypass={_collisionBypass.IsBypassing} ticks={_collisionBypass.StuckTicks}";
        public Vector3 DebugMoveTarget => _moveTarget;
        public float DebugStuckTimer => _stuckTimer;
        public int StuckTicks => _collisionBypass.StuckTicks;
        public bool IsIgnoringCollisions => _collisionBypass.IsBypassing;
        public bool DebugIsTravelPhase => _phase == SubPhase.MoveToTarget || _phase == SubPhase.ReturnHome;
        public string DebugJobInfo
        {
            get
            {
                string s = "";
                if (_buildTarget != null) s += $"build={_buildTarget.Type}/{_buildTarget.State}/mats={_buildTarget.HasAllMaterialsDelivered}@{_buildTarget.transform.position:F1} ";
                if (_haulTargetBuilding != null) s += $"haulTo={_haulTargetBuilding.Type}@{_haulTargetBuilding.transform.position:F1} deliver={_deliveringToConstruction} carry={_carryingResource} ";
                return s;
            }
        }

        public void NotifyFenceChangedAround(Vector2Int zone)
        {
            _stuckTimer = 0f;
            if (!_collisionBypass.IsBypassing)
            {
                _collisionBypass.StuckTicks = 0;
                _collisionBypass.TickAccum = 0f;
            }
            if (_phase == SubPhase.Idle)
            {
                _moveTarget = Vector3.zero;
                _patrolWait = Mathf.Min(_patrolWait, 0.25f);
            }
        }

        public void TakeDamage(float dmg, Vector3 fromPos)
        {
            if (!IsAlive) return;
            _lastDamagedTime = Time.time;
            Health -= dmg;
            FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 0.7f, Palette.TeamRedLight, 5, 2.4f, 0.10f);
            UpdateSoldierHpBar();
            if (Health <= 0f)
            {
                Die();
            }
        }

        public void ForceWeakenForTest(float newHp)
        {
            Health = Mathf.Clamp(newHp, 1f, MaxHealth);
            UpdateSoldierHpBar();
        }

        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f) return;
            Health = Mathf.Min(MaxHealth, Health + amount);
            UpdateSoldierHpBar();
        }

        public ToyUnitAnimator GetAnimator() => _anim;

        public void SetFogVisible(bool visible)
        {
            _isFogVisible = visible;
            if (_rig != null && _rig.Root != null && _rig.Root.gameObject.activeSelf != visible)
            {
                _rig.Root.gameObject.SetActive(visible);
            }
            if (_anim != null && _anim.enabled != visible)
            {
                _anim.enabled = visible;
            }
            UpdateSoldierHpBar();
        }

        private void UpdateSoldierHpBar()
        {
            if (Type != UnitType.Soldier) return;
            if (!IsAlive || Health >= MaxHealth * 0.99f)
            {
                if (_hpBarRoot != null && _hpBarRoot.activeSelf) _hpBarRoot.SetActive(false);
                return;
            }

            if (_hpBarRoot == null)
            {
                _hpBarRoot = new GameObject("SoldierHpBar");
                _hpBarRoot.transform.SetParent(transform, false);
                _hpBarRoot.transform.localPosition = new Vector3(0f, 1.95f, 0f);
                ToyBuildingFactory.AddPart(_hpBarRoot.transform, PrimitiveType.Cube, "Bg", Vector3.zero, new Vector3(1.10f, 0.15f, 0.08f), Vector3.zero, Palette.GetUnlit("HpBg", Palette.ShadowSlate));
                GameObject fillObj = ToyBuildingFactory.AddPart(_hpBarRoot.transform, PrimitiveType.Cube, "Fill", new Vector3(0f, 0f, -0.02f), new Vector3(1.02f, 0.09f, 0.08f), Vector3.zero, Palette.GetUnlit("HpFill", Palette.GetFactionColor(Owner)));
                _hpBarFill = fillObj.transform;
            }

            float ratio = Mathf.Clamp01(Health / Mathf.Max(1f, MaxHealth));
            if (_hpBarFill != null)
            {
                _hpBarFill.localScale = new Vector3(Mathf.Max(0.02f, 1.02f * ratio), 0.09f, 0.08f);
                _hpBarFill.localPosition = new Vector3(-(1f - ratio) * 0.51f, 0f, -0.02f);
            }
            if (_hpBarRoot != null)
            {
                _hpBarRoot.transform.rotation = Quaternion.identity;
                _hpBarRoot.SetActive(_isFogVisible);
            }
        }

        public void ApplyNetworkState(Vector3 pos, float yaw, UnitActionAnim anim, ResourceType? carried, float hpRatio)
        {
            _netTargetPos = pos;
            _netTargetYaw = yaw;
            if (!_hasNetTarget)
            {
                transform.position = pos;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                _hasNetTarget = true;
            }

            Health = MaxHealth * Mathf.Clamp01(hpRatio);
            if (anim == UnitActionAnim.Die && IsAlive)
            {
                IsAlive = false;
            }
            else if (anim != UnitActionAnim.Die && !IsAlive)
            {
                IsAlive = true;
            }

            if (_anim != null)
            {
                _anim.SetAction(anim);
            }
            UpdateSoldierHpBar();

            if (carried != _lastReplicaCarried)
            {
                _lastReplicaCarried = carried;
                if (_rig != null)
                {
                    ToyUnitFactory.SetCarriedVisual(_rig, carried, Type);
                }
            }
        }

        private void Die()
        {
            if (!IsAlive) return;
            IsAlive = false;
            Health = 0f;
            if (_hpBarRoot != null) _hpBarRoot.SetActive(false);
            if (Type == UnitType.Soldier)
            {
                ToyAudioManager.Instance?.PlaySoldierDefeat(transform.position);
                _director?.NotifyCombatEvent(transform.position);
            }
            _anim.SetAction(UnitActionAnim.Die);
            FloatingFeedback.SpawnText(transform.position + Vector3.up * 1.1f, "Defeated!", Palette.AlertCoral, 0.85f);
            StartCoroutine(CleanupDeadRoutine());
        }

        private IEnumerator CleanupDeadRoutine()
        {
            yield return new WaitForSeconds(0.95f);
            FloatingFeedback.SpawnBurst(transform.position + Vector3.up * 0.3f, Palette.SmokeSoft, 8, 2.2f, 0.16f);
            Destroy(gameObject);
        }

        private void Update()
        {
            if (_director == null) return;
            float dt = Time.deltaTime;

            if (IsNetworkReplica)
            {
                if (_hasNetTarget)
                {
                    float dist = Vector3.Distance(transform.position, _netTargetPos);
                    if (dist > 8f)
                    {
                        transform.position = _netTargetPos;
                    }
                    else
                    {
                        transform.position = Vector3.Lerp(transform.position, _netTargetPos, Mathf.Clamp01(dt * 12f));
                    }
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, _netTargetYaw, 0f), Mathf.Clamp01(dt * 12f));
                }
                return;
            }

            if (!IsAlive) return;
            _attackCooldown = Mathf.Max(0f, _attackCooldown - dt);

            switch (Type)
            {
                case UnitType.Carrier: UpdateCarrier(dt); break;
                case UnitType.Builder: UpdateBuilder(dt); break;
                case UnitType.Gatherer: UpdateGatherer(dt); break;
                case UnitType.Hunter: UpdateHunter(dt); break;
                case UnitType.Soldier: UpdateSoldier(dt); break;
                case UnitType.Farmer: UpdateFarmer(dt); break;
                case UnitType.Fisherman: UpdateFisherman(dt); break;
                case UnitType.Pathfinder: UpdatePathfinder(dt); break;
            }
        }

        private void UpdateCarrier(float dt)
        {
            if (_phase == SubPhase.Idle)
            {
                // 1. Prioritize delivering reserved materials from Town Hall to waiting construction sites
                BuildingInstance site = _director.FindSiteNeedingDelivery(Owner, out ResourceType neededRes);
                BuildingInstance hall = _director.GetTownHall(Owner);
                if (site != null && hall != null)
                {
                    site.ReserveIncomingMaterial(neededRes);
                    _haulSourceBuilding = hall;
                    _haulTargetBuilding = site;
                    _carryingResource = neededRes;
                    _deliveringToConstruction = true;
                    _moveTarget = hall.GetFrontEntryPoint();
                    _phase = SubPhase.MoveToTarget;
                    return;
                }

                // 2. Otherwise haul finished production output from huts back to Town Hall
                BuildingInstance prod = _director.FindHutWithPickup(Owner);
                if (prod != null && hall != null && prod.TryReservePickup())
                {
                    _haulSourceBuilding = prod;
                    _haulTargetBuilding = hall;
                    _carryingResource = prod.OutputType;
                    _deliveringToConstruction = false;
                    _moveTarget = prod.GetFrontEntryPoint();
                    _phase = SubPhase.MoveToTarget;
                    return;
                }

                // Idle near Town Hall
                if (hall != null)
                {
                    WanderNear(hall.GetFrontEntryPoint(), 2.8f, dt);
                }
                else
                {
                    _anim.SetAction(UnitActionAnim.Idle);
                }
                return;
            }

            if (_phase == SubPhase.MoveToTarget)
            {
                if (_haulSourceBuilding == null || _haulTargetBuilding == null || _haulTargetBuilding.IsDestroyed
                    || (_deliveringToConstruction && _haulTargetBuilding.State == BuildingState.UnderDemolition))
                {
                    CancelHaulJob();
                    return;
                }

                if (MoveTowards(_haulSourceBuilding.GetFrontEntryPoint(), GameConfig.CarrierMoveSpeed, dt, UnitActionAnim.Walk))
                {
                    if (!_deliveringToConstruction)
                    {
                        if (!_haulSourceBuilding.TakeProducedOutput())
                        {
                            CancelHaulJob();
                            return;
                        }
                    }

                    ToyUnitFactory.SetCarriedVisual(_rig, _carryingResource);
                    _phase = SubPhase.ReturnHome;
                }
                return;
            }

            if (_phase == SubPhase.ReturnHome)
            {
                if (_haulTargetBuilding == null || _haulTargetBuilding.IsDestroyed
                    || (_deliveringToConstruction && _haulTargetBuilding.State == BuildingState.UnderDemolition))
                {
                    CancelHaulJob();
                    return;
                }

                if (MoveTowards(_haulTargetBuilding.GetFrontEntryPoint(), GameConfig.CarrierMoveSpeed * 0.92f, dt, UnitActionAnim.Carry))
                {
                    ResourceType res = _carryingResource ?? ResourceType.Wood;
                    if (_deliveringToConstruction)
                    {
                        _haulTargetBuilding.DeliverMaterial(res);
                        FloatingFeedback.SpawnText(_haulTargetBuilding.transform.position + Vector3.up * 1.4f, $"+1 {res}", Palette.UiParchment, 0.78f);
                    }
                    // Production huts already credit resources upon worker return; carrier run provides lively town hall logistics

                    ToyAudioManager.Instance?.PlayPickupBlip(transform.position);
                    ToyUnitFactory.SetCarriedVisual(_rig, null);
                    _carryingResource = null;
                    _haulSourceBuilding = null;
                    _haulTargetBuilding = null;
                    _phase = SubPhase.Idle;
                }
            }
        }

        private void CancelHaulJob()
        {
            if (_deliveringToConstruction && _haulTargetBuilding != null && !_haulTargetBuilding.IsDestroyed && _carryingResource.HasValue)
            {
                _haulTargetBuilding.CancelIncomingMaterial(_carryingResource.Value);
            }
            else if (!_deliveringToConstruction && _haulSourceBuilding != null)
            {
                _haulSourceBuilding.ReleasePickupReservation();
            }
            ToyUnitFactory.SetCarriedVisual(_rig, null);
            _carryingResource = null;
            _haulSourceBuilding = null;
            _haulTargetBuilding = null;
            _phase = SubPhase.Idle;
        }

        private void UpdateBuilder(float dt)
        {
            if (_phase == SubPhase.Idle)
            {
                _buildTarget = _director.FindSiteNeedingBuilder(Owner, transform.position);
                if (_buildTarget != null)
                {
                    _buildCornerIdx = Mathf.Abs(_unitSeed) % 4;
                    _moveTarget = _buildTarget.GetWorkCorner(_buildCornerIdx);
                    _phase = SubPhase.MoveToTarget;
                    _jobTimer = 0f;
                    _stuckTimer = 0f;
                    _stuckAnchorPos = transform.position;
                    return;
                }

                BuildingInstance hall = _director.GetTownHall(Owner);
                if (hall != null) WanderNear(hall.GetFrontEntryPoint() + Vector3.right * 1.6f, 2.5f, dt);
                else _anim.SetAction(UnitActionAnim.Idle);
                return;
            }

            if (_buildTarget == null || _buildTarget.IsDestroyed || _buildTarget.State == BuildingState.Complete || _buildTarget.State == BuildingState.UnderDemolition)
            {
                _buildTarget = null;
                _phase = SubPhase.Idle;
                return;
            }

            if (_phase == SubPhase.MoveToTarget)
            {
                if (MoveTowards(_moveTarget, GameConfig.WorkerMoveSpeed, dt, UnitActionAnim.Walk))
                {
                    _phase = SubPhase.PerformAction;
                    _jobTimer = 0f;
                    _stuckTimer = 0f;
                    return;
                }

                if (_noProgressTimer >= 2.2f && !_stallCornerSwitched)
                {
                    _stallCornerSwitched = true;
                    float distToBuilding = PlanarDist(transform.position, _buildTarget.transform.position);
                    if (distToBuilding <= _buildTarget.Spec.FootprintRadius + 1.6f)
                    {
                        _phase = SubPhase.PerformAction;
                        _jobTimer = 0f;
                        _waitRepositionTimer = 0f;
                    }
                    else
                    {
                        _buildCornerIdx = (_buildCornerIdx + 1) % 4;
                        _moveTarget = _buildTarget.GetWorkCorner(_buildCornerIdx);
                    }
                }
                return;
            }

            if (_phase == SubPhase.PerformAction)
            {
                FaceTarget(_buildTarget.transform.position, dt);
                if (!_buildTarget.HasAllMaterialsDelivered)
                {
                    _anim.SetAction(UnitActionAnim.Idle);
                    _waitRepositionTimer += dt;
                    if (_waitRepositionTimer >= 3f)
                    {
                        _waitRepositionTimer = 0f;
                        BuildingInstance better = _director.FindSiteNeedingBuilder(Owner, transform.position);
                        if (better != null && better != _buildTarget && better.HasAllMaterialsDelivered)
                        {
                            _buildTarget = better;
                            _buildCornerIdx = Mathf.Abs(_unitSeed) % 4;
                            _moveTarget = _buildTarget.GetWorkCorner(_buildCornerIdx);
                            _phase = SubPhase.MoveToTarget;
                            _stallCornerSwitched = false;
                            return;
                        }
                        if (PlanarDist(transform.position, _moveTarget) > 1.4f)
                        {
                            _phase = SubPhase.MoveToTarget;
                            _stallCornerSwitched = false;
                        }
                    }
                    return;
                }
                _waitRepositionTimer = 0f;

                _anim.SetAction(UnitActionAnim.HammerBuild);
                _jobTimer += dt;
                _buildTarget.AdvanceBuildWork(dt, out bool justCompleted);

                if (justCompleted)
                {
                    _director.OnBuildingCompleted(_buildTarget);
                    ToyAudioManager.Instance?.PlayBuildComplete(_buildTarget.transform.position);
                    _buildTarget = null;
                    _phase = SubPhase.Idle;
                    return;
                }

                // Walk around to next corner periodically so construction looks lively
                if (_jobTimer > 3.1f)
                {
                    _buildCornerIdx = (_buildCornerIdx + 1) % 4;
                    _moveTarget = _buildTarget.GetWorkCorner(_buildCornerIdx);
                    _phase = SubPhase.MoveToTarget;
                    _stuckTimer = 0f;
                    _stuckAnchorPos = transform.position;
                }
            }
        }

        private void UpdateGatherer(float dt)
        {
            if (HomeBuilding == null || HomeBuilding.IsDestroyed || HomeBuilding.State != BuildingState.Complete)
            {
                _anim.SetAction(UnitActionAnim.Idle);
                return;
            }

            ResourceType targetType = GatherRole == GathererRole.Woodcutter ? ResourceType.Wood : ResourceType.Stone;
            float forestMult = GatherRole == GathererRole.Woodcutter
                ? _director.GetZoneForestSpeedMultiplier(HomeBuilding.ZoneCoord)
                : 1f;
            float walkSpeed = GameConfig.WorkerMoveSpeed * (GatherRole == GathererRole.Woodcutter
                ? Mathf.Lerp(0.84f, 1.18f, (forestMult - 0.65f) / 0.75f)
                : 1f);

            if (_phase == SubPhase.Idle)
            {
                _gatherNode = _director.FindNearestResource(Owner, HomeBuilding.ZoneCoord, targetType, HomeBuilding.transform.position);
                if (_gatherNode != null)
                {
                    _phase = SubPhase.MoveToTarget;
                    return;
                }
                WanderNear(HomeBuilding.GetFrontEntryPoint(), 2.2f, dt);
                return;
            }

            if (_phase == SubPhase.MoveToTarget)
            {
                if (_gatherNode == null || !_gatherNode.IsAvailable)
                {
                    _phase = SubPhase.Idle;
                    return;
                }

                Vector3 stopSpot = _gatherNode.transform.position + (HomeBuilding.transform.position - _gatherNode.transform.position).normalized * 1.15f;
                if (MoveTowards(stopSpot, walkSpeed, dt, UnitActionAnim.Walk))
                {
                    _phase = SubPhase.PerformAction;
                    _jobTimer = 0f;
                }
                return;
            }

            if (_phase == SubPhase.PerformAction)
            {
                if (_gatherNode == null || !_gatherNode.IsAvailable)
                {
                    _phase = SubPhase.Idle;
                    return;
                }

                FaceTarget(_gatherNode.transform.position, dt);
                _anim.SetAction(GatherRole == GathererRole.Woodcutter ? UnitActionAnim.ChopTree : UnitActionAnim.MineStone);
                _jobTimer += dt;

                float harvestDuration = GatherRole == GathererRole.Woodcutter ? (5.2f / forestMult) : 3.6f;
                if (_jobTimer >= harvestDuration)
                {
                    if (_gatherNode.TryHarvestOne())
                    {
                        ToyUnitFactory.SetCarriedVisual(_rig, targetType);
                        _phase = SubPhase.ReturnHome;
                    }
                    else
                    {
                        _phase = SubPhase.Idle;
                    }
                }
                return;
            }

            if (_phase == SubPhase.ReturnHome)
            {
                if (MoveTowards(HomeBuilding.GetFrontEntryPoint(), walkSpeed * 0.88f, dt, UnitActionAnim.Carry))
                {
                    int added = _director.DepositToKingdom(Owner, targetType, 1);
                    HomeBuilding.AddProducedOutput(1);
                    ToyAudioManager.Instance?.PlayPickupBlip(HomeBuilding.transform.position);
                    ToyUnitFactory.SetCarriedVisual(_rig, null);
                    Color col = added > 0 ? (targetType == ResourceType.Stone ? Palette.StoneLight : Palette.AccentGold) : Palette.UiParchment;
                    FloatingFeedback.SpawnText(HomeBuilding.transform.position + Vector3.up * 1.7f, added > 0 ? $"+{added} {targetType}" : "Storage Full", col, 0.85f);
                    _phase = SubPhase.Idle;
                }
            }
        }

        private void UpdateHunter(float dt)
        {
            if (HomeBuilding == null || HomeBuilding.IsDestroyed || HomeBuilding.State != BuildingState.Complete)
            {
                _anim.SetAction(UnitActionAnim.Idle);
                return;
            }

            float forestMult = _director.GetZoneForestSpeedMultiplier(HomeBuilding.ZoneCoord);
            float huntSpeed = GameConfig.WorkerMoveSpeed * forestMult;

            if (_phase == SubPhase.Idle)
            {
                _huntTarget = _director.FindNearestWildlife(Owner, HomeBuilding.ZoneCoord, transform.position);
                if (_huntTarget != null)
                {
                    _arrowShotFired = false;
                    _phase = SubPhase.MoveToTarget;
                    return;
                }
                WanderNear(HomeBuilding.GetFrontEntryPoint(), 2.5f, dt);
                return;
            }

            if (_phase == SubPhase.MoveToTarget)
            {
                if (_huntTarget == null)
                {
                    _phase = SubPhase.Idle;
                    return;
                }

                if (!_huntTarget.IsAlive)
                {
                    if (_huntTarget.HasMeatPickup)
                    {
                        if (MoveTowards(_huntTarget.transform.position, huntSpeed * 1.05f, dt, UnitActionAnim.Walk))
                        {
                            if (_huntTarget.CollectMeat())
                            {
                                ToyUnitFactory.SetCarriedVisual(_rig, ResourceType.Food);
                                _phase = SubPhase.ReturnHome;
                            }
                            else
                            {
                                _phase = SubPhase.Idle;
                            }
                        }
                        return;
                    }
                    _phase = SubPhase.Idle;
                    return;
                }

                if (!_director.CanHuntAt(Owner, HomeBuilding.ZoneCoord, _huntTarget.transform.position))
                {
                    _huntTarget = null;
                    _phase = SubPhase.Idle;
                    return;
                }

                float dist = PlanarDist(transform.position, _huntTarget.transform.position);
                if (dist <= GameConfig.HunterStalkRange)
                {
                    _phase = SubPhase.PerformAction;
                    _jobTimer = 0f;
                    _arrowShotFired = false;
                    return;
                }

                MoveTowards(_huntTarget.transform.position, huntSpeed * 0.92f, dt, UnitActionAnim.Stalk);
                return;
            }

            if (_phase == SubPhase.PerformAction)
            {
                if (_huntTarget == null || !_director.CanHuntAt(Owner, HomeBuilding.ZoneCoord, _huntTarget.transform.position))
                {
                    _huntTarget = null;
                    _phase = SubPhase.Idle;
                    return;
                }

                FaceTarget(_huntTarget.transform.position, dt);
                _jobTimer += dt;

                if (!_arrowShotFired)
                {
                    _anim.SetAction(UnitActionAnim.AimBow);
                    if (_jobTimer >= (0.65f / forestMult))
                    {
                        _arrowShotFired = true;
                        _anim.SetAction(UnitActionAnim.ShootBow);
                        ToyAudioManager.Instance?.PlayBowTwang(transform.position);

                        WildlifeAgent shotDeer = _huntTarget;
                        Vector3 start = transform.position + Vector3.up * 1.05f + transform.forward * 0.35f;
                        Vector3 end = shotDeer.transform.position + Vector3.up * 0.55f;
                        ArrowProjectile.Spawn(start, end, 15f, () =>
                        {
                            if (shotDeer != null) shotDeer.TakeArrowHit();
                        });
                    }
                }
                else if (_jobTimer >= 1.35f)
                {
                    _phase = SubPhase.MoveToTarget; // Walk over to collect meat
                }
                return;
            }

            if (_phase == SubPhase.ReturnHome)
            {
                if (MoveTowards(HomeBuilding.GetFrontEntryPoint(), GameConfig.WorkerMoveSpeed * 0.90f, dt, UnitActionAnim.Carry))
                {
                    int added = _director.DepositToKingdom(Owner, ResourceType.Food, 1);
                    HomeBuilding.AddProducedOutput(1);
                    ToyAudioManager.Instance?.PlayPickupBlip(HomeBuilding.transform.position);
                    ToyUnitFactory.SetCarriedVisual(_rig, null);
                    FloatingFeedback.SpawnText(HomeBuilding.transform.position + Vector3.up * 1.7f, added > 0 ? "+1 Food" : "Storage Full", added > 0 ? Palette.MeatCoral : Palette.UiParchment, 0.85f);
                    _phase = SubPhase.Idle;
                }
            }
        }

        private void UpdateFarmer(float dt)
        {
            if (HomeBuilding == null || HomeBuilding.IsDestroyed || HomeBuilding.State != BuildingState.Complete)
            {
                _anim.SetAction(UnitActionAnim.Idle);
                return;
            }

            float farmMult = _director.GetZoneFarmSpeedMultiplier(HomeBuilding.ZoneCoord);
            float walkSpeed = GameConfig.WorkerMoveSpeed * Mathf.Lerp(0.86f, 1.16f, (farmMult - 0.60f) / 0.80f);

            if (_phase == SubPhase.Idle)
            {
                _fieldTarget = _director.FindFertileFieldInHomeZone(Owner, HomeBuilding.ZoneCoord);
                if (_fieldTarget != null)
                {
                    _moveTarget = _fieldTarget.GetWorkPoint(_fieldSpotIndex);
                    _fieldSpotIndex = (_fieldSpotIndex + 1) % 6;
                    _phase = SubPhase.MoveToTarget;
                    return;
                }
                WanderNear(HomeBuilding.GetFrontEntryPoint(), 2.2f, dt);
                return;
            }

            if (_phase == SubPhase.MoveToTarget)
            {
                if (_fieldTarget == null || _director.Territory.GetZoneOwner(HomeBuilding.ZoneCoord) != Owner)
                {
                    _fieldTarget = null;
                    _phase = SubPhase.Idle;
                    return;
                }
                if (MoveTowards(_moveTarget, walkSpeed, dt, UnitActionAnim.Walk))
                {
                    _phase = SubPhase.PerformAction;
                    _jobTimer = 0f;
                }
                return;
            }

            if (_phase == SubPhase.PerformAction)
            {
                if (_fieldTarget == null || _director.Territory.GetZoneOwner(HomeBuilding.ZoneCoord) != Owner)
                {
                    _fieldTarget = null;
                    _phase = SubPhase.Idle;
                    return;
                }

                FaceTarget(_fieldTarget.Center, dt);
                _anim.SetAction(UnitActionAnim.FarmWork);
                _jobTimer += dt;

                float harvestDuration = 10.5f / farmMult;
                if (_jobTimer >= harvestDuration)
                {
                    ToyUnitFactory.SetCarriedVisual(_rig, ResourceType.Food, UnitType.Farmer);
                    _phase = SubPhase.ReturnHome;
                }
                return;
            }

            if (_phase == SubPhase.ReturnHome)
            {
                if (MoveTowards(HomeBuilding.GetFrontEntryPoint(), walkSpeed * 0.90f, dt, UnitActionAnim.Carry))
                {
                    int added = _director.DepositToKingdom(Owner, ResourceType.Food, 1);
                    HomeBuilding.AddProducedOutput(1);
                    ToyAudioManager.Instance?.PlayPickupBlip(HomeBuilding.transform.position);
                    ToyUnitFactory.SetCarriedVisual(_rig, null, UnitType.Farmer);
                    FloatingFeedback.SpawnText(HomeBuilding.transform.position + Vector3.up * 1.7f, added > 0 ? "+1 Food" : "Storage Full", added > 0 ? Palette.WheatGold : Palette.UiParchment, 0.85f);
                    _phase = SubPhase.Idle;
                }
            }
        }

        private void UpdateFisherman(float dt)
        {
            if (HomeBuilding == null || HomeBuilding.IsDestroyed || HomeBuilding.State != BuildingState.Complete)
            {
                ToyUnitFactory.SetFishingLineActive(_rig, false);
                _anim.SetAction(UnitActionAnim.Idle);
                return;
            }

            float fishMult = _director.GetZoneFishingSpeedMultiplier(HomeBuilding.ZoneCoord);
            float walkSpeed = GameConfig.WorkerMoveSpeed;

            if (_phase == SubPhase.Idle)
            {
                ToyUnitFactory.SetFishingLineActive(_rig, false);
                _fishTarget = _director.FindFishShoalInHomeZone(Owner, HomeBuilding.ZoneCoord);
                if (_fishTarget != null)
                {
                    _moveTarget = _fishTarget.GetBestBankSpot(HomeBuilding.transform.position, _director.World);
                    _fishingStage = 0;
                    _phase = SubPhase.MoveToTarget;
                    return;
                }
                WanderNear(HomeBuilding.GetFrontEntryPoint(), 2.2f, dt);
                return;
            }

            if (_phase == SubPhase.MoveToTarget)
            {
                if (_fishTarget == null || _director.Territory.GetZoneOwner(HomeBuilding.ZoneCoord) != Owner)
                {
                    _fishTarget = null;
                    _phase = SubPhase.Idle;
                    return;
                }
                if (MoveTowards(_moveTarget, walkSpeed, dt, UnitActionAnim.Walk))
                {
                    _phase = SubPhase.PerformAction;
                    _fishingStage = 0;
                    _jobTimer = 0f;
                    ToyUnitFactory.SetFishingLineActive(_rig, true);
                }
                return;
            }

            if (_phase == SubPhase.PerformAction)
            {
                if (_fishTarget == null || _director.Territory.GetZoneOwner(HomeBuilding.ZoneCoord) != Owner)
                {
                    ToyUnitFactory.SetFishingLineActive(_rig, false);
                    _fishTarget = null;
                    _phase = SubPhase.Idle;
                    return;
                }

                FaceTarget(_fishTarget.WaterCenter, dt);
                _jobTimer += dt;

                float waitDuration = 9.5f / fishMult;
                if (_fishingStage == 0)
                {
                    _anim.SetAction(UnitActionAnim.FishCast);
                    if (_jobTimer >= 0.72f)
                    {
                        _fishingStage = 1;
                        _jobTimer = 0f;
                    }
                }
                else if (_fishingStage == 1)
                {
                    _anim.SetAction(UnitActionAnim.FishWait);
                    if (_jobTimer >= waitDuration)
                    {
                        _fishingStage = 2;
                        _jobTimer = 0f;
                    }
                }
                else
                {
                    _anim.SetAction(UnitActionAnim.FishReel);
                    if (_jobTimer >= 0.90f)
                    {
                        ToyUnitFactory.SetFishingLineActive(_rig, false);
                        ToyUnitFactory.SetCarriedVisual(_rig, ResourceType.Food, UnitType.Fisherman);
                        _phase = SubPhase.ReturnHome;
                    }
                }
                return;
            }

            if (_phase == SubPhase.ReturnHome)
            {
                if (MoveTowards(HomeBuilding.GetFrontEntryPoint(), walkSpeed * 0.90f, dt, UnitActionAnim.Carry))
                {
                    int added = _director.DepositToKingdom(Owner, ResourceType.Food, 1);
                    HomeBuilding.AddProducedOutput(1);
                    ToyAudioManager.Instance?.PlayPickupBlip(HomeBuilding.transform.position);
                    ToyUnitFactory.SetCarriedVisual(_rig, null, UnitType.Fisherman);
                    FloatingFeedback.SpawnText(HomeBuilding.transform.position + Vector3.up * 1.7f, added > 0 ? "+1 Food" : "Storage Full", added > 0 ? Palette.FishSilverBlue : Palette.UiParchment, 0.85f);
                    _phase = SubPhase.Idle;
                }
            }
        }

        private void UpdatePathfinder(float dt)
        {
            if (HomeBuilding == null || HomeBuilding.IsDestroyed || HomeBuilding.State != BuildingState.Complete || _director.Fog == null)
            {
                ToyUnitFactory.SetCarriedVisual(_rig, null, UnitType.Pathfinder);
                _anim.SetAction(UnitActionAnim.Idle);
                return;
            }

            if (_phase == SubPhase.Idle)
            {
                _hasScoutTarget = false;
                if (_director.Fog.TryFindNextUnexploredAdjacentZone(Owner, transform.position, out Vector2Int targetZone, out Vector2Int fromZone))
                {
                    _isForaging = false;
                    _foragedResource = null;
                    _scoutTargetZone = targetZone;
                    _scoutFromZone = fromZone;
                    _scoutLookTarget = _director.Territory.GetZoneCenter(targetZone);
                    _moveTarget = _director.Fog.ComputeBorderVantagePoint(fromZone, targetZone, transform.position);
                    _hasScoutTarget = true;
                    _scoutStallTimer = 0f;
                    _scoutStallAnchor = transform.position;
                    _phase = SubPhase.MoveToTarget;
                    return;
                }

                if (_director.Territory.GetZoneOwner(HomeBuilding.ZoneCoord) == Owner
                    && _director.Fog.GetExploredCount(Owner) >= GameConfig.TotalZones)
                {
                    if (_forageCooldown > 0f)
                    {
                        _forageCooldown = Mathf.Max(0f, _forageCooldown - dt);
                    }
                    else
                    {
                        Vector3 forageSpot = PickWildernessForageSpot();
                        _isForaging = true;
                        _foragedResource = null;
                        _moveTarget = forageSpot;
                        Vector3 lookDir = forageSpot - transform.position;
                        lookDir.y = 0f;
                        _scoutLookTarget = forageSpot + (lookDir.sqrMagnitude > 0.01f ? lookDir.normalized * 3f : Vector3.forward * 3f);
                        _scoutStallTimer = 0f;
                        _scoutStallAnchor = transform.position;
                        _phase = SubPhase.MoveToTarget;
                        return;
                    }
                }

                WanderNear(HomeBuilding.GetFrontEntryPoint(), 2.6f, dt);
                return;
            }

            if (_phase == SubPhase.MoveToTarget)
            {
                if (_isForaging)
                {
                    if (PlanarDist(transform.position, _scoutStallAnchor) < 0.45f)
                    {
                        _scoutStallTimer += dt;
                        if (_scoutStallTimer >= 4.5f)
                        {
                            _moveTarget = PickWildernessForageSpot();
                            _scoutStallTimer = 0f;
                            _scoutStallAnchor = transform.position;
                        }
                    }
                    else
                    {
                        _scoutStallTimer = 0f;
                        _scoutStallAnchor = transform.position;
                    }

                    if (MoveTowards(_moveTarget, GameConfig.PathfinderMoveSpeed, dt, UnitActionAnim.Walk))
                    {
                        _phase = SubPhase.PerformAction;
                        _jobTimer = 0f;
                    }
                    return;
                }

                if (!_hasScoutTarget || _director.Fog.IsZoneExplored(Owner, _scoutTargetZone))
                {
                    _hasScoutTarget = false;
                    _phase = SubPhase.Idle;
                    return;
                }

                if (PlanarDist(transform.position, _scoutStallAnchor) < 0.45f)
                {
                    _scoutStallTimer += dt;
                    if (_scoutStallTimer >= 3.2f)
                    {
                        // Re-pick an alternate vantage point without allowing the scout to collapse back to zone center
                        _moveTarget = _director.Fog.ComputeBorderVantagePoint(_scoutFromZone, _scoutTargetZone, null);
                        _scoutStallTimer = 0f;
                        _scoutStallAnchor = transform.position;
                    }
                }
                else
                {
                    _scoutStallTimer = 0f;
                    _scoutStallAnchor = transform.position;
                }

                if (MoveTowards(_moveTarget, GameConfig.PathfinderMoveSpeed, dt, UnitActionAnim.Walk))
                {
                    _phase = SubPhase.PerformAction;
                    _jobTimer = 0f;
                }
                return;
            }

            if (_phase == SubPhase.PerformAction)
            {
                if (_isForaging)
                {
                    FaceTarget(_scoutLookTarget, dt);
                    _anim.SetAction(UnitActionAnim.ScoutInvestigate);
                    _jobTimer += dt;
                    if (_jobTimer >= GameConfig.PathfinderForageSearchDuration)
                    {
                        ResolveForageSearch(Random.value, Random.Range(0, 3));
                    }
                    return;
                }

                if (!_hasScoutTarget || _director.Fog.IsZoneExplored(Owner, _scoutTargetZone))
                {
                    _hasScoutTarget = false;
                    _phase = SubPhase.Idle;
                    return;
                }

                FaceTarget(_scoutLookTarget, dt);
                _anim.SetAction(UnitActionAnim.ScoutInvestigate);
                _jobTimer += dt;

                if (_jobTimer >= GameConfig.PathfinderInvestigateDuration)
                {
                    if (_director.Fog.RevealZone(Owner, _scoutTargetZone) && Owner == LocalFaction)
                    {
                        ToyAudioManager.Instance?.PlayZoneDiscovered(transform.position);
                        FloatingFeedback.SpawnText(transform.position + Vector3.up * 1.4f, $"Zone ({_scoutTargetZone.x},{_scoutTargetZone.y}) Explored!", Palette.AccentGold, 0.95f);
                        GameShellUI.Instance?.ShowToast($"Pathfinder revealed Zone ({_scoutTargetZone.x},{_scoutTargetZone.y})!", false);
                    }
                    _hasScoutTarget = false;
                    _phase = SubPhase.Idle;
                }
                return;
            }

            if (_phase == SubPhase.ReturnHome)
            {
                BuildingInstance hall = _director.GetTownHall(Owner);
                if (!_foragedResource.HasValue || hall == null || hall.IsDestroyed)
                {
                    ToyUnitFactory.SetCarriedVisual(_rig, null, UnitType.Pathfinder);
                    _foragedResource = null;
                    _isForaging = false;
                    _phase = SubPhase.Idle;
                    return;
                }

                if (MoveTowards(hall.GetFrontEntryPoint(), GameConfig.PathfinderMoveSpeed * 0.92f, dt, UnitActionAnim.Carry))
                {
                    ResourceType res = _foragedResource.Value;
                    int added = _director.DepositToKingdom(Owner, res, 1);
                    ToyUnitFactory.SetCarriedVisual(_rig, null, UnitType.Pathfinder);
                    ToyAudioManager.Instance?.PlayPickupBlip(hall.transform.position);
                    if (Owner == LocalFaction)
                    {
                        FloatingFeedback.SpawnText(
                            hall.transform.position + Vector3.up * 2.1f,
                            added > 0 ? $"+{added} {res} (Scout)" : "Storage Full",
                            added > 0 ? Palette.AccentGold : Palette.UiParchment,
                            0.9f);
                    }
                    _foragedResource = null;
                    _isForaging = false;
                    _phase = SubPhase.Idle;
                }
            }
        }

        public bool ResolveForageSearch(float roll01, int resourceIndex)
        {
            _forageCooldown = GameConfig.PathfinderForageInterval;
            if (GameConfig.TryRollPathfinderForage(roll01, resourceIndex, out ResourceType found))
            {
                _foragedResource = found;
                _isForaging = true;
                _phase = SubPhase.ReturnHome;
                ToyUnitFactory.SetCarriedVisual(_rig, found, UnitType.Pathfinder);
                if (Owner == LocalFaction)
                {
                    ToyAudioManager.Instance?.PlayPickupBlip(transform.position);
                    FloatingFeedback.SpawnText(transform.position + Vector3.up * 1.4f, $"Found 1 {found}!", Palette.AccentGold, 0.9f);
                }
                return true;
            }

            _foragedResource = null;
            _isForaging = false;
            _phase = SubPhase.Idle;
            ToyUnitFactory.SetCarriedVisual(_rig, null, UnitType.Pathfinder);
            if (Owner == LocalFaction)
            {
                FloatingFeedback.SpawnText(transform.position + Vector3.up * 1.4f, "Nothing found", Palette.UiParchment, 0.8f);
            }
            return false;
        }

        private Vector3 PickWildernessForageSpot()
        {
            DioramaWorldBuilder world = _director != null ? _director.World : null;
            if (world == null) return HomeBuilding.GetFrontEntryPoint();

            BuildingInstance hall = _director.GetTownHall(Owner);
            Vector3 hallPos = hall != null ? hall.transform.position : HomeBuilding.transform.position;

            for (int attempt = 0; attempt < 24; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float maxR = world.Topology != null ? world.Topology.SamplePlayableRadius(ang) - 3.5f : 38f;
                if (maxR < 8f) continue;

                float dist = Random.Range(6f, maxR);
                Vector3 cand = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                if (!world.IsInsidePlayableIsland(cand, 3.0f)) continue;
                if (world.IsInRiverWater(cand)) continue;
                if (world.IsBlockedByLandmark(cand, 1.2f, out _)) continue;
                if (_director.Fences != null && ZoneFenceSystem.IsPointInsideEnemyFence(new Vector2(cand.x, cand.z), Owner, _director.Fences.ActiveFences)) continue;
                if (attempt < 16 && PlanarDist(cand, hallPos) < 10f) continue;

                cand.y = world.SampleHeight(cand.x, cand.z);
                return cand;
            }

            return HomeBuilding.GetFrontEntryPoint();
        }

        private void UpdateSoldier(float dt)
        {
            // Clean finished assault & fence siege references
            if (AssignedAssault != null && (AssignedAssault.State == AssaultState.Completed || AssignedAssault.State == AssaultState.FailedCanceled))
            {
                AssignedAssault = null;
            }
            if (AssignedFenceSiege != null && AssignedFenceSiege.IsFinished)
            {
                AssignedFenceSiege = null;
            }

            if (AssignedAssault != null && _combatEnemy != null && _combatEnemy.AssignedAssault != AssignedAssault)
            {
                _combatEnemy = null;
            }

            // Acquire nearby enemy soldier to fight (assaults strictly fight locked roster opponents; idle patrols ignore active assault soldiers)
            if (_combatEnemy == null || !_combatEnemy.IsAlive)
            {
                _combatEnemy = AssignedAssault != null
                    ? _director.FindNearestAssaultOpponent(this, 18f)
                    : _director.FindNearestEnemySoldier(Owner, transform.position, 10f, true);
            }

            if (AssignedAssault == null && _combatEnemy != null && _director.Fences != null &&
                ZoneFenceSystem.IsPointInsideEnemyFence(new Vector2(_combatEnemy.transform.position.x, _combatEnemy.transform.position.z), Owner, _director.Fences.ActiveFences))
            {
                _combatEnemy = null;
            }

            if (_combatEnemy != null && _combatEnemy.IsAlive)
            {
                Vector3 midCombat = Vector3.Lerp(transform.position, _combatEnemy.transform.position, 0.5f);
                _director.NotifyCombatEvent(midCombat);

                float dist = PlanarDist(transform.position, _combatEnemy.transform.position);
                bool fenceBetween = _director.Fences != null && ZoneFenceSystem.IsBlockedByAnyFence(
                    new Vector2(transform.position.x, transform.position.z), Owner,
                    new Vector2(_combatEnemy.transform.position.x, _combatEnemy.transform.position.z), _combatEnemy.Owner,
                    _director.Fences.ActiveFences);
                if (dist > GameConfig.SoldierReach || fenceBetween)
                {
                    MoveTowards(_combatEnemy.transform.position, GameConfig.SoldierMoveSpeed, dt, UnitActionAnim.Walk);
                }
                else
                {
                    FaceTarget(_combatEnemy.transform.position, dt);
                    _anim.SetAction(UnitActionAnim.CombatSlash);
                    if (_attackCooldown <= 0f)
                    {
                        _attackCooldown = GameConfig.SoldierAttackCooldown;
                        float dmg = Random.Range(GameConfig.SoldierMinDamage, GameConfig.SoldierMaxDamage);
                        _combatEnemy.TakeDamage(dmg, transform.position);
                        ToyAudioManager.Instance?.PlaySwordClash(midCombat);
                        if (Random.value < 0.35f) ToyAudioManager.Instance?.PlayWarScream(transform.position);
                        FloatingFeedback.SpawnBurst(
                            midCombat + Vector3.up * 0.85f,
                            Palette.AccentGold, 6, 3.0f, 0.11f);
                    }
                }
                return;
            }

            // Gentle out-of-combat healing ONLY when idle in friendly territory and outside the post-damage cooldown
            if (Health < MaxHealth
                && AssignedAssault == null
                && AssignedFenceSiege == null
                && (Time.time - _lastDamagedTime) >= GameConfig.SoldierRegenDamageCooldownSeconds
                && _director.IsFactionArmyFed(Owner)
                && _director.Territory.GetOwnerAt(transform.position) == Owner)
            {
                Health = Mathf.Min(MaxHealth, Health + GameConfig.SoldierFriendlyZoneRegenPerSec * dt);
                UpdateSoldierHpBar();
            }
            else if (_hpBarRoot != null && _hpBarRoot.activeSelf)
            {
                _hpBarRoot.transform.rotation = Quaternion.identity;
            }

            // If assigned to an active assault (attacking or defending)
            if (AssignedAssault != null)
            {
                // Siege target: attackers demolish enemy tower before building; defenders demolish unfinished attacker tower on counter-capture
                BuildingInstance siegeTarget = null;
                if (_isAssaultAttacker && AssignedAssault.State == AssaultState.DestroyingEnemyTower)
                {
                    siegeTarget = AssignedAssault.EnemyControllingTower;
                }
                else if (!_isAssaultAttacker && AssignedAssault.State == AssaultState.EnemyDemolishingOurs)
                {
                    siegeTarget = AssignedAssault.TargetTower;
                }

                if (siegeTarget != null && !siegeTarget.IsDestroyed)
                {
                    float standOff = siegeTarget.Spec.FootprintRadius + 1.15f;
                    Vector3 toUnit = transform.position - siegeTarget.transform.position;
                    toUnit.y = 0f;
                    if (toUnit.sqrMagnitude < 0.01f) toUnit = Quaternion.Euler(0f, (_unitSeed % 6) * 60f, 0f) * Vector3.forward;
                    Vector3 attackPos = siegeTarget.transform.position + toUnit.normalized * standOff;

                    if (PlanarDist(transform.position, siegeTarget.transform.position) > standOff + 0.8f)
                    {
                        MoveTowards(attackPos, GameConfig.SoldierMoveSpeed, dt, UnitActionAnim.Walk);
                    }
                    else
                    {
                        FaceTarget(siegeTarget.transform.position, dt);
                        _anim.SetAction(UnitActionAnim.CombatSlash);
                        if (_attackCooldown <= 0f)
                        {
                            _attackCooldown = GameConfig.SoldierAttackCooldown;
                            float dmg = Random.Range(GameConfig.SoldierMinDamage, GameConfig.SoldierMaxDamage);
                            siegeTarget.TakeSiegeDamage(dmg, transform.position, out bool destroyed);
                            ToyAudioManager.Instance?.PlaySiegeImpact(siegeTarget.transform.position);
                            _director.NotifyCombatEvent(siegeTarget.transform.position);
                            if (destroyed)
                            {
                                _director.NotifyBuildingDemolished(siegeTarget);
                            }
                        }
                    }
                    return;
                }

                Vector3 rally = AssignedAssault.RallyPoint;
                Vector3 offset = Quaternion.Euler(0f, (_unitSeed % 6) * 60f, 0f) * Vector3.forward * 2.3f;
                Vector3 targetSpot = rally + offset;
                if (MoveTowards(targetSpot, GameConfig.SoldierMoveSpeed, dt, UnitActionAnim.Walk))
                {
                    _anim.SetAction(AssignedAssault.State == AssaultState.WonAwaitingBuild ? UnitActionAnim.Cheer : UnitActionAnim.Idle);
                }
                return;
            }

            // If assigned to breach an enemy Zone Fence
            if (AssignedFenceSiege != null && !AssignedFenceSiege.IsFinished && _director.Fences != null && _director.Fences.HasFence(AssignedFenceSiege.TargetZone))
            {
                Vector3 standOff = _director.Fences.GetNearestPerimeterAttackPoint(AssignedFenceSiege.TargetZone, transform.position, out Vector3 fenceHitPt);
                float distToHit = PlanarDist(transform.position, fenceHitPt);
                float maxSwingRange = GameConfig.FenceCollisionClearance + 1.85f;
                if (distToHit > maxSwingRange)
                {
                    MoveTowards(standOff, GameConfig.SoldierMoveSpeed, dt, UnitActionAnim.Walk);
                }
                else
                {
                    FaceTarget(fenceHitPt, dt);
                    _anim.SetAction(UnitActionAnim.CombatSlash);
                    if (_attackCooldown <= 0f)
                    {
                        _attackCooldown = GameConfig.SoldierAttackCooldown;
                        float dmg = Random.Range(GameConfig.SoldierMinDamage, GameConfig.SoldierMaxDamage);
                        _director.Fences.ApplyFenceSiegeDamage(AssignedFenceSiege.TargetZone, dmg, 0f, fenceHitPt, out bool destroyed);
                        ToyAudioManager.Instance?.PlaySiegeImpact(fenceHitPt);
                        _director.NotifyCombatEvent(fenceHitPt);
                        if (destroyed)
                        {
                            AssignedFenceSiege = null;
                        }
                    }
                }
                return;
            }

            // Idle defending soldiers sally to intercept enemy squads attacking one of our zone fences
            for (int i = 0; i < _director.ActiveFenceSieges.Count; i++)
            {
                ZoneFenceSiegeOperation oppSiege = _director.ActiveFenceSieges[i];
                if (oppSiege == null || oppSiege.IsFinished || oppSiege.Defender != Owner) continue;
                SettlerUnit firstAttacker = null;
                for (int k = 0; k < oppSiege.Attackers.Count; k++)
                {
                    if (oppSiege.Attackers[k] != null && oppSiege.Attackers[k].IsAlive)
                    {
                        firstAttacker = oppSiege.Attackers[k];
                        break;
                    }
                }
                if (firstAttacker == null) continue;
                if (PlanarDist(transform.position, firstAttacker.transform.position) <= 48f)
                {
                    MoveTowards(firstAttacker.transform.position, GameConfig.SoldierMoveSpeed, dt, UnitActionAnim.Walk);
                    return;
                }
            }

            // Idle patrol near Barracks / frontier Defense Tower / Town Hall
            BuildingInstance guardPost = _director.FindGuardPostForSoldier(Owner, _unitSeed);
            if (guardPost != null)
            {
                WanderNear(guardPost.GetFrontEntryPoint(), 3.8f, dt);
            }
            else
            {
                _anim.SetAction(UnitActionAnim.Idle);
            }
        }

        private void HandleAnimImpact(UnitActionAnim animType)
        {
            if (!IsAlive) return;
            switch (animType)
            {
                case UnitActionAnim.HammerBuild:
                    ToyAudioManager.Instance?.PlayHammer(transform.position);
                    if (_buildTarget != null)
                        FloatingFeedback.SpawnBurst(_buildTarget.transform.position + Vector3.up * 0.7f, Palette.TimberLight, 4, 2.2f, 0.09f);
                    break;
                case UnitActionAnim.SawBuild:
                    ToyAudioManager.Instance?.PlaySaw(transform.position);
                    break;
                case UnitActionAnim.ChopTree:
                    ToyAudioManager.Instance?.PlayAxeChop(transform.position);
                    if (_gatherNode != null) _gatherNode.HitVisualFeedback(transform.position);
                    break;
                case UnitActionAnim.MineStone:
                    ToyAudioManager.Instance?.PlayPickaxe(transform.position);
                    if (_gatherNode != null) _gatherNode.HitVisualFeedback(transform.position);
                    break;
                case UnitActionAnim.FarmWork:
                    ToyAudioManager.Instance?.PlayFarmSwish(transform.position);
                    FloatingFeedback.SpawnBurst(transform.position + transform.forward * 0.6f + Vector3.up * 0.4f, Palette.WheatGold, 6, 2.4f, 0.10f);
                    break;
                case UnitActionAnim.FishCast:
                    ToyAudioManager.Instance?.PlayFishingCast(transform.position);
                    if (_fishTarget != null) _fishTarget.TriggerSplash(transform.position);
                    break;
                case UnitActionAnim.FishReel:
                    ToyAudioManager.Instance?.PlayFishingReel(transform.position);
                    if (_fishTarget != null) _fishTarget.TriggerSplash(transform.position);
                    break;
                case UnitActionAnim.CombatParry:
                    ToyAudioManager.Instance?.PlayShieldParry(transform.position);
                    break;
            }
        }

        private static float PlanarDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Last-resort recovery when a walker has made no progress for several seconds (wedged between a building,
        /// a fence, the coastline or the river): hops to the nearest free spot that has a clear line toward the goal.
        /// </summary>
        private bool TryEscapeWedge(Vector3 goal)
        {
            DioramaWorldBuilder world = _director != null ? _director.World : null;
            if (world == null || world.IsOnBridge(transform.position, out _, out _)) return false;

            IReadOnlyList<BuildingObstacle> obstacles = _director.GetBuildingObstacles();
            Vector2 cur = new Vector2(transform.position.x, transform.position.z);
            Vector2 goal2 = new Vector2(goal.x, goal.z);
            float mySide = world.GetRiverSignedDistance(transform.position);

            bool found = false;
            float bestScore = float.MaxValue;
            Vector3 best = transform.position;
            for (int ring = 0; ring < 3 && !found; ring++)
            {
                float dist = 1.5f + ring * 1.2f;
                for (int k = 0; k < 16; k++)
                {
                    float ang = k * (Mathf.PI * 2f / 16f);
                    Vector2 c2 = cur + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                    Vector3 c3 = new Vector3(c2.x, transform.position.y, c2.y);
                    if (!world.IsInsidePlayableIsland(c3, 1.8f)) continue;
                    if (world.IsInRiverWater(c3)) continue;
                    if (world.GetRiverSignedDistance(c3) * mySide < 0f) continue;
                    if (ZoneFenceSystem.IsPointInsideAnyBuilding(c2, obstacles, 0.55f)) continue;
                    if (_director.Fences != null)
                    {
                        if (ZoneFenceSystem.IsBlockedByAnyFence(cur, Owner, c2, Owner, _director.Fences.ActiveFences)) continue;
                        if (ZoneFenceSystem.ResolvePointOffFence(c2, Owner, _director.Fences.ActiveFences, out _)) continue;
                    }

                    float score = Vector2.Distance(c2, goal2);
                    Vector2 ahead = c2 + (goal2 - c2).normalized * 5f;
                    for (int o = 0; obstacles != null && o < obstacles.Count; o++)
                    {
                        if (ZoneFenceSystem.DistancePointToSegment(obstacles[o].CenterXZ, c2, ahead) < obstacles[o].Radius + 0.3f) { score += 60f; break; }
                    }
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = c3;
                        found = true;
                    }
                }
            }

            if (!found) return false;
            _avoidSign = -_avoidSign;
            best.y = world.SampleWalkHeight(best.x, best.z);
            transform.position = best;
            _stuckTimer = 0f;
            _stuckAnchorPos = best;
            return true;
        }

        public bool StepMoveTowardsForTest(Vector3 target, float speed, float dt)
        {
            return MoveTowards(target, speed, dt, UnitActionAnim.Walk);
        }

        private bool IsPositionClearForNormalCollision(Vector3 pos)
        {
            if (_director == null) return true;
            if (_director.World != null && _director.World.IsInRiverWater(pos)) return false;

            Vector2 pos2 = new Vector2(pos.x, pos.z);
            if (ZoneFenceSystem.IsPointInsideAnyBuilding(pos2, _director.GetBuildingObstacles(), 0.25f)) return false;
            if (_director.Fences != null && ZoneFenceSystem.ResolvePointOffFence(pos2, Owner, _director.Fences.ActiveFences, out _)) return false;
            return true;
        }

        private bool MoveTowards(Vector3 target, float speed, float dt, UnitActionAnim moveAnim)
        {
            Vector3 rawTarget = target;
            if (_director != null)
            {
                if (_director.World != null && _director.World.IsInRiverWater(target))
                {
                    float tSide = _director.World.GetRiverSignedDistance(target);
                    Vector3 dry = _director.World.ClampOutOfRiverWater(target, tSide >= 0f ? 1f : -1f);
                    dry.y = target.y;
                    target = dry;
                }

                if (!_collisionBypass.IsBypassing)
                {
                    IReadOnlyList<BuildingObstacle> initialObs = _director.GetBuildingObstacles();
                    if (initialObs != null && initialObs.Count > 0 &&
                        ZoneFenceSystem.ResolveBuildingCollision(
                            new Vector2(transform.position.x, transform.position.z),
                            new Vector2(target.x, target.z),
                            initialObs,
                            out Vector2 safeTarget2))
                    {
                        target = new Vector3(safeTarget2.x, target.y, safeTarget2.y);
                    }

                    if (_director.Fences != null &&
                        ZoneFenceSystem.ResolvePointOffFence(
                            new Vector2(target.x, target.z),
                            Owner,
                            _director.Fences.ActiveFences,
                            out Vector2 safeFenceTarget2))
                    {
                        target = new Vector3(safeFenceTarget2.x, target.y, safeFenceTarget2.y);
                    }
                }
            }

            Vector3 toFinal = target - transform.position;
            toFinal.y = 0f;
            if (toFinal.magnitude <= 0.35f ||
                (toFinal.magnitude <= 1.1f && (_noProgressTimer >= 1.2f || (_collisionBypass.IsBypassing && _collisionBypass.BypassElapsed >= 0.5f))))
            {
                _collisionBypass.Reset(transform.position);
                _anim.SetVelocityHint(0f, 0f);
                return true;
            }

            bool ignoringCollisions = _collisionBypass.Advance(transform.position, dt, IsPositionClearForNormalCollision(transform.position));
            if (_collisionBypass.JustFlippedAvoidSign)
            {
                _avoidSign = -_avoidSign;
            }

            if (PlanarDist(transform.position, _noProgressAnchor) < 0.6f)
            {
                _noProgressTimer += dt;
                if (!ignoringCollisions && _noProgressTimer >= 4.0f)
                {
                    _noProgressTimer = 0f;
                    TryEscapeWedge(target);
                    _noProgressAnchor = transform.position;
                }
            }
            else
            {
                _noProgressAnchor = transform.position;
                _noProgressTimer = 0f;
                _stallCornerSwitched = false;
            }

            if (PlanarDist(transform.position, _stuckAnchorPos) < 0.45f)
            {
                _stuckTimer += dt;
            }
            else
            {
                _stuckAnchorPos = transform.position;
                _stuckTimer = 0f;
            }

            DioramaWorldBuilder world = _director != null ? _director.World : null;
            Vector3 prevPos = transform.position;
            Vector3 navTarget = target;
            float mySide = 0f;
            float sepWeight = ignoringCollisions ? 0f : 0.85f;
            bool lockBridgeDeck = false;
            BridgeInfo crossingBridge = default;

            if (world != null)
            {
                mySide = world.GetRiverSignedDistance(transform.position);
                float targetSide = world.GetRiverSignedDistance(target);

                if (world.IsOnBridge(transform.position, out _, out BridgeInfo activeBridge))
                {
                    sepWeight = 0f;
                    bool wantRed = Mathf.Abs(targetSide) >= 0.4f
                        ? (targetSide > 0f)
                        : (Vector3.Dot(transform.position - activeBridge.Center, activeBridge.CrossDir) >= 0f);
                    float along = Vector3.Dot(transform.position - activeBridge.Center, activeBridge.CrossDir);
                    bool stillCrossing = wantRed
                        ? (along < activeBridge.HalfLength - 0.20f)
                        : (along > -(activeBridge.HalfLength - 0.20f));
                    if (stillCrossing)
                    {
                        navTarget = wantRed ? activeBridge.RedBankEntry : activeBridge.BlueBankEntry;
                        lockBridgeDeck = !ignoringCollisions;
                        crossingBridge = activeBridge;
                    }
                }
                else if ((mySide < 0f && targetSide > 0f) || (mySide > 0f && targetSide < 0f))
                {
                    BridgeInfo bridge = world.FindBestBridge(transform.position, target);
                    Vector3 entry = mySide < 0f ? bridge.BlueBankEntry : bridge.RedBankEntry;
                    Vector3 exit = mySide < 0f ? bridge.RedBankEntry : bridge.BlueBankEntry;

                    Vector3 rel = transform.position - bridge.Center;
                    rel.y = 0f;
                    float sideOff = Mathf.Abs(Vector3.Dot(rel, bridge.RiverDir));
                    float alongSigned = Vector3.Dot(rel, bridge.CrossDir);
                    float alongOff = Mathf.Abs(alongSigned);
                    float entryDist = PlanarDist(transform.position, entry);
                    bool onStartingSide = (mySide < 0f && alongSigned < 0f) || (mySide > 0f && alongSigned > 0f);
                    bool onEntrySide = (mySide < 0f && alongSigned <= 0.5f) || (mySide > 0f && alongSigned >= -0.5f);

                    if (ignoringCollisions)
                    {
                        navTarget = (onStartingSide && PlanarDist(transform.position, bridge.Center) > 1.2f)
                            ? bridge.Center
                            : exit;
                        sepWeight = 0f;
                        lockBridgeDeck = false;
                    }
                    else if (entryDist <= 1.35f || (onEntrySide && sideOff <= 1.25f && alongOff <= bridge.HalfLength + 0.85f))
                    {
                        if (sideOff > bridge.HalfWidth * 0.65f && onStartingSide)
                        {
                            navTarget = bridge.Center;
                        }
                        else
                        {
                            navTarget = exit;
                        }
                        sepWeight = 0f;
                    }
                    else
                    {
                        navTarget = entry;
                        sepWeight = entryDist <= 5.5f ? 0.20f : 0.65f;
                    }
                }

                // Recover immediately if a settler wedges against an abutment, corner, or crowd near the river
                if (_stuckTimer >= 2.2f && Mathf.Abs(mySide) < 5.0f)
                {
                    bool crossNeeded = (mySide < 0f && targetSide > 0f) || (mySide > 0f && targetSide < 0f);
                    if (lockBridgeDeck || crossNeeded)
                    {
                        BridgeInfo recBridge = lockBridgeDeck ? crossingBridge : world.FindBestBridge(transform.position, target);
                        float along = Mathf.Clamp(Vector3.Dot(transform.position - recBridge.Center, recBridge.CrossDir), -recBridge.HalfLength + 0.4f, recBridge.HalfLength - 0.4f);
                        Vector3 recPos = recBridge.Center + recBridge.CrossDir * along;
                        recPos.y = world.SampleWalkHeight(recPos.x, recPos.z);
                        transform.position = recPos;
                        navTarget = (targetSide >= 0f) ? recBridge.RedBankEntry : recBridge.BlueBankEntry;
                    }
                    else
                    {
                        float prefSign = mySide >= 0f ? 1f : -1f;
                        BridgeInfo nearBridge = world.FindBestBridge(transform.position, target);
                        Vector3 outDir = nearBridge.CrossDir.sqrMagnitude > 0.01f ? nearBridge.CrossDir : Vector3.forward;
                        Vector3 recPos = world.ClampOutOfRiverWater(transform.position + outDir * (prefSign * 1.4f), prefSign);
                        if (Mathf.Abs(world.GetRiverSignedDistance(recPos)) < 2.8f)
                        {
                            recPos += outDir * (prefSign * 2.2f);
                        }
                        recPos = world.ClampInsidePlayableIsland(recPos, 1.4f);
                        recPos.y = world.SampleWalkHeight(recPos.x, recPos.z);
                        transform.position = recPos;
                    }
                    _stuckTimer = 0f;
                    _stuckAnchorPos = transform.position;
                }
            }

            if (!ignoringCollisions && !lockBridgeDeck && _director != null && _director.Fences != null && _director.Territory != null)
            {
                Vector2Int myZone = _director.Territory.WorldToZone(transform.position);
                Vector2Int navZone = _director.Territory.WorldToZone(navTarget);
                if (_director.Fences.TryFindBestGateWaypoint(transform.position, navTarget, Owner, myZone, navZone, out Vector3 gateWp, out bool insideGate))
                {
                    navTarget = gateWp;
                    _dbgNav = gateWp;
                    _dbgNote = insideGate ? "gateExitAperture" : "gateEntryApproach";
                    if (insideGate)
                    {
                        sepWeight = 0f;
                    }
                }
            }
            else if (ignoringCollisions)
            {
                _dbgNav = navTarget;
                _dbgNote = "collisionBypass";
            }

            Vector3 toNav = navTarget - transform.position;
            toNav.y = 0f;
            if (toNav.sqrMagnitude < 0.0004f) toNav = toFinal;
            Vector3 dir = toNav.normalized;

            if (!ignoringCollisions && !lockBridgeDeck && _director != null)
            {
                IReadOnlyList<BuildingObstacle> obstacles = _director.GetBuildingObstacles();
                if (obstacles != null && obstacles.Count > 0)
                {
                    Vector2 avoidedDir = ZoneFenceSystem.ComputeBuildingAvoidDirection(
                        new Vector2(transform.position.x, transform.position.z),
                        new Vector2(dir.x, dir.z),
                        new Vector2(navTarget.x, navTarget.z),
                        obstacles,
                        _avoidSign);
                    if (avoidedDir.sqrMagnitude > 0.0001f)
                    {
                        dir = new Vector3(avoidedDir.x, 0f, avoidedDir.y);
                    }
                }
            }

            // Soft separation from other units so settlers flow smoothly without pushing off bridges
            Vector3 steer = sepWeight > 0f ? dir + _director.ComputeSeparationVector(this) * sepWeight : dir;
            steer.y = 0f;
            if (steer.sqrMagnitude < 0.01f) steer = dir;
            steer.Normalize();

            Vector3 nextPos = transform.position + steer * (speed * dt);
            Vector2 prev2 = new Vector2(prevPos.x, prevPos.z);
            Vector2 next2 = new Vector2(nextPos.x, nextPos.z);

            if (ignoringCollisions)
            {
                // Security exploit guard: do not let units phase into an intact enemy-fenced zone when attacking a target strictly inside it
                if (_director != null && _director.Fences != null)
                {
                    Vector2 rawTarget2 = new Vector2(rawTarget.x, rawTarget.z);
                    if (ZoneFenceSystem.IsPointInsideEnemyFence(rawTarget2, Owner, _director.Fences.ActiveFences) &&
                        !ZoneFenceSystem.IsPointInsideEnemyFence(prev2, Owner, _director.Fences.ActiveFences) &&
                        ZoneFenceSystem.ResolveFenceCollision(prev2, next2, Owner, _director.Fences.ActiveFences, GameConfig.FenceCollisionClearance, out Vector2 enemyBlocked2, GameConfig.OwnerFenceCollisionClearance))
                    {
                        nextPos.x = enemyBlocked2.x;
                        nextPos.z = enemyBlocked2.y;
                    }
                }

                if (world != null)
                {
                    nextPos = world.ClampInsidePlayableIsland(nextPos, 1.4f);
                    nextPos.y = world.SampleWalkHeight(nextPos.x, nextPos.z);
                }
                else
                {
                    nextPos.x = Mathf.Clamp(nextPos.x, -GameConfig.PlayableHalfExtent, GameConfig.PlayableHalfExtent);
                    nextPos.z = Mathf.Clamp(nextPos.z, -GameConfig.PlayableHalfExtent, GameConfig.PlayableHalfExtent);
                    nextPos.y = 0f;
                }
            }
            else if (world != null)
            {
                if (lockBridgeDeck)
                {
                    Vector3 bRel = nextPos - crossingBridge.Center;
                    bRel.y = 0f;
                    float alongB = Vector3.Dot(bRel, crossingBridge.CrossDir);
                    float maxLat = Mathf.Max(0.4f, crossingBridge.HalfWidth - 0.18f);
                    float latB = Mathf.Clamp(Vector3.Dot(bRel, crossingBridge.RiverDir), -maxLat, maxLat);
                    nextPos = crossingBridge.Center + crossingBridge.CrossDir * alongB + crossingBridge.RiverDir * latB;
                }
                else if (_director != null)
                {
                    IReadOnlyList<BuildingObstacle> obstacles = _director.GetBuildingObstacles();
                    if (_director.Fences != null)
                    {
                        if (_director.Fences.ResolveAllCollisions(prev2, next2, Owner, obstacles, out Vector2 resolved2))
                        {
                            if ((resolved2 - prev2).sqrMagnitude < 0.0004f)
                            {
                                Vector2 tangent = new Vector2(-steer.z, steer.x);
                                Vector2 toNav2 = new Vector2(navTarget.x - prev2.x, navTarget.z - prev2.y);
                                if (Vector2.Dot(tangent, toNav2) < 0f) tangent = -tangent;
                                _director.Fences.ResolveAllCollisions(prev2, prev2 + tangent * (speed * dt * 0.7f), Owner, obstacles, out resolved2);
                            }
                            nextPos.x = resolved2.x;
                            nextPos.z = resolved2.y;
                        }
                    }
                    else if (ZoneFenceSystem.ResolveBuildingCollision(prev2, next2, obstacles, out Vector2 resolvedBldg))
                    {
                        nextPos.x = resolvedBldg.x;
                        nextPos.z = resolvedBldg.y;
                    }
                }
                nextPos = world.ClampInsidePlayableIsland(nextPos, 1.4f);
                nextPos = world.ClampOutOfRiverWater(nextPos, mySide);
                nextPos.y = world.SampleWalkHeight(nextPos.x, nextPos.z);
            }
            else
            {
                if (_director != null)
                {
                    IReadOnlyList<BuildingObstacle> obstacles = _director.GetBuildingObstacles();
                    if (_director.Fences != null && _director.Fences.ResolveAllCollisions(prev2, next2, Owner, obstacles, out Vector2 resolved2))
                    {
                        nextPos.x = resolved2.x;
                        nextPos.z = resolved2.y;
                    }
                    else if (ZoneFenceSystem.ResolveBuildingCollision(prev2, next2, obstacles, out Vector2 resolvedBldg))
                    {
                        nextPos.x = resolvedBldg.x;
                        nextPos.z = resolvedBldg.y;
                    }
                }
                nextPos.x = Mathf.Clamp(nextPos.x, -GameConfig.PlayableHalfExtent, GameConfig.PlayableHalfExtent);
                nextPos.z = Mathf.Clamp(nextPos.z, -GameConfig.PlayableHalfExtent, GameConfig.PlayableHalfExtent);
                nextPos.y = 0f;
            }

            transform.position = nextPos;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(steer), dt * 10f);
            _anim.SetAction(moveAnim);
            _anim.SetVelocityHint(1f, 0f);
            return false;
        }

        private void WanderNear(Vector3 anchor, float radius, float dt)
        {
            if (_patrolWait > 0f)
            {
                _patrolWait -= dt;
                _anim.SetAction(UnitActionAnim.Idle);
                return;
            }

            if (PlanarDist(transform.position, _moveTarget) < 0.5f || _moveTarget == Vector3.zero)
            {
                DioramaWorldBuilder world = _director != null ? _director.World : null;
                float anchorSide = world != null ? world.GetRiverSignedDistance(anchor) : 0f;
                _moveTarget = anchor;

                for (int attempt = 0; attempt < 8; attempt++)
                {
                    Vector2 rnd = Random.insideUnitCircle * radius;
                    Vector3 cand = anchor + new Vector3(rnd.x, 0f, rnd.y);
                    if (world != null)
                    {
                        cand = world.ClampInsidePlayableIsland(cand, 1.6f);
                        cand = world.ClampOutOfRiverWater(cand, anchorSide);
                        if (Mathf.Abs(anchorSide) > 0.1f && world.GetRiverSignedDistance(cand) * anchorSide < 0f) continue;
                        cand.y = world.SampleWalkHeight(cand.x, cand.z);
                    }
                    else
                    {
                        cand.x = Mathf.Clamp(cand.x, -GameConfig.PlayableHalfExtent, GameConfig.PlayableHalfExtent);
                        cand.z = Mathf.Clamp(cand.z, -GameConfig.PlayableHalfExtent, GameConfig.PlayableHalfExtent);
                        cand.y = 0f;
                    }
                    Vector2 cand2 = new Vector2(cand.x, cand.z);
                    if (_director != null && ZoneFenceSystem.IsPointInsideAnyBuilding(cand2, _director.GetBuildingObstacles(), 0.25f)) continue;
                    if (_director?.Fences != null && ZoneFenceSystem.IsPointInsideEnemyFence(cand2, Owner, _director.Fences.ActiveFences)) continue;
                    _moveTarget = cand;
                    break;
                }
                _patrolWait = Random.Range(1.8f, 3.6f);
                return;
            }

            if (MoveTowards(_moveTarget, GameConfig.WorkerMoveSpeed * 0.55f, dt, UnitActionAnim.Walk))
            {
                _patrolWait = Random.Range(2.0f, 4.0f);
            }
        }

        private void FaceTarget(Vector3 target, float dt)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d.normalized), dt * 12f);
            }
        }
    }
}
