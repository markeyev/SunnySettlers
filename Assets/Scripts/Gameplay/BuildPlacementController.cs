using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Interactive building placement tool with translucent 3D toy preview,
    /// territory-radius ring, and distinct Enemy-Land Assault visual indicator.
    /// </summary>
    public class BuildPlacementController : MonoBehaviour
    {
        public BuildingType? SelectedType { get; private set; }
        public bool IsDemolishMode { get; private set; }
        public bool IsFenceMode { get; private set; }
        public string HoverStatusText { get; private set; } = "";
        public bool HoverIsValid { get; private set; }
        public bool HoverIsAssault { get; private set; }

        public string InspectTitle { get; private set; } = "";
        public string InspectDetail { get; private set; } = "";
        public Color InspectAccent { get; private set; } = Palette.AccentGold;
        public Vector2 InspectScreenPos { get; private set; }
        public bool HasWorldInspect => !string.IsNullOrEmpty(InspectTitle);

        public System.Func<BuildingType, Vector3, bool> OnCustomPlaceRequest;
        public System.Func<BuildingInstance, bool> OnCustomDemolishRequest;
        public System.Func<Vector2Int, bool> OnCustomBuildFenceRequest;
        public System.Func<Vector2Int, bool> OnCustomSiegeFenceRequest;

        private Faction LocalFaction => _director != null ? _director.LocalFaction : Faction.Blue;

        private SettlementDirector _director;
        private Camera _cam;
        private GameObject _previewRoot;
        private GameObject _rangeRing;
        private GameObject _demolishRing;
        private Renderer[] _previewRenderers;
        private Material _validMat;
        private Material _assaultMat;
        private Material _invalidMat;
        private Plane _groundPlane = new Plane(Vector3.up, Vector3.zero);
        private int _selectedFrame = -1;
        private Vector2? _pointerOverride;
        private Vector2 _lastHoverScreenPos;
        private float _lastHoverEvalTime = -99f;
        private Vector2? _lastPointerOverride;
        private bool _hoverCacheValid;
        private readonly RaycastHit[] _hoverHitBuffer = new RaycastHit[16];
        private PointerEventData _uiPointerData;
        private readonly System.Collections.Generic.List<RaycastResult> _uiRaycastResults = new System.Collections.Generic.List<RaycastResult>(8);

        private bool TryRaycastGround(Ray ray, out Vector3 hitPos)
        {
            World.DioramaWorldBuilder world = _director != null ? _director.World : null;
            GameObject groundObj = world != null ? world.GroundObject : null;
            if (groundObj != null)
            {
                MeshCollider mc = groundObj.GetComponent<MeshCollider>();
                if (mc != null && mc.Raycast(ray, out RaycastHit hit, 420f))
                {
                    hitPos = hit.point;
                    return true;
                }
            }

            if (_groundPlane.Raycast(ray, out float enter))
            {
                hitPos = ray.GetPoint(enter);
                hitPos.y = world != null ? world.SampleHeight(hitPos.x, hitPos.z) : 0f;
                return true;
            }

            hitPos = Vector3.zero;
            return false;
        }

        private static float PlanarDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public void SetPointerOverride(Vector2? screenPos) => _pointerOverride = screenPos;

        public void Initialize(SettlementDirector director)
        {
            _director = director;
            _cam = Camera.main;

            _validMat = Palette.GetTransparent("GhostValid", new Color(Palette.ValidMint.r, Palette.ValidMint.g, Palette.ValidMint.b, 0.55f));
            _assaultMat = Palette.GetTransparent("GhostAssault", new Color(Palette.AccentGold.r, Palette.AccentGold.g, Palette.AccentGold.b, 0.62f));
            _invalidMat = Palette.GetTransparent("GhostInvalid", new Color(Palette.AlertCoral.r, Palette.AlertCoral.g, Palette.AlertCoral.b, 0.45f));
        }

        public void SelectBuilding(BuildingType? type)
        {
            if (type.HasValue)
            {
                SetDemolishMode(false);
                SetFenceMode(false);
                _hoverCacheValid = false;
            }
            SelectedType = type;
            _selectedFrame = Time.frameCount;
            ClearPreview();

            if (!type.HasValue)
            {
                if (!IsDemolishMode && !IsFenceMode) HoverStatusText = "";
                return;
            }

            _previewRoot = new GameObject($"Preview_{type.Value}");
            BuildingVisualRefs refs = ToyBuildingFactory.Build(type.Value, LocalFaction, _previewRoot.transform);
            ToyBuildingFactory.SetVisibleStage(refs, BuildingState.Complete, 1f);
            foreach (ParticleSystem ps in _previewRoot.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.gameObject.SetActive(false);
            }

            BuildingSpec spec = GameConfig.GetSpec(type.Value);
            ToyBuildingFactory.AddPart(
                _previewRoot.transform,
                PrimitiveType.Cylinder,
                "FootprintPreviewRing",
                new Vector3(0f, 0.03f, 0f),
                new Vector3(spec.FootprintRadius * 2f, 0.02f, spec.FootprintRadius * 2f),
                Vector3.zero,
                _validMat);

            if (spec.TerritoryRadius > 0.1f)
            {
                _rangeRing = ToyBuildingFactory.AddPart(
                    _previewRoot.transform,
                    PrimitiveType.Cylinder,
                    "TerritoryPreviewRing",
                    new Vector3(0f, 0.04f, 0f),
                    new Vector3(spec.TerritoryRadius * 2f, 0.02f, spec.TerritoryRadius * 2f),
                    Vector3.zero,
                    _validMat);
            }

            _previewRenderers = _previewRoot.GetComponentsInChildren<Renderer>(true);
        }

        public void SetDemolishMode(bool enabled)
        {
            if (enabled)
            {
                SelectedType = null;
                SetFenceMode(false);
                ClearPreview();
                _hoverCacheValid = false;
            }
            IsDemolishMode = enabled;
            _selectedFrame = Time.frameCount;

            if (!enabled)
            {
                if (_demolishRing != null) _demolishRing.SetActive(false);
                if (!IsFenceMode)
                {
                    HoverStatusText = "";
                    HoverIsValid = false;
                    HoverIsAssault = false;
                }
            }
            else
            {
                EnsureDemolishRing();
                HoverStatusText = "REMOVE MODE: Click your house or Defense Tower (Esc / Right-click exits)";
            }
        }

        public void ToggleDemolishMode()
        {
            SetDemolishMode(!IsDemolishMode);
        }

        public void SetFenceMode(bool enabled)
        {
            if (enabled)
            {
                SelectedType = null;
                SetDemolishMode(false);
                ClearPreview();
                _hoverCacheValid = false;
            }
            IsFenceMode = enabled;
            _selectedFrame = Time.frameCount;

            if (!enabled)
            {
                if (!IsDemolishMode)
                {
                    HoverStatusText = "";
                    HoverIsValid = false;
                    HoverIsAssault = false;
                }
            }
            else
            {
                HoverStatusText = "FENCE MODE: Click your zone to fortify (8-18W) or enemy fence to breach (Esc exits)";
            }
        }

        public void ToggleFenceMode()
        {
            SetFenceMode(!IsFenceMode);
        }

        private void EnsureDemolishRing()
        {
            if (_demolishRing != null) return;
            _demolishRing = ToyBuildingFactory.AddPart(
                null,
                PrimitiveType.Cylinder,
                "DemolishSelectRing",
                Vector3.zero,
                new Vector3(5.4f, 0.04f, 5.4f),
                Vector3.zero,
                _invalidMat);
            _demolishRing.SetActive(false);
        }

        private void ClearPreview()
        {
            if (_previewRoot != null)
            {
                Destroy(_previewRoot);
                _previewRoot = null;
                _previewRenderers = null;
                _rangeRing = null;
            }
        }

        private void Update()
        {
            if (GameManager.Instance != null &&
                (GameManager.Instance.State != GameState.Playing ||
                 GameManager.Instance.IsLocalLiveMenuOpen ||
                 GameManager.Instance.IsDedicatedServer))
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                if (_demolishRing != null) _demolishRing.SetActive(false);
                ClearWorldInspect();
                _hoverCacheValid = false;
                return;
            }

            HandleHotkeys();

            Mouse mouse = Mouse.current;
            if (_director == null || (mouse == null && !_pointerOverride.HasValue))
            {
                ClearWorldInspect();
                _hoverCacheValid = false;
                return;
            }

            if (_cam == null) _cam = Camera.main;
            if (_cam == null)
            {
                ClearWorldInspect();
                _hoverCacheValid = false;
                return;
            }

            Vector2 screenPos = _pointerOverride ?? mouse.position.ReadValue();

            if (!SelectedType.HasValue && !IsDemolishMode && !IsFenceMode)
            {
                if (_demolishRing != null) _demolishRing.SetActive(false);
                HoverStatusText = "";
                InspectScreenPos = screenPos;

                bool pointerMoved = (screenPos - _lastHoverScreenPos).sqrMagnitude > 4f;
                bool overrideChanged = _pointerOverride != _lastPointerOverride;
                bool intervalElapsed = (Time.unscaledTime - _lastHoverEvalTime) >= 0.1f;
                if (!_hoverCacheValid || overrideChanged || pointerMoved || intervalElapsed)
                {
                    _lastHoverScreenPos = screenPos;
                    _lastHoverEvalTime = Time.unscaledTime;
                    _lastPointerOverride = _pointerOverride;
                    _hoverCacheValid = true;
                    UpdateWorldHoverInspect(screenPos);
                }

                // Direct click on an explored enemy fenced zone (when idle) dispatches Soldiers to breach it
                bool idleClickLeft = mouse != null && mouse.leftButton.wasPressedThisFrame && Time.frameCount != _selectedFrame;
                if (idleClickLeft && (EventSystem.current == null || !IsScreenPosOverUI(screenPos)))
                {
                    TryIdleClickEnemyFence(screenPos);
                }
                return;
            }

            ClearWorldInspect();
            _hoverCacheValid = false;

            if ((mouse != null && mouse.rightButton.wasPressedThisFrame) || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                SelectBuilding(null);
                SetDemolishMode(false);
                SetFenceMode(false);
                return;
            }

            if (EventSystem.current != null && IsScreenPosOverUI(screenPos))
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                if (_demolishRing != null) _demolishRing.SetActive(false);
                if (!IsDemolishMode && !IsFenceMode) HoverStatusText = "";
                return;
            }

            bool clickLeft = mouse != null && mouse.leftButton.wasPressedThisFrame && Time.frameCount != _selectedFrame;
            if (IsDemolishMode)
            {
                TryProcessDemolishAt(screenPos, clickLeft);
            }
            else if (IsFenceMode)
            {
                TryProcessFenceModeAt(screenPos, clickLeft);
            }
            else
            {
                TryProcessPointerAt(screenPos, clickLeft);
            }
        }

        private void ClearWorldInspect()
        {
            InspectTitle = "";
            InspectDetail = "";
        }

        public void UpdateWorldHoverInspect(Vector2 screenPos)
        {
            ClearWorldInspect();
            InspectScreenPos = screenPos;
            if (_director == null) return;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;
            if (EventSystem.current != null && IsScreenPosOverUI(screenPos)) return;

            Ray ray = _cam.ScreenPointToRay(screenPos);
            BuildingInstance hoveredBuilding = null;
            World.ResourceNode hoveredStone = null;
            World.FishShoalNode hoveredFish = null;
            World.FertileFieldNode hoveredField = null;
            float bestBuildingDist = float.MaxValue;
            float bestStoneDist = float.MaxValue;
            float bestFishDist = float.MaxValue;
            float bestFieldDist = float.MaxValue;

            int hitCount = Physics.RaycastNonAlloc(ray, _hoverHitBuffer, 300f);
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _hoverHitBuffer[i];
                Collider col = hit.collider;
                if (col == null) continue;

                BuildingInstance b = col.GetComponentInParent<BuildingInstance>();
                if (b != null && !b.IsDestroyed && hit.distance < bestBuildingDist)
                {
                    bestBuildingDist = hit.distance;
                    hoveredBuilding = b;
                    continue;
                }

                World.ResourceNode rn = col.GetComponentInParent<World.ResourceNode>();
                if (rn != null && rn.Type == ResourceType.Stone && hit.distance < bestStoneDist)
                {
                    bestStoneDist = hit.distance;
                    hoveredStone = rn;
                    continue;
                }

                World.FishShoalNode fn = col.GetComponentInParent<World.FishShoalNode>();
                if (fn != null && hit.distance < bestFishDist)
                {
                    bestFishDist = hit.distance;
                    hoveredFish = fn;
                    continue;
                }

                World.FertileFieldNode ff = col.GetComponentInParent<World.FertileFieldNode>();
                if (ff != null && hit.distance < bestFieldDist)
                {
                    bestFieldDist = hit.distance;
                    hoveredField = ff;
                }
            }

            // Ground-plane proximity fallback so edges of buildings, stones, fish shoals & fields inspect smoothly
            if (hoveredBuilding == null && hoveredStone == null && hoveredFish == null && hoveredField == null && TryRaycastGround(ray, out Vector3 hitPos))
            {
                float bestProx = float.MaxValue;
                for (int i = 0; i < _director.Buildings.Count; i++)
                {
                    BuildingInstance b = _director.Buildings[i];
                    if (b == null || b.IsDestroyed) continue;
                    float d = PlanarDist(hitPos, b.transform.position);
                    if (d <= b.Spec.FootprintRadius + 0.6f && d < bestProx)
                    {
                        bestProx = d;
                        hoveredBuilding = b;
                    }
                }
                if (hoveredBuilding == null && _director.World != null)
                {
                    float bestStoneProx = float.MaxValue;
                    var stones = _director.World.StoneNodes;
                    for (int i = 0; i < stones.Count; i++)
                    {
                        World.ResourceNode rn = stones[i];
                        if (rn == null) continue;
                        float d = PlanarDist(hitPos, rn.transform.position);
                        if (d <= 1.65f && d < bestStoneProx)
                        {
                            bestStoneProx = d;
                            hoveredStone = rn;
                        }
                    }

                    if (hoveredStone == null)
                    {
                        float bestFieldProx = float.MaxValue;
                        var fields = _director.World.FertileFields;
                        for (int i = 0; i < fields.Count; i++)
                        {
                            World.FertileFieldNode ff = fields[i];
                            if (ff == null) continue;
                            float d = PlanarDist(hitPos, ff.Center);
                            if (d <= ff.Radius + 0.4f && d < bestFieldProx)
                            {
                                bestFieldProx = d;
                                hoveredField = ff;
                            }
                        }

                        if (hoveredField == null)
                        {
                            float bestFishProx = float.MaxValue;
                            var shoals = _director.World.FishShoals;
                            for (int i = 0; i < shoals.Count; i++)
                            {
                                World.FishShoalNode fs = shoals[i];
                                if (fs == null) continue;
                                float d = PlanarDist(hitPos, fs.WaterCenter);
                                if (d <= 2.6f && d < bestFishProx)
                                {
                                    bestFishProx = d;
                                    hoveredFish = fs;
                                }
                            }
                        }
                    }
                }
            }

            if (hoveredBuilding != null && (_director.Fog == null || _director.Fog.IsZoneExplored(LocalFaction, hoveredBuilding.ZoneCoord)) && (hoveredStone == null || bestBuildingDist <= bestStoneDist))
            {
                PopulateBuildingInspect(hoveredBuilding);
            }
            else if (hoveredStone != null && (_director.Fog == null || _director.Fog.IsPositionExplored(LocalFaction, hoveredStone.transform.position)))
            {
                PopulateStoneInspect(hoveredStone);
            }
            else if (hoveredField != null && (_director.Fog == null || _director.Fog.IsZoneExplored(LocalFaction, hoveredField.ZoneCoord)))
            {
                PopulateFieldInspect(hoveredField);
            }
            else if (hoveredFish != null && (_director.Fog == null || _director.Fog.IsZoneExplored(LocalFaction, hoveredFish.ZoneCoord)))
            {
                PopulateFishInspect(hoveredFish);
            }
            else if (TryRaycastGround(ray, out Vector3 groundPt))
            {
                if (_director.Territory.IsInsidePlayableZones(groundPt))
                {
                    Vector2Int z = _director.Territory.WorldToZone(groundPt);
                    bool explored = _director.Fog == null || _director.Fog.IsZoneExplored(LocalFaction, z);
                    if (!explored)
                    {
                        InspectTitle = $"Unexplored Territory — Zone ({z.x},{z.y})";
                        InspectDetail = "Build [8] Pathfinder's Lodge so your Pathfinder scouts & opens this zone.";
                        InspectAccent = Palette.FogCloudMid;
                    }
                    else if (_director.Fences != null)
                    {
                        World.ZoneFenceData fData = _director.Fences.GetFenceData(z);
                        if (fData != null && fData.HasFence && fData.CurrentHp > 0f)
                        {
                            string fOwner = fData.Owner == LocalFaction ? "Friendly" : FactionUtility.GetDisplayName(fData.Owner);
                            int hp = Mathf.CeilToInt(fData.CurrentHp);
                            int maxHp = Mathf.CeilToInt(fData.MaxHp);
                            int pct = Mathf.Clamp(Mathf.RoundToInt(fData.CurrentHp / Mathf.Max(1f, fData.MaxHp) * 100f), 0, 100);
                            bool isEnemyAdj = fData.Owner != LocalFaction && _director.Territory.IsZoneAdjacentToFaction(z, LocalFaction);
                            InspectTitle = $"{fOwner} Zone ({z.x},{z.y}) Palisade Fence";
                            InspectDetail = isEnemyAdj
                                ? $"HP {hp}/{maxHp} ({pct}%) · Click zone or [9] FENCE to breach ({_director.CountAvailableSoldiers(LocalFaction)} ready)"
                                : $"HP {hp}/{maxHp} ({pct}%) · Arched gates let owner units pass";
                            InspectAccent = fData.Owner == Faction.Blue ? Palette.TeamBlueLight : Palette.TeamRedLight;
                        }
                        else if (fData != null && fData.CooldownRemaining > 0.05f && _director.Territory.GetZoneOwner(z) == LocalFaction)
                        {
                            InspectTitle = $"Zone ({z.x},{z.y}) — Fence Cooldown";
                            InspectDetail = $"Rebuild cooldown: {Mathf.CeilToInt(fData.CooldownRemaining)}s remaining after attack";
                            InspectAccent = Palette.AccentGold;
                        }
                    }
                }
            }
        }

        private void PopulateBuildingInspect(BuildingInstance b)
        {
            string sideLabel = b.Owner == Faction.Blue ? "Blue" : "Red";
            if (b.State == BuildingState.Blueprint || b.State == BuildingState.UnderConstruction)
            {
                string stage = b.State == BuildingState.Blueprint ? "Blueprint" : "Under Construction";
                InspectTitle = $"{sideLabel} {b.Spec.DisplayName} — {stage}";
                int pct = Mathf.RoundToInt(b.BuildProgress * 100f);
                string stonePart = b.RequiredStone > 0 ? $" · {b.DeliveredStone}/{b.RequiredStone}S" : "";
                InspectDetail = $"Materials: {b.DeliveredWood}/{b.RequiredWood}W{stonePart}  |  Built: {pct}%";
                InspectAccent = Palette.AccentGold;
                return;
            }

            if (b.State == BuildingState.AssaultContested)
            {
                InspectTitle = $"{sideLabel} {b.Spec.DisplayName} — Assault Site";
                InspectDetail = "Soldiers fighting defenders to capture this zone.";
                InspectAccent = Palette.AlertCoral;
                return;
            }

            if (b.State == BuildingState.UnderDemolition)
            {
                InspectTitle = $"{sideLabel} {b.Spec.DisplayName} — Demolishing";
                InspectDetail = $"HP {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} remaining";
                InspectAccent = Palette.AlertCoral;
                return;
            }

            InspectTitle = $"{sideLabel} {b.Spec.DisplayName}";
            if (b.AlertKind == BuildingAlertKind.Exhausted)
            {
                InspectDetail = $"! {b.ResourceAlertReason}";
                InspectAccent = Palette.TeamRedLight;
                return;
            }
            if (b.AlertKind == BuildingAlertKind.WaitingRespawn)
            {
                InspectDetail = $"[Waiting] {b.ResourceAlertReason}";
                InspectAccent = Palette.AccentGold;
                return;
            }

            int zoneTrees = _director.GetTotalTreeCountInZone(b.ZoneCoord);
            string forestTag = GameConfig.FormatForestDensityBonus(zoneTrees);

            switch (b.Type)
            {
                case BuildingType.StoneQuarry:
                    InspectDetail = $"Zone ({b.ZoneCoord.x},{b.ZoneCoord.y}) Stone left: {_director.GetRemainingStoneInZone(b.ZoneCoord)} Stone";
                    break;
                case BuildingType.Woodcutter:
                    InspectDetail = $"Standing Trees: {_director.GetStandingTreeCountInZone(b.ZoneCoord)}/{zoneTrees} ({forestTag} speed)";
                    break;
                case BuildingType.HunterLodge:
                    InspectDetail = $"Deer: {_director.GetAliveDeerCountInZone(b.ZoneCoord)}/{_director.GetTotalDeerCountInZone(b.ZoneCoord)} · Trees: {zoneTrees} ({forestTag} speed)";
                    break;
                case BuildingType.Farm:
                    InspectDetail = $"Unlimited Crops · Trees: {zoneTrees} ({GameConfig.FormatFarmTreeBonus(zoneTrees)})";
                    break;
                case BuildingType.FishermanHut:
                    InspectDetail = $"Unlimited Fish · {GameConfig.FormatFishingModifier(_director.HasBridgeInZone(b.ZoneCoord))}";
                    break;
                case BuildingType.PathfinderLodge:
                    if (b.Owner != LocalFaction)
                    {
                        InspectDetail = $"HP {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} · {sideLabel} scouting outpost";
                    }
                    else
                    {
                        int explored = _director.Fog != null ? _director.Fog.GetExploredCount(b.Owner) : GameConfig.TotalZones;
                        InspectDetail = explored >= GameConfig.TotalZones
                            ? $"All {GameConfig.TotalZones} zones explored!"
                            : $"Explored: {explored}/{GameConfig.TotalZones} Zones · Pathfinder scouting fogged borders";
                    }
                    break;
                case BuildingType.Barracks:
                    if (b.Owner != LocalFaction)
                    {
                        InspectDetail = $"HP {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} · {sideLabel} military barracks";
                    }
                    else if (b.IsTrainingSoldier)
                    {
                        int tPct = Mathf.Clamp(Mathf.RoundToInt(b.TrainTimer / GameConfig.GetSoldierTrainDuration(b.Owner) * 100f), 0, 100);
                        InspectDetail = $"Training Soldier: {tPct}% ({GameConfig.SoldierTrainFoodCost}F + {GameConfig.SoldierTrainWoodCost}W)";
                    }
                    else
                    {
                        InspectDetail = $"Waiting for {GameConfig.SoldierTrainFoodCost}F + {GameConfig.SoldierTrainWoodCost}W · {_director.CountUnits(b.Owner, UnitType.Soldier)}/{GameConfig.GetMaxSoldiers(b.Owner)} Soldiers";
                    }
                    break;
                default:
                    InspectDetail = $"HP {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} · Controls Zone ({b.ZoneCoord.x},{b.ZoneCoord.y})";
                    break;
            }
            InspectAccent = b.Owner == Faction.Blue ? Palette.TeamBlueLight : Palette.TeamRedLight;
        }

        private void PopulateStoneInspect(World.ResourceNode stone)
        {
            Vector2Int z = _director.Territory != null ? _director.Territory.WorldToZone(stone.transform.position) : stone.GetComponent<World.ResourceNode>() != null ? Vector2Int.zero : Vector2Int.zero;
            int zoneTotal = _director.GetRemainingStoneInZone(z);
            if (stone.RemainingAmount > 0)
            {
                InspectTitle = $"Stone Deposit ({stone.RemainingAmount}/{stone.MaxAmount} Stone)";
                InspectDetail = $"Remaining here: {stone.RemainingAmount} Stone · Zone ({z.x},{z.y}) total: {zoneTotal} Stone";
                InspectAccent = Palette.StoneLight;
            }
            else
            {
                InspectTitle = "Stone Deposit (Depleted)";
                InspectDetail = $"0 Stone left here · Zone ({z.x},{z.y}) total: {zoneTotal} Stone";
                InspectAccent = Palette.AlertCoral;
            }
        }

        private void PopulateFieldInspect(World.FertileFieldNode field)
        {
            Vector2Int z = field.ZoneCoord;
            int trees = _director.GetTotalTreeCountInZone(z);
            InspectTitle = "Fertile Wheat Field (Unlimited Food)";
            InspectDetail = $"Zone ({z.x},{z.y}) · Build [4] Farm · {GameConfig.FormatFarmTreeBonus(trees)} ({trees} trees)";
            InspectAccent = Palette.WheatGold;
        }

        private void PopulateFishInspect(World.FishShoalNode shoal)
        {
            Vector2Int z = shoal.ZoneCoord;
            InspectTitle = "River Fish Shoal (Unlimited Food)";
            InspectDetail = $"Zone ({z.x},{z.y}) · Build [5] Fisherman's Hut · {GameConfig.FormatFishingModifier(shoal.HasBridgeInZone)}";
            InspectAccent = Palette.FishSilverBlue;
        }

        public bool TryProcessDemolishAt(Vector2 screenPos, bool clickLeft)
        {
            if (!IsDemolishMode || _director == null) return false;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return false;

            if (EventSystem.current != null && IsScreenPosOverUI(screenPos))
            {
                if (_demolishRing != null) _demolishRing.SetActive(false);
                return false;
            }

            Ray ray = _cam.ScreenPointToRay(screenPos);
            BuildingInstance target = null;
            int hitCount = Physics.RaycastNonAlloc(ray, _hoverHitBuffer, 300f);
            float bestHitDist = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _hoverHitBuffer[i];
                BuildingInstance b = hit.collider != null ? hit.collider.GetComponentInParent<BuildingInstance>() : null;
                if (b != null && !b.IsDestroyed && hit.distance < bestHitDist)
                {
                    bestHitDist = hit.distance;
                    target = b;
                }
            }

            if (target == null && TryRaycastGround(ray, out Vector3 hitPos))
            {
                float bestProx = float.MaxValue;
                for (int i = 0; i < _director.Buildings.Count; i++)
                {
                    BuildingInstance b = _director.Buildings[i];
                    if (b == null || b.IsDestroyed) continue;
                    float d = PlanarDist(hitPos, b.transform.position);
                    if (d <= b.Spec.FootprintRadius + 1.0f && d < bestProx)
                    {
                        bestProx = d;
                        target = b;
                    }
                }
            }

            HoverIsAssault = false;
            if (target == null)
            {
                if (_demolishRing != null) _demolishRing.SetActive(false);
                HoverIsValid = false;
                HoverStatusText = "REMOVE MODE: Click your house or Defense Tower (Esc / Right-click exits)";
                return false;
            }

            EnsureDemolishRing();
            _demolishRing.SetActive(true);
            _demolishRing.transform.position = target.transform.position + Vector3.up * 0.05f;
            float ringDiam = target.Spec.FootprintRadius * 2.4f;
            _demolishRing.transform.localScale = new Vector3(ringDiam, 0.04f, ringDiam);

            if (target.Owner != LocalFaction)
            {
                HoverIsValid = false;
                HoverStatusText = "Cannot remove enemy buildings!";
                return false;
            }
            if (target.Type == BuildingType.TownHall)
            {
                HoverIsValid = false;
                HoverStatusText = "Cannot remove your Town Hall!";
                return false;
            }

            SettlementDirector.ComputeDemolishRefund(target, out int woodBack, out int stoneBack);
            string refundTxt = $"+{woodBack}W" + (stoneBack > 0 ? $" +{stoneBack}S" : "");
            HoverIsValid = true;
            HoverStatusText = target.Type == BuildingType.DefenseTower
                ? $"Click to remove Defense Tower ({refundTxt}) — zone becomes Neutral!"
                : $"Click to remove {target.Spec.DisplayName} ({refundTxt} back)";

            if (clickLeft)
            {
                if (OnCustomDemolishRequest != null)
                {
                    if (OnCustomDemolishRequest(target))
                    {
                        _demolishRing.SetActive(false);
                        return true;
                    }
                    return false;
                }
                if (_director.TryDemolishBuilding(LocalFaction, target, out string msg))
                {
                    _demolishRing.SetActive(false);
                    return true;
                }
                FloatingFeedback.SpawnText(target.transform.position + Vector3.up * 1.4f, msg, Palette.AlertCoral, 0.9f);
            }
            return false;
        }

        public bool TryProcessPointerAt(Vector2 screenPos, bool clickLeft)
        {
            if (!SelectedType.HasValue || _director == null) return false;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return false;

            if (EventSystem.current != null && IsScreenPosOverUI(screenPos))
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                HoverStatusText = "";
                return false;
            }

            Ray ray = _cam.ScreenPointToRay(screenPos);
            if (!TryRaycastGround(ray, out Vector3 hitPos))
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                return false;
            }

            BuildingType bType = SelectedType.Value;
            BuildingSpec spec = GameConfig.GetSpec(bType);
            Vector2Int zone = _director.Territory.WorldToZone(hitPos);

            if (_previewRoot != null)
            {
                _previewRoot.SetActive(true);
                Vector3 previewPos = hitPos;
                if (_director != null && _director.World != null)
                {
                    previewPos.y = _director.World.SampleBuildingBaseHeight(hitPos.x, hitPos.z, spec.FootprintRadius);
                }
                _previewRoot.transform.position = previewPos;
                _previewRoot.transform.rotation = _director.Territory.GetBuildingRotationFacingZoneCenter(hitPos, zone);
            }

            Faction localFaction = LocalFaction;
            bool validSpot = _director.Territory.IsValidBuildSpot(bType, localFaction, hitPos, _director.Buildings, _director.ActiveAssaults, out bool isAssault, out string reason);
            FactionEconomy localEcon = _director.GetEconomy(localFaction);
            bool canAfford = localEcon != null && localEcon.CanAfford(spec.WoodCost, spec.StoneCost, spec.FoodCost);
            int availableSoldiers = _director.CountAvailableSoldiers(localFaction);
            bool hasSoldiers = !isAssault || availableSoldiers > 0;

            HoverIsValid = validSpot && canAfford && hasSoldiers;
            HoverIsAssault = isAssault && HoverIsValid;

            int stoneLeft = _director.GetRemainingStoneInZone(zone);
            int treesLeft = _director.GetTreeCountInZone(zone);
            int totalTrees = _director.GetTotalTreeCountInZone(zone);
            string forestBonus = GameConfig.FormatForestDensityBonus(totalTrees);
            string farmBonus = GameConfig.FormatFarmTreeBonus(totalTrees);
            int deerLeft = _director.GetDeerCountInZone(zone);
            int fieldsHere = _director.GetFertileFieldCountInZone(zone);
            int fishHere = _director.GetFishShoalCountInZone(zone);
            string fishMod = GameConfig.FormatFishingModifier(_director.HasBridgeInZone(zone));

            if (!validSpot) HoverStatusText = reason;
            else if (!canAfford) HoverStatusText = $"Need {spec.WoodCost} Wood & {spec.StoneCost} Stone";
            else if (isAssault && !hasSoldiers) HoverStatusText = "Need at least 1 idle Soldier to attack an enemy zone!";
            else if (isAssault) HoverStatusText = $"ATTACK ZONE ({zone.x},{zone.y})! Soldiers fight & destroy enemy tower first ({availableSoldiers} ready)";
            else if (bType == BuildingType.DefenseTower)
            {
                string extra = stoneLeft > 0 ? $"{stoneLeft} Stone"
                    : (fieldsHere > 0 ? $"Field ({farmBonus})"
                    : (fishHere > 0 ? $"Fish ({fishMod})"
                    : (deerLeft > 0 ? $"{deerLeft} Deer" : forestBonus)));
                HoverStatusText = $"Click to claim Neutral Zone ({zone.x},{zone.y}) [{extra}]";
            }
            else if (bType == BuildingType.StoneQuarry)
                HoverStatusText = $"Click to place Stone Quarry in Zone ({zone.x},{zone.y}) — {stoneLeft} Stone in zone";
            else if (bType == BuildingType.Woodcutter)
                HoverStatusText = $"Click to place Woodcutter in Zone ({zone.x},{zone.y}) — {treesLeft} Trees ({forestBonus} speed)";
            else if (bType == BuildingType.HunterLodge)
                HoverStatusText = $"Click to place Hunter's Lodge in Zone ({zone.x},{zone.y}) — {deerLeft} Deer ({forestBonus} hunt speed)";
            else if (bType == BuildingType.Farm)
                HoverStatusText = $"Click to place Farm in Zone ({zone.x},{zone.y}) — Unlimited Field ({farmBonus})";
            else if (bType == BuildingType.FishermanHut)
                HoverStatusText = $"Click to place Fisherman's Hut in Zone ({zone.x},{zone.y}) — Unlimited Fish ({fishMod})";
            else if (bType == BuildingType.PathfinderLodge)
                HoverStatusText = $"Click to place Pathfinder's Lodge in Zone ({zone.x},{zone.y}) — Sends Pathfinder to explore fog";
            else HoverStatusText = $"Click to place {spec.DisplayName} in Zone ({zone.x},{zone.y})";

            Material tint = HoverIsAssault ? _assaultMat : (HoverIsValid ? _validMat : _invalidMat);
            if (_previewRenderers != null)
            {
                for (int i = 0; i < _previewRenderers.Length; i++)
                {
                    if (_previewRenderers[i] != null) _previewRenderers[i].sharedMaterial = tint;
                }
            }

            if (clickLeft)
            {
                if (OnCustomPlaceRequest != null)
                {
                    if (OnCustomPlaceRequest(bType, hitPos))
                    {
                        SelectBuilding(null);
                        return true;
                    }
                    return false;
                }
                if (_director.TryPlaceBuilding(localFaction, bType, hitPos, out string msg))
                {
                    SelectBuilding(null);
                    return true;
                }
                else
                {
                    FloatingFeedback.SpawnText(hitPos + Vector3.up * 1.2f, msg, Palette.AlertCoral, 0.9f);
                }
            }
            return false;
        }

        private bool TryIdleClickEnemyFence(Vector2 screenPos)
        {
            if (_director == null || _director.Fences == null || _director.Territory == null || _cam == null) return false;
            Ray ray = _cam.ScreenPointToRay(screenPos);
            if (!TryRaycastGround(ray, out Vector3 hitPos) || !_director.Territory.IsInsidePlayableZones(hitPos)) return false;

            Vector2Int zone = _director.Territory.WorldToZone(hitPos);
            if (!_director.Fences.HasFence(zone)) return false;
            World.ZoneFenceData fence = _director.Fences.GetFenceData(zone);
            if (fence == null || fence.Owner == LocalFaction || fence.Owner == Faction.None) return false;
            if (_director.Fog != null && !_director.Fog.IsZoneExplored(LocalFaction, zone)) return false;
            if (!_director.Territory.IsZoneAdjacentToFaction(zone, LocalFaction)) return false;

            // Avoid hijacking clicks directly onto a building collider
            int hitCount = Physics.RaycastNonAlloc(ray, _hoverHitBuffer, 300f);
            for (int i = 0; i < hitCount; i++)
            {
                if (_hoverHitBuffer[i].collider != null && _hoverHitBuffer[i].collider.GetComponentInParent<BuildingInstance>() != null)
                {
                    return false;
                }
            }

            if (OnCustomSiegeFenceRequest != null)
            {
                return OnCustomSiegeFenceRequest(zone);
            }
            if (_director.TryStartFenceSiege(LocalFaction, zone, out string msg))
            {
                return true;
            }
            FloatingFeedback.SpawnText(hitPos + Vector3.up * 1.4f, msg, Palette.AlertCoral, 0.9f);
            return false;
        }

        public bool TryProcessFenceModeAt(Vector2 screenPos, bool clickLeft)
        {
            if (!IsFenceMode || _director == null || _director.Fences == null || _director.Territory == null) return false;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return false;

            if (EventSystem.current != null && IsScreenPosOverUI(screenPos))
            {
                HoverStatusText = "";
                return false;
            }

            Ray ray = _cam.ScreenPointToRay(screenPos);
            if (!TryRaycastGround(ray, out Vector3 hitPos) || !_director.Territory.IsInsidePlayableZones(hitPos))
            {
                HoverIsValid = false;
                HoverIsAssault = false;
                HoverStatusText = "FENCE MODE: Move cursor over an island zone (Esc / Right-click exits)";
                return false;
            }

            Faction localFaction = LocalFaction;
            Vector2Int zone = _director.Territory.WorldToZone(hitPos);
            if (_director.Fog != null && !_director.Fog.IsZoneExplored(localFaction, zone))
            {
                HoverIsValid = false;
                HoverIsAssault = false;
                HoverStatusText = $"Zone ({zone.x},{zone.y}) is unexplored — scout it first!";
                return false;
            }

            Faction zoneOwner = _director.Territory.GetZoneOwner(zone);
            int woodCost = _director.Fences.GetZoneFenceWoodCost(zone);
            FactionEconomy econ = _director.GetEconomy(localFaction);

            if (zoneOwner == localFaction)
            {
                string reason = "";
                bool underFenceSiege = _director.HasActiveFenceSiegeInZone(zone);
                bool canBuild = !underFenceSiege
                    && _director.Fences.CanBuildFence(zone, localFaction, _director.ActiveAssaults, out reason);
                if (underFenceSiege)
                {
                    reason = $"Cannot fence Zone ({zone.x},{zone.y}) during an active siege!";
                }
                bool afford = econ != null && econ.CanAfford(woodCost, 0, 0);
                HoverIsAssault = false;
                HoverIsValid = canBuild && afford;

                if (!canBuild) HoverStatusText = reason;
                else if (!afford) HoverStatusText = $"Need {woodCost} Wood to build Zone ({zone.x},{zone.y}) Fence!";
                else HoverStatusText = $"Click to fence Zone ({zone.x},{zone.y}) (-{woodCost}W) · Arched gates let your units pass";

                if (clickLeft)
                {
                    if (OnCustomBuildFenceRequest != null)
                    {
                        if (OnCustomBuildFenceRequest(zone))
                        {
                            SetFenceMode(false);
                            return true;
                        }
                        return false;
                    }
                    if (_director.TryBuildZoneFence(localFaction, zone, out string msg))
                    {
                        SetFenceMode(false);
                        return true;
                    }
                    FloatingFeedback.SpawnText(hitPos + Vector3.up * 1.4f, msg, Palette.AlertCoral, 0.9f);
                }
                return false;
            }

            if (zoneOwner != Faction.None && _director.Fences.HasFence(zone))
            {
                bool adjacent = _director.Territory.IsZoneAdjacentToFaction(zone, localFaction);
                int avail = _director.CountAvailableSoldiers(localFaction);
                World.ZoneFenceData fData = _director.Fences.GetFenceData(zone);
                int pct = fData != null ? Mathf.Clamp(Mathf.RoundToInt(fData.CurrentHp / Mathf.Max(1f, fData.MaxHp) * 100f), 0, 100) : 100;

                HoverIsAssault = adjacent && avail > 0;
                HoverIsValid = HoverIsAssault;
                if (!adjacent) HoverStatusText = $"Zone ({zone.x},{zone.y}) must border your territory to siege its fence!";
                else if (avail <= 0) HoverStatusText = "Need at least 1 idle Soldier to breach the enemy fence!";
                else HoverStatusText = $"ATTACK FENCE Zone ({zone.x},{zone.y}) ({pct}% HP)! Send {avail} Soldiers to breach";

                if (clickLeft)
                {
                    if (OnCustomSiegeFenceRequest != null)
                    {
                        if (OnCustomSiegeFenceRequest(zone))
                        {
                            SetFenceMode(false);
                            return true;
                        }
                        return false;
                    }
                    if (_director.TryStartFenceSiege(localFaction, zone, out string msg))
                    {
                        SetFenceMode(false);
                        return true;
                    }
                    FloatingFeedback.SpawnText(hitPos + Vector3.up * 1.4f, msg, Palette.AlertCoral, 0.9f);
                }
                return false;
            }

            HoverIsValid = false;
            HoverIsAssault = false;
            HoverStatusText = zoneOwner == Faction.None
                ? $"Claim Zone ({zone.x},{zone.y}) with [7] Watchtower first before fencing!"
                : $"Enemy Zone ({zone.x},{zone.y}) has no fence — attack with [7] Watchtower!";
            return false;
        }

        private bool IsScreenPosOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (_uiPointerData == null) _uiPointerData = new PointerEventData(es);
            _uiPointerData.position = screenPos;
            _uiRaycastResults.Clear();
            es.RaycastAll(_uiPointerData, _uiRaycastResults);
            return _uiRaycastResults.Count > 0;
        }

        private void HandleHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) ToggleBuild(BuildingType.Woodcutter);
            else if (kb.digit2Key.wasPressedThisFrame) ToggleBuild(BuildingType.StoneQuarry);
            else if (kb.digit3Key.wasPressedThisFrame) ToggleBuild(BuildingType.HunterLodge);
            else if (kb.digit4Key.wasPressedThisFrame) ToggleBuild(BuildingType.Farm);
            else if (kb.digit5Key.wasPressedThisFrame) ToggleBuild(BuildingType.FishermanHut);
            else if (kb.digit6Key.wasPressedThisFrame) ToggleBuild(BuildingType.Barracks);
            else if (kb.digit7Key.wasPressedThisFrame) ToggleBuild(BuildingType.DefenseTower);
            else if (kb.digit8Key.wasPressedThisFrame) ToggleBuild(BuildingType.PathfinderLodge);
            else if (kb.digit9Key.wasPressedThisFrame) ToggleFenceMode();
            else if (kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) ToggleDemolishMode();
        }

        private void ToggleBuild(BuildingType t)
        {
            if (SelectedType == t) SelectBuilding(null);
            else SelectBuilding(t);
        }
    }
}
