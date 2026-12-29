using IronVeil.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IronVeil.UI
{
    /// <summary>
    /// Touch joystick that owns the pointer which began inside it. Displacement is measured in
    /// the background rect's local space, so Canvas scaling never distorts the mapping. A dead
    /// zone with magnitude remapping keeps slow movement possible without drift.
    /// </summary>
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
    {
        [Header("References")]
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform handle;
        [SerializeField] private PlayerInputReader input;

        [Header("Geometry")]
        [SerializeField] private float radius = 150f;
        [Range(0f, 0.6f)][SerializeField] private float deadZone = 0.12f;

        [Header("Visuals")]
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image handleImage;
        [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.22f);
        [SerializeField] private Color activeColor = new Color(0.55f, 0.85f, 0.65f, 0.55f);

        private int _pointerId = -1;
        private Vector2 _value;

        public int PointerId => _pointerId;
        public Vector2 Value => _value;

        private void Awake()
        {
            if (background == null)
            {
                background = GetComponent<RectTransform>();
            }

            if (input == null)
            {
                input = FindObjectOfType<PlayerInputReader>();
            }

            if (backgroundImage == null && background != null)
            {
                backgroundImage = background.GetComponent<Image>();
            }

            if (handleImage == null && handle != null)
            {
                handleImage = handle.GetComponent<Image>();
            }

            if (input == null)
            {
                Debug.LogError("[Joystick] No PlayerInputReader found. The joystick will not move the player.");
            }

            ResetHandle();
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
            SetVisualState(true);
            UpdateFromPointer(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId)
            {
                return;
            }

            UpdateFromPointer(eventData);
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

        private void UpdateFromPointer(PointerEventData eventData)
        {
            if (background == null)
            {
                return;
            }

            Camera camera = eventData.pressEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, camera, out Vector2 local))
            {
                return;
            }

            Vector2 center = background.rect.center;
            Vector2 offset = local - center;
            float magnitude = offset.magnitude / Mathf.Max(1f, radius);
            Vector2 direction = magnitude > 0.0001f ? offset / offset.magnitude : Vector2.zero;
            float remapped = ApplyDeadZone(Mathf.Clamp01(magnitude));

            _value = direction * remapped;

            if (handle != null)
            {
                handle.anchoredPosition = direction * Mathf.Clamp01(magnitude) * radius;
            }

            if (input != null)
            {
                input.SetTouchMove(_pointerId, _value);
            }
        }

        private float ApplyDeadZone(float magnitude)
        {
            if (deadZone <= 0f)
            {
                return magnitude;
            }

            if (magnitude <= deadZone)
            {
                return 0f;
            }

            return Mathf.Clamp01((magnitude - deadZone) / (1f - deadZone));
        }

        private void Release()
        {
            if (_pointerId != -1 && input != null)
            {
                input.ReleaseTouchMove(_pointerId);
            }

            _pointerId = -1;
            _value = Vector2.zero;
            ResetHandle();
            SetVisualState(false);
        }

        private void ResetHandle()
        {
            if (handle != null)
            {
                handle.anchoredPosition = Vector2.zero;
            }
        }

        private void SetVisualState(bool active)
        {
            if (backgroundImage != null)
            {
                backgroundImage.color = active ? activeColor : idleColor;
            }

            if (handleImage != null)
            {
                Color handleColor = handleImage.color;
                handleColor.a = active ? 0.95f : 0.6f;
                handleImage.color = handleColor;
            }
        }

        private void OnValidate()
        {
            radius = Mathf.Clamp(radius, 40f, 400f);
            deadZone = Mathf.Clamp(deadZone, 0f, 0.6f);
        }
    }
}
