using IronVeil.Core;
using IronVeil.Input;
using IronVeil.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IronVeil.UI
{
    /// <summary>
    /// Development diagnostics: movement vector, grounded/crouch/sprint state, sensitivity,
    /// frame rate and pointer ownership. Only shown in development builds when enabled.
    /// </summary>
    public sealed class DebugOverlay : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private float refreshInterval = 0.2f;
        [SerializeField] private bool toggleWithF3 = true;

        private float _nextRefresh;
        private float _smoothedDeltaTime;
        private bool _visible;

        private void Awake()
        {
            if (motor == null)
            {
                motor = FindObjectOfType<PlayerMotor>();
            }

            if (input == null)
            {
                input = FindObjectOfType<PlayerInputReader>();
            }

            _visible = Debug.isDebugBuild && SettingsService.Current.showDebugOverlay;
            ApplyVisibility();
        }

        private void Update()
        {
            if (toggleWithF3 && Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
            {
                _visible = !_visible;
                SettingsService.Current.showDebugOverlay = _visible;
                SettingsService.Save();
                ApplyVisibility();
            }

            if (!_visible || label == null)
            {
                return;
            }

            _smoothedDeltaTime = Mathf.Lerp(_smoothedDeltaTime <= 0f ? Time.unscaledDeltaTime : _smoothedDeltaTime,
                Time.unscaledDeltaTime, 0.1f);

            if (Time.unscaledTime < _nextRefresh)
            {
                return;
            }

            _nextRefresh = Time.unscaledTime + refreshInterval;
            label.text = BuildReport();
        }

        private string BuildReport()
        {
            if (motor == null || input == null)
            {
                return "diagnostics unavailable";
            }

            float fps = _smoothedDeltaTime > 0f ? 1f / _smoothedDeltaTime : 0f;
            Vector2 move = input.Move;

            return string.Format(
                "FPS {0:0}\nmove ({1:0.00}, {2:0.00})\ngrounded {3}  crouch {4}  sprint {5}\nspeed {6:0.00} m/s\nsens {7:0.00}  hud {8:0.00}\npointers {9}\n{10}",
                fps, move.x, move.y, motor.IsGrounded, motor.IsCrouching, motor.IsSprinting,
                motor.PlanarSpeed, SettingsService.Current.lookSensitivity, SettingsService.Current.hudScale,
                input.ActivePointerCount, input.DebugPointerSummary());
        }

        private void ApplyVisibility()
        {
            if (label != null)
            {
                label.enabled = _visible;
            }
        }
    }
}
