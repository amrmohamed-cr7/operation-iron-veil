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
        private const string ColorTexture = "art/Textures/Ground054/Ground054_2K-JPG_Color.jpg";
        private const string NormalTexture = "art/Textures/Ground054/Ground054_2K-JPG_NormalGL.jpg";

        public static void Run()
        {
            // Wait for a script asset, not the texture: waiting on the texture would fold the very
            // import being measured into the readiness gate.
            EditorReadiness.WhenAssetReady(Measure, EditorReadiness.ProbeScriptPath, 8.0, "Probe", false);
        }

        private static void Measure()
        {
            Log("art_root_exists=" + Directory.Exists("art") +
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
            byte[] bytes = File.ReadAllBytes(path);
            long readMs = watch.ElapsedMilliseconds;

            watch.Restart();
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            bool decoded = texture.LoadImage(bytes);
            long decodeMs = watch.ElapsedMilliseconds;

            Log("RESULT " + label + " read_ms=" + readMs + " decode_ms=" + decodeMs +
                " decoded=" + decoded + " bytes=" + bytes.Length +
                (decoded ? " size=" + texture.width + "x" + texture.height : string.Empty));
        }

        private static void Log(string message)
        {
            UnityEngine.Debug.Log("[Probe] " + message);
        }
    }
}
