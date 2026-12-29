using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Editor
{
    public static class FoundationValidator
    {
        public const string SmokeDefine = "ZONE_DEVELOPMENT_SMOKE";
        private static readonly string[] Levels = { "Low", "Medium" };
        public const string Profiles = "Assets/Settings/BuildProfiles/";

        public static BuildProfile Profile(string name)
        {
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(Profiles + name + ".asset");
            if (!profile || !profile.overrideGlobalScenes) throw new InvalidOperationException(name);
            bool windows = name == "WindowsClientDevelopment";
            bool server = name == "LinuxServerDevelopment";
            var target = windows ? BuildTarget.StandaloneWindows64 : BuildTarget.StandaloneLinux64;
            var subtarget = server ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player;
            var data = new SerializedObject(profile);
            if (data.FindProperty("m_BuildTarget").intValue != (int)target ||
                data.FindProperty("m_Subtarget").intValue != (int)subtarget ||
                !data.FindProperty("m_PlatformBuildProfile.m_Development").boolValue ||
                !data.FindProperty("m_HasScriptingDefines").boolValue ||
                !profile.scriptingDefines.SequenceEqual(new[] { SmokeDefine }))
                throw new InvalidOperationException("Invalid development profile: " + name);
            var quality = profile.GetComponent<BuildProfileQualitySettings>();
            if (windows ? !quality || quality.defaultQualityLevel != "Medium" ||
                !quality.qualityLevels.SequenceEqual(Levels) : quality != null)
                throw new InvalidOperationException("Invalid quality override: " + name);
            var expected = server
                ? new[] { "ServerBootstrap", "Expedition_City" }
                : new[] { "ClientBootstrap", "Lobby", "Expedition_City" };
            var scenes = profile.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (!scenes.SequenceEqual(expected.Select(s => FoundationSetup.Scenes + s + ".unity")) ||
                scenes.Any(s => !File.Exists(s))) throw new InvalidOperationException("Invalid scenes: " + name);
            return profile;
        }

        public static void Validate()
        {
            if (UnityEngine.Application.unityVersion != "6000.7.1f1" ||
                EditorSettings.serializationMode != SerializationMode.ForceText ||
                !File.ReadAllText("ProjectSettings/VersionControlSettings.asset").Contains("m_Mode: Visible Meta Files"))
                throw new InvalidOperationException("Check Unity patch, serialization and meta settings");
            ValidateAssemblies();
            ValidateQuality();
            Profile("LinuxClientDevelopment");
            Profile("WindowsClientDevelopment");
            Profile("LinuxServerDevelopment");
        }

        public static void ValidateQuality()
        {
            if (!QualitySettings.names.SequenceEqual(Levels) ||
                !QualitySettings.GetActiveQualityLevelsForPlatform("Standalone").SequenceEqual(new[] {0, 1}))
                throw new InvalidOperationException("Both quality levels must be available on desktop");
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var defaults = settings.FindProperty("m_PerPlatformDefaultQuality");
            foreach (var platform in new[] { "Standalone", "Server" })
            {
                var entry = Enumerable.Range(0, defaults.arraySize).Select(i => defaults.GetArrayElementAtIndex(i))
                    .Single(e => e.FindPropertyRelative("first").stringValue == platform);
                if (entry.FindPropertyRelative("second").intValue != 0)
                    throw new InvalidOperationException(platform + " must default to Low");
            }
            for (int i = 0; i < Levels.Length; i++)
            {
                string prefix = FoundationSetup.Rendering + Levels[i];
                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(prefix + "_RPAsset.asset");
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(prefix + "_Renderer.asset");
                if (!pipeline || QualitySettings.GetRenderPipelineAssetAt(i) != pipeline ||
                    (i == 0 && UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != pipeline))
                    throw new InvalidOperationException("Invalid pipeline: " + Levels[i]);
                var data = new SerializedObject(pipeline);
                int index = data.FindProperty("m_DefaultRendererIndex").intValue;
                var renderers = data.FindProperty("m_RendererDataList");
                if (!renderer || renderer.renderingMode != RenderingMode.Forward ||
                    index < 0 || index >= renderers.arraySize ||
                    renderers.GetArrayElementAtIndex(index).objectReferenceValue != renderer)
                    throw new InvalidOperationException("Invalid Forward renderer: " + Levels[i]);
            }
        }

        [Serializable]
        private class Definition
        {
            public string name = "";
            public string[] references = {};
            public string[] defineConstraints = {};
        }

        public static void ValidateAssemblies()
        {
            var definitions = Directory.GetFiles("Assets/_Game/Scripts", "*.asmdef", SearchOption.AllDirectories)
                .Select(p => JsonUtility.FromJson<Definition>(File.ReadAllText(p))).ToDictionary(d => d.name);
            if (!definitions["Game.Client"].defineConstraints.SequenceEqual(new[] { "!UNITY_SERVER" }) ||
                !definitions["Game.Server"].defineConstraints.SequenceEqual(new[] { "UNITY_SERVER" }))
                throw new InvalidOperationException("Invalid role constraints");
            foreach (var assembly in definitions.Values)
            {
                if (assembly.name == "Game.Editor") continue;
                foreach (string reference in assembly.references)
                {
                    if (reference == "UnityEngine.UI") continue;
                    if (assembly.name == "Game.Client" && reference == "Unity.InputSystem") continue;
                    if (!definitions.ContainsKey(reference) || reference == "Game.Editor" ||
                        reference.StartsWith("Game.Tests.", StringComparison.Ordinal))
                        throw new InvalidOperationException($"Unexpected runtime reference: {assembly.name} -> {reference}");
                }
            }
        }
    }
}
