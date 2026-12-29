using UnityEngine;

namespace IronVeil.Core
{
    /// <summary>Marks the deterministic start position and facing for the player.</summary>
    public sealed class SpawnPoint : MonoBehaviour
    {
        public Vector3 Position => transform.position;
        public float Yaw => transform.eulerAngles.y;
    }
}
