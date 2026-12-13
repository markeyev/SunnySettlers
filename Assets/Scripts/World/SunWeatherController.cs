using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SunnySettlers.Core;

namespace SunnySettlers.World
{
    /// <summary>
    /// Snapshot of deterministic sun angle, sunlight tint, and sky/ambient fill at a match timestamp.
    /// </summary>
    public readonly struct SunWeatherState
    {
        public readonly float DayProgress;
        public readonly float PitchDegrees;
        public readonly float YawDegrees;
        public readonly Quaternion SunRotation;
        public readonly Color SunColor;
        public readonly float SunIntensity;
        public readonly float ShadowStrength;
        public readonly Color AmbientSky;
        public readonly Color AmbientEquator;
        public readonly Color AmbientGround;
        public readonly Color HorizonColor;
        public readonly Color SkySunColor;

        public SunWeatherState(
            float dayProgress,
            float pitchDegrees,
            float yawDegrees,
            Quaternion sunRotation,
            Color sunColor,
            float sunIntensity,
            float shadowStrength,
            Color ambientSky,
            Color ambientEquator,
            Color ambientGround,
            Color horizonColor,
            Color skySunColor)
        {
            DayProgress = dayProgress;
            PitchDegrees = pitchDegrees;
            YawDegrees = yawDegrees;
            SunRotation = sunRotation;
            SunColor = sunColor;
            SunIntensity = sunIntensity;
            ShadowStrength = shadowStrength;
            AmbientSky = ambientSky;
            AmbientEquator = ambientEquator;
            AmbientGround = ambientGround;
            HorizonColor = horizonColor;
            SkySunColor = skySunColor;
        }
    }

    /// <summary>
    /// Drives warm, pleasant East-to-West daytime sun movement across a match and casts
    /// drifting dappled shadows from invisible overhead clouds using a seamless URP light cookie.
    /// </summary>
    public class SunWeatherController : MonoBehaviour
    {
        public const float FullDaySweepSeconds = 1320f; // 22 minutes of 1x gameplay (11 min at 2x)
        public const float MinSunPitchDegrees = 22f;
        public const float MaxSunPitchDegrees = 45f;
        public const float EastYawDegrees = -74f;
        public const float WestYawDegrees = 74f;
        public const float CloudCookieGroundSize = 80f;
        public static readonly Vector2 CloudCookieWorldSize = new Vector2(CloudCookieGroundSize, CloudCookieGroundSize);
        public static readonly Vector2 CloudDriftVelocity = new Vector2(2.4f, 1.15f);

        private readonly struct CloudPuff
        {
            public readonly float U;
            public readonly float V;
            public readonly float RadiusX;
            public readonly float RadiusY;
            public readonly float CosA;
            public readonly float SinA;
            public readonly float Density;
            public readonly float Softness;

            public CloudPuff(float u, float v, float radiusX, float radiusY, float angleDeg, float density, float softness)
            {
                U = u;
                V = v;
                RadiusX = radiusX;
                RadiusY = radiusY;
                float rad = angleDeg * Mathf.Deg2Rad;
                CosA = Mathf.Cos(rad);
                SinA = Mathf.Sin(rad);
                Density = density;
                Softness = softness;
            }
        }

        // Nine varied cloud formations across a periodic [0, 1)^2 tile:
        // dense irregular cumulus banks, wind-stretched clouds, shallow wispy veils, and compact fair-weather puffs.
        private static readonly CloudPuff[] CloudPuffs =
        {
            // 1. Dense irregular cumulus bank (lower-left)
            new CloudPuff(0.17f, 0.21f, 0.088f, 0.072f, 18f, 0.96f, 0.28f),
            new CloudPuff(0.24f, 0.24f, 0.076f, 0.062f, -12f, 0.90f, 0.30f),
            new CloudPuff(0.12f, 0.17f, 0.075f, 0.044f, 32f, 0.56f, 0.42f),
            new CloudPuff(0.21f, 0.15f, 0.056f, 0.052f, 8f, 0.78f, 0.32f),

            // 2. Dense irregular cumulus bank (center-upper)
            new CloudPuff(0.52f, 0.56f, 0.095f, 0.078f, -22f, 0.98f, 0.26f),
            new CloudPuff(0.59f, 0.60f, 0.082f, 0.058f, 24f, 0.88f, 0.30f),
            new CloudPuff(0.45f, 0.53f, 0.068f, 0.064f, 10f, 0.82f, 0.34f),
            new CloudPuff(0.50f, 0.62f, 0.074f, 0.046f, -35f, 0.52f, 0.46f),

            // 3. Medium wind-stretched cloud (lower-right)
            new CloudPuff(0.76f, 0.22f, 0.105f, 0.046f, 26f, 0.68f, 0.38f),
            new CloudPuff(0.84f, 0.25f, 0.075f, 0.036f, 22f, 0.58f, 0.44f),
            new CloudPuff(0.69f, 0.19f, 0.065f, 0.034f, 30f, 0.48f, 0.48f),

            // 4. Medium wind-stretched cloud (mid-left)
            new CloudPuff(0.16f, 0.62f, 0.098f, 0.044f, 28f, 0.66f, 0.38f),
            new CloudPuff(0.22f, 0.65f, 0.064f, 0.048f, 18f, 0.72f, 0.36f),
            new CloudPuff(0.10f, 0.58f, 0.068f, 0.032f, 34f, 0.46f, 0.50f),

            // 5. Shallow wispy veil (center-lower)
            new CloudPuff(0.47f, 0.30f, 0.125f, 0.048f, 24f, 0.38f, 0.62f),
            new CloudPuff(0.55f, 0.33f, 0.088f, 0.036f, 20f, 0.32f, 0.68f),

            // 6. Shallow wispy veil (upper-right)
            new CloudPuff(0.82f, 0.76f, 0.118f, 0.056f, -18f, 0.42f, 0.58f),
            new CloudPuff(0.75f, 0.73f, 0.085f, 0.034f, 28f, 0.30f, 0.68f),

            // 7. Compact dense fair-weather puff (top-left)
            new CloudPuff(0.26f, 0.86f, 0.064f, 0.052f, 15f, 0.88f, 0.28f),
            new CloudPuff(0.30f, 0.88f, 0.046f, 0.042f, -20f, 0.74f, 0.34f),

            // 8. Compact medium fair-weather puff (right-mid)
            new CloudPuff(0.84f, 0.48f, 0.062f, 0.048f, 32f, 0.72f, 0.36f),
            new CloudPuff(0.89f, 0.50f, 0.048f, 0.036f, 18f, 0.58f, 0.42f),

            // 9. Compact shallow fair-weather puff (top-center)
            new CloudPuff(0.56f, 0.88f, 0.068f, 0.042f, 22f, 0.45f, 0.54f),
            new CloudPuff(0.61f, 0.90f, 0.050f, 0.032f, 12f, 0.36f, 0.60f),
        };

        private static readonly int SunDirPropId = Shader.PropertyToID("_SunDir");
        private static readonly int HorizonColorPropId = Shader.PropertyToID("_HorizonColor");
        private static readonly int SkySunColorPropId = Shader.PropertyToID("_SunColor");

        private static readonly Color MorningSunColor = new Color(1.00f, 0.88f, 0.68f, 1f);
        private static readonly Color MiddaySunColor = new Color(1.00f, 0.96f, 0.87f, 1f);
        private static readonly Color AfternoonSunColor = new Color(1.00f, 0.78f, 0.52f, 1f);

        private static readonly Color MorningHorizonColor = new Color(0.93f, 0.92f, 0.87f, 1f);
        private static readonly Color MiddayHorizonColor = new Color(0.84f, 0.94f, 0.99f, 1f);
        private static readonly Color AfternoonHorizonColor = new Color(0.96f, 0.85f, 0.72f, 1f);

        private static readonly Color MorningSkySunColor = new Color(1.00f, 0.90f, 0.70f, 1f);
        private static readonly Color MiddaySkySunColor = new Color(1.00f, 0.96f, 0.82f, 1f);
        private static readonly Color AfternoonSkySunColor = new Color(1.00f, 0.80f, 0.50f, 1f);

        private Light _sunLight;
        private UniversalAdditionalLightData _additionalLightData;
        private Material _skyboxMaterial;
        private Texture2D _ownedCookieTex;
        private float _cloudDriftSeconds;
        private bool _previewHoldOverride;

        public Light BoundSunLight => _sunLight;
        public Texture2D CloudCookieTexture => _ownedCookieTex;

        public void Bind(Light sunLight, Material skyboxMaterial = null, bool ensureCloudCookie = true)
        {
            _sunLight = sunLight;
            _additionalLightData = sunLight != null ? sunLight.GetUniversalAdditionalLightData() : null;
            _skyboxMaterial = skyboxMaterial != null ? skyboxMaterial : RenderSettings.skybox;

            if (ensureCloudCookie && _sunLight != null)
            {
                EnsureCloudCookieAssigned();
            }
        }

        public void SetPreviewHoldOverride(bool hold)
        {
            _previewHoldOverride = hold;
        }

        public void EnsureCloudCookieAssigned()
        {
            if (_sunLight == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            if (_ownedCookieTex == null)
            {
                _ownedCookieTex = CreateCloudShadowCookieTexture(256);
                _ownedCookieTex.hideFlags = HideFlags.DontSave;
            }

            _sunLight.cookie = _ownedCookieTex;
            _sunLight.cookieSize = CloudCookieWorldSize.x;

            if (_additionalLightData == null)
                _additionalLightData = _sunLight.GetUniversalAdditionalLightData();

            if (_additionalLightData != null)
            {
                _additionalLightData.lightCookieSize = CloudCookieWorldSize;
            }
        }

        public void ApplyAtTime(float matchElapsedSeconds, float cloudDriftSeconds)
        {
            if (_sunLight == null)
                return;

            SunWeatherState state = EvaluateSunState(matchElapsedSeconds);

            _sunLight.transform.rotation = state.SunRotation;
            _sunLight.color = state.SunColor;
            _sunLight.intensity = state.SunIntensity;
            _sunLight.shadowStrength = state.ShadowStrength;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = state.AmbientSky;
            RenderSettings.ambientEquatorColor = state.AmbientEquator;
            RenderSettings.ambientGroundColor = state.AmbientGround;

            Material sky = _skyboxMaterial != null ? _skyboxMaterial : RenderSettings.skybox;
            if (sky != null)
            {
                // Direction points from world origin up toward the sun disc in skybox shader
                Vector3 toSunDir = -_sunLight.transform.forward;
                if (sky.HasProperty(SunDirPropId))
                    sky.SetVector(SunDirPropId, new Vector4(toSunDir.x, toSunDir.y, toSunDir.z, 0f));
                if (sky.HasProperty(HorizonColorPropId))
                    sky.SetColor(HorizonColorPropId, state.HorizonColor);
                if (sky.HasProperty(SkySunColorPropId))
                    sky.SetColor(SkySunColorPropId, state.SkySunColor);
            }

            if (_additionalLightData != null && _sunLight.cookie != null)
            {
                // Compensate directional cookie Y foreshortening at shallow sun pitch so clouds stay 1:1 round
                float sinPitch = Mathf.Max(0.25f, Mathf.Sin(state.PitchDegrees * Mathf.Deg2Rad));
                Vector2 cookieSize = new Vector2(CloudCookieGroundSize, CloudCookieGroundSize * sinPitch);
                _additionalLightData.lightCookieSize = cookieSize;
                float u = Mathf.Repeat(CloudDriftVelocity.x * cloudDriftSeconds / CloudCookieGroundSize, 1f);
                float v = Mathf.Repeat(CloudDriftVelocity.y * cloudDriftSeconds / CloudCookieGroundSize, 1f);
                _additionalLightData.lightCookieOffset = new Vector2(u * cookieSize.x, v * cookieSize.y);
            }
        }

        /// <summary>
        /// Evaluates deterministic East -> West daytime sun orientation and warm daylight colors.
        /// Stays strictly above the horizon (minimum 26 deg pitch) and never enters night.
        /// </summary>
        public static SunWeatherState EvaluateSunState(float matchElapsedSeconds)
        {
            float t = Mathf.Clamp01(Mathf.Max(0f, matchElapsedSeconds) / FullDaySweepSeconds);
            float arch = Mathf.Sin(t * Mathf.PI);

            float pitch = Mathf.Lerp(MinSunPitchDegrees, MaxSunPitchDegrees, arch);
            float yaw = Mathf.Lerp(EastYawDegrees, WestYawDegrees, t);
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

            Color sunColor;
            Color horizonColor;
            Color skySunColor;
            if (t <= 0.5f)
            {
                float k = t * 2f;
                sunColor = Color.Lerp(MorningSunColor, MiddaySunColor, k);
                horizonColor = Color.Lerp(MorningHorizonColor, MiddayHorizonColor, k);
                skySunColor = Color.Lerp(MorningSkySunColor, MiddaySkySunColor, k);
            }
            else
            {
                float k = (t - 0.5f) * 2f;
                sunColor = Color.Lerp(MiddaySunColor, AfternoonSunColor, k);
                horizonColor = Color.Lerp(MiddayHorizonColor, AfternoonHorizonColor, k);
                skySunColor = Color.Lerp(MiddaySkySunColor, AfternoonSkySunColor, k);
            }

            float intensity = Mathf.Lerp(1.36f, 1.48f, arch);
            float shadowStrength = Mathf.Lerp(0.80f, 0.78f, arch);

            Color ambientSky = Color.Lerp(new Color(0.55f, 0.71f, 0.92f, 1f), Palette.AmbientSky, arch);
            Color ambientEquator = Color.Lerp(new Color(0.89f, 0.80f, 0.65f, 1f), Palette.AmbientEquator, arch);
            Color ambientGround = Color.Lerp(new Color(0.37f, 0.29f, 0.21f, 1f), Palette.AmbientGround, arch);

            return new SunWeatherState(
                t,
                pitch,
                yaw,
                rotation,
                sunColor,
                intensity,
                shadowStrength,
                ambientSky,
                ambientEquator,
                ambientGround,
                horizonColor,
                skySunColor);
        }

        /// <summary>
        /// Creates a seamlessly tileable linear RGB directional light cookie representing
        /// soft overhead cumulus cloud shadows drifting over sunny meadows.
        /// </summary>
        public static Texture2D CreateCloudShadowCookieTexture(int resolution = 256)
        {
            int size = Mathf.Clamp(resolution, 64, 512);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "CloudShadowCookie_Runtime",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            Color sunlit = Color.white;
            Color cloudShade = new Color(0.14f, 0.19f, 0.30f, 1f);

            float invSize = 1f / size;
            for (int y = 0; y < size; y++)
            {
                float v = y * invSize;
                int row = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = x * invSize;

                    // 3-octave periodic FBM domain warp gives organic billowing and wispy silhouettes with zero seam
                    float warpU = (PeriodicValueNoise(u, v, 3, 17) * 0.55f + PeriodicValueNoise(u, v, 6, 53) * 0.30f + PeriodicValueNoise(u, v, 12, 83) * 0.15f - 0.5f) * 0.084f;
                    float warpV = (PeriodicValueNoise(u, v, 3, 109) * 0.55f + PeriodicValueNoise(u, v, 6, 197) * 0.30f + PeriodicValueNoise(u, v, 12, 241) * 0.15f - 0.5f) * 0.084f;
                    float wu = Mathf.Repeat(u + warpU, 1f);
                    float wv = Mathf.Repeat(v + warpV, 1f);

                    // Optical union across varied puffs (dense cumulus cores + elongated wisps + compact puffs)
                    float clearTransmittance = 1f;
                    for (int i = 0; i < CloudPuffs.Length; i++)
                    {
                        CloudPuff puff = CloudPuffs[i];
                        float dx = wu - puff.U;
                        dx -= Mathf.Round(dx);
                        float dy = wv - puff.V;
                        dy -= Mathf.Round(dy);

                        float lx = dx * puff.CosA + dy * puff.SinA;
                        float ly = -dx * puff.SinA + dy * puff.CosA;
                        float nx = lx / puff.RadiusX;
                        float ny = ly / puff.RadiusY;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);

                        float puffMask = (1f - SmoothStep01(1f - puff.Softness, 1f + puff.Softness * 0.45f, r)) * puff.Density;
                        clearTransmittance *= (1f - puffMask);
                    }

                    float cloudMask = Mathf.Clamp01(1f - clearTransmittance);
                    if (cloudMask > 0.001f)
                    {
                        float detailNoise = PeriodicValueNoise(u, v, 6, 311) * 0.65f + PeriodicValueNoise(u, v, 12, 409) * 0.35f;
                        cloudMask = Mathf.Clamp01(cloudMask * Mathf.Lerp(0.78f, 1.12f, detailNoise));
                    }

                    Color c = Color.Lerp(sunlit, cloudShade, cloudMask);

                    byte rByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f);
                    byte gByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f);
                    byte bByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f);
                    byte aByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - cloudMask * 0.86f) * 255f);
                    pixels[row + x] = new Color32(rByte, gByte, bByte, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private void Update()
        {
            if (_previewHoldOverride || _sunLight == null || !_sunLight.enabled)
                return;

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            GameManager gm = GameManager.Instance;
            if (gm != null && gm.IsDedicatedServer)
                return;

            float elapsed;
            if (gm != null && gm.State == GameState.Playing)
            {
                elapsed = gm.MatchElapsedSeconds;
                _cloudDriftSeconds += Time.deltaTime;
            }
            else
            {
                // Pleasant mid-morning diorama look on title screen while clouds continue drifting gently
                elapsed = 190f;
                _cloudDriftSeconds += Time.unscaledDeltaTime;
            }

            ApplyAtTime(elapsed, _cloudDriftSeconds);
        }

        private void OnDestroy()
        {
            if (_ownedCookieTex == null)
                return;

            if (_sunLight != null && _sunLight.cookie == _ownedCookieTex)
                _sunLight.cookie = null;

            if (Application.isPlaying)
                Destroy(_ownedCookieTex);
            else
                DestroyImmediate(_ownedCookieTex);

            _ownedCookieTex = null;
        }

        private static float PeriodicValueNoise(float u, float v, int period, int seed)
        {
            float gx = u * period;
            float gy = v * period;

            int x0 = Mathf.FloorToInt(gx);
            int y0 = Mathf.FloorToInt(gy);
            float tx = gx - x0;
            float ty = gy - y0;

            float sx = tx * tx * (3f - 2f * tx);
            float sy = ty * ty * (3f - 2f * ty);

            int ix0 = WrapMod(x0, period);
            int ix1 = WrapMod(x0 + 1, period);
            int iy0 = WrapMod(y0, period);
            int iy1 = WrapMod(y0 + 1, period);

            float c00 = Hash01(ix0, iy0, seed);
            float c10 = Hash01(ix1, iy0, seed);
            float c01 = Hash01(ix0, iy1, seed);
            float c11 = Hash01(ix1, iy1, seed);

            float nx0 = Mathf.Lerp(c00, c10, sx);
            float nx1 = Mathf.Lerp(c01, c11, sx);
            return Mathf.Lerp(nx0, nx1, sy);
        }

        private static int WrapMod(int value, int period)
        {
            int m = value % period;
            return m < 0 ? m + period : m;
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
