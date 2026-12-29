using IronVeil.Core;
using UnityEngine;

namespace IronVeil.Player
{
    /// <summary>
    /// The single authority for eye height. Interpolates between the standing and crouched eye
    /// height and applies optional head bob that never touches the collider or the walk direction.
    /// </summary>
    public sealed class PlayerCameraRig : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Transform pivot;

        [Header("Eye height (m)")]
        [SerializeField] private float standEyeHeight = 1.62f;
        [SerializeField] private float crouchEyeHeight = 0.98f;
        [SerializeField] private float smoothTime = 0.07f;

        [Header("Head bob")]
        [SerializeField] private float bobFrequency = 8.5f;
        [SerializeField] private float bobAmplitude = 0.028f;

        private float _currentHeight;
        private float _heightVelocity;
        private float _bobPhase;
        private Vector3 _pivotBase;

        private void Awake()
        {
            if (pivot == null)
            {
                Debug.LogError("[CameraRig] No pivot assigned. Eye height control is disabled.");
                enabled = false;
                return;
            }

            if (motor == null)
            {
                motor = GetComponentInParent<PlayerMotor>();
            }

            if (motor == null)
            {
                Debug.LogError("[CameraRig] No PlayerMotor found. Eye height control is disabled.");
                enabled = false;
                return;
            }

            _pivotBase = pivot.localPosition;
            _currentHeight = standEyeHeight;
            Apply(0f);
        }

        private void LateUpdate()
        {
            float target = motor.IsCrouching ? crouchEyeHeight : standEyeHeight;
            _currentHeight = Mathf.SmoothDamp(_currentHeight, target, ref _heightVelocity, smoothTime,
                Mathf.Infinity, Time.unscaledDeltaTime);

            Apply(BobOffset(Time.deltaTime));
        }

        private float BobOffset(float deltaTime)
        {
            GameSettings settings = SettingsService.Current;
            if (!settings.headBobEnabled || !motor.IsGrounded || motor.PlanarSpeed < 0.4f)
            {
                return 0f;
            }

            _bobPhase += deltaTime * bobFrequency * Mathf.Clamp(motor.PlanarSpeed / 4f, 0.4f, 1.6f);
            return Mathf.Sin(_bobPhase) * bobAmplitude * settings.headBobAmount;
        }

        private void Apply(float bobOffset)
        {
            if (pivot == null)
            {
                return;
            }

            Vector3 position = _pivotBase;
            position.y = _currentHeight + bobOffset;
            pivot.localPosition = position;
        }
    }
}
