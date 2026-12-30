using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// One measurement instead of a guess: how long does this runner take to import a single
    /// downloaded CC0 texture, and does the import finish at all? The answer separates an import
    /// hang (the editor never gets through the queue) from a path/loading problem (the import
    /// finishes and the material simply looked in the wrong place).
    /// </summary>
    public static class ArtImportProbe
    {
        private const string ColorTexture = "Assets/_Project/Art/Textures/Ground054/Ground054_2K-JPG_Color.jpg";
        private const string NormalTexture = "Assets/_Project/Art/Textures/Ground054/Ground054_2K-JPG_NormalGL.jpg";

        public static void Run()
        {
            // Wait for a script asset, not the texture: waiting on the texture would fold the very
            // import being measured into the readiness gate.
            EditorReadiness.WhenAssetReady(Measure, EditorReadiness.ProbeScriptPath, 8.0, "Probe", false);
        }

        private static void Measure()
        {
            Log("art_root_exists=" + Directory.Exists("Assets/_Project/Art") +
                " skip_art=" + EditorReadiness.SkipArtProbe);
            MeasureOne(ColorTexture, "color");
            MeasureOne(NormalTexture, "normal");
            EditorApplication.Exit(0);
        }

        private static void MeasureOne(string path, string label)
        {
            if (!File.Exists(path))
            {
                Log("MISSING " + label + " " + path);
                return;
            }

            Stopwatch watch = Stopwatch.StartNew();
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            long importMs = watch.ElapsedMilliseconds;

            watch.Restart();
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            long loadMs = watch.ElapsedMilliseconds;

            if (texture == null)
            {
                Log("RESULT " + label + " import_ms=" + importMs + " load_ms=" + loadMs + " loaded=False");
                return;
            }

            Log("RESULT " + label + " import_ms=" + importMs + " load_ms=" + loadMs +
                " loaded=True size=" + texture.width + "x" + texture.height +
                " format=" + texture.format);
        }

        private static void Log(string message)
        {
            UnityEngine.Debug.Log("[Probe] " + message);
        }
    }
}
