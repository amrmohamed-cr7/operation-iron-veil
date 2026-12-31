using UnityEngine;

namespace IronVeil.Physics
{
    /// <summary>
    /// A pad that restores every pushable prop in the arena to its authored pose. It is a trigger
    /// volume on the TriggerZone layer, so it can never block or push anything by itself.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class ResetStation : MonoBehaviour
    {
        [SerializeField] private bool resetOnPlayerEnter = true;
        [SerializeField] private bool logResets = true;

        private PushableProp[] _props;

        private void Awake()
        {
            Collider volume = GetComponent<Collider>();
            if (volume != null)
            {
                volume.isTrigger = true;
            }

            gameObject.layer = PhysicsLayers.TriggerZone;
            _props = FindObjectsByType<PushableProp>(FindObjectsSortMode.None);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!resetOnPlayerEnter)
            {
                return;
            }

            if (other.GetComponentInParent<CharacterController>() == null)
            {
                return;
            }

            ResetAll();
        }

        /// <summary>Safe to call more than once and from the Inspector button below.</summary>
        public void ResetAll()
        {
            if (_props == null)
            {
                _props = FindObjectsByType<PushableProp>(FindObjectsSortMode.None);
            }

            foreach (PushableProp prop in _props)
            {
                if (prop != null)
                {
                    prop.ResetToAuthoredPose();
                }
            }

            if (logResets)
            {
                Debug.Log("[Reset] " + _props.Length + " prop(s) restored to their authored pose");
            }
        }
    }
}
