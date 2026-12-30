using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Renders the test scene from the player camera and writes a PNG, so a build run can show
    /// what the game actually looks like before an APK exists.
    /// </summary>
    public static class ScenePreview
    {
        private const int Width = 1600;
        private const int Height = 900;
        public const string OutputFolder = "Screenshots";
        public const string OutputPath = OutputFolder + "/preview.png";

        private static bool _waiting;
        private static DateTime _waitStartedUtc;

        public static void Capture()
        {
            // Same reason as BuildScript: run once the import queue has finished, not during it.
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
            RunCapture();
        }

        private static void RunCapture()
        {
            try
            {
                bool builtInThisRun = false;
                if (!File.Exists(SceneBuilder.ScenePath))
                {
                    Debug.Log("[Preview] scene missing; building it first");
                    try
                    {
                        SceneBuilder.BuildAll();
                    }
                    catch (Exception exception)
                    {
                        // A partial scene is still worth a picture, and the log says what broke.
                        Debug.LogWarning("[Preview] scene build failed, capturing what exists: " + exception);
                        builtInThisRun = true;
                    }
                }

                if (File.Exists(SceneBuilder.ScenePath))
                {
                    EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
                }
                else if (!builtInThisRun)
                {
                    Debug.LogWarning("[Preview] no scene asset on disk; capturing the open scene as it is");
                }

                Camera camera = FindCamera();
                if (camera == null)
                {
                    Debug.LogWarning("[Preview] no camera in the scene; adding a temporary one.");
                    GameObject temporary = new GameObject("PreviewCamera");
                    temporary.tag = "MainCamera";
                    temporary.transform.position = new Vector3(0f, 1.7f, -6f);
                    temporary.transform.rotation = Quaternion.Euler(5f, 0f, 0f);
                    camera = temporary.AddComponent<Camera>();
                    camera.clearFlags = CameraClearFlags.Skybox;
                }

                Directory.CreateDirectory(OutputFolder);

                RenderTexture target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                RenderTexture previous = RenderTexture.active;
                RenderTexture previousTarget = camera.targetTexture;

                camera.targetTexture = target;
                camera.Render();

                RenderTexture.active = target;
                Texture2D image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();

                File.WriteAllBytes(OutputPath, image.EncodeToPNG());

                camera.targetTexture = previousTarget;
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(image);
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);

                Debug.Log("[Preview] PASS screenshot written: " + OutputPath + " (" + new FileInfo(OutputPath).Length + " bytes)");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError("[Preview] FAILED: " + exception);
                EditorApplication.Exit(1);
            }
        }

        private static Camera FindCamera()
        {
            Camera[] cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            foreach (Camera candidate in cameras)
            {
                if (candidate.CompareTag("MainCamera"))
                {
                    return candidate;
                }
            }

            return cameras.Length > 0 ? cameras[0] : null;
        }
    }
}
