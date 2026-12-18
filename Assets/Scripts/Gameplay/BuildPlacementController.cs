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
        public string HoverStatusText { get; private set; } = "";
        public bool HoverIsValid { get; private set; }
        public bool HoverIsAssault { get; private set; }
        public bool IsAttackCursorActive { get; private set; }
        public BuildingInstance HoveredAttackGarrison { get; private set; }
        public bool IsRallyCursorActive { get; private set; }
        public BuildingInstance HoveredRallyTower { get; private set; }

        public string InspectTitle { get; private set; } = "";
        public string InspectDetail { get; private set; } = "";
        public Color InspectAccent { get; private set; } = Palette.AccentGold;
        public Vector2 InspectScreenPos { get; private set; }
        public bool HasWorldInspect => !string.IsNullOrEmpty(InspectTitle);

        public System.Func<BuildingType, Vector3, bool> OnCustomPlaceRequest;
        public System.Func<BuildingInstance, bool> OnCustomDemolishRequest;
        public System.Func<Vector2Int, bool> OnCustomSiegeMilitiaRequest;
        public System.Func<BuildingInstance, bool> OnCustomSetRallyTowerRequest;

        private Faction LocalFaction => _director != null ? _director.LocalFaction : Faction.Blue;

        private SettlementDirector _director;
        private Camera _cam;
        private GameObject _previewRoot;
        private GameObject _rangeRing;
        private GameObject _demolishRing;
        private GameObject _attackTargetRing;
        private GameObject _rallyHoverRing;
        private GameObject _activeRallyRing;
        private GameObject _activeRallyBeacon;
        private Material _activeRallyMat;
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

        public void SetPointerOverride(Vector2? screenPos)
        {
            _pointerOverride = screenPos;
            _hoverCacheValid = false;
        }

        public void Initialize(SettlementDirector director)
        {
            _director = director;
            _cam = Camera.main;

            _validMat = Palette.GetTransparent("GhostValid", new Color(Palette.ValidMint.r, Palette.ValidMint.g, Palette.ValidMint.b, 0.55f));
            _assaultMat = Palette.GetTransparent("GhostAssault", new Color(Palette.AccentGold.r, Palette.AccentGold.g, Palette.AccentGold.b, 0.62f));
            _invalidMat = Palette.GetTransparent("GhostInvalid", new Color(Palette.AlertCoral.r, Palette.AlertCoral.g, Palette.AlertCoral.b, 0.45f));
            _activeRallyMat = Palette.GetTransparent("ActiveRallyMarker", new Color(Palette.AccentGold.r, Palette.AccentGold.g, Palette.AccentGold.b, 0.78f));
        }

        public void SelectBuilding(BuildingType? type)
        {
            if (type.HasValue)
            {
                SetDemolishMode(false);
                _hoverCacheValid = false;
            }
            SelectedType = type;
            _selectedFrame = Time.frameCount;
            ClearPreview();

            if (!type.HasValue)
            {
                if (!IsDemolishMode) HoverStatusText = "";
                return;
            }

            _previewRoot = new GameObject($"Preview_{type.Value}");
            BuildingVisualRefs refs = ToyBuildingFactory.Build(type.Value, LocalFaction, _previewRoot.transform, true, true, 0);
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
                ClearPreview();
                _hoverCacheValid = false;
            }
            IsDemolishMode = enabled;
            _selectedFrame = Time.frameCount;

            if (!enabled)
            {
                if (_demolishRing != null) _demolishRing.SetActive(false);
                HoverStatusText = "";
                HoverIsValid = false;
                HoverIsAssault = false;
            }
            else
            {
                EnsureDemolishRing();
                HoverStatusText = "DEMOLISH MODE: Click one of your buildings (Esc / Right-click exits)";
            }
        }

        public void ToggleDemolishMode()
        {
            SetDemolishMode(!IsDemolishMode);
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

        private void EnsureAttackTargetRing()
        {
            if (_attackTargetRing != null) return;
            _attackTargetRing = ToyBuildingFactory.AddPart(
                null,
                PrimitiveType.Cylinder,
                "MilitiaAttackTargetRing",
                Vector3.zero,
                new Vector3(5.2f, 0.045f, 5.2f),
                Vector3.zero,
                _assaultMat != null ? _assaultMat : _invalidMat);
            _attackTargetRing.SetActive(false);
        }

        private void EnsureRallyRings()
        {
            if (_rallyHoverRing == null)
            {
                _rallyHoverRing = ToyBuildingFactory.AddPart(
                    null,
                    PrimitiveType.Cylinder,
                    "WatchtowerRallyHoverRing",
                    Vector3.zero,
                    new Vector3(5.6f, 0.045f, 5.6f),
                    Vector3.zero,
                    _assaultMat != null ? _assaultMat : _validMat);
                _rallyHoverRing.SetActive(false);
            }
            if (_activeRallyRing == null)
            {
                Material rallyMat = _activeRallyMat != null ? _activeRallyMat : _assaultMat;
                _activeRallyRing = ToyBuildingFactory.AddPart(
                    null,
                    PrimitiveType.Cylinder,
                    "WatchtowerActiveRallyRing",
                    Vector3.zero,
                    new Vector3(6.2f, 0.04f, 6.2f),
                    Vector3.zero,
                    rallyMat);
                _activeRallyRing.SetActive(false);
            }
            if (_activeRallyBeacon == null)
            {
                Material rallyMat = _activeRallyMat != null ? _activeRallyMat : _assaultMat;
                _activeRallyBeacon = ToyBuildingFactory.AddPart(
                    null,
                    PrimitiveType.Sphere,
                    "WatchtowerActiveRallyBeacon",
                    Vector3.zero,
                    new Vector3(0.75f, 0.95f, 0.75f),
                    Vector3.zero,
                    rallyMat);
                _activeRallyBeacon.SetActive(false);
            }
        }

        private void UpdateActiveRallyVisual()
        {
            BuildingInstance rallyTower = _director != null ? _director.GetRallyWatchtower(LocalFaction) : null;
            if (rallyTower == null)
            {
                if (_activeRallyRing != null && _activeRallyRing.activeSelf) _activeRallyRing.SetActive(false);
                if (_activeRallyBeacon != null && _activeRallyBeacon.activeSelf) _activeRallyBeacon.SetActive(false);
                return;
            }

            EnsureRallyRings();
            float pulse = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 3.5f);
            float diam = Mathf.Max(4.8f, rallyTower.Spec.FootprintRadius * 2.55f) * pulse;
            if (_activeRallyRing != null)
            {
                _activeRallyRing.transform.position = rallyTower.transform.position + Vector3.up * 0.07f;
                _activeRallyRing.transform.localScale = new Vector3(diam, 0.04f, diam);
                _activeRallyRing.SetActive(true);
            }
            if (_activeRallyBeacon != null)
            {
                float bob = Mathf.Sin(Time.unscaledTime * 4.2f) * 0.22f;
                _activeRallyBeacon.transform.position = rallyTower.transform.position + Vector3.up * (6.2f + bob);
                _activeRallyBeacon.SetActive(true);
            }
        }

        private void SetAttackCursor(bool active, BuildingInstance targetGarrison = null)
        {
            if (active)
            {
                SetRallyCursor(false);
            }

            HoveredAttackGarrison = active ? targetGarrison : null;
            if (active && targetGarrison != null)
            {
                EnsureAttackTargetRing();
                if (_attackTargetRing != null)
                {
                    float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 7f);
                    float d = Mathf.Max(4.2f, targetGarrison.Spec.FootprintRadius * 2.6f) * pulse;
                    _attackTargetRing.transform.position = targetGarrison.transform.position + Vector3.up * 0.08f;
                    _attackTargetRing.transform.localScale = new Vector3(d, 0.045f, d);
                    _attackTargetRing.SetActive(true);
                }
            }
            else if (_attackTargetRing != null && _attackTargetRing.activeSelf)
            {
                _attackTargetRing.SetActive(false);
            }

            if (active == IsAttackCursorActive) return;
            IsAttackCursorActive = active;
            if (active)
            {
                Cursor.SetCursor(SunnySettlers.UI.ToyIconGenerator.GetAttackCursorTexture(), new Vector2(4f, 4f), CursorMode.Auto);
            }
            else if (!IsRallyCursorActive)
            {
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }
        }

        private void SetRallyCursor(bool active, BuildingInstance targetTower = null)
        {
            if (active)
            {
                SetAttackCursor(false);
            }

            HoveredRallyTower = active ? targetTower : null;
            if (active && targetTower != null)
            {
                EnsureRallyRings();
                if (_rallyHoverRing != null)
                {
                    float pulse = 1f + 0.07f * Mathf.Sin(Time.unscaledTime * 6f);
                    float d = Mathf.Max(4.6f, targetTower.Spec.FootprintRadius * 2.75f) * pulse;
                    _rallyHoverRing.transform.position = targetTower.transform.position + Vector3.up * 0.09f;
                    _rallyHoverRing.transform.localScale = new Vector3(d, 0.045f, d);
                    _rallyHoverRing.SetActive(true);
                }
            }
            else if (_rallyHoverRing != null && _rallyHoverRing.activeSelf)
            {
                _rallyHoverRing.SetActive(false);
            }

            if (active == IsRallyCursorActive) return;
            IsRallyCursorActive = active;
            if (active)
            {
                Cursor.SetCursor(SunnySettlers.UI.ToyIconGenerator.GetRallyCursorTexture(), new Vector2(10f, 25f), CursorMode.Auto);
            }
            else if (!IsAttackCursorActive)
            {
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }
        }

        private void OnDisable()
        {
            SetAttackCursor(false);
            SetRallyCursor(false);
        }

        private void OnDestroy()
        {
            if (IsAttackCursorActive || IsRallyCursorActive)
            {
                IsAttackCursorActive = false;
                IsRallyCursorActive = false;
                HoveredAttackGarrison = null;
                HoveredRallyTower = null;
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }
            if (_attackTargetRing != null) Destroy(_attackTargetRing);
            if (_rallyHoverRing != null) Destroy(_rallyHoverRing);
            if (_activeRallyRing != null) Destroy(_activeRallyRing);
            if (_activeRallyBeacon != null) Destroy(_activeRallyBeacon);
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
                SetAttackCursor(false);
                SetRallyCursor(false);
                if (_activeRallyRing != null) _activeRallyRing.SetActive(false);
                if (_activeRallyBeacon != null) _activeRallyBeacon.SetActive(false);
                ClearWorldInspect();
                _hoverCacheValid = false;
                return;
            }

            HandleHotkeys();
            UpdateActiveRallyVisual();

            Mouse mouse = Mouse.current;
            if (_director == null || (mouse == null && !_pointerOverride.HasValue))
            {
                SetAttackCursor(false);
                SetRallyCursor(false);
                ClearWorldInspect();
                _hoverCacheValid = false;
                return;
            }

            if (_cam == null) _cam = Camera.main;
            if (_cam == null)
            {
                SetAttackCursor(false);
                SetRallyCursor(false);
                ClearWorldInspect();
                _hoverCacheValid = false;
                return;
            }

            Vector2 screenPos = _pointerOverride ?? mouse.position.ReadValue();

            if (!SelectedType.HasValue && !IsDemolishMode)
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
                else if (IsAttackCursorActive && HoveredAttackGarrison != null)
                {
                    SetAttackCursor(true, HoveredAttackGarrison);
                }
                else if (IsRallyCursorActive && HoveredRallyTower != null)
                {
                    SetRallyCursor(true, HoveredRallyTower);
                }

                // Direct click on explored enemy Militia dispatches Soldiers; direct click on own Watchtower sets Soldier Rally Point
                bool idleClickLeft = mouse != null && mouse.leftButton.wasPressedThisFrame && Time.frameCount != _selectedFrame;
                if (idleClickLeft && (EventSystem.current == null || !IsScreenPosOverUI(screenPos)))
                {
                    if (!TryIdleClickEnemyMilitia(screenPos))
                    {
                        TryIdleClickOwnWatchtower(screenPos);
                    }
                }
                return;
            }

            ClearWorldInspect();
            _hoverCacheValid = false;

            if ((mouse != null && mouse.rightButton.wasPressedThisFrame) || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                SelectBuilding(null);
                SetDemolishMode(false);
                SetAttackCursor(false);
                SetRallyCursor(false);
                return;
            }

            if (EventSystem.current != null && IsScreenPosOverUI(screenPos))
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                if (_demolishRing != null) _demolishRing.SetActive(false);
                SetAttackCursor(false);
                SetRallyCursor(false);
                if (!IsDemolishMode) HoverStatusText = "";
                return;
            }

            bool clickLeft = mouse != null && mouse.leftButton.wasPressedThisFrame && Time.frameCount != _selectedFrame;
            if (IsDemolishMode)
            {
                SetAttackCursor(false);
                SetRallyCursor(false);
                TryProcessDemolishAt(screenPos, clickLeft);
            }
            else
            {
                SetRallyCursor(false);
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
            if (_director == null)
            {
                SetAttackCursor(false);
                SetRallyCursor(false);
                return;
            }
            if (_cam == null) _cam = Camera.main;
            if (_cam == null || (EventSystem.current != null && IsScreenPosOverUI(screenPos)))
            {
                SetAttackCursor(false);
                SetRallyCursor(false);
                return;
            }

            if (TryFindAttackableEnemyMilitia(screenPos, out BuildingInstance atkGarrison))
            {
                SetAttackCursor(true, atkGarrison);
            }
            else if (TryFindOwnRallyWatchtower(screenPos, out BuildingInstance ownWatchtower))
            {
                SetRallyCursor(true, ownWatchtower);
            }
            else
            {
                SetAttackCursor(false);
                SetRallyCursor(false);
            }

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
                        InspectTitle = "Unexplored Territory";
                        InspectDetail = "Build [8] Pathfinder's Lodge so your Pathfinder scouts & opens this zone.";
                        InspectAccent = Palette.FogCloudMid;
                    }
                    else if (_director.Fences != null)
                    {
                        Faction zoneOwner = _director.Territory.GetZoneOwner(z);
                        BuildingInstance garrison = zoneOwner != Faction.None
                            ? _director.Territory.FindCompletedMilitiaGarrisonInZone(z, zoneOwner, _director.Buildings)
                            : null;
                        if (garrison != null)
                        {
                            bool isFriendly = _director.AreAllies(zoneOwner, LocalFaction);
                            string mOwner = zoneOwner == LocalFaction ? "Friendly" : (isFriendly ? $"Ally {FactionUtility.GetDisplayName(zoneOwner)}" : FactionUtility.GetDisplayName(zoneOwner));
                            int hp = Mathf.CeilToInt(garrison.CurrentHp);
                            int maxHp = Mathf.CeilToInt(garrison.MaxHp);
                            int aliveMilitia = garrison.ActiveMilitiaVisualCount;
                            bool isEnemyAdj = _director.AreEnemies(LocalFaction, zoneOwner) && _director.Territory.IsZoneAdjacentToFaction(z, LocalFaction);
                            InspectTitle = $"{mOwner} Militia Bellhouse";
                            InspectDetail = isEnemyAdj
                                ? $"HP {hp}/{maxHp} ({aliveMilitia}/{GameConfig.MilitiaDefenderVisualCount} Militia) · Click to attack ({_director.CountAvailableSoldiers(LocalFaction)} ready)"
                                : $"HP {hp}/{maxHp} ({aliveMilitia}/{GameConfig.MilitiaDefenderVisualCount} Militia) · Blocks rival Watchtowers";
                            InspectAccent = Palette.GetFactionColor(zoneOwner, true);
                        }
                        else if (_director.Fences.GetCooldownRemaining(z) > 0.05f && zoneOwner == LocalFaction)
                        {
                            InspectTitle = "Militia Bellhouse — Cooldown";
                            InspectDetail = $"Rebuild cooldown: {Mathf.CeilToInt(_director.Fences.GetCooldownRemaining(z))}s remaining after attack";
                            InspectAccent = Palette.AccentGold;
                        }
                    }
                }
            }
        }

        private void PopulateBuildingInspect(BuildingInstance b)
        {
            string sideLabel = FactionUtility.GetDisplayName(b.Owner);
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
                    InspectDetail = $"Stone left in zone: {_director.GetRemainingStoneInZone(b.ZoneCoord)} Stone";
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
                        InspectDetail = $"Waiting for {GameConfig.SoldierTrainFoodCost}F + {GameConfig.SoldierTrainWoodCost}W · {_director.CountUnits(b.Owner, UnitType.Soldier)}/{_director.GetMaxSoldiers(b.Owner)} Soldiers";
                    }
                    break;
                case BuildingType.MilitiaGarrison:
                    if (_director.AreEnemies(LocalFaction, b.Owner))
                    {
                        bool adj = _director.Territory != null && _director.Territory.IsZoneAdjacentToFaction(b.ZoneCoord, LocalFaction);
                        InspectDetail = adj
                            ? $"ATTACK! Click to send Soldiers ({_director.CountAvailableSoldiers(LocalFaction)} ready) · HP {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} ({b.ActiveMilitiaVisualCount}/{GameConfig.MilitiaDefenderVisualCount} Militia)"
                            : $"HP {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} ({b.ActiveMilitiaVisualCount}/{GameConfig.MilitiaDefenderVisualCount} Militia) · Blocks rival Watchtowers";
                    }
                    else
                    {
                        InspectDetail = b.IsUnderMilitiaSiege
                            ? $"UNDER ATTACK! HP {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} · Militia defending this zone"
                            : $"HP {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} ({b.ActiveMilitiaVisualCount}/{GameConfig.MilitiaDefenderVisualCount} Militia) · Protects this zone";
                    }
                    break;
                case BuildingType.DefenseTower:
                    if (b.Owner == LocalFaction)
                    {
                        int hp = Mathf.CeilToInt(b.CurrentHp);
                        int maxHp = Mathf.CeilToInt(b.MaxHp);
                        int idleSoldiers = _director.CountAvailableSoldiers(LocalFaction);
                        if (_director.IsRallyWatchtower(b))
                        {
                            InspectTitle = $"{sideLabel} Watchtower · Rally Point";
                            InspectDetail = $"Soldiers gather here · Click to recall idle Soldiers ({idleSoldiers} ready) · HP {hp}/{maxHp}";
                        }
                        else
                        {
                            InspectDetail = $"Click to set as Rally Point — all Soldiers gather here ({idleSoldiers} ready) · HP {hp}/{maxHp}";
                        }
                        InspectAccent = Palette.AccentGold;
                        return;
                    }
                    InspectDetail = $"HP {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} · Controls this zone";
                    break;
                default:
                    InspectDetail = $"HP {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} · Controls this zone";
                    break;
            }
            InspectAccent = Palette.GetFactionColor(b.Owner, true);
        }

        private void PopulateStoneInspect(World.ResourceNode stone)
        {
            Vector2Int z = _director.Territory != null ? _director.Territory.WorldToZone(stone.transform.position) : stone.GetComponent<World.ResourceNode>() != null ? Vector2Int.zero : Vector2Int.zero;
            int zoneTotal = _director.GetRemainingStoneInZone(z);
            if (stone.RemainingAmount > 0)
            {
                InspectTitle = $"Stone Deposit ({stone.RemainingAmount}/{stone.MaxAmount} Stone)";
                InspectDetail = $"Remaining here: {stone.RemainingAmount} Stone · Zone total: {zoneTotal} Stone";
                InspectAccent = Palette.StoneLight;
            }
            else
            {
                InspectTitle = "Stone Deposit (Depleted)";
                InspectDetail = $"0 Stone left here · Zone total: {zoneTotal} Stone";
                InspectAccent = Palette.AlertCoral;
            }
        }

        private void PopulateFieldInspect(World.FertileFieldNode field)
        {
            Vector2Int z = field.ZoneCoord;
            int trees = _director.GetTotalTreeCountInZone(z);
            InspectTitle = "Fertile Wheat Field (Unlimited Food)";
            InspectDetail = $"Build [4] Farm · {GameConfig.FormatFarmTreeBonus(trees)} ({trees} trees)";
            InspectAccent = Palette.WheatGold;
        }

        private void PopulateFishInspect(World.FishShoalNode shoal)
        {
            Vector2Int z = shoal.ZoneCoord;
            InspectTitle = "River Fish Shoal (Unlimited Food)";
            InspectDetail = $"Build [5] Fisherman's Hut · {GameConfig.FormatFishingModifier(_director.HasBridgeInZone(z))}";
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
                HoverStatusText = "DEMOLISH MODE: Click one of your buildings (Esc / Right-click exits)";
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
                HoverStatusText = "Cannot demolish enemy buildings!";
                return false;
            }
            if (target.Type == BuildingType.TownHall)
            {
                HoverIsValid = false;
                HoverStatusText = "Cannot demolish your Town Hall!";
                return false;
            }

            SettlementDirector.ComputeDemolishRefund(target, out int woodBack, out int stoneBack);
            string refundTxt = $"+{woodBack}W" + (stoneBack > 0 ? $" +{stoneBack}S" : "");
            HoverIsValid = true;
            HoverStatusText = target.Type == BuildingType.DefenseTower
                ? $"Click to demolish Watchtower ({refundTxt}) — zone becomes Neutral!"
                : $"Click to demolish {target.Spec.DisplayName} ({refundTxt} back)";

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
            if (bType == BuildingType.DefenseTower && TryFindAttackableEnemyMilitia(screenPos, out BuildingInstance directGarrison))
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                SetAttackCursor(true, directGarrison);
                int readySoldiers = _director.CountAvailableSoldiers(LocalFaction);
                HoverIsValid = readySoldiers > 0;
                HoverIsAssault = HoverIsValid;
                HoverStatusText = readySoldiers > 0
                    ? $"ATTACK MILITIA! Click to send Soldiers ({readySoldiers} ready)"
                    : "Need at least 1 idle Soldier to attack the Militia!";
                if (clickLeft && DispatchMilitiaAttack(directGarrison.ZoneCoord, directGarrison.transform.position))
                {
                    SelectBuilding(null);
                    SetAttackCursor(false);
                    return true;
                }
                return false;
            }
            SetAttackCursor(false);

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
            else if (!canAfford) HoverStatusText = $"Need {GameConfig.FormatBuildCost(spec.WoodCost, spec.StoneCost)}";
            else if (isAssault && !hasSoldiers) HoverStatusText = "Need at least 1 idle Soldier to attack an enemy zone!";
            else if (isAssault) HoverStatusText = $"ATTACK THIS ZONE! Soldiers fight & destroy rival Watchtower first ({availableSoldiers} ready)";
            else if (bType == BuildingType.DefenseTower)
            {
                string extra = stoneLeft > 0 ? $"{stoneLeft} Stone"
                    : (fieldsHere > 0 ? $"Field ({farmBonus})"
                    : (fishHere > 0 ? $"Fish ({fishMod})"
                    : (deerLeft > 0 ? $"{deerLeft} Deer" : forestBonus)));
                HoverStatusText = $"Click to claim Neutral Zone [{extra}]";
            }
            else if (bType == BuildingType.StoneQuarry)
                HoverStatusText = $"Click to place Stone Quarry — {stoneLeft} Stone in zone";
            else if (bType == BuildingType.Woodcutter)
                HoverStatusText = $"Click to place Woodcutter's Hut — {treesLeft} Trees ({forestBonus} speed)";
            else if (bType == BuildingType.HunterLodge)
                HoverStatusText = $"Click to place Hunter's Lodge — {deerLeft} Deer ({forestBonus} hunt speed)";
            else if (bType == BuildingType.Farm)
                HoverStatusText = $"Click to place Farm — Unlimited Field ({farmBonus})";
            else if (bType == BuildingType.FishermanHut)
                HoverStatusText = $"Click to place Fisherman's Hut — Unlimited Fish ({fishMod})";
            else if (bType == BuildingType.PathfinderLodge)
                HoverStatusText = "Click to place Pathfinder's Lodge — Sends Pathfinder to explore fog";
            else HoverStatusText = $"Click to place {spec.DisplayName}";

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

        public bool TryClickAttackMilitiaAtForTest(Vector2 screenPos)
        {
            return TryIdleClickEnemyMilitia(screenPos);
        }

        private bool TryFindAttackableEnemyMilitia(Vector2 screenPos, out BuildingInstance garrison)
        {
            garrison = null;
            if (_director == null || _director.Territory == null || _cam == null) return false;
            if (EventSystem.current != null && IsScreenPosOverUI(screenPos)) return false;

            Ray ray = _cam.ScreenPointToRay(screenPos);
            BuildingInstance closestHit = null;
            float bestDist = float.MaxValue;
            int hitCount = Physics.RaycastNonAlloc(ray, _hoverHitBuffer, 300f);
            for (int i = 0; i < hitCount; i++)
            {
                if (_hoverHitBuffer[i].collider == null) continue;
                var b = _hoverHitBuffer[i].collider.GetComponentInParent<BuildingInstance>();
                if (b != null && !b.IsDestroyed && _hoverHitBuffer[i].distance < bestDist)
                {
                    bestDist = _hoverHitBuffer[i].distance;
                    closestHit = b;
                }
            }

            if (closestHit != null)
            {
                if (closestHit.Type == BuildingType.MilitiaGarrison
                    && _director.AreEnemies(LocalFaction, closestHit.Owner)
                    && closestHit.State == BuildingState.Complete
                    && closestHit.CurrentHp > 0f
                    && (_director.Fog == null || _director.Fog.IsZoneExplored(LocalFaction, closestHit.ZoneCoord))
                    && _director.Territory.IsZoneAdjacentToFaction(closestHit.ZoneCoord, LocalFaction))
                {
                    garrison = closestHit;
                    return true;
                }
                return false;
            }

            if (!TryRaycastGround(ray, out Vector3 hitPos) || !_director.Territory.IsInsidePlayableZones(hitPos))
                return false;

            float bestProx = float.MaxValue;
            BuildingInstance nearGarrison = null;
            for (int i = 0; i < _director.Buildings.Count; i++)
            {
                BuildingInstance b = _director.Buildings[i];
                if (b == null || b.IsDestroyed || !_director.AreEnemies(LocalFaction, b.Owner) || b.Type != BuildingType.MilitiaGarrison
                    || b.State != BuildingState.Complete || b.CurrentHp <= 0f)
                {
                    continue;
                }
                float d = PlanarDist(hitPos, b.transform.position);
                if (d <= b.Spec.FootprintRadius + 2.2f && d < bestProx)
                {
                    bestProx = d;
                    nearGarrison = b;
                }
            }

            if (nearGarrison != null
                && (_director.Fog == null || _director.Fog.IsZoneExplored(LocalFaction, nearGarrison.ZoneCoord))
                && _director.Territory.IsZoneAdjacentToFaction(nearGarrison.ZoneCoord, LocalFaction))
            {
                garrison = nearGarrison;
                return true;
            }
            return false;
        }

        private bool DispatchMilitiaAttack(Vector2Int zone, Vector3 feedbackPos)
        {
            if (OnCustomSiegeMilitiaRequest != null)
            {
                return OnCustomSiegeMilitiaRequest(zone);
            }
            if (_director.TryStartMilitiaSiege(LocalFaction, zone, out string msg))
            {
                return true;
            }
            FloatingFeedback.SpawnText(feedbackPos + Vector3.up * 1.4f, msg, Palette.AlertCoral, 0.9f);
            return false;
        }

        private bool TryIdleClickEnemyMilitia(Vector2 screenPos)
        {
            if (_director == null || _director.Territory == null || _cam == null) return false;

            if (TryFindAttackableEnemyMilitia(screenPos, out BuildingInstance directGarrison))
            {
                return DispatchMilitiaAttack(directGarrison.ZoneCoord, directGarrison.transform.position);
            }

            Ray ray = _cam.ScreenPointToRay(screenPos);
            int hitCount = Physics.RaycastNonAlloc(ray, _hoverHitBuffer, 300f);
            for (int i = 0; i < hitCount; i++)
            {
                if (_hoverHitBuffer[i].collider == null) continue;
                var hitBldg = _hoverHitBuffer[i].collider.GetComponentInParent<BuildingInstance>();
                if (hitBldg != null && !hitBldg.IsDestroyed)
                {
                    // Clicked a non-garrison building (not a garrison click)
                    return false;
                }
            }

            if (!TryRaycastGround(ray, out Vector3 hitPos) || !_director.Territory.IsInsidePlayableZones(hitPos)) return false;
            Vector2Int zone = _director.Territory.WorldToZone(hitPos);
            Faction zoneOwner = _director.Territory.GetZoneOwner(zone);
            if (!_director.AreEnemies(LocalFaction, zoneOwner)) return false;
            if (_director.Territory.FindCompletedMilitiaGarrisonInZone(zone, zoneOwner, _director.Buildings) == null) return false;
            if (_director.Fog != null && !_director.Fog.IsZoneExplored(LocalFaction, zone)) return false;
            if (!_director.Territory.IsZoneAdjacentToFaction(zone, LocalFaction)) return false;

            return DispatchMilitiaAttack(zone, hitPos);
        }

        public bool TryIdleClickOwnWatchtower(Vector2 screenPos)
        {
            if (_director == null || _cam == null) return false;
            if (!TryFindOwnRallyWatchtower(screenPos, out BuildingInstance tower)) return false;
            bool ok = DispatchSetRallyTower(tower);
            if (ok) _hoverCacheValid = false;
            return ok;
        }

        private bool DispatchSetRallyTower(BuildingInstance tower)
        {
            if (tower == null || _director == null) return false;
            if (OnCustomSetRallyTowerRequest != null)
            {
                return OnCustomSetRallyTowerRequest(tower);
            }
            if (_director.TrySetRallyWatchtower(LocalFaction, tower, out string msg))
            {
                return true;
            }
            FloatingFeedback.SpawnText(tower.transform.position + Vector3.up * 1.4f, msg, Palette.AlertCoral, 0.9f);
            return false;
        }

        private bool TryFindOwnRallyWatchtower(Vector2 screenPos, out BuildingInstance tower)
        {
            tower = null;
            if (_director == null || _cam == null) return false;

            Ray ray = _cam.ScreenPointToRay(screenPos);
            BuildingInstance closestHit = null;
            float bestDist = float.MaxValue;
            int hitCount = Physics.RaycastNonAlloc(ray, _hoverHitBuffer, 300f);
            for (int i = 0; i < hitCount; i++)
            {
                if (_hoverHitBuffer[i].collider == null) continue;
                var b = _hoverHitBuffer[i].collider.GetComponentInParent<BuildingInstance>();
                if (b != null && !b.IsDestroyed && _hoverHitBuffer[i].distance < bestDist)
                {
                    bestDist = _hoverHitBuffer[i].distance;
                    closestHit = b;
                }
            }

            if (closestHit != null)
            {
                if (closestHit.Type == BuildingType.DefenseTower
                    && closestHit.Owner == LocalFaction
                    && closestHit.State == BuildingState.Complete)
                {
                    tower = closestHit;
                    return true;
                }
                return false;
            }

            if (!TryRaycastGround(ray, out Vector3 hitPos))
                return false;

            float bestProx = float.MaxValue;
            BuildingInstance nearTower = null;
            for (int i = 0; i < _director.Buildings.Count; i++)
            {
                BuildingInstance b = _director.Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != LocalFaction || b.Type != BuildingType.DefenseTower || b.State != BuildingState.Complete)
                {
                    continue;
                }
                float d = PlanarDist(hitPos, b.transform.position);
                if (d <= b.Spec.FootprintRadius + 1.2f && d < bestProx)
                {
                    bestProx = d;
                    nearTower = b;
                }
            }

            if (nearTower != null)
            {
                tower = nearTower;
                return true;
            }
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
            else if (kb.digit9Key.wasPressedThisFrame) ToggleBuild(BuildingType.MilitiaGarrison);
            else if (kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) ToggleDemolishMode();
        }

        private void ToggleBuild(BuildingType t)
        {
            if (SelectedType == t) SelectBuilding(null);
            else SelectBuilding(t);
        }
    }
}
