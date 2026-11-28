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
            if (type.HasValue) SetDemolishMode(false);
            SelectedType = type;
            _selectedFrame = Time.frameCount;
            ClearPreview();

            if (!type.HasValue)
            {
                if (!IsDemolishMode) HoverStatusText = "";
                return;
            }

            _previewRoot = new GameObject($"Preview_{type.Value}");
            BuildingVisualRefs refs = ToyBuildingFactory.Build(type.Value, Faction.Blue, _previewRoot.transform);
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
                HoverStatusText = "REMOVE MODE: Click your house or Defense Tower (Esc / Right-click exits)";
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
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                if (_demolishRing != null) _demolishRing.SetActive(false);
                return;
            }

            HandleHotkeys();

            if ((!SelectedType.HasValue && !IsDemolishMode) || _director == null)
            {
                if (_demolishRing != null) _demolishRing.SetActive(false);
                HoverStatusText = "";
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            if (mouse.rightButton.wasPressedThisFrame || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                SelectBuilding(null);
                SetDemolishMode(false);
                return;
            }

            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;

            if (EventSystem.current != null && IsScreenPosOverUI(mouse.position.ReadValue()))
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                if (_demolishRing != null) _demolishRing.SetActive(false);
                if (!IsDemolishMode) HoverStatusText = "";
                return;
            }

            Vector2 screenPos = mouse.position.ReadValue();
            bool clickLeft = mouse.leftButton.wasPressedThisFrame && Time.frameCount != _selectedFrame;
            if (IsDemolishMode)
            {
                TryProcessDemolishAt(screenPos, clickLeft);
            }
            else
            {
                TryProcessPointerAt(screenPos, clickLeft);
            }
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
            RaycastHit[] hits = Physics.RaycastAll(ray, 300f);
            float bestHitDist = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                BuildingInstance b = hits[i].collider != null ? hits[i].collider.GetComponentInParent<BuildingInstance>() : null;
                if (b != null && !b.IsDestroyed && hits[i].distance < bestHitDist)
                {
                    bestHitDist = hits[i].distance;
                    target = b;
                }
            }

            if (target == null && _groundPlane.Raycast(ray, out float enter))
            {
                Vector3 hitPos = ray.GetPoint(enter);
                float bestProx = float.MaxValue;
                for (int i = 0; i < _director.Buildings.Count; i++)
                {
                    BuildingInstance b = _director.Buildings[i];
                    if (b == null || b.IsDestroyed) continue;
                    float d = Vector3.Distance(hitPos, b.transform.position);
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

            if (target.Owner != Faction.Blue)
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
                if (_director.TryDemolishBuilding(Faction.Blue, target, out string msg))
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
            if (!_groundPlane.Raycast(ray, out float enter))
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                return false;
            }

            Vector3 hitPos = ray.GetPoint(enter);
            hitPos.y = 0f;

            if (_previewRoot != null)
            {
                _previewRoot.SetActive(true);
                _previewRoot.transform.position = hitPos;
            }

            BuildingType bType = SelectedType.Value;
            BuildingSpec spec = GameConfig.GetSpec(bType);
            Vector2Int zone = _director.Territory.WorldToZone(hitPos);

            bool validSpot = _director.Territory.IsValidBuildSpot(bType, Faction.Blue, hitPos, _director.Buildings, _director.ActiveAssaults, out bool isAssault, out string reason);
            bool canAfford = _director.BlueEconomy.CanAfford(spec.WoodCost, spec.StoneCost, spec.FoodCost);
            bool hasSoldiers = !isAssault || _director.GetAvailableSoldiers(Faction.Blue).Count > 0;

            HoverIsValid = validSpot && canAfford && hasSoldiers;
            HoverIsAssault = isAssault && HoverIsValid;

            int stoneLeft = _director.GetRemainingStoneInZone(zone);
            int treesLeft = _director.GetTreeCountInZone(zone);
            int deerLeft = _director.GetDeerCountInZone(zone);
            if (!canAfford) HoverStatusText = $"Need {spec.WoodCost} Wood & {spec.StoneCost} Stone";
            else if (!validSpot) HoverStatusText = reason;
            else if (isAssault && !hasSoldiers) HoverStatusText = "Need at least 1 idle Soldier to attack an enemy zone!";
            else if (isAssault) HoverStatusText = $"ATTACK ZONE ({zone.x},{zone.y})! Soldiers fight & destroy enemy tower first ({_director.GetAvailableSoldiers(Faction.Blue).Count} ready)";
            else if (bType == BuildingType.DefenseTower)
                HoverStatusText = stoneLeft > 0
                    ? $"Click to claim Neutral Zone ({zone.x},{zone.y}) [{stoneLeft} Stone!]"
                    : (deerLeft > 0 ? $"Click to claim Neutral Zone ({zone.x},{zone.y}) [{deerLeft} Deer]" : $"Click to claim Neutral Zone ({zone.x},{zone.y})");
            else if (bType == BuildingType.StoneQuarry)
                HoverStatusText = $"Click to place Stone Quarry in Zone ({zone.x},{zone.y}) — {stoneLeft} Stone in zone";
            else if (bType == BuildingType.Woodcutter)
                HoverStatusText = $"Click to place Woodcutter in Zone ({zone.x},{zone.y}) — {treesLeft} Trees in zone";
            else if (bType == BuildingType.HunterLodge)
                HoverStatusText = $"Click to place Hunter's Lodge in Zone ({zone.x},{zone.y}) — {deerLeft} Deer in zone";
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
                if (_director.TryPlaceBuilding(Faction.Blue, bType, hitPos, out string msg))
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

        private bool IsScreenPosOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var ped = new PointerEventData(es) { position = screenPos };
            var results = new System.Collections.Generic.List<RaycastResult>();
            es.RaycastAll(ped, results);
            return results.Count > 0;
        }

        private void HandleHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) ToggleBuild(BuildingType.Woodcutter);
            else if (kb.digit2Key.wasPressedThisFrame) ToggleBuild(BuildingType.StoneQuarry);
            else if (kb.digit3Key.wasPressedThisFrame) ToggleBuild(BuildingType.HunterLodge);
            else if (kb.digit4Key.wasPressedThisFrame) ToggleBuild(BuildingType.Barracks);
            else if (kb.digit5Key.wasPressedThisFrame) ToggleBuild(BuildingType.DefenseTower);
            else if (kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) ToggleDemolishMode();
        }

        private void ToggleBuild(BuildingType t)
        {
            if (SelectedType == t) SelectBuilding(null);
            else SelectBuilding(t);
        }
    }
}
