using IronVeil.Core;
using IronVeil.Input;
using UnityEngine;

namespace IronVeil.Player
{
    /// <summary>
    /// First-person movement on a CharacterController: acceleration-based horizontal motion,
    /// explicit gravity, jump, crouch with a standing clearance test, and a short ground probe.
    /// One CharacterController.Move call per frame with the combined displacement.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField] private LayerMask blockingMask = ~0;

        [Header("Speeds (m/s)")]
        [SerializeField] private float walkSpeed = 4.2f;
        [SerializeField] private float sprintSpeed = 6.9f;
        [SerializeField] private float crouchSpeed = 2.1f;

        [Header("Acceleration (m/s^2)")]
        [SerializeField] private float groundAcceleration = 16f;
        [SerializeField] private float groundDeceleration = 20f;
        [SerializeField] private float airAcceleration = 4.5f;

        [Header("Vertical")]
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float jumpHeight = 1.15f;
        [SerializeField] private float groundedStickSpeed = -2f;
        [SerializeField] private float groundProbeDistance = 0.15f;

        [Header("Stance")]
        [SerializeField] private float standHeight = 1.8f;
        [SerializeField] private float standCenter = 0.9f;
        [SerializeField] private float crouchHeight = 1.2f;
        [SerializeField] private float crouchCenter = 0.6f;

        private CharacterController _controller;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private bool _isGrounded;
        private bool _isCrouching;
        private bool _loggedMissingInput;

        public bool IsGrounded => _isGrounded;
        public bool IsCrouching => _isCrouching;
        public bool IsSprinting { get; private set; }
        public float PlanarSpeed { get; private set; }
        public float VerticalVelocity => _verticalVelocity;
        public float StandingHeight => standHeight;
        public float CrouchingHeight => crouchHeight;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();

            if (_controller == null)
            {
                Debug.LogError("[Motor] CharacterController is missing. Movement is disabled.");
                enabled = false;
                return;
            }

            ApplyStance(true);

            if (input == null)
            {
                input = GetComponent<PlayerInputReader>();
            }

            if (input == null && !_loggedMissingInput)
            {
                _loggedMissingInput = true;
                Debug.LogError("[Motor] No PlayerInputReader assigned. Movement is disabled.");
                enabled = false;
            }
        }

        private void OnDisable()
        {
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            PlanarSpeed = 0f;
            IsSprinting = false;
        }

        private void Update()
        {
            if (input == null || _controller == null)
            {
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            UpdateStance();
            ApplyHorizontal(deltaTime);
            ApplyVertical(deltaTime);

            Vector3 displacement = _horizontalVelocity * deltaTime + Vector3.up * (_verticalVelocity * deltaTime);
            _controller.Move(displacement);

            Vector3 velocity = _controller.velocity;
            PlanarSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            _isGrounded = _controller.isGrounded || GroundProbe();
        }

        private void ApplyHorizontal(float deltaTime)
        {
            Vector2 moveInput = input.Move;
            Vector3 wish = new Vector3(moveInput.x, 0f, moveInput.y);
            if (wish.sqrMagnitude > 1f)
            {
                wish.Normalize();
            }

            // Movement follows body yaw only; camera pitch never tilts the walk direction.
            Vector3 worldWish = transform.TransformDirection(wish);

            IsSprinting = input.SprintHeld && !_isCrouching && wish.sqrMagnitude > 0.01f;
            float targetSpeed = _isCrouching ? crouchSpeed : (IsSprinting ? sprintSpeed : walkSpeed);
            Vector3 targetVelocity = worldWish * targetSpeed;

            float acceleration;
            if (!_isGrounded)
            {
                acceleration = airAcceleration;
            }
            else if (wish.sqrMagnitude > 0.0001f)
            {
                acceleration = groundAcceleration;
            }
            else
            {
                acceleration = groundDeceleration;
            }

            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, acceleration * deltaTime);
        }

        private void ApplyVertical(float deltaTime)
        {
            if (_isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = groundedStickSpeed;
            }

            bool jumpRequested = input.ConsumeJumpPressed();
            if (jumpRequested && _isGrounded && !_isCrouching)
            {
                _verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * Mathf.Max(0.05f, jumpHeight));
                _isGrounded = false;
            }

            _verticalVelocity += gravity * deltaTime;
        }

        private void UpdateStance()
        {
            bool wantsCrouch = input.CrouchHeld;

            // Stay crouched while a ceiling blocks the standing capsule.
            if (!wantsCrouch && _isCrouching && !HasStandingClearance())
            {
                wantsCrouch = true;
            }

            if (wantsCrouch != _isCrouching)
            {
                _isCrouching = wantsCrouch;
                ApplyStance(false);
            }
        }

        private void ApplyStance(bool immediate)
        {
            if (_controller == null)
            {
                return;
            }

            float height = _isCrouching ? crouchHeight : standHeight;
            float center = _isCrouching ? crouchCenter : standCenter;
            _controller.height = height;
            _controller.center = new Vector3(0f, center, 0f);
            _controller.stepOffset = Mathf.Min(0.35f, height * 0.25f);
        }

        /// <summary>
        /// Capsule overlap test for the standing pose. Excludes the player's own collider by
        /// layer and ignores trigger volumes so mission zones never block standing.
        /// </summary>
        public bool HasStandingClearance()
        {
            float radius = Mathf.Max(0.05f, _controller.radius - 0.03f);
            Vector3 basePosition = transform.position;
            Vector3 bottom = basePosition + Vector3.up * (radius + 0.03f);
            Vector3 top = basePosition + Vector3.up * (standHeight - radius - 0.03f);

            return !Physics.CheckCapsule(bottom, top, radius, blockingMask, QueryTriggerInteraction.Ignore);
        }

        private bool GroundProbe()
        {
            float radius = Mathf.Max(0.05f, _controller.radius * 0.92f);
            Vector3 origin = transform.position + Vector3.up * (radius + 0.02f);
            return Physics.SphereCast(origin, radius, Vector3.down, out _, groundProbeDistance, groundMask,
                QueryTriggerInteraction.Ignore);
        }

        /// <summary>Moves the player without fighting the controller (used by the fall reset zone).</summary>
        public void TeleportTo(Vector3 position)
        {
            if (_controller == null)
            {
                return;
            }

            _controller.enabled = false;
            transform.position = position;
            _controller.enabled = true;

            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            PlanarSpeed = 0f;
            _isGrounded = false;
        }

        private void OnValidate()
        {
            standHeight = Mathf.Clamp(standHeight, 1.2f, 2.2f);
            standCenter = Mathf.Clamp(standCenter, 0.6f, standHeight);
            crouchHeight = Mathf.Clamp(crouchHeight, 0.6f, standHeight);
            crouchCenter = Mathf.Clamp(crouchCenter, 0.3f, crouchHeight);
            walkSpeed = Mathf.Clamp(walkSpeed, 0.5f, 12f);
            sprintSpeed = Mathf.Clamp(sprintSpeed, walkSpeed, 14f);
            crouchSpeed = Mathf.Clamp(crouchSpeed, 0.5f, walkSpeed);
            gravity = Mathf.Min(gravity, -1f);
            jumpHeight = Mathf.Clamp(jumpHeight, 0.1f, 2.5f);
            groundProbeDistance = Mathf.Clamp(groundProbeDistance, 0.02f, 0.5f);
        }
    }
}
