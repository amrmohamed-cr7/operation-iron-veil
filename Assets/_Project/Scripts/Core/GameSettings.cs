using System;
using UnityEngine;

namespace IronVeil.Core
{
    /// <summary>
    /// Small serializable settings model. Only settings that are actually connected to a
    /// runtime system live here. Values are clamped on load so a malformed or hand-edited
    /// PlayerPrefs entry can never push a system into an invalid range.
    /// </summary>
    [Serializable]
    public sealed class GameSettings
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;

        [Range(0.2f, 3f)] public float lookSensitivity = 1f;
        [Range(0.5f, 2f)] public float verticalSensitivityMultiplier = 1f;
        public bool invertY = false;

        // Planned for the combat milestone: applied only while aiming. Not exposed in the HUD yet.
        [Range(0.1f, 1f)] public float aimSensitivityMultiplier = 0.65f;

        [Range(0.75f, 1.35f)] public float hudScale = 1f;
        [Range(0.3f, 1f)] public float hudOpacity = 0.9f;

        public bool headBobEnabled = false;
        [Range(0f, 1f)] public float headBobAmount = 0.5f;

        public bool showDebugOverlay = false;

        public void Validate()
        {
            if (version <= 0 || version > CurrentVersion)
            {
                version = CurrentVersion;
            }

            lookSensitivity = ClampFinite(lookSensitivity, 0.2f, 3f, 1f);
            verticalSensitivityMultiplier = ClampFinite(verticalSensitivityMultiplier, 0.5f, 2f, 1f);
            aimSensitivityMultiplier = ClampFinite(aimSensitivityMultiplier, 0.1f, 1f, 0.65f);
            hudScale = ClampFinite(hudScale, 0.75f, 1.35f, 1f);
            hudOpacity = ClampFinite(hudOpacity, 0.3f, 1f, 0.9f);
            headBobAmount = ClampFinite(headBobAmount, 0f, 1f, 0.5f);
        }

        public GameSettings Clone()
        {
            return (GameSettings)MemberwiseClone();
        }

        private static float ClampFinite(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }

            return Mathf.Clamp(value, min, max);
        }
    }
}
