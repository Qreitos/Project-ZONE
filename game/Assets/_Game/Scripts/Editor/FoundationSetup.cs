using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Editor
{
    public static partial class FoundationSetup
    {
        public const string Rendering = "Assets/Settings/Rendering/";

        public static void Initialize()
        {
            if (EditorUserBuildSettings.standaloneBuildSubtarget != StandaloneBuildSubtarget.Player)
                throw new InvalidOperationException("Initialize from a Standalone Player target");
            EditorSettings.serializationMode = SerializationMode.ForceText;
            EditorSettings.enterPlayModeOptionsEnabled = false;
            PlayerSettings.productName = "Project ZONE";
            PlayerSettings.companyName = "Project ZONE";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            foreach (var target in new[] {NamedBuildTarget.Standalone, NamedBuildTarget.Server})
            {
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.Mono2x);
                PlayerSettings.SetApiCompatibilityLevel(target, ApiCompatibilityLevel.NET_Standard);
            }
            ConfigureApi(BuildTarget.StandaloneLinux64, GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLCore);
            ConfigureApi(BuildTarget.StandaloneWindows64, GraphicsDeviceType.Direct3D11);
            if (!AssetDatabase.IsValidFolder(Rendering.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/Settings", "Rendering");
            Move("UniversalRenderPipelineGlobalSettings", "UniversalRenderPipelineGlobalSettings");
            ConfigureQuality();
            GenerateScenes();
            EditorBuildSettings.scenes = ClientScenes();
            AssetDatabase.SaveAssets();
        }

        public static void ConfigureQuality()
        {
            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = quality.FindProperty("m_QualitySettings");
            if (levels.arraySize != 2) throw new InvalidOperationException("Expected two template levels");
            for (int i = 0; i < 2; i++)
            {
                var low = i == 0;
                var name = low ? "Low" : "Medium";
                var old = low ? "Mobile" : "PC";
                Move(old + "_Renderer", name + "_Renderer");
                Move(old + "_RPAsset", name + "_RPAsset");
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Rendering + name + "_Renderer.asset");
                renderer.renderingMode = RenderingMode.Forward;
                foreach (var feature in renderer.rendererFeatures) feature.SetActive(false);
                EditorUtility.SetDirty(renderer);
                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Rendering + name + "_RPAsset.asset");
                pipeline.renderScale = 1;
                pipeline.supportsHDR = false;
                pipeline.supportsCameraDepthTexture = false;
                pipeline.supportsCameraOpaqueTexture = false;
                pipeline.msaaSampleCount = low ? 1 : 2;
                pipeline.shadowDistance = low ? 25 : 50;
                pipeline.shadowCascadeCount = low ? 1 : 2;
                pipeline.useSRPBatcher = true;
                var data = new SerializedObject(pipeline);
                data.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)(low ? LightRenderingMode.PerVertex : LightRenderingMode.PerPixel);
                data.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = low ? 2 : 4;
                data.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
                data.FindProperty("m_SoftShadowsSupported").boolValue = !low;
                data.FindProperty("m_SoftShadowQuality").intValue = 1;
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pipeline);
                var level = levels.GetArrayElementAtIndex(i);
                var excluded = level.FindPropertyRelative("excludedTargetPlatforms");
                for (int j = excluded.arraySize - 1; j >= 0; j--)
                    if (excluded.GetArrayElementAtIndex(j).stringValue == "Standalone")
                        excluded.DeleteArrayElementAtIndex(j);
                level.FindPropertyRelative("name").stringValue = name;
                level.FindPropertyRelative("vSyncCount").intValue = 0;
                level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipeline;
                if (low) GraphicsSettings.defaultRenderPipeline = pipeline;
            }
            quality.FindProperty("m_CurrentQuality").intValue = 0;
            var defaults = quality.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < defaults.arraySize; i++)
            {
                var entry = defaults.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("first").stringValue == "Standalone")
                    entry.FindPropertyRelative("second").intValue = 0;
            }
            quality.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("ZONE Standalone levels: " + string.Join(",", QualitySettings.GetActiveQualityLevelsForPlatform("Standalone")));
        }

        public static EditorBuildSettingsScene[] ClientScenes() => new[] {
            new EditorBuildSettingsScene(Scenes + "ClientBootstrap.unity", true),
            new EditorBuildSettingsScene(Scenes + "Lobby.unity", true),
            new EditorBuildSettingsScene(Scenes + "Expedition_City.unity", true)
        };

        private static void ConfigureApi(BuildTarget target, params GraphicsDeviceType[] apis)
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, apis);
        }

        private static void Move(string oldName, string newName)
        {
            string target = Rendering + newName + ".asset";
            if (System.IO.File.Exists(target)) return;
            var error = AssetDatabase.MoveAsset("Assets/Settings/" + oldName + ".asset", target);
            if (error.Length > 0) throw new InvalidOperationException(error);
        }
    }
}
