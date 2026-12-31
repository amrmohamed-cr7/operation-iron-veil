using UnityEngine;

namespace IronVeil.Physics
{
    /// <summary>
    /// A prop the player can push. It owns its Rigidbody and its reset state; nothing else writes
    /// its Transform. Reset restores the authored pose and clears velocity so a test can repeat.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PushableProp : MonoBehaviour
    {
        [Header("Body")]
        [SerializeField] private float mass = 12f;
        [SerializeField] private float drag = 0.4f;
        [SerializeField] private float angularDrag = 0.6f;
        [Tooltip("Centre of mass height offset; lower keeps the prop from tipping over.")]
        [SerializeField] private float centreOfMassHeight = 0.35f;

        private Rigidbody _body;
        private Vector3 _authoredPosition;
        private Quaternion _authoredRotation;

        public Rigidbody Body => _body;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            if (_body == null)
            {
                Debug.LogError("[PushableProp] Rigidbody missing. Prop disabled.");
                enabled = false;
                return;
            }

            _body.mass = mass;
            _body.drag = drag;
            _body.angularDrag = angularDrag;
            _body.centerOfMass = new Vector3(0f, centreOfMassHeight, 0f);
            _authoredPosition = transform.position;
            _authoredRotation = transform.rotation;
        }

        /// <summary>Safe to call repeatedly: restores pose, clears motion and re-enables the body.</summary>
        public void ResetToAuthoredPose()
        {
            if (_body == null)
            {
                return;
            }

            _body.velocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.position = _authoredPosition;
            _body.rotation = _authoredRotation;
            _body.Sleep();
        }
    }
}
