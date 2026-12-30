using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace IronVeil.EditorTools
{
    /// <summary>
    /// Creates and assigns the URP pipeline asset with conservative mobile defaults.
    /// The pipeline asset factory is invoked through reflection because its exact signature is
    /// package-version dependent; a missing factory is reported instead of silently ignored.
    /// </summary>
    public static class UrpSetup
    {
        public const string SettingsFolder = "Assets/_Project/Settings/URP";
        public const string RendererPath = SettingsFolder + "/IronVeil_Renderer.asset";
        public const string PipelinePath = SettingsFolder + "/IronVeil_URP.asset";

        public static UniversalRenderPipelineAsset Configure()
        {
            // URP's editor postprocessors call UniversalRenderPipelineGlobalSettings.Ensure on every
            // import and throw a NullReferenceException while that asset does not exist, which is
            // what made the renderer asset fail to register. Create it before anything else.
            EnsureGlobalSettings();

            EnsureFolder(SettingsFolder);

            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = FindExistingPipeline();
            }

            if (pipeline == null)
            {
                // A standalone UniversalRendererData asset does not survive its first import in
                // batchmode (URP's resource reload throws before the asset is registered), so the
                // pipeline is created with its renderer data in memory and both are saved together.
                pipeline = CreatePipelineWithEmbeddedRenderer();
            }

            if (pipeline == null)
            {
                UniversalRendererData rendererData = LoadOrCreateRenderer();
                if (rendererData == null)
                {
                    throw new InvalidOperationException("[URP] Renderer data could not be created at " + RendererPath + ".");
                }

                pipeline = CreatePipelineWithRetry(rendererData);
            }

            if (pipeline == null)
            {
                throw new InvalidOperationException("[URP] Pipeline asset could not be created at " + PipelinePath + ".");
            }

            ApplyMobileDefaults(pipeline);
            EditorUtility.SetDirty(pipeline);
            ScriptableRendererData renderer = FirstRendererData(pipeline);
            if (renderer != null)
            {
                EditorUtility.SetDirty(renderer);
            }

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;

            EnsureGlobalSettings();

            Debug.Log("[URP] Pipeline asset ready: " + PipelinePath + " (HDR off, MSAA 2x, render scale 1, shadow distance " +
                      pipeline.shadowDistance + ").");
            return pipeline;
        }

        /// <summary>
        /// Creates the pipeline asset with a renderer data that lives inside it. URP's factory takes
        /// an optional renderer data; passing null makes it build one in memory, which avoids the
        /// separate asset import that never registers in batchmode.
        /// </summary>
        private static UniversalRenderPipelineAsset CreatePipelineWithEmbeddedRenderer()
        {
            try
            {
                MethodInfo factory = null;
                foreach (MethodInfo candidate in typeof(UniversalRenderPipelineAsset).GetMethods(
                             BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                {
                    if (candidate.Name != "Create")
                    {
                        continue;
                    }

                    ParameterInfo[] parameters = candidate.GetParameters();
                    if (parameters.Length == 1 && typeof(ScriptableRendererData).IsAssignableFrom(parameters[0].ParameterType))
                    {
                        factory = candidate;
                        break;
                    }
                }

                if (factory == null)
                {
                    Debug.LogWarning("[URP] UniversalRenderPipelineAsset.Create(ScriptableRendererData) was not found.");
                    return null;
                }

                UniversalRenderPipelineAsset pipeline =
                    factory.Invoke(null, new object[] { null }) as UniversalRenderPipelineAsset;

                if (pipeline == null)
                {
                    Debug.LogWarning("[URP] UniversalRenderPipelineAsset.Create(null) returned null.");
                    return null;
                }

                AssetDatabase.CreateAsset(pipeline, PipelinePath);

                ScriptableRendererData rendererData = FirstRendererData(pipeline);
                if (rendererData != null && !AssetDatabase.Contains(rendererData))
                {
                    rendererData.name = "IronVeil_Renderer";
                    AssetDatabase.AddObjectToAsset(rendererData, pipeline);
                    Debug.Log("[URP] Renderer data embedded in the pipeline asset.");
                }

                AssetDatabase.SaveAssets();
                LogAssetState("pipeline", PipelinePath, 1);

                UniversalRenderPipelineAsset loaded = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
                if (loaded == null)
                {
                    Debug.LogWarning("[URP] Pipeline asset was written but did not load back.");
                }

                return loaded;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[URP] Embedded renderer creation failed: " + exception);
                return null;
            }
        }

        /// <summary>
        /// A pipeline asset seeded from the editor's Universal 3D template is preferred over one
        /// created at runtime: URP cannot build its assets while the package resources are not
        /// importable, which is what kept failing in batchmode.
        /// </summary>
        private static UniversalRenderPipelineAsset FindExistingPipeline()
        {
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                    if (asset != null)
                    {
                        Debug.Log("[URP] Using existing pipeline asset: " + path);
                        return asset;
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[URP] Could not search for a pipeline asset: " + exception.Message);
            }

            return null;
        }

        /// <summary>Reads the first entry of URP's private renderer data list.</summary>
        private static ScriptableRendererData FirstRendererData(UniversalRenderPipelineAsset pipeline)
        {
            try
            {
                FieldInfo field = typeof(UniversalRenderPipelineAsset).GetField(
                    "m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);

                ScriptableRendererData[] list = field != null
                    ? field.GetValue(pipeline) as ScriptableRendererData[]
                    : null;

                return list != null && list.Length > 0 ? list[0] : null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[URP] Could not read the renderer data list: " + exception.Message);
                return null;
            }
        }

        /// <summary>
        /// Creates the settings folders through the AssetDatabase. Using Directory.CreateDirectory
        /// followed by Refresh() leaves the database importing while the pipeline asset is built,
        /// which is what made URP throw InvalidImportException ("AssetDatabase cannot load now").
        /// </summary>
        private static void EnsureFolder(string folder)
        {
            string[] parts = folder.Split('/');
            string current = parts[0];

            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        private static UniversalRendererData LoadOrCreateRenderer()
        {
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData != null)
            {
                return rendererData;
            }

            for (int attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(rendererData, RendererPath);
                    AssetDatabase.SaveAssets();
                    LogAssetState("renderer", RendererPath, attempt);
                    UniversalRendererData loaded = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                    if (loaded != null)
                    {
                        return loaded;
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[URP] Renderer data attempt " + attempt + " failed: " + exception.Message);
                }

                Settle();
            }

            return AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        }

        /// <summary>
        /// The pipeline factory loads package textures (blue noise) through the AssetDatabase, which
        /// fails while an import is still running. Retry on a settled database instead of aborting.
        /// </summary>
        private static UniversalRenderPipelineAsset CreatePipelineWithRetry(ScriptableRendererData rendererData)
        {
            for (int attempt = 1; attempt <= 4; attempt++)
            {
                try
                {
                    UniversalRenderPipelineAsset created = CreatePipelineAsset(rendererData);
                    if (created != null)
                    {
                        AssetDatabase.CreateAsset(created, PipelinePath);
                        AssetDatabase.SaveAssets();
                        LogAssetState("pipeline", PipelinePath, attempt);
                        UniversalRenderPipelineAsset loaded = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
                        if (loaded != null)
                        {
                            Debug.Log("[URP] Pipeline asset created on attempt " + attempt + ".");
                            return loaded;
                        }
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[URP] Pipeline asset attempt " + attempt + " failed: " + exception.Message);
                }

                UniversalRenderPipelineAsset existing = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
                if (existing != null)
                {
                    return existing;
                }

                Settle();
            }

            return null;
        }

        private static void Settle()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            System.Threading.Thread.Sleep(1000);
        }

        private static UniversalRenderPipelineAsset CreatePipelineAsset(ScriptableRendererData rendererData)
        {
            MethodInfo factory = typeof(UniversalRenderPipelineAsset).GetMethod("Create",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null,
                new[] { typeof(ScriptableRendererData) }, null);

            if (factory == null)
            {
                Debug.LogError("[URP] UniversalRenderPipelineAsset.Create(ScriptableRendererData) was not found in this package version.");
                return null;
            }

            return factory.Invoke(null, new object[] { rendererData }) as UniversalRenderPipelineAsset;
        }

        private static void ApplyMobileDefaults(UniversalRenderPipelineAsset pipeline)
        {
            pipeline.supportsHDR = false;
            pipeline.msaaSampleCount = 2;
            pipeline.renderScale = 1f;
            pipeline.shadowDistance = 32f;
            pipeline.shadowCascadeCount = 2;
            pipeline.supportsCameraDepthTexture = false;
            pipeline.supportsCameraOpaqueTexture = false;
            pipeline.useSRPBatcher = true;
        }

        private static void LogAssetState(string label, string path, int attempt)
        {
            long size = 0;
            try
            {
                if (File.Exists(path))
                {
                    size = new FileInfo(path).Length;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[URP] Could not stat " + path + ": " + exception.Message);
            }

            Debug.Log("[URP] " + label + " attempt " + attempt + ": onDisk=" + File.Exists(path) + " bytes=" + size +
                      " guid=" + AssetDatabase.AssetPathToGUID(path) +
                      " folderValid=" + AssetDatabase.IsValidFolder(SettingsFolder));
        }

        /// <summary>
        /// UniversalRenderPipelineGlobalSettings.Ensure has different overloads across URP versions,
        /// so the first public static overload is invoked with true for any bool parameter.
        /// </summary>
        private static void EnsureGlobalSettings()
        {
            try
            {
                Type settingsType = Type.GetType(
                    "UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings, Unity.RenderPipelines.Universal.Runtime");

                if (settingsType == null)
                {
                    Debug.LogWarning("[URP] UniversalRenderPipelineGlobalSettings type was not found.");
                    return;
                }

                foreach (MethodInfo method in settingsType.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (method.Name != "Ensure")
                    {
                        continue;
                    }

                    ParameterInfo[] parameters = method.GetParameters();
                    object[] arguments = new object[parameters.Length];
                    for (int i = 0; i < parameters.Length; i++)
                    {
                        arguments[i] = parameters[i].ParameterType == typeof(bool) ? (object)true : Type.Missing;
                    }

                    object result = method.Invoke(null, arguments);
                    AssetDatabase.SaveAssets();
                    Debug.Log("[URP] Global settings ensured with Ensure/" + parameters.Length + " -> " + result +
                              " (asset: " + AssetDatabase.AssetPathToGUID(GlobalSettingsPath()) + ").");
                    return;
                }

                Debug.LogWarning("[URP] UniversalRenderPipelineGlobalSettings.Ensure was not found.");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[URP] Global settings could not be ensured: " + exception.Message);
            }
        }

        private static string GlobalSettingsPath()
        {
            return "Assets/UniversalRenderPipelineGlobalSettings.asset";
        }

    }
}
