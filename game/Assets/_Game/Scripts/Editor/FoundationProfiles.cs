using System;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace Game.Editor
{
    public static partial class FoundationSetup
    {
        public static void ConfigureProfiles()
        {
#if UNITY_SERVER
            GenerateScenes();
#else
            throw new InvalidOperationException("Run with Linux Server active");
#endif
#if UNITY_SERVER
            if (!AssetDatabase.IsValidFolder("Assets/Settings/BuildProfiles"))
                AssetDatabase.CreateFolder("Assets/Settings", "BuildProfiles");
            foreach (var name in new[] {"LinuxClientDevelopment", "WindowsClientDevelopment", "LinuxServerDevelopment"})
            {
                string path = FoundationValidator.Profiles + name + ".asset";
                if (!System.IO.File.Exists(path))
                {
                    var error = AssetDatabase.MoveAsset("Assets/Settings/Build Profiles/" + name + ".asset", path);
                    if (error.Length != 0) throw new InvalidOperationException(error);
                }
                var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
                profile.scriptingDefines = new[] { FoundationValidator.SmokeDefine };
                profile.overrideGlobalScenes = true;
                profile.scenes = name == "LinuxServerDevelopment" ? new[] {
                    new EditorBuildSettingsScene(Scenes + "ServerBootstrap.unity", true),
                    new EditorBuildSettingsScene(Scenes + "Expedition_City.unity", true)
                } : ClientScenes();
                var serialized = new SerializedObject(profile);
                var property = serialized.GetIterator();
                bool found = false;
                while (property.Next(true))
                    if (property.name == "m_Development")
                    {
                        property.boolValue = true;
                        found = true;
                    }
                if (!found) throw new InvalidOperationException("Missing development setting");
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (name == "WindowsClientDevelopment")
                {
                    var quality = profile.GetComponent<BuildProfileQualitySettings>();
                    if (!quality)
                    {
                        quality = profile.CreateComponent<BuildProfileQualitySettings>();
                    }
                    quality.qualityLevels = new[] {"Low","Medium"};
                    quality.defaultQualityLevel = "Medium";
                    EditorUtility.SetDirty(quality);
                }
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
                Debug.Log($"ZONE configured {name}");
            }
            FoundationValidator.Validate();
#endif
        }
    }
}
