using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using SunnySettlers.Core;

namespace SunnySettlers.UI
{
    /// <summary>
    /// Optional runtime performance overlay toggled via F3 showing FPS, CPU frame time, and GPU frame time.
    /// Hidden by default and zero-allocation while hidden.
    /// </summary>
    public class FrameStatsOverlay : MonoBehaviour
    {
        private GameObject _panel;
        private TextMeshProUGUI _label;
        private bool _visible;
        private float _accumDelta;
        private int _accumFrames;
        private float _refreshTimer;
        private readonly FrameTiming[] _timings = new FrameTiming[1];

        public bool IsOverlayVisible => _visible;

        public void Initialize(Transform canvasRoot, Sprite panelSprite)
        {
            if (canvasRoot == null) return;

            _panel = new GameObject("FrameStatsOverlay");
            _panel.transform.SetParent(canvasRoot, false);
            _panel.layer = canvasRoot.gameObject.layer;

            var rect = _panel.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(12f, -110f);
            rect.sizeDelta = new Vector2(248f, 64f);

            var bg = _panel.AddComponent<Image>();
            bg.sprite = panelSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(Palette.ShadowSlate.r, Palette.ShadowSlate.g, Palette.ShadowSlate.b, 0.78f);
            bg.raycastTarget = false;

            var outline = _panel.AddComponent<Outline>();
            outline.effectColor = Palette.UiWoodBorder;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var textGo = new GameObject("StatsText");
            textGo.transform.SetParent(_panel.transform, false);
            textGo.layer = _panel.layer;
            var textRect = textGo.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(8f, 4f);
            textRect.offsetMax = new Vector2(-8f, -4f);

            _label = textGo.AddComponent<TextMeshProUGUI>();
            _label.fontSize = 12;
            _label.fontStyle = FontStyles.Bold;
            _label.characterSpacing = 1.5f;
            _label.color = Palette.UiParchment;
            _label.alignment = TextAlignmentOptions.MidlineLeft;
            _label.raycastTarget = false;
            _label.text = "FPS: --\nCPU: -- ms  GPU: -- ms";

            _visible = false;
            _panel.SetActive(false);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
            {
                _visible = !_visible;
                if (_panel != null) _panel.SetActive(_visible);
                _accumDelta = 0f;
                _accumFrames = 0;
                _refreshTimer = 0.25f;
            }

            if (!_visible || _label == null) return;

            float dt = Time.unscaledDeltaTime;
            _accumDelta += dt;
            _accumFrames++;
            _refreshTimer += dt;

            if (_refreshTimer < 0.25f || _accumFrames <= 0) return;

            float avgDt = _accumDelta / _accumFrames;
            float fps = avgDt > 0.0001f ? (1f / avgDt) : 0f;
            float cpuMs = avgDt * 1000f;
            float gpuMs = -1f;

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timings) > 0)
            {
                if (_timings[0].cpuFrameTime > 0.0)
                    cpuMs = (float)_timings[0].cpuFrameTime;
                if (_timings[0].gpuFrameTime > 0.0)
                    gpuMs = (float)_timings[0].gpuFrameTime;
            }

            string gpuStr = gpuMs >= 0f ? $"{gpuMs:F1}" : "n/a";
            _label.text = $"FPS: {fps:F0}\nCPU: {cpuMs:F1} ms  GPU: {gpuStr} ms";

            _accumDelta = 0f;
            _accumFrames = 0;
            _refreshTimer = 0f;
        }
    }
}
