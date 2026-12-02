using UnityEngine;
using UnityEngine.InputSystem;
using SunnySettlers.Core;
using SunnySettlers.World;

namespace SunnySettlers.CameraRig
{
    /// <summary>
    /// Tabletop diorama camera with pan (WASD/Arrows), orbit (Q/E or Right-Drag), zoom (Scroll),
    /// and a gentle idle orbit around the Blue village during the Title screen.
    /// </summary>
    public class DioramaCameraController : MonoBehaviour
    {
        private DioramaWorldBuilder _world;
        private Vector3 _focusPoint = GameConfig.BlueTownHallPos + new Vector3(4f, 0f, 3f);
        private float _yaw = 32f;
        private float _pitch = 42f;
        private float _distance = 30f;
        private float _titleOrbitYaw = 28f;

        public Vector3 FocusPoint => _focusPoint;

        public void SetWorld(DioramaWorldBuilder world)
        {
            _world = world;
            if (_world != null)
            {
                Vector3 startFocus = _world.BlueTownHallPos + new Vector3(4f, 0f, 3f);
                _focusPoint = new Vector3(startFocus.x, _world.SampleHeight(startFocus.x, startFocus.z), startFocus.z);
                ApplyTransformImmediate();
            }
        }

        public void FocusOn(Vector3 worldPos, float distance = 28f, float yaw = 32f, float pitch = 40f)
        {
            _focusPoint = new Vector3(worldPos.x, _world != null ? _world.SampleHeight(worldPos.x, worldPos.z) : 0f, worldPos.z);
            _distance = Mathf.Clamp(distance, 14f, 125f);
            _yaw = yaw;
            _pitch = Mathf.Clamp(pitch, 24f, 65f);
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
                _titleOrbitYaw += 4.8f * dt;
                Vector3 titleFocus = (_world != null ? _world.BlueTownHallPos : GameConfig.BlueTownHallPos) + new Vector3(1.5f, 1.4f, 1.5f);
                Quaternion rot = Quaternion.Euler(30f, _titleOrbitYaw, 0f);
                Vector3 pos = titleFocus - rot * Vector3.forward * 20f;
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
            }

            if (moveInput.sqrMagnitude > 0.001f)
            {
                moveInput.Normalize();
                Vector3 fwd = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
                Vector3 right = Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
                float panSpeed = Mathf.Lerp(20f, 58f, (_distance - 14f) / 68f);
                _focusPoint += (fwd * moveInput.z + right * moveInput.x) * (panSpeed * dt);
            }

            if (mouse != null)
            {
                if (mouse.middleButton.isPressed || mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _yaw += delta.x * 0.25f;
                    _pitch = Mathf.Clamp(_pitch - delta.y * 0.18f, 24f, 68f);
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    _distance = Mathf.Clamp(_distance - scroll * 0.035f, 14f, 125f);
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

        private void ApplyTransformImmediate()
        {
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.position = _focusPoint - rot * Vector3.forward * _distance;
            transform.LookAt(_focusPoint);
        }

        private void ApplyTransformSmooth(float dt)
        {
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desired = _focusPoint - rot * Vector3.forward * _distance;
            transform.position = Vector3.Lerp(transform.position, desired, Mathf.Clamp01(dt * 12f));
            transform.LookAt(_focusPoint);
        }
    }
}
