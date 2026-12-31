using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// CI build entry point: regenerate the scene and prefab, verify the wiring, then build the
    /// Android APK. Every stage logs a single PASS/FAIL line and a failure exits non-zero so the
    /// workflow cannot report a green build for a broken project.
    /// </summary>
    public static class BuildScript
    {
        public const string ApkOutputPath = "build/iron-veil.apk";

        public static void Build()
        {
            // -executeMethod runs while the project is still importing. Working or exiting during
            // that import leaves the artifact database unusable for every later process, so wait
            // until a real asset can be loaded before touching anything.
            EditorReadiness.WhenAssetReady(RunBuild, EditorReadiness.ProbeAssetPath, 12.0, "Build");
        }

        private static void RunBuild()
        {
            try
            {
                Directory.CreateDirectory("build");

                if (!InputHandlingIsInputSystemOnly())
                {
                    Debug.LogError("[Build] FAIL Active Input Handling is not set to the Input System package. " +
                                   "Run ProjectSetup.Configure in its own editor process first.");
                    EditorApplication.Exit(4);
                    return;
                }

                // The build process does not run ProjectSetup, so decide the pipeline from the
                // project state: no default pipeline means this is a built-in fallback build.
                MaterialLibrary.ForceBuiltIn = GraphicsSettings.defaultRenderPipeline == null;
                Debug.Log("[Build] pipeline: " + (MaterialLibrary.ForceBuiltIn ? "built-in (fallback)" : "URP"));

                Debug.Log("[Build] Stage 1/3: generating the physics test arena.");
                PhysicsArenaBuilder.BuildAll();

                Debug.Log("[Build] Stage 2/3: verifying scene wiring.");
                if (!SceneIntegrityCheck.Verify())
                {
                    Debug.LogError("[Build] FAIL integrity check. Build aborted.");
                    EditorApplication.Exit(2);
                    return;
                }

                Debug.Log("[Build] Stage 3/3: building Android APK.");
                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                // Mono + ARMv7: the fastest path to an installable APK on a 2-vCPU runner.
                PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android,
                    ScriptingImplementation.Mono2x);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7;
                Debug.Log("[Build] scripting backend Mono2x, architectures ARMv7, minSdk " +
                          (int)PlayerSettings.Android.minSdkVersion);

                // The Input System's build preprocessor dereferences InputSystem.settings, which is
                // null when the package never produced its settings asset in this project. A
                // temporary instance is enough for the build and avoids an NRE mid-preprocess.
                // Reading InputSystem.settings itself throws when the module never initialised in
                // this process, so this is best effort only: the package logs the same failure in
                // its own build preprocessor and the build carries on.
                try
                {
                    if (UnityEngine.InputSystem.InputSystem.settings == null)
                    {
                        UnityEngine.InputSystem.InputSystem.settings =
                            ScriptableObject.CreateInstance<UnityEngine.InputSystem.InputSettings>();
                        Debug.Log("[Build] created in-memory Input System settings");
                    }
                }
                catch (Exception inputException)
                {
                    Debug.LogWarning("[Build] Input System settings unavailable in this process: " +
                                     inputException.GetType().Name);
                }

                // Initialise the player compilation pipeline for Android explicitly: without a
                // target switch in this process, BuildPlayer throws "Must set an output directory
                // through SetCompileScriptsOutputDirectory before compiling".
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    Debug.Log("[Build] switching the active build target to Android");
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                }

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = new[] { PhysicsArenaBuilder.ScenePath },
                    locationPathName = ApkOutputPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;

                if (summary.result != BuildResult.Succeeded)
                {
                    Debug.LogError("[Build] FAIL result=" + summary.result + " errors=" + summary.totalErrors +
                                   " warnings=" + summary.totalWarnings);
                    EditorApplication.Exit(3);
                    return;
                }

                FileInfo apk = new FileInfo(ApkOutputPath);
                Debug.Log("[Build] PASS apk=" + ApkOutputPath + " bytes=" + (apk.Exists ? apk.Length : 0) +
                          " time=" + summary.totalTime + " errors=" + summary.totalErrors +
                          " warnings=" + summary.totalWarnings);
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError("[Build] EXCEPTION " + exception);
                EditorApplication.Exit(1);
            }
        }

        private static bool InputHandlingIsInputSystemOnly()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0)
            {
                return false;
            }

            SerializedObject settings = new SerializedObject(assets[0]);
            SerializedProperty handler = settings.FindProperty("activeInputHandler");
            if (handler == null)
            {
                return false;
            }

            Debug.Log("[Build] activeInputHandler=" + handler.intValue);
            return handler.intValue == 1;
        }
    }
}
