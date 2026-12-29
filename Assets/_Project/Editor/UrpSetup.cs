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
            if (!Directory.Exists(SettingsFolder))
            {
                Directory.CreateDirectory(SettingsFolder);
                AssetDatabase.Refresh();
            }

            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, RendererPath);
            }

            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = CreatePipelineAsset(rendererData);
                if (pipeline == null)
                {
                    Debug.LogError("[URP] Pipeline asset could not be created. Rendering will fall back to the built-in pipeline.");
                    return null;
                }

                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }

            ApplyMobileDefaults(pipeline);
            EditorUtility.SetDirty(pipeline);
            EditorUtility.SetDirty(rendererData);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;

            EnsureGlobalSettings();

            Debug.Log("[URP] Pipeline asset ready: " + PipelinePath + " (HDR off, MSAA 2x, render scale 1, shadow distance " +
                      pipeline.shadowDistance + ").");
            return pipeline;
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

        /// <summary>
        /// URP 17 keeps global settings in a separate asset. The creation entry point is looked up
        /// defensively so a package without it only logs a warning.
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

                MethodInfo ensure = settingsType.GetMethod("Ensure", BindingFlags.Public | BindingFlags.Static);
                if (ensure != null)
                {
                    ensure.Invoke(null, null);
                    Debug.Log("[URP] Global settings ensured.");
                }
                else
                {
                    Debug.LogWarning("[URP] Global settings Ensure() was not found; Unity will create defaults on first render.");
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[URP] Global settings could not be ensured: " + exception.Message);
            }
        }
    }
}
