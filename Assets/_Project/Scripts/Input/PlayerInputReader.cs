using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronVeil.Input
{
    /// <summary>
    /// Single input authority for gameplay. Devices (keyboard, mouse, touch HUD) publish into
    /// this component; gameplay components read only from here. UI widgets never move the
    /// player or rotate the camera themselves.
    ///
    /// Discrete actions are edge-sampled once per frame and must be consumed, so a jump press
    /// can never fire twice or survive a pause.
    /// </summary>
    public sealed class PlayerInputReader : MonoBehaviour
    {
        private const int NoPointer = -1;

        [Header("Actions")]
        [SerializeField] private InputActionAsset actionsAsset;
        [SerializeField] private string gameplayMapName = "Gameplay";
        [SerializeField] private string uiMapName = "UI";

        [Header("Startup")]
        [SerializeField] private bool startWithGameplayEnabled = true;

        private InputActionMap _gameplayMap;
        private InputActionMap _uiMap;

        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _sprintAction;
        private InputAction _crouchAction;
        private InputAction _jumpAction;
        private InputAction _interactAction;
        private InputAction _fireAction;
        private InputAction _aimAction;
        private InputAction _reloadAction;
        private InputAction _switchWeaponAction;
        private InputAction _pauseAction;

        // Continuous state published for this frame.
        public Vector2 Move { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool CrouchHeld { get; private set; }
        public bool AimHeld { get; private set; }
        public bool FireHeld { get; private set; }
        public bool GameplayEnabled { get; private set; }

        private Vector2 _lookAccumulator;
        private Vector2 _touchMove;
        private Vector2 _touchLook;
        private bool _touchSprint;
        private bool _touchCrouch;
        private bool _touchAim;
        private bool _touchFire;

        private bool _jumpPressed;
        private bool _interactPressed;
        private bool _reloadPressed;
        private bool _switchWeaponPressed;
        private bool _firePressed;
        private bool _pausePressed;

        private int _movePointer = NoPointer;
        private int _lookPointer = NoPointer;
        private int _sprintPointer = NoPointer;
        private int _crouchPointer = NoPointer;
        private int _aimPointer = NoPointer;
        private int _firePointer = NoPointer;

        private bool _initialised;
        private bool _missingAssetLogged;

        public int ActivePointerCount
        {
            get
            {
                int count = 0;
                if (_movePointer != NoPointer) count++;
                if (_lookPointer != NoPointer) count++;
                if (_sprintPointer != NoPointer) count++;
                if (_crouchPointer != NoPointer) count++;
                if (_aimPointer != NoPointer) count++;
                if (_firePointer != NoPointer) count++;
                return count;
            }
        }

        private void Awake()
        {
            Initialise();
        }

        private void OnEnable()
        {
            Initialise();

            if (_gameplayMap == null)
            {
                return;
            }

            if (startWithGameplayEnabled)
            {
                SetGameplayEnabled(true);
            }

            if (_uiMap != null)
            {
                _uiMap.Enable();
            }
        }

        private void OnDisable()
        {
            ClearAllInput();

            if (_gameplayMap != null)
            {
                _gameplayMap.Disable();
            }

            if (_uiMap != null)
            {
                _uiMap.Disable();
            }
        }

        private void Initialise()
        {
            if (_initialised)
            {
                return;
            }

            _initialised = true;

            if (actionsAsset == null)
            {
                // The serialized reference is the normal path. When the editor could not import
                // the authored .inputactions asset, the same bindings are compiled in as JSON and
                // the action asset is built from them here, so player input never depends on an
                // asset import succeeding.
                actionsAsset = Resources.Load<InputActionAsset>("IronVeilInput");
                if (actionsAsset == null)
                {
                    try
                    {
                        actionsAsset = InputActionAsset.FromJson(IronVeilInputJson.Json);
                        Debug.Log("[Input] Built the action asset from the compiled-in bindings.");
                    }
                    catch (Exception exception)
                    {
                        Debug.LogError("[Input] Compiled-in bindings could not be parsed: " + exception.Message);
                    }
                }
            }

            if (actionsAsset == null)
            {
                if (!_missingAssetLogged)
                {
                    _missingAssetLogged = true;
                    Debug.LogError("[Input] PlayerInputReader has no InputActionAsset assigned. Player input is disabled.");
                }

                return;
            }

            _gameplayMap = actionsAsset.FindActionMap(gameplayMapName, false);
            _uiMap = actionsAsset.FindActionMap(uiMapName, false);

            if (_gameplayMap == null)
            {
                Debug.LogError("[Input] Action map '" + gameplayMapName + "' was not found in " + actionsAsset.name + ".");
                return;
            }

            _moveAction = _gameplayMap.FindAction("Move", false);
            _lookAction = _gameplayMap.FindAction("Look", false);
            _sprintAction = _gameplayMap.FindAction("Sprint", false);
            _crouchAction = _gameplayMap.FindAction("Crouch", false);
            _jumpAction = _gameplayMap.FindAction("Jump", false);
            _interactAction = _gameplayMap.FindAction("Interact", false);
            _fireAction = _gameplayMap.FindAction("Fire", false);
            _aimAction = _gameplayMap.FindAction("Aim", false);
            _reloadAction = _gameplayMap.FindAction("Reload", false);
            _switchWeaponAction = _gameplayMap.FindAction("SwitchWeapon", false);

            if (_uiMap != null)
            {
                _pauseAction = _uiMap.FindAction("Pause", false);
            }

            if (_pauseAction == null)
            {
                _pauseAction = _gameplayMap.FindAction("Pause", false);
            }
        }

        private void Update()
        {
            if (_gameplayMap == null)
            {
                return;
            }

            // Pause is read from the UI map so it keeps working while gameplay is gated.
            if (_pauseAction != null && _pauseAction.WasPressedThisFrame())
            {
                _pausePressed = true;
            }

            if (!GameplayEnabled)
            {
                Move = Vector2.zero;
                SprintHeld = false;
                CrouchHeld = false;
                AimHeld = false;
                FireHeld = false;
                _lookAccumulator = Vector2.zero;
                return;
            }

            Vector2 keyboardMove = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            keyboardMove = Vector2.ClampMagnitude(keyboardMove, 1f);
            Move = keyboardMove.sqrMagnitude >= _touchMove.sqrMagnitude ? keyboardMove : _touchMove;

            if (_lookAction != null)
            {
                _lookAccumulator += _lookAction.ReadValue<Vector2>();
            }

            bool sprintButton = _sprintAction != null && _sprintAction.IsPressed();
            bool crouchButton = _crouchAction != null && _crouchAction.IsPressed();
            bool aimButton = _aimAction != null && _aimAction.IsPressed();
            bool fireButton = _fireAction != null && _fireAction.IsPressed();

            SprintHeld = sprintButton || _touchSprint;
            CrouchHeld = crouchButton || _touchCrouch;
            AimHeld = aimButton || _touchAim;
            FireHeld = fireButton || _touchFire;

            if (_jumpAction != null && _jumpAction.WasPressedThisFrame())
            {
                _jumpPressed = true;
            }

            if (_interactAction != null && _interactAction.WasPressedThisFrame())
            {
                _interactPressed = true;
            }

            if (_reloadAction != null && _reloadAction.WasPressedThisFrame())
            {
                _reloadPressed = true;
            }

            if (_switchWeaponAction != null && _switchWeaponAction.WasPressedThisFrame())
            {
                _switchWeaponPressed = true;
            }

            if (_fireAction != null && _fireAction.WasPressedThisFrame())
            {
                _firePressed = true;
            }
        }

        public void SetGameplayEnabled(bool enabled)
        {
            GameplayEnabled = enabled;

            if (_gameplayMap == null)
            {
                return;
            }

            if (enabled)
            {
                _gameplayMap.Enable();
            }
            else
            {
                ClearAllInput();
                _gameplayMap.Disable();
            }
        }

        /// <summary>
        /// Returns the look delta accumulated since the last call and clears it. Called once per
        /// frame by the look controller so the same pixels are never applied twice.
        /// </summary>
        public Vector2 ConsumeLookDelta()
        {
            Vector2 total = _lookAccumulator + _touchLook;
            _lookAccumulator = Vector2.zero;
            _touchLook = Vector2.zero;
            return total;
        }

        public bool ConsumeJumpPressed()
        {
            bool value = _jumpPressed;
            _jumpPressed = false;
            return value;
        }

        public bool ConsumeInteractPressed()
        {
            bool value = _interactPressed;
            _interactPressed = false;
            return value;
        }

        public bool ConsumeReloadPressed()
        {
            bool value = _reloadPressed;
            _reloadPressed = false;
            return value;
        }

        public bool ConsumeSwitchWeaponPressed()
        {
            bool value = _switchWeaponPressed;
            _switchWeaponPressed = false;
            return value;
        }

        public bool ConsumeFirePressed()
        {
            bool value = _firePressed;
            _firePressed = false;
            return value;
        }

        public bool ConsumePausePressed()
        {
            bool value = _pausePressed;
            _pausePressed = false;
            return value;
        }

        // ---- Touch API. Every control owns the pointer that began on it. ----

        public void SetTouchMove(int pointerId, Vector2 value)
        {
            if (_movePointer != NoPointer && _movePointer != pointerId)
            {
                return;
            }

            _movePointer = pointerId;
            _touchMove = Vector2.ClampMagnitude(value, 1f);
        }

        public void ReleaseTouchMove(int pointerId)
        {
            if (_movePointer != pointerId)
            {
                return;
            }

            _movePointer = NoPointer;
            _touchMove = Vector2.zero;
        }

        public void BeginTouchLook(int pointerId)
        {
            if (_lookPointer != NoPointer && _lookPointer != pointerId)
            {
                return;
            }

            _lookPointer = pointerId;
        }

        public void AddTouchLook(int pointerId, Vector2 delta)
        {
            if (_lookPointer != pointerId)
            {
                return;
            }

            _touchLook += delta;
        }

        public void EndTouchLook(int pointerId)
        {
            if (_lookPointer != pointerId)
            {
                return;
            }

            _lookPointer = NoPointer;
        }

        public void SetTouchSprint(int pointerId, bool held)
        {
            if (held)
            {
                if (_sprintPointer != NoPointer && _sprintPointer != pointerId)
                {
                    return;
                }

                _sprintPointer = pointerId;
            }
            else if (_sprintPointer != pointerId)
            {
                return;
            }
            else
            {
                _sprintPointer = NoPointer;
            }

            _touchSprint = held;
        }

        public void SetTouchCrouch(int pointerId, bool held)
        {
            if (held)
            {
                if (_crouchPointer != NoPointer && _crouchPointer != pointerId)
                {
                    return;
                }

                _crouchPointer = pointerId;
            }
            else if (_crouchPointer != pointerId)
            {
                return;
            }
            else
            {
                _crouchPointer = NoPointer;
            }

            _touchCrouch = held;
        }

        public void SetTouchAim(int pointerId, bool held)
        {
            if (held)
            {
                if (_aimPointer != NoPointer && _aimPointer != pointerId)
                {
                    return;
                }

                _aimPointer = pointerId;
            }
            else if (_aimPointer != pointerId)
            {
                return;
            }
            else
            {
                _aimPointer = NoPointer;
            }

            _touchAim = held;
        }

        public void SetTouchFire(int pointerId, bool held)
        {
            if (held)
            {
                if (_firePointer != NoPointer && _firePointer != pointerId)
                {
                    return;
                }

                _firePointer = pointerId;
                _firePressed = true;
            }
            else if (_firePointer != pointerId)
            {
                return;
            }
            else
            {
                _firePointer = NoPointer;
            }

            _touchFire = held;
        }

        public void RequestJump()
        {
            if (!GameplayEnabled)
            {
                return;
            }

            _jumpPressed = true;
        }

        public void RequestInteract()
        {
            if (!GameplayEnabled)
            {
                return;
            }

            _interactPressed = true;
        }

        public void RequestReload()
        {
            if (!GameplayEnabled)
            {
                return;
            }

            _reloadPressed = true;
        }

        /// <summary>
        /// Drops every held state, pointer owner and buffered event. Used on pause, focus loss,
        /// scene exit and disable so no stale input survives.
        /// </summary>
        public void ClearAllInput()
        {
            Move = Vector2.zero;
            SprintHeld = false;
            CrouchHeld = false;
            AimHeld = false;
            FireHeld = false;

            _touchMove = Vector2.zero;
            _touchLook = Vector2.zero;
            _lookAccumulator = Vector2.zero;
            _touchSprint = false;
            _touchCrouch = false;
            _touchAim = false;
            _touchFire = false;

            _movePointer = NoPointer;
            _lookPointer = NoPointer;
            _sprintPointer = NoPointer;
            _crouchPointer = NoPointer;
            _aimPointer = NoPointer;
            _firePointer = NoPointer;

            _jumpPressed = false;
            _interactPressed = false;
            _reloadPressed = false;
            _switchWeaponPressed = false;
            _firePressed = false;
            _pausePressed = false;
        }

        public string DebugPointerSummary()
        {
            return "move:" + _movePointer + " look:" + _lookPointer + " sprint:" + _sprintPointer +
                   " crouch:" + _crouchPointer + " aim:" + _aimPointer + " fire:" + _firePointer;
        }
    }
}
