using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.CameraRig;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.World;

namespace SunnySettlers.Audio
{
    /// <summary>
    /// Complete procedural audio controller providing medieval D Dorian peace music (automatically silenced during combat),
    /// spatially tracked nature ambience (river, forest wind, birds, battle clamor), and camera-distance-attenuated 3D foley.
    /// </summary>
    public class ToyAudioManager : MonoBehaviour
    {
        public static ToyAudioManager Instance { get; private set; }

        public const float AudioMinDistance = 10f;
        public const float AudioMaxDistance = 85f;

        public float MusicVolume { get; private set; } = 0.65f;
        public float SfxVolume { get; private set; } = 0.85f;
        public bool IsMusicSilencedForCombat => _musicCombatFade <= 0.01f;
        public float CurrentMusicGain => _musicSource != null ? _musicSource.volume : 0f;
        public float CurrentBattleAmbientVolume => _battleAmbientSource != null ? _battleAmbientSource.volume : 0f;
        public float CurrentRiverAmbientVolume => _riverAmbientSource != null ? _riverAmbientSource.volume : 0f;
        public float CurrentForestWindVolume => _forestWindSource != null ? _forestWindSource.volume : 0f;

        private AudioSource _uiSource;
        private AudioSource _musicSource;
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
        private AudioClip _clipShieldParry;
        private AudioClip[] _clipsWarScream;
        private AudioClip _clipSoldierDefeat;
        private AudioClip _clipSiegeImpact;
        private AudioClip _clipBuildingCollapse;
        private AudioClip[] _clipsHammer;
        private AudioClip _clipSaw;
        private AudioClip _clipAxe;
        private AudioClip _clipTreeFall;
        private AudioClip _clipPickaxe;
        private AudioClip _clipStoneCrumble;
        private AudioClip _clipBow;
        private AudioClip _clipArrowHit;
        private AudioClip _clipFarmScythe;
        private AudioClip _clipFishingCast;
        private AudioClip _clipFishingReel;
        private AudioClip _clipPickup;
        private AudioClip _clipUiClick;
        private AudioClip _clipBlueprint;
        private AudioClip _clipHorn;
        private AudioClip _clipBuildDone;
        private AudioClip _clipZoneDiscovered;
        private AudioClip _clipRefund;
        private AudioClip _clipVictory;
        private AudioClip _clipDefeat;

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
            _clipRiverLoop = Register(ProceduralSfxSynthesizer.CreateRiverFlowLoop(5.0f));
            _clipWindLoop = Register(ProceduralSfxSynthesizer.CreateForestWindLoop(6.0f));
            _clipBattleLoop = Register(ProceduralSfxSynthesizer.CreateBattleAmbianceLoop(4.5f));

            _clipsBird = RegisterAll(ProceduralSfxSynthesizer.CreateBirdChirpVariations());
            _clipsSword = RegisterAll(ProceduralSfxSynthesizer.CreateSwordClashVariations());
            _clipShieldParry = Register(ProceduralSfxSynthesizer.CreateShieldParry());
            _clipsWarScream = RegisterAll(ProceduralSfxSynthesizer.CreateWarScreamVariations());
            _clipSoldierDefeat = Register(ProceduralSfxSynthesizer.CreateSoldierDefeat());
            _clipSiegeImpact = Register(ProceduralSfxSynthesizer.CreateSiegeImpact());
            _clipBuildingCollapse = Register(ProceduralSfxSynthesizer.CreateBuildingCollapse());

            _clipsHammer = RegisterAll(ProceduralSfxSynthesizer.CreateBuilderHammerVariations());
            _clipSaw = Register(ProceduralSfxSynthesizer.CreateBuilderSaw());
            _clipAxe = Register(ProceduralSfxSynthesizer.CreateAxeChop());
            _clipTreeFall = Register(ProceduralSfxSynthesizer.CreateTreeFall());
            _clipPickaxe = Register(ProceduralSfxSynthesizer.CreatePickaxeMine());
            _clipStoneCrumble = Register(ProceduralSfxSynthesizer.CreateStoneCrumble());
            _clipBow = Register(ProceduralSfxSynthesizer.CreateBowShot());
            _clipArrowHit = Register(ProceduralSfxSynthesizer.CreateArrowHit());
            _clipFarmScythe = Register(ProceduralSfxSynthesizer.CreateFarmScythe());
            _clipFishingCast = Register(ProceduralSfxSynthesizer.CreateFishingCast());
            _clipFishingReel = Register(ProceduralSfxSynthesizer.CreateFishingReel());
            _clipPickup = Register(ProceduralSfxSynthesizer.CreateDeliveryPickup());

            _clipUiClick = Register(ProceduralSfxSynthesizer.CreateUiClick());
            _clipBlueprint = Register(ProceduralSfxSynthesizer.CreateBlueprintPlace());
            _clipHorn = Register(ProceduralSfxSynthesizer.CreateWarHorn());
            _clipBuildDone = Register(ProceduralSfxSynthesizer.CreateBuildComplete());
            _clipZoneDiscovered = Register(ProceduralSfxSynthesizer.CreateZoneDiscovered());
            _clipRefund = Register(ProceduralSfxSynthesizer.CreateRefundChime());
            _clipVictory = Register(ProceduralSfxSynthesizer.CreateVictoryFanfare());
            _clipDefeat = Register(ProceduralSfxSynthesizer.CreateDefeatHorn());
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
            if (_musicSource != null && _clipMedievalMusic != null)
            {
                _musicSource.clip = _clipMedievalMusic;
                _musicSource.Play();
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
                float gain = _musicCombatFade <= 0.01f ? 0f : MusicVolume * 0.44f * duck * _musicCombatFade * _musicEndFade;
                _musicSource.volume = gain;
            }
            if (_uiSource != null)
            {
                _uiSource.volume = GetEffectiveSfxVolume(0.75f);
            }
            if (_riverAmbientSource != null)
            {
                _riverAmbientSource.volume = GetEffectiveSfxVolume(0.28f * duck);
            }
            if (_forestWindSource != null)
            {
                float densityScale = Mathf.Lerp(0.35f, 1.0f, Mathf.Clamp01(_localTreeCount / 7f));
                _forestWindSource.volume = GetEffectiveSfxVolume(0.24f * densityScale * duck);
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
            float udt = Time.unscaledDeltaTime;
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

        private Vector3 GetCameraFocusPoint()
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_camController == null && _mainCam != null) _camController = _mainCam.GetComponent<DioramaCameraController>();
            if (_camController != null) return _camController.FocusPoint;
            return _mainCam != null ? new Vector3(_mainCam.transform.position.x, 0f, _mainCam.transform.position.z) : Vector3.zero;
        }

        // Public SFX playback API
        public void PlayUiClick() => Play2D(_clipUiClick, 0.65f);
        public void PlayPickupBlip(Vector3 pos) => Play3D(_clipPickup, pos, 0.42f, Random.Range(0.92f, 1.08f));
        public void PlayPlaceBlueprint(Vector3 pos) => Play3D(_clipBlueprint, pos, 0.56f, 1f);
        public void PlayHammer(Vector3 pos) => Play3DVariation(_clipsHammer, pos, 0.52f, Random.Range(0.92f, 1.12f));
        public void PlaySaw(Vector3 pos) => Play3D(_clipSaw, pos, 0.34f, Random.Range(0.95f, 1.08f));
        public void PlayAxeChop(Vector3 pos) => Play3D(_clipAxe, pos, 0.54f, Random.Range(0.90f, 1.10f));
        public void PlayTreeFall(Vector3 pos) => Play3D(_clipTreeFall, pos, 0.58f, Random.Range(0.94f, 1.06f));
        public void PlayPickaxe(Vector3 pos) => Play3D(_clipPickaxe, pos, 0.48f, Random.Range(0.92f, 1.12f));
        public void PlayStoneCrumble(Vector3 pos) => Play3D(_clipStoneCrumble, pos, 0.55f, Random.Range(0.94f, 1.06f));
        public void PlayBowTwang(Vector3 pos) => Play3D(_clipBow, pos, 0.52f, Random.Range(0.95f, 1.06f));
        public void PlayArrowHit(Vector3 pos) => Play3D(_clipArrowHit, pos, 0.44f, Random.Range(0.92f, 1.08f));
        public void PlayFarmSwish(Vector3 pos) => Play3D(_clipFarmScythe, pos, 0.40f, Random.Range(0.92f, 1.10f));
        public void PlayFishingCast(Vector3 pos) => Play3D(_clipFishingCast, pos, 0.48f, Random.Range(0.94f, 1.06f));
        public void PlayFishingReel(Vector3 pos) => Play3D(_clipFishingReel, pos, 0.48f, Random.Range(0.92f, 1.08f));
        public void PlayWaterSplash(Vector3 pos) => PlayFishingReel(pos);
        public void PlayBirdChirp(Vector3 pos) => Play3DVariation(_clipsBird, pos, 0.34f, Random.Range(0.92f, 1.12f));

        public void PlaySwordClash(Vector3 pos)
        {
            if (Time.unscaledTime - _lastSwordTime < 0.08f) return;
            _lastSwordTime = Time.unscaledTime;
            Play3DVariation(_clipsSword, pos, 0.58f, Random.Range(0.90f, 1.14f));
        }

        public void PlayShieldParry(Vector3 pos) => Play3D(_clipShieldParry, pos, 0.52f, Random.Range(0.92f, 1.08f));

        public void PlayWarScream(Vector3 pos)
        {
            if (Time.unscaledTime - _lastScreamTime < 0.45f) return;
            _lastScreamTime = Time.unscaledTime;
            Play3DVariation(_clipsWarScream, pos, 0.52f, Random.Range(0.90f, 1.10f));
        }

        public void PlaySoldierDefeat(Vector3 pos) => Play3D(_clipSoldierDefeat, pos, 0.56f, Random.Range(0.92f, 1.06f));
        public void PlaySiegeImpact(Vector3 pos) => Play3D(_clipSiegeImpact, pos, 0.62f, Random.Range(0.92f, 1.08f));
        public void PlayBuildingCollapse(Vector3 pos) => Play3D(_clipBuildingCollapse, pos, 0.72f, Random.Range(0.95f, 1.05f));

        public void PlayWarHorn(Vector3 pos)
        {
            var director = SettlementDirector.Instance;
            if (director != null && director.Fog != null && !director.Fog.IsPositionExplored(director.LocalFaction, pos)) return;
            Play2D(_clipHorn, 0.66f);
        }
        public void PlayBuildComplete(Vector3 pos) => Play2D(_clipBuildDone, 0.58f);
        public void PlayZoneDiscovered(Vector3 pos) => Play2D(_clipZoneDiscovered, 0.55f);
        public void PlayRefundChime(Vector3 pos) => Play2D(_clipRefund, 0.60f);
        public void PlayVictoryFanfare() => Play2D(_clipVictory, 0.76f);
        public void PlayDefeatHorn() => Play2D(_clipDefeat, 0.74f);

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
