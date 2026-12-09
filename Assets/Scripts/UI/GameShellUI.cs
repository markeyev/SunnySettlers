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
        private GameObject _howToPlayPanel;
        private GameObject _desktopPromoPanel;
        private GameObject _mmSection;
        private GameObject _leaderboardSection;
        private GameObject _privateSection;
        private Button _tabMmBtn;
        private Button _tabLbBtn;
        private Button _tabPrivBtn;
        private TMP_InputField _mmNameInput;
        private TMP_InputField _mmServerUrlInput;
        private TextMeshProUGUI _mmProfileText;
        private TextMeshProUGUI _mmServerStatusText;
        private GameObject _mmFindRankedBtn;
        private GameObject _mmFindCasualBtn;
        private GameObject _mmCancelBtn;
        private TextMeshProUGUI _leaderboardBodyText;
        private TextMeshProUGUI _pvpHeadingText;
        private TextMeshProUGUI _pvpCodeText;
        private TextMeshProUGUI _pvpStatusText;
        private TMP_InputField _pvpJoinInput;
        private int _activePvpTab;
        private Image _fadeOverlay;

        private TextMeshProUGUI _titlePromptText;
        private TextMeshProUGUI _woodText;
        private TextMeshProUGUI _stoneText;
        private TextMeshProUGUI _foodText;
        private TextMeshProUGUI _soldiersText;
        private TextMeshProUGUI _villagersText;
        private TextMeshProUGUI _territoryText;
        private Image _blueTerritoryFill;
        private Image _redTerritoryFill;
        private Button _speedBtn;
        private TextMeshProUGUI _speedBtnLabel;
        private TextMeshProUGUI _placementBannerText;
        private GameObject _placementBannerObj;
        private TextMeshProUGUI _netStallBannerText;
        private GameObject _netStallBannerObj;
        private TextMeshProUGUI _toastText;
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

        private GameObject _hoverTooltipObj;
        private RectTransform _hoverTooltipRect;
        private TextMeshProUGUI _hoverTitleText;
        private TextMeshProUGUI _hoverDetailText;
        private Outline _hoverBorderOutline;

        private readonly Dictionary<BuildingType, Image> _cardBackgrounds = new Dictionary<BuildingType, Image>();
        private readonly Dictionary<BuildingType, TextMeshProUGUI> _cardCapLabels = new Dictionary<BuildingType, TextMeshProUGUI>();
        private readonly int[] _lastCardBuiltCount = new int[16];
        private readonly int[] _lastCardCap = new int[16];
        private Image _fenceCardBg;
        private TextMeshProUGUI _fenceTitleText;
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
        public int ActivePvPLobbyTab => _activePvpTab;

        public void SetPvPLobbyOverlayActiveForTest(bool active)
        {
            if (_pvpLobbyPanel != null) _pvpLobbyPanel.SetActive(active);
        }

        public void SelectPvPLobbyTabForTest(int tabIndex)
        {
            SelectPvPLobbyTab(tabIndex);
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
            if (state != GameState.Title && _desktopPromoPanel != null)
            {
                _desktopPromoPanel.SetActive(false);
            }
            if (state != GameState.Title && state != GameState.Paused && _howToPlayPanel != null)
            {
                _howToPlayPanel.SetActive(false);
            }
            _hudPanel.SetActive(state == GameState.Playing || state == GameState.Paused);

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
                _titleBtnLabel.text = isRanked ? "SURRENDER & LEAVE" : "MAIN TITLE";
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

            // Top-center title card framing the sunlit village below cleanly
            var titleCard = CreatePanel("TitleBanner", _titlePanel.transform, new Vector2(0.5f, 0.77f), new Vector2(0.5f, 0.77f), new Vector2(680f, 148f), Vector2.zero, new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.90f));
            titleCard.GetComponent<Image>().raycastTarget = false;
            AddStyledBorder(titleCard, Palette.AccentGold);

            var titleTmp = CreateText(titleCard.transform, "GameTitle", "SUNNY SETTLERS", 54, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 20f), new Vector2(640f, 76f));
            titleTmp.outlineWidth = 0.24f;
            titleTmp.outlineColor = Palette.UiTextDark;

            string subtitleStr = IsWebGlRuntime()
                ? "TOY-DIORAMA KINGDOM SKIRMISH · BROWSER SOLO EDITION"
                : "HANDCRAFTED TOY-DIORAMA KINGDOM SKIRMISH";
            CreateText(titleCard.transform, "Subtitle", subtitleStr, 16, Palette.UiParchment, TextAlignmentOptions.Center, new Vector2(0f, -36f), new Vector2(640f, 32f));

            var playBtn = CreateButton(_titlePanel.transform, "PlayButton", "PLAY VS AI", new Vector2(0.5f, 0.30f), new Vector2(280f, 54f), Palette.ValidMint, Palette.UiTextLight, 22, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.ConfigureMatch(MatchMode.SinglePlayerVsAI, Faction.Blue);
                GameManager.Instance?.StartNewGame();
            });
            _titlePromptText = playBtn.GetComponentInChildren<TextMeshProUGUI>();

            if (IsWebGlRuntime())
            {
                var howBtn = CreateButton(_titlePanel.transform, "HowToPlayTitleBtn", "HOW TO PLAY", new Vector2(0.5f, 0.20f), new Vector2(220f, 44f), Palette.UiParchment, Palette.UiTextDark, 16, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    if (_howToPlayPanel != null) _howToPlayPanel.SetActive(true);
                });
                howBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-124f, 0f);

                var lbBtn = CreateButton(_titlePanel.transform, "LeaderboardWebBtn", "RANKED LEADERBOARD", new Vector2(0.5f, 0.20f), new Vector2(236f, 44f), Palette.AccentGold, Palette.UiTextDark, 15, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    OpenPvPLobby(tabIndex: 1);
                });
                lbBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(124f, 0f);

                CreateButton(_titlePanel.transform, "DesktopOnlineBtn", "ONLINE 1v1 (DESKTOP)", new Vector2(0.5f, 0.10f), new Vector2(270f, 40f), Palette.TeamBlue, Palette.UiTextLight, 14, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    if (_desktopPromoPanel != null) _desktopPromoPanel.SetActive(true);
                });
            }
            else
            {
                var publicBtn = CreateButton(_titlePanel.transform, "PublicPvpButton", "RANKED / PUBLIC 1v1", new Vector2(0.5f, 0.20f), new Vector2(246f, 46f), Palette.TeamBlue, Palette.UiTextLight, 16, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    OpenPvPLobby(tabIndex: 0);
                });
                publicBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-132f, 0f);

                var privateBtn = CreateButton(_titlePanel.transform, "PrivatePvpButton", "PRIVATE ROOM", new Vector2(0.5f, 0.20f), new Vector2(224f, 46f), Palette.AccentGold, Palette.UiTextDark, 16, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    OpenPvPLobby(tabIndex: 2);
                });
                privateBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(124f, 0f);

                var howBtn = CreateButton(_titlePanel.transform, "HowToPlayTitleBtn", "HOW TO PLAY", new Vector2(0.5f, 0.09f), new Vector2(204f, 40f), Palette.UiParchment, Palette.UiTextDark, 14, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    if (_howToPlayPanel != null) _howToPlayPanel.SetActive(true);
                });
                howBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-116f, 0f);

                var quitBtn = CreateButton(_titlePanel.transform, "QuitTitleButton", "QUIT TO DESKTOP", new Vector2(0.5f, 0.09f), new Vector2(204f, 40f), Palette.UiWoodPanel, Palette.UiParchment, 14, () =>
                {
                    ToyAudioManager.Instance?.PlayUiClick();
                    GameManager.Instance?.QuitGame();
                });
                quitBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(116f, 0f);
            }
        }

        private void BuildPvPLobbyOverlay()
        {
            _pvpLobbyPanel = CreatePanel("PvPLobbyOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(Palette.ShadowSlate.r, Palette.ShadowSlate.g, Palette.ShadowSlate.b, 0.76f));
            var card = CreatePanel("PvPLobbyCard", _pvpLobbyPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(640f, 470f), Vector2.zero, Palette.UiWoodPanel);
            AddStyledBorder(card, Palette.AccentGold);

            _pvpHeadingText = CreateText(card.transform, "PvPHeading", "ONLINE 1v1 MULTIPLAYER", 26, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 196f), new Vector2(580f, 40f));

            // Top Tab Row
            var mmTabGo = CreateButton(card.transform, "TabMatchmakingBtn", "MATCHMAKING", new Vector2(0.5f, 0.5f), new Vector2(184f, 36f), Palette.AccentGold, Palette.UiTextDark, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SelectPvPLobbyTab(0);
            });
            mmTabGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(-194f, 152f);
            _tabMmBtn = mmTabGo.GetComponent<Button>();

            var lbTabGo = CreateButton(card.transform, "TabLeaderboardBtn", "LEADERBOARD", new Vector2(0.5f, 0.5f), new Vector2(184f, 36f), Palette.TimberLight, Palette.UiTextDark, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SelectPvPLobbyTab(1);
            });
            lbTabGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 152f);
            _tabLbBtn = lbTabGo.GetComponent<Button>();

            var privTabGo = CreateButton(card.transform, "TabPrivateBtn", "PRIVATE ROOM", new Vector2(0.5f, 0.5f), new Vector2(184f, 36f), Palette.TimberLight, Palette.UiTextDark, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SelectPvPLobbyTab(2);
            });
            privTabGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(194f, 152f);
            _tabPrivBtn = privTabGo.GetComponent<Button>();

            // Tab 0: Public & Ranked Matchmaking
            _mmSection = CreateContainer("MatchmakingSection", card.transform, Vector2.zero, Vector2.one);
            CreateText(_mmSection.transform, "NameLbl", "PLAYER", 12, Palette.UiParchment, TextAlignmentOptions.Left, new Vector2(-215f, 110f), new Vector2(130f, 20f));
            _mmNameInput = CreateInputField(_mmSection.transform, "MmNameInput", new Vector2(-190f, 82f), new Vector2(180f, 38f), "SETTLER", 16, 18, TMP_InputField.CharacterValidation.None);

            CreateText(_mmSection.transform, "ServerLbl", "COORDINATOR URL", 12, Palette.UiParchment, TextAlignmentOptions.Left, new Vector2(44f, 110f), new Vector2(240f, 20f));
            _mmServerUrlInput = CreateInputField(_mmSection.transform, "MmServerInput", new Vector2(46f, 82f), new Vector2(264f, 38f), DedicatedServerArgsParser.DefaultMatchmakingServerUrl, 13, 120, TMP_InputField.CharacterValidation.None);

            var refreshProfileBtn = CreateButton(_mmSection.transform, "RefreshProfileBtn", "SYNC", new Vector2(0.5f, 0.5f), new Vector2(96f, 38f), Palette.UiParchment, Palette.UiTextDark, 13, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                SaveMatchmakingSettingsFromUI();
                RefreshPlayerProfile();
            });
            refreshProfileBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(236f, 82f);

            var profileBanner = CreatePanel("ProfileBanner", _mmSection.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560f, 44f), new Vector2(0f, 28f), Palette.ShadowSlate);
            AddStyledBorder(profileBanner, Palette.UiWoodBorder);
            _mmProfileText = CreateText(profileBanner.transform, "ProfileTxt", "ELO 1000 · BRONZE   |   0W - 0L (Ranked)", 16, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(540f, 36f));

            _mmFindRankedBtn = CreateButton(_mmSection.transform, "FindRankedBtn", "FIND RANKED (ELO)", new Vector2(0.5f, 0.5f), new Vector2(268f, 52f), Palette.AccentGold, Palette.UiTextDark, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                StartMatchmakingSearch(MatchQueueType.Ranked);
            });
            _mmFindRankedBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-144f, -32f);

            _mmFindCasualBtn = CreateButton(_mmSection.transform, "FindCasualBtn", "FIND PUBLIC MATCH", new Vector2(0.5f, 0.5f), new Vector2(268f, 52f), Palette.TeamBlue, Palette.UiTextLight, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                StartMatchmakingSearch(MatchQueueType.Casual);
            });
            _mmFindCasualBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(144f, -32f);

            _mmCancelBtn = CreateButton(_mmSection.transform, "CancelSearchBtn", "CANCEL SEARCH", new Vector2(0.5f, 0.5f), new Vector2(240f, 46f), Palette.AlertCoral, Palette.UiTextLight, 15, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                MatchmakingClient.Instance?.CancelQueue();
                UpdateMatchmakingButtonsState(false);
            });
            _mmCancelBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -32f);
            _mmCancelBtn.SetActive(false);

            _mmServerStatusText = CreateText(_mmSection.transform, "MmServerStatusTxt", "Checking dedicated server status...", 12, new Color(Palette.UiParchment.r, Palette.UiParchment.g, Palette.UiParchment.b, 0.85f), TextAlignmentOptions.Center, new Vector2(0f, -77f), new Vector2(560f, 22f));

            // Tab 1: Ranked Leaderboard
            _leaderboardSection = CreateContainer("LeaderboardSection", card.transform, Vector2.zero, Vector2.one);
            var lbBox = CreatePanel("LeaderboardBox", _leaderboardSection.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560f, 204f), new Vector2(0f, 16f), Palette.ShadowSlate);
            AddStyledBorder(lbBox, Palette.UiWoodBorder);
            _leaderboardBodyText = CreateText(lbBox.transform, "LeaderboardBody", "Click REFRESH to load top Ranked kingdoms.", 14, Palette.UiParchment, TextAlignmentOptions.TopLeft, Vector2.zero, new Vector2(532f, 184f));

            var lbRefreshBtn = CreateButton(_leaderboardSection.transform, "LbRefreshBtn", "REFRESH STANDINGS", new Vector2(0.5f, 0.5f), new Vector2(220f, 36f), Palette.UiParchment, Palette.UiTextDark, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                RefreshLeaderboard();
            });
            lbRefreshBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -108f);

            // Tab 2: Private Room (Relay Host / Join by Code)
            _privateSection = CreateContainer("PrivateRoomSection", card.transform, Vector2.zero, Vector2.one);
            var hostBtn = CreateButton(_privateSection.transform, "PrivateCreateBtn", "CREATE ROOM CODE", new Vector2(0.5f, 0.5f), new Vector2(204f, 48f), Palette.TeamBlue, Palette.UiTextLight, 14, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                if (_pvpCodeText != null) _pvpCodeText.text = "CREATING...";
                if (_pvpStatusText != null)
                {
                    _pvpStatusText.color = Palette.UiParchment;
                    _pvpStatusText.text = "Signing in and allocating Relay room...";
                }
                PvPSessionManager.Instance?.StartHostRelayFromUI();
            });
            hostBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-180f, 70f);

            var codeBg = CreatePanel("CodeBox", _privateSection.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(206f, 48f), new Vector2(36f, 70f), Palette.ShadowSlate);
            AddStyledBorder(codeBg, Palette.UiWoodBorder);
            _pvpCodeText = CreateText(codeBg.transform, "RoomCode", "---", 22, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(190f, 40f));

            var copyBtn = CreateButton(_privateSection.transform, "CopyCodeBtn", "COPY", new Vector2(0.5f, 0.5f), new Vector2(96f, 48f), Palette.UiParchment, Palette.UiTextDark, 15, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                string code = PvPSessionManager.Instance != null ? PvPSessionManager.Instance.CurrentJoinCode : "";
                if (!string.IsNullOrEmpty(code))
                {
                    GUIUtility.systemCopyBuffer = code;
                    ShowToast($"Copied code: {code}", false);
                }
            });
            copyBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(196f, 70f);

            _pvpJoinInput = CreateInputField(_privateSection.transform, "JoinCodeInput", new Vector2(-72f, -4f), new Vector2(280f, 48f), "ENTER ROOM CODE", 20, 10, TMP_InputField.CharacterValidation.Alphanumeric);

            var joinGoBtn = CreateButton(_privateSection.transform, "ConfirmJoinBtn", "JOIN CODE", new Vector2(0.5f, 0.5f), new Vector2(140f, 48f), Palette.ValidMint, Palette.UiTextLight, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                if (_pvpJoinInput != null)
                {
                    PvPSessionManager.Instance?.StartJoinRelayFromUI(_pvpJoinInput.text);
                }
            });
            joinGoBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(154f, -4f);

            _pvpStatusText = CreateText(card.transform, "PvPStatus", "Ready.", 14, Palette.UiParchment, TextAlignmentOptions.Center, new Vector2(0f, -120f), new Vector2(580f, 48f));

            var cancelBtn = CreateButton(card.transform, "CancelPvpBtn", "BACK TO TITLE", new Vector2(0.5f, 0.5f), new Vector2(220f, 42f), Palette.RoofTerracotta, Palette.UiTextLight, 15, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                MatchmakingClient.Instance?.CancelQueueSilently();
                PvPSessionManager.Instance?.ShutdownImmediate();
                _pvpLobbyPanel.SetActive(false);
            });
            cancelBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -186f);

            _pvpLobbyPanel.SetActive(false);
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
            var inputBg = CreatePanel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), size, pos, Palette.UiParchment);
            AddStyledBorder(inputBg, Palette.UiTextDark);

            var textArea = CreateContainer("TextArea", inputBg.transform, Vector2.zero, Vector2.one);
            var taRect = textArea.GetComponent<RectTransform>();
            taRect.offsetMin = new Vector2(10f, 4f);
            taRect.offsetMax = new Vector2(-10f, -4f);
            textArea.AddComponent<RectMask2D>();

            Vector2 textSize = size - new Vector2(20f, 8f);
            var placeholder = CreateText(textArea.transform, "Placeholder", placeholderStr, Mathf.Max(11, fontSize - 2), new Color(0.45f, 0.40f, 0.34f, 0.85f), TextAlignmentOptions.Center, Vector2.zero, textSize);
            var inputText = CreateText(textArea.transform, "Text", "", fontSize, Palette.UiTextDark, TextAlignmentOptions.Center, Vector2.zero, textSize);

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
            if (_mmServerUrlInput != null)
            {
                _mmServerUrlInput.text = MatchmakingClient.ResolveConfiguredServerUrl();
            }

            if (IsWebGlRuntime())
            {
                if (_tabMmBtn != null) _tabMmBtn.gameObject.SetActive(false);
                if (_tabPrivBtn != null) _tabPrivBtn.gameObject.SetActive(false);
                if (_tabLbBtn != null) _tabLbBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 152f);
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
                _pvpHeadingText.text = _activePvpTab == 0
                    ? "ONLINE MATCHMAKING (DEDICATED)"
                    : (_activePvpTab == 1 ? "RANKED ELO LEADERBOARD" : "PRIVATE ROOM (JOIN CODE)");
            }

            if (_activePvpTab == 0)
            {
                bool searching = MatchmakingClient.Instance != null && MatchmakingClient.Instance.IsSearching;
                UpdateMatchmakingButtonsState(searching);
                if (!searching && _pvpStatusText != null)
                {
                    _pvpStatusText.color = Palette.UiParchment;
                    _pvpStatusText.text = "Ranked updates your ELO (1000 start). Disconnects count as forfeit.";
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
                    _pvpStatusText.text = "Create a private Relay code or enter your friend's code.";
                }
            }
        }

        private static void UpdateTabButtonVisual(Button btn, bool active)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = active ? Palette.AccentGold : Palette.TimberLight;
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
            }
            if (_mmServerUrlInput != null)
            {
                settings.MatchmakingServerUrl = DedicatedServerArgsParser.NormalizeUrl(_mmServerUrlInput.text);
                _mmServerUrlInput.text = settings.MatchmakingServerUrl;
            }
            platform.SaveSettings(settings);
        }

        private string GetConfiguredServerUrlFromUI()
        {
            if (_mmServerUrlInput != null && !string.IsNullOrWhiteSpace(_mmServerUrlInput.text))
            {
                return DedicatedServerArgsParser.NormalizeUrl(_mmServerUrlInput.text);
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
            _mmFindRankedBtn?.SetActive(!searching);
            _mmFindCasualBtn?.SetActive(!searching);
            _mmCancelBtn?.SetActive(searching);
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
                        _mmProfileText.text = $"ELO {profile.elo} · {profile.tier.ToUpperInvariant()}   |   {profile.rankedWins}W - {profile.rankedLosses}L (Ranked)";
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
                        sb.AppendLine($"#{e.rank,-2}  {e.displayName,-16}  {e.elo} ELO ({e.tier})   {e.rankedWins}W-{e.rankedLosses}L");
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
            if (_mmServerStatusText == null) return;
            int queued = health.rankedQueueSize + health.casualQueueSize;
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

        private void BuildPlayingHud()
        {
            _hudPanel = CreateContainer("PlayingHUD", transform, Vector2.zero, Vector2.one);

            // Top Wooden Resource Bar
            var topBar = CreatePanel("TopResourceBar", _hudPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1180f, 62f), new Vector2(0f, -40f), new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.94f));
            AddStyledBorder(topBar, Palette.UiWoodBorder);

            _woodText = CreateResourceChip(topBar.transform, "WoodChip", ToyIconGenerator.CreateResourceIcon(ResourceType.Wood), "WOOD", -470f);
            _stoneText = CreateResourceChip(topBar.transform, "StoneChip", ToyIconGenerator.CreateResourceIcon(ResourceType.Stone), "STONE", -330f);
            _foodText = CreateResourceChip(topBar.transform, "FoodChip", ToyIconGenerator.CreateResourceIcon(ResourceType.Food), "FOOD", -190f);

            _soldiersText = CreateText(topBar.transform, "SoldiersCount", "ARMY: 2/8", 16, Palette.GetFactionColor(LocalFaction, true), TextAlignmentOptions.Left, new Vector2(-38f, 0f), new Vector2(148f, 36f));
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
            _pauseBtnLabel = pauseBtn.GetComponentInChildren<TextMeshProUGUI>();

            // Placement Status Banner
            _placementBannerObj = CreatePanel("PlacementBanner", _hudPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(720f, 38f), new Vector2(0f, 138f), new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.92f));
            _placementBannerObj.GetComponent<Image>().raycastTarget = false;
            _placementBannerText = CreateText(_placementBannerObj.transform, "BannerTxt", "", 15, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(700f, 32f));
            _placementBannerObj.SetActive(false);

            // Subtle non-blocking connection interruption notice when online client misses server snapshots
            _netStallBannerObj = CreatePanel("NetStallBanner", _hudPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(540f, 34f), new Vector2(0f, -94f), new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.94f));
            _netStallBannerObj.GetComponent<Image>().raycastTarget = false;
            AddStyledBorder(_netStallBannerObj, Palette.RoofTerracotta);
            _netStallBannerText = CreateText(_netStallBannerObj.transform, "NetStallTxt", "Connection interrupted - waiting for server...", 14, Palette.AccentGold, TextAlignmentOptions.Center, Vector2.zero, new Vector2(516f, 28f));
            _netStallBannerObj.SetActive(false);

            // Bottom 8-House + [9] Fence + [X] Remove Build Dock
            var dock = CreatePanel("BuildDock", _hudPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1268f, 106f), new Vector2(0f, 62f), new Color(Palette.UiWoodPanel.r, Palette.UiWoodPanel.g, Palette.UiWoodPanel.b, 0.94f));
            AddStyledBorder(dock, Palette.UiWoodBorder);

            for (int i = 0; i < GameConfig.BuildableOrder.Length; i++)
            {
                BuildingType bType = GameConfig.BuildableOrder[i];
                BuildingSpec spec = GameConfig.GetSpec(bType);
                float x = -558f + i * 124f;
                CreateBuildingCard(dock.transform, bType, spec, x);
            }
            CreateFenceCard(dock.transform, -558f + 8 * 124f);
            CreateRemoveCard(dock.transform, -558f + 9 * 124f);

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
            var cardObj = CreatePanel($"Card_{bType}", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(118f, 90f), new Vector2(xOffset, 0f), Palette.UiParchment);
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
            iconRect.anchoredPosition = new Vector2(-39f, 4f);
            iconRect.sizeDelta = new Vector2(28f, 28f);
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
            CreateText(cardObj.transform, "Title", title, 10, Palette.UiTextDark, TextAlignmentOptions.Left, new Vector2(15f, 22f), new Vector2(82f, 24f));

            string cost = $"{spec.WoodCost}W" + (spec.StoneCost > 0 ? $" {spec.StoneCost}S" : "");
            CreateText(cardObj.transform, "Cost", cost, 11, Palette.RoofTerracotta, TextAlignmentOptions.Left, new Vector2(0f, -3f), new Vector2(52f, 20f));

            var capTmp = CreateText(cardObj.transform, "Cap", "0/1", 10, Palette.UiTextDark, TextAlignmentOptions.Right, new Vector2(36f, -3f), new Vector2(40f, 20f));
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
            CreateText(cardObj.transform, "Hint", roleHint, 9, bType == BuildingType.DefenseTower ? Palette.TeamRed : Palette.TimberDark, TextAlignmentOptions.Left, new Vector2(15f, -26f), new Vector2(82f, 18f));
        }

        private void CreateFenceCard(Transform parent, float xOffset)
        {
            var cardObj = CreatePanel("Card_Fence", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(118f, 90f), new Vector2(xOffset, 0f), Palette.UiParchment);
            AddStyledBorder(cardObj, Palette.TimberDark);
            _fenceCardBg = cardObj.GetComponent<Image>();

            var btn = cardObj.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                _placement?.ToggleFenceMode();
            });

            var iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(cardObj.transform, false);
            iconObj.layer = gameObject.layer;
            var iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchoredPosition = new Vector2(-39f, 4f);
            iconRect.sizeDelta = new Vector2(28f, 28f);
            var iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = ToyIconGenerator.CreateFenceIcon();
            iconImg.color = Palette.PureWhitePreserve;
            iconImg.raycastTarget = false;

            _fenceTitleText = CreateText(cardObj.transform, "Title", "[9] FENCE", 10, Palette.UiTextDark, TextAlignmentOptions.Left, new Vector2(15f, 22f), new Vector2(82f, 24f));
            CreateText(cardObj.transform, "Cost", "8-18W", 11, Palette.RoofTerracotta, TextAlignmentOptions.Left, new Vector2(15f, -3f), new Vector2(80f, 20f));
            CreateText(cardObj.transform, "Hint", "Zone Palisade", 9, Palette.TimberDark, TextAlignmentOptions.Left, new Vector2(15f, -26f), new Vector2(82f, 18f));
        }

        private void CreateRemoveCard(Transform parent, float xOffset)
        {
            var cardObj = CreatePanel("Card_Remove", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(118f, 90f), new Vector2(xOffset, 0f), Palette.UiParchment);
            AddStyledBorder(cardObj, Palette.AlertCoral);
            _removeCardBg = cardObj.GetComponent<Image>();

            var btn = cardObj.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                _placement?.ToggleDemolishMode();
            });

            _removeTitleText = CreateText(cardObj.transform, "Title", "[X] REMOVE", 11, Palette.TeamRed, TextAlignmentOptions.Center, new Vector2(0f, 20f), new Vector2(110f, 24f));
            CreateText(cardObj.transform, "Cost", "50%W · 100%S", 10, Palette.UiTextDark, TextAlignmentOptions.Center, new Vector2(0f, -4f), new Vector2(110f, 22f));
            CreateText(cardObj.transform, "Hint", "Houses & Towers", 9, Palette.TimberDark, TextAlignmentOptions.Center, new Vector2(0f, -26f), new Vector2(110f, 18f));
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

        private void BuildHowToPlayOverlay()
        {
            _howToPlayPanel = CreatePanel("HowToPlayOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(Palette.ShadowSlate.r, Palette.ShadowSlate.g, Palette.ShadowSlate.b, 0.78f));
            var card = CreatePanel("HowToPlayCard", _howToPlayPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(660f, 470f), Vector2.zero, Palette.UiWoodPanel);
            AddStyledBorder(card, Palette.AccentGold);

            CreateText(card.transform, "HtpTitle", "HOW TO PLAY", 28, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 196f), new Vector2(580f, 42f));

            var bodyBox = CreatePanel("HtpBodyBox", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(600f, 306f), new Vector2(0f, 8f), Palette.ShadowSlate);
            AddStyledBorder(bodyBox, Palette.UiWoodBorder);

            string rules =
                "GOAL: Expand territory with Watchtowers and siege the enemy Castle!\n\n" +
                "ECONOMY & EXPANSION:\n" +
                "• [1] Lumber Hut near pine trees  ·  [2] Quarry near stone outcrops\n" +
                "• [3] Farm, [4] Hunter, [5] Fisher (1/zone) produce Food\n" +
                "• [6] Barracks independently trains Soldiers (hover to inspect progress)\n" +
                "• [7] Tower claims adjacent zones · [8] Scout opens fogged zones\n" +
                "• [9] Fence palisade (8-18W) blocks enemies behind arched gates (~8x train time to breach)\n" +
                "• [X] Remove refunds 50% Wood / 100% Stone on Houses & Towers\n\n" +
                "CONTROLS: WASD/Arrows pan camera · Scroll zoom · Right-click cancel";

            CreateText(bodyBox.transform, "HtpBodyTxt", rules, 14, Palette.UiParchment, TextAlignmentOptions.TopLeft, Vector2.zero, new Vector2(564f, 276f));

            CreateButton(card.transform, "HtpCloseBtn", "GOT IT", new Vector2(0.5f, 0.5f), new Vector2(200f, 44f), Palette.ValidMint, Palette.UiTextLight, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                _howToPlayPanel.SetActive(false);
            }).GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -188f);

            _howToPlayPanel.SetActive(false);
        }

        private void BuildDesktopPromoOverlay()
        {
            _desktopPromoPanel = CreatePanel("DesktopPromoOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(Palette.ShadowSlate.r, Palette.ShadowSlate.g, Palette.ShadowSlate.b, 0.78f));
            var card = CreatePanel("DesktopPromoCard", _desktopPromoPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560f, 300f), Vector2.zero, Palette.UiWoodPanel);
            AddStyledBorder(card, Palette.AccentGold);

            CreateText(card.transform, "PromoTitle", "ONLINE 1v1 ON DESKTOP", 24, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 100f), new Vector2(500f, 38f));
            CreateText(card.transform, "PromoBody", "The browser version plays Solo vs AI and shows the live Ranked Leaderboard.\n\nDownload the free Windows or macOS build below on itch.io to play Ranked 1v1 Matchmaking, Public Matches, and Private Friend Rooms!", 15, Palette.UiParchment, TextAlignmentOptions.Center, new Vector2(0f, -4f), new Vector2(500f, 128f));

            CreateButton(card.transform, "PromoCloseBtn", "CLOSE", new Vector2(0.5f, 0.5f), new Vector2(180f, 42f), Palette.UiParchment, Palette.UiTextDark, 15, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                _desktopPromoPanel.SetActive(false);
            }).GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -104f);

            _desktopPromoPanel.SetActive(false);
        }

        private void BuildPauseOverlay()
        {
            _pausePanel = CreatePanel("PauseOverlay", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(Palette.ShadowSlate.r, Palette.ShadowSlate.g, Palette.ShadowSlate.b, 0.72f));
            var card = CreatePanel("PauseCard", _pausePanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(440f, 520f), Vector2.zero, Palette.UiWoodPanel);
            AddStyledBorder(card, Palette.AccentGold);

            _pauseHeadingText = CreateText(card.transform, "PauseHeading", "GAME PAUSED", 32, Palette.AccentGold, TextAlignmentOptions.Center, new Vector2(0f, 216f), new Vector2(390f, 48f));

            CreateSliderRow(card.transform, "MUSIC VOLUME", 152f, ToyAudioManager.Instance != null ? ToyAudioManager.Instance.MusicVolume : 0.65f, val =>
            {
                if (ToyAudioManager.Instance != null)
                {
                    ToyAudioManager.Instance.SetVolumes(val, ToyAudioManager.Instance.SfxVolume);
                    GameManager.Instance?.SaveVolumes(val, ToyAudioManager.Instance.SfxVolume);
                }
            });

            CreateSliderRow(card.transform, "SFX VOLUME", 98f, ToyAudioManager.Instance != null ? ToyAudioManager.Instance.SfxVolume : 0.85f, val =>
            {
                if (ToyAudioManager.Instance != null)
                {
                    ToyAudioManager.Instance.SetVolumes(ToyAudioManager.Instance.MusicVolume, val);
                    GameManager.Instance?.SaveVolumes(ToyAudioManager.Instance.MusicVolume, val);
                }
            });

            _fpsCapBtnLabel = CreateCycleRow(card.transform, "FPS CAP", 44f, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.CycleFramePacingMode();
                RefreshPauseSettingsLabels();
            });

            _qualityBtnLabel = CreateCycleRow(card.transform, "QUALITY", -8f, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.CycleQualityPreset();
                RefreshPauseSettingsLabels();
            });

            RefreshPauseSettingsLabels();

            _resumeBtnObj = CreateButton(card.transform, "ResumeBtn", "RESUME", new Vector2(0.5f, 0.5f), new Vector2(260f, 44f), Palette.ValidMint, Palette.UiTextLight, 18, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.TogglePause();
            });
            _resumeBtnObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -68f);
            _resumeBtnLabel = _resumeBtnObj.GetComponentInChildren<TextMeshProUGUI>();

            var htpPauseBtn = CreateButton(card.transform, "HowToPlayPauseBtn", "HOW TO PLAY", new Vector2(0.5f, 0.5f), new Vector2(260f, 42f), Palette.UiParchment, Palette.UiTextDark, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                if (_howToPlayPanel != null) _howToPlayPanel.SetActive(true);
            });
            htpPauseBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -118f);

            _restartBtnObj = CreateButton(card.transform, "RestartBtn", "RESTART MATCH", new Vector2(0.5f, 0.5f), new Vector2(260f, 42f), Palette.TimberLight, Palette.UiTextDark, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.RestartMatch();
            });
            _restartBtnObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -168f);

            var titleBtn = CreateButton(card.transform, "TitleBtn", "MAIN TITLE", new Vector2(0.5f, 0.5f), new Vector2(260f, 42f), Palette.RoofTerracotta, Palette.UiTextLight, 16, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.ReturnToTitle();
            });
            titleBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -218f);
            _titleBtnLabel = titleBtn.GetComponentInChildren<TextMeshProUGUI>();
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
            _endSummary = CreateText(card.transform, "EndSummary", "", 18, Palette.UiParchment, TextAlignmentOptions.Center, new Vector2(0f, 8f), new Vector2(468f, 128f));

            _againBtnObj = CreateButton(card.transform, "AgainBtn", "PLAY AGAIN", new Vector2(0.5f, 0.5f), new Vector2(210f, 50f), Palette.ValidMint, Palette.UiTextLight, 18, () =>
            {
                ToyAudioManager.Instance?.PlayUiClick();
                GameManager.Instance?.RestartMatch();
            });
            _againBtnObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(-115f, -105f);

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
            rect.sizeDelta = new Vector2(480f, 22f);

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
            string baseText =
                $"Land Controlled: {_director.Territory.GetOwnedPercent(LocalFaction):F0}%\n" +
                $"Houses Built: {_director.PlayerBuildingsBuilt}   |   Assaults Won: {_director.PlayerBattlesWon}\n" +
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
                _endSummary.text = $"{baseText}\nRanked ELO: {before} -> {after} ({MatchmakingRatingUtility.FormatDelta(delta)}) · {tier}{forfeitNote}";
            }
            else if (GameManager.Instance != null && GameManager.Instance.IsRankedMatch)
            {
                _endSummary.text = $"{baseText}\nRanked ELO: Settling result with server...";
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

            if (_pauseBtnLabel != null && GameManager.Instance != null)
            {
                string desiredPauseLabel = GameManager.Instance.IsRankedMatch ? "MENU" : "PAUSE";
                if (_pauseBtnLabel.text != desiredPauseLabel)
                {
                    _pauseBtnLabel.text = desiredPauseLabel;
                }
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

            if (_fenceCardBg != null && _placement != null)
            {
                _fenceCardBg.color = _placement.IsFenceMode ? Palette.AccentGold : Palette.UiParchment;
                if (_fenceTitleText != null) _fenceTitleText.color = _placement.IsFenceMode ? Palette.UiTextDark : Palette.TimberDark;
            }

            if (_removeCardBg != null && _placement != null)
            {
                _removeCardBg.color = _placement.IsDemolishMode ? Palette.AlertCoral : Palette.UiParchment;
                if (_removeTitleText != null) _removeTitleText.color = _placement.IsDemolishMode ? Palette.UiTextLight : Palette.TeamRed;
            }

            if (_placementBannerObj != null && _placement != null)
            {
                bool show = (_placement.SelectedType.HasValue || _placement.IsDemolishMode || _placement.IsFenceMode) && !string.IsNullOrEmpty(_placement.HoverStatusText);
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
                bool showInspect = _placement.HasWorldInspect && !_placement.SelectedType.HasValue && !_placement.IsDemolishMode && !_placement.IsFenceMode;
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
