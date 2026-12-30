using System.IO;
using UnityEditor;
using UnityEngine;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Prints what the asset database thinks the downloaded art is. Used by CI to explain a
    /// texture that will not load, instead of guessing.
    /// </summary>
    public static class AssetTypeReport
    {
        private static readonly string[] Paths =
        {
            EditorReadiness.ProbeAssetPath,
            "Assets/_Project/Art/Textures/Ground054/Ground054_2K-JPG_NormalGL.jpg",
            "Assets/_Project/Art/Models/barrel_03/barrel_03_diff_2k.jpg",
            "Assets/_Project/Art/Models/barrel_03/barrel_03_2k.fbx"
        };

        public static void Report()
        {
            EditorReadiness.WhenAssetReady(Run, EditorReadiness.ProbeAssetPath, 12.0, "Report");
        }

        private static void Run()
        {
            foreach (string path in Paths)
            {
                System.Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
                Object main = AssetDatabase.LoadAssetAtPath<Object>(path);
                Object texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                string guid = AssetDatabase.AssetPathToGUID(path);
                bool onDisk = File.Exists(Path.GetFullPath(Path.Combine(
                    Path.GetFullPath(Path.Combine(Application.dataPath, "..")), path)));

                Debug.Log("[AssetType] " + path +
                          " | exists=" + onDisk +
                          " | guid=" + guid +
                          " | mainType=" + (type == null ? "null" : type.FullName) +
                          " | mainAsset=" + (main == null ? "null" : main.GetType().Name) +
                          " | asTexture2D=" + (texture == null ? "null" : "ok"));

                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null)
                {
                    Debug.Log("[AssetType]   importer=" + importer.GetType().Name +
                              " textureType=" + importer.textureType +
                              " compression=" + importer.textureCompression +
                              " maxSize=" + importer.maxTextureSize);
                }
                else
                {
                    Debug.Log("[AssetType]   importer=none");
                }
            }

            EditorApplication.Exit(0);
        }
    }
}
