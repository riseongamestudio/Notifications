#if UNITY_IOS
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace RiseOn.Notifications.Cloud.Editor {
    internal static class PushIosPostprocess {
        [PostProcessBuild(int.MaxValue - 1)]
        private static void CheckExport(BuildTarget target, string folder) {
            if (target is not BuildTarget.iOS) return;
            var settings = PushBuildSetup.ReadSettings();
            var infoPath = Path.Combine(folder, "Info.plist");
            if (!File.Exists(infoPath)) infoPath = Path.Combine(folder, "MainApp", "Info.plist");

            var info = new PlistDocument();
            info.ReadFromFile(infoPath);
            var root = info.root;
            root.SetBoolean("FirebaseMessagingAutoInitEnabled", false);
            root.SetBoolean("FirebaseMessagingInstallationIdEnabled", true);
            if (settings is not { enabledForGame: true }) {
                info.WriteToFile(infoPath);
                return;
            }
            if (root.values.TryGetValue("FirebaseAppDelegateProxyEnabled", out var proxy) && proxy is not PlistElementBoolean { value: true })
                throw new BuildFailedException("Notifications Cloud needs Firebase App Delegate swizzling to map the APNs token.");
            if (!root.values.TryGetValue("UIBackgroundModes", out var mode) || mode is not PlistElementArray modes ||
                !modes.values.OfType<PlistElementString>().Any(value => value.value is "remote-notification"))
                throw new BuildFailedException("Unity Mobile Notifications did not export the remote-notification capability.");

            var project = new PBXProject();
            project.ReadFromFile(PBXProject.GetPBXProjectPath(folder));
            project.AddBuildProperty(project.GetUnityFrameworkTargetGuid(), "HEADER_SEARCH_PATHS",
                "$(SRCROOT)/Libraries/com.unity.mobile.notifications/Runtime/iOS/Plugins");
            var main = project.GetUnityMainTargetGuid();
            var paths = new[] { "Debug", "Release", "ReleaseForRunning", "ReleaseForProfiling" }
                .Select(name => project.BuildConfigByName(main, name))
                .Where(guid => !string.IsNullOrEmpty(guid))
                .Select(guid => project.GetBuildPropertyForConfig(guid, "CODE_SIGN_ENTITLEMENTS"))
                .Distinct().ToArray();
            if (paths.Length is not 1 || string.IsNullOrEmpty(paths[0]))
                throw new BuildFailedException("Use one entitlements file on all main target configurations. Check CODE_SIGN_ENTITLEMENTS.");
            var path = paths[0].Replace("$(SRCROOT)/", "").Replace("$(PROJECT_DIR)/", "");
            var entitlements = new PlistDocument();
            entitlements.ReadFromFile(Path.Combine(folder, path));
            var expected = settings.iosProductionSigning ? "production" : "development";
            if (!entitlements.root.values.TryGetValue("aps-environment", out var value) ||
                value is not PlistElementString sign || sign.value != expected)
                throw new BuildFailedException("The Xcode export aps-environment must match the APNs signing environment selected in Notifications Cloud.");
            project.WriteToFile(PBXProject.GetPBXProjectPath(folder));
            info.WriteToFile(infoPath);
        }
    }
}
#endif