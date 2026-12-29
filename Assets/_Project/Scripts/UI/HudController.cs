using IronVeil.Core;
using UnityEngine;

namespace IronVeil.UI
{
    /// <summary>
    /// Applies HUD scale and opacity from the settings model to the interactive control group.
    /// Scaling happens on a dedicated container so the full-screen look region keeps its pointer
    /// mapping, and opacity is applied through a CanvasGroup so raycast behaviour is unchanged.
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        [SerializeField] private RectTransform scaleRoot;
        [SerializeField] private CanvasGroup controlGroup;

        private void Awake()
        {
            if (scaleRoot == null)
            {
                scaleRoot = GetComponent<RectTransform>();
            }

            if (controlGroup == null)
            {
                controlGroup = GetComponent<CanvasGroup>();
            }

            Apply();
        }

        public void Apply()
        {
            GameSettings settings = SettingsService.Current;

            if (scaleRoot != null)
            {
                scaleRoot.localScale = Vector3.one * settings.hudScale;
            }

            if (controlGroup != null)
            {
                controlGroup.alpha = settings.hudOpacity;
            }
        }

        /// <summary>Called by the settings UI after a change; persisted once per change.</summary>
        public void ApplyAndSave()
        {
            SettingsService.Save();
            Apply();
        }
    }
}
