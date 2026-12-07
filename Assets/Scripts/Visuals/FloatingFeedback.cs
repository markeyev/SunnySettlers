using System.Collections;
using TMPro;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;

namespace SunnySettlers.Visuals
{
    /// <summary>
    /// World-space rising feedback labels and palette-tinted burst particles.
    /// </summary>
    public class FloatingFeedback : MonoBehaviour
    {
        private TextMeshPro _tmp;
        private float _elapsed;
        private float _lifetime = 1.05f;
        private Vector3 _startPos;
        private Camera _cam;

        public static void SpawnText(Vector3 worldPos, string text, Color color, float scale = 1f)
        {
            var director = SettlementDirector.Instance;
            if (director != null && director.Fog != null && !director.Fog.IsPositionExplored(director.LocalFaction, worldPos))
            {
                return;
            }

            var go = new GameObject($"FloatingText_{text}");
            go.transform.position = worldPos + Vector3.up * 1.4f;

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = 3.6f * scale;
            tmp.fontStyle = FontStyles.Bold;
            tmp.characterSpacing = 3f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = Palette.UiTextDark;

            var ff = go.AddComponent<FloatingFeedback>();
            ff._tmp = tmp;
            ff._startPos = go.transform.position;
            ff._cam = Camera.main;
        }

        public static void SpawnBurst(Vector3 worldPos, Color color, int count = 10, float speed = 3.2f, float size = 0.16f)
        {
            var director = SettlementDirector.Instance;
            if (director != null && director.Fog != null && !director.Fog.IsPositionExplored(director.LocalFaction, worldPos))
            {
                return;
            }

            var go = new GameObject("ToyBurstVFX");
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.5f;
            main.loop = false;
            main.startLifetime = 0.48f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size * 1.25f);
            main.startColor = color;
            main.gravityModifier = 1.4f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.material = Palette.GetLit("BurstMat", color, 0.25f, 0f);

            ps.Emit(count);
        }

        public static void SpawnVictoryConfetti(Vector3 worldPos)
        {
            Color[] colors = { Palette.AccentGold, Palette.TeamBlue, Palette.FlowerPink, Palette.ValidMint };
            for (int i = 0; i < colors.Length; i++)
            {
                SpawnBurst(worldPos + Vector3.up * 2.5f + Vector3.right * (i - 1.5f) * 1.4f, colors[i], 14, 5.5f, 0.22f);
            }
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _lifetime);

            transform.position = _startPos + Vector3.up * (Ease.OutCubic(t) * 1.35f);
            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
            {
                transform.rotation = Quaternion.LookRotation(transform.position - _cam.transform.position);
            }

            if (_tmp != null)
            {
                Color c = _tmp.color;
                c.a = t < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f);
                _tmp.color = c;
            }

            if (t >= 1f)
            {
                Destroy(gameObject);
            }
        }
    }
}
