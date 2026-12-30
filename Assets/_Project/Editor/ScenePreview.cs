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

        public static void Capture()
        {
            try
            {
                if (!File.Exists(SceneBuilder.ScenePath))
                {
                    Debug.Log("[Preview] scene missing; building it first");
                    SceneBuilder.BuildAll();
                }

                EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);

                Camera camera = FindCamera();
                if (camera == null)
                {
                    Debug.LogError("[Preview] FAILED: no camera in the scene.");
                    EditorApplication.Exit(1);
                    return;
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
