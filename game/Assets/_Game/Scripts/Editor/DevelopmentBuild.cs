using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor
{
    public static class DevelopmentBuild
    {
        public static void BuildLinuxClient() => Run("LinuxClient", BuildTarget.StandaloneLinux64);
        public static void BuildWindowsClient() => Run("WindowsClient", BuildTarget.StandaloneWindows64);
        public static void BuildLinuxServer() => Run("LinuxServer", BuildTarget.StandaloneLinux64);

        private static void Run(string name, BuildTarget target)
        {
            FoundationValidator.Validate();
            var profile = FoundationValidator.Profile(name + "Development");
            if (BuildProfile.GetActiveBuildProfile() != profile || EditorUserBuildSettings.activeBuildTarget != target)
                throw new BuildFailedException("Use -activeBuildProfile with " + profile.name);
            bool server = name == "LinuxServer";
#if UNITY_SERVER
            const bool compiledForServer = true;
#else
            const bool compiledForServer = false;
#endif
            if (server != compiledForServer) throw new BuildFailedException("Wrong subtarget");
            var named = server ? NamedBuildTarget.Server : NamedBuildTarget.Standalone;
            if (PlayerSettings.GetScriptingBackend(named) != ScriptingImplementation.Mono2x)
                throw new BuildFailedException("Expected Mono");
            bool windows = target == BuildTarget.StandaloneWindows64;
            var expected = windows ? new[] {GraphicsDeviceType.Direct3D11}
                : new[] {GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLCore};
            if (!server && (PlayerSettings.GetUseDefaultGraphicsAPIs(target) ||
                !PlayerSettings.GetGraphicsAPIs(target).SequenceEqual(expected)))
                throw new BuildFailedException("Invalid graphics API order");
            string output = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,
                "../../artifacts/BOOT-004/Builds", name, windows ? "Zone.exe" : "Zone.x86_64"));
            Debug.Log($"ZONE profile={profile.name} server={server} backend=Mono scenes=" +
                string.Join(",", profile.scenes.Where(s => s.enabled).Select(s => s.path)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions {
                buildProfile = profile, locationPathName = output
            });
            var r = report.summary;
            Debug.Log($"ZONE result={r.result} target={r.platform} development={r.options.HasFlag(BuildOptions.Development)} " +
                      $"errors={r.totalErrors} warnings={r.totalWarnings} seconds={r.totalTime.TotalSeconds:F1}");
            if (r.result != BuildResult.Succeeded || r.totalErrors != 0 || !r.options.HasFlag(BuildOptions.Development) ||
                r.platform != target || !File.Exists(output))
                throw new BuildFailedException(name + " failed validation");
        }
    }
}
