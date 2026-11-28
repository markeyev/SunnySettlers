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
            ClearPreview();

            if (!type.HasValue)
            {
                HoverStatusText = "";
                return;
            }

            _previewRoot = new GameObject($"Preview_{type.Value}");
            BuildingVisualRefs refs = ToyBuildingFactory.Build(type.Value, Faction.Blue, _previewRoot.transform);
            ToyBuildingFactory.SetVisibleStage(refs, BuildingState.Complete, 1f);
            _previewRenderers = _previewRoot.GetComponentsInChildren<Renderer>();

            BuildingSpec spec = GameConfig.GetSpec(type.Value);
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

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                HoverStatusText = "";
                return;
            }

            Vector2 screenPos = mouse.position.ReadValue();
            Ray ray = _cam.ScreenPointToRay(screenPos);
            if (!_groundPlane.Raycast(ray, out float enter))
            {
                if (_previewRoot != null) _previewRoot.SetActive(false);
                return;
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

            bool validSpot = _director.Territory.IsValidBuildSpot(bType, Faction.Blue, hitPos, _director.Buildings, out bool isAssault, out string reason);
            bool canAfford = _director.BlueEconomy.CanAfford(spec.WoodCost, spec.StoneCost, spec.FoodCost);
            bool hasSoldiers = !isAssault || _director.GetAvailableSoldiers(Faction.Blue).Count > 0;

            HoverIsValid = validSpot && canAfford && hasSoldiers;
            HoverIsAssault = isAssault && HoverIsValid;

            if (!canAfford) HoverStatusText = $"Need {spec.WoodCost} Wood & {spec.StoneCost} Stone";
            else if (!validSpot) HoverStatusText = reason;
            else if (isAssault && !hasSoldiers) HoverStatusText = "Need at least 1 idle Soldier to attack enemy land!";
            else if (isAssault) HoverStatusText = $"CLICK TO INVADE WITH ARMY! ({_director.GetAvailableSoldiers(Faction.Blue).Count} Soldiers ready)";
            else HoverStatusText = $"Click to place {spec.DisplayName}";

            Material tint = HoverIsAssault ? _assaultMat : (HoverIsValid ? _validMat : _invalidMat);
            if (_previewRenderers != null)
            {
                for (int i = 0; i < _previewRenderers.Length; i++)
                {
                    if (_previewRenderers[i] != null) _previewRenderers[i].sharedMaterial = tint;
                }
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (_director.TryPlaceBuilding(Faction.Blue, bType, hitPos, out string msg))
                {
                    SelectBuilding(null);
                }
                else
                {
                    FloatingFeedback.SpawnText(hitPos + Vector3.up * 1.2f, msg, Palette.AlertCoral, 0.9f);
                }
            }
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
