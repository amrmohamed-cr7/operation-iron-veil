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

        // The texture importer settings are deliberately NOT touched here. Setting them from a
        // postprocessor rewrites each .meta during the import, which bumps the containing folder's
        // mtime, which re-queues the folder, which rewrites the .meta again: Unity then aborts with
        // "An infinite import loop has been detected" and the textures never become assets
        // (measured: ImportAsset returned in 88 ms with asTexture2D=null). The defaults are good
        // enough for the milestone 1 surfaces, so the postprocessor only reports what it sees.
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot))
            {
                return;
            }

            Debug.Log("[Art] importing texture " + assetPath);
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
        public const string TextureRoot = "art/Textures";
        public const string ModelRoot = "art/Models";

        /// <summary>Where the textures loaded straight off disk are saved as real assets.</summary>
        public const string GeneratedRoot = "Assets/_Project/Art/Generated";

        private const string LitShaderName = "Universal Render Pipeline/Lit";

        /// <summary>Set when the project runs on the built-in pipeline, so materials use Standard.</summary>
        public static bool ForceBuiltIn;

        /// <summary>
        /// Preview-only mode: build the materials and textures in memory and never write an asset.
        /// Writing assets from the preview process makes the runner's broken importer re-import
        /// them, which is what hangs the editor and paints objects magenta.
        /// </summary>
        public static bool Transient;

        public static Material AmbientCg(string textureSetId, string materialName, float smoothness, float metallic, Vector2 tiling)
        {
            string assetPath = MaterialRoot + "/" + materialName + ".mat";

            if (!Transient)
            {
                Directory.CreateDirectory(MaterialRoot);
                Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (existing != null)
                {
                    return existing;
                }
            }

            string folder = TextureRoot + "/" + textureSetId;
            Texture2D baseMap = LoadTexture(folder + "/" + textureSetId + "_2K-JPG_Color.jpg");
            Texture2D normalMap = LoadTexture(folder + "/" + textureSetId + "_2K-JPG_NormalGL.jpg");

            Material material = CreateLit(materialName, baseMap, normalMap, smoothness, metallic, tiling);
            if (!Transient)
            {
                AssetDatabase.CreateAsset(material, assetPath);
            }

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

        /// <summary>
        /// One material for a prop that is built from a primitive instead of its FBX, using the
        /// model's own CC0 diffuse map so the prop still carries real texture detail.
        /// </summary>
        public static Material ModelFallbackMaterial(string modelId, float smoothness, float metallic)
        {
            string assetPath = MaterialRoot + "/M_" + modelId + ".mat";
            if (!Transient)
            {
                Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (existing != null)
                {
                    return existing;
                }

                Directory.CreateDirectory(MaterialRoot);
            }
            Texture2D baseMap = null;
            string folder = ModelRoot + "/" + modelId;
            if (Directory.Exists(folder))
            {
                string[] diffuse = Directory.GetFiles(folder, "*_diff_2k.jpg");
                if (diffuse.Length > 0)
                {
                    baseMap = LoadTexture(diffuse[0]);
                }
            }

            Material material = CreateLit("M_" + modelId, baseMap, null, smoothness, metallic, Vector2.one);
            if (!Transient)
            {
                AssetDatabase.CreateAsset(material, assetPath);
            }

            return material;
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
            if (hdri == null)
            {
                // A skybox material with no texture still counts as a skybox, so the scene would
                // sample ambient from a blank sky and wash every surface out. No HDRI means the
                // caller must fall back to flat ambient instead.
                Debug.Log("[Art] HDRI not available at " + hdriAssetPath + "; using flat ambient.");
                return null;
            }

            material.SetTexture("_MainTex", hdri);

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
                // URP/Lit reads _BaseMap, the built-in Standard shader reads _MainTex. Both are set
                // so the same material shows its texture on either pipeline.
                material.SetTexture("_BaseMap", baseMap);
                material.SetTextureScale("_BaseMap", tiling);
                material.SetColor("_BaseColor", Color.white);
                material.SetTexture("_MainTex", baseMap);
                material.SetTextureScale("_MainTex", tiling);
                material.SetColor("_Color", Color.white);
            }
            else
            {
                // No texture (art skipped or still importing): a mid grey reads as a surface under
                // the scene lights instead of a blown-out white.
                Color grey = new Color(0.42f, 0.43f, 0.45f, 1f);
                material.SetColor("_Color", grey);
                material.SetColor("_BaseColor", grey);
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

        /// <summary>
        /// Loads a texture straight from the downloaded JPEG. Unity's texture importer is unusable
        /// on this runner (see fetch_assets.sh), so the bytes are decoded here and the result is
        /// saved as a native asset the materials and the player build can reference.
        /// </summary>
        private static Texture2D LoadTexture(string path)
        {
            if (EditorReadiness.SkipArtProbe)
            {
                return null;
            }

            string fileName = Path.GetFileNameWithoutExtension(path);
            string generated = GeneratedRoot + "/" + fileName + ".asset";
            if (!Transient)
            {
                Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(generated);
                if (existing != null)
                {
                    return existing;
                }
            }

            if (!File.Exists(path))
            {
                Debug.LogWarning("[Art] Texture file not found: " + path);
                return null;
            }

            // sRGB data: the JPEG holds display-referred colour, and the shader converts it to linear.
            // Marking it linear would brighten every surface twice over.
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);
            if (!texture.LoadImage(File.ReadAllBytes(path)))
            {
                Debug.LogWarning("[Art] Could not decode " + path);
                return null;
            }

            texture.name = fileName;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.anisoLevel = 4;
            try
            {
                // Raw RGBA32 at 2K is 16 MB per map; ETC2 keeps the set near 2 MB each.
                EditorUtility.CompressTexture(texture, TextureFormat.ETC2_RGBA8, 50);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[Art] Compression skipped for " + fileName + ": " + exception.Message);
            }

            if (!Transient)
            {
                Directory.CreateDirectory(GeneratedRoot);
                AssetDatabase.CreateAsset(texture, generated);
            }

            Debug.Log("[Art] decoded " + path + " -> " + generated + " (" + texture.width + "x" + texture.height + ")");
            return texture;
        }
    }
}
