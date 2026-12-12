using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using RiseOn.Notifications.Editor;
using RiseOn.Firebase.Editor;
using Unity.Notifications;
using Unity.Notifications.iOS;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;
using NativeSettings = Unity.Notifications.NotificationSettings;

// Cloud intentionally configures the shared native notification settings.
#pragma warning disable NTF100
namespace RiseOn.Notifications.Cloud.Editor {
    internal enum PushFix { None, Setup, LocalSettings, PlayerSettings, FirebaseSettings, FirebaseAsset, Apns, Policy, Packages }

    internal readonly struct PushIssue {
        internal readonly string id, message;
        internal readonly PushFix fix;
        internal readonly bool blocking;
        internal readonly string destination;

        internal PushIssue(string id, string message, PushFix fix = PushFix.None, bool blocking = true, string destination = null) {
            this.id = "notifications.cloud." + id;
            this.message = message;
            this.fix = fix;
            this.blocking = blocking;
            this.destination = destination;
        }

        public override string ToString() { return id + "  " + message; }
    }

    internal sealed class PushBuildSetup : IPreprocessBuildWithReport {
        internal const string Root = "Assets/RiseOn/Notifications.Cloud";
        internal const string AssetPath = Root + "/Resources/" + PushSettings.Resource + ".asset";
        private const string GeneratedAndroid = "ProjectSettings/RiseOn/Notifications.Cloud/Android";
        internal const string AndroidManifest = GeneratedAndroid + "/AndroidManifest.xml";
        internal const string AndroidColors = GeneratedAndroid + "/riseon_notifications_cloud_colors.xml";
        internal const string ActivityMetadata = "custom_notification_android_activity";
        internal const string ChannelMetadata = "com.google.firebase.messaging.default_notification_channel_id";
        internal const string IconMetadata = "com.google.firebase.messaging.default_notification_icon";
        internal const string ColorMetadata = "com.google.firebase.messaging.default_notification_color";
        internal const string ColorName = "riseon_notifications_cloud_accent";
        private static readonly XNamespace android = "http://schemas.android.com/apk/res/android";

        public int callbackOrder => int.MinValue + 1;

        public void OnPreprocessBuild(BuildReport report) {
            var target = report.summary.platform;
            if (target is not (BuildTarget.Android or BuildTarget.iOS)) return;
            var settings = ReadSettings();
            var errors = Collect(settings, target).Where(issue => issue.blocking).ToArray();
            if (errors.Length > 0)
                throw new BuildFailedException("Notifications Cloud setup requires attention.\n" + string.Join("\n", errors.Select(issue => issue.ToString())));
        }

        internal static PushSettings ReadSettings() { return AssetDatabase.LoadAssetAtPath<PushSettings>(AssetPath); }

        internal static PushSettings CreateSettings() {
            if (ReadSettings() != null) throw new InvalidOperationException("Cloud settings already exist.");
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            AssetDatabase.Refresh();
            var asset = ScriptableObject.CreateInstance<PushSettings>();
            AssetDatabase.CreateAsset(asset, AssetPath);
            Undo.RegisterCreatedObjectUndo(asset, "Create Notifications Cloud settings");
            return asset;
        }

        internal static IReadOnlyList<PushIssue> Collect(PushSettings settings, BuildTarget target) {
            var issues = new List<PushIssue>();
            if (settings == null) {
                issues.Add(new("settings.missing", "Create Notifications Cloud settings."));
                return issues;
            }
            if (!settings.enabledForGame) {
                if (target is BuildTarget.Android) CheckAndroidManifest(settings, issues);
                return issues;
            }
            try {
                settings.Validate();
                PushSettings.VersionTopic(PlayerSettings.bundleVersion);
                if (!PushKeys.Matches(PushKeys.Source(settings)))
                    issues.Add(new("policy.typeKeys", "Apply runtime settings to regenerate the notification type keys.", PushFix.Policy));
            }
            catch (Exception error) { issues.Add(new("policy.invalid", error.Message, PushFix.Policy)); }

            var packages = PackageInfo.GetAllRegisteredPackages();
            CheckPackage(packages, issues, "com.riseon.notifications", "2.1.0", minimum: true);
            CheckPackage(packages, issues, "com.riseon.firebase", "6.1.0", minimum: true);
            CheckPackage(packages, issues, "com.google.firebase.app", "13.17.0");
            CheckPackage(packages, issues, "com.google.firebase.messaging", "13.17.0");
            CheckPackage(packages, issues, "com.unity.mobile.notifications", "2.5.0");

            var local = Resources.Load<NotificationSettings>(NotificationSettings.ResourceName);
            if (local == null || local.autoRequestPermissionOnAppOpen)
                issues.Add(new("permission.auto", "Apply local Notifications settings with Automatically request permission on app open disabled.", PushFix.LocalSettings));

            if (target is BuildTarget.Android) {
                var sdk = (int)PlayerSettings.Android.targetSdkVersion;
                if ((AndroidSdkVersions)sdk is not AndroidSdkVersions.AndroidApiLevelAuto && sdk < 33)
                    issues.Add(new("android.sdk", "Set Android Target API Level to 33 or higher.", PushFix.PlayerSettings));
                var entry = PlayerSettings.Android.applicationEntry;
                if (entry is not (AndroidApplicationEntry.Activity or AndroidApplicationEntry.GameActivity))
                    issues.Add(new("android.entry", "Select a single Android application entry point.", PushFix.PlayerSettings));
                var data = NotificationSetup.Read();
                try {
                    var small = data.DrawableResources.SingleOrDefault(binding =>
                binding.Id is NotificationAndroidChannels.SmallIcon && binding.Type is NotificationIconType.Small);
                    if (small?.Asset == null || !small.Asset.isReadable || small.Asset.width != small.Asset.height || small.Asset.width < 48)
                        issues.Add(new("android.smallIcon", "Bind a readable, square Android small icon of at least 48 pixels in local Notifications.", PushFix.LocalSettings));
                } catch (InvalidOperationException) {
                    issues.Add(new("android.smallIcon", "Remove duplicate Android small icon bindings in local Notifications.", PushFix.LocalSettings));
                } finally { UnityEngine.Object.DestroyImmediate(data); }
                CheckAndroidManifest(settings, issues);
                CheckLauncher(issues);
            }
            if (target is BuildTarget.iOS) {
                var data = NotificationSetup.Read();
                try {
                    var flags = data.m_iOSNotificationSettingsValues;
                    if (flags.Get("UnityNotificationRequestAuthorizationOnAppLaunch") is not "False" ||
                        flags.Get("UnityNotificationRequestAuthorizationForRemoteNotificationsOnAppLaunch") is not "False" ||
                        flags.Get("UnityAddRemoteNotificationCapability") is not "True" ||
                        flags.Get("UnityRemoteNotificationForegroundPresentationOptions") is not ("None" or "0") ||
                        flags.Get("UnityUseAPSReleaseEnvironment") != settings.iosProductionSigning.ToString())
                        issues.Add(new("ios.unitySetup", "Apply iOS push setup for the signing environment used by your profile.", PushFix.Setup));
                } finally { UnityEngine.Object.DestroyImmediate(data); }
                var apnsProject = FirebaseMessagingEditor.GetVerifiedProjectId(BuildTarget.iOS);
                issues.Add(new("ios.apnsKey", "Verify the APNs authentication key and environment in Firebase Console.",
                    apnsProject == null ? PushFix.FirebaseSettings : PushFix.Apns, blocking: false,
                    destination: apnsProject));
            }
            foreach (var platform in new[] { BuildTarget.Android, BuildTarget.iOS }) {
                foreach (var problem in FirebaseMessagingEditor.Problems(platform)) {
                    var fix = problem.Fix switch {
                        FirebaseMessagingEditor.Fix.PlayerSettings => PushFix.PlayerSettings,
                        FirebaseMessagingEditor.Fix.Open or FirebaseMessagingEditor.Fix.Select => PushFix.FirebaseAsset,
                        _ => PushFix.FirebaseSettings
                    };
                    issues.Add(new($"firebase.{platform}.{problem.Fix}", problem.Message, fix,
                        blocking: platform == target, destination: problem.Paths.FirstOrDefault()));
                }
            }
            return issues;

            static void CheckPackage(PackageInfo[] packages, List<PushIssue> issues, string name, string version, bool minimum = false) {
                var actual = packages.FirstOrDefault(package => package.name == name)?.version;
                if (minimum ? !CompatibleVersion(actual, version) : actual != version)
                    issues.Add(new("dependency." + name, $"Install {name} {(minimum ? "compatible with " : "")}{version}. Found {actual ?? "no installed version"}.",
                        PushFix.Packages, destination: name));
            }
        }

        internal static bool CompatibleVersion(string installed, string minimum) {
            var stable = installed?.Split('+')[0];
            return Version.TryParse(stable, out var actual) && actual.Build >= 0 && actual.Revision < 0 &&
                Version.TryParse(minimum, out var required) && actual.Major == required.Major && actual >= required;
        }

        internal static string Preview(PushSettings settings, BuildTarget target) { return target switch {
            BuildTarget.Android => settings.enabledForGame
                ? "Generate the metadata for the unityLibrary Android export. Set FCM and Analytics auto-init flags to false, use the shared small icon and the push channel."
                : "Disable Firebase Messaging auto-init. Leave Analytics collection to the project.",
            BuildTarget.iOS => settings.enabledForGame
                ? "Enable Push Notifications capability, disable both automatic permission requests and foreground OS presentation, and select the configured APNs signing environment."
                : "Cloud is disabled. Review shared iOS setup in Unity Mobile Notifications.",
            _ => throw new ArgumentException("Select Android or iOS.")
        }; }

        internal static void Apply(PushSettings settings, BuildTarget target) {
            if (target is BuildTarget.iOS) {
                if (!settings.enabledForGame) return;
                NativeSettings.iOSSettings.RequestAuthorizationOnAppLaunch = false;
                NativeSettings.iOSSettings.NotificationRequestAuthorizationForRemoteNotificationsOnAppLaunch = false;
                NativeSettings.iOSSettings.RemoteNotificationForegroundPresentationOptions = 0;
                NativeSettings.iOSSettings.UseAPSReleaseEnvironment = settings.iosProductionSigning;
                NativeSettings.iOSSettings.AddRemoteNotificationCapability = true;
                return;
            }
            if (target is not BuildTarget.Android) throw new ArgumentException("Select Android or iOS.");
            Directory.CreateDirectory(Path.GetDirectoryName(AndroidColors));
            File.WriteAllText(AndroidManifest, Manifest(settings));
            if (settings.enabledForGame && settings.useAccentColor) File.WriteAllText(AndroidColors, Colors(settings));
            else if (File.Exists(AndroidColors)) File.Delete(AndroidColors);
        }

        internal static string Manifest(PushSettings settings) {
            var app = new XElement("application", Metadata("firebase_messaging_auto_init_enabled", "value", "false"));
            if (settings.enabledForGame) {
                app.Add(Metadata("firebase_messaging_installation_id_enabled", "value", "true"),
                    Metadata(ActivityMetadata, "value", AndroidActivity(File.Exists("Assets/Plugins/Android/AndroidManifest.xml") ? File.ReadAllText("Assets/Plugins/Android/AndroidManifest.xml") : null)),
                    Metadata("firebase_analytics_collection_enabled", "value", "false"),
                    Metadata(IconMetadata, "resource", "@drawable/" + NotificationAndroidChannels.SmallIcon));
                if (settings.DefaultType is { } type) app.Add(Metadata(ChannelMetadata, "value", type.channelId));
                if (settings.useAccentColor) app.Add(Metadata(ColorMetadata, "resource", "@color/" + ColorName));
            }
            return new XElement("manifest", new XAttribute(XNamespace.Xmlns + "android", android.NamespaceName),
                new XAttribute("package", "com.riseon.notifications.cloud.metadata"),
                new XElement("uses-permission", new XAttribute(android + "name", "android.permission.POST_NOTIFICATIONS")), app).ToString() + "\n";

            static XElement Metadata(string name, string type, string value) { return new("meta-data", new XAttribute(android + "name", name), new XAttribute(android + type, value)); }
        }

        private static string Colors(PushSettings settings) {
            var color = settings.accentColor;
            return string.Format(CultureInfo.InvariantCulture, "<resources><color name=\"{0}\">#{1:X2}{2:X2}{3:X2}{4:X2}</color></resources>\n",
                ColorName, color.a, color.r, color.g, color.b);
        }

        internal static string AndroidActivity(string manifest) {
            if (manifest == null) return "com.google.firebase.MessagingUnityPlayerActivity";
            var xml = XDocument.Parse(manifest);
            var app = xml.Root?.Element("application") ?? throw new FormatException("The custom Android manifest needs an application element.");
            var launchers = app.Elements().Where(node => node.Name.LocalName is "activity" or "activity-alias" &&
                node.Elements("intent-filter").Any(filter =>
                    filter.Elements("action").Any(action => (string)action.Attribute(android + "name") is "android.intent.action.MAIN") &&
                    filter.Elements("category").Any(category => (string)category.Attribute(android + "name") is "android.intent.category.LAUNCHER"))).ToArray();
            if (launchers.Length is not 1) throw new FormatException("Keep one Android launcher before applying push setup.");
            var launcher = launchers[0];
            if ((string)launcher.Attribute(android + "enabled") is "false" || (string)launcher.Attribute(android + "exported") is "false")
                throw new FormatException("The Android notification launcher must be enabled and exported.");
            var activity = (string)launcher.Attribute(android + (launcher.Name.LocalName is "activity-alias" ? "targetActivity" : "name"));
            if (string.IsNullOrWhiteSpace(activity)) throw new FormatException("The Android launcher needs an activity class.");
            if (!activity.Contains('.') || activity.StartsWith(".", StringComparison.Ordinal)) {
                var package = (string)xml.Root.Attribute("package");
                if (string.IsNullOrWhiteSpace(package)) throw new FormatException("A relative Android launcher needs its manifest package.");
                activity = package + (activity.StartsWith(".", StringComparison.Ordinal) ? "" : ".") + activity;
            }
            if (!System.Text.RegularExpressions.Regex.IsMatch(activity, @"\A[A-Za-z_$][A-Za-z0-9_$]*(\.[A-Za-z_$][A-Za-z0-9_$]*)+\z"))
                throw new FormatException("Use a concrete Android launcher class for notification opens.");
            return activity;
        }

        private static void CheckAndroidManifest(PushSettings settings, List<PushIssue> issues) {
            try {
                var hasColor = settings.enabledForGame && settings.useAccentColor;
                if (!Matches(AndroidManifest, Manifest(settings)) ||
                    (hasColor ? !Matches(AndroidColors, Colors(settings)) : File.Exists(AndroidColors)))
                    issues.Add(new("android.manifest", "Apply Android push setup to generate the current FCM metadata and notification launch activity.", PushFix.Setup));
            } catch (Exception error) when (error is FormatException or System.Xml.XmlException or IOException or UnauthorizedAccessException) {
                issues.Add(new("android.launchActivity", "Fix the custom Android launcher before applying push setup: " + error.Message, PushFix.PlayerSettings));
            }
        }

        private static bool Matches(string path, string expected) { return File.Exists(path) &&
            File.ReadAllText(path).Replace("\r\n", "\n") == expected.Replace("\r\n", "\n"); }

        private static void CheckLauncher(List<PushIssue> issues) {
            const string path = "Assets/Plugins/Android/AndroidManifest.xml";
            if (!File.Exists(path)) return;
            try {
                var xml = XDocument.Load(path);
                var launchers = xml.Root?.Element("application")?.Elements().Where(node =>
                    node.Elements("intent-filter").Any(filter =>
                        filter.Elements("action").Any(action => (string)action.Attribute(android + "name") is "android.intent.action.MAIN") &&
                        filter.Elements("category").Any(category => (string)category.Attribute(android + "name") is "android.intent.category.LAUNCHER"))).ToArray();
                if (launchers?.Length > 1 || launchers?.Any(node => (string)node.Attribute(android + "exported") is "false") is true)
                    issues.Add(new("android.launcher", "Keep one exported Android launcher that forwards FCM startup and warm intents.", PushFix.PlayerSettings));
                else if (launchers?.Length is 1)
                    issues.Add(new("android.customLauncher", "Verify the custom launcher in the merged manifest and preserve Firebase Messaging intent forwarding.", PushFix.PlayerSettings, blocking: false));
            } catch (Exception error) when (error is System.Xml.XmlException or IOException) {
                issues.Add(new("android.manifestSource", "The custom Android manifest cannot be read as XML.", PushFix.PlayerSettings));
            }
        }
    }
}