using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEditor.Scripting.ScriptCompilation;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using RiseOn.Notifications.Editor;
namespace RiseOn.Notifications.Tests {
    public static class NotificationBatch {
        public static void Prepare() {
            var settings = NotificationProjectSettings.Find() ?? NotificationProjectSettings.Create();
            settings.outputNamespace = "NotificationFixture"; settings.outputAssembly = "Assembly-CSharp";
            if (settings.data.definitions.Count is 0) {
                var definition = settings.Add(); definition.key = "EnergyFull"; definition.displayName = "Energy full";
                definition.content = new NotificationContentLiteral { variants = new() { new("Energy is full", "Your energy has recovered.", "en-US") } }; EditorUtility.SetDirty(definition);
            }
            settings.data.autoRequestPermissionOnAppOpen = false;
            EditorUtility.SetDirty(settings); EditorUtility.SetDirty(settings.data); AssetDatabase.SaveAssets();
            NotificationSetup.Apply(); NotificationCompiler.Apply(settings); AssetDatabase.SaveAssets();
            File.WriteAllText("Library/notifications-prepare.txt", "Prepared fixture catalog and generated input");
            DumpCaptureApis();
        }
        public static void DumpCaptureApis() {
            var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
            var view = typeof(EditorWindow).Assembly.GetType("UnityEditor.GUIView");
            File.WriteAllLines("Library/notifications-capture-api.txt", view.GetMethods(flags).Where(x => x.Name.Contains("Grab") || x.Name.Contains("Repaint") || x.Name.Contains("Screen")).Select(x => x.ToString()));
        }
        public static void WriteCanonicalHash() {
            var settings = NotificationProjectSettings.Find();
            if (settings == null) throw new InvalidOperationException("Notification project settings were not found.");
            var output = Environment.GetEnvironmentVariable("NOTIFICATIONS_HASH_OUTPUT");
            if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("NOTIFICATIONS_HASH_OUTPUT is required.");
            File.WriteAllText(output, NotificationCompiler.Hash(settings));
        }
        public static void CompileTargets() {
            var lines = new System.Collections.Generic.List<string>();
            foreach (var target in new[] { BuildTarget.Android, BuildTarget.iOS }) {
                var group = BuildPipeline.GetBuildTargetGroup(target);
                var output = "Library/NotificationsCompile/" + target; Directory.CreateDirectory(output);
                var result = PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings { target = target, group = group, extraScriptingDefines = new[] { "ODIN_INSPECTOR" } }, output);
                lines.Add(target + ": assemblies=" + result.assemblies.Count);
                if (!result.assemblies.Any(x => x.EndsWith("RiseOn.Notifications.dll", StringComparison.Ordinal))) throw new BuildFailedException("Notifications runtime was not compiled for " + target);
            }
            File.WriteAllLines("Library/notifications-player-compile.txt", lines);
        }
        public static void BuildAndroid() { Build(BuildTarget.Android, "Build/notifications.apk"); }
        public static void ExportIOS() { Build(BuildTarget.iOS, "Build/IOS"); }
        private static void Build(BuildTarget target, string output) {
            var settings = NotificationProjectSettings.Find();
            if (settings == null) throw new BuildFailedException("Prepare notification fixture first.");
            var icon = new Texture2D(96, 96); var pixels = Enumerable.Range(0, 96 * 96).Select(i => i % 96 > 24 && i % 96 < 72 && i / 96 > 24 && i / 96 < 72 ? Color.white : Color.clear).ToArray(); icon.SetPixels(pixels); icon.Apply();
            Directory.CreateDirectory("Assets/NotificationsBuildFixture"); File.WriteAllBytes("Assets/NotificationsBuildFixture/small.png", icon.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(icon); AssetDatabase.Refresh();
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/NotificationsBuildFixture/small.png"); importer.isReadable = true; importer.SaveAndReimport();
            NotificationSetup.Bind(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/NotificationsBuildFixture/small.png"), false);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorSceneManager.SaveScene(scene, "Assets/NotificationsBuildFixture/Test.unity");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target)), "com.riseon.notifications.fixture");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target)), ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target)), ManagedStrippingLevel.Minimal);
            if (target is BuildTarget.Android) { PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; PlayerSettings.Android.minifyRelease = true; }
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/NotificationsBuildFixture/Test.unity" }, target = target, locationPathName = output, extraScriptingDefines = new[] { "ODIN_INSPECTOR" } });
            File.WriteAllText("Library/notifications-build-" + target + ".txt", report.summary.result + " errors=" + report.summary.totalErrors);
            if (report.summary.result is not BuildResult.Succeeded) throw new BuildFailedException("Notifications fixture " + target + " build failed.");
        }
    }
}