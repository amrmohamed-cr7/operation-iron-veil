using UnityEngine;

namespace IronVeil.Core
{
    /// <summary>
    /// Local preference storage. PlayerPrefs is convenience storage for a handful of
    /// settings, not secure storage and not campaign save data.
    /// </summary>
    public static class SettingsService
    {
        private const string PrefsKey = "ironveil.settings.v1";

        private static GameSettings _current;

        public static GameSettings Current
        {
            get
            {
                if (_current == null)
                {
                    Load();
                }

                return _current;
            }
        }

        public static void Load()
        {
            string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
            GameSettings loaded = null;

            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    loaded = JsonUtility.FromJson<GameSettings>(json);
                }
                catch (System.Exception exception)
                {
                    Debug.LogWarning("[Settings] Stored settings could not be parsed, using defaults: " + exception.Message);
                }
            }

            _current = loaded ?? new GameSettings();
            _current.Validate();
        }

        public static void Save()
        {
            if (_current == null)
            {
                return;
            }

            _current.Validate();
            PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(_current));
            PlayerPrefs.Save();
        }

        /// <summary>Drops cached state so a scene reload starts from stored values.</summary>
        public static void Invalidate()
        {
            _current = null;
        }
    }
}
