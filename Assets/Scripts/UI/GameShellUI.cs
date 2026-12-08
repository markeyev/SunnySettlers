using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SunnySettlers.Audio;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.Networking;

namespace SunnySettlers.UI
{
    /// <summary>
    /// Complete palette-styled UI shell (Title, Playing HUD, Pause/Settings, Victory/Defeat, Transitions)
    /// rendered on a ScreenSpaceCamera Canvas attached to the dedicated UICamera overlay.
    /// </summary>
    public class GameShellUI : MonoBehaviour
    {
        public static GameShellUI Instance { get; private set; }

        private Canvas _canvas;
        private Sprite _panelSprite;
        private GameObject _titlePanel;
        private GameObject _hudPanel;
        private GameObject _pausePanel;
        private GameObject _endPanel;
        private GameObject _pvpLobbyPanel;
        private GameObject _pvpHostSection;
        private GameObject _pvpJoinSection;
        private TextMeshProUGUI _pvpHeadingText;
        private TextMeshProUGUI _pvpCodeText;
        private TextMeshProUGUI _pvpStatusText;
        private TMP_InputField _pvpJoinInput;
        private Image _fadeOverlay;

        private TextMeshProUGUI _titlePromptText;
        private TextMeshProUGUI _woodText;
        private TextMeshProUGUI _stoneText;
        private TextMeshProUGUI _foodText;
        private TextMeshProUGUI _soldiersText;
        private TextMeshProUGUI _armyGrowthText;
        private TextMeshProUGUI _villagersText;
        private TextMeshProUGUI _territoryText;
        private Image _blueTerritoryFill;
        private Image _redTerritoryFill;
        private Button _speedBtn;
        private TextMeshProUGUI _speedBtnLabel;
        private TextMeshProUGUI _placementBannerText;
        private GameObject _placementBannerObj;
        private TextMeshProUGUI _toastText;
        private CanvasGroup _toastGroup;
        private float _toastTimer;

        private TextMeshProUGUI _endHeading;
        private TextMeshProUGUI _endSummary;
        private RectTransform _endCardRect;

        private GameObject _hoverTooltipObj;
        private RectTransform _hoverTooltipRect;
        private TextMeshProUGUI _hoverTitleText;
        private TextMeshProUGUI _hoverDetailText;
        private Outline _hoverBorderOutline;

        private readonly Dictionary<BuildingType, Image> _cardBackgrounds = new Dictionary<BuildingType, Image>();
        private readonly Dictionary<BuildingType, TextMeshProUGUI> _cardCapLabels = new Dictionary<BuildingType, TextMeshProUGUI>();
        private readonly int[] _lastCardBuiltCount = new int[16];
        private readonly int[] _lastCardCap = new int[16];
        private Image _removeCardBg;
        private TextMeshProUGUI _removeTitleText;

        private SettlementDirector _director;
        private BuildPlacementController _placement;
        private float _titlePulsePhase;

        private float _dispWood, _dispStone, _dispFood;
        private int _lastWoodInt = -1, _lastStoneInt = -1, _lastFoodInt = -1, _lastStorageCap = -1;
        private int _lastBlueSoldiers = -1, _lastBlueFolk = -1;
        private int _lastBlueZones = -1, _lastRedZones = -1, _lastEnemySoldiers = -1;
        private Faction _lastLocalFaction = Faction.None;
        private string _lastArmyGrowthStr, _lastSpeedStr, _lastBannerStr, _lastHoverTitle, _lastHoverDetail;

        private TextMeshProUGUI _versionBadgeText;
        private TextMeshProUGUI _fpsCapBtnLabel;
        private TextMeshProUGUI _qualityBtnLabel;
        private MatchMode _lastVersionMatchMode = (MatchMode)(-1);
        private bool _versionBadgeInitialized;

        public TextMeshProUGUI VersionLabel => _versionBadgeText;
        public string VersionLabelText => _versionBadgeText != null ? _versionBadgeText.text : string.Empty;
        public bool IsPvPLobbyOpen => _pvpLobbyPanel != null && _pvpLobbyPanel.activeSelf;

        public void SetPvPLobbyOverlayActiveForTest(bool active)
        {
            if (_pvpLobbyPanel != null) _pvpLobbyPanel.SetActive(active);
        }

        private Faction LocalFaction => _director != null ? _director.LocalFaction : Faction.Blue;
        private Faction EnemyFaction => FactionUtility.GetEnemy(LocalFaction);

        private void Awake()
        {
            Instance = this;
        }

        public void Initialize(Camera uiCamera, SettlementDirector director, BuildPlacementController placement)
        {
            _director = director;
            _placement = placement;
            _panelSprite = ToyIconGenerator.CreateRoundedRectSprite();

            if (_director != null)
            {
                _director.OnStatusToast += ShowToast;
                FactionEconomy localEcon = _director.GetEconomy(LocalFaction);
                if (localEcon != null)
                {
                    _dispWood = localEcon.Wood;
                    _dispStone = localEcon.Stone;
                    _dispFood = localEcon.Food;
                }
            }

            CreateCanvas(uiCamera);
            BuildTitleScreen();
            BuildPvPLobbyOverlay();
            BuildPlayingHud();
            BuildPauseOverlay();
            BuildEndOverlay();
            BuildVersionBadge();
            BuildFrameStatsOverlay();
            BuildFadeScrim();
            HookPvPSessionEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            UnhookPvPSessionEvents();
        }

        public void SyncState(GameState state, bool playerWon = false)
        {
            StopCoroutine(nameof(FadeTransitionRoutine));
            StartCoroutine(FadeTransitionRoutine(state, playerWon));
        }

        public void ApplyStateImmediate(GameState state, bool playerWon = false)
        {
            _titlePanel.SetActive(state == GameState.Title);
            if (state != GameState.Title && _pvpLobbyPanel != null)
            {
                _pvpLobbyPanel.SetActive(false);
            }
            _hudPanel.SetActive(state == GameState.Playing || state == GameState.Paused);
            _pausePanel.SetActive(state == GameState.Paused);
            _endPanel.SetActive(state == GameState.Victory || state == GameState.Defeat);

            if (state == GameState.Paused)
            {
                RefreshPauseSettingsLabels();
            }

            if (state == GameState.Victory || state == GameState.Defeat)
            {
                PopulateEndPanel(state == GameState.Victory);
            }
        }

        private IEnumerator FadeTransitionRoutine(GameState state, bool playerWon)
        {
            if (_fadeOverlay != null)
            {
                yield return Ease.Tween(0.15f, t =>
                {
                    Color c = Palette.ShadowSlate;
                    c.a = t * 0.85f;
                    _fadeOverlay.color = c;
                }, Ease.OutCubic, true);
            }

            ApplyStateImmediate(state, playerWon);

            if (_fadeOverlay != null)
            {
                yield return Ease.Tween(0.18f, t =>
                {
                    Color c = Palette.ShadowSlate;
                    c.a = (1f - t) * 0.85f;
                    _fadeOverlay.color = c;
                }, Ease.OutCubic, true);
            }
        }

        private void CreateCanvas(Camera uiCamera)
        {
            int uiLayer = LayerMask.NameToLayer("UI");
            gameObject.layer = uiLayer >= 0 ? uiLayer : 5;

            _canvas = gameObject.AddComponent<Canvas>();
            if (uiCamera != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = uiCamera;
                _canvas.planeDistance = 5f;
            }
            else
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            _canvas.sortingOrder = 10;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();
        }

        private void BuildTitleScreen()
        {
            _titlePanel = CreateContainer("TitleScreen", transform, new Vector2(0f, 0f), new Vector2(1f, 1f));

            // Top-center title card framing the sunlit village below cleanly
            var titleCard = CreatePanel("TitleBanner", _titlePanel.transform, new Vector2(0.5f, 0.77f), new Vector2(0.5f, 0.77f), new Vector2(680f, 148f), Vector2.zero, new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.90f));
            titleCard.GetComponent<Image>().raycastTarget = false;
            AddStyledBorder(titleCard, Palette.AccentGold);

            var titleTmp = CreateText(titleCard.transform, "GameTitle", "SUNNY SETTLERS", 54, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 20f), new Vector2(640f, 76f));
            titleTmp.outlineWidth = 0.24f;
            titleTmp.outlineColor = Palette.UiTextDark;

            CreateText(titleCard.transform, "Subtitle", "HANDCRAFTED TOY-DIORAMA KINGDOM SKIRMISH", 17, Palette.UiParchment, TextAlignmentOptions.Center, new Vector2(0f, -36f), new Vector2(600f, 32f));

            var playBtn = CreateButton(_titlePanel.transform, "PlayButton", "PLAY VS AI", new Vector2(0.5f, 0.28f), new Vector2(280f, 54f), Palette.ValidMint, Palette.UiTextLight, 22, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.ConfigureMatch(MatchMode.SinglePlayerVsAI, Faction.Blue);
                GameManager.Instance?.StartNewGame();
            });
            _titlePromptText = playBtn.GetComponentInChildren<TextMeshProUGUI>();

            var hostBtn = CreateButton(_titlePanel.transform, "HostPvpButton", "HOST 1v1 PVP", new Vector2(0.5f, 0.19f), new Vector2(210f, 46f), Palette.TeamBlue, Palette.UiTextLight, 17, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                OpenPvPLobby(isHost: true);
            });
            hostBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-114f, 0f);

            var joinBtn = CreateButton(_titlePanel.transform, "JoinPvpButton", "JOIN 1v1 PVP", new Vector2(0.5f, 0.19f), new Vector2(210f, 46f), Palette.AccentGold, Palette.UiTextDark, 17, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                OpenPvPLobby(isHost: false);
            });
            joinBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(114f, 0f);

            CreateButton(_titlePanel.transform, "QuitTitleButton", "QUIT TO DESKTOP", new Vector2(0.5f, 0.09f), new Vector2(220f, 40f), Palette.UiWoodPanel, Palette.UiParchment, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.QuitGame();
            });
        }

        private void BuildPvPLobbyOverlay()
        {
            _pvpLobbyPanel = CreatePanel("PvPLobbyOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(Palette.ShadowSlate.r, Palette.ShadowSlate.g, Palette.ShadowSlate.b, 0.72f));
            var card = CreatePanel("PvPLobbyCard", _pvpLobbyPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(520f, 340f), Vector2.zero, Palette.UiWoodPanel);
            AddStyledBorder(card, Palette.AccentGold);

            _pvpHeadingText = CreateText(card.transform, "PvPHeading", "1v1 ONLINE PVP", 28, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 118f), new Vector2(460f, 44f));

            // Host section
            _pvpHostSection = CreateContainer("HostSection", card.transform, Vector2.zero, Vector2.one);
            var codeBg = CreatePanel("CodeBox", _pvpHostSection.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(300f, 56f), new Vector2(-60f, 34f), Palette.ShadowSlate);
            AddStyledBorder(codeBg, Palette.UiWoodBorder);
            _pvpCodeText = CreateText(codeBg.transform, "RoomCode", "CREATING...", 26, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(280f, 46f));

            var copyBtn = CreateButton(_pvpHostSection.transform, "CopyCodeBtn", "COPY", new Vector2(0.5f, 0.5f), new Vector2(104f, 56f), Palette.UiParchment, Palette.UiTextDark, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                string code = PvPSessionManager.Instance != null ? PvPSessionManager.Instance.CurrentJoinCode : "";
                if (!string.IsNullOrEmpty(code))
                {
                    GUIUtility.systemCopyBuffer = code;
                    ShowToast($"Copied code: {code}", false);
                }
            });
            copyBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(154f, 34f);

            // Join section
            _pvpJoinSection = CreateContainer("JoinSection", card.transform, Vector2.zero, Vector2.one);
            var inputBg = CreatePanel("JoinCodeInput", _pvpJoinSection.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(280f, 52f), new Vector2(-68f, 34f), Palette.UiParchment);
            AddStyledBorder(inputBg, Palette.UiTextDark);

            var textArea = CreateContainer("TextArea", inputBg.transform, Vector2.zero, Vector2.one);
            var taRect = textArea.GetComponent<RectTransform>();
            taRect.offsetMin = new Vector2(12f, 6f);
            taRect.offsetMax = new Vector2(-12f, -6f);
            textArea.AddComponent<RectMask2D>();

            var placeholder = CreateText(textArea.transform, "Placeholder", "ENTER ROOM CODE", 18, new Color(0.45f, 0.40f, 0.34f, 0.85f), TextAlignmentOptions.Center, Vector2.zero, new Vector2(256f, 40f));
            var inputText = CreateText(textArea.transform, "Text", "", 22, Palette.UiTextDark, TextAlignmentOptions.Center, Vector2.zero, new Vector2(256f, 40f));

            _pvpJoinInput = inputBg.AddComponent<TMP_InputField>();
            _pvpJoinInput.textViewport = taRect;
            _pvpJoinInput.textComponent = inputText;
            _pvpJoinInput.placeholder = placeholder;
            _pvpJoinInput.characterLimit = 10;
            _pvpJoinInput.characterValidation = TMP_InputField.CharacterValidation.Alphanumeric;

            var joinGoBtn = CreateButton(_pvpJoinSection.transform, "ConfirmJoinBtn", "JOIN", new Vector2(0.5f, 0.5f), new Vector2(118f, 52f), Palette.ValidMint, Palette.UiTextLight, 18, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                if (_pvpJoinInput != null)
                {
                    PvPSessionManager.Instance?.StartJoinRelayFromUI(_pvpJoinInput.text);
                }
            });
            joinGoBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(142f, 34f);

            _pvpStatusText = CreateText(card.transform, "PvPStatus", "Waiting...", 15, Palette.UiParchment, TextAlignmentOptions.Center, new Vector2(0f, -46f), new Vector2(460f, 58f));

            var cancelBtn = CreateButton(card.transform, "CancelPvpBtn", "BACK TO TITLE", new Vector2(0.5f, 0.5f), new Vector2(220f, 44f), Palette.RoofTerracotta, Palette.UiTextLight, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                PvPSessionManager.Instance?.ShutdownImmediate();
                _pvpLobbyPanel.SetActive(false);
            });
            cancelBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -120f);

            _pvpLobbyPanel.SetActive(false);
        }

        private void OpenPvPLobby(bool isHost)
        {
            if (_pvpLobbyPanel == null) return;
            _pvpLobbyPanel.SetActive(true);
            _pvpHostSection?.SetActive(isHost);
            _pvpJoinSection?.SetActive(!isHost);

            if (isHost)
            {
                if (_pvpHeadingText != null) _pvpHeadingText.text = "HOST 1v1 PVP (BLUE)";
                if (_pvpCodeText != null) _pvpCodeText.text = "CREATING...";
                if (_pvpStatusText != null)
                {
                    _pvpStatusText.color = Palette.UiParchment;
                    _pvpStatusText.text = "Signing in and allocating Relay room...";
                }
                PvPSessionManager.Instance?.StartHostRelayFromUI();
            }
            else
            {
                if (_pvpHeadingText != null) _pvpHeadingText.text = "JOIN 1v1 PVP (RED)";
                if (_pvpJoinInput != null)
                {
                    _pvpJoinInput.text = "";
                    _pvpJoinInput.ActivateInputField();
                }
                if (_pvpStatusText != null)
                {
                    _pvpStatusText.color = Palette.UiParchment;
                    _pvpStatusText.text = "Enter your friend's room code and click JOIN.";
                }
            }
        }

        private void HookPvPSessionEvents()
        {
            var mgr = PvPSessionManager.Instance;
            if (mgr == null) return;
            mgr.OnLobbyStatusChanged += HandleLobbyStatus;
            mgr.OnJoinCodeReady += HandleLobbyCodeReady;
            mgr.OnLobbyError += HandleLobbyError;
            mgr.OnSessionClosed += HandleSessionClosed;
        }

        private void UnhookPvPSessionEvents()
        {
            var mgr = PvPSessionManager.Instance;
            if (mgr == null) return;
            mgr.OnLobbyStatusChanged -= HandleLobbyStatus;
            mgr.OnJoinCodeReady -= HandleLobbyCodeReady;
            mgr.OnLobbyError -= HandleLobbyError;
            mgr.OnSessionClosed -= HandleSessionClosed;
        }

        private void HandleLobbyStatus(string msg)
        {
            if (_pvpStatusText == null) return;
            _pvpStatusText.color = Palette.UiParchment;
            _pvpStatusText.text = msg;
        }

        private void HandleLobbyCodeReady(string code)
        {
            if (_pvpCodeText != null)
            {
                _pvpCodeText.text = string.IsNullOrEmpty(code) ? "---" : code;
            }
        }

        private void HandleLobbyError(string err)
        {
            if (_pvpStatusText != null)
            {
                _pvpStatusText.color = Palette.AlertCoral;
                _pvpStatusText.text = err;
            }
            ShowToast(err, true);
        }

        private void HandleSessionClosed(string reason)
        {
            ShowToast(reason, true);
        }

        private void BuildPlayingHud()
        {
            _hudPanel = CreateContainer("PlayingHUD", transform, Vector2.zero, Vector2.one);

            // Top Wooden Resource Bar
            var topBar = CreatePanel("TopResourceBar", _hudPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1180f, 62f), new Vector2(0f, -40f), new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.94f));
            AddStyledBorder(topBar, Palette.UiWoodBorder);

            _woodText = CreateResourceChip(topBar.transform, "WoodChip", ToyIconGenerator.CreateResourceIcon(ResourceType.Wood), "WOOD", -470f);
            _stoneText = CreateResourceChip(topBar.transform, "StoneChip", ToyIconGenerator.CreateResourceIcon(ResourceType.Stone), "STONE", -330f);
            _foodText = CreateResourceChip(topBar.transform, "FoodChip", ToyIconGenerator.CreateResourceIcon(ResourceType.Food), "FOOD", -190f);

            _soldiersText = CreateText(topBar.transform, "SoldiersCount", "ARMY: 2/8", 16, Palette.GetFactionColor(LocalFaction, true), TextAlignmentOptions.Left, new Vector2(-38f, 10f), new Vector2(148f, 24f));
            _armyGrowthText = CreateText(topBar.transform, "ArmyGrowthStatus", "Build [6] Barracks", 11, Palette.AccentGold, TextAlignmentOptions.Left, new Vector2(-38f, -11f), new Vector2(180f, 20f));
            _villagersText = CreateText(topBar.transform, "VillagersCount", "FOLK: 5", 16, Palette.UiParchment, TextAlignmentOptions.Left, new Vector2(105f, 0f), new Vector2(110f, 36f));

            // Territory Tug-of-War Bar
            var terrBg = CreatePanel("TerritoryBarBg", topBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(230f, 22f), new Vector2(275f, -10f), Palette.ShadowSlate);
            terrBg.GetComponent<Image>().raycastTarget = false;
            var blueFillObj = CreatePanel("BlueTerrFill", terrBg.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, Palette.TeamBlue);
            _blueTerritoryFill = blueFillObj.GetComponent<Image>();
            _blueTerritoryFill.raycastTarget = false;
            _blueTerritoryFill.type = Image.Type.Filled;
            _blueTerritoryFill.fillMethod = Image.FillMethod.Horizontal;
            _blueTerritoryFill.fillOrigin = 0;

            var redFillObj = CreatePanel("RedTerrFill", terrBg.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, Palette.TeamRed);
            _redTerritoryFill = redFillObj.GetComponent<Image>();
            _redTerritoryFill.raycastTarget = false;
            _redTerritoryFill.type = Image.Type.Filled;
            _redTerritoryFill.fillMethod = Image.FillMethod.Horizontal;
            _redTerritoryFill.fillOrigin = 1;

            _territoryText = CreateText(topBar.transform, "TerritoryLabel", "ZONES 1v1  |  RED ARMY: 2", 13, Palette.UiParchment, TextAlignmentOptions.Center, new Vector2(275f, 14f), new Vector2(260f, 24f));

            // Speed & Pause Buttons
            var speedBtn = CreateButton(topBar.transform, "SpeedButton", "1x", new Vector2(0.5f, 0.5f), new Vector2(58f, 40f), Palette.UiParchment, Palette.UiTextDark, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.ToggleSpeed();
            });
            speedBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(445f, 0f);
            _speedBtn = speedBtn.GetComponent<Button>();
            _speedBtnLabel = speedBtn.GetComponentInChildren<TextMeshProUGUI>();

            var pauseBtn = CreateButton(topBar.transform, "PauseButton", "PAUSE", new Vector2(0.5f, 0.5f), new Vector2(86f, 40f), Palette.RoofTerracotta, Palette.UiTextLight, 15, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.TogglePause();
            });
            pauseBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(525f, 0f);

            // Placement Status Banner
            _placementBannerObj = CreatePanel("PlacementBanner", _hudPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(720f, 38f), new Vector2(0f, 138f), new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.92f));
            _placementBannerObj.GetComponent<Image>().raycastTarget = false;
            _placementBannerText = CreateText(_placementBannerObj.transform, "BannerTxt", "", 15, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(700f, 32f));
            _placementBannerObj.SetActive(false);

            // Bottom 8-House + [X] Remove Build Dock
            var dock = CreatePanel("BuildDock", _hudPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1256f, 106f), new Vector2(0f, 62f), new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.94f));
            AddStyledBorder(dock, Palette.UiWoodBorder);

            for (int i = 0; i < GameConfig.BuildableOrder.Length; i++)
            {
                BuildingType bType = GameConfig.BuildableOrder[i];
                BuildingSpec spec = GameConfig.GetSpec(bType);
                float x = -544f + i * 136f;
                CreateBuildingCard(dock.transform, bType, spec, x);
            }
            CreateRemoveCard(dock.transform, 544f);

            // Right-Side Event Toast Feed
            var toastObj = CreatePanel("EventToast", _hudPanel.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(360f, 64f), new Vector2(-200f, -118f), new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.92f));
            toastObj.GetComponent<Image>().raycastTarget = false;
            AddStyledBorder(toastObj, Palette.AccentGold);
            _toastGroup = toastObj.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;
            _toastGroup.interactable = false;
            _toastText = CreateText(toastObj.transform, "ToastTxt", "", 15, Palette.UiParchment, TextAlignmentOptions.Center, Vector2.zero, new Vector2(336f, 52f));

            // Cursor-following World Hover Inspector Tooltip
            _hoverTooltipObj = CreatePanel("WorldHoverTooltip", _hudPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(368f, 58f), Vector2.zero, new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.94f));
            _hoverTooltipObj.GetComponent<Image>().raycastTarget = false;
            _hoverBorderOutline = AddStyledBorder(_hoverTooltipObj, Palette.AccentGold);
            _hoverTooltipRect = _hoverTooltipObj.GetComponent<RectTransform>();
            _hoverTitleText = CreateText(_hoverTooltipObj.transform, "HoverTitle", "", 13, Palette.AccentGold, TextAlignmentOptions.Left, new Vector2(0f, 12f), new Vector2(342f, 22f));
            _hoverDetailText = CreateText(_hoverTooltipObj.transform, "HoverDetail", "", 11, Palette.UiParchment, TextAlignmentOptions.Left, new Vector2(0f, -11f), new Vector2(342f, 22f));
            _hoverTooltipObj.SetActive(false);
        }

        private void CreateBuildingCard(Transform parent, BuildingType bType, BuildingSpec spec, float xOffset)
        {
            var cardObj = CreatePanel($"Card_{bType}", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(130f, 90f), new Vector2(xOffset, 0f), Palette.UiParchment);
            Image bg = cardObj.GetComponent<Image>();
            _cardBackgrounds[bType] = bg;

            var btn = cardObj.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                if (_placement != null)
                {
                    if (_placement.SelectedType == bType) _placement.SelectBuilding(null);
                    else _placement.SelectBuilding(bType);
                }
            });

            var iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(cardObj.transform, false);
            iconObj.layer = gameObject.layer;
            var iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchoredPosition = new Vector2(-42f, 4f);
            iconRect.sizeDelta = new Vector2(32f, 32f);
            var iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = ToyIconGenerator.CreateBuildingIcon(bType);
            iconImg.color = Palette.PureWhitePreserve;
            iconImg.raycastTarget = false;

            string shortName = bType == BuildingType.DefenseTower ? "TOWER *"
                : (bType == BuildingType.PathfinderLodge ? "SCOUT"
                : (bType == BuildingType.FishermanHut ? "FISHER"
                : (bType == BuildingType.HunterLodge ? "HUNTER"
                : (bType == BuildingType.StoneQuarry ? "QUARRY"
                : (bType == BuildingType.Woodcutter ? "LUMBER" : spec.DisplayName.ToUpper())))));
            string title = $"[{spec.Hotkey}] {shortName}";
            CreateText(cardObj.transform, "Title", title, 10, Palette.UiTextDark, TextAlignmentOptions.Left, new Vector2(18f, 22f), new Vector2(88f, 24f));

            string cost = $"{spec.WoodCost}W" + (spec.StoneCost > 0 ? $" {spec.StoneCost}S" : "");
            CreateText(cardObj.transform, "Cost", cost, 12, Palette.RoofTerracotta, TextAlignmentOptions.Left, new Vector2(4f, -3f), new Vector2(58f, 20f));

            var capTmp = CreateText(cardObj.transform, "Cap", "0/1", 11, Palette.UiTextDark, TextAlignmentOptions.Right, new Vector2(40f, -3f), new Vector2(44f, 20f));
            _cardCapLabels[bType] = capTmp;
            int cardIdx = (int)bType;
            if (cardIdx >= 0 && cardIdx < _lastCardBuiltCount.Length)
            {
                _lastCardBuiltCount[cardIdx] = 0;
                _lastCardCap[cardIdx] = 1;
            }

            string roleHint = bType == BuildingType.DefenseTower ? "1/Zone · Adj"
                : bType == BuildingType.PathfinderLodge ? "Max 1 · Fog"
                : bType == BuildingType.Barracks ? $"{GameConfig.SoldierTrainFoodCost}F+{GameConfig.SoldierTrainWoodCost}W -> Arm"
                : bType == BuildingType.HunterLodge ? "Needs Deer"
                : bType == BuildingType.Farm ? "1/Zone · Field"
                : bType == BuildingType.FishermanHut ? "1/Zone · Fish"
                : bType == BuildingType.Woodcutter ? "Needs Trees"
                : bType == BuildingType.StoneQuarry ? "Needs Stone"
                : "Home zone";
            CreateText(cardObj.transform, "Hint", roleHint, 9, bType == BuildingType.DefenseTower ? Palette.TeamRed : Palette.TimberDark, TextAlignmentOptions.Left, new Vector2(18f, -26f), new Vector2(90f, 18f));
        }

        private void CreateRemoveCard(Transform parent, float xOffset)
        {
            var cardObj = CreatePanel("Card_Remove", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(130f, 90f), new Vector2(xOffset, 0f), Palette.UiParchment);
            AddStyledBorder(cardObj, Palette.AlertCoral);
            _removeCardBg = cardObj.GetComponent<Image>();

            var btn = cardObj.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                _placement?.ToggleDemolishMode();
            });

            _removeTitleText = CreateText(cardObj.transform, "Title", "[X] REMOVE", 12, Palette.TeamRed, TextAlignmentOptions.Center, new Vector2(0f, 20f), new Vector2(120f, 24f));
            CreateText(cardObj.transform, "Cost", "50%W · 100%S", 11, Palette.UiTextDark, TextAlignmentOptions.Center, new Vector2(0f, -4f), new Vector2(120f, 22f));
            CreateText(cardObj.transform, "Hint", "Houses & Towers", 9, Palette.TimberDark, TextAlignmentOptions.Center, new Vector2(0f, -26f), new Vector2(120f, 18f));
        }

        private TextMeshProUGUI CreateResourceChip(Transform parent, string name, Sprite icon, string label, float xPos)
        {
            var chip = CreatePanel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(126f, 42f), new Vector2(xPos, 0f), new Color(Palette.UiParchment.r, Palette.UiParchment.g, Palette.UiParchment.b, 0.16f));
            chip.GetComponent<Image>().raycastTarget = false;
            var iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(chip.transform, false);
            iconObj.layer = gameObject.layer;
            var r = iconObj.AddComponent<RectTransform>();
            r.anchoredPosition = new Vector2(-38f, 0f);
            r.sizeDelta = new Vector2(32f, 32f);
            var img = iconObj.AddComponent<Image>();
            img.sprite = icon;
            img.color = Palette.PureWhitePreserve;
            img.raycastTarget = false;

            CreateText(chip.transform, "Lbl", label, 11, Palette.AccentGold, TextAlignmentOptions.Left, new Vector2(18f, 11f), new Vector2(76f, 18f));
            return CreateText(chip.transform, "Val", "0/25", 16, Palette.UiTextLight, TextAlignmentOptions.Left, new Vector2(18f, -8f), new Vector2(76f, 24f));
        }

        private void BuildPauseOverlay()
        {
            _pausePanel = CreatePanel("PauseOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(Palette.ShadowSlate.r, Palette.ShadowSlate.g, Palette.ShadowSlate.b, 0.72f));
            var card = CreatePanel("PauseCard", _pausePanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(440f, 470f), Vector2.zero, Palette.UiWoodPanel);
            AddStyledBorder(card, Palette.AccentGold);

            CreateText(card.transform, "PauseHeading", "GAME PAUSED", 34, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 190f), new Vector2(380f, 50f));

            CreateSliderRow(card.transform, "MUSIC VOLUME", 128f, ToyAudioManager.Instance != null ? ToyAudioManager.Instance.MusicVolume : 0.65f, val =>
            {
                if (ToyAudioManager.Instance != null)
                {
                    ToyAudioManager.Instance.SetVolumes(val, ToyAudioManager.Instance.SfxVolume);
                    GameManager.Instance?.SaveVolumes(val, ToyAudioManager.Instance.SfxVolume);
                }
            });

            CreateSliderRow(card.transform, "SFX VOLUME", 74f, ToyAudioManager.Instance != null ? ToyAudioManager.Instance.SfxVolume : 0.85f, val =>
            {
                if (ToyAudioManager.Instance != null)
                {
                    ToyAudioManager.Instance.SetVolumes(ToyAudioManager.Instance.MusicVolume, val);
                    GameManager.Instance?.SaveVolumes(ToyAudioManager.Instance.MusicVolume, val);
                }
            });

            _fpsCapBtnLabel = CreateCycleRow(card.transform, "FPS CAP", 20f, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.CycleFramePacingMode();
                RefreshPauseSettingsLabels();
            });

            _qualityBtnLabel = CreateCycleRow(card.transform, "QUALITY", -32f, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.CycleQualityPreset();
                RefreshPauseSettingsLabels();
            });

            RefreshPauseSettingsLabels();

            var resumeBtn = CreateButton(card.transform, "ResumeBtn", "RESUME", new Vector2(0.5f, 0.5f), new Vector2(260f, 46f), Palette.ValidMint, Palette.UiTextLight, 18, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.TogglePause();
            });
            resumeBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -94f);

            var restartBtn = CreateButton(card.transform, "RestartBtn", "RESTART MATCH", new Vector2(0.5f, 0.5f), new Vector2(260f, 44f), Palette.TimberLight, Palette.UiTextDark, 17, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.RestartMatch();
            });
            restartBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -146f);

            var titleBtn = CreateButton(card.transform, "TitleBtn", "MAIN TITLE", new Vector2(0.5f, 0.5f), new Vector2(260f, 42f), Palette.RoofTerracotta, Palette.UiTextLight, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.ReturnToTitle();
            });
            titleBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -196f);
        }

        private void RefreshPauseSettingsLabels()
        {
            var ds = GameManager.Instance != null ? GameManager.Instance.DisplaySettings : null;
            if (_fpsCapBtnLabel != null)
            {
                _fpsCapBtnLabel.text = DisplaySettingsService.FormatFramePacingLabel(
                    ds != null ? ds.CurrentFramePacingMode : FramePacingMode.VSync);
            }
            if (_qualityBtnLabel != null)
            {
                string q = ds != null ? ds.CurrentQualityPreset : "Medium";
                _qualityBtnLabel.text = q.ToUpperInvariant();
            }
        }

        private TextMeshProUGUI CreateCycleRow(Transform parent, string label, float yPos, UnityEngine.Events.UnityAction onClick)
        {
            CreateText(parent, $"{label}_Lbl", label, 15, Palette.UiParchment, TextAlignmentOptions.Left, new Vector2(-105f, yPos), new Vector2(170f, 30f));
            var btn = CreateButton(parent, $"{label}_Btn", "--", new Vector2(0.5f, 0.5f), new Vector2(180f, 34f), Palette.UiParchment, Palette.UiTextDark, 15, onClick);
            btn.GetComponent<RectTransform>().anchoredPosition = new Vector2(85f, yPos);
            return btn.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void BuildEndOverlay()
        {
            _endPanel = CreatePanel("EndOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(Palette.ShadowSlate.r, Palette.ShadowSlate.g, Palette.ShadowSlate.b, 0.76f));
            var card = CreatePanel("EndCard", _endPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(520f, 340f), Vector2.zero, Palette.UiWoodPanel);
            AddStyledBorder(card, Palette.AccentGold);
            _endCardRect = card.GetComponent<RectTransform>();

            _endHeading = CreateText(card.transform, "EndHeading", "VICTORY!", 44, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 106f), new Vector2(460f, 64f));
            _endSummary = CreateText(card.transform, "EndSummary", "", 19, Palette.UiParchment, TextAlignmentOptions.Center, new Vector2(0f, 14f), new Vector2(450f, 110f));

            var againBtn = CreateButton(card.transform, "AgainBtn", "PLAY AGAIN", new Vector2(0.5f, 0.5f), new Vector2(210f, 50f), Palette.ValidMint, Palette.UiTextLight, 18, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.RestartMatch();
            });
            againBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-115f, -105f);

            var menuBtn = CreateButton(card.transform, "MenuBtn", "TITLE SCREEN", new Vector2(0.5f, 0.5f), new Vector2(210f, 50f), Palette.UiParchment, Palette.UiTextDark, 18, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.ReturnToTitle();
            });
            menuBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(115f, -105f);
        }

        private void BuildVersionBadge()
        {
            var go = new GameObject("VersionBadge");
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-12f, 8f);
            rect.sizeDelta = new Vector2(260f, 22f);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = 12;
            tmp.fontStyle = FontStyles.Bold;
            tmp.characterSpacing = 2.0f;
            tmp.color = new Color(Palette.UiParchment.r, Palette.UiParchment.g, Palette.UiParchment.b, 0.72f);
            tmp.alignment = TextAlignmentOptions.BottomRight;
            tmp.raycastTarget = false;
            _versionBadgeText = tmp;

            RefreshVersionBadge(force: true);
        }

        private void RefreshVersionBadge(bool force = false)
        {
            if (_versionBadgeText == null) return;
            MatchMode mode = GameManager.Instance != null ? GameManager.Instance.CurrentMatchMode : MatchMode.SinglePlayerVsAI;
            if (!force && _versionBadgeInitialized && mode == _lastVersionMatchMode) return;

            _lastVersionMatchMode = mode;
            _versionBadgeInitialized = true;
            _versionBadgeText.text = mode == MatchMode.OnlinePvPHost
                ? $"v{Application.version} · PvP Host"
                : (mode == MatchMode.OnlinePvPClient ? $"v{Application.version} · PvP Client" : $"v{Application.version}");
        }

        private void BuildFrameStatsOverlay()
        {
            var stats = gameObject.AddComponent<FrameStatsOverlay>();
            stats.Initialize(transform, _panelSprite);
        }

        private void BuildFadeScrim()
        {
            var fadeObj = CreatePanel("TransitionFade", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(Palette.ShadowSlate.r, Palette.ShadowSlate.g, Palette.ShadowSlate.b, 0f));
            _fadeOverlay = fadeObj.GetComponent<Image>();
            _fadeOverlay.raycastTarget = false;
        }

        private void PopulateEndPanel(bool won)
        {
            if (_endHeading != null)
            {
                _endHeading.text = won ? "KINGDOM VICTORY!" : "KINGDOM FALLEN";
                _endHeading.color = won ? Palette.AccentGold : Palette.AlertCoral;
            }
            if (_endSummary != null && _director != null)
            {
                float mins = GameManager.Instance != null ? GameManager.Instance.MatchElapsedSeconds / 60f : 0f;
                _endSummary.text =
                    $"Land Controlled: {_director.Territory.GetOwnedPercent(LocalFaction):F0}%\n" +
                    $"Houses Built: {_director.PlayerBuildingsBuilt}   |   Assaults Won: {_director.PlayerBattlesWon}\n" +
                    $"Match Time: {mins:F1} min";
            }
            if (_endCardRect != null)
            {
                StartCoroutine(Ease.Tween(0.35f, t =>
                {
                    if (_endCardRect != null) _endCardRect.localScale = Vector3.one * t;
                }, Ease.OutBack, true));
            }
        }

        public void ShowToast(string message, bool isAlert)
        {
            if (_toastText == null || _toastGroup == null) return;
            _toastText.text = message;
            _toastText.color = isAlert ? Palette.TeamRedLight : Palette.UiParchment;
            _toastTimer = 4.2f;
            _toastGroup.alpha = 1f;
        }

        private void Update()
        {
            float udt = Time.unscaledDeltaTime;
            RefreshVersionBadge();

            if (_titlePanel != null && _titlePanel.activeSelf && _titlePromptText != null)
            {
                _titlePulsePhase += udt;
                float a = 0.65f + 0.35f * Mathf.Sin(_titlePulsePhase * 3.8f);
                Color c = _titlePromptText.color;
                c.a = a;
                _titlePromptText.color = c;
            }

            if (_toastGroup != null && _toastTimer > 0f)
            {
                _toastTimer -= udt;
                _toastGroup.alpha = _toastTimer > 0.6f ? 1f : Mathf.Clamp01(_toastTimer / 0.6f);
            }

            if (_director == null || _hudPanel == null || !_hudPanel.activeInHierarchy) return;

            // Smoothly animate HUD numbers instead of snapping (only allocate strings when values change)
            Faction localFaction = LocalFaction;
            Faction enemyFaction = EnemyFaction;
            if (localFaction != _lastLocalFaction)
            {
                _lastLocalFaction = localFaction;
                if (_soldiersText != null) _soldiersText.color = Palette.GetFactionColor(localFaction, true);
                _lastEnemySoldiers = -1;
            }

            FactionEconomy econ = _director.GetEconomy(localFaction);
            if (econ == null) return;
            _dispWood = Mathf.MoveTowards(_dispWood, econ.Wood, udt * 18f);
            _dispStone = Mathf.MoveTowards(_dispStone, econ.Stone, udt * 18f);
            _dispFood = Mathf.MoveTowards(_dispFood, econ.Food, udt * 18f);

            int storageCap = _director.GetStorageCap(localFaction);
            bool capChanged = storageCap != _lastStorageCap;
            _lastStorageCap = storageCap;

            int woodInt = Mathf.RoundToInt(_dispWood);
            if (woodInt != _lastWoodInt || capChanged)
            {
                _lastWoodInt = woodInt;
                _woodText.text = $"{woodInt}/{storageCap}";
                _woodText.color = woodInt >= storageCap ? Palette.AccentGold : Palette.UiTextLight;
            }
            int stoneInt = Mathf.RoundToInt(_dispStone);
            if (stoneInt != _lastStoneInt || capChanged)
            {
                _lastStoneInt = stoneInt;
                _stoneText.text = $"{stoneInt}/{storageCap}";
                _stoneText.color = stoneInt >= storageCap ? Palette.AccentGold : Palette.UiTextLight;
            }
            int foodInt = Mathf.RoundToInt(_dispFood);
            if (foodInt != _lastFoodInt || capChanged)
            {
                _lastFoodInt = foodInt;
                _foodText.text = $"{foodInt}/{storageCap}";
                _foodText.color = foodInt >= storageCap ? Palette.AccentGold : Palette.UiTextLight;
            }

            int soldiers = _director.CountUnits(localFaction, UnitType.Soldier);
            int totalFolk = _director.CountUnits(localFaction);
            if (soldiers != _lastBlueSoldiers)
            {
                _lastBlueSoldiers = soldiers;
                _soldiersText.text = $"ARMY: {soldiers}/{GameConfig.GetMaxSoldiers(localFaction)}";
            }
            if (_armyGrowthText != null)
            {
                string growthStr = _director.GetArmyGrowthStatusText(localFaction);
                if (growthStr != _lastArmyGrowthStr)
                {
                    _lastArmyGrowthStr = growthStr;
                    _armyGrowthText.text = growthStr;
                }
            }
            int folkOnly = totalFolk - soldiers;
            if (folkOnly != _lastBlueFolk)
            {
                _lastBlueFolk = folkOnly;
                _villagersText.text = $"FOLK: {folkOnly}";
            }

            int blueZones = _director.Territory.BlueZoneCount;
            int redZones = _director.Territory.RedZoneCount;
            int enemySoldiers = _director.CountUnits(enemyFaction, UnitType.Soldier);
            if (blueZones != _lastBlueZones || redZones != _lastRedZones || enemySoldiers != _lastEnemySoldiers)
            {
                _lastBlueZones = blueZones;
                _lastRedZones = redZones;
                _lastEnemySoldiers = enemySoldiers;
                float sum = Mathf.Max(1f, blueZones + redZones);
                _blueTerritoryFill.fillAmount = blueZones / sum;
                _redTerritoryFill.fillAmount = redZones / sum;
                string enemyLabel = enemyFaction == Faction.Red ? "RED" : "BLUE";
                _territoryText.text = $"ZONES {blueZones}v{redZones}  |  {enemyLabel} ARMY: {enemySoldiers}";
            }

            if (_speedBtnLabel != null && GameManager.Instance != null)
            {
                bool isPvP = GameManager.Instance.IsOnlinePvP;
                if (_speedBtn != null) _speedBtn.interactable = !isPvP;
                string speedStr = isPvP ? "1x" : (GameManager.Instance.SpeedMultiplier > 1.5f ? "2x" : "1x");
                if (speedStr != _lastSpeedStr)
                {
                    _lastSpeedStr = speedStr;
                    _speedBtnLabel.text = speedStr;
                }
            }

            // Highlight selected build card, affordability & building caps (zero per-frame allocations)
            BuildingType[] order = GameConfig.BuildableOrder;
            for (int i = 0; i < order.Length; i++)
            {
                BuildingType bType = order[i];
                BuildingSpec spec = GameConfig.GetSpec(bType);
                int builtCount = _director.CountBuildings(localFaction, bType);
                int cap = _director.GetBuildingCap(localFaction, bType);
                bool underCap = builtCount < cap;

                if (_cardCapLabels.TryGetValue(bType, out TextMeshProUGUI capLbl) && capLbl != null)
                {
                    int idx = (int)bType;
                    if (idx >= 0 && idx < _lastCardBuiltCount.Length
                        && (_lastCardBuiltCount[idx] != builtCount || _lastCardCap[idx] != cap))
                    {
                        _lastCardBuiltCount[idx] = builtCount;
                        _lastCardCap[idx] = cap;
                        capLbl.text = $"{builtCount}/{cap}";
                    }
                    capLbl.color = underCap ? Palette.UiTextDark : Palette.TeamRed;
                }

                if (_cardBackgrounds.TryGetValue(bType, out Image bg) && bg != null)
                {
                    bool selected = _placement != null && _placement.SelectedType == bType;
                    bool afford = econ.CanAfford(spec.WoodCost, spec.StoneCost, spec.FoodCost);
                    bg.color = selected ? Palette.AccentGold : ((afford && underCap) ? Palette.UiParchment : Palette.StoneLight);
                }
            }

            if (_removeCardBg != null && _placement != null)
            {
                _removeCardBg.color = _placement.IsDemolishMode ? Palette.AlertCoral : Palette.UiParchment;
                if (_removeTitleText != null) _removeTitleText.color = _placement.IsDemolishMode ? Palette.UiTextLight : Palette.TeamRed;
            }

            if (_placementBannerObj != null && _placement != null)
            {
                bool show = (_placement.SelectedType.HasValue || _placement.IsDemolishMode) && !string.IsNullOrEmpty(_placement.HoverStatusText);
                if (_placementBannerObj.activeSelf != show) _placementBannerObj.SetActive(show);
                if (show)
                {
                    if (_placement.HoverStatusText != _lastBannerStr)
                    {
                        _lastBannerStr = _placement.HoverStatusText;
                        _placementBannerText.text = _lastBannerStr;
                    }
                    _placementBannerText.color = _placement.IsDemolishMode
                        ? (_placement.HoverIsValid ? Palette.AccentGold : Palette.AlertCoral)
                        : (_placement.HoverIsAssault ? Palette.AccentGold
                            : (_placement.HoverIsValid ? Palette.ValidMint : Palette.TeamRedLight));
                }
            }

            if (_hoverTooltipObj != null && _placement != null)
            {
                bool showInspect = _placement.HasWorldInspect && !_placement.SelectedType.HasValue && !_placement.IsDemolishMode;
                if (_hoverTooltipObj.activeSelf != showInspect) _hoverTooltipObj.SetActive(showInspect);
                if (showInspect)
                {
                    if (_placement.InspectTitle != _lastHoverTitle)
                    {
                        _lastHoverTitle = _placement.InspectTitle;
                        _hoverTitleText.text = _lastHoverTitle;
                    }
                    _hoverTitleText.color = _placement.InspectAccent;
                    if (_placement.InspectDetail != _lastHoverDetail)
                    {
                        _lastHoverDetail = _placement.InspectDetail;
                        _hoverDetailText.text = _lastHoverDetail;
                    }
                    if (_hoverBorderOutline != null) _hoverBorderOutline.effectColor = _placement.InspectAccent;

                    RectTransform hudRect = _hudPanel.GetComponent<RectTransform>();
                    Camera uiCam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(hudRect, _placement.InspectScreenPos, uiCam, out Vector2 localPt))
                    {
                        float halfW = hudRect.rect.width * 0.5f - 175f;
                        float halfH = hudRect.rect.height * 0.5f - 45f;
                        float tx = Mathf.Clamp(localPt.x + 178f, -halfW, halfW);
                        float ty = Mathf.Clamp(localPt.y + 44f, -halfH, halfH);
                        _hoverTooltipRect.anchoredPosition = new Vector2(tx, ty);
                    }
                }
            }
        }

        private GameObject CreateContainer(string name, Transform parent, Vector2 minA, Vector2 maxA)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = gameObject.layer;
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = minA;
            rect.anchorMax = maxA;
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            return go;
        }

        private GameObject CreatePanel(string name, Transform parent, Vector2 minA, Vector2 maxA, Vector2 size, Vector2 pos, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = gameObject.layer;
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = minA;
            rect.anchorMax = maxA;
            rect.sizeDelta = size;
            rect.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            img.sprite = _panelSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return go;
        }

        private Outline AddStyledBorder(GameObject panel, Color borderCol)
        {
            var outline = panel.AddComponent<Outline>();
            outline.effectColor = borderCol;
            outline.effectDistance = new Vector2(2f, -2f);
            return outline;
        }

        private TextMeshProUGUI CreateText(Transform parent, string name, string text, int size, Color color, TextAlignmentOptions align, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = gameObject.layer;
            var rect = go.AddComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = box;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.characterSpacing = 3.5f;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private GameObject CreateButton(Transform parent, string name, string label, Vector2 anchor, Vector2 size, Color bgCol, Color txtCol, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreatePanel(name, parent, anchor, anchor, size, Vector2.zero, bgCol);
            AddStyledBorder(go, Palette.UiTextDark);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateText(go.transform, "Label", label, fontSize, txtCol, TextAlignmentOptions.Center, Vector2.zero, size - new Vector2(12f, 6f));
            return go;
        }

        private void CreateSliderRow(Transform parent, string label, float yPos, float initialVal, UnityEngine.Events.UnityAction<float> onChanged)
        {
            CreateText(parent, label, label, 15, Palette.UiParchment, TextAlignmentOptions.Left, new Vector2(-105f, yPos), new Vector2(170f, 30f));

            var sliderObj = new GameObject($"{label}_Slider");
            sliderObj.transform.SetParent(parent, false);
            sliderObj.layer = gameObject.layer;
            var rect = sliderObj.AddComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(85f, yPos);
            rect.sizeDelta = new Vector2(180f, 24f);

            var bg = CreatePanel("Bg", sliderObj.transform, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f), Vector2.zero, Vector2.zero, Palette.ShadowSlate);
            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderObj.transform, false);
            fillArea.layer = gameObject.layer;
            var faRect = fillArea.AddComponent<RectTransform>();
            faRect.anchorMin = new Vector2(0f, 0.35f);
            faRect.anchorMax = new Vector2(1f, 0.65f);
            faRect.sizeDelta = Vector2.zero;

            var fill = CreatePanel("Fill", fillArea.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.AccentGold);
            var handleArea = new GameObject("HandleArea");
            handleArea.transform.SetParent(sliderObj.transform, false);
            handleArea.layer = gameObject.layer;
            var haRect = handleArea.AddComponent<RectTransform>();
            haRect.anchorMin = Vector2.zero;
            haRect.anchorMax = Vector2.one;
            haRect.sizeDelta = Vector2.zero;

            var handle = CreatePanel("Handle", handleArea.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20f, 24f), Vector2.zero, Palette.UiParchment);

            var slider = sliderObj.AddComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = initialVal;
            slider.onValueChanged.AddListener(onChanged);
        }
    }
}
