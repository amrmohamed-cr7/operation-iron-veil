using IronVeil.Player;
using UnityEngine;

namespace IronVeil.Core
{
    /// <summary>
    /// Development safety net: if the player falls out of the test area, put them back on the
    /// spawn point. This is not a checkpoint system.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class FallResetZone : MonoBehaviour
    {
        [SerializeField] private PlayerMotor player;
        [SerializeField] private Transform spawn;
        [SerializeField] private bool logResets = true;

        private void Awake()
        {
            Collider zone = GetComponent<Collider>();
            if (zone != null)
            {
                zone.isTrigger = true;
            }

            if (player == null)
            {
                player = FindObjectOfType<PlayerMotor>();
            }

            if (player == null || spawn == null)
            {
                Debug.LogWarning("[FallReset] Missing player or spawn reference. The reset zone is inactive.");
                enabled = false;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!enabled)
            {
                return;
            }

            if (other.GetComponentInParent<PlayerMotor>() == null)
            {
                return;
            }

            player.TeleportTo(spawn.position + Vector3.up * 0.1f);

            if (logResets)
            {
                Debug.Log("[FallReset] Player returned to spawn.");
            }
        }
    }
}
