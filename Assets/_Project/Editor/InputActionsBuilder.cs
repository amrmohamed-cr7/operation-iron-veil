using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Generates the Input Actions asset from code so the bindings are reviewable in the
    /// repository and reproducible in CI. Gameplay and UI maps are kept separate: the gameplay
    /// map is gated by the game state, the UI map (pause) stays available while paused.
    /// </summary>
    public static class InputActionsBuilder
    {
        public const string AssetPath = "Assets/_Project/Settings/IronVeilInput.inputactions";

        public static InputActionAsset EnsureInputAsset()
        {
            // The asset is authored in the repository as JSON. Building it through the Input System
            // setup API throws a NullReferenceException inside DeferBindingResolution in batchmode,
            // which is what stopped the scene from being built in CI.
            InputActionAsset existing = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            if (existing != null)
            {
                return existing;
            }

            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceSynchronousImport);

            InputActionAsset imported = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            if (imported == null)
            {
                Debug.LogError("[Input] Input actions asset could not be imported: " + AssetPath);
                return null;
            }

            Debug.Log("[Input] Loaded input actions asset with maps: Gameplay, UI.");
            return imported;
        }
    }
}
