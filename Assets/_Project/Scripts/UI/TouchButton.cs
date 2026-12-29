using IronVeil.Core;
using IronVeil.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IronVeil.UI
{
    public enum TouchButtonAction
    {
        Jump,
        SprintHold,
        CrouchHold,
        AimHold,
        FireHold,
        Reload,
        Interact,
        Pause
    }

    /// <summary>
    /// Touch action button with explicit press, release and cancel handling. Held actions stay
    /// active only while the owning pointer is down; discrete actions fire once per press.
    /// </summary>
    public sealed class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, ICancelHandler
    {
        [SerializeField] private TouchButtonAction action = TouchButtonAction.Jump;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private Image targetGraphic;
        [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.16f);
        [SerializeField] private Color pressedColor = new Color(0.55f, 0.85f, 0.65f, 0.5f);

        private int _pointerId = -1;

        public int PointerId => _pointerId;
        public TouchButtonAction Action => action;

        private void Awake()
        {
            if (input == null)
            {
                input = FindObjectOfType<PlayerInputReader>();
            }

            if (gameManager == null)
            {
                gameManager = FindObjectOfType<GameManager>();
            }

            if (targetGraphic == null)
            {
                targetGraphic = GetComponent<Image>();
            }

            SetVisual(false);
        }

        private void OnDisable()
        {
            Release();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointerId != -1)
            {
                return;
            }

            _pointerId = eventData.pointerId;
            SetVisual(true);
            Press();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId)
            {
                return;
            }

            Release();
        }

        public void OnCancel(BaseEventData eventData)
        {
            Release();
        }

        private void Press()
        {
            switch (action)
            {
                case TouchButtonAction.Jump:
                    if (input != null) input.RequestJump();
                    break;
                case TouchButtonAction.SprintHold:
                    if (input != null) input.SetTouchSprint(_pointerId, true);
                    break;
                case TouchButtonAction.CrouchHold:
                    if (input != null) input.SetTouchCrouch(_pointerId, true);
                    break;
                case TouchButtonAction.AimHold:
                    if (input != null) input.SetTouchAim(_pointerId, true);
                    break;
                case TouchButtonAction.FireHold:
                    if (input != null) input.SetTouchFire(_pointerId, true);
                    break;
                case TouchButtonAction.Reload:
                    if (input != null) input.RequestReload();
                    break;
                case TouchButtonAction.Interact:
                    if (input != null) input.RequestInteract();
                    break;
                case TouchButtonAction.Pause:
                    if (gameManager != null) gameManager.TogglePause();
                    break;
            }
        }

        private void Release()
        {
            switch (action)
            {
                case TouchButtonAction.SprintHold:
                    if (input != null) input.SetTouchSprint(_pointerId, false);
                    break;
                case TouchButtonAction.CrouchHold:
                    if (input != null) input.SetTouchCrouch(_pointerId, false);
                    break;
                case TouchButtonAction.AimHold:
                    if (input != null) input.SetTouchAim(_pointerId, false);
                    break;
                case TouchButtonAction.FireHold:
                    if (input != null) input.SetTouchFire(_pointerId, false);
                    break;
            }

            _pointerId = -1;
            SetVisual(false);
        }

        private void SetVisual(bool pressed)
        {
            if (targetGraphic == null)
            {
                return;
            }

            targetGraphic.color = pressed ? pressedColor : idleColor;
        }
    }
}
