using IronVeil.Core;
using IronVeil.Input;
using UnityEngine;

namespace IronVeil.Player
{
    /// <summary>
    /// Yaw on the body, pitch on the camera pivot, with clamped pitch and sensitivity taken from
    /// the settings model. The look delta is consumed once per frame.
    /// </summary>
    public sealed class PlayerLook : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform yawRoot;
        [SerializeField] private Transform pitchRoot;

        [Header("Sensitivity")]
        [SerializeField] private float degreesPerPixel = 0.075f;
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        private float _yaw;
        private float _pitch;

        public float Yaw => _yaw;
        public float Pitch => _pitch;

        private void Awake()
        {
            if (yawRoot == null)
            {
                yawRoot = transform;
            }

            if (pitchRoot == null)
            {
                Debug.LogError("[Look] No pitch root assigned. Vertical look is disabled.");
                enabled = false;
                return;
            }

            if (input == null)
            {
                input = GetComponent<PlayerInputReader>();
            }

            if (input == null)
            {
                Debug.LogError("[Look] No PlayerInputReader assigned. Look is disabled.");
                enabled = false;
                return;
            }

            _yaw = yawRoot.localEulerAngles.y;
        }

        private void OnEnable()
        {
            // A reloaded scene must not inherit a paused time scale or a stale delta.
            _pitch = 0f;
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
            {
                input.ConsumeLookDelta();
                return;
            }

            Vector2 delta = input.ConsumeLookDelta();
            if (delta.sqrMagnitude <= 0f)
            {
                return;
            }

            GameSettings settings = SettingsService.Current;
            float sensitivity = degreesPerPixel * settings.lookSensitivity;
            if (input.AimHeld)
            {
                sensitivity *= settings.aimSensitivityMultiplier;
            }

            float verticalMultiplier = settings.verticalSensitivityMultiplier;
            if (settings.invertY)
            {
                verticalMultiplier = -verticalMultiplier;
            }

            _yaw += delta.x * sensitivity;
            _pitch -= delta.y * sensitivity * verticalMultiplier;
            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            _yaw = Mathf.Repeat(_yaw + 180f, 360f) - 180f;

            if (yawRoot != null)
            {
                yawRoot.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            }

            pitchRoot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        /// <summary>Sets the absolute view angles, used by respawn and automated checks.</summary>
        public void SetAngles(float yawDegrees, float pitchDegrees)
        {
            _yaw = yawDegrees;
            _pitch = Mathf.Clamp(pitchDegrees, minPitch, maxPitch);

            if (yawRoot != null)
            {
                yawRoot.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            }

            if (pitchRoot != null)
            {
                pitchRoot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }
    }
}
