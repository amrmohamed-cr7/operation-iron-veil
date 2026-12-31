using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// One-shot project configuration. Runs in a separate Unity process before the build so that
    /// changes which require a domain reload (active input handling, colour space) are picked up
    /// by the build process that follows.
    /// </summary>
    public static class ProjectSetup
    {
        public const string PackageId = "com.amr.ironveil";
        public const string ProductName = "OPERATION IRON VEIL";

        public static void Configure()
        {
            // -executeMethod runs while Unity is still importing the project. Exiting the editor
            // during that import leaves the artifact database unusable for every later process
            // ("Import Error Code 4: Build asset version error"), so wait for a readable asset.
            EditorReadiness.WhenAssetReady(RunConfigure, EditorReadiness.ProbeScriptPath, 12.0, "Setup", false);
        }

        private static void RunConfigure()
        {
            try
            {
                // A freshly resolved package set can still be importing when this runs, and URP
                // asset creation loads package textures. Finish any pending import first.
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                ConfigureLayers();
                ConfigurePlayerSettings();
                ConfigureInputHandler();
                // The URP package is intentionally absent: in this CI runner URP's editor
                // postprocessors throw while importing the generated materials, which aborts the
                // whole asset import queue (no textures, no input actions asset). The project runs
                // on the built-in pipeline, which imports cleanly and renders the same scene.
                MaterialLibrary.ForceBuiltIn = true;
                GraphicsSettings.defaultRenderPipeline = null;
                QualitySettings.renderPipeline = null;
                Debug.Log("[Setup] pipeline: built-in (URP package removed)");
                ConfigureQualityLevels();
                PhysicsMaterials.CreateAll();
                Debug.Log("[Setup] PhysicMaterial assets written to " + PhysicsMaterials.Root);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[Setup] PASS project configuration written.");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError("[Setup] FAILED: " + exception);
                EditorApplication.Exit(1);
            }
        }

        private static void ConfigureLayers()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogError("[Setup] TagManager.asset could not be loaded; layer names are not configured.");
                return;
            }

            SerializedObject tagManager = new SerializedObject(assets[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            if (layers == null || !layers.isArray)
            {
                Debug.LogError("[Setup] TagManager layers property was not found.");
                return;
            }

            SetLayer(layers, Layers.Environment, "Environment");
            SetLayer(layers, Layers.Player, "Player");
            SetLayer(layers, Layers.Interactive, "Interactive");
            SetLayer(layers, Layers.TriggerZone, "TriggerZone");
            SetLayer(layers, Layers.Debris, "Debris");
            SetLayer(layers, Layers.MovingPlatform, "MovingPlatform");

            tagManager.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[Setup] Layers configured: Environment=" + Layers.Environment + " Player=" + Layers.Player +
                      " Interactive=" + Layers.Interactive + " TriggerZone=" + Layers.TriggerZone +
                      " Debris=" + Layers.Debris + " MovingPlatform=" + Layers.MovingPlatform);

            ConfigureCollisionMatrix();
        }

        /// <summary>
        /// The collision matrix from PhysicsLayers, applied explicitly. Anything not listed keeps
        /// Unity's default (collides with everything), so each exclusion is a deliberate decision.
        /// </summary>
        private static void ConfigureCollisionMatrix()
        {
            // Start from the engine default, then carve out the pairs that must not interact.
            for (int a = 0; a < 32; a++)
            {
                for (int b = 0; b < 32; b++)
                {
                    UnityEngine.Physics.IgnoreLayerCollision(a, b, false);
                }
            }

            // Trigger volumes never block anything: every collider on the TriggerZone layer is a
            // trigger, so keeping the pair enabled only lets the events fire. Disabling the pair
            // would silence OnTriggerEnter too, which is what made the reset pad dead.
            UnityEngine.Physics.IgnoreLayerCollision(Layers.TriggerZone, Layers.Environment, true);
            UnityEngine.Physics.IgnoreLayerCollision(Layers.TriggerZone, Layers.Debris, true);
            UnityEngine.Physics.IgnoreLayerCollision(Layers.TriggerZone, Layers.MovingPlatform, true);
            UnityEngine.Physics.IgnoreLayerCollision(Layers.TriggerZone, Layers.Player, false);
            UnityEngine.Physics.IgnoreLayerCollision(Layers.TriggerZone, Layers.Interactive, false);

            // A debris burst must never shove the player around.
            UnityEngine.Physics.IgnoreLayerCollision(Layers.Debris, Layers.Player, true);
            UnityEngine.Physics.IgnoreLayerCollision(Layers.Debris, Layers.MovingPlatform, true);

            Debug.Log("[Setup] Collision matrix applied: TriggerZone reports trigger events for Player and Interactive, " +
                      "Debris ignores Player and MovingPlatform.");
        }

        private static void SetLayer(SerializedProperty layers, int index, string name)
        {
            if (index < 0 || index >= layers.arraySize)
            {
                Debug.LogError("[Setup] Layer index " + index + " is outside the TagManager array.");
                return;
            }

            layers.GetArrayElementAtIndex(index).stringValue = name;
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "Amr Mohamed";
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.forceSDCardPermission = false;

            // Branch hyp-mono: Mono + ARMv7 builds in a few minutes instead of an hour of IL2CPP,
            // which matters while iterating. It installs on any phone that still supports 32-bit.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.Mono2x);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7;

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            PlayerSettings.colorSpace = ColorSpace.Linear;


            Debug.Log("[Setup] Player settings: package=" + PackageId + " landscape, minSdk=23, ARMv7, Mono, GLES3, Linear.");
        }

        /// <summary>
        /// Active Input Handling is stored as an integer in ProjectSettings.asset and only takes
        /// effect after a domain reload, which is why the build runs in a second Unity process.
        /// </summary>
        private static void ConfigureInputHandler()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogError("[Setup] ProjectSettings.asset could not be loaded; input handling is unchanged.");
                return;
            }

            SerializedObject settings = new SerializedObject(assets[0]);
            SerializedProperty handler = settings.FindProperty("activeInputHandler");
            if (handler == null)
            {
                Debug.LogError("[Setup] activeInputHandler property was not found.");
                return;
            }

            handler.intValue = 1; // 0 = legacy, 1 = Input System package, 2 = both
            settings.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[Setup] Active Input Handling set to Input System package (1).");
        }

        private static void ConfigureQualityLevels()
        {
            string[] names = QualitySettings.names;
            int count = names != null ? names.Length : 0;
            if (count == 0)
            {
                Debug.LogWarning("[Setup] No quality levels found.");
                return;
            }

            int preferred = 0;
            for (int i = 0; i < count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                float t = count > 1 ? i / (float)(count - 1) : 1f;
                QualitySettings.shadowDistance = Mathf.Lerp(18f, 45f, t);
                QualitySettings.lodBias = Mathf.Lerp(0.7f, 1.8f, t);
                QualitySettings.antiAliasing = 0;
                QualitySettings.vSyncCount = 0;
                QualitySettings.anisotropicFiltering = i >= count - 2
                    ? AnisotropicFiltering.Enable
                    : AnisotropicFiltering.Disable;
            }

            preferred = Mathf.Clamp(count - 1, 0, count - 1);
            QualitySettings.SetQualityLevel(preferred, true);
            Debug.Log("[Setup] Quality levels configured (" + count + "), active level " + preferred + ".");
        }
    }

    /// <summary>Layer indices used by the project. Kept in one place so masks cannot drift.</summary>
    public static class Layers
    {
        public const int Environment = 8;
        public const int Player = 9;
        public const int Interactive = 10;
        public const int TriggerZone = 11;
        public const int Debris = 12;
        public const int MovingPlatform = 13;

        public const int EnvironmentMask = 1 << Environment;
        public const int PlayerMask = 1 << Player;
        public const int InteractiveMask = 1 << Interactive;
        public const int TriggerZoneMask = 1 << TriggerZone;

        public const int MovingPlatformMask = 1 << MovingPlatform;

        // A platform the player can stand on is ground and it is also a wall, so both masks carry it.
        public const int BlockingMask = EnvironmentMask | InteractiveMask | MovingPlatformMask;
        public const int GroundMask = EnvironmentMask | InteractiveMask | MovingPlatformMask;
    }
}
