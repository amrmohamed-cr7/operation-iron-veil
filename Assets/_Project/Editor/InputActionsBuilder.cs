using System;
using System.IO;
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

        /// <summary>Fallback asset built from the same JSON when the importer is unavailable.</summary>
        public const string GeneratedPath = "Assets/_Project/Settings/IronVeilInput.asset";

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
            if (imported != null)
            {
                Debug.Log("[Input] Loaded input actions asset with maps: Gameplay, UI.");
                return imported;
            }

            // The importer can be unavailable while the editor is still importing the project.
            // The same JSON can be materialised as a real asset without the importer, and a scene
            // reference needs an asset on disk, so this keeps player input working either way.
            InputActionAsset materialised = MaterialiseFromJson();
            if (materialised != null)
            {
                return materialised;
            }

            Debug.LogError("[Input] Input actions asset could not be imported: " + AssetPath);
            return null;
        }

        private static InputActionAsset MaterialiseFromJson()
        {
            string sourcePath = AbsoluteProjectPath(AssetPath);
            if (sourcePath == null)
            {
                Debug.LogError("[Input] Input actions JSON is missing on disk: " + AssetPath);
                return null;
            }

            InputActionAsset already = AssetDatabase.LoadAssetAtPath<InputActionAsset>(GeneratedPath);
            if (already != null)
            {
                Debug.Log("[Input] Using the materialised input asset " + GeneratedPath);
                return already;
            }

            InputActionAsset asset;
            try
            {
                asset = InputActionAsset.FromJson(File.ReadAllText(sourcePath));
            }
            catch (Exception exception)
            {
                Debug.LogError("[Input] Input actions JSON could not be parsed: " + exception.Message);
                return null;
            }

            if (asset == null)
            {
                Debug.LogError("[Input] InputActionAsset.FromJson returned null.");
                return null;
            }

            asset.name = "IronVeilInput";
            AssetDatabase.CreateAsset(asset, GeneratedPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(GeneratedPath, ImportAssetOptions.ForceSynchronousImport);

            InputActionAsset saved = AssetDatabase.LoadAssetAtPath<InputActionAsset>(GeneratedPath);
            if (saved == null)
            {
                Debug.LogError("[Input] Materialised asset could not be reloaded: " + GeneratedPath);
                return null;
            }

            Debug.Log("[Input] Materialised the input actions into " + GeneratedPath +
                      " (maps: " + saved.actionMaps.Count + ")");
            return saved;
        }

        /// <summary>
        /// Asset paths are project-relative while the editor's working directory is not fixed in
        /// batchmode, so resolve against both the working directory and the project folder.
        /// </summary>
        private static string AbsoluteProjectPath(string assetPath)
        {
            string fromWorkingDirectory = Path.GetFullPath(assetPath);
            if (File.Exists(fromWorkingDirectory))
            {
                return fromWorkingDirectory;
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string fromProject = Path.Combine(projectRoot, assetPath);
            return File.Exists(fromProject) ? fromProject : null;
        }
    }
}
