using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.CameraRig;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.World;

namespace SunnySettlers.Audio
{
    /// <summary>
    /// Audio controller managing a Settlers-style peace music playlist (alternating tracks with pure nature-ambience
    /// gaps), dynamic combat music, spatially tracked nature ambience, and camera-distance-attenuated 3D foley.
    /// </summary>
    public class ToyAudioManager : MonoBehaviour
    {
        public static ToyAudioManager Instance { get; private set; }

        public const float AudioMinDistance = 10f;
        public const float AudioMaxDistance = 85f;
        private const float PeaceSilenceGapMinSec = 8f;
        private const float PeaceSilenceGapMaxSec = 12f;
        private const float PeaceTrackFadeInSec = 1.8f;
        private const float PeaceTrackFadeOutSec = 2.8f;

        private struct PeaceTrackEntry
        {
            public AudioClip Clip;
            public float BaseGain;
            public bool PlayOnce;
            public float MaxPlayDuration;
        }

        public float MusicVolume { get; private set; } = 0.65f;
        public float SfxVolume { get; private set; } = 0.85f;
        public bool IsMusicSilencedForCombat => _musicCombatFade <= 0.01f;
        public float CurrentMusicGain => _musicSource != null ? _musicSource.volume : 0f;
        public float CurrentCombatMusicGain => _combatMusicSource != null ? _combatMusicSource.volume : 0f;
        public bool IsInMusicSilenceGap => _inPeaceSilenceGap;
        public string CurrentPeaceTrackName =>
            (!_inPeaceSilenceGap && _peaceTrackIndex >= 0 && _peaceTrackIndex < _peacePlaylist.Count && _peacePlaylist[_peaceTrackIndex].Clip != null)
                ? _peacePlaylist[_peaceTrackIndex].Clip.name
                : "AmbienceGap";
        public string CurrentCombatTrackName =>
            (_combatTrackIndex >= 0 && _combatTrackIndex < _combatPlaylist.Count && _combatPlaylist[_combatTrackIndex] != null)
                ? _combatPlaylist[_combatTrackIndex].name
                : string.Empty;
        public float CurrentBattleAmbientVolume => _battleAmbientSource != null ? _battleAmbientSource.volume : 0f;
        public float CurrentRiverAmbientVolume => _riverAmbientSource != null ? _riverAmbientSource.volume : 0f;
        public float CurrentForestWindVolume => _forestWindSource != null ? _forestWindSource.volume : 0f;

        private AudioSource _uiSource;
        private AudioSource _musicSource;
        private AudioSource _combatMusicSource;
        private AudioSource _riverAmbientSource;
        private AudioSource _forestWindSource;
        private AudioSource _battleAmbientSource;
        private AudioSource[] _sfxPool;
        private int _poolIdx;
        private bool _isDucked;

        private Camera _mainCam;
        private DioramaCameraController _camController;
        private AnimationCurve _rolloffCurve;

        private float _musicCombatFade = 1f;
        private float _musicEndFade = 1f;
        private float _peaceCooldown;
        private float _combatMusicFade;
        private readonly List<PeaceTrackEntry> _peacePlaylist = new List<PeaceTrackEntry>();
        private int _peaceTrackIndex;
        private float _peaceTrackElapsed;
        private float _peaceTrackFade = 1f;
        private bool _inPeaceSilenceGap;
        private float _peaceSilenceGapTimer;
        private bool _peacePausedForCombat;
        private bool _peacePlaybackStarted;
        private readonly List<AudioClip> _combatPlaylist = new List<AudioClip>();
        private int _combatTrackIndex = -1;
        private bool _combatPlaybackStarted;
        private bool _usingCustomRiverAmb;
        private bool _usingCustomWindAmb;
        private float _battleAmbientFade;
        private float _birdTimer = 2.2f;
        private float _spatialPollTimer;
        private int _localTreeCount = 6;
        private float _lastSwordTime = -10f;
        private float _lastScreamTime = -10f;
        private bool _audioDisabled;

        // Clips
        private AudioClip _clipMedievalMusic;
        private AudioClip _clipRiverLoop;
        private AudioClip _clipWindLoop;
        private AudioClip _clipBattleLoop;
        private AudioClip[] _clipsBird;
        private AudioClip[] _clipsSword;
        private AudioClip[] _clipsShieldParry;
        private AudioClip[] _clipsWarScream;
        private AudioClip[] _clipsSoldierDefeat;
        private AudioClip[] _clipsSiegeImpact;
        private AudioClip[] _clipsBuildingCollapse;
        private AudioClip[] _clipsHammer;
        private AudioClip[] _clipsSaw;
        private AudioClip[] _clipsAxe;
        private AudioClip[] _clipsTreeFall;
        private AudioClip[] _clipsPickaxe;
        private AudioClip[] _clipsStoneCrumble;
        private AudioClip[] _clipsBow;
        private AudioClip[] _clipsArrowHit;
        private AudioClip[] _clipsFarmScythe;
        private AudioClip[] _clipsFishingCast;
        private AudioClip[] _clipsFishingReel;
        private AudioClip[] _clipsPickup;
        private AudioClip[] _clipsUiClick;
        private AudioClip[] _clipsBlueprint;
        private AudioClip[] _clipsHorn;
        private AudioClip[] _clipsBuildDone;
        private AudioClip[] _clipsZoneDiscovered;
        private AudioClip[] _clipsRefund;
        private AudioClip[] _clipsVictory;
        private AudioClip[] _clipsDefeat;

        private readonly List<AudioClip> _allClips = new List<AudioClip>();

        private static bool IsHeadlessServer()
        {
#if UNITY_SERVER && !UNITY_EDITOR
            return true;
#else
            return DedicatedServerArgsParser.Parse(DedicatedServerArgsParser.SafeGetCommandLineArgs()).IsDedicatedServer;
#endif
        }

        private void Awake()
        {
            Instance = this;
            _audioDisabled = IsHeadlessServer();
            if (_audioDisabled)
            {
                return;
            }
            EnsureListener();
            BuildRolloffCurve();
            BuildSources();
            SynthesizeAllClips();
            StartLoopingTracks();
        }

        private void EnsureListener()
        {
            if (FindAnyObjectByType<AudioListener>() == null && Camera.main != null)
            {
                Camera.main.gameObject.AddComponent<AudioListener>();
            }
        }

        private void BuildRolloffCurve()
        {
            _rolloffCurve = new AnimationCurve(
                new Keyframe(0.00f, 1.00f, 0f, 0f),
                new Keyframe(0.26f, 1.00f, 0f, -0.8f),
                new Keyframe(0.38f, 0.85f, -2.0f, -2.4f),
                new Keyframe(0.54f, 0.40f, -2.2f, -1.8f),
                new Keyframe(0.73f, 0.12f, -0.9f, -0.6f),
                new Keyframe(0.92f, 0.03f, -0.28f, -0.35f),
                new Keyframe(1.00f, 0.00f, -0.35f, 0f));
        }

        public float EvaluateDistanceAttenuation(float distance)
        {
            if (_rolloffCurve == null) BuildRolloffCurve();
            if (distance >= AudioMaxDistance) return 0f;
            float norm = Mathf.Clamp01(distance / AudioMaxDistance);
            return Mathf.Clamp01(_rolloffCurve.Evaluate(norm));
        }

        private void BuildSources()
        {
            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.spatialBlend = 0f;
            _uiSource.playOnAwake = false;

            _musicSource = CreateChildLoopSource("MedievalMusicSource", false, false);
            _combatMusicSource = CreateChildLoopSource("CombatMusicSource", false, false);
            _riverAmbientSource = CreateChildLoopSource("RiverAmbientSource", true, true);
            _forestWindSource = CreateChildLoopSource("ForestWindSource", true, true);
            _battleAmbientSource = CreateChildLoopSource("BattleAmbientSource", true, true);

            _sfxPool = new AudioSource[18];
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                var go = new GameObject($"SfxVoice_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                Configure3DSpatialSource(src);
                src.playOnAwake = false;
                _sfxPool[i] = src;
            }
        }

        private AudioSource CreateChildLoopSource(string objName, bool is3D, bool customRolloff)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            if (is3D && customRolloff)
            {
                Configure3DSpatialSource(src);
            }
            else
            {
                src.spatialBlend = 0f;
            }
            return src;
        }

        private void Configure3DSpatialSource(AudioSource src)
        {
            src.spatialBlend = 1.0f;
            src.dopplerLevel = 0f;
            src.minDistance = AudioMinDistance;
            src.maxDistance = AudioMaxDistance;
            src.rolloffMode = AudioRolloffMode.Custom;
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, _rolloffCurve);
        }

        private void SynthesizeAllClips()
        {
            _allClips.Clear();

            _clipMedievalMusic = Register(MedievalMusicSynthesizer.CreateMedievalPeaceTrack());
            // Imported Streaming clips are loaded from Resources and intentionally excluded from _allClips (GetData fails on Streaming).
            AudioClip[] musicClips = Resources.LoadAll<AudioClip>("Audio/Music");
            System.Array.Sort(musicClips, (a, b) => System.StringComparer.Ordinal.Compare(a != null ? a.name : string.Empty, b != null ? b.name : string.Empty));

            _peacePlaylist.Clear();
            _combatPlaylist.Clear();
            for (int i = 0; i < musicClips.Length; i++)
            {
                AudioClip clip = musicClips[i];
                if (clip == null) continue;
                if (clip.name.StartsWith("MUS_Peace_", System.StringComparison.OrdinalIgnoreCase))
                {
                    _peacePlaylist.Add(new PeaceTrackEntry
                    {
                        Clip = clip,
                        BaseGain = 0.24f,
                        PlayOnce = true,
                        MaxPlayDuration = clip.length
                    });
                }
                else if (clip.name.StartsWith("MUS_Combat_", System.StringComparison.OrdinalIgnoreCase))
                {
                    _combatPlaylist.Add(clip);
                }
            }

            if (_peacePlaylist.Count > 1)
            {
                ShuffleList(_peacePlaylist);
            }
            if (_peacePlaylist.Count == 0 && _clipMedievalMusic != null)
            {
                _peacePlaylist.Add(new PeaceTrackEntry
                {
                    Clip = _clipMedievalMusic,
                    BaseGain = 0.44f,
                    PlayOnce = false,
                    MaxPlayDuration = _clipMedievalMusic.length * 2f
                });
            }

            if (_combatPlaylist.Count > 1)
            {
                ShuffleList(_combatPlaylist);
            }
            _combatTrackIndex = -1;
            _combatPlaybackStarted = false;
            AudioClip customRiver = Resources.Load<AudioClip>("Audio/Ambience/AMB_RiverFlow");
            AudioClip fallbackRiver = Register(ProceduralSfxSynthesizer.CreateRiverFlowLoop(5.0f));
            _usingCustomRiverAmb = customRiver != null;
            _clipRiverLoop = _usingCustomRiverAmb ? customRiver : fallbackRiver;

            AudioClip customWind = Resources.Load<AudioClip>("Audio/Ambience/AMB_ForestWind");
            AudioClip fallbackWind = Register(ProceduralSfxSynthesizer.CreateForestWindLoop(6.0f));
            _usingCustomWindAmb = customWind != null;
            _clipWindLoop = _usingCustomWindAmb ? customWind : fallbackWind;

            _clipBattleLoop = LoadAmbienceOrFallback("AMB_BattleSkirmish", Register(ProceduralSfxSynthesizer.CreateBattleAmbianceLoop(4.5f)));

            _clipsBird = LoadSfxPoolOrFallback("SFX_Bird", RegisterAll(ProceduralSfxSynthesizer.CreateBirdChirpVariations()));
            _clipsSword = LoadSfxPoolOrFallback("SFX_SwordClash", RegisterAll(ProceduralSfxSynthesizer.CreateSwordClashVariations()));
            _clipsShieldParry = LoadSfxPoolOrFallback("SFX_ShieldParry", Register(ProceduralSfxSynthesizer.CreateShieldParry()));
            _clipsWarScream = LoadSfxPoolOrFallback("SFX_WarScream", RegisterAll(ProceduralSfxSynthesizer.CreateWarScreamVariations()));
            _clipsSoldierDefeat = LoadSfxPoolOrFallback("SFX_SoldierDefeat", Register(ProceduralSfxSynthesizer.CreateSoldierDefeat()));
            _clipsSiegeImpact = LoadSfxPoolOrFallback("SFX_SiegeImpact", Register(ProceduralSfxSynthesizer.CreateSiegeImpact()));
            _clipsBuildingCollapse = LoadSfxPoolOrFallback("SFX_BuildingCollapse", Register(ProceduralSfxSynthesizer.CreateBuildingCollapse()));

            _clipsHammer = LoadSfxPoolOrFallback("SFX_Hammer", RegisterAll(ProceduralSfxSynthesizer.CreateBuilderHammerVariations()));
            _clipsSaw = LoadSfxPoolOrFallback("SFX_BuilderSaw", Register(ProceduralSfxSynthesizer.CreateBuilderSaw()));
            _clipsAxe = LoadSfxPoolOrFallback("SFX_AxeChop", Register(ProceduralSfxSynthesizer.CreateAxeChop()));
            _clipsTreeFall = LoadSfxPoolOrFallback("SFX_TreeFall", Register(ProceduralSfxSynthesizer.CreateTreeFall()));
            _clipsPickaxe = LoadSfxPoolOrFallback("SFX_PickaxeMine", Register(ProceduralSfxSynthesizer.CreatePickaxeMine()));
            _clipsStoneCrumble = LoadSfxPoolOrFallback("SFX_StoneCrumble", Register(ProceduralSfxSynthesizer.CreateStoneCrumble()));
            _clipsBow = LoadSfxPoolOrFallback("SFX_BowShot", Register(ProceduralSfxSynthesizer.CreateBowShot()));
            _clipsArrowHit = LoadSfxPoolOrFallback("SFX_ArrowHit", Register(ProceduralSfxSynthesizer.CreateArrowHit()));
            _clipsFarmScythe = LoadSfxPoolOrFallback("SFX_FarmScythe", Register(ProceduralSfxSynthesizer.CreateFarmScythe()));
            _clipsFishingCast = LoadSfxPoolOrFallback("SFX_FishingCast", Register(ProceduralSfxSynthesizer.CreateFishingCast()));
            _clipsFishingReel = LoadSfxPoolOrFallback("SFX_FishingReel", Register(ProceduralSfxSynthesizer.CreateFishingReel()));
            _clipsPickup = LoadSfxPoolOrFallback("SFX_Pickup", Register(ProceduralSfxSynthesizer.CreateDeliveryPickup()));

            _clipsUiClick = LoadSfxPoolOrFallback("SFX_UiClick", Register(ProceduralSfxSynthesizer.CreateUiClick()));
            _clipsBlueprint = LoadSfxPoolOrFallback("SFX_Blueprint", Register(ProceduralSfxSynthesizer.CreateBlueprintPlace()));
            _clipsHorn = LoadSfxPoolOrFallback("SFX_WarHorn", Register(ProceduralSfxSynthesizer.CreateWarHorn()));
            _clipsBuildDone = LoadSfxPoolOrFallback("SFX_BuildComplete", Register(ProceduralSfxSynthesizer.CreateBuildComplete()));
            _clipsZoneDiscovered = LoadSfxPoolOrFallback("SFX_ZoneDiscovered", Register(ProceduralSfxSynthesizer.CreateZoneDiscovered()));
            _clipsRefund = LoadSfxPoolOrFallback("SFX_Refund", Register(ProceduralSfxSynthesizer.CreateRefundChime()));
            _clipsVictory = LoadSfxPoolOrFallback("SFX_Victory", Register(ProceduralSfxSynthesizer.CreateVictoryFanfare()));
            _clipsDefeat = LoadSfxPoolOrFallback("SFX_Defeat", Register(ProceduralSfxSynthesizer.CreateDefeatHorn()));
        }

        private static AudioClip LoadAmbienceOrFallback(string resourceName, AudioClip fallback)
        {
            AudioClip loaded = Resources.Load<AudioClip>("Audio/Ambience/" + resourceName);
            return loaded != null ? loaded : fallback;
        }

        private static AudioClip[] LoadSfxPoolOrFallback(string baseName, params AudioClip[] fallback)
        {
            var variations = new List<AudioClip>();
            for (int i = 0; i < 8; i++)
            {
                AudioClip variant = Resources.Load<AudioClip>($"Audio/SFX/{baseName}_{i}");
                if (variant != null) variations.Add(variant);
            }
            if (variations.Count > 0)
            {
                return variations.ToArray();
            }

            AudioClip single = Resources.Load<AudioClip>("Audio/SFX/" + baseName);
            if (single != null)
            {
                return new[] { single };
            }
            return fallback;
        }

        private AudioClip Register(AudioClip clip)
        {
            if (clip != null) _allClips.Add(clip);
            return clip;
        }

        private AudioClip[] RegisterAll(AudioClip[] clips)
        {
            if (clips != null)
            {
                for (int i = 0; i < clips.Length; i++) Register(clips[i]);
            }
            return clips;
        }

        private void StartLoopingTracks()
        {
            if (_audioDisabled)
            {
                return;
            }
            if (_musicSource != null && _peacePlaylist.Count > 0)
            {
                StartPeaceTrack(0);
            }
            if (_riverAmbientSource != null && _clipRiverLoop != null)
            {
                _riverAmbientSource.clip = _clipRiverLoop;
                _riverAmbientSource.Play();
            }
            if (_forestWindSource != null && _clipWindLoop != null)
            {
                _forestWindSource.clip = _clipWindLoop;
                _forestWindSource.Play();
            }
            if (_battleAmbientSource != null && _clipBattleLoop != null)
            {
                _battleAmbientSource.clip = _clipBattleLoop;
                _battleAmbientSource.Play();
            }
            RefreshVolumes();
        }

        public void SetVolumes(float music, float sfx)
        {
            MusicVolume = Mathf.Clamp01(music);
            SfxVolume = Mathf.Clamp01(sfx);
            RefreshVolumes();
        }

        public void SetPausedDuck(bool ducked)
        {
            _isDucked = ducked;
            RefreshVolumes();
        }

        public float GetEffectiveAmbientVolume()
        {
            float duck = _isDucked ? 0.5f : 1f;
            return MusicVolume * 0.42f * duck;
        }

        public float GetEffectiveSfxVolume(float baseGain = 1f)
        {
            return SfxVolume * baseGain;
        }

        private void RefreshVolumes()
        {
            if (_audioDisabled)
            {
                return;
            }
            float duck = _isDucked ? 0.45f : 1f;
            if (_musicSource != null)
            {
                float baseGain = (_peaceTrackIndex >= 0 && _peaceTrackIndex < _peacePlaylist.Count)
                    ? _peacePlaylist[_peaceTrackIndex].BaseGain
                    : 0.44f;
                float gain = (_inPeaceSilenceGap || _musicCombatFade <= 0.01f)
                    ? 0f
                    : MusicVolume * baseGain * duck * _peaceTrackFade * _musicCombatFade * _musicEndFade;
                _musicSource.volume = gain;
            }
            if (_combatMusicSource != null)
            {
                float combatGain = (_combatPlaylist.Count == 0 || _combatMusicFade <= 0.005f)
                    ? 0f
                    : MusicVolume * 0.26f * duck * _combatMusicFade * _musicEndFade;
                _combatMusicSource.volume = combatGain;
            }
            if (_uiSource != null)
            {
                _uiSource.volume = GetEffectiveSfxVolume(0.75f);
            }
            if (_riverAmbientSource != null)
            {
                float riverBase = _usingCustomRiverAmb ? 0.065f : 0.22f;
                _riverAmbientSource.volume = GetEffectiveSfxVolume(riverBase * duck);
            }
            if (_forestWindSource != null)
            {
                float densityScale = Mathf.Lerp(0.35f, 1.0f, Mathf.Clamp01(_localTreeCount / 7f));
                float windBase = _usingCustomWindAmb ? 0.055f : 0.18f;
                _forestWindSource.volume = GetEffectiveSfxVolume(windBase * densityScale * duck);
            }
            if (_battleAmbientSource != null)
            {
                _battleAmbientSource.volume = GetEffectiveSfxVolume(0.55f * _battleAmbientFade * duck);
            }
        }

        private void Update()
        {
            if (_audioDisabled)
            {
                return;
            }
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            var director = SettlementDirector.Instance;
            bool inCombat = director != null && director.IsCombatActive;
            GameState gState = GameManager.Instance != null ? GameManager.Instance.State : GameState.Playing;
            bool endScreen = gState == GameState.Victory || gState == GameState.Defeat;

            // Calm medieval music fades quickly to complete silence whenever any fight is active
            if (inCombat)
            {
                _peaceCooldown = 2.5f;
                _musicCombatFade = Mathf.MoveTowards(_musicCombatFade, 0f, udt / 0.65f);
                if (_musicCombatFade <= 0.01f) _musicCombatFade = 0f;
            }
            else
            {
                if (_peaceCooldown > 0f)
                {
                    _peaceCooldown -= udt;
                }
                else
                {
                    _musicCombatFade = Mathf.MoveTowards(_musicCombatFade, 1f, udt / 2.5f);
                }
            }

            _musicEndFade = Mathf.MoveTowards(_musicEndFade, endScreen ? 0f : 1f, udt / 1.2f);

            // Pause peace track during combat and resume when peace returns
            if (_musicCombatFade <= 0.01f && _musicSource != null && _musicSource.isPlaying)
            {
                _musicSource.Pause();
                _peacePausedForCombat = true;
            }
            else if (_musicCombatFade > 0.01f && _peacePausedForCombat && !_inPeaceSilenceGap && !endScreen)
            {
                if (_musicSource != null) _musicSource.UnPause();
                _peacePausedForCombat = false;
            }

            // Classic Settlers-style peace playlist: play track, then pause for pure nature ambience before next track
            if (!inCombat && !endScreen && _peacePlaylist.Count > 0)
            {
                if (_inPeaceSilenceGap)
                {
                    _peaceSilenceGapTimer -= udt;
                    if (_peaceSilenceGapTimer <= 0f)
                    {
                        int nextIdx = _peaceTrackIndex + 1;
                        if (nextIdx >= _peacePlaylist.Count)
                        {
                            if (_peacePlaylist.Count > 1)
                            {
                                AudioClip lastClip = _peacePlaylist[_peaceTrackIndex].Clip;
                                ShuffleList(_peacePlaylist);
                                if (_peacePlaylist[0].Clip == lastClip)
                                {
                                    PeaceTrackEntry tmp = _peacePlaylist[0];
                                    _peacePlaylist[0] = _peacePlaylist[1];
                                    _peacePlaylist[1] = tmp;
                                }
                            }
                            nextIdx = 0;
                        }
                        StartPeaceTrack(nextIdx);
                    }
                }
                else if (!_peacePausedForCombat)
                {
                    if (_musicSource != null && _musicSource.isPlaying)
                    {
                        _peacePlaybackStarted = true;
                    }
                    PeaceTrackEntry entry = _peacePlaylist[_peaceTrackIndex];
                    if (entry.PlayOnce)
                    {
                        _peaceTrackFade = Mathf.MoveTowards(_peaceTrackFade, 1f, udt / 0.4f);
                        if (_peacePlaybackStarted && (_musicSource == null || !_musicSource.isPlaying) && Application.isFocused)
                        {
                            EnterPeaceSilenceGap();
                        }
                    }
                    else
                    {
                        _peaceTrackElapsed += udt;
                        float fadeTarget = _peaceTrackElapsed >= (entry.MaxPlayDuration - PeaceTrackFadeOutSec) ? 0f : 1f;
                        float fadeDur = fadeTarget > _peaceTrackFade ? PeaceTrackFadeInSec : PeaceTrackFadeOutSec;
                        _peaceTrackFade = Mathf.MoveTowards(_peaceTrackFade, fadeTarget, udt / fadeDur);
                        if (_peaceTrackElapsed >= entry.MaxPlayDuration)
                        {
                            EnterPeaceSilenceGap();
                        }
                    }
                }
            }

            // Dynamic combat music cue
            if (inCombat && !endScreen && _combatPlaylist.Count > 0)
            {
                if (_combatMusicSource != null && _combatMusicSource.isPlaying)
                {
                    _combatPlaybackStarted = true;
                }
                if (_combatMusicSource != null && !_combatMusicSource.isPlaying && (!_combatPlaybackStarted || Application.isFocused))
                {
                    StartNextCombatTrack();
                }
                _combatMusicFade = Mathf.MoveTowards(_combatMusicFade, 1f, udt / 0.85f);
            }
            else
            {
                _combatMusicFade = Mathf.MoveTowards(_combatMusicFade, 0f, udt / 1.5f);
                if (_combatMusicFade <= 0.005f && _combatMusicSource != null && _combatMusicSource.isPlaying)
                {
                    _combatMusicSource.Stop();
                    _combatMusicFade = 0f;
                    _combatPlaybackStarted = false;
                }
            }

            float targetBattleFade = (inCombat && director.ActiveFighterCount >= 2 && !endScreen) ? 1f : 0f;
            _battleAmbientFade = Mathf.MoveTowards(_battleAmbientFade, targetBattleFade, udt / 0.5f);

            // Periodically anchor flowing river, wind in leaves & combat clamor in 3D world space
            _spatialPollTimer -= udt;
            if (_spatialPollTimer <= 0f)
            {
                _spatialPollTimer = 0.16f;
                Vector3 focus = GetCameraFocusPoint();
                DioramaWorldBuilder world = director != null ? director.World : null;

                if (world != null)
                {
                    if (_riverAmbientSource != null)
                    {
                        _riverAmbientSource.transform.position = world.FindNearestRiverPoint(focus);
                    }
                    if (_forestWindSource != null)
                    {
                        if (world.TryFindNearestTreePoint(focus, out Vector3 treePos, out int localTrees))
                        {
                            _forestWindSource.transform.position = treePos;
                            _localTreeCount = localTrees;
                        }
                        else
                        {
                            _localTreeCount = 0;
                        }
                    }
                }

                if (_battleAmbientSource != null && inCombat)
                {
                    _battleAmbientSource.transform.position = director.CombatCenter;
                }
            }

            // Peaceful woodland bird chirps from nearby forest canopy
            if (!inCombat && gState == GameState.Playing && _clipsBird != null && _clipsBird.Length > 0)
            {
                _birdTimer -= Time.deltaTime;
                if (_birdTimer <= 0f)
                {
                    _birdTimer = Random.Range(2.6f, 5.6f);
                    DioramaWorldBuilder world = director != null ? director.World : null;
                    Vector3 focus = GetCameraFocusPoint();
                    Vector3 chirpPos = focus;
                    if (world != null && world.TryFindNearestTreePoint(focus + new Vector3(Random.Range(-10f, 10f), 0f, Random.Range(-10f, 10f)), out Vector3 birdTree, out _))
                    {
                        chirpPos = birdTree + Vector3.up * 2.1f;
                    }
                    PlayBirdChirp(chirpPos);
                }
            }

            RefreshVolumes();
        }

        private void StartPeaceTrack(int idx)
        {
            if (_musicSource == null || _peacePlaylist.Count == 0)
            {
                return;
            }
            _peaceTrackIndex = ((idx % _peacePlaylist.Count) + _peacePlaylist.Count) % _peacePlaylist.Count;
            PeaceTrackEntry entry = _peacePlaylist[_peaceTrackIndex];
            _inPeaceSilenceGap = false;
            _peaceTrackElapsed = 0f;
            _peaceTrackFade = 0f;
            _peacePausedForCombat = false;
            _peacePlaybackStarted = false;
            _musicSource.clip = entry.Clip;
            _musicSource.loop = !entry.PlayOnce;
            _musicSource.time = 0f;
            _musicSource.Play();
        }

        private void EnterPeaceSilenceGap()
        {
            if (_musicSource != null)
            {
                _musicSource.Stop();
            }
            _inPeaceSilenceGap = true;
            _peaceSilenceGapTimer = Random.Range(PeaceSilenceGapMinSec, PeaceSilenceGapMaxSec);
            _peaceTrackFade = 0f;
            _peacePlaybackStarted = false;
        }

        private void StartNextCombatTrack()
        {
            if (_combatMusicSource == null || _combatPlaylist.Count == 0)
            {
                return;
            }
            int nextIdx = _combatTrackIndex + 1;
            if (nextIdx >= _combatPlaylist.Count)
            {
                if (_combatPlaylist.Count > 1 && _combatTrackIndex >= 0 && _combatTrackIndex < _combatPlaylist.Count)
                {
                    AudioClip lastClip = _combatPlaylist[_combatTrackIndex];
                    ShuffleList(_combatPlaylist);
                    if (_combatPlaylist[0] == lastClip)
                    {
                        AudioClip tmp = _combatPlaylist[0];
                        _combatPlaylist[0] = _combatPlaylist[1];
                        _combatPlaylist[1] = tmp;
                    }
                }
                nextIdx = 0;
            }
            _combatTrackIndex = nextIdx;
            _combatMusicSource.clip = _combatPlaylist[_combatTrackIndex];
            _combatMusicSource.loop = (_combatPlaylist.Count == 1);
            _combatMusicSource.time = 0f;
            _combatPlaybackStarted = false;
            _combatMusicSource.Play();
        }

        private static void ShuffleList<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        private Vector3 GetCameraFocusPoint()
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_camController == null && _mainCam != null) _camController = _mainCam.GetComponent<DioramaCameraController>();
            if (_camController != null) return _camController.FocusPoint;
            return _mainCam != null ? new Vector3(_mainCam.transform.position.x, 0f, _mainCam.transform.position.z) : Vector3.zero;
        }

        // Public SFX playback API
        public void PlayUiClick() => Play2DVariation(_clipsUiClick, 0.36f);
        public void PlayPickupBlip(Vector3 pos) => Play3DVariation(_clipsPickup, pos, 0.42f, Random.Range(0.92f, 1.08f));
        public void PlayPlaceBlueprint(Vector3 pos) => Play3DVariation(_clipsBlueprint, pos, 0.56f, 1f);
        public void PlayHammer(Vector3 pos) => Play3DVariation(_clipsHammer, pos, 0.52f, Random.Range(0.92f, 1.12f));
        public void PlaySaw(Vector3 pos) => Play3DVariation(_clipsSaw, pos, 0.34f, Random.Range(0.95f, 1.08f));
        public void PlayAxeChop(Vector3 pos) => Play3DVariation(_clipsAxe, pos, 0.54f, Random.Range(0.90f, 1.10f));
        public void PlayTreeFall(Vector3 pos) => Play3DVariation(_clipsTreeFall, pos, 0.58f, Random.Range(0.94f, 1.06f));
        public void PlayPickaxe(Vector3 pos) => Play3DVariation(_clipsPickaxe, pos, 0.48f, Random.Range(0.92f, 1.12f));
        public void PlayStoneCrumble(Vector3 pos) => Play3DVariation(_clipsStoneCrumble, pos, 0.55f, Random.Range(0.94f, 1.06f));
        public void PlayBowTwang(Vector3 pos) => Play3DVariation(_clipsBow, pos, 0.52f, Random.Range(0.95f, 1.06f));
        public void PlayArrowHit(Vector3 pos) => Play3DVariation(_clipsArrowHit, pos, 0.44f, Random.Range(0.92f, 1.08f));
        public void PlayFarmSwish(Vector3 pos) => Play3DVariation(_clipsFarmScythe, pos, 0.40f, Random.Range(0.92f, 1.10f));
        public void PlayFishingCast(Vector3 pos) => Play3DVariation(_clipsFishingCast, pos, 0.48f, Random.Range(0.94f, 1.06f));
        public void PlayFishingReel(Vector3 pos) => Play3DVariation(_clipsFishingReel, pos, 0.48f, Random.Range(0.92f, 1.08f));
        public void PlayWaterSplash(Vector3 pos) => PlayFishingReel(pos);
        public void PlayBirdChirp(Vector3 pos) => Play3DVariation(_clipsBird, pos, 0.20f, Random.Range(0.92f, 1.12f));

        public void PlaySwordClash(Vector3 pos)
        {
            if (Time.unscaledTime - _lastSwordTime < 0.08f) return;
            _lastSwordTime = Time.unscaledTime;
            Play3DVariation(_clipsSword, pos, 0.58f, Random.Range(0.90f, 1.14f));
        }

        public void PlayShieldParry(Vector3 pos) => Play3DVariation(_clipsShieldParry, pos, 0.52f, Random.Range(0.92f, 1.08f));

        public void PlayWarScream(Vector3 pos)
        {
            if (Time.unscaledTime - _lastScreamTime < 0.45f) return;
            _lastScreamTime = Time.unscaledTime;
            Play3DVariation(_clipsWarScream, pos, 0.52f, Random.Range(0.90f, 1.10f));
        }

        public void PlaySoldierDefeat(Vector3 pos) => Play3DVariation(_clipsSoldierDefeat, pos, 0.56f, Random.Range(0.92f, 1.06f));
        public void PlaySiegeImpact(Vector3 pos) => Play3DVariation(_clipsSiegeImpact, pos, 0.62f, Random.Range(0.92f, 1.08f));
        public void PlayBuildingCollapse(Vector3 pos) => Play3DVariation(_clipsBuildingCollapse, pos, 0.72f, Random.Range(0.95f, 1.05f));

        public void PlayWarHorn(Vector3 pos)
        {
            var director = SettlementDirector.Instance;
            if (director != null && director.Fog != null && !director.Fog.IsPositionExplored(director.LocalFaction, pos)) return;
            Play2DVariation(_clipsHorn, 0.66f);
        }
        public void PlayBuildComplete(Vector3 pos) => Play2DVariation(_clipsBuildDone, 0.45f);
        public void PlayZoneDiscovered(Vector3 pos) => Play2DVariation(_clipsZoneDiscovered, 0.36f);
        public void PlayRefundChime(Vector3 pos) => Play2DVariation(_clipsRefund, 0.50f);
        public void PlayVictoryFanfare() => Play2DVariation(_clipsVictory, 0.46f);
        public void PlayDefeatHorn() => Play2DVariation(_clipsDefeat, 0.48f);

        private void Play2DVariation(AudioClip[] pool, float gain)
        {
            if (pool == null || pool.Length == 0) return;
            Play2D(pool[Random.Range(0, pool.Length)], gain);
        }

        private void Play2D(AudioClip clip, float gain)
        {
            if (clip == null || _uiSource == null || SfxVolume <= 0.001f) return;
            _uiSource.volume = GetEffectiveSfxVolume(gain);
            _uiSource.PlayOneShot(clip, 1f);
        }

        private void Play3DVariation(AudioClip[] pool, Vector3 pos, float gain, float pitch)
        {
            if (pool == null || pool.Length == 0) return;
            Play3D(pool[Random.Range(0, pool.Length)], pos, gain, pitch);
        }

        private void Play3D(AudioClip clip, Vector3 pos, float gain, float pitch)
        {
            if (clip == null || _sfxPool == null || SfxVolume <= 0.001f) return;

            var director = SettlementDirector.Instance;
            if (director != null && director.Fog != null && !director.Fog.IsPositionExplored(director.LocalFaction, pos))
            {
                return;
            }

            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam != null && Vector3.Distance(_mainCam.transform.position, pos) > AudioMaxDistance)
            {
                return;
            }

            AudioSource src = _sfxPool[_poolIdx];
            _poolIdx = (_poolIdx + 1) % _sfxPool.Length;
            src.transform.position = pos;
            src.pitch = pitch;
            src.volume = GetEffectiveSfxVolume(gain);
            src.clip = clip;
            src.Play();
        }

        public bool AuditSynthesizedClips(out int totalCount, out float minPeak, out float maxPeak, out string failedClip)
        {
            totalCount = _allClips.Count;
            minPeak = float.MaxValue;
            maxPeak = 0f;
            failedClip = "";

            for (int i = 0; i < _allClips.Count; i++)
            {
                AudioClip c = _allClips[i];
                if (c == null || c.samples == 0)
                {
                    failedClip = c != null ? c.name : "null";
                    return false;
                }
                int sampleStep = Mathf.Max(1, c.samples / 4000);
                float[] tmp = new float[c.samples];
                c.GetData(tmp, 0);
                float clipPeak = 0f;
                for (int s = 0; s < tmp.Length; s += sampleStep)
                {
                    float v = tmp[s];
                    if (!float.IsFinite(v))
                    {
                        failedClip = c.name;
                        return false;
                    }
                    float av = Mathf.Abs(v);
                    if (av > clipPeak) clipPeak = av;
                }
                if (clipPeak < minPeak) minPeak = clipPeak;
                if (clipPeak > maxPeak) maxPeak = clipPeak;
                if (clipPeak < 0.04f || clipPeak > 0.99f)
                {
                    failedClip = $"{c.name} (peak={clipPeak:F3})";
                    return false;
                }
            }
            return totalCount >= 25;
        }
    }
}
