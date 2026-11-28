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
        public string HoverStatusText { get; private set; } = "";
        public bool HoverIsValid { get; private set; }
        public bool HoverIsAssault { get; private set; }

        private SettlementDirector _director;
        private Camera _cam;
        private GameObject _previewRoot;
        private GameObject _rangeRing;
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
            SelectedType = type;
            _selectedFrame = Time.frameCount;
            ClearPreview();

            if (!type.HasValue)
            {
                HoverStatusText = "";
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
                return;
            }

            HandleHotkeys();

            if (!SelectedType.HasValue || _director == null)
            {
                HoverStatusText = "";
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            if (mouse.rightButton.wasPressedThisFrame || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                SelectBuilding(null);
                return;
            }

            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;

            if (EventSystem.current != null && IsScreenPosOverUI(mouse.position.ReadValue()))
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                HoverStatusText = "";
                return;
            }

            Vector2 screenPos = mouse.position.ReadValue();
            bool clickLeft = mouse.leftButton.wasPressedThisFrame && Time.frameCount != _selectedFrame;
            TryProcessPointerAt(screenPos, clickLeft);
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
            if (!canAfford) HoverStatusText = $"Need {spec.WoodCost} Wood & {spec.StoneCost} Stone";
            else if (!validSpot) HoverStatusText = reason;
            else if (isAssault && !hasSoldiers) HoverStatusText = "Need at least 1 idle Soldier to attack an enemy zone!";
            else if (isAssault) HoverStatusText = $"ATTACK ZONE ({zone.x},{zone.y})! Soldiers fight & destroy enemy tower first ({_director.GetAvailableSoldiers(Faction.Blue).Count} ready)";
            else if (bType == BuildingType.DefenseTower)
                HoverStatusText = stoneLeft > 0
                    ? $"Click to claim Neutral Zone ({zone.x},{zone.y}) [{stoneLeft} Stone!]"
                    : $"Click to claim Neutral Zone ({zone.x},{zone.y})";
            else if (bType == BuildingType.StoneQuarry)
                HoverStatusText = $"Click to place Stone Quarry in Zone ({zone.x},{zone.y}) — {stoneLeft} Stone left";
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
        }

        private void ToggleBuild(BuildingType t)
        {
            if (SelectedType == t) SelectBuilding(null);
            else SelectBuilding(t);
        }
    }
}
