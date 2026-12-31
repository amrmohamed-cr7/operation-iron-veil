using UnityEngine;

namespace IronVeil.Physics
{
    /// <summary>
    /// A kinematic platform that owns its own motion. The Rigidbody is kinematic and the motion is
    /// applied in FixedUpdate with MovePosition, so the solver reports the platform velocity to
    /// anything resting on it; the Transform is never written by a second script.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class MovingPlatform : MonoBehaviour
    {
        [Header("Path (local space of the pivot)")]
        [SerializeField] private Vector3 offset = new Vector3(0f, 0f, 6f);
        [Tooltip("Seconds for one full there-and-back cycle.")]
        [SerializeField] private float cycleSeconds = 6f;
        [Tooltip("0 = pure sine ease, 1 = hard stop at each end.")]
        [Range(0f, 1f)]
        [SerializeField] private float dwellSharpness = 0.5f;

        [Header("References")]
        [SerializeField] private Rigidbody body;

        private Vector3 _startPosition;
        private float _phase;

        /// <summary>Movement applied during the last physics step, for passengers to consume.</summary>
        public Vector3 LastDelta { get; private set; }

        private void Awake()
        {
            if (body == null)
            {
                body = GetComponent<Rigidbody>();
            }

            if (body == null)
            {
                Debug.LogError("[MovingPlatform] Rigidbody missing. Platform disabled.");
                enabled = false;
                return;
            }

            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            _startPosition = body.position;
        }

        private void FixedUpdate()
        {
            if (cycleSeconds <= 0.01f)
            {
                Debug.LogWarning("[MovingPlatform] cycleSeconds must be > 0.01. Platform disabled.");
                enabled = false;
                return;
            }

            _phase += Time.fixedDeltaTime / cycleSeconds;
            float t = Mathf.Repeat(_phase, 1f);
            float wave = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f);
            // Sharpening the wave makes the ends hold still for a moment, which is where a player
            // stepping on or off most often fails.
            wave = Mathf.Lerp(wave, Mathf.SmoothStep(0f, 1f, wave), 1f - dwellSharpness);

            Vector3 target = _startPosition + offset * wave;
            Vector3 previous = body.position;
            body.MovePosition(target);
            LastDelta = target - previous;
        }
    }
}
