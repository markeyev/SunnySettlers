using UnityEngine;
using UnityEngine.InputSystem;
using SunnySettlers.Core;
using SunnySettlers.World;

namespace SunnySettlers.CameraRig
{
    /// <summary>
    /// Tabletop diorama camera with pan (WASD/Arrows), orbit (Q/E or Right-Drag),
    /// responsive cross-platform zoom (Scroll wheel / macOS trackpad / + & - keys),
    /// and a gentle idle orbit around the Blue village during the Title screen.
    /// </summary>
    public class DioramaCameraController : MonoBehaviour
    {
        public const float MinZoomDistance = 9.5f;
        public const float MaxZoomDistance = 68f;
        public const float DefaultZoomDistance = 30f;
        public const float MinPitch = 22f;
        public const float MaxPitch = 66f;

        private DioramaWorldBuilder _world;
        private Faction _viewerFaction = Faction.Blue;
        private Vector3 _focusPoint = GameConfig.BlueTownHallPos + new Vector3(4f, 0f, 3f);
        private float _yaw = 32f;
        private float _manualPitchBias;
        private float _distance = DefaultZoomDistance;
        private float _targetDistance = DefaultZoomDistance;
        private float _titleOrbitYaw = 28f;

        public float EffectiveMaxZoomDistance => _world != null && _world.PlayerCount >= 3 ? 88f : MaxZoomDistance;

        public Vector3 FocusPoint => _focusPoint;
        public Faction ViewerFaction => _viewerFaction;
        public float Distance => _distance;
        public float TargetDistance => _targetDistance;

        public static float NormalizeScrollDelta(float rawScrollY)
        {
            if (Mathf.Abs(rawScrollY) < 0.001f) return 0f;
            float normalized = Mathf.Abs(rawScrollY) > 20f ? rawScrollY / 120f : rawScrollY;
            return Mathf.Clamp(normalized, -4f, 4f);
        }

        public static float ComputeNextZoomDistance(float currentDistance, float rawScrollY, float maxZoom = MaxZoomDistance)
        {
            float norm = NormalizeScrollDelta(rawScrollY);
            if (Mathf.Abs(norm) < 0.0001f) return Mathf.Clamp(currentDistance, MinZoomDistance, maxZoom);
            return Mathf.Clamp(currentDistance * Mathf.Exp(-norm * 0.14f), MinZoomDistance, maxZoom);
        }

        public static float ComputeBasePitchForDistance(float distance, float maxZoom = MaxZoomDistance)
        {
            float t = Mathf.InverseLerp(MinZoomDistance, maxZoom, distance);
            return Mathf.Lerp(28f, 52f, t);
        }

        public void ApplyZoomScroll(float rawScrollY)
        {
            _targetDistance = ComputeNextZoomDistance(_targetDistance, rawScrollY, EffectiveMaxZoomDistance);
        }

        public void SetWorld(DioramaWorldBuilder world, Faction viewerFaction = Faction.Blue)
        {
            _world = world;
            if (_world != null)
            {
                FocusOnFactionHome(viewerFaction);
            }
            else
            {
                _viewerFaction = viewerFaction == Faction.None ? Faction.Blue : viewerFaction;
            }
        }

        private Vector3 ResolveFactionHomePos(Faction faction)
        {
            if (_world != null)
            {
                Vector3 pos = _world.GetTownHallPos(faction);
                if (pos != Vector3.zero) return pos;
            }
            return GameConfig.GetDefaultTownHallPos(faction);
        }

        public void FocusOnFactionHome(Faction viewerFaction)
        {
            _viewerFaction = viewerFaction == Faction.None ? Faction.Blue : viewerFaction;
            Vector3 homePos = ResolveFactionHomePos(_viewerFaction);
            if (_world == null || _world.PlayerCount <= 2)
            {
                Vector3 offset = _viewerFaction == Faction.Red ? new Vector3(-4f, 0f, -3f) : new Vector3(4f, 0f, 3f);
                _yaw = _viewerFaction == Faction.Red ? 212f : 32f;
                Vector3 startFocus = homePos + offset;
                _focusPoint = new Vector3(startFocus.x, _world != null ? _world.SampleHeight(startFocus.x, startFocus.z) : 0f, startFocus.z);
            }
            else
            {
                Vector2 toCenter2D = new Vector2(-homePos.x, -homePos.z);
                Vector3 inward = toCenter2D.sqrMagnitude > 0.01f ? new Vector3(toCenter2D.x, 0f, toCenter2D.y).normalized : Vector3.forward;
                _yaw = Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg;
                Vector3 startFocus = homePos + inward * 5.0f;
                _focusPoint = new Vector3(startFocus.x, _world.SampleHeight(startFocus.x, startFocus.z), startFocus.z);
            }
            ApplyTransformImmediate();
        }

        public void FocusOn(Vector3 worldPos, float distance = 28f, float yaw = 32f, float pitch = 40f)
        {
            _focusPoint = new Vector3(worldPos.x, _world != null ? _world.SampleHeight(worldPos.x, worldPos.z) : 0f, worldPos.z);
            _distance = Mathf.Clamp(distance, MinZoomDistance, 125f);
            _targetDistance = _distance;
            _yaw = yaw;
            float clampedPitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
            _manualPitchBias = Mathf.Clamp(clampedPitch - ComputeBasePitchForDistance(_distance), -22f, 22f);
            ApplyTransformImmediate();
        }

        private void Start()
        {
            ApplyTransformImmediate();
        }

        private void LateUpdate()
        {
            GameState state = GameManager.Instance != null ? GameManager.Instance.State : GameState.Playing;
            float dt = Time.unscaledDeltaTime;

            if (state == GameState.Title)
            {
                _titleOrbitYaw += 4.2f * dt;
                Vector3 hallPos = ResolveFactionHomePos(_viewerFaction);
                Vector2 toCenter2D = new Vector2(-hallPos.x, -hallPos.z);
                Vector3 valleyBias = toCenter2D.sqrMagnitude > 0.01f
                    ? new Vector3(toCenter2D.x, 0f, toCenter2D.y).normalized * 4.8f + Vector3.up * 1.5f
                    : new Vector3(3.5f, 1.5f, 3.5f);
                Vector3 titleFocus = hallPos + valleyBias;
                Quaternion rot = Quaternion.Euler(31f, _titleOrbitYaw, 0f);
                Vector3 pos = titleFocus - rot * Vector3.forward * 32f;
                transform.position = Vector3.Lerp(transform.position, pos, dt * 4f);
                transform.LookAt(titleFocus);
                return;
            }

            if (state == GameState.Playing)
            {
                HandlePlayingInput(dt);
            }

            ApplyTransformSmooth(dt);
        }

        private void HandlePlayingInput(float dt)
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            Vector3 moveInput = Vector3.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.z += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.z -= 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput.x += 1f;

                if (kb.qKey.isPressed) _yaw -= 65f * dt;
                if (kb.eKey.isPressed) _yaw += 65f * dt;

                if (kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed)
                {
                    _targetDistance = Mathf.Clamp(_targetDistance * Mathf.Exp(-1.6f * dt), MinZoomDistance, EffectiveMaxZoomDistance);
                }
                if (kb.minusKey.isPressed || kb.numpadMinusKey.isPressed)
                {
                    _targetDistance = Mathf.Clamp(_targetDistance * Mathf.Exp(1.6f * dt), MinZoomDistance, EffectiveMaxZoomDistance);
                }
            }

            if (moveInput.sqrMagnitude > 0.001f)
            {
                moveInput.Normalize();
                Vector3 fwd = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
                Vector3 right = Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
                float panSpeed = Mathf.Lerp(14f, 54f, Mathf.InverseLerp(MinZoomDistance, EffectiveMaxZoomDistance, _distance));
                _focusPoint += (fwd * moveInput.z + right * moveInput.x) * (panSpeed * dt);
            }

            if (mouse != null)
            {
                if (mouse.middleButton.isPressed || mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _yaw += delta.x * 0.25f;
                    float currentPitch = Mathf.Clamp(ComputeBasePitchForDistance(_distance, EffectiveMaxZoomDistance) + _manualPitchBias, MinPitch, MaxPitch);
                    float nextPitch = Mathf.Clamp(currentPitch - delta.y * 0.18f, MinPitch, MaxPitch);
                    _manualPitchBias = Mathf.Clamp(nextPitch - ComputeBasePitchForDistance(_distance, EffectiveMaxZoomDistance), -22f, 22f);
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.001f)
                {
                    ApplyZoomScroll(scroll);
                }
            }

            if (_world != null)
            {
                _focusPoint = _world.ClampInsidePlayableIsland(_focusPoint, 1.5f);
                _focusPoint.y = _world.SampleHeight(_focusPoint.x, _focusPoint.z);
            }
            else
            {
                _focusPoint.x = Mathf.Clamp(_focusPoint.x, -GameConfig.PlayableHalfExtent, GameConfig.PlayableHalfExtent);
                _focusPoint.z = Mathf.Clamp(_focusPoint.z, -GameConfig.PlayableHalfExtent, GameConfig.PlayableHalfExtent);
                _focusPoint.y = 0f;
            }
        }

        private float GetEffectivePitch()
        {
            return Mathf.Clamp(ComputeBasePitchForDistance(_distance, EffectiveMaxZoomDistance) + _manualPitchBias, MinPitch, MaxPitch);
        }

        private Vector3 ComputeDesiredCameraPosition()
        {
            Quaternion rot = Quaternion.Euler(GetEffectivePitch(), _yaw, 0f);
            Vector3 desired = _focusPoint - rot * Vector3.forward * _distance;
            if (_world != null)
            {
                float groundY = _world.SampleHeight(desired.x, desired.z);
                desired.y = Mathf.Max(desired.y, groundY + 2.2f);
            }
            return desired;
        }

        private void ApplyTransformImmediate()
        {
            transform.position = ComputeDesiredCameraPosition();
            transform.LookAt(_focusPoint);
        }

        private void ApplyTransformSmooth(float dt)
        {
            _distance = Mathf.Lerp(_distance, _targetDistance, Mathf.Clamp01(dt * 12f));
            Vector3 desired = ComputeDesiredCameraPosition();
            transform.position = Vector3.Lerp(transform.position, desired, Mathf.Clamp01(dt * 12f));
            transform.LookAt(_focusPoint);
        }
    }
}
