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
        public const string CloseupPath = OutputFolder + "/preview-closeup.png";

        public static void Capture()
        {
            // Same reason as BuildScript: run once the assets are readable, not during the import.
            EditorReadiness.WhenAssetReady(RunCapture, EditorReadiness.ProbeAssetPath, 12.0, "Preview");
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

                RepairBrokenMaterials();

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

                // A second frame from a metre away: at the player camera the props are a few dozen
                // pixels wide, so their texture detail cannot be judged from the wide shot.
                Vector3 restorePosition = camera.transform.position;
                Quaternion restoreRotation = camera.transform.rotation;
                camera.transform.position = new Vector3(-9.4f, 1.55f, -3.2f);
                camera.transform.rotation = Quaternion.Euler(6f, 214f, 0f);
                CaptureTo(camera, CloseupPath);
                camera.transform.position = restorePosition;
                camera.transform.rotation = restoreRotation;

                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError("[Preview] FAILED: " + exception);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// The asset database on this runner fails to re-import generated materials ("Build asset
        /// version error"), so a scene reopened from disk can point at a material that is not
        /// there and Unity paints those objects magenta. Re-assign anything broken by name before
        /// the picture is taken, and say what was repaired.
        /// </summary>
        private static void RepairBrokenMaterials()
        {
            Renderer[] renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            int repaired = 0;
            foreach (Renderer renderer in renderers)
            {
                Material material = renderer.sharedMaterial;
                bool broken = material == null || material.shader == null ||
                              material.shader.name == "Hidden/InternalErrorShader" ||
                              material.shader.name.StartsWith("Hidden/");
                if (!broken)
                {
                    continue;
                }

                string modelId = SceneBuilder.ModelIdFor(renderer.gameObject.name);
                Material replacement = modelId != null
                    ? MaterialLibrary.ModelFallbackMaterial(modelId, 0.3f, 0.3f)
                    : MaterialLibrary.AmbientCg("Metal032", "M_PreviewFallback", 0.35f, 0.2f, Vector2.one);
                if (replacement == null)
                {
                    continue;
                }

                renderer.sharedMaterial = replacement;
                repaired++;
                Debug.Log("[Preview] repaired material on " + renderer.gameObject.name + " -> " + replacement.name);
            }

            Debug.Log("[Preview] material repair pass: " + repaired + " renderer(s) repaired of " + renderers.Length);
        }

        private static void CaptureTo(Camera camera, string path)
        {
            RenderTexture target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();

            RenderTexture.active = target;
            Texture2D image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());

            camera.targetTexture = previousTarget;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            Debug.Log("[Preview] close-up written: " + path + " (" + new FileInfo(path).Length + " bytes)");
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
