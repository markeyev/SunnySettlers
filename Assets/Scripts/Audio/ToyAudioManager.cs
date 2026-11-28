using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Audio
{
    /// <summary>
    /// Procedural PCM audio synthesizer & gain-routed sound manager with 5ms fade envelopes
    /// and pause-time ducking so the game always sounds warm, tactile, and alive.
    /// </summary>
    public class ToyAudioManager : MonoBehaviour
    {
        public static ToyAudioManager Instance { get; private set; }

        public float MusicVolume { get; private set; } = 0.65f;
        public float SfxVolume { get; private set; } = 0.85f;

        private AudioSource _uiSource;
        private AudioSource _ambientSource;
        private AudioSource[] _sfxPool;
        private int _poolIdx;
        private bool _isDucked;

        private AudioClip _clipUiClick;
        private AudioClip _clipPickup;
        private AudioClip _clipBlueprint;
        private AudioClip _clipHammer;
        private AudioClip _clipSaw;
        private AudioClip _clipAxe;
        private AudioClip _clipPickaxe;
        private AudioClip _clipBow;
        private AudioClip _clipSword;
        private AudioClip _clipHorn;
        private AudioClip _clipBuildDone;
        private AudioClip _clipRefund;
        private AudioClip _clipVictory;
        private AudioClip _clipDefeat;
        private AudioClip _clipSplash;
        private AudioClip _clipSwish;
        private AudioClip _clipAmbient;

        private void Awake()
        {
            Instance = this;
            EnsureListener();
            BuildSources();
            SynthesizeAllClips();
            StartAmbientBed();
        }

        private void EnsureListener()
        {
            if (FindAnyObjectByType<AudioListener>() == null && Camera.main != null)
            {
                Camera.main.gameObject.AddComponent<AudioListener>();
            }
        }

        private void BuildSources()
        {
            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.spatialBlend = 0f;
            _uiSource.playOnAwake = false;

            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.spatialBlend = 0f;
            _ambientSource.loop = true;
            _ambientSource.playOnAwake = false;

            _sfxPool = new AudioSource[10];
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                var go = new GameObject($"SfxVoice_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.spatialBlend = 0.85f;
                src.minDistance = 8f;
                src.maxDistance = 65f;
                src.playOnAwake = false;
                _sfxPool[i] = src;
            }
        }

        private void SynthesizeAllClips()
        {
            _clipUiClick = CreateNoiseClick("SFX_UiClick", 0.028f, 0.25f);
            _clipPickup = CreateToneSweep("SFX_Pickup", 760f, 1180f, 0.09f, 0.28f);
            _clipBlueprint = CreateToneSweep("SFX_Blueprint", 420f, 640f, 0.11f, 0.30f);
            _clipHammer = CreatePercussion("SFX_Hammer", 190f, 0.075f, 0.36f);
            _clipSaw = CreateNoiseSweep("SFX_Saw", 0.14f, 0.16f);
            _clipAxe = CreatePercussion("SFX_Axe", 145f, 0.09f, 0.35f);
            _clipPickaxe = CreateToneSweep("SFX_Pickaxe", 1650f, 920f, 0.10f, 0.24f);
            _clipBow = CreateToneSweep("SFX_Bow", 520f, 240f, 0.14f, 0.32f);
            _clipSword = CreateToneSweep("SFX_Sword", 1420f, 780f, 0.11f, 0.30f);
            _clipHorn = CreateTriad("SFX_WarHorn", new[] { 220f, 277.18f, 329.63f }, 0.22f, 0.28f);
            _clipBuildDone = CreateTriad("SFX_BuildComplete", new[] { 523.25f, 659.25f, 783.99f }, 0.13f, 0.32f);
            _clipRefund = CreateTriad("SFX_Refund", new[] { 659.25f, 523.25f, 783.99f }, 0.14f, 0.28f);
            _clipVictory = CreateTriad("SFX_Victory", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.16f, 0.36f);
            _clipDefeat = CreateTriad("SFX_Defeat", new[] { 349.23f, 311.13f, 261.63f }, 0.22f, 0.34f);
            _clipSplash = CreateNoiseSweep("SFX_Splash", 0.18f, 0.22f);
            _clipSwish = CreateNoiseSweep("SFX_Swish", 0.13f, 0.16f);
            _clipAmbient = CreateSunnyMeadowBed("AMB_Meadow", 5.0f);
        }

        private void StartAmbientBed()
        {
            if (_ambientSource != null && _clipAmbient != null)
            {
                _ambientSource.clip = _clipAmbient;
                RefreshVolumes();
                _ambientSource.Play();
            }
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
            return MusicVolume * 0.24f * duck;
        }

        public float GetEffectiveSfxVolume(float baseGain = 1f)
        {
            return SfxVolume * baseGain;
        }

        private void RefreshVolumes()
        {
            if (_ambientSource != null)
            {
                _ambientSource.volume = GetEffectiveAmbientVolume();
            }
            if (_uiSource != null)
            {
                _uiSource.volume = GetEffectiveSfxVolume(0.75f);
            }
        }

        public void PlayUiClick() => Play2D(_clipUiClick, 0.65f);
        public void PlayPickupBlip(Vector3 pos) => Play3D(_clipPickup, pos, 0.45f, Random.Range(0.92f, 1.08f));
        public void PlayPlaceBlueprint(Vector3 pos) => Play3D(_clipBlueprint, pos, 0.60f, 1f);
        public void PlayHammer(Vector3 pos) => Play3D(_clipHammer, pos, 0.48f, Random.Range(0.92f, 1.12f));
        public void PlaySaw(Vector3 pos) => Play3D(_clipSaw, pos, 0.30f, Random.Range(0.95f, 1.08f));
        public void PlayAxeChop(Vector3 pos) => Play3D(_clipAxe, pos, 0.52f, Random.Range(0.90f, 1.10f));
        public void PlayPickaxe(Vector3 pos) => Play3D(_clipPickaxe, pos, 0.45f, Random.Range(0.92f, 1.12f));
        public void PlayBowTwang(Vector3 pos) => Play3D(_clipBow, pos, 0.55f, Random.Range(0.95f, 1.06f));
        public void PlaySwordClash(Vector3 pos) => Play3D(_clipSword, pos, 0.55f, Random.Range(0.90f, 1.15f));
        public void PlayWarHorn(Vector3 pos) => Play2D(_clipHorn, 0.70f);
        public void PlayBuildComplete(Vector3 pos) => Play2D(_clipBuildDone, 0.62f);
        public void PlayRefundChime(Vector3 pos) => Play2D(_clipRefund, 0.65f);
        public void PlayVictoryFanfare() => Play2D(_clipVictory, 0.80f);
        public void PlayDefeatHorn() => Play2D(_clipDefeat, 0.78f);
        public void PlayWaterSplash(Vector3 pos) => Play3D(_clipSplash, pos, 0.42f, Random.Range(0.88f, 1.16f));
        public void PlayFarmSwish(Vector3 pos) => Play3D(_clipSwish, pos, 0.34f, Random.Range(0.92f, 1.12f));

        private void Play2D(AudioClip clip, float gain)
        {
            if (clip == null || _uiSource == null || SfxVolume <= 0.001f) return;
            _uiSource.volume = GetEffectiveSfxVolume(gain);
            _uiSource.PlayOneShot(clip, 1f);
        }

        private void Play3D(AudioClip clip, Vector3 pos, float gain, float pitch)
        {
            if (clip == null || _sfxPool == null || SfxVolume <= 0.001f) return;
            AudioSource src = _sfxPool[_poolIdx];
            _poolIdx = (_poolIdx + 1) % _sfxPool.Length;
            src.transform.position = pos;
            src.pitch = pitch;
            src.volume = GetEffectiveSfxVolume(gain);
            src.clip = clip;
            src.Play();
        }

        private static AudioClip CreateToneSweep(string name, float f0, float f1, float dur, float amp)
        {
            const int sr = 44100;
            int n = Mathf.Max(64, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            float phase = 0f;
            int fade = Mathf.Min(n / 4, Mathf.RoundToInt(sr * 0.005f));

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(f0, f1, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float env = (1f - t) * (1f - t);
                if (i < fade) env *= (float)i / fade;
                if (i > n - fade) env *= (float)(n - i) / fade;
                data[i] = Mathf.Sin(phase) * amp * env;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreatePercussion(string name, float baseFreq, float dur, float amp)
        {
            const int sr = 44100;
            int n = Mathf.Max(64, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            float phase = 0f;
            int fade = Mathf.Min(n / 4, Mathf.RoundToInt(sr * 0.005f));

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(baseFreq * 1.8f, baseFreq * 0.7f, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float env = Mathf.Exp(-t * 8f);
                if (i < fade) env *= (float)i / fade;
                float knock = Mathf.Sin(phase) * 0.75f + (Random.value * 2f - 1f) * 0.25f * Mathf.Exp(-t * 16f);
                data[i] = knock * amp * env;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseClick(string name, float dur, float amp)
        {
            const int sr = 44100;
            int n = Mathf.Max(64, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            float lp = 0f;
            int fade = Mathf.Min(n / 4, Mathf.RoundToInt(sr * 0.004f));
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float raw = Random.value * 2f - 1f;
                lp = Mathf.Lerp(lp, raw, 0.35f);
                float env = 1f - t;
                if (i < fade) env *= (float)i / fade;
                data[i] = lp * amp * env;
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseSweep(string name, float dur, float amp)
        {
            const int sr = 44100;
            int n = Mathf.Max(64, Mathf.RoundToInt(sr * dur));
            float[] data = new float[n];
            int fade = Mathf.RoundToInt(sr * 0.006f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI);
                if (i < fade) env *= (float)i / fade;
                data[i] = (Random.value * 2f - 1f) * amp * env * (0.6f + 0.4f * Mathf.Sin(t * 25f));
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTriad(string name, float[] freqs, float noteDur, float amp)
        {
            const int sr = 44100;
            int noteSamples = Mathf.RoundToInt(sr * noteDur);
            int total = noteSamples * freqs.Length;
            float[] data = new float[total];
            int fade = Mathf.RoundToInt(sr * 0.006f);

            for (int k = 0; k < freqs.Length; k++)
            {
                float f = freqs[k];
                float phase = 0f;
                int start = k * noteSamples;
                for (int i = 0; i < noteSamples; i++)
                {
                    float t = (float)i / noteSamples;
                    phase += (2f * Mathf.PI * f) / sr;
                    float env = Mathf.Exp(-t * 2.2f);
                    if (i < fade) env *= (float)i / fade;
                    if (i > noteSamples - fade) env *= (float)(noteSamples - i) / fade;
                    float wave = Mathf.Sin(phase) * 0.8f + Mathf.Sin(phase * 2f) * 0.2f;
                    data[start + i] = wave * amp * env;
                }
            }

            AudioClip clip = AudioClip.Create(name, total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSunnyMeadowBed(string name, float dur)
        {
            const int sr = 44100;
            int n = Mathf.RoundToInt(sr * dur);
            float[] data = new float[n];
            float brown = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float white = (Random.value * 2f - 1f) * 0.04f;
                brown = Mathf.Clamp(brown * 0.992f + white, -0.35f, 0.35f);
                float warmPad = Mathf.Sin(2f * Mathf.PI * 196f * (i / (float)sr)) * 0.04f * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t));
                float loopFade = Mathf.Sin(Mathf.PI * t);
                float edge = Mathf.Min(1f, Mathf.Min(i, n - 1 - i) / (sr * 0.05f));
                data[i] = (brown * 0.55f + warmPad) * (0.5f + 0.5f * loopFade) * edge;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
