using UnityEngine;

namespace IronVeil.Core
{
    /// <summary>
    /// Applies one documented frame pacing policy. Nothing else in the project changes
    /// Application.targetFrameRate or QualitySettings.vSyncCount.
    /// </summary>
    public sealed class FrameRateController : MonoBehaviour
    {
        [SerializeField] private int targetFrameRate = 60;
        [SerializeField] private bool useVSync = false;

        private void Awake()
        {
            Apply();
        }

        public void Apply()
        {
            QualitySettings.vSyncCount = useVSync ? 1 : 0;
            Application.targetFrameRate = targetFrameRate > 0 ? targetFrameRate : -1;
        }
    }
}
