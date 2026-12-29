using IronVeil.Input;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IronVeil.UI
{
    /// <summary>
    /// Drag region for camera look. It owns only the pointer that started inside it and pushes
    /// raw pixel deltas into the input reader; action buttons placed above it keep their taps.
    /// </summary>
    public sealed class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private float deltaScale = 1f;
        [SerializeField] private float maxDeltaPerFrame = 220f;

        private int _pointerId = -1;
        private Vector2 _lastPosition;
        private bool _hasLastPosition;

        public int PointerId => _pointerId;

        private void Awake()
        {
            if (input == null)
            {
                input = FindObjectOfType<PlayerInputReader>();
            }

            if (input == null)
            {
                Debug.LogError("[LookArea] No PlayerInputReader found. Touch look will not work.");
            }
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
            _lastPosition = eventData.position;
            _hasLastPosition = true;

            if (input != null)
            {
                input.BeginTouchLook(_pointerId);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId)
            {
                return;
            }

            // A fresh pointer has no meaningful previous position; start from this one.
            if (!_hasLastPosition)
            {
                _lastPosition = eventData.position - eventData.delta;
                _hasLastPosition = true;
            }

            Vector2 delta = eventData.delta * deltaScale;
            if (delta.magnitude > maxDeltaPerFrame)
            {
                delta = delta.normalized * maxDeltaPerFrame;
            }

            _lastPosition = eventData.position;

            if (input != null)
            {
                input.AddTouchLook(_pointerId, delta);
            }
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

        private void Release()
        {
            if (_pointerId != -1 && input != null)
            {
                input.EndTouchLook(_pointerId);
            }

            _pointerId = -1;
            _hasLastPosition = false;
        }

        private void OnValidate()
        {
            deltaScale = Mathf.Clamp(deltaScale, 0.1f, 3f);
            maxDeltaPerFrame = Mathf.Clamp(maxDeltaPerFrame, 40f, 400f);
        }
    }
}
