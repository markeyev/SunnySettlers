using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
        private Sprite _glassPanelSprite;
        private Sprite _glassPillSprite;
        private Sprite _glassSubPillSprite;
        private Sprite _glassTileNormalSprite;
        private Sprite _glassTileActiveSprite;
        private Sprite _glassTileDisabledSprite;
        private Sprite _glassTabActiveSprite;
        private Sprite _glassTabInactiveSprite;
        private Sprite _glassHeroGoldSprite;
        private Sprite _glassAccentBlueSprite;
        private Sprite _glassDemolishNormalSprite;
        private Sprite _glassDemolishActiveSprite;
        private Sprite _glassCircleNormalSprite;
        private Sprite _glassCircleActiveSprite;
        private Sprite _tooltipCaretSprite;
        private GameObject _titlePanel;
        private GameObject _hudPanel;
        private GameObject _pausePanel;
        private GameObject _endPanel;
        private GameObject _skirmishSetupPanel;
        private GameObject _settingsPanel;
        private GameObject _pvpLobbyPanel;
        private GameObject _howToPlayPanel;
        private GameObject _desktopPromoPanel;
        private GameObject _mmSection;
        private GameObject _leaderboardSection;
        private GameObject _privateSection;
        private Button _tabMmBtn;
        private Button _tabLbBtn;
        private Button _tabPrivBtn;
        private TMP_InputField _mmNameInput;
        private TMP_InputField _settingsNameInput;
        private TMP_InputField _settingsServerUrlInput;
        private GameObject _settingsAdvRow;
        private TextMeshProUGUI _settingsAdvToggleLabel;
        private bool _settingsAdvOpen;
        private Slider _titleMusicSlider;
        private Slider _titleSfxSlider;
        private Slider _pauseMusicSlider;
        private Slider _pauseSfxSlider;
        private TextMeshProUGUI _titleMusicValText;
        private TextMeshProUGUI _titleSfxValText;
        private TextMeshProUGUI _pauseMusicValText;
        private TextMeshProUGUI _pauseSfxValText;
        private TextMeshProUGUI _titleFpsCapBtnLabel;
        private TextMeshProUGUI _titleQualityBtnLabel;
        private TextMeshProUGUI _titleFullscreenBtnLabel;
        private TextMeshProUGUI _mmProfileText;
        private TextMeshProUGUI _mmServerStatusText;
        private TextMeshProUGUI _mmModeDescText;
        private GameObject _mmFindRankedBtn;
        private GameObject _mmFindCasualBtn;
        private GameObject _mmFindPublic3PBtn;
        private GameObject _mmFindPublic4P2v2Btn;
        private GameObject _mmFindPublic4PFfaBtn;
        private GameObject _mmStartSearchBtn;
        private GameObject _mmCancelBtn;
        private MatchQueueType _selectedOnlineQueue = MatchQueueType.Ranked;
        private HealthResponseDto _lastHealth;
        private bool _hasHealth;
        private readonly Dictionary<MatchQueueType, Image> _mmQueueBgs = new Dictionary<MatchQueueType, Image>();
        private readonly Dictionary<MatchQueueType, TextMeshProUGUI> _mmQueueSubLabels = new Dictionary<MatchQueueType, TextMeshProUGUI>();
        private MatchFormat _selectedSkirmishFormat = MatchFormat.Duel1v1;
        private Faction _selectedSkirmishFaction = Faction.Blue;
        private readonly Dictionary<MatchFormat, Image> _skirmishFmtBgs = new Dictionary<MatchFormat, Image>();
        private readonly Dictionary<MatchFormat, TextMeshProUGUI> _skirmishFmtLabels = new Dictionary<MatchFormat, TextMeshProUGUI>();
        private readonly Dictionary<MatchFormat, TextMeshProUGUI> _skirmishFmtSubLabels = new Dictionary<MatchFormat, TextMeshProUGUI>();
        private readonly Dictionary<Faction, Button> _skirmishColorBtns = new Dictionary<Faction, Button>();
        private readonly Dictionary<Faction, Image> _skirmishColorBgs = new Dictionary<Faction, Image>();
        private readonly Dictionary<Faction, TextMeshProUGUI> _skirmishColorLabels = new Dictionary<Faction, TextMeshProUGUI>();
        private TextMeshProUGUI _skirmishDescText;
        private MatchFormat _selectedPrivateFormat = MatchFormat.Duel1v1;
        private readonly Dictionary<MatchFormat, Image> _privateFmtBgs = new Dictionary<MatchFormat, Image>();
        private readonly Dictionary<MatchFormat, TextMeshProUGUI> _privateFmtLabels = new Dictionary<MatchFormat, TextMeshProUGUI>();
        private TextMeshProUGUI _privateModeDescText;
        private GameObject _privateStartAiFillBtn;
        private TextMeshProUGUI _leaderboardBodyText;
        private TextMeshProUGUI _pvpHeadingText;
        private TextMeshProUGUI _pvpTabSubtitleText;
        private TextMeshProUGUI _pvpCodeText;
        private TextMeshProUGUI _pvpStatusText;
        private TMP_InputField _pvpJoinInput;
        private int _activePvpTab;
        private Image _fadeOverlay;

        private TextMeshProUGUI _titlePromptText;
        private TextMeshProUGUI _woodText;
        private TextMeshProUGUI _stoneText;
        private TextMeshProUGUI _foodText;
        private Image _woodFillBar;
        private Image _stoneFillBar;
        private Image _foodFillBar;
        private TextMeshProUGUI _soldiersText;
        private Image _armyFedDot;
        private TextMeshProUGUI _villagersText;
        private TextMeshProUGUI _blueZoneCountText;
        private TextMeshProUGUI _redZoneCountText;
        private TextMeshProUGUI _territoryText;
        private RectTransform _territoryCrestRect;
        private RectTransform _enemyArmyPillRect;
        private RectTransform _territoryLabelRect;
        private GameObject _terr2pContainer;
        private GameObject _terrMultiContainer;
        private TextMeshProUGUI _terrMultiSummaryText;
        private Image _blueTerritoryFill;
        private Image _redTerritoryFill;
        private Button _speedBtn;
        private Image _speedBtnBg;
        private TextMeshProUGUI _speedBtnLabel;
        private TextMeshProUGUI _placementBannerText;
        private GameObject _placementBannerObj;
        private GameObject _spectatorBannerObj;
        private TextMeshProUGUI _spectatorBannerText;
        private int _lastMultiTerrSignature = -1;
        private bool _lastSpectatingState;
        private TextMeshProUGUI _netStallBannerText;
        private GameObject _netStallBannerObj;
        private TextMeshProUGUI _toastText;
        private Image _toastBgImg;
        private CanvasGroup _toastGroup;
        private float _toastTimer;

        private TextMeshProUGUI _endHeading;
        private TextMeshProUGUI _endSummary;
        private RectTransform _endCardRect;
        private GameObject _againBtnObj;

        private TextMeshProUGUI _pauseHeadingText;
        private GameObject _resumeBtnObj;
        private TextMeshProUGUI _resumeBtnLabel;
        private GameObject _restartBtnObj;
        private TextMeshProUGUI _titleBtnLabel;
        private TextMeshProUGUI _pauseBtnLabel;
        private Image _pauseBtnIcon;

        private GameObject _hoverTooltipObj;
        private RectTransform _hoverTooltipRect;
        private TextMeshProUGUI _hoverTitleText;
        private TextMeshProUGUI _hoverDetailText;
        private Image _hoverBgImg;

        private GameObject _cardHoverObj;
        private RectTransform _cardHoverRect;
        private RectTransform _cardHoverCaretRect;
        private TextMeshProUGUI _cardHoverTitle;
        private TextMeshProUGUI _cardHoverCost;
        private TextMeshProUGUI _cardHoverDesc;
        private string _hoveredCardKey;
        private string _lastHoverCardStateKey;

        private int _activeBuildTab;
        private GameObject _buildDockTabEconObj;
        private GameObject _buildDockTabMilObj;
        private CanvasGroup _econTabGroup;
        private CanvasGroup _milTabGroup;
        private RectTransform _econTabRowRect;
        private RectTransform _milTabRowRect;
        private Image _econTabBg;
        private Image _milTabBg;
        private TextMeshProUGUI _econTabLabel;
        private TextMeshProUGUI _milTabLabel;

        private readonly Dictionary<BuildingType, Image> _cardBackgrounds = new Dictionary<BuildingType, Image>();
        private readonly Dictionary<BuildingType, TextMeshProUGUI> _cardCapLabels = new Dictionary<BuildingType, TextMeshProUGUI>();
        private readonly Dictionary<BuildingType, TextMeshProUGUI> _cardWoodLabels = new Dictionary<BuildingType, TextMeshProUGUI>();
        private readonly Dictionary<BuildingType, TextMeshProUGUI> _cardStoneLabels = new Dictionary<BuildingType, TextMeshProUGUI>();
        private readonly Dictionary<BuildingType, float> _cardXOffsets = new Dictionary<BuildingType, float>();
        private readonly int[] _lastCardBuiltCount = new int[16];
        private readonly int[] _lastCardCap = new int[16];
        private readonly bool[] _lastCardWoodOk = new bool[16];
        private readonly bool[] _lastCardStoneOk = new bool[16];
        private Image _removeCardBg;
        private TextMeshProUGUI _removeTitleText;

        private BuildingType? _lastAutoTabSelectedType;
        private bool _lastArmyFed = true;
        private GameObject _buildDockObj;

        public int ActiveBuildTab => _activeBuildTab;
        public void SetBuildTabForTest(int tabIndex) => SelectBuildTab(tabIndex);
        public void SetHoveredCardForTest(string cardKey) => _hoveredCardKey = cardKey;

        private SettlementDirector _director;
        private BuildPlacementController _placement;
        private float _titlePulsePhase;

        private float _dispWood, _dispStone, _dispFood;
        private int _lastWoodInt = -1, _lastStoneInt = -1, _lastFoodInt = -1, _lastStorageCap = -1;
        private int _lastBlueSoldiers = -1, _lastBlueMaxSoldiers = -1, _lastBlueFolk = -1;
        private int _lastBlueZones = -1, _lastRedZones = -1, _lastEnemySoldiers = -1, _lastBridgeRemSec = -2;
        private Faction _lastLocalFaction = Faction.None;
        private string _lastSpeedStr, _lastBannerStr, _lastHoverTitle, _lastHoverDetail;
        private int _lastStallSeconds = -1;

        private TextMeshProUGUI _versionBadgeText;
        private TextMeshProUGUI _fpsCapBtnLabel;
        private TextMeshProUGUI _qualityBtnLabel;
        private MatchMode _lastVersionMatchMode = (MatchMode)(-1);
        private bool _lastVersionIsRanked;
        private string _lastVersionServerStr = "";
        private bool _versionBadgeInitialized;

        public TextMeshProUGUI VersionLabel => _versionBadgeText;
        public string VersionLabelText => _versionBadgeText != null ? _versionBadgeText.text : string.Empty;
        public bool IsPvPLobbyOpen => _pvpLobbyPanel != null && _pvpLobbyPanel.activeSelf;
        public bool IsSkirmishSetupOpen => _skirmishSetupPanel != null && _skirmishSetupPanel.activeSelf;
        public bool IsSettingsOpen => _settingsPanel != null && _settingsPanel.activeSelf;
        public int ActivePvPLobbyTab => _activePvpTab;

        public void SetPvPLobbyOverlayActiveForTest(bool active)
        {
            if (_pvpLobbyPanel != null) _pvpLobbyPanel.SetActive(active);
        }

        public void SetSkirmishSetupActiveForTest(bool active)
        {
            if (active) OpenSkirmishSetup();
            else if (_skirmishSetupPanel != null) _skirmishSetupPanel.SetActive(false);
        }

        public void SetSettingsOverlayActiveForTest(bool active)
        {
            if (active) OpenSettingsOverlay();
            else if (_settingsPanel != null) _settingsPanel.SetActive(false);
        }

        public void SelectPvPLobbyTabForTest(int tabIndex)
        {
            SelectPvPLobbyTab(tabIndex);
        }

        public MatchFormat SelectedSkirmishFormat => _selectedSkirmishFormat;
        public Faction SelectedSkirmishFaction => _selectedSkirmishFaction;
        public bool IsSpectatorBannerVisible => _spectatorBannerObj != null && _spectatorBannerObj.activeSelf;

        public void SelectSkirmishFormatForTest(MatchFormat format, Faction humanFaction = Faction.Blue)
        {
            SelectSkirmishFormat(format);
            if (IsFactionValidForFormat(humanFaction, format))
            {
                _selectedSkirmishFaction = humanFaction;
                RefreshSkirmishControlsVisual();
            }
        }

        public void LaunchSkirmishFromMenuForTest()
        {
            LaunchConfiguredSkirmish();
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
            _panelSprite = ToyIconGenerator.CreateRoundedRectSprite(64, 14);

            Color sheenLight = new Color(0.75f, 0.86f, 1f, 0.16f);
            Color goldBorder = new Color(0.88f, 0.78f, 0.52f, 0.62f);
            Color brightGoldBorder = new Color(1.00f, 0.85f, 0.36f, 0.98f);
            Color mutedBorder = new Color(0.56f, 0.65f, 0.76f, 0.34f);

            _glassPanelSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 18, 8, new Color(0.11f, 0.16f, 0.23f, 0.95f), new Color(0.06f, 0.10f, 0.16f, 0.96f), goldBorder, sheenLight);
            _glassPillSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 24, 8, new Color(0.11f, 0.16f, 0.23f, 0.94f), new Color(0.06f, 0.10f, 0.16f, 0.95f), goldBorder, sheenLight);
            _glassSubPillSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 16, 6, new Color(0.09f, 0.13f, 0.19f, 0.92f), new Color(0.05f, 0.08f, 0.13f, 0.94f), mutedBorder, sheenLight);
            _glassTileNormalSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 14, 6, new Color(0.15f, 0.21f, 0.29f, 0.96f), new Color(0.09f, 0.14f, 0.21f, 0.96f), new Color(0.84f, 0.74f, 0.50f, 0.48f), sheenLight);
            _glassTileActiveSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 14, 6, new Color(0.28f, 0.23f, 0.12f, 0.98f), new Color(0.16f, 0.13f, 0.07f, 0.98f), brightGoldBorder, new Color(1f, 0.92f, 0.58f, 0.26f));
            _glassTileDisabledSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 14, 6, new Color(0.09f, 0.13f, 0.18f, 0.88f), new Color(0.06f, 0.09f, 0.13f, 0.88f), mutedBorder, new Color(0.6f, 0.7f, 0.8f, 0.06f));
            _glassTabActiveSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 18, 6, new Color(0.97f, 0.87f, 0.52f, 0.98f), new Color(0.82f, 0.64f, 0.24f, 0.98f), new Color(1f, 0.95f, 0.72f, 0.95f), new Color(1f, 1f, 1f, 0.24f));
            _glassTabInactiveSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 18, 6, new Color(0.11f, 0.16f, 0.23f, 0.94f), new Color(0.07f, 0.10f, 0.16f, 0.94f), mutedBorder, sheenLight);
            _glassHeroGoldSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 18, 8, new Color(0.98f, 0.84f, 0.42f, 0.99f), new Color(0.82f, 0.60f, 0.18f, 0.99f), new Color(1f, 0.94f, 0.68f, 0.95f), new Color(1f, 1f, 1f, 0.28f));
            _glassAccentBlueSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 16, 6, new Color(0.14f, 0.26f, 0.44f, 0.96f), new Color(0.08f, 0.16f, 0.30f, 0.97f), new Color(0.45f, 0.72f, 1f, 0.82f), sheenLight);
            _glassDemolishNormalSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 14, 6, new Color(0.32f, 0.12f, 0.15f, 0.96f), new Color(0.19f, 0.07f, 0.09f, 0.96f), new Color(0.95f, 0.36f, 0.36f, 0.82f), new Color(1f, 0.7f, 0.7f, 0.14f));
            _glassDemolishActiveSprite = ToyIconGenerator.CreateShadedGlassPanelSprite(128, 14, 6, new Color(0.52f, 0.16f, 0.19f, 0.98f), new Color(0.32f, 0.09f, 0.11f, 0.98f), new Color(1f, 0.50f, 0.50f, 0.98f), new Color(1f, 0.8f, 0.8f, 0.20f));
            _glassCircleNormalSprite = ToyIconGenerator.CreateShadedGlassCircleSprite(96, 8, new Color(0.12f, 0.18f, 0.26f, 0.95f), new Color(0.06f, 0.10f, 0.16f, 0.96f), goldBorder);
            _glassCircleActiveSprite = ToyIconGenerator.CreateShadedGlassCircleSprite(96, 8, new Color(0.24f, 0.22f, 0.14f, 0.98f), new Color(0.12f, 0.11f, 0.07f, 0.98f), brightGoldBorder);
            _tooltipCaretSprite = ToyIconGenerator.CreateTooltipCaretSprite(24, 14, new Color(0.06f, 0.10f, 0.16f, 0.96f), goldBorder);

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
            BuildSkirmishSetupOverlay();
            BuildSettingsOverlay();
            BuildPvPLobbyOverlay();
            BuildHowToPlayOverlay();
            BuildDesktopPromoOverlay();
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
            if (state != GameState.Title && _skirmishSetupPanel != null)
            {
                _skirmishSetupPanel.SetActive(false);
            }
            if (state != GameState.Title && _settingsPanel != null)
            {
                _settingsPanel.SetActive(false);
            }
            if (state != GameState.Title && _desktopPromoPanel != null)
            {
                _desktopPromoPanel.SetActive(false);
            }
            if (state != GameState.Title && state != GameState.Paused && _howToPlayPanel != null)
            {
                _howToPlayPanel.SetActive(false);
            }
            _hudPanel.SetActive(state == GameState.Playing || state == GameState.Paused);
            _director?.Fog?.SetFogVisualsVisible(state != GameState.Title);
            if (state == GameState.Title || (state == GameState.Playing && (GameManager.Instance == null || !GameManager.Instance.IsLocalEliminatedSpectating)))
            {
                _lastMultiTerrSignature = -1;
                _lastEnemySoldiers = -1;
                _lastSpectatingState = false;
                if (_buildDockObj != null) _buildDockObj.SetActive(true);
                if (_buildDockTabEconObj != null) _buildDockTabEconObj.SetActive(true);
                if (_buildDockTabMilObj != null) _buildDockTabMilObj.SetActive(true);
                if (_spectatorBannerObj != null) _spectatorBannerObj.SetActive(false);
            }

            bool liveRankedMenu = state == GameState.Playing && GameManager.Instance != null && GameManager.Instance.IsLocalLiveMenuOpen;
            _pausePanel.SetActive(state == GameState.Paused || liveRankedMenu);
            _endPanel.SetActive(state == GameState.Victory || state == GameState.Defeat);

            if (state == GameState.Paused)
            {
                ConfigurePausePanelAppearance(isLiveRankedMenu: false);
                RefreshPauseSettingsLabels();
            }
            else if (liveRankedMenu)
            {
                ConfigurePausePanelAppearance(isLiveRankedMenu: true);
                RefreshPauseSettingsLabels();
            }

            if (state == GameState.Victory || state == GameState.Defeat)
            {
                PopulateEndPanel(state == GameState.Victory);
            }
        }

        public void SetRankedLiveMenuOpen(bool open)
        {
            if (_pausePanel == null) return;
            _pausePanel.SetActive(open);
            if (open)
            {
                ConfigurePausePanelAppearance(isLiveRankedMenu: true);
                RefreshPauseSettingsLabels();
            }
        }

        private void ConfigurePausePanelAppearance(bool isLiveRankedMenu)
        {
            bool isPvP = GameManager.Instance != null && GameManager.Instance.IsOnlinePvP;
            bool isRanked = GameManager.Instance != null && GameManager.Instance.IsRankedMatch;

            if (_pauseHeadingText != null)
            {
                _pauseHeadingText.text = isLiveRankedMenu ? "RANKED MENU (LIVE)" : "GAME PAUSED";
            }
            if (_resumeBtnLabel != null)
            {
                _resumeBtnLabel.text = isLiveRankedMenu ? "CLOSE MENU" : "RESUME";
            }
            if (_restartBtnObj != null)
            {
                _restartBtnObj.SetActive(!isPvP);
            }
            if (_titleBtnLabel != null)
            {
                _titleBtnLabel.text = isRanked ? "SURRENDER & LEAVE" : "MAIN MENU";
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

        private static bool IsWebGlRuntime()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return true;
#else
            return false;
#endif
        }

        private void BuildTitleScreen()
        {
            _titlePanel = CreateContainer("TitleScreen", transform, new Vector2(0f, 0f), new Vector2(1f, 1f));

            // Top-Center Floating Glass Banner crowned by painted Royal Crest emblem
            var titleBanner = CreateShadedPanel("TitleBanner", _titlePanel.transform, new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.78f), new Vector2(580f, 128f), new Vector2(0f, -18f), _glassPanelSprite);
            titleBanner.GetComponent<Image>().raycastTarget = false;

            var crestObj = new GameObject("TitleCrest");
            crestObj.transform.SetParent(_titlePanel.transform, false);
            crestObj.layer = gameObject.layer;
            var crestRect = crestObj.AddComponent<RectTransform>();
            crestRect.anchorMin = new Vector2(0.5f, 0.78f);
            crestRect.anchorMax = new Vector2(0.5f, 0.78f);
            crestRect.anchoredPosition = new Vector2(0f, 64f);
            crestRect.sizeDelta = new Vector2(96f, 96f);
            var crestImg = crestObj.AddComponent<Image>();
            crestImg.sprite = ToyIconGenerator.CreateTitleCrestSprite();
            crestImg.preserveAspect = true;
            crestImg.raycastTarget = false;

            var titleTmp = CreateText(titleBanner.transform, "GameTitle", "SUNNY SETTLERS", 44, new Color(0.99f, 0.87f, 0.44f, 1f), TextAlignmentOptions.Center, new Vector2(0f, 4f), new Vector2(540f, 56f));
            titleTmp.characterSpacing = 3.0f;
            titleTmp.outlineWidth = 0.22f;
            titleTmp.outlineColor = new Color(0.04f, 0.07f, 0.11f, 0.95f);

            var ruleGo = new GameObject("TitleRule");
            ruleGo.transform.SetParent(titleBanner.transform, false);
            ruleGo.layer = gameObject.layer;
            var rRect = ruleGo.AddComponent<RectTransform>();
            rRect.anchoredPosition = new Vector2(0f, -22f);
            rRect.sizeDelta = new Vector2(240f, 1.5f);
            var rImg = ruleGo.AddComponent<Image>();
            rImg.color = new Color(0.95f, 0.80f, 0.36f, 0.55f);
            rImg.raycastTarget = false;

            string subtitleStr = IsWebGlRuntime()
                ? "BUILD A VILLAGE · CLAIM THE ISLAND · BROWSER"
                : "BUILD A VILLAGE · CLAIM THE ISLAND";
            var subTmp = CreateText(titleBanner.transform, "Subtitle", subtitleStr, 12, Palette.UiParchment, TextAlignmentOptions.Center, new Vector2(0f, -38f), new Vector2(540f, 24f));
            subTmp.characterSpacing = 1.6f;

            // Bottom-Center Translucent Glass Command Deck (clean primary navigation)
            float deckH = IsWebGlRuntime() ? 248f : 272f;
            var deck = CreateShadedPanel("TitleCommandDeck", _titlePanel.transform, new Vector2(0.5f, 0.25f), new Vector2(0.5f, 0.25f), new Vector2(416f, deckH), Vector2.zero, _glassPanelSprite);

            var playBtn = CreateGlassButton(deck.transform, "PlayButton", "PLAY VS AI", new Vector2(0.5f, 0.5f), new Vector2(376f, 54f), _glassHeroGoldSprite, new Color(0.11f, 0.08f, 0.03f, 1f), 20, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                OpenSkirmishSetup();
            });
            playBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, IsWebGlRuntime() ? 78f : 90f);
            _titlePromptText = playBtn.GetComponentInChildren<TextMeshProUGUI>();

            if (IsWebGlRuntime())
            {
                var lbBtn = CreateGlassButton(deck.transform, "LeaderboardWebBtn", "RANKED LEADERBOARD", new Vector2(0.5f, 0.5f), new Vector2(376f, 46f), _glassTileNormalSprite, new Color(0.98f, 0.85f, 0.42f, 1f), 14, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    OpenPvPLobby(tabIndex: 1);
                });
                lbBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 18f);

                var settingsBtn = CreateGlassButton(deck.transform, "SettingsTitleBtn", "SETTINGS", new Vector2(0.5f, 0.5f), new Vector2(182f, 44f), _glassTileNormalSprite, Palette.UiTextLight, 13, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    OpenSettingsOverlay();
                });
                settingsBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-97f, -36f);

                var howBtn = CreateGlassButton(deck.transform, "HowToPlayTitleBtn", "HOW TO PLAY", new Vector2(0.5f, 0.5f), new Vector2(182f, 44f), _glassSubPillSprite, Palette.UiTextLight, 13, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    if (_howToPlayPanel != null) _howToPlayPanel.SetActive(true);
                });
                howBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(97f, -36f);

                var desktopBtn = CreateGlassButton(deck.transform, "DesktopOnlineBtn", "ONLINE 2-4P (DESKTOP)", new Vector2(0.5f, 0.5f), new Vector2(376f, 42f), _glassAccentBlueSprite, Palette.UiTextLight, 13, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    if (_desktopPromoPanel != null) _desktopPromoPanel.SetActive(true);
                });
                desktopBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -88f);
            }
            else
            {
                var publicBtn = CreateGlassButton(deck.transform, "PublicPvpButton", "MULTIPLAYER", new Vector2(0.5f, 0.5f), new Vector2(376f, 48f), _glassAccentBlueSprite, Palette.UiTextLight, 15, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    OpenPvPLobby(tabIndex: 0);
                });
                publicBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 24f);

                var settingsBtn = CreateGlassButton(deck.transform, "SettingsTitleBtn", "SETTINGS", new Vector2(0.5f, 0.5f), new Vector2(182f, 44f), _glassTileNormalSprite, Palette.UiTextLight, 13, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    OpenSettingsOverlay();
                });
                settingsBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-97f, -34f);

                var howBtn = CreateGlassButton(deck.transform, "HowToPlayTitleBtn", "HOW TO PLAY", new Vector2(0.5f, 0.5f), new Vector2(182f, 44f), _glassSubPillSprite, Palette.UiTextLight, 13, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    if (_howToPlayPanel != null) _howToPlayPanel.SetActive(true);
                });
                howBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(97f, -34f);

                var quitBtn = CreateGlassButton(deck.transform, "QuitTitleButton", "QUIT GAME", new Vector2(0.5f, 0.5f), new Vector2(376f, 40f), _glassSubPillSprite, Palette.UiGlassTextMuted, 12, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    GameManager.Instance?.QuitGame();
                });
                quitBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -90f);
            }
        }

        private void BuildSkirmishSetupOverlay()
        {
            _skirmishSetupPanel = CreatePanel("SkirmishSetupOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.09f, 0.76f));
            var card = CreateShadedPanel("SkirmishSetupCard", _skirmishSetupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(700f, 552f), Vector2.zero, _glassPanelSprite);

            var heading = CreateText(card.transform, "SkirmishHeading", "SOLO VS AI", 22, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 236f), new Vector2(600f, 36f));
            heading.characterSpacing = 1.4f;
            var sub = CreateText(card.transform, "SkirmishSubheading", "Choose a battle mode and your kingdom color.", 13, Palette.UiGlassTextMuted, TextAlignmentOptions.Center, new Vector2(0f, 204f), new Vector2(560f, 24f));
            sub.characterSpacing = 0.4f;

            CreateSkirmishModeCard(card.transform, "SkirmishFmt_1v1", "1v1 DUEL", "2 Kingdoms · Twin Shores", MatchFormat.Duel1v1, new Vector2(-158f, 132f));
            CreateSkirmishModeCard(card.transform, "SkirmishFmt_3P", "3-PLAYER FREE-FOR-ALL", "3 Kingdoms · Three Rivers", MatchFormat.FreeForAll3P, new Vector2(158f, 132f));
            CreateSkirmishModeCard(card.transform, "SkirmishFmt_2v2", "2v2 TEAMS", "Allied Pairs · Crossroads Isle", MatchFormat.Teams2v2, new Vector2(-158f, 42f));
            CreateSkirmishModeCard(card.transform, "SkirmishFmt_4P", "4-PLAYER FREE-FOR-ALL", "4 Kingdoms · Crossroads Isle", MatchFormat.FreeForAll4P, new Vector2(158f, 42f));

            var descBox = CreateShadedPanel("SkirmishDescBox", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(620f, 70f), new Vector2(0f, -46f), _glassSubPillSprite);
            _skirmishDescText = CreateText(descBox.transform, "SkirmishDescTxt", "", 13, Palette.UiParchment, TextAlignmentOptions.Center, Vector2.zero, new Vector2(588f, 54f));
            _skirmishDescText.characterSpacing = 0.3f;

            var colorHdr = CreateText(card.transform, "SkirmishColorHdr", "CHOOSE YOUR KINGDOM", 11, Palette.UiGlassTextMuted, TextAlignmentOptions.Center, new Vector2(0f, -104f), new Vector2(360f, 20f));
            colorHdr.characterSpacing = 1.0f;

            CreateSkirmishColorButton(card.transform, "SkirmishColor_Blue", Faction.Blue, new Vector2(-237f, -140f));
            CreateSkirmishColorButton(card.transform, "SkirmishColor_Red", Faction.Red, new Vector2(-79f, -140f));
            CreateSkirmishColorButton(card.transform, "SkirmishColor_Gold", Faction.Gold, new Vector2(79f, -140f));
            CreateSkirmishColorButton(card.transform, "SkirmishColor_Purple", Faction.Purple, new Vector2(237f, -140f));

            var backBtn = CreateGlassButton(card.transform, "SkirmishBackBtn", "BACK", new Vector2(0.5f, 0.5f), new Vector2(204f, 48f), _glassDemolishNormalSprite, Palette.UiTextLight, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                _skirmishSetupPanel.SetActive(false);
            });
            backBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-162f, -222f);

            var startBtn = CreateGlassButton(card.transform, "StartSkirmishBtn", "START MATCH", new Vector2(0.5f, 0.5f), new Vector2(316f, 52f), _glassHeroGoldSprite, Palette.UiTextDark, 17, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                LaunchConfiguredSkirmish();
            });
            startBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(114f, -222f);

            RefreshSkirmishControlsVisual();
            _skirmishSetupPanel.SetActive(false);
        }

        private void OpenSkirmishSetup()
        {
            if (_skirmishSetupPanel == null) return;
            RefreshSkirmishControlsVisual();
            _skirmishSetupPanel.SetActive(true);
        }

        private void CreateSkirmishModeCard(Transform parent, string name, string title, string subtitle, MatchFormat format, Vector2 pos)
        {
            var go = CreateShadedPanel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(304f, 78f), pos, _glassTileNormalSprite);
            var bg = go.GetComponent<Image>();
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SelectSkirmishFormat(format);
            });

            var titleTmp = CreateText(go.transform, "Label", title, 14, Palette.UiTextLight, TextAlignmentOptions.Center, new Vector2(0f, 13f), new Vector2(280f, 24f));
            titleTmp.characterSpacing = 0.6f;
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 10f;
            titleTmp.fontSizeMax = 14f;
            var subTmp = CreateText(go.transform, "Sub", subtitle, 11, Palette.UiGlassTextMuted, TextAlignmentOptions.Center, new Vector2(0f, -13f), new Vector2(280f, 22f));
            subTmp.characterSpacing = 0.2f;
            subTmp.enableAutoSizing = true;
            subTmp.fontSizeMin = 9f;
            subTmp.fontSizeMax = 11f;

            _skirmishFmtBgs[format] = bg;
            _skirmishFmtLabels[format] = titleTmp;
            _skirmishFmtSubLabels[format] = subTmp;
        }

        private void CreateSkirmishColorButton(Transform parent, string name, Faction faction, Vector2 pos)
        {
            var go = CreateGlassButton(parent, name, FactionUtility.GetDisplayName(faction).ToUpperInvariant(), new Vector2(0.5f, 0.5f), new Vector2(146f, 44f), _glassTileNormalSprite, Palette.GetFactionColor(faction, true), 12, () =>
            {
                if (!IsFactionValidForFormat(faction, _selectedSkirmishFormat)) return;
                ToyAudioManager.Instance?.PlayUiClick();
                _selectedSkirmishFaction = faction;
                RefreshSkirmishControlsVisual();
            });
            go.GetComponent<RectTransform>().anchoredPosition = pos;
            _skirmishColorBtns[faction] = go.GetComponent<Button>();
            _skirmishColorBgs[faction] = go.GetComponent<Image>();
            _skirmishColorLabels[faction] = go.GetComponentInChildren<TextMeshProUGUI>();
            if (_skirmishColorLabels[faction] != null) _skirmishColorLabels[faction].characterSpacing = 0.5f;
        }

        private void SelectSkirmishFormat(MatchFormat format)
        {
            _selectedSkirmishFormat = format;
            if (!IsFactionValidForFormat(_selectedSkirmishFaction, format))
            {
                _selectedSkirmishFaction = Faction.Blue;
            }
            RefreshSkirmishControlsVisual();
        }

        private static bool IsFactionValidForFormat(Faction faction, MatchFormat format)
        {
            int count = MatchConfig.GetPlayerCountForFormat(format);
            int idx = FactionUtility.ToIndex(faction);
            return idx >= 0 && idx < count;
        }

        public static string GetFriendlyFormatName(MatchFormat format) => MatchQueueUtility.FormatToDisplayName(format);

        private static string GetSkirmishFormatDescription(MatchFormat format)
        {
            switch (format)
            {
                case MatchFormat.FreeForAll3P:
                    return "3-Player Free-for-All on Three Rivers: Outlast 2 AI rivals across 6 bridges (bridges open at 10:00). Capture both rival Town Halls to win.";
                case MatchFormat.Teams2v2:
                    return "2v2 Teams on Crossroads Isle: Blue & Gold vs Red & Purple across 8 bridges. Allies share vision; defeated teammates may watch.";
                case MatchFormat.FreeForAll4P:
                    return "4-Player Free-for-All on Crossroads Isle: Four kingdoms clash across 8 bridges (bridges open at 10:00). Last kingdom standing wins.";
                default:
                    return "1v1 Duel on Twin Shores: Face 1 AI rival across a river island with 2 bridges (open at 10:00). Expand territory and capture the rival Town Hall to win.";
            }
        }

        private void RefreshSkirmishControlsVisual()
        {
            foreach (var kv in _skirmishFmtBgs)
            {
                bool active = kv.Key == _selectedSkirmishFormat;
                if (kv.Value != null)
                {
                    kv.Value.sprite = active ? _glassTabActiveSprite : _glassTileNormalSprite;
                    kv.Value.color = Color.white;
                }
                if (_skirmishFmtLabels.TryGetValue(kv.Key, out var lbl) && lbl != null)
                {
                    lbl.color = active ? Palette.UiTextDark : Palette.UiTextLight;
                }
                if (_skirmishFmtSubLabels.TryGetValue(kv.Key, out var sub) && sub != null)
                {
                    sub.color = active ? new Color(0.18f, 0.14f, 0.05f, 0.92f) : Palette.UiGlassTextMuted;
                }
            }

            if (_skirmishDescText != null)
            {
                _skirmishDescText.text = GetSkirmishFormatDescription(_selectedSkirmishFormat);
            }

            bool is2v2 = _selectedSkirmishFormat == MatchFormat.Teams2v2;
            foreach (var kv in _skirmishColorBtns)
            {
                Faction f = kv.Key;
                bool valid = IsFactionValidForFormat(f, _selectedSkirmishFormat);
                bool selected = valid && f == _selectedSkirmishFaction;
                if (kv.Value != null) kv.Value.interactable = valid;
                if (_skirmishColorBgs.TryGetValue(f, out var bg) && bg != null)
                {
                    bg.sprite = !valid ? _glassTileDisabledSprite : (selected ? _glassTileActiveSprite : _glassTileNormalSprite);
                    bg.color = Color.white;
                }
                if (_skirmishColorLabels.TryGetValue(f, out var lbl) && lbl != null)
                {
                    string fName = FactionUtility.GetDisplayName(f).ToUpperInvariant();
                    if (!valid)
                    {
                        lbl.text = $"{fName}\n<size=9>N/A</size>";
                        lbl.color = Palette.UiGlassTextMuted;
                    }
                    else if (is2v2)
                    {
                        int teamNum = (f == Faction.Blue || f == Faction.Gold) ? 1 : 2;
                        lbl.text = $"{fName}\n<size=9>TEAM {teamNum}</size>";
                        lbl.color = Palette.GetFactionColor(f, true);
                    }
                    else
                    {
                        lbl.text = selected ? $"★ {fName}" : fName;
                        lbl.color = Palette.GetFactionColor(f, true);
                    }
                }
            }
        }

        private void LaunchConfiguredSkirmish()
        {
            MatchConfig cfg = MatchQueueUtility.CreateMatchConfigForFormat(_selectedSkirmishFormat, _selectedSkirmishFaction, allHumanSeats: false);
            GameManager.Instance?.ConfigureMatch(MatchMode.SinglePlayerVsAI, cfg);
            GameManager.Instance?.StartNewGame();
        }

        private void BuildSettingsOverlay()
        {
            bool webGl = IsWebGlRuntime();
            _settingsPanel = CreatePanel("SettingsOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.09f, 0.76f));
            var card = CreateShadedPanel(
                "SettingsCard",
                _settingsPanel.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                webGl ? new Vector2(540f, 380f) : new Vector2(560f, 556f),
                Vector2.zero,
                _glassPanelSprite);

            var heading = CreateText(
                card.transform,
                "SettingsHeading",
                "GAME SETTINGS",
                24,
                Palette.AccentGold,
                TextAlignmentOptions.Center,
                new Vector2(0f, webGl ? 148f : 236f),
                new Vector2(460f, 38f));
            heading.characterSpacing = 1.6f;
            var sub = CreateText(
                card.transform,
                "SettingsSub",
                "Audio & profile preferences apply immediately.",
                12,
                Palette.UiGlassTextMuted,
                TextAlignmentOptions.Center,
                new Vector2(0f, webGl ? 118f : 206f),
                new Vector2(480f, 22f));
            sub.characterSpacing = 0.4f;
            if (!webGl)
            {
                sub.text = "Audio, display & profile preferences apply immediately.";
            }

            CreateSliderRow(
                card.transform,
                "MUSIC VOLUME",
                webGl ? 64f : 156f,
                ToyAudioManager.Instance != null ? ToyAudioManager.Instance.MusicVolume : 0.65f,
                val =>
                {
                    if (ToyAudioManager.Instance != null)
                    {
                        ToyAudioManager.Instance.SetVolumes(val, ToyAudioManager.Instance.SfxVolume);
                        GameManager.Instance?.SaveVolumes(val, ToyAudioManager.Instance.SfxVolume);
                    }
                    RefreshAllSettingsUI();
                },
                out _titleMusicSlider,
                out _titleMusicValText,
                labelX: -125f,
                sliderX: 48f,
                valueX: 185f);

            CreateSliderRow(
                card.transform,
                "SFX VOLUME",
                webGl ? 16f : 110f,
                ToyAudioManager.Instance != null ? ToyAudioManager.Instance.SfxVolume : 0.85f,
                val =>
                {
                    if (ToyAudioManager.Instance != null)
                    {
                        ToyAudioManager.Instance.SetVolumes(ToyAudioManager.Instance.MusicVolume, val);
                        GameManager.Instance?.SaveVolumes(ToyAudioManager.Instance.MusicVolume, val);
                    }
                    RefreshAllSettingsUI();
                },
                out _titleSfxSlider,
                out _titleSfxValText,
                labelX: -125f,
                sliderX: 48f,
                valueX: 185f);

            if (!webGl)
            {
                _titleFpsCapBtnLabel = CreateCycleRow(card.transform, "FPS CAP", 62f, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    GameManager.Instance?.CycleFramePacingMode();
                    RefreshAllSettingsUI();
                }, labelX: -125f, btnX: 85f, btnWidth: 210f);

                _titleQualityBtnLabel = CreateCycleRow(card.transform, "GRAPHICS QUALITY", 14f, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    GameManager.Instance?.CycleQualityPreset();
                    RefreshAllSettingsUI();
                }, labelX: -125f, btnX: 85f, btnWidth: 210f);

                _titleFullscreenBtnLabel = CreateCycleRow(card.transform, "DISPLAY MODE", -34f, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    Screen.fullScreen = !Screen.fullScreen;
                    RefreshAllSettingsUI();
                }, labelX: -125f, btnX: 85f, btnWidth: 210f);
            }

            float profileY = webGl ? -36f : -84f;
            var nameLbl = CreateText(card.transform, "SettingsNameLbl", "PLAYER NAME", 13, Palette.UiGlassTextMuted, TextAlignmentOptions.Left, new Vector2(-125f, profileY), new Vector2(180f, 30f));
            nameLbl.characterSpacing = 0.8f;
            _settingsNameInput = CreateInputField(card.transform, "SettingsNameInput", new Vector2(85f, profileY), new Vector2(210f, 38f), "Settler", 14, 18, TMP_InputField.CharacterValidation.None);
            _settingsNameInput.onEndEdit.AddListener(_ => SaveSettingsFromSettingsOverlay());

            if (!webGl)
            {
                float advToggleY = -134f;
                var advToggleBtn = CreateGlassButton(card.transform, "SettingsAdvBtn", "ADVANCED: SERVER URL v", new Vector2(0.5f, 0.5f), new Vector2(260f, 32f), _glassSubPillSprite, Palette.UiGlassTextMuted, 11, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    _settingsAdvOpen = !_settingsAdvOpen;
                    if (_settingsAdvRow != null) _settingsAdvRow.SetActive(_settingsAdvOpen);
                    if (_settingsAdvToggleLabel != null)
                    {
                        _settingsAdvToggleLabel.text = _settingsAdvOpen ? "ADVANCED: SERVER URL ^" : "ADVANCED: SERVER URL v";
                    }
                });
                advToggleBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, advToggleY);
                _settingsAdvToggleLabel = advToggleBtn.GetComponentInChildren<TextMeshProUGUI>();

                float advRowY = advToggleY - 42f;
                _settingsAdvRow = CreateContainer("SettingsAdvRow", card.transform, Vector2.zero, Vector2.one);
                _settingsServerUrlInput = CreateInputField(_settingsAdvRow.transform, "SettingsServerUrlInput", new Vector2(-56f, advRowY), new Vector2(316f, 34f), DedicatedServerArgsParser.DefaultMatchmakingServerUrl, 11, 120, TMP_InputField.CharacterValidation.None);
                _settingsServerUrlInput.onEndEdit.AddListener(_ => SaveSettingsFromSettingsOverlay());

                var resetServerBtn = CreateGlassButton(_settingsAdvRow.transform, "ResetServerUrlBtn", "RESET", new Vector2(0.5f, 0.5f), new Vector2(102f, 34f), _glassTileNormalSprite, Palette.UiTextLight, 11, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    if (_settingsServerUrlInput != null)
                    {
                        _settingsServerUrlInput.text = DedicatedServerArgsParser.DefaultMatchmakingServerUrl;
                        SaveSettingsFromSettingsOverlay();
                    }
                });
                resetServerBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(164f, advRowY);
                _settingsAdvRow.SetActive(false);
            }

            var closeBtn = CreateGlassButton(card.transform, "SettingsCloseBtn", "CLOSE", new Vector2(0.5f, 0.5f), new Vector2(228f, 44f), _glassHeroGoldSprite, Palette.UiTextDark, 15, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SaveSettingsFromSettingsOverlay();
                _settingsPanel.SetActive(false);
            });
            closeBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, webGl ? -130f : -228f);

            RefreshAllSettingsUI();
            _settingsPanel.SetActive(false);
        }

        private void OpenSettingsOverlay()
        {
            if (_settingsPanel == null) return;
            _settingsAdvOpen = false;
            if (_settingsAdvRow != null) _settingsAdvRow.SetActive(false);
            if (_settingsAdvToggleLabel != null) _settingsAdvToggleLabel.text = "ADVANCED: SERVER URL v";
            RefreshAllSettingsUI();
            _settingsPanel.SetActive(true);
        }

        private void SaveSettingsFromSettingsOverlay()
        {
            var platform = GameManager.Instance != null ? GameManager.Instance.Platform : null;
            if (platform == null) return;

            var settings = platform.LoadSettings();
            if (_settingsNameInput != null)
            {
                settings.DisplayName = MatchmakingRatingUtility.SanitizeDisplayName(_settingsNameInput.text);
                _settingsNameInput.text = settings.DisplayName;
                if (_mmNameInput != null) _mmNameInput.text = settings.DisplayName;
            }
            if (_settingsServerUrlInput != null)
            {
                settings.MatchmakingServerUrl = DedicatedServerArgsParser.NormalizeUrl(_settingsServerUrlInput.text);
                _settingsServerUrlInput.text = settings.MatchmakingServerUrl;
            }
            platform.SaveSettings(settings);
        }

        private void BuildPvPLobbyOverlay()
        {
            _pvpLobbyPanel = CreatePanel("PvPLobbyOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.09f, 0.76f));
            var card = CreateShadedPanel("PvPLobbyCard", _pvpLobbyPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(740f, 580f), Vector2.zero, _glassPanelSprite);

            _pvpHeadingText = CreateText(card.transform, "PvPHeading", "ONLINE MULTIPLAYER", 24, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 254f), new Vector2(620f, 36f));
            _pvpHeadingText.characterSpacing = 1.6f;

            _pvpTabSubtitleText = CreateText(card.transform, "PvPTabSubtitle", "Match automatically against other online players on dedicated servers.", 12, Palette.UiGlassTextMuted, TextAlignmentOptions.Center, new Vector2(0f, 224f), new Vector2(660f, 22f));

            // Top Glass Pill Tabs
            var mmTabGo = CreateGlassButton(card.transform, "TabMatchmakingBtn", "PUBLIC MATCHMAKING", new Vector2(0.5f, 0.5f), new Vector2(210f, 40f), _glassTabActiveSprite, Palette.UiTextDark, 11, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SelectPvPLobbyTab(0);
            });
            mmTabGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(-220f, 186f);
            _tabMmBtn = mmTabGo.GetComponent<Button>();

            var lbTabGo = CreateGlassButton(card.transform, "TabLeaderboardBtn", "LEADERBOARD", new Vector2(0.5f, 0.5f), new Vector2(210f, 40f), _glassTabInactiveSprite, Palette.UiGlassTextMuted, 13, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SelectPvPLobbyTab(1);
            });
            lbTabGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 186f);
            _tabLbBtn = lbTabGo.GetComponent<Button>();

            var privTabGo = CreateGlassButton(card.transform, "TabPrivateBtn", "PRIVATE ROOM", new Vector2(0.5f, 0.5f), new Vector2(210f, 40f), _glassTabInactiveSprite, Palette.UiGlassTextMuted, 12, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SelectPvPLobbyTab(2);
            });
            privTabGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(220f, 186f);
            _tabPrivBtn = privTabGo.GetComponent<Button>();

            // Tab 0: Public & Ranked Matchmaking (clear selectable cards + rule description + Start Search)
            _mmSection = CreateContainer("MatchmakingSection", card.transform, Vector2.zero, Vector2.one);
            CreateText(_mmSection.transform, "NameLbl", "NAME:", 11, Palette.UiGlassTextMuted, TextAlignmentOptions.Left, new Vector2(-296f, 140f), new Vector2(56f, 22f));
            _mmNameInput = CreateInputField(_mmSection.transform, "MmNameInput", new Vector2(-190f, 140f), new Vector2(150f, 38f), "Settler", 14, 18, TMP_InputField.CharacterValidation.None);

            var profileBanner = CreateShadedPanel("ProfileBanner", _mmSection.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(418f, 40f), new Vector2(113f, 140f), _glassSubPillSprite);
            _mmProfileText = CreateText(profileBanner.transform, "ProfileTxt", "RATING 1000 · BRONZE   |   0W - 0L (Ranked)", 14, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(396f, 32f));
            _mmProfileText.characterSpacing = 0.6f;

            _mmFindRankedBtn = CreateOnlineQueueCard(_mmSection.transform, "FindRankedBtn", "RANKED 1v1", "Twin Shores · Competitive", MatchQueueType.Ranked, new Vector2(-162f, 74f), new Vector2(312f, 62f));
            _mmFindCasualBtn = CreateOnlineQueueCard(_mmSection.transform, "FindCasualBtn", "CASUAL 1v1", "Twin Shores · Unranked", MatchQueueType.Casual, new Vector2(162f, 74f), new Vector2(312f, 62f));

            _mmFindPublic3PBtn = CreateOnlineQueueCard(_mmSection.transform, "FindPublic3PBtn", "3-PLAYER FREE-FOR-ALL", "Three Rivers · 3 Players", MatchQueueType.Public3P, new Vector2(-214f, 4f), new Vector2(204f, 62f));
            _mmFindPublic4P2v2Btn = CreateOnlineQueueCard(_mmSection.transform, "FindPublic4P2v2Btn", "2v2 TEAMS", "Crossroads Isle · Allied Pairs", MatchQueueType.Public4PTeams2v2, new Vector2(0f, 4f), new Vector2(204f, 62f));
            _mmFindPublic4PFfaBtn = CreateOnlineQueueCard(_mmSection.transform, "FindPublic4PFfaBtn", "4-PLAYER FREE-FOR-ALL", "Crossroads Isle · 4 Players", MatchQueueType.Public4PFreeForAll, new Vector2(214f, 4f), new Vector2(204f, 62f));

            var mmDescBox = CreateShadedPanel("MmModeDescBox", _mmSection.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(636f, 64f), new Vector2(0f, -68f), _glassSubPillSprite);
            _mmModeDescText = CreateText(mmDescBox.transform, "MmModeDescTxt", "", 13, Palette.UiParchment, TextAlignmentOptions.Center, Vector2.zero, new Vector2(604f, 50f));
            _mmModeDescText.characterSpacing = 0.3f;

            _mmStartSearchBtn = CreateGlassButton(_mmSection.transform, "StartQueueSearchBtn", "START SEARCH", new Vector2(0.5f, 0.5f), new Vector2(290f, 48f), _glassHeroGoldSprite, Palette.UiTextDark, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                StartMatchmakingSearch(_selectedOnlineQueue);
            });
            _mmStartSearchBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -134f);

            _mmCancelBtn = CreateGlassButton(_mmSection.transform, "CancelSearchBtn", "CANCEL SEARCH", new Vector2(0.5f, 0.5f), new Vector2(290f, 48f), _glassDemolishNormalSprite, Palette.UiTextLight, 15, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                MatchmakingClient.Instance?.CancelQueue();
                UpdateMatchmakingButtonsState(false);
            });
            _mmCancelBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -134f);
            _mmCancelBtn.SetActive(false);

            _mmServerStatusText = CreateText(_mmSection.transform, "MmServerStatusTxt", "Checking dedicated server status...", 12, Palette.UiGlassTextMuted, TextAlignmentOptions.Center, new Vector2(0f, -174f), new Vector2(636f, 22f));
            _mmServerStatusText.characterSpacing = 0.4f;

            SelectOnlineQueue(_selectedOnlineQueue);

            // Tab 1: Ranked Leaderboard
            _leaderboardSection = CreateContainer("LeaderboardSection", card.transform, Vector2.zero, Vector2.one);
            var lbBox = CreateShadedPanel("LeaderboardBox", _leaderboardSection.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(636f, 260f), new Vector2(0f, 16f), _glassSubPillSprite);
            _leaderboardBodyText = CreateText(lbBox.transform, "LeaderboardBody", "Click REFRESH STANDINGS to load top Ranked rulers.", 14, Palette.UiTextLight, TextAlignmentOptions.TopLeft, Vector2.zero, new Vector2(596f, 224f));
            _leaderboardBodyText.characterSpacing = 0.4f;

            var lbRefreshBtn = CreateGlassButton(_leaderboardSection.transform, "LbRefreshBtn", "REFRESH STANDINGS", new Vector2(0.5f, 0.5f), new Vector2(248f, 44f), _glassTileNormalSprite, Palette.AccentGold, 13, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                RefreshLeaderboard();
            });
            lbRefreshBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -142f);

            // Tab 2: Play With Friends (clean 2-column Host / Join split)
            _privateSection = CreateContainer("PrivateRoomSection", card.transform, Vector2.zero, Vector2.one);

            var hostCard = CreateShadedPanel("PrivHostCard", _privateSection.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(332f, 336f), new Vector2(-162f, -12f), _glassSubPillSprite);
            var hostHdr = CreateText(hostCard.transform, "HostHdr", "HOST A PRIVATE ROOM", 14, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 146f), new Vector2(300f, 24f));
            hostHdr.characterSpacing = 1.0f;
            var hostHint = CreateText(hostCard.transform, "HostHint", "1. Pick a format & create a code to share.", 11, Palette.UiGlassTextMuted, TextAlignmentOptions.Center, new Vector2(0f, 120f), new Vector2(308f, 20f));
            hostHint.characterSpacing = 0.2f;

            CreatePrivateFormatButton(hostCard.transform, "PrivFmt_1v1", "1v1 DUEL", MatchFormat.Duel1v1, new Vector2(-79f, 80f));
            CreatePrivateFormatButton(hostCard.transform, "PrivFmt_3P", "3P FREE-FOR-ALL", MatchFormat.FreeForAll3P, new Vector2(79f, 80f));
            CreatePrivateFormatButton(hostCard.transform, "PrivFmt_2v2", "2v2 TEAMS", MatchFormat.Teams2v2, new Vector2(-79f, 34f));
            CreatePrivateFormatButton(hostCard.transform, "PrivFmt_4P", "4P FREE-FOR-ALL", MatchFormat.FreeForAll4P, new Vector2(79f, 34f));

            _privateModeDescText = CreateText(hostCard.transform, "PrivModeDescTxt", "", 11, Palette.UiParchment, TextAlignmentOptions.Center, new Vector2(0f, -4f), new Vector2(308f, 26f));
            _privateModeDescText.characterSpacing = 0.2f;
            RefreshPrivateFormatButtonsVisual();

            var hostBtn = CreateGlassButton(hostCard.transform, "PrivateCreateBtn", "CREATE ROOM CODE", new Vector2(0.5f, 0.5f), new Vector2(188f, 42f), _glassAccentBlueSprite, Palette.UiTextLight, 12, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                if (_pvpCodeText != null) _pvpCodeText.text = "CREATING...";
                if (_pvpStatusText != null)
                {
                    _pvpStatusText.color = Palette.UiTextLight;
                    _pvpStatusText.text = $"Creating {GetFriendlyFormatName(_selectedPrivateFormat)} room...";
                }
                MatchConfig cfg = MatchQueueUtility.CreateMatchConfigForFormat(_selectedPrivateFormat, Faction.Blue, allHumanSeats: true);
                PvPSessionManager.Instance?.StartHostRelayFromUI(cfg);
            });
            hostBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-54f, -46f);

            var copyBtn = CreateGlassButton(hostCard.transform, "CopyCodeBtn", "COPY", new Vector2(0.5f, 0.5f), new Vector2(96f, 42f), _glassTileNormalSprite, Palette.UiTextLight, 13, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                string code = PvPSessionManager.Instance != null ? PvPSessionManager.Instance.CurrentJoinCode : "";
                if (!string.IsNullOrEmpty(code))
                {
                    GUIUtility.systemCopyBuffer = code;
                    ShowToast($"Copied code: {code}", false);
                }
            });
            copyBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(100f, -46f);

            var codeBg = CreateShadedPanel("CodeBox", hostCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(296f, 38f), new Vector2(0f, -94f), _glassTileNormalSprite);
            _pvpCodeText = CreateText(codeBg.transform, "RoomCode", "---", 20, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(276f, 32f));

            _privateStartAiFillBtn = CreateGlassButton(hostCard.transform, "PrivStartAiFillBtn", "START WITH AI", new Vector2(0.5f, 0.5f), new Vector2(296f, 36f), _glassTileNormalSprite, Palette.AccentGold, 11, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                PvPSessionManager.Instance?.StartPrivateMatchNowWithAI();
            });
            _privateStartAiFillBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -140f);

            var joinCard = CreateShadedPanel("PrivJoinCard", _privateSection.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(292f, 336f), new Vector2(178f, -12f), _glassSubPillSprite);
            var joinHdr = CreateText(joinCard.transform, "JoinHdr", "JOIN A FRIEND", 14, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 146f), new Vector2(260f, 24f));
            joinHdr.characterSpacing = 1.0f;
            var joinHelp = CreateText(joinCard.transform, "JoinHelp", "Ask your host for their room code and enter it below to join their match.", 13, Palette.UiGlassTextMuted, TextAlignmentOptions.Center, new Vector2(0f, 74f), new Vector2(254f, 76f));
            joinHelp.characterSpacing = 0.2f;

            _pvpJoinInput = CreateInputField(joinCard.transform, "JoinCodeInput", new Vector2(0f, -12f), new Vector2(246f, 48f), "ENTER ROOM CODE", 16, 10, TMP_InputField.CharacterValidation.Alphanumeric);

            var joinGoBtn = CreateGlassButton(joinCard.transform, "ConfirmJoinBtn", "JOIN ROOM", new Vector2(0.5f, 0.5f), new Vector2(246f, 50f), _glassHeroGoldSprite, Palette.UiTextDark, 15, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                if (_pvpJoinInput != null)
                {
                    PvPSessionManager.Instance?.StartJoinRelayFromUI(_pvpJoinInput.text);
                }
            });
            joinGoBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -78f);

            _pvpStatusText = CreateText(card.transform, "PvPStatus", "Ready.", 13, Palette.UiGlassTextMuted, TextAlignmentOptions.Center, new Vector2(0f, -208f), new Vector2(660f, 36f));
            _pvpStatusText.characterSpacing = 0.4f;

            var cancelBtn = CreateGlassButton(card.transform, "CancelPvpBtn", "MAIN MENU", new Vector2(0.5f, 0.5f), new Vector2(228f, 44f), _glassDemolishNormalSprite, Palette.UiTextLight, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                MatchmakingClient.Instance?.CancelQueueSilently();
                PvPSessionManager.Instance?.ShutdownImmediate();
                _pvpLobbyPanel.SetActive(false);
            });
            cancelBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -252f);

            _pvpLobbyPanel.SetActive(false);
        }

        private GameObject CreateOnlineQueueCard(
            Transform parent,
            string name,
            string title,
            string subtitle,
            MatchQueueType queue,
            Vector2 pos,
            Vector2 size)
        {
            var go = CreateShadedPanel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), size, pos, _glassTileNormalSprite);
            var bg = go.GetComponent<Image>();
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() =>
            {
                if (MatchmakingClient.Instance != null && MatchmakingClient.Instance.IsSearching) return;
                ToyAudioManager.Instance?.PlayUiClick();
                SelectOnlineQueue(queue);
            });

            var titleTmp = CreateText(go.transform, "Label", title, 13, Palette.UiTextLight, TextAlignmentOptions.Center, new Vector2(0f, 11f), new Vector2(size.x - 16f, 22f));
            titleTmp.characterSpacing = 0.4f;
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 9f;
            titleTmp.fontSizeMax = 13f;
            var subTmp = CreateText(go.transform, "Sub", subtitle, 10, Palette.UiGlassTextMuted, TextAlignmentOptions.Center, new Vector2(0f, -12f), new Vector2(size.x - 14f, 20f));
            subTmp.characterSpacing = 0.2f;
            subTmp.enableAutoSizing = true;
            subTmp.fontSizeMin = 8f;
            subTmp.fontSizeMax = 10f;

            _mmQueueBgs[queue] = bg;
            _mmQueueSubLabels[queue] = subTmp;
            return go;
        }

        private void SelectOnlineQueue(MatchQueueType queue)
        {
            _selectedOnlineQueue = queue;
            foreach (var kv in _mmQueueBgs)
            {
                bool active = kv.Key == queue;
                if (kv.Value != null)
                {
                    kv.Value.sprite = active ? _glassTileActiveSprite : (kv.Key == MatchQueueType.Ranked ? _glassAccentBlueSprite : _glassTileNormalSprite);
                    kv.Value.color = Color.white;
                }
            }
            if (_mmModeDescText != null)
            {
                _mmModeDescText.text = GetOnlineQueueDescription(queue, _lastHealth, _hasHealth);
            }
        }

        private static string GetOnlineQueueDescription(MatchQueueType queue, HealthResponseDto health, bool hasHealth)
        {
            int waiting = 0;
            if (hasHealth)
            {
                switch (queue)
                {
                    case MatchQueueType.Ranked: waiting = health.rankedQueueSize; break;
                    case MatchQueueType.Casual: waiting = health.casualQueueSize; break;
                    case MatchQueueType.Public3P: waiting = health.public3pQueueSize; break;
                    case MatchQueueType.Public4PTeams2v2: waiting = health.public4p2v2QueueSize; break;
                    case MatchQueueType.Public4PFreeForAll: waiting = health.public4pFfaQueueSize; break;
                }
            }
            string qNote = hasHealth ? $" · {waiting} waiting" : "";
            switch (queue)
            {
                case MatchQueueType.Ranked:
                    return $"RANKED 1v1: Competitive match updating your rating on Twin Shores. Live action with no pause; leaving counts as forfeit{qNote}.";
                case MatchQueueType.Casual:
                    return $"CASUAL 1v1: Unranked duel on Twin Shores across 2 river bridges. Practice tactics with nothing on the line{qNote}.";
                case MatchQueueType.Public3P:
                    return $"3-PLAYER FREE-FOR-ALL: Three rulers clash on Three Rivers across 6 bridges (bridges open at 10:00). Last ruler standing wins{qNote}.";
                case MatchQueueType.Public4PTeams2v2:
                    return $"2v2 TEAMS: Allied Blue & Gold vs Red & Purple on Crossroads Isle (8 bridges). Teammates share vision and victory{qNote}.";
                case MatchQueueType.Public4PFreeForAll:
                    return $"4-PLAYER FREE-FOR-ALL: Four kingdoms battle on Crossroads Isle across 8 bridges (bridges open at 10:00). Last kingdom standing wins{qNote}.";
                default:
                    return "";
            }
        }

        private void CreatePrivateFormatButton(Transform parent, string name, string label, MatchFormat format, Vector2 pos)
        {
            var go = CreateGlassButton(parent, name, label, new Vector2(0.5f, 0.5f), new Vector2(150f, 38f), _glassTabInactiveSprite, Palette.UiGlassTextMuted, 11, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                _selectedPrivateFormat = format;
                RefreshPrivateFormatButtonsVisual();
            });
            go.GetComponent<RectTransform>().anchoredPosition = pos;
            _privateFmtBgs[format] = go.GetComponent<Image>();
            var privLbl = go.GetComponentInChildren<TextMeshProUGUI>();
            if (privLbl != null)
            {
                privLbl.enableAutoSizing = true;
                privLbl.fontSizeMin = 8.5f;
                privLbl.fontSizeMax = 11f;
                privLbl.characterSpacing = 0.3f;
            }
            _privateFmtLabels[format] = privLbl;
        }

        private void RefreshPrivateFormatButtonsVisual()
        {
            foreach (var kv in _privateFmtBgs)
            {
                bool active = kv.Key == _selectedPrivateFormat;
                if (kv.Value != null)
                {
                    kv.Value.sprite = active ? _glassTabActiveSprite : _glassTabInactiveSprite;
                    kv.Value.color = Color.white;
                }
                if (_privateFmtLabels.TryGetValue(kv.Key, out var lbl) && lbl != null)
                {
                    lbl.color = active ? Palette.UiTextDark : Palette.UiGlassTextMuted;
                }
            }
            if (_privateModeDescText != null)
            {
                switch (_selectedPrivateFormat)
                {
                    case MatchFormat.FreeForAll3P:
                        _privateModeDescText.text = "3-Player Free-for-All · Three Rivers · 6 Bridges";
                        break;
                    case MatchFormat.Teams2v2:
                        _privateModeDescText.text = "2v2 Teams (Blue & Gold vs Red & Purple) · Crossroads Isle";
                        break;
                    case MatchFormat.FreeForAll4P:
                        _privateModeDescText.text = "4-Player Free-for-All · Crossroads Isle · 8 Bridges";
                        break;
                    default:
                        _privateModeDescText.text = "1v1 Duel · Twin Shores · 2 Bridges";
                        break;
                }
            }
        }

        private TMP_InputField CreateInputField(
            Transform parent,
            string name,
            Vector2 pos,
            Vector2 size,
            string placeholderStr,
            int fontSize,
            int charLimit,
            TMP_InputField.CharacterValidation validation)
        {
            var inputBg = CreateShadedPanel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), size, pos, _glassSubPillSprite);

            var textArea = CreateContainer("TextArea", inputBg.transform, Vector2.zero, Vector2.one);
            var taRect = textArea.GetComponent<RectTransform>();
            taRect.offsetMin = new Vector2(12f, 6f);
            taRect.offsetMax = new Vector2(-12f, -6f);
            textArea.AddComponent<RectMask2D>();

            Vector2 textSize = size - new Vector2(24f, 12f);
            var placeholder = CreateText(textArea.transform, "Placeholder", placeholderStr, Mathf.Max(11, fontSize - 2), Palette.UiGlassTextMuted, TextAlignmentOptions.Center, Vector2.zero, textSize);
            placeholder.characterSpacing = 0.5f;
            var inputText = CreateText(textArea.transform, "Text", "", fontSize, Palette.UiTextLight, TextAlignmentOptions.Center, Vector2.zero, textSize);
            inputText.characterSpacing = 0.5f;

            var field = inputBg.AddComponent<TMP_InputField>();
            field.textViewport = taRect;
            field.textComponent = inputText;
            field.placeholder = placeholder;
            field.characterLimit = charLimit;
            field.characterValidation = validation;
            return field;
        }

        private void OpenPvPLobby(int tabIndex)
        {
            if (_pvpLobbyPanel == null) return;
            EnsureMatchmakingEventsHooked();
            _pvpLobbyPanel.SetActive(true);

            var settings = GameManager.Instance != null && GameManager.Instance.Platform != null
                ? GameManager.Instance.Platform.LoadSettings()
                : null;
            if (_mmNameInput != null)
            {
                _mmNameInput.text = settings != null && !string.IsNullOrWhiteSpace(settings.DisplayName)
                    ? settings.DisplayName
                    : "Settler";
            }

            if (IsWebGlRuntime())
            {
                if (_tabMmBtn != null) _tabMmBtn.gameObject.SetActive(false);
                if (_tabPrivBtn != null) _tabPrivBtn.gameObject.SetActive(false);
                if (_tabLbBtn != null) _tabLbBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 186f);
                SelectPvPLobbyTab(1);
                return;
            }

            SelectPvPLobbyTab(tabIndex);
        }

        private void SelectPvPLobbyTab(int tabIndex)
        {
            if (IsWebGlRuntime())
            {
                tabIndex = 1;
            }
            _activePvpTab = Mathf.Clamp(tabIndex, 0, 2);
            _mmSection?.SetActive(_activePvpTab == 0);
            _leaderboardSection?.SetActive(_activePvpTab == 1);
            _privateSection?.SetActive(_activePvpTab == 2);

            UpdateTabButtonVisual(_tabMmBtn, _activePvpTab == 0);
            UpdateTabButtonVisual(_tabLbBtn, _activePvpTab == 1);
            UpdateTabButtonVisual(_tabPrivBtn, _activePvpTab == 2);

            if (_pvpHeadingText != null)
            {
                _pvpHeadingText.text = _activePvpTab == 1
                    ? "RANKED LEADERBOARD"
                    : "ONLINE MULTIPLAYER";
            }

            if (_pvpTabSubtitleText != null)
            {
                _pvpTabSubtitleText.text = _activePvpTab == 0
                    ? "Match automatically against other online players on dedicated servers."
                    : (_activePvpTab == 1
                        ? "Top Ranked 1v1 rulers ordered by rating."
                        : "Invite-only match using a shareable room code (or fill open seats with AI).");
            }

            if (_activePvpTab == 0)
            {
                bool searching = MatchmakingClient.Instance != null && MatchmakingClient.Instance.IsSearching;
                UpdateMatchmakingButtonsState(searching);
                if (!searching && _pvpStatusText != null)
                {
                    _pvpStatusText.color = Palette.UiParchment;
                    _pvpStatusText.text = "Select a mode above and click START SEARCH.";
                }
                RefreshPlayerProfile();
            }
            else if (_activePvpTab == 1)
            {
                RefreshLeaderboard();
            }
            else
            {
                if (_pvpStatusText != null)
                {
                    _pvpStatusText.color = Palette.UiParchment;
                    _pvpStatusText.text = "Create a room code to host, or enter a friend's room code to join.";
                }
            }
        }

        private void UpdateTabButtonVisual(Button btn, bool active)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = active ? _glassTabActiveSprite : _glassTabInactiveSprite;
                img.color = Color.white;
            }
            var lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null) lbl.color = active ? Palette.UiTextDark : Palette.UiGlassTextMuted;
        }

        private void SaveMatchmakingSettingsFromUI()
        {
            var platform = GameManager.Instance != null ? GameManager.Instance.Platform : null;
            if (platform == null) return;

            var settings = platform.LoadSettings();
            if (_mmNameInput != null)
            {
                settings.DisplayName = MatchmakingRatingUtility.SanitizeDisplayName(_mmNameInput.text);
                _mmNameInput.text = settings.DisplayName;
                if (_settingsNameInput != null) _settingsNameInput.text = settings.DisplayName;
            }
            if (_settingsServerUrlInput != null && !string.IsNullOrWhiteSpace(_settingsServerUrlInput.text))
            {
                settings.MatchmakingServerUrl = DedicatedServerArgsParser.NormalizeUrl(_settingsServerUrlInput.text);
                _settingsServerUrlInput.text = settings.MatchmakingServerUrl;
            }
            platform.SaveSettings(settings);
        }

        private string GetConfiguredServerUrlFromUI()
        {
            if (_settingsServerUrlInput != null && !string.IsNullOrWhiteSpace(_settingsServerUrlInput.text))
            {
                return DedicatedServerArgsParser.NormalizeUrl(_settingsServerUrlInput.text);
            }
            return MatchmakingClient.ResolveConfiguredServerUrl();
        }

        private void StartMatchmakingSearch(MatchQueueType queue)
        {
            SaveMatchmakingSettingsFromUI();
            var platform = GameManager.Instance != null ? GameManager.Instance.Platform : null;
            string playerId = platform != null ? platform.PlayerId : System.Guid.NewGuid().ToString("N");
            string displayName = platform != null ? platform.PlayerDisplayName : "Settler";
            string url = GetConfiguredServerUrlFromUI();

            UpdateMatchmakingButtonsState(true);
            MatchmakingClient.Instance?.JoinQueue(queue, url, playerId, displayName);
        }

        private void UpdateMatchmakingButtonsState(bool searching)
        {
            _mmStartSearchBtn?.SetActive(!searching);
            _mmCancelBtn?.SetActive(searching);
            SetQueueCardInteractable(_mmFindRankedBtn, !searching);
            SetQueueCardInteractable(_mmFindCasualBtn, !searching);
            SetQueueCardInteractable(_mmFindPublic3PBtn, !searching);
            SetQueueCardInteractable(_mmFindPublic4P2v2Btn, !searching);
            SetQueueCardInteractable(_mmFindPublic4PFfaBtn, !searching);
        }

        private static void SetQueueCardInteractable(GameObject card, bool interactable)
        {
            if (card == null) return;
            var btn = card.GetComponent<Button>();
            if (btn != null) btn.interactable = interactable;
        }

        private void RefreshPlayerProfile()
        {
            if (_mmProfileText == null) return;
            var platform = GameManager.Instance != null ? GameManager.Instance.Platform : null;
            string playerId = platform != null ? platform.PlayerId : "";
            if (string.IsNullOrEmpty(playerId) || MatchmakingClient.Instance == null) return;

            string url = GetConfiguredServerUrlFromUI();
            if (_mmServerStatusText != null)
            {
                _mmServerStatusText.color = new Color(Palette.UiParchment.r, Palette.UiParchment.g, Palette.UiParchment.b, 0.85f);
                _mmServerStatusText.text = "Checking dedicated server status...";
            }
            MatchmakingClient.Instance?.FetchHealth(
                url,
                HandleHealthUpdated,
                _ =>
                {
                    if (_mmServerStatusText != null)
                    {
                        _mmServerStatusText.color = Palette.AlertCoral;
                        _mmServerStatusText.text = "Server offline or unreachable";
                    }
                });
            MatchmakingClient.Instance.FetchProfile(
                url,
                playerId,
                profile =>
                {
                    if (_mmProfileText != null)
                    {
                        _mmProfileText.color = Palette.AccentGold;
                        _mmProfileText.text = $"RATING {profile.elo} · {profile.tier.ToUpperInvariant()}   |   {profile.rankedWins}W - {profile.rankedLosses}L (Ranked)";
                    }
                },
                err =>
                {
                    if (_mmProfileText != null)
                    {
                        _mmProfileText.color = Palette.UiParchment;
                        _mmProfileText.text = "Coordinator offline — verify Server URL or start local Coordinator";
                    }
                });
        }

        private void RefreshLeaderboard()
        {
            if (_leaderboardBodyText == null || MatchmakingClient.Instance == null) return;
            _leaderboardBodyText.text = "Loading leaderboard...";
            string url = GetConfiguredServerUrlFromUI();
            MatchmakingClient.Instance.FetchLeaderboard(
                url,
                10,
                resp =>
                {
                    if (_leaderboardBodyText == null) return;
                    if (resp.entries == null || resp.entries.Length == 0)
                    {
                        _leaderboardBodyText.text = "No ranked matches settled yet.\nBe the first kingdom on the leaderboard!";
                        return;
                    }

                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i < resp.entries.Length; i++)
                    {
                        LeaderboardEntryDto e = resp.entries[i];
                        sb.AppendLine($"#{e.rank,-2}  {e.displayName,-16}  {e.elo} ({e.tier})   {e.rankedWins}W-{e.rankedLosses}L");
                    }
                    _leaderboardBodyText.text = sb.ToString();
                },
                err =>
                {
                    if (_leaderboardBodyText != null)
                    {
                        _leaderboardBodyText.text = $"Could not load leaderboard: {err}";
                    }
                });
        }

        private bool _matchmakingEventsHooked;

        private void EnsureMatchmakingEventsHooked()
        {
            if (_matchmakingEventsHooked) return;
            var mm = MatchmakingClient.Instance;
            if (mm == null) return;
            _matchmakingEventsHooked = true;
            mm.OnQueueStatusUpdated += HandleQueueStatusUpdated;
            mm.OnHealthUpdated += HandleHealthUpdated;
            mm.OnMatchmakingError += HandleLobbyError;
        }

        private void HandleHealthUpdated(HealthResponseDto health)
        {
            _lastHealth = health;
            _hasHealth = true;
            if (_mmQueueSubLabels.TryGetValue(MatchQueueType.Ranked, out var lR) && lR != null)
                lR.text = $"Twin Shores · {health.rankedQueueSize} waiting";
            if (_mmQueueSubLabels.TryGetValue(MatchQueueType.Casual, out var lC) && lC != null)
                lC.text = $"Twin Shores · {health.casualQueueSize} waiting";
            if (_mmQueueSubLabels.TryGetValue(MatchQueueType.Public3P, out var l3) && l3 != null)
                l3.text = $"Three Rivers · {health.public3pQueueSize} waiting";
            if (_mmQueueSubLabels.TryGetValue(MatchQueueType.Public4PTeams2v2, out var l22) && l22 != null)
                l22.text = $"Crossroads Isle · {health.public4p2v2QueueSize} waiting";
            if (_mmQueueSubLabels.TryGetValue(MatchQueueType.Public4PFreeForAll, out var l4) && l4 != null)
                l4.text = $"Crossroads Isle · {health.public4pFfaQueueSize} waiting";
            if (_mmModeDescText != null)
            {
                _mmModeDescText.text = GetOnlineQueueDescription(_selectedOnlineQueue, health, true);
            }
            if (_mmServerStatusText == null) return;
            int queued = health.rankedQueueSize + health.casualQueueSize + health.public3pQueueSize + health.public4p2v2QueueSize + health.public4pFfaQueueSize;
            _mmServerStatusText.color = Palette.ValidMint;
            _mmServerStatusText.text = $"Server Online (v{health.serverVersion}) · {queued} in queue · {health.activeMatches}/{health.maxConcurrentMatches} active matches";
        }

        private void HandleQueueStatusUpdated(string status, bool searching)
        {
            UpdateMatchmakingButtonsState(searching);
            HandleLobbyStatus(status);
        }

        private void HookPvPSessionEvents()
        {
            var mgr = PvPSessionManager.Instance;
            if (mgr != null)
            {
                mgr.OnLobbyStatusChanged += HandleLobbyStatus;
                mgr.OnJoinCodeReady += HandleLobbyCodeReady;
                mgr.OnLobbyError += HandleLobbyError;
                mgr.OnSessionClosed += HandleSessionClosed;
            }
            EnsureMatchmakingEventsHooked();
        }

        private void UnhookPvPSessionEvents()
        {
            var mgr = PvPSessionManager.Instance;
            if (mgr != null)
            {
                mgr.OnLobbyStatusChanged -= HandleLobbyStatus;
                mgr.OnJoinCodeReady -= HandleLobbyCodeReady;
                mgr.OnLobbyError -= HandleLobbyError;
                mgr.OnSessionClosed -= HandleSessionClosed;
            }
            var mm = MatchmakingClient.Instance;
            if (mm != null && _matchmakingEventsHooked)
            {
                _matchmakingEventsHooked = false;
                mm.OnQueueStatusUpdated -= HandleQueueStatusUpdated;
                mm.OnHealthUpdated -= HandleHealthUpdated;
                mm.OnMatchmakingError -= HandleLobbyError;
            }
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

        private sealed class HudCardHoverTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public System.Action OnEnter;
            public System.Action OnExit;
            public void OnPointerEnter(PointerEventData eventData) => OnEnter?.Invoke();
            public void OnPointerExit(PointerEventData eventData) => OnExit?.Invoke();
        }

        private GameObject CreateShadedPanel(
            string name,
            Transform parent,
            Vector2 minA,
            Vector2 maxA,
            Vector2 size,
            Vector2 pos,
            Sprite sprite)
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
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            return go;
        }

        private GameObject CreateShadedCircleButton(
            string name,
            Transform parent,
            Vector2 minA,
            Vector2 maxA,
            Vector2 pos,
            float size,
            out Image bgImg,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = gameObject.layer;
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = minA;
            rect.anchorMax = maxA;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = pos;
            bgImg = go.AddComponent<Image>();
            bgImg.sprite = _glassCircleNormalSprite;
            bgImg.color = Color.white;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bgImg;
            btn.onClick.AddListener(onClick);
            return go;
        }

        private GameObject CreateGlassButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchor,
            Vector2 size,
            Sprite bgSprite,
            Color txtCol,
            int fontSize,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = CreateShadedPanel(name, parent, anchor, anchor, size, Vector2.zero, bgSprite);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.onClick.AddListener(onClick);
            var txt = CreateText(go.transform, "Label", label, fontSize, txtCol, TextAlignmentOptions.Center, Vector2.zero, size - new Vector2(18f, 10f));
            txt.characterSpacing = 1.0f;
            return go;
        }

        private void BuildPlayingHud()
        {
            _hudPanel = CreateContainer("PlayingHUD", transform, Vector2.zero, Vector2.one);

            // 1. Top-Left Minimal Shaded Glass Resource & Population Pill
            var topBar = CreateShadedPanel("TopResourceBar", _hudPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(448f, 60f), new Vector2(236f, -34f), _glassPillSprite);
            topBar.GetComponent<Image>().raycastTarget = false;

            CreateGlassResourceChip(topBar.transform, "WoodChip", ToyIconGenerator.CreateResourceIcon(ResourceType.Wood), -162f, Palette.TimberLight, out _woodText, out _woodFillBar);
            CreateGlassResourceChip(topBar.transform, "StoneChip", ToyIconGenerator.CreateResourceIcon(ResourceType.Stone), -80f, Palette.StoneLight, out _stoneText, out _stoneFillBar);
            CreateGlassResourceChip(topBar.transform, "FoodChip", ToyIconGenerator.CreateResourceIcon(ResourceType.Food), 2f, Palette.WheatGold, out _foodText, out _foodFillBar);

            var topDiv = new GameObject("Divider");
            topDiv.transform.SetParent(topBar.transform, false);
            topDiv.layer = gameObject.layer;
            var divRect = topDiv.AddComponent<RectTransform>();
            divRect.anchoredPosition = new Vector2(54f, 0f);
            divRect.sizeDelta = new Vector2(1.5f, 24f);
            var divImg = topDiv.AddComponent<Image>();
            divImg.color = Palette.UiGlassBorderMuted;
            divImg.raycastTarget = false;

            // Army shield + value + Fed indicator dot
            CreateHudMiniIcon(topBar.transform, "ArmyIcon", ToyIconGenerator.CreateArmyShieldIcon(), new Vector2(78f, 0f), 22f);
            _soldiersText = CreateText(topBar.transform, "SoldiersCount", "2/3", 13, Palette.UiTextLight, TextAlignmentOptions.Left, new Vector2(114f, 0f), new Vector2(44f, 24f));
            _soldiersText.characterSpacing = 0.5f;

            var fedGo = new GameObject("ArmyFedDot");
            fedGo.transform.SetParent(topBar.transform, false);
            fedGo.layer = gameObject.layer;
            var fedRect = fedGo.AddComponent<RectTransform>();
            fedRect.anchoredPosition = new Vector2(138f, 0f);
            fedRect.sizeDelta = new Vector2(8f, 8f);
            _armyFedDot = fedGo.AddComponent<Image>();
            _armyFedDot.sprite = ToyIconGenerator.CreateCircleSprite(32);
            _armyFedDot.color = Palette.ValidMint;
            _armyFedDot.raycastTarget = false;

            // Villagers / Folk
            CreateHudMiniIcon(topBar.transform, "FolkIcon", ToyIconGenerator.CreateFolkIcon(), new Vector2(164f, 0f), 22f);
            _villagersText = CreateText(topBar.transform, "VillagersCount", "7", 13, Palette.UiTextLight, TextAlignmentOptions.Left, new Vector2(191f, 0f), new Vector2(30f, 24f));
            _villagersText.characterSpacing = 0.5f;

            // 2. Top-Center Minimal Territory Crest Pill
            var crest = CreateShadedPanel("TerritoryCrest", _hudPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(268f, 54f), new Vector2(0f, -31f), _glassPillSprite);
            crest.GetComponent<Image>().raycastTarget = false;
            _territoryCrestRect = crest.GetComponent<RectTransform>();

            _blueZoneCountText = CreateText(crest.transform, "BlueZoneCount", "1", 18, Palette.TeamBlueLight, TextAlignmentOptions.Center, new Vector2(-96f, 0f), new Vector2(36f, 28f));
            _blueZoneCountText.characterSpacing = 0f;
            _redZoneCountText = CreateText(crest.transform, "RedZoneCount", "1", 18, Palette.TeamRedLight, TextAlignmentOptions.Center, new Vector2(96f, 0f), new Vector2(36f, 28f));
            _redZoneCountText.characterSpacing = 0f;

            _terr2pContainer = CreateContainer("Terr2PContainer", crest.transform, Vector2.zero, Vector2.one);
            var terrBg = CreatePanel("TerritoryBarBg", _terr2pContainer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(146f, 10f), Vector2.zero, new Color(0.10f, 0.14f, 0.20f, 0.95f));
            terrBg.GetComponent<Image>().raycastTarget = false;
            var blueFillObj = CreatePanel("BlueTerrFill", terrBg.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.TeamBlue);
            _blueTerritoryFill = blueFillObj.GetComponent<Image>();
            _blueTerritoryFill.raycastTarget = false;
            _blueTerritoryFill.type = Image.Type.Filled;
            _blueTerritoryFill.fillMethod = Image.FillMethod.Horizontal;
            _blueTerritoryFill.fillOrigin = 0;

            var redFillObj = CreatePanel("RedTerrFill", terrBg.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.TeamRed);
            _redTerritoryFill = redFillObj.GetComponent<Image>();
            _redTerritoryFill.raycastTarget = false;
            _redTerritoryFill.type = Image.Type.Filled;
            _redTerritoryFill.fillMethod = Image.FillMethod.Horizontal;
            _redTerritoryFill.fillOrigin = 1;

            var centerTick = new GameObject("CenterTick");
            centerTick.transform.SetParent(terrBg.transform, false);
            centerTick.layer = gameObject.layer;
            var ctRect = centerTick.AddComponent<RectTransform>();
            ctRect.sizeDelta = new Vector2(2f, 14f);
            var ctImg = centerTick.AddComponent<Image>();
            ctImg.color = Palette.UiTextLight;
            ctImg.raycastTarget = false;

            _terrMultiContainer = CreateContainer("TerrMultiContainer", crest.transform, Vector2.zero, Vector2.one);
            _terrMultiSummaryText = CreateText(_terrMultiContainer.transform, "MultiTerritoryTxt", "B:1  R:1  G:1  P:1", 15, Palette.UiTextLight, TextAlignmentOptions.Center, Vector2.zero, new Vector2(360f, 28f));
            _terrMultiSummaryText.richText = true;
            _terrMultiSummaryText.characterSpacing = 0.2f;
            _terrMultiContainer.SetActive(false);

            var enemySub = CreateShadedPanel("EnemyArmyPill", crest.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(246f, 30f), new Vector2(0f, -33f), _glassSubPillSprite);
            enemySub.GetComponent<Image>().raycastTarget = false;
            _enemyArmyPillRect = enemySub.GetComponent<RectTransform>();
            _territoryText = CreateText(enemySub.transform, "TerritoryLabel", "Red Army: 2", 11, Palette.UiParchment, TextAlignmentOptions.Center, Vector2.zero, new Vector2(232f, 20f));
            _territoryText.richText = true;
            _territoryText.characterSpacing = 0.4f;
            _territoryLabelRect = _territoryText.GetComponent<RectTransform>();

            // 3. Top-Right Circular Shaded Glass Controls
            var speedGo = CreateShadedCircleButton("SpeedButton", _hudPanel.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-138f, -34f), 54f, out _speedBtnBg, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.ToggleSpeed();
            });
            _speedBtn = speedGo.GetComponent<Button>();
            _speedBtnLabel = CreateText(speedGo.transform, "Label", "1x", 14, Palette.UiTextLight, TextAlignmentOptions.Center, Vector2.zero, new Vector2(36f, 28f));
            _speedBtnLabel.characterSpacing = 0f;

            var pauseGo = CreateShadedCircleButton("PauseButton", _hudPanel.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-86f, -34f), 54f, out _, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.TogglePause();
            });
            var pauseIconGo = new GameObject("Icon");
            pauseIconGo.transform.SetParent(pauseGo.transform, false);
            pauseIconGo.layer = gameObject.layer;
            var piRect = pauseIconGo.AddComponent<RectTransform>();
            piRect.sizeDelta = new Vector2(17f, 17f);
            _pauseBtnIcon = pauseIconGo.AddComponent<Image>();
            _pauseBtnIcon.sprite = ToyIconGenerator.CreatePauseIcon();
            _pauseBtnIcon.color = Palette.UiTextLight;
            _pauseBtnIcon.raycastTarget = false;
            _pauseBtnLabel = CreateText(pauseGo.transform, "Label", "MENU", 9, Palette.UiTextLight, TextAlignmentOptions.Center, Vector2.zero, new Vector2(38f, 20f));
            _pauseBtnLabel.characterSpacing = 0.2f;
            _pauseBtnLabel.gameObject.SetActive(false);

            if (!IsWebGlRuntime())
            {
                var fsGo = CreateShadedCircleButton("FullscreenButton", _hudPanel.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -34f), 54f, out _, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    Screen.fullScreen = !Screen.fullScreen;
                });
                CreateHudMiniIcon(fsGo.transform, "Icon", ToyIconGenerator.CreateFullscreenIcon(), Vector2.zero, 21f);
            }

            // Contextual Placement Banner (floats cleanly above build tabs)
            _placementBannerObj = CreateShadedPanel("PlacementBanner", _hudPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(580f, 44f), new Vector2(0f, 170f), _glassPillSprite);
            _placementBannerObj.GetComponent<Image>().raycastTarget = false;
            _placementBannerText = CreateText(_placementBannerObj.transform, "BannerTxt", "", 13, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(540f, 26f));
            _placementBannerText.characterSpacing = 0.5f;
            _placementBannerObj.SetActive(false);

            // Subtle non-blocking connection interruption notice
            _netStallBannerObj = CreateShadedPanel("NetStallBanner", _hudPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(470f, 42f), new Vector2(0f, -88f), _glassDemolishNormalSprite);
            _netStallBannerObj.GetComponent<Image>().raycastTarget = false;
            _netStallBannerText = CreateText(_netStallBannerObj.transform, "NetStallTxt", "Connection interrupted - waiting for server...", 12, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(440f, 24f));
            _netStallBannerText.characterSpacing = 0.4f;
            _netStallBannerObj.SetActive(false);

            // 4. Compact Bottom-Center 2-Tab Build Drawer
            var econTab = CreateShadedPanel("Tab_Economy", _hudPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(138f, 38f), new Vector2(-82f, 118f), _glassTabActiveSprite);
            _buildDockTabEconObj = econTab;
            _econTabBg = econTab.GetComponent<Image>();
            _econTabLabel = CreateText(econTab.transform, "Label", "ECONOMY", 11, Palette.UiTextDark, TextAlignmentOptions.Center, Vector2.zero, new Vector2(118f, 22f));
            _econTabLabel.characterSpacing = 0.8f;
            econTab.AddComponent<Button>().onClick.AddListener(() =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SelectBuildTab(0);
            });

            var milTab = CreateShadedPanel("Tab_Military", _hudPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(202f, 38f), new Vector2(88f, 118f), _glassTabInactiveSprite);
            _buildDockTabMilObj = milTab;
            _milTabBg = milTab.GetComponent<Image>();
            _milTabLabel = CreateText(milTab.transform, "Label", "MILITARY & DEFENSE", 11, Palette.UiGlassTextMuted, TextAlignmentOptions.Center, Vector2.zero, new Vector2(180f, 22f));
            _milTabLabel.characterSpacing = 0.8f;
            milTab.AddComponent<Button>().onClick.AddListener(() =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SelectBuildTab(1);
            });

            _buildDockObj = CreateShadedPanel("BuildDock", _hudPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(600f, 106f), new Vector2(0f, 56f), _glassPanelSprite);

            _spectatorBannerObj = CreateShadedPanel("SpectatorBanner", _hudPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(560f, 52f), new Vector2(0f, 44f), _glassPanelSprite);
            _spectatorBannerObj.GetComponent<Image>().raycastTarget = false;
            _spectatorBannerText = CreateText(_spectatorBannerObj.transform, "SpectatorTxt", "YOUR TOWN HALL HAS FALLEN — WATCHING THE BATTLE (ESC TO LEAVE)", 13, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(528f, 30f));
            _spectatorBannerText.characterSpacing = 0.5f;
            _spectatorBannerObj.SetActive(false);

            var econRow = CreateContainer("EconomyTabRow", _buildDockObj.transform, Vector2.zero, Vector2.one);
            _econTabRowRect = econRow.GetComponent<RectTransform>();
            _econTabGroup = econRow.AddComponent<CanvasGroup>();

            var milRow = CreateContainer("MilitaryTabRow", _buildDockObj.transform, Vector2.zero, Vector2.one);
            _milTabRowRect = milRow.GetComponent<RectTransform>();
            _milTabGroup = milRow.AddComponent<CanvasGroup>();

            Sprite woodMini = ToyIconGenerator.CreateResourceIcon(ResourceType.Wood);
            Sprite stoneMini = ToyIconGenerator.CreateResourceIcon(ResourceType.Stone);

            int econSlot = 0;
            int milSlot = 0;
            for (int i = 0; i < GameConfig.BuildableOrder.Length; i++)
            {
                BuildingType bType = GameConfig.BuildableOrder[i];
                BuildingSpec spec = GameConfig.GetSpec(bType);
                bool isMil = IsMilitaryBuilding(bType);
                if (isMil)
                {
                    float x = -182f + milSlot * 86f;
                    milSlot++;
                    CreateGlassBuildingCard(milRow.transform, bType, spec, x, woodMini, stoneMini);
                }
                else
                {
                    float x = -224f + econSlot * 86f;
                    econSlot++;
                    CreateGlassBuildingCard(econRow.transform, bType, spec, x, woodMini, stoneMini);
                }
            }

            var dockDiv = new GameObject("DockDivider");
            dockDiv.transform.SetParent(_buildDockObj.transform, false);
            dockDiv.layer = gameObject.layer;
            var ddRect = dockDiv.AddComponent<RectTransform>();
            ddRect.anchoredPosition = new Vector2(170f, 0f);
            ddRect.sizeDelta = new Vector2(1.5f, 58f);
            var ddImg = dockDiv.AddComponent<Image>();
            ddImg.color = Palette.UiGlassBorderMuted;
            ddImg.raycastTarget = false;

            CreateRemoveCard(_buildDockObj.transform, 226f);
            SelectBuildTab(0);

            // Floating Card Hover Popover + Speech-Bubble Caret (anchors cleanly above tabs over hovered tile)
            _cardHoverObj = CreateShadedPanel("CardHoverTooltip", _hudPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(328f, 92f), new Vector2(0f, 198f), _glassPanelSprite);
            _cardHoverObj.GetComponent<Image>().raycastTarget = false;
            _cardHoverRect = _cardHoverObj.GetComponent<RectTransform>();
            _cardHoverTitle = CreateText(_cardHoverObj.transform, "CardHoverTitle", "", 13, Palette.AccentGold, TextAlignmentOptions.Left, new Vector2(0f, 21f), new Vector2(290f, 22f));
            _cardHoverTitle.characterSpacing = 0.8f;
            _cardHoverCost = CreateText(_cardHoverObj.transform, "CardHoverCost", "", 11, Palette.UiTextLight, TextAlignmentOptions.Left, new Vector2(0f, 0f), new Vector2(290f, 20f));
            _cardHoverCost.characterSpacing = 0.3f;
            _cardHoverDesc = CreateText(_cardHoverObj.transform, "CardHoverDesc", "", 11, Palette.UiGlassTextMuted, TextAlignmentOptions.Left, new Vector2(0f, -20f), new Vector2(290f, 20f));
            _cardHoverDesc.characterSpacing = 0.2f;

            var caretGo = new GameObject("Caret");
            caretGo.transform.SetParent(_cardHoverObj.transform, false);
            caretGo.layer = gameObject.layer;
            _cardHoverCaretRect = caretGo.AddComponent<RectTransform>();
            _cardHoverCaretRect.anchoredPosition = new Vector2(0f, -49f);
            _cardHoverCaretRect.sizeDelta = new Vector2(22f, 13f);
            var caretImg = caretGo.AddComponent<Image>();
            caretImg.sprite = _tooltipCaretSprite;
            caretImg.raycastTarget = false;
            _cardHoverObj.SetActive(false);

            // Sleek Right-Side Event Toast Feed
            var toastObj = CreateShadedPanel("EventToast", _hudPanel.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(368f, 54f), new Vector2(-198f, -88f), _glassPillSprite);
            toastObj.GetComponent<Image>().raycastTarget = false;
            _toastBgImg = toastObj.GetComponent<Image>();
            _toastGroup = toastObj.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;
            _toastGroup.interactable = false;
            _toastText = CreateText(toastObj.transform, "ToastTxt", "", 12, Palette.UiTextLight, TextAlignmentOptions.Center, Vector2.zero, new Vector2(334f, 34f));
            _toastText.characterSpacing = 0.4f;

            // Cursor-following World Hover Inspector Tooltip
            _hoverTooltipObj = CreateShadedPanel("WorldHoverTooltip", _hudPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(384f, 78f), Vector2.zero, _glassPanelSprite);
            _hoverTooltipObj.GetComponent<Image>().raycastTarget = false;
            _hoverBgImg = _hoverTooltipObj.GetComponent<Image>();
            _hoverTooltipRect = _hoverTooltipObj.GetComponent<RectTransform>();
            _hoverTitleText = CreateText(_hoverTooltipObj.transform, "HoverTitle", "", 13, Palette.AccentGold, TextAlignmentOptions.Left, new Vector2(0f, 16f), new Vector2(346f, 22f));
            _hoverTitleText.characterSpacing = 0.6f;
            _hoverDetailText = CreateText(_hoverTooltipObj.transform, "HoverDetail", "", 11, Palette.UiTextLight, TextAlignmentOptions.Left, new Vector2(0f, -12f), new Vector2(346f, 34f));
            _hoverDetailText.characterSpacing = 0.3f;
            _hoverDetailText.enableAutoSizing = true;
            _hoverDetailText.fontSizeMin = 9.5f;
            _hoverDetailText.fontSizeMax = 11f;
            _hoverTooltipObj.SetActive(false);
        }

        private static bool IsMilitaryBuilding(BuildingType bType) =>
            bType == BuildingType.Barracks
            || bType == BuildingType.DefenseTower
            || bType == BuildingType.PathfinderLodge
            || bType == BuildingType.MilitiaGarrison;

        private void SelectBuildTab(int tabIndex)
        {
            _activeBuildTab = tabIndex == 1 ? 1 : 0;
            bool econ = _activeBuildTab == 0;

            if (_econTabGroup != null)
            {
                _econTabGroup.alpha = econ ? 1f : 0f;
                _econTabGroup.interactable = econ;
                _econTabGroup.blocksRaycasts = econ;
            }
            if (_econTabRowRect != null) _econTabRowRect.localScale = econ ? Vector3.one : Vector3.zero;

            if (_milTabGroup != null)
            {
                _milTabGroup.alpha = econ ? 0f : 1f;
                _milTabGroup.interactable = !econ;
                _milTabGroup.blocksRaycasts = !econ;
            }
            if (_milTabRowRect != null) _milTabRowRect.localScale = econ ? Vector3.zero : Vector3.one;

            if (_econTabBg != null) _econTabBg.sprite = econ ? _glassTabActiveSprite : _glassTabInactiveSprite;
            if (_econTabLabel != null) _econTabLabel.color = econ ? Palette.UiTextDark : Palette.UiGlassTextMuted;

            if (_milTabBg != null) _milTabBg.sprite = econ ? _glassTabInactiveSprite : _glassTabActiveSprite;
            if (_milTabLabel != null) _milTabLabel.color = econ ? Palette.UiGlassTextMuted : Palette.UiTextDark;

            _hoveredCardKey = null;
            _lastHoverCardStateKey = null;
        }

        private void CreateHudMiniIcon(Transform parent, string name, Sprite icon, Vector2 pos, float size)
        {
            var iconObj = new GameObject(name);
            iconObj.transform.SetParent(parent, false);
            iconObj.layer = gameObject.layer;
            var r = iconObj.AddComponent<RectTransform>();
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(size, size);
            var img = iconObj.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.color = Palette.PureWhitePreserve;
            img.raycastTarget = false;
        }

        private void CreateGlassResourceChip(
            Transform parent,
            string name,
            Sprite icon,
            float xPos,
            Color barColor,
            out TextMeshProUGUI valueText,
            out Image fillBar)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.layer = gameObject.layer;
            var hRect = holder.AddComponent<RectTransform>();
            hRect.anchoredPosition = new Vector2(xPos, 0f);
            hRect.sizeDelta = new Vector2(78f, 38f);

            CreateHudMiniIcon(holder.transform, "Icon", icon, new Vector2(-24f, 3f), 25f);

            valueText = CreateText(holder.transform, "Val", "0/25", 13, Palette.UiTextLight, TextAlignmentOptions.Left, new Vector2(15f, 4f), new Vector2(48f, 22f));
            valueText.characterSpacing = 0f;

            var track = new GameObject("FillTrack");
            track.transform.SetParent(holder.transform, false);
            track.layer = gameObject.layer;
            var tRect = track.AddComponent<RectTransform>();
            tRect.anchoredPosition = new Vector2(1f, -13f);
            tRect.sizeDelta = new Vector2(62f, 3.5f);
            var tImg = track.AddComponent<Image>();
            tImg.sprite = _panelSprite;
            tImg.type = Image.Type.Sliced;
            tImg.color = new Color(0.20f, 0.25f, 0.34f, 0.92f);
            tImg.raycastTarget = false;

            var fill = new GameObject("Fill");
            fill.transform.SetParent(track.transform, false);
            fill.layer = gameObject.layer;
            var fRect = fill.AddComponent<RectTransform>();
            fRect.anchorMin = Vector2.zero;
            fRect.anchorMax = Vector2.one;
            fRect.sizeDelta = Vector2.zero;
            fillBar = fill.AddComponent<Image>();
            fillBar.sprite = _panelSprite;
            fillBar.type = Image.Type.Filled;
            fillBar.fillMethod = Image.FillMethod.Horizontal;
            fillBar.fillOrigin = 0;
            fillBar.color = barColor;
            fillBar.raycastTarget = false;
        }

        private void CreateGlassBuildingCard(Transform parent, BuildingType bType, BuildingSpec spec, float xOffset, Sprite woodMini, Sprite stoneMini)
        {
            var cardObj = CreateShadedPanel($"Card_{bType}", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(88f, 84f), new Vector2(xOffset, 0f), _glassTileNormalSprite);
            Image bg = cardObj.GetComponent<Image>();
            _cardBackgrounds[bType] = bg;
            _cardXOffsets[bType] = xOffset;

            var btn = cardObj.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                if (_placement != null)
                {
                    if (_placement.SelectedType == bType) _placement.SelectBuilding(null);
                    else _placement.SelectBuilding(bType);
                }
            });

            string key = $"b:{bType}";
            var hover = cardObj.AddComponent<HudCardHoverTrigger>();
            hover.OnEnter = () => _hoveredCardKey = key;
            hover.OnExit = () => { if (_hoveredCardKey == key) _hoveredCardKey = null; };

            var hkPill = CreateShadedPanel("Hotkey", cardObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24f, 22f), new Vector2(-24f, 24f), _glassSubPillSprite);
            hkPill.GetComponent<Image>().raycastTarget = false;
            var hkTxt = CreateText(hkPill.transform, "Txt", spec.Hotkey.ToString(), 10, Palette.UiTextLight, TextAlignmentOptions.Center, Vector2.zero, new Vector2(16f, 16f));
            hkTxt.characterSpacing = 0f;

            var capTmp = CreateText(cardObj.transform, "Cap", "0/1", 10, Palette.UiGlassTextMuted, TextAlignmentOptions.Right, new Vector2(16f, 24f), new Vector2(32f, 16f));
            capTmp.characterSpacing = 0f;
            _cardCapLabels[bType] = capTmp;
            int cardIdx = (int)bType;
            if (cardIdx >= 0 && cardIdx < _lastCardBuiltCount.Length)
            {
                _lastCardBuiltCount[cardIdx] = 0;
                _lastCardCap[cardIdx] = 1;
                _lastCardWoodOk[cardIdx] = true;
                _lastCardStoneOk[cardIdx] = true;
            }

            CreateHudMiniIcon(cardObj.transform, "Icon", ToyIconGenerator.CreateBuildingIcon(bType), new Vector2(0f, 3f), 42f);

            if (spec.StoneCost > 0)
            {
                CreateHudMiniIcon(cardObj.transform, "WoodIcon", woodMini, new Vector2(-24f, -25f), 12f);
                var wTmp = CreateText(cardObj.transform, "WoodCost", spec.WoodCost.ToString(), 11, Palette.UiTextLight, TextAlignmentOptions.Left, new Vector2(-9f, -25f), new Vector2(16f, 16f));
                wTmp.characterSpacing = 0f;
                _cardWoodLabels[bType] = wTmp;

                CreateHudMiniIcon(cardObj.transform, "StoneIcon", stoneMini, new Vector2(9f, -25f), 12f);
                var sTmp = CreateText(cardObj.transform, "StoneCost", spec.StoneCost.ToString(), 11, Palette.UiTextLight, TextAlignmentOptions.Left, new Vector2(24f, -25f), new Vector2(16f, 16f));
                sTmp.characterSpacing = 0f;
                _cardStoneLabels[bType] = sTmp;
            }
            else
            {
                CreateHudMiniIcon(cardObj.transform, "WoodIcon", woodMini, new Vector2(-9f, -25f), 13f);
                var wTmp = CreateText(cardObj.transform, "WoodCost", spec.WoodCost.ToString(), 11, Palette.UiTextLight, TextAlignmentOptions.Left, new Vector2(8f, -25f), new Vector2(18f, 16f));
                wTmp.characterSpacing = 0f;
                _cardWoodLabels[bType] = wTmp;
            }
        }

        private void CreateRemoveCard(Transform parent, float xOffset)
        {
            var cardObj = CreateShadedPanel("Card_Remove", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(88f, 84f), new Vector2(xOffset, 0f), _glassDemolishNormalSprite);
            _removeCardBg = cardObj.GetComponent<Image>();

            var btn = cardObj.AddComponent<Button>();
            btn.targetGraphic = _removeCardBg;
            btn.onClick.AddListener(() =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                _placement?.ToggleDemolishMode();
            });

            var hover = cardObj.AddComponent<HudCardHoverTrigger>();
            hover.OnEnter = () => _hoveredCardKey = "remove";
            hover.OnExit = () => { if (_hoveredCardKey == "remove") _hoveredCardKey = null; };

            var hkPill = CreateShadedPanel("Hotkey", cardObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24f, 22f), new Vector2(-24f, 24f), _glassDemolishNormalSprite);
            hkPill.GetComponent<Image>().raycastTarget = false;
            _removeTitleText = CreateText(hkPill.transform, "Title", "X", 10, Palette.TeamRedLight, TextAlignmentOptions.Center, Vector2.zero, new Vector2(16f, 16f));
            _removeTitleText.characterSpacing = 0f;

            CreateHudMiniIcon(cardObj.transform, "Icon", ToyIconGenerator.CreateDemolishAxeIcon(), new Vector2(0f, -3f), 40f);
        }

        private void BuildHowToPlayOverlay()
        {
            _howToPlayPanel = CreatePanel("HowToPlayOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.09f, 0.76f));
            var card = CreateShadedPanel("HowToPlayCard", _howToPlayPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(676f, 486f), Vector2.zero, _glassPanelSprite);

            var htpTitle = CreateText(card.transform, "HtpTitle", "HOW TO PLAY", 26, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 198f), new Vector2(580f, 42f));
            htpTitle.characterSpacing = 1.6f;

            var bodyBox = CreateShadedPanel("HtpBodyBox", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(608f, 312f), new Vector2(0f, 8f), _glassSubPillSprite);

            string rules =
                "GOAL: Expand your village with Watchtowers and capture every rival Town Hall!\n\n" +
                "ISLANDS & MODES (2–4 PLAYERS):\n" +
                "• Twin Shores (1v1 Duel) · Three Rivers (3-Player Free-for-All) · Crossroads Isle (4 Players)\n" +
                "• 2v2 Teams: Blue & Gold vs Red & Purple (shared vision and victory)\n\n" +
                "SETTLEMENT & ARMY:\n" +
                "• [1] Woodcutter's Hut · [2] Stone Quarry · [3] Hunter's Lodge · [4] Farm · [5] Fisherman's Hut\n" +
                "• [6] Barracks (army limit grows with villagers) · [7] Watchtower (click yours to rally Soldiers)\n" +
                "• [8] Pathfinder's Lodge (explores mist & forages) · [9] Militia Bellhouse (defends your borders)\n" +
                "• River bridges open at 10:00 (5:00 at 2x speed) · [X] Demolish refunds 50% Wood & 100% Stone\n" +
                "• CONTROLS: WASD/Arrows pan · Scroll zoom · Right-click cancel";

            var bodyTmp = CreateText(bodyBox.transform, "HtpBodyTxt", rules, 13, Palette.UiTextLight, TextAlignmentOptions.TopLeft, Vector2.zero, new Vector2(564f, 276f));
            bodyTmp.characterSpacing = 0.4f;

            CreateGlassButton(card.transform, "HtpCloseBtn", "CLOSE", new Vector2(0.5f, 0.5f), new Vector2(212f, 50f), _glassHeroGoldSprite, Palette.UiTextDark, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                _howToPlayPanel.SetActive(false);
            }).GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -188f);

            _howToPlayPanel.SetActive(false);
        }

        private void BuildDesktopPromoOverlay()
        {
            _desktopPromoPanel = CreatePanel("DesktopPromoOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.09f, 0.76f));
            var card = CreateShadedPanel("DesktopPromoCard", _desktopPromoPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(576f, 316f), Vector2.zero, _glassPanelSprite);

            var promoTitle = CreateText(card.transform, "PromoTitle", "ONLINE 2-4P MULTIPLAYER ON DESKTOP", 21, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 100f), new Vector2(520f, 38f));
            promoTitle.characterSpacing = 1.2f;
            var promoBody = CreateText(card.transform, "PromoBody", "The browser version plays Solo vs AI (1v1 Duel, 3-Player Free-for-All, 2v2 Teams, 4-Player Free-for-All) and shows the live Ranked Leaderboard.\n\nDownload the free Windows or macOS build below on itch.io to play Ranked 1v1, Public 2–4P Matchmaking, and Private Rooms with friends!", 14, Palette.UiTextLight, TextAlignmentOptions.Center, new Vector2(0f, -4f), new Vector2(500f, 128f));
            promoBody.characterSpacing = 0.4f;

            CreateGlassButton(card.transform, "PromoCloseBtn", "CLOSE", new Vector2(0.5f, 0.5f), new Vector2(188f, 46f), _glassTileNormalSprite, Palette.UiTextLight, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                _desktopPromoPanel.SetActive(false);
            }).GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -104f);

            _desktopPromoPanel.SetActive(false);
        }

        private void BuildPauseOverlay()
        {
            _pausePanel = CreatePanel("PauseOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.09f, 0.72f));
            var card = CreateShadedPanel("PauseCard", _pausePanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(456f, 476f), new Vector2(0f, 22f), _glassPanelSprite);

            _pauseHeadingText = CreateText(card.transform, "PauseHeading", "GAME PAUSED", 26, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 194f), new Vector2(390f, 42f));
            _pauseHeadingText.characterSpacing = 1.8f;

            CreateSliderRow(
                card.transform,
                "MUSIC VOLUME",
                140f,
                ToyAudioManager.Instance != null ? ToyAudioManager.Instance.MusicVolume : 0.65f,
                val =>
                {
                    if (ToyAudioManager.Instance != null)
                    {
                        ToyAudioManager.Instance.SetVolumes(val, ToyAudioManager.Instance.SfxVolume);
                        GameManager.Instance?.SaveVolumes(val, ToyAudioManager.Instance.SfxVolume);
                    }
                    RefreshAllSettingsUI();
                },
                out _pauseMusicSlider,
                out _pauseMusicValText);

            CreateSliderRow(
                card.transform,
                "SFX VOLUME",
                92f,
                ToyAudioManager.Instance != null ? ToyAudioManager.Instance.SfxVolume : 0.85f,
                val =>
                {
                    if (ToyAudioManager.Instance != null)
                    {
                        ToyAudioManager.Instance.SetVolumes(ToyAudioManager.Instance.MusicVolume, val);
                        GameManager.Instance?.SaveVolumes(ToyAudioManager.Instance.MusicVolume, val);
                    }
                    RefreshAllSettingsUI();
                },
                out _pauseSfxSlider,
                out _pauseSfxValText);

            if (!IsWebGlRuntime())
            {
                _fpsCapBtnLabel = CreateCycleRow(card.transform, "FPS CAP", 44f, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    GameManager.Instance?.CycleFramePacingMode();
                    RefreshAllSettingsUI();
                });

                _qualityBtnLabel = CreateCycleRow(card.transform, "QUALITY", -2f, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    GameManager.Instance?.CycleQualityPreset();
                    RefreshAllSettingsUI();
                });
            }

            RefreshAllSettingsUI();

            _resumeBtnObj = CreateGlassButton(card.transform, "ResumeBtn", "RESUME", new Vector2(0.5f, 0.5f), new Vector2(272f, 46f), _glassHeroGoldSprite, Palette.UiTextDark, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.TogglePause();
            });
            _resumeBtnObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -58f);
            _resumeBtnLabel = _resumeBtnObj.GetComponentInChildren<TextMeshProUGUI>();

            var htpPauseBtn = CreateGlassButton(card.transform, "HowToPlayPauseBtn", "HOW TO PLAY", new Vector2(0.5f, 0.5f), new Vector2(272f, 42f), _glassTileNormalSprite, Palette.UiTextLight, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                if (_howToPlayPanel != null) _howToPlayPanel.SetActive(true);
            });
            htpPauseBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -106f);

            _restartBtnObj = CreateGlassButton(card.transform, "RestartBtn", "RESTART MATCH", new Vector2(0.5f, 0.5f), new Vector2(272f, 42f), _glassTileNormalSprite, Palette.AccentGold, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.RestartMatch();
            });
            _restartBtnObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -152f);

            var titleBtn = CreateGlassButton(card.transform, "TitleBtn", "MAIN MENU", new Vector2(0.5f, 0.5f), new Vector2(272f, 42f), _glassDemolishNormalSprite, Palette.UiTextLight, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.ReturnToTitle();
            });
            titleBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -198f);
            _titleBtnLabel = titleBtn.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void RefreshPauseSettingsLabels()
        {
            RefreshAllSettingsUI();
        }

        private void RefreshAllSettingsUI()
        {
            var ds = GameManager.Instance != null ? GameManager.Instance.DisplaySettings : null;
            string fpsLabel = DisplaySettingsService.FormatFramePacingLabel(
                ds != null ? ds.CurrentFramePacingMode : FramePacingMode.VSync);
            string qualLabel = (ds != null ? ds.CurrentQualityPreset : "Medium").ToUpperInvariant();

            if (_fpsCapBtnLabel != null) _fpsCapBtnLabel.text = fpsLabel;
            if (_qualityBtnLabel != null) _qualityBtnLabel.text = qualLabel;
            if (_titleFpsCapBtnLabel != null) _titleFpsCapBtnLabel.text = fpsLabel;
            if (_titleQualityBtnLabel != null) _titleQualityBtnLabel.text = qualLabel;
            if (_titleFullscreenBtnLabel != null)
            {
                _titleFullscreenBtnLabel.text = Screen.fullScreen ? "FULLSCREEN" : "WINDOWED";
            }

            float musicVol = ToyAudioManager.Instance != null ? ToyAudioManager.Instance.MusicVolume : 0.65f;
            float sfxVol = ToyAudioManager.Instance != null ? ToyAudioManager.Instance.SfxVolume : 0.85f;
            if (_titleMusicSlider != null && Mathf.Abs(_titleMusicSlider.value - musicVol) > 0.005f)
                _titleMusicSlider.SetValueWithoutNotify(musicVol);
            if (_pauseMusicSlider != null && Mathf.Abs(_pauseMusicSlider.value - musicVol) > 0.005f)
                _pauseMusicSlider.SetValueWithoutNotify(musicVol);
            if (_titleSfxSlider != null && Mathf.Abs(_titleSfxSlider.value - sfxVol) > 0.005f)
                _titleSfxSlider.SetValueWithoutNotify(sfxVol);
            if (_pauseSfxSlider != null && Mathf.Abs(_pauseSfxSlider.value - sfxVol) > 0.005f)
                _pauseSfxSlider.SetValueWithoutNotify(sfxVol);

            if (_titleMusicValText != null) _titleMusicValText.text = $"{Mathf.RoundToInt(musicVol * 100f)}%";
            if (_pauseMusicValText != null) _pauseMusicValText.text = $"{Mathf.RoundToInt(musicVol * 100f)}%";
            if (_titleSfxValText != null) _titleSfxValText.text = $"{Mathf.RoundToInt(sfxVol * 100f)}%";
            if (_pauseSfxValText != null) _pauseSfxValText.text = $"{Mathf.RoundToInt(sfxVol * 100f)}%";

            var platform = GameManager.Instance != null ? GameManager.Instance.Platform : null;
            if (platform != null)
            {
                var s = platform.LoadSettings();
                if (_settingsNameInput != null && !_settingsNameInput.isFocused)
                {
                    _settingsNameInput.text = !string.IsNullOrWhiteSpace(s.DisplayName) ? s.DisplayName : "Settler";
                }
                if (_settingsServerUrlInput != null && !_settingsServerUrlInput.isFocused)
                {
                    _settingsServerUrlInput.text = MatchmakingClient.ResolveConfiguredServerUrl();
                }
            }
        }

        private TextMeshProUGUI CreateCycleRow(
            Transform parent,
            string label,
            float yPos,
            UnityEngine.Events.UnityAction onClick,
            float labelX = -105f,
            float btnX = 85f,
            float btnWidth = 188f)
        {
            var lbl = CreateText(parent, $"{label}_Lbl", label, 13, Palette.UiGlassTextMuted, TextAlignmentOptions.Left, new Vector2(labelX, yPos), new Vector2(180f, 30f));
            lbl.characterSpacing = 0.8f;
            var btn = CreateGlassButton(parent, $"{label}_Btn", "--", new Vector2(0.5f, 0.5f), new Vector2(btnWidth, 38f), _glassTileNormalSprite, Palette.UiTextLight, 13, onClick);
            btn.GetComponent<RectTransform>().anchoredPosition = new Vector2(btnX, yPos);
            return btn.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void BuildEndOverlay()
        {
            _endPanel = CreatePanel("EndOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.09f, 0.76f));
            var card = CreateShadedPanel("EndCard", _endPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(540f, 356f), Vector2.zero, _glassPanelSprite);
            _endCardRect = card.GetComponent<RectTransform>();

            _endHeading = CreateText(card.transform, "EndHeading", "VICTORY!", 40, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 106f), new Vector2(460f, 64f));
            _endSummary = CreateText(card.transform, "EndSummary", "", 16, Palette.UiTextLight, TextAlignmentOptions.Center, new Vector2(0f, 8f), new Vector2(468f, 128f));
            _endSummary.characterSpacing = 0.4f;

            _againBtnObj = CreateGlassButton(card.transform, "AgainBtn", "PLAY AGAIN", new Vector2(0.5f, 0.5f), new Vector2(216f, 54f), _glassHeroGoldSprite, Palette.UiTextDark, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.RestartMatch();
            });
            _againBtnObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(-115f, -105f);

            var menuBtn = CreateGlassButton(card.transform, "MenuBtn", "MAIN MENU", new Vector2(0.5f, 0.5f), new Vector2(216f, 54f), _glassTileNormalSprite, Palette.UiTextLight, 16, () =>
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
            rect.sizeDelta = new Vector2(240f, 22f);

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
            bool isRanked = GameManager.Instance != null && GameManager.Instance.IsRankedMatch;
            string serverVer = MatchmakingClient.Instance != null ? (MatchmakingClient.Instance.RemoteServerVersion ?? "") : "";
            if (!force && _versionBadgeInitialized && mode == _lastVersionMatchMode && isRanked == _lastVersionIsRanked &&
                string.Equals(serverVer, _lastVersionServerStr, System.StringComparison.Ordinal))
            {
                return;
            }

            _lastVersionMatchMode = mode;
            _lastVersionIsRanked = isRanked;
            _lastVersionServerStr = serverVer;
            _versionBadgeInitialized = true;
            _versionBadgeText.text = MatchmakingRatingUtility.FormatVersionBadge(Application.version, serverVer, mode, isRanked);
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
            if (_againBtnObj != null)
            {
                bool isPvP = GameManager.Instance != null && GameManager.Instance.IsOnlinePvP;
                _againBtnObj.SetActive(!isPvP);
            }
            RankedResultSummary? ranked = PvPSessionManager.Instance != null ? PvPSessionManager.Instance.LastRankedResult : null;
            BuildEndPanelSummaryText(ranked);
            if (_endCardRect != null)
            {
                StartCoroutine(Ease.Tween(0.35f, t =>
                {
                    if (_endCardRect != null) _endCardRect.localScale = Vector3.one * t;
                }, Ease.OutBack, true));
            }
        }

        public void RefreshEndPanelWithRankedResult(RankedResultSummary summary)
        {
            if (_endSummary == null) return;
            BuildEndPanelSummaryText(summary);
        }

        private void BuildEndPanelSummaryText(RankedResultSummary? summary)
        {
            if (_endSummary == null || _director == null) return;
            float mins = GameManager.Instance != null ? GameManager.Instance.MatchElapsedSeconds / 60f : 0f;
            MatchConfig cfg = GameManager.Instance != null ? GameManager.Instance.CurrentMatchConfig : null;
            string formatLine = string.Empty;
            if (cfg != null && cfg.PlayerCount >= 3)
            {
                if (cfg.Format == MatchFormat.Teams2v2)
                {
                    int teamId = cfg.GetTeamId(LocalFaction);
                    int teamZones = _director.Territory.GetTeamOwnedZoneCount(teamId);
                    int totalZones = Mathf.Max(1, _director.Territory.TotalZoneCount);
                    formatLine = $"2v2 Teams · Team Land: {teamZones}/{totalZones} zones\n";
                }
                else
                {
                    formatLine = $"{GetFriendlyFormatName(cfg.Format)}\n";
                }
            }
            string baseText =
                $"{formatLine}" +
                $"Land Controlled: {_director.Territory.GetOwnedPercent(LocalFaction):F0}%\n" +
                $"Buildings Built: {_director.PlayerBuildingsBuilt}   |   Battles Won: {_director.PlayerBattlesWon}\n" +
                $"Match Time: {mins:F1} min";

            if (summary.HasValue && summary.Value.IsRanked)
            {
                RankedResultSummary s = summary.Value;
                bool localBlue = LocalFaction == Faction.Blue;
                int before = localBlue ? s.BlueBefore : s.RedBefore;
                int after = localBlue ? s.BlueAfter : s.RedAfter;
                int delta = localBlue ? s.BlueDelta : s.RedDelta;
                string tier = MatchmakingRatingUtility.GetRankTier(after);
                string forfeitNote = string.Equals(s.Reason, "forfeit", System.StringComparison.OrdinalIgnoreCase) ? " · Forfeit" : "";
                _endSummary.text = $"{baseText}\nRanked Rating: {before} -> {after} ({MatchmakingRatingUtility.FormatDelta(delta)}) · {tier}{forfeitNote}";
            }
            else if (GameManager.Instance != null && GameManager.Instance.IsRankedMatch)
            {
                _endSummary.text = $"{baseText}\nRanked Rating: Settling result with server...";
            }
            else
            {
                _endSummary.text = baseText;
            }
        }

        public void ShowToast(string message, bool isAlert)
        {
            if (_toastText == null || _toastGroup == null) return;
            _toastText.text = message;
            _toastText.color = isAlert ? Palette.TeamRedLight : Palette.UiTextLight;
            if (_toastBgImg != null) _toastBgImg.sprite = isAlert ? _glassDemolishNormalSprite : _glassPillSprite;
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
                _lastMultiTerrSignature = -1;
            }

            bool spectating = GameManager.Instance != null && GameManager.Instance.IsLocalEliminatedSpectating;
            if (spectating != _lastSpectatingState)
            {
                _lastSpectatingState = spectating;
                if (_buildDockObj != null) _buildDockObj.SetActive(!spectating);
                if (_buildDockTabEconObj != null) _buildDockTabEconObj.SetActive(!spectating);
                if (_buildDockTabMilObj != null) _buildDockTabMilObj.SetActive(!spectating);
                if (spectating && _cardHoverObj != null) _cardHoverObj.SetActive(false);
                if (spectating && _placementBannerObj != null) _placementBannerObj.SetActive(false);
                if (_spectatorBannerObj != null) _spectatorBannerObj.SetActive(spectating);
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
                _woodText.text = $"{woodInt}<size=10><color=#9AA6B5>/{storageCap}</color></size>";
                _woodText.color = woodInt >= storageCap ? Palette.AccentGold : Palette.UiTextLight;
            }
            if (_woodFillBar != null)
            {
                _woodFillBar.fillAmount = Mathf.Clamp01(_dispWood / Mathf.Max(1f, storageCap));
                _woodFillBar.color = woodInt >= storageCap ? Palette.AccentGold : Palette.TimberLight;
            }

            int stoneInt = Mathf.RoundToInt(_dispStone);
            if (stoneInt != _lastStoneInt || capChanged)
            {
                _lastStoneInt = stoneInt;
                _stoneText.text = $"{stoneInt}<size=10><color=#9AA6B5>/{storageCap}</color></size>";
                _stoneText.color = stoneInt >= storageCap ? Palette.AccentGold : Palette.UiTextLight;
            }
            if (_stoneFillBar != null)
            {
                _stoneFillBar.fillAmount = Mathf.Clamp01(_dispStone / Mathf.Max(1f, storageCap));
                _stoneFillBar.color = stoneInt >= storageCap ? Palette.AccentGold : Palette.StoneLight;
            }

            int foodInt = Mathf.RoundToInt(_dispFood);
            if (foodInt != _lastFoodInt || capChanged)
            {
                _lastFoodInt = foodInt;
                _foodText.text = $"{foodInt}<size=10><color=#9AA6B5>/{storageCap}</color></size>";
                _foodText.color = foodInt >= storageCap ? Palette.AccentGold : Palette.UiTextLight;
            }

            int soldiers = _director.CountUnits(localFaction, UnitType.Soldier);
            bool armyFed = _director.IsFactionArmyFed(localFaction);
            if (_foodFillBar != null)
            {
                _foodFillBar.fillAmount = Mathf.Clamp01(_dispFood / Mathf.Max(1f, storageCap));
                _foodFillBar.color = (!armyFed && soldiers > 0) ? Palette.AlertCoral : (foodInt >= storageCap ? Palette.AccentGold : Palette.WheatGold);
            }
            if (_armyFedDot != null && armyFed != _lastArmyFed)
            {
                _lastArmyFed = armyFed;
                _armyFedDot.color = armyFed ? Palette.ValidMint : Palette.AlertCoral;
            }

            int totalPop = _director.CountUnits(localFaction);
            int maxSoldiers = _director.GetMaxSoldiers(localFaction);
            if (soldiers != _lastBlueSoldiers || maxSoldiers != _lastBlueMaxSoldiers)
            {
                _lastBlueSoldiers = soldiers;
                _lastBlueMaxSoldiers = maxSoldiers;
                _soldiersText.text = $"{soldiers}/{maxSoldiers}";
            }
            if (totalPop != _lastBlueFolk)
            {
                _lastBlueFolk = totalPop;
                _villagersText.text = totalPop.ToString();
            }

            MatchConfig matchCfg = GameManager.Instance != null ? GameManager.Instance.CurrentMatchConfig : null;
            int playerCount = matchCfg != null ? matchCfg.PlayerCount : 2;
            int bridgeRemSec = _director.AreBridgesOpen ? -1 : Mathf.CeilToInt(_director.BridgesOpenRemainingSeconds);
            if (playerCount <= 2)
            {
                if (_terr2pContainer != null && !_terr2pContainer.activeSelf)
                {
                    _terr2pContainer.SetActive(true);
                    if (_terrMultiContainer != null) _terrMultiContainer.SetActive(false);
                    if (_blueZoneCountText != null) _blueZoneCountText.gameObject.SetActive(true);
                    if (_redZoneCountText != null) _redZoneCountText.gameObject.SetActive(true);
                    if (_territoryCrestRect != null) _territoryCrestRect.sizeDelta = new Vector2(268f, 54f);
                    if (_enemyArmyPillRect != null) _enemyArmyPillRect.sizeDelta = new Vector2(246f, 30f);
                    if (_territoryLabelRect != null) _territoryLabelRect.sizeDelta = new Vector2(232f, 20f);
                }

                int blueZones = _director.Territory.BlueZoneCount;
                int redZones = _director.Territory.RedZoneCount;
                int enemySoldiers = _director.CountUnits(enemyFaction, UnitType.Soldier);
                if (blueZones != _lastBlueZones || redZones != _lastRedZones || enemySoldiers != _lastEnemySoldiers || bridgeRemSec != _lastBridgeRemSec)
                {
                    _lastBlueZones = blueZones;
                    _lastRedZones = redZones;
                    _lastEnemySoldiers = enemySoldiers;
                    _lastBridgeRemSec = bridgeRemSec;
                    int leftZ = localFaction == Faction.Red ? redZones : blueZones;
                    int rightZ = localFaction == Faction.Red ? blueZones : redZones;
                    float sum = Mathf.Max(1f, blueZones + redZones);
                    _blueTerritoryFill.fillAmount = blueZones / sum;
                    _redTerritoryFill.fillAmount = redZones / sum;
                    if (_blueZoneCountText != null) _blueZoneCountText.text = leftZ.ToString();
                    if (_redZoneCountText != null) _redZoneCountText.text = rightZ.ToString();
                    string enemyLabel = enemyFaction == Faction.Red ? "Red" : "Blue";
                    _territoryText.text = bridgeRemSec > 0
                        ? $"{enemyLabel} Army: {enemySoldiers} · Bridges {GameConfig.FormatCountdownMMSS(bridgeRemSec)}"
                        : $"{enemyLabel} Army: {enemySoldiers}";
                }
            }
            else
            {
                if (_terrMultiContainer != null && !_terrMultiContainer.activeSelf)
                {
                    if (_terr2pContainer != null) _terr2pContainer.SetActive(false);
                    _terrMultiContainer.SetActive(true);
                    if (_blueZoneCountText != null) _blueZoneCountText.gameObject.SetActive(false);
                    if (_redZoneCountText != null) _redZoneCountText.gameObject.SetActive(false);
                    if (_territoryCrestRect != null) _territoryCrestRect.sizeDelta = new Vector2(396f, 54f);
                    if (_enemyArmyPillRect != null) _enemyArmyPillRect.sizeDelta = new Vector2(372f, 30f);
                    if (_territoryLabelRect != null) _territoryLabelRect.sizeDelta = new Vector2(354f, 20f);
                    _lastMultiTerrSignature = -1;
                }

                int zB = _director.Territory.GetOwnedZoneCount(Faction.Blue);
                int zR = _director.Territory.GetOwnedZoneCount(Faction.Red);
                int zG = _director.Territory.GetOwnedZoneCount(Faction.Gold);
                int zP = playerCount >= 4 ? _director.Territory.GetOwnedZoneCount(Faction.Purple) : 0;
                int sB = _director.CountUnits(Faction.Blue, UnitType.Soldier);
                int sR = _director.CountUnits(Faction.Red, UnitType.Soldier);
                int sG = _director.CountUnits(Faction.Gold, UnitType.Soldier);
                int sP = playerCount >= 4 ? _director.CountUnits(Faction.Purple, UnitType.Soldier) : 0;
                int elimMask = (_director.IsFactionEliminated(Faction.Blue) ? 1 : 0)
                    | (_director.IsFactionEliminated(Faction.Red) ? 2 : 0)
                    | (_director.IsFactionEliminated(Faction.Gold) ? 4 : 0)
                    | (_director.IsFactionEliminated(Faction.Purple) ? 8 : 0);
                int sig = ((zB * 31 + zR) * 31 + zG) * 31 + zP;
                sig = ((sig * 17 + sB) * 17 + sR) * 17 + sG + sP * 97;
                sig = (sig * 19 + elimMask) * 37 + bridgeRemSec + (int)matchCfg.Format * 7;
                if (sig != _lastMultiTerrSignature)
                {
                    _lastMultiTerrSignature = sig;
                    string cB = FormatFactionZoneTag(Faction.Blue, "B", "#62A8FF", zB, _director.IsFactionEliminated(Faction.Blue));
                    string cR = FormatFactionZoneTag(Faction.Red, "R", "#FF7262", zR, _director.IsFactionEliminated(Faction.Red));
                    string cG = FormatFactionZoneTag(Faction.Gold, "G", "#F7CE46", zG, _director.IsFactionEliminated(Faction.Gold));
                    if (matchCfg.Format == MatchFormat.Teams2v2)
                    {
                        string cP = FormatFactionZoneTag(Faction.Purple, "P", "#C98BFF", zP, _director.IsFactionEliminated(Faction.Purple));
                        if (_terrMultiSummaryText != null)
                        {
                            _terrMultiSummaryText.text = $"{cB} + {cG}   vs   {cR} + {cP}";
                        }
                        int localTeam = matchCfg.GetTeamId(localFaction);
                        int alliedArmies = localTeam == 0 ? (sB + sG) : (sR + sP);
                        int enemyArmies = localTeam == 0 ? (sR + sP) : (sB + sG);
                        _territoryText.text = bridgeRemSec > 0
                            ? $"Allies: {alliedArmies} vs Foes: {enemyArmies} · Bridges {GameConfig.FormatCountdownMMSS(bridgeRemSec)}"
                            : $"Allies: {alliedArmies} vs Foes: {enemyArmies}";
                    }
                    else
                    {
                        string cP = playerCount >= 4 ? "  " + FormatFactionZoneTag(Faction.Purple, "P", "#C98BFF", zP, _director.IsFactionEliminated(Faction.Purple)) : string.Empty;
                        if (_terrMultiSummaryText != null)
                        {
                            _terrMultiSummaryText.text = $"{cB}  {cR}  {cG}{cP}";
                        }
                        int foeArmies = (localFaction != Faction.Blue ? sB : 0)
                            + (localFaction != Faction.Red ? sR : 0)
                            + (localFaction != Faction.Gold ? sG : 0)
                            + (playerCount >= 4 && localFaction != Faction.Purple ? sP : 0);
                        _territoryText.text = bridgeRemSec > 0
                            ? $"Foe Armies: {foeArmies} · Bridges {GameConfig.FormatCountdownMMSS(bridgeRemSec)}"
                            : $"Foe Armies: {foeArmies}";
                    }
                }
            }

            if (_speedBtnLabel != null && GameManager.Instance != null)
            {
                bool isPvP = GameManager.Instance.IsOnlinePvP;
                bool fast = !isPvP && GameManager.Instance.SpeedMultiplier > 1.5f;
                if (_speedBtn != null) _speedBtn.interactable = !isPvP;
                string speedStr = fast ? "2x" : "1x";
                if (speedStr != _lastSpeedStr)
                {
                    _lastSpeedStr = speedStr;
                    _speedBtnLabel.text = speedStr;
                    _speedBtnLabel.color = isPvP ? Palette.UiGlassTextMuted : (fast ? Palette.AccentGold : Palette.UiTextLight);
                    if (_speedBtnBg != null) _speedBtnBg.sprite = fast ? _glassCircleActiveSprite : _glassCircleNormalSprite;
                }
            }

            if (GameManager.Instance != null)
            {
                bool isRanked = GameManager.Instance.IsRankedMatch;
                if (_pauseBtnIcon != null && _pauseBtnIcon.gameObject.activeSelf == isRanked) _pauseBtnIcon.gameObject.SetActive(!isRanked);
                if (_pauseBtnLabel != null && _pauseBtnLabel.gameObject.activeSelf != isRanked) _pauseBtnLabel.gameObject.SetActive(isRanked);
            }

            if (_netStallBannerObj != null && GameManager.Instance != null)
            {
                var pvc = PvPNetworkController.Instance;
                bool showStall = GameManager.Instance.CurrentMatchMode == MatchMode.OnlinePvPClient
                    && GameManager.Instance.State == GameState.Playing
                    && pvc != null
                    && pvc.SecondsSinceLastServerSnapshot >= PvPConfig.ServerSnapshotStallWarningSeconds;
                if (showStall)
                {
                    int stallSec = Mathf.FloorToInt(pvc.SecondsSinceLastServerSnapshot);
                    if (!_netStallBannerObj.activeSelf)
                    {
                        _netStallBannerObj.SetActive(true);
                    }
                    if (stallSec != _lastStallSeconds)
                    {
                        _lastStallSeconds = stallSec;
                        _netStallBannerText.text = $"Connection interrupted ({stallSec}s) - waiting for server...";
                    }
                }
                else if (_netStallBannerObj.activeSelf)
                {
                    _netStallBannerObj.SetActive(false);
                    _lastStallSeconds = -1;
                }
            }

            // Auto-switch category tab when player presses hotkeys 1-9
            if (_placement != null)
            {
                if (_placement.SelectedType != _lastAutoTabSelectedType)
                {
                    _lastAutoTabSelectedType = _placement.SelectedType;
                    if (_placement.SelectedType.HasValue)
                    {
                        SelectBuildTab(IsMilitaryBuilding(_placement.SelectedType.Value) ? 1 : 0);
                    }
                }
            }

            // Highlight selected build card, hover state, affordability & building caps (zero per-frame allocations)
            BuildingType[] order = GameConfig.BuildableOrder;
            for (int i = 0; i < order.Length; i++)
            {
                BuildingType bType = order[i];
                BuildingSpec spec = GameConfig.GetSpec(bType);
                int builtCount = _director.CountBuildings(localFaction, bType);
                int cap = _director.GetBuildingCap(localFaction, bType);
                bool underCap = builtCount < cap;
                bool woodOk = econ.Wood >= spec.WoodCost;
                bool stoneOk = econ.Stone >= spec.StoneCost;
                bool afford = woodOk && stoneOk;

                int idx = (int)bType;
                if (_cardCapLabels.TryGetValue(bType, out TextMeshProUGUI capLbl) && capLbl != null)
                {
                    if (idx >= 0 && idx < _lastCardBuiltCount.Length
                        && (_lastCardBuiltCount[idx] != builtCount || _lastCardCap[idx] != cap))
                    {
                        _lastCardBuiltCount[idx] = builtCount;
                        _lastCardCap[idx] = cap;
                        capLbl.text = $"{builtCount}/{cap}";
                    }
                    capLbl.color = underCap ? Palette.UiGlassTextMuted : Palette.TeamRedLight;
                }

                if (idx >= 0 && idx < _lastCardWoodOk.Length)
                {
                    if (woodOk != _lastCardWoodOk[idx] && _cardWoodLabels.TryGetValue(bType, out TextMeshProUGUI wLbl) && wLbl != null)
                    {
                        _lastCardWoodOk[idx] = woodOk;
                        wLbl.color = woodOk ? Palette.UiTextLight : Palette.TeamRedLight;
                    }
                    if (stoneOk != _lastCardStoneOk[idx] && _cardStoneLabels.TryGetValue(bType, out TextMeshProUGUI sLbl) && sLbl != null)
                    {
                        _lastCardStoneOk[idx] = stoneOk;
                        sLbl.color = stoneOk ? Palette.UiTextLight : Palette.TeamRedLight;
                    }
                }

                bool selected = _placement != null && _placement.SelectedType == bType;
                bool hovered = _hoveredCardKey == $"b:{bType}";
                if (_cardBackgrounds.TryGetValue(bType, out Image bg) && bg != null)
                {
                    bg.sprite = (selected || hovered)
                        ? _glassTileActiveSprite
                        : ((!afford || !underCap) ? _glassTileDisabledSprite : _glassTileNormalSprite);
                    bg.color = Color.white;
                }
            }

            if (_removeCardBg != null && _placement != null)
            {
                bool rSel = _placement.IsDemolishMode;
                bool rHov = _hoveredCardKey == "remove";
                _removeCardBg.sprite = (rSel || rHov) ? _glassDemolishActiveSprite : _glassDemolishNormalSprite;
                _removeCardBg.color = Color.white;
                if (_removeTitleText != null) _removeTitleText.color = rSel ? Palette.UiTextLight : Palette.TeamRedLight;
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
                        _placementBannerText.text = _lastBannerStr.Contains("Esc") ? _lastBannerStr : $"{_lastBannerStr}  ·  RMB / Esc cancel";
                    }
                    Color statusCol = _placement.IsDemolishMode
                        ? (_placement.HoverIsValid ? Palette.AccentGold : Palette.AlertCoral)
                        : (_placement.HoverIsAssault ? Palette.AccentGold
                            : (_placement.HoverIsValid ? Palette.ValidMint : Palette.TeamRedLight));
                    _placementBannerText.color = statusCol;
                }
            }

            UpdateCardHoverTooltip(localFaction, econ);

            if (_hoverTooltipObj != null && _placement != null)
            {
                bool showInspect = _placement.HasWorldInspect && !_placement.SelectedType.HasValue && !_placement.IsDemolishMode && string.IsNullOrEmpty(_hoveredCardKey);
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

        private void UpdateCardHoverTooltip(Faction localFaction, FactionEconomy econ)
        {
            if (_cardHoverObj == null) return;
            if (string.IsNullOrEmpty(_hoveredCardKey))
            {
                if (_cardHoverObj.activeSelf) _cardHoverObj.SetActive(false);
                _lastHoverCardStateKey = null;
                return;
            }

            if (!_cardHoverObj.activeSelf) _cardHoverObj.SetActive(true);

            int ownedZones = localFaction == Faction.Red ? _director.Territory.RedZoneCount : _director.Territory.BlueZoneCount;
            string stateKey = _hoveredCardKey + "|" + econ.Wood + "|" + econ.Stone + "|" + ownedZones;
            if (stateKey == _lastHoverCardStateKey) return;
            _lastHoverCardStateKey = stateKey;

            float targetCardX = 0f;
            if (_hoveredCardKey == "remove")
            {
                _cardHoverTitle.text = "DEMOLISH [X]";
                _cardHoverTitle.color = Palette.TeamRedLight;
                _cardHoverCost.text = "Refund: 50% Wood · 100% Stone";
                _cardHoverDesc.text = "Click one of your buildings to demolish it. Demolishing a Watchtower returns the zone to neutral.";
                _cardHoverDesc.color = Palette.UiGlassTextMuted;
                targetCardX = 226f;
            }
            else if (_hoveredCardKey.StartsWith("b:") && System.Enum.TryParse(_hoveredCardKey.Substring(2), out BuildingType bType))
            {
                BuildingSpec spec = GameConfig.GetSpec(bType);
                int built = _director.CountBuildings(localFaction, bType);
                int cap = _director.GetBuildingCap(localFaction, bType);
                string stoneStr = spec.StoneCost > 0 ? $", {spec.StoneCost} Stone" : "";
                _cardHoverTitle.text = $"{spec.DisplayName.ToUpper()} [{spec.Hotkey}]";
                _cardHoverTitle.color = Palette.AccentGold;
                _cardHoverCost.text = $"{spec.WoodCost} Wood{stoneStr}  —  Built {built}/{cap}";

                int lackW = Mathf.Max(0, spec.WoodCost - econ.Wood);
                int lackS = Mathf.Max(0, spec.StoneCost - econ.Stone);
                if (built >= cap)
                {
                    _cardHoverDesc.text = bType == BuildingType.PathfinderLodge
                        ? "Maximum 1 Pathfinder's Lodge reached"
                        : "Zone cap reached — claim another zone for +1 cap";
                    _cardHoverDesc.color = Palette.TeamRedLight;
                }
                else if (lackW > 0 || lackS > 0)
                {
                    _cardHoverDesc.text = lackW > 0 && lackS > 0
                        ? $"Need {lackW} more Wood & {lackS} more Stone"
                        : (lackW > 0 ? $"Need {lackW} more Wood" : $"Need {lackS} more Stone");
                    _cardHoverDesc.color = Palette.TeamRedLight;
                }
                else
                {
                    _cardHoverDesc.text = GetBuildingTooltipDesc(bType);
                    _cardHoverDesc.color = Palette.UiGlassTextMuted;
                }

                targetCardX = _cardXOffsets.TryGetValue(bType, out float cx) ? cx : 0f;
            }

            float popX = Mathf.Clamp(targetCardX, -155f, 155f);
            _cardHoverRect.anchoredPosition = new Vector2(popX, 198f);
            if (_cardHoverCaretRect != null)
            {
                _cardHoverCaretRect.anchoredPosition = new Vector2(Mathf.Clamp(targetCardX - popX, -126f, 126f), -49f);
            }
        }

        private static string GetBuildingTooltipDesc(BuildingType bType) => bType switch
        {
            BuildingType.Woodcutter => "Fells nearby forest trees into Wood",
            BuildingType.StoneQuarry => "Mines nearby rocky outcrops into Stone",
            BuildingType.HunterLodge => "Hunts wild deer in the zone for Food",
            BuildingType.Farm => "1 per Zone · Requires an open Fertile Field",
            BuildingType.FishermanHut => "1 per Zone · Requires river Fish Shoals",
            BuildingType.Barracks => $"Trains Soldiers ({GameConfig.SoldierTrainFoodCost} Food + {GameConfig.SoldierTrainWoodCost} Wood) · Army cap grows with population",
            BuildingType.DefenseTower => "1 per Zone · Claims land, launches sieges & rallies Soldiers when clicked",
            BuildingType.PathfinderLodge => "Limit 1 · Sends a Pathfinder to clear mist, then forages",
            BuildingType.MilitiaGarrison => "1 per Zone · Rallies Militia who block rival Watchtowers",
            _ => "Settlement structure"
        };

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

        private void CreateSliderRow(
            Transform parent,
            string label,
            float yPos,
            float initialVal,
            UnityEngine.Events.UnityAction<float> onChanged,
            out Slider sliderOut,
            out TextMeshProUGUI valueTextOut,
            float labelX = -105f,
            float sliderX = 68f,
            float valueX = 180f)
        {
            var lbl = CreateText(parent, label, label, 13, Palette.UiGlassTextMuted, TextAlignmentOptions.Left, new Vector2(labelX, yPos), new Vector2(175f, 30f));
            lbl.characterSpacing = 0.8f;

            var sliderObj = new GameObject($"{label}_Slider");
            sliderObj.transform.SetParent(parent, false);
            sliderObj.layer = gameObject.layer;
            var rect = sliderObj.AddComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(sliderX, yPos);
            rect.sizeDelta = new Vector2(164f, 24f);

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

            var handle = CreatePanel("Handle", handleArea.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18f, 24f), Vector2.zero, Palette.UiParchment);

            var slider = sliderObj.AddComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = initialVal;
            slider.onValueChanged.AddListener(onChanged);
            sliderOut = slider;

            valueTextOut = CreateText(parent, $"{label}_Val", $"{Mathf.RoundToInt(initialVal * 100f)}%", 12, Palette.UiParchment, TextAlignmentOptions.Right, new Vector2(valueX, yPos), new Vector2(46f, 24f));
            valueTextOut.characterSpacing = 0.2f;
        }

        private static string FormatFactionZoneTag(Faction faction, string tag, string hexColor, int zones, bool eliminated)
        {
            return eliminated
                ? $"<color=#7A828F>{tag}:0</color>"
                : $"<color={hexColor}>{tag}:{zones}</color>";
        }
    }
}
