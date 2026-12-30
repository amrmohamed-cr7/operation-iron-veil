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

        private static bool _waiting;
        private static DateTime _waitStartedUtc;

        public static void Build()
        {
            // -executeMethod runs during the project's first import, where AssetDatabase returns
            // null for assets that are still importing (textures, prefabs). A single delayCall is
            // not enough: the import queue can still be running. Wait until the editor is idle.
            _waitStartedUtc = DateTime.UtcNow;
            _waiting = true;
            EditorApplication.update += WaitForIdle;
        }

        private static void WaitForIdle()
        {
            bool busy = EditorApplication.isCompiling || EditorApplication.isUpdating;
            bool timedOut = (DateTime.UtcNow - _waitStartedUtc).TotalMinutes > 20.0;
            if (busy && !timedOut)
            {
                return;
            }

            EditorApplication.update -= WaitForIdle;
            if (!_waiting)
            {
                return;
            }

            _waiting = false;
            if (busy)
            {
                Debug.LogWarning("[Build] editor still importing after 20 minutes; building anyway.");
            }

            RunBuild();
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

                Debug.Log("[Build] Stage 1/3: generating scene and prefab.");
                SceneBuilder.BuildAll();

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
                PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android,
                    ScriptingImplementation.Mono2x);

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = new[] { SceneBuilder.ScenePath },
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
