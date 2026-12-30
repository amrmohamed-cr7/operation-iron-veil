using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Import settings for the CC0 art downloaded by tools/fetch_assets.sh. Textures are imported
    /// as ASTC for Android, normal maps are recognised by name, and models skip animation data.
    /// </summary>
    public sealed class ArtPostprocessor : AssetPostprocessor
    {
        private const string ArtRoot = "Assets/_Project/Art/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot))
            {
                return;
            }

            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null)
            {
                return;
            }

            string fileName = Path.GetFileName(assetPath).ToLowerInvariant();

            if (assetPath.ToLowerInvariant().EndsWith(".hdr"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }

            bool isNormal = fileName.Contains("_nor") || fileName.Contains("_normal");
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !isNormal;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;

            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 2048;
            android.format = isNormal ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
            android.compressionQuality = 100;
            importer.SetPlatformTextureSettings(android);
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ArtRoot))
            {
                return;
            }

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null)
            {
                return;
            }

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.isReadable = false;
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(ArtRoot))
            {
                return;
            }

            AudioImporter importer = assetImporter as AudioImporter;
            if (importer == null)
            {
                return;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.8f;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = true;
            importer.loadInBackground = false;
        }
    }

    /// <summary>Builds URP/Lit materials from the downloaded CC0 texture sets.</summary>
    public static class MaterialLibrary
    {
        public const string MaterialRoot = "Assets/_Project/Art/Materials";
        public const string TextureRoot = "Assets/_Project/Art/Textures";
        public const string ModelRoot = "Assets/_Project/Art/Models";

        private const string LitShaderName = "Universal Render Pipeline/Lit";

        /// <summary>Set when the project runs on the built-in pipeline, so materials use Standard.</summary>
        public static bool ForceBuiltIn;

        public static Material AmbientCg(string textureSetId, string materialName, float smoothness, float metallic, Vector2 tiling)
        {
            Directory.CreateDirectory(MaterialRoot);
            string assetPath = MaterialRoot + "/" + materialName + ".mat";

            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            string folder = TextureRoot + "/" + textureSetId;
            Texture2D baseMap = LoadTexture(folder + "/" + textureSetId + "_2K-JPG_Color.jpg");
            Texture2D normalMap = LoadTexture(folder + "/" + textureSetId + "_2K-JPG_NormalGL.jpg");

            Material material = CreateLit(materialName, baseMap, normalMap, smoothness, metallic, tiling);
            AssetDatabase.CreateAsset(material, assetPath);
            return material;
        }

        /// <summary>
        /// Builds one material per diffuse texture found in the model folder. Poly Haven ships
        /// separate *_diff_2k.jpg and *_nor_dx_2k.jpg maps per surface.
        /// </summary>
        public static Dictionary<string, Material> ModelMaterials(string modelId, float smoothness, float metallic)
        {
            Directory.CreateDirectory(MaterialRoot);
            Dictionary<string, Material> result = new Dictionary<string, Material>();
            string folder = ModelRoot + "/" + modelId;

            if (!Directory.Exists(folder))
            {
                Debug.LogError("[Art] Model folder not found: " + folder);
                return result;
            }

            string[] diffuseFiles = Directory.GetFiles(folder, "*_diff_2k.jpg");
            foreach (string diffuseFile in diffuseFiles)
            {
                string fileName = Path.GetFileNameWithoutExtension(diffuseFile);
                string prefix = fileName.Replace("_diff_2k", string.Empty);
                string materialName = modelId + "_" + prefix;
                string assetPath = MaterialRoot + "/" + materialName + ".mat";

                Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (material == null)
                {
                    Texture2D baseMap = LoadTexture(diffuseFile);
                    Texture2D normalMap = LoadTexture(folder + "/" + prefix + "_nor_dx_2k.jpg");
                    material = CreateLit(materialName, baseMap, normalMap, smoothness, metallic, Vector2.one);
                    AssetDatabase.CreateAsset(material, assetPath);
                }

                result[prefix.ToLowerInvariant()] = material;
            }

            if (result.Count == 0)
            {
                Debug.LogWarning("[Art] No diffuse textures found for model " + modelId + ".");
            }

            return result;
        }

        public static Material Skybox(string hdriAssetPath)
        {
            Directory.CreateDirectory(MaterialRoot);
            string assetPath = MaterialRoot + "/M_Sky.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            Shader shader = Shader.Find("Skybox/Panoramic");
            if (shader == null)
            {
                Debug.LogError("[Art] Skybox/Panoramic shader was not found.");
                return null;
            }

            Material material = new Material(shader) { name = "M_Sky" };
            Texture2D hdri = AssetDatabase.LoadAssetAtPath<Texture2D>(hdriAssetPath);
            if (hdri != null)
            {
                material.SetTexture("_MainTex", hdri);
            }

            material.SetFloat("_Exposure", 1f);
            AssetDatabase.CreateAsset(material, assetPath);
            return material;
        }

        private static Material CreateLit(string name, Texture2D baseMap, Texture2D normalMap, float smoothness,
            float metallic, Vector2 tiling)
        {
            Shader shader = ForceBuiltIn ? Shader.Find("Standard") : Shader.Find(LitShaderName);
            if (shader == null)
            {
                Debug.LogWarning("[Art] " + LitShaderName + " was not found. Falling back to the built-in Standard shader.");
                shader = Shader.Find("Standard");
            }

            Material material = new Material(shader) { name = name };

            if (baseMap != null)
            {
                material.SetTexture("_BaseMap", baseMap);
                material.SetTextureScale("_BaseMap", tiling);
                material.SetColor("_BaseColor", Color.white);
            }

            if (normalMap != null)
            {
                material.SetTexture("_BumpMap", normalMap);
                material.SetTextureScale("_BumpMap", tiling);
                material.SetFloat("_BumpScale", 1f);
                material.EnableKeyword("_NORMALMAP");
            }

            material.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            material.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            material.SetFloat("_Surface", 0f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            return material;
        }

        private static Texture2D LoadTexture(string path)
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                Texture2D direct = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (direct != null)
                {
                    return direct;
                }

                // The editor's working directory is not guaranteed in batchmode, so resolve the
                // asset path against the project folder before touching the importer.
                string absolute = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), path);
                if (!File.Exists(absolute))
                {
                    break;
                }

                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null)
            {
                return texture;
            }

            // The download archives do not always keep the layout the manifest assumes, so fall
            // back to finding the same file name anywhere in the project before giving up.
            string fileName = Path.GetFileNameWithoutExtension(path);
            string[] candidates = AssetDatabase.FindAssets(fileName + " t:Texture2D");
            foreach (string guid in candidates)
            {
                string candidatePath = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(candidatePath) == fileName)
                {
                    Texture2D found = AssetDatabase.LoadAssetAtPath<Texture2D>(candidatePath);
                    if (found != null)
                    {
                        Debug.Log("[Art] Texture " + path + " resolved to " + candidatePath);
                        return found;
                    }
                }
            }

            Debug.LogWarning("[Art] Texture not found: " + path);
            return null;
        }
    }
}
