using NUnit.Framework;
using SunnySettlers.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SunnySettlers.Tests.EditMode
{
    public class SunWeatherTests
    {
        [Test]
        public void EvaluateSunState_SweepsEastToWest_AndNeverEntersNight()
        {
            SunWeatherState morning = SunWeatherController.EvaluateSunState(0f);
            SunWeatherState midday = SunWeatherController.EvaluateSunState(SunWeatherController.FullDaySweepSeconds * 0.5f);
            SunWeatherState afternoon = SunWeatherController.EvaluateSunState(SunWeatherController.FullDaySweepSeconds);
            SunWeatherState overtime = SunWeatherController.EvaluateSunState(3600f);

            Assert.AreEqual(0f, morning.DayProgress, 0.001f);
            Assert.AreEqual(SunWeatherController.EastYawDegrees, morning.YawDegrees, 0.01f);
            Assert.AreEqual(SunWeatherController.MinSunPitchDegrees, morning.PitchDegrees, 0.01f);

            Assert.AreEqual(0.5f, midday.DayProgress, 0.001f);
            Assert.AreEqual(0f, midday.YawDegrees, 0.01f);
            Assert.AreEqual(SunWeatherController.MaxSunPitchDegrees, midday.PitchDegrees, 0.01f);
            Assert.Greater(midday.SunIntensity, morning.SunIntensity);

            Assert.AreEqual(1f, afternoon.DayProgress, 0.001f);
            Assert.AreEqual(SunWeatherController.WestYawDegrees, afternoon.YawDegrees, 0.01f);
            Assert.AreEqual(SunWeatherController.MinSunPitchDegrees, afternoon.PitchDegrees, 0.01f);
            Assert.Greater(afternoon.SunColor.r, afternoon.SunColor.b);

            Assert.AreEqual(1f, overtime.DayProgress, 0.001f);
            Assert.GreaterOrEqual(overtime.PitchDegrees, SunWeatherController.MinSunPitchDegrees);
            Assert.GreaterOrEqual(overtime.SunIntensity, 1.25f);
        }

        [Test]
        public void CreateCloudShadowCookieTexture_IsSeamless_AndHasVariedDensities()
        {
            Texture2D tex = SunWeatherController.CreateCloudShadowCookieTexture(256);
            try
            {
                Assert.AreEqual(256, tex.width);
                Assert.AreEqual(256, tex.height);
                Assert.AreEqual(TextureWrapMode.Repeat, tex.wrapMode);
                Assert.AreEqual(FilterMode.Bilinear, tex.filterMode);

                Color[] pixels = tex.GetPixels();
                for (int y = 0; y < 256; y++)
                {
                    Color left = pixels[y * 256];
                    Color right = pixels[y * 256 + 255];
                    Assert.Less(Mathf.Abs(left.r - right.r), 0.06f, $"Horizontal seam mismatch at row {y}");
                }

                for (int x = 0; x < 256; x++)
                {
                    Color bottom = pixels[x];
                    Color top = pixels[255 * 256 + x];
                    Assert.Less(Mathf.Abs(bottom.r - top.r), 0.06f, $"Vertical seam mismatch at col {x}");
                }

                bool hasSunlit = false;
                bool hasShallowCloud = false;
                bool hasDenseCloud = false;
                for (int i = 0; i < pixels.Length; i++)
                {
                    float r = pixels[i].r;
                    if (r > 0.98f) hasSunlit = true;
                    else if (r >= 0.40f && r <= 0.80f) hasShallowCloud = true;
                    else if (r < 0.35f) hasDenseCloud = true;
                }

                Assert.IsTrue(hasSunlit, "Cookie must preserve bright sunlit openings");
                Assert.IsTrue(hasShallowCloud, "Cookie must include shallow wispy cloud densities");
                Assert.IsTrue(hasDenseCloud, "Cookie must include dense cumulus shadow cores");
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void ApplyAtTime_AssignsCookie_CompensatesPitch_AndAdvancesDriftOffset()
        {
            var lightGo = new GameObject("TestSunLight");
            var weatherGo = new GameObject("TestWeatherController");
            try
            {
                Light light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                SunWeatherController weather = weatherGo.AddComponent<SunWeatherController>();
                weather.SetPreviewHoldOverride(true);
                weather.Bind(light, null, ensureCloudCookie: true);

                weather.ApplyAtTime(60f, 5f);
                UniversalAdditionalLightData lightData = light.GetUniversalAdditionalLightData();
                Assert.IsNotNull(light.cookie);
                Assert.AreEqual(SunWeatherController.CloudCookieGroundSize, lightData.lightCookieSize.x, 0.01f);

                SunWeatherState state = SunWeatherController.EvaluateSunState(60f);
                float expectedY = SunWeatherController.CloudCookieGroundSize * Mathf.Max(0.25f, Mathf.Sin(state.PitchDegrees * Mathf.Deg2Rad));
                Assert.AreEqual(expectedY, lightData.lightCookieSize.y, 0.05f);

                Vector2 offsetAt5s = lightData.lightCookieOffset;
                weather.ApplyAtTime(60f, 20f);
                Vector2 offsetAt20s = lightData.lightCookieOffset;
                Assert.Greater(Vector2.Distance(offsetAt5s, offsetAt20s), 0.1f);
            }
            finally
            {
                Object.DestroyImmediate(weatherGo);
                Object.DestroyImmediate(lightGo);
            }
        }
    }
}
