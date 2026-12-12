using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Firebase.Editor;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Notifications.Cloud.Editor {
    internal static partial class PushSettingsProvider {
        private const string Page = "Project/RiseOn/Notifications/Cloud";
        private const string FirebasePage = "Project/RiseOn/Firebase";
        private const string RuntimeSection = "RiseOn.Notifications.Cloud.Runtime";
        private const string BuildSection = "RiseOn.Notifications.Cloud.Build";
        private static readonly (string, string)[] environments = { ("QA", "qa"), ("Production", "prod") };
        private static readonly (string, int)[] targets = { ("Android", 0), ("iOS", 1) };
        private static int targetIndex;
        private static IReadOnlyList<PushIssue> issues;
        private static bool showSetup;
        private static bool reloading;
        private static string error;
        private static PushSettings applied;
        private static PushSettings draft;
        private static string baseline, appliedSnapshot;
        private static PushKeys.Review renameReview;
        private static bool Pending => draft != null && EditorJsonUtility.ToJson(draft) != baseline;
        private static BuildTarget Target => targetIndex is 0 ? BuildTarget.Android : BuildTarget.iOS;

        [MenuItem("RiseOn/Notifications/Cloud")]
        private static void Open() => SettingsService.OpenProjectSettings(Page);

        [InitializeOnLoadMethod]
        private static void WatchReload() => AssemblyReloadEvents.beforeAssemblyReload += () => reloading = true;

        [SettingsProvider]
        private static SettingsProvider Create() => new(Page, SettingsScope.Project) {
            label = "Cloud",
            guiHandler = _ => Draw(),
            deactivateHandler = Leave,
            keywords = new[] { "notification", "Firebase", "push", "FCM", "APNs", "topic", "consent" }
        };

        private static void Draw() {
            using var page = SettingsPage.Begin();
            if (error != null) HelpBoxUtils.Draw(error, MessageType.Error);
            var settings = PushBuildSetup.ReadSettings();
            if (settings == null) {
                if (HelpBoxUtils.Draw("Create settings to configure push notifications.", MessageType.Info, new GUIContent("Create settings")))
                    Run(() => PushBuildSetup.CreateSettings());
                return;
            }
            if (draft == null || applied != settings || (!Pending && appliedSnapshot != EditorJsonUtility.ToJson(settings))) LoadDraft(settings);
            DeferredSave.Request(settings);
            if (issues != null) foreach (var issue in issues) DrawIssue(issue);
            var problem = RuntimeProblem(draft);
            if (problem != null) HelpBoxUtils.Draw(problem, MessageType.Error);
            var needsRefactor = problem == null && PushKeys.Renames(applied, draft).Count > 0;
            if (Pending) {
                var choice = HelpBoxUtils.Draw("Runtime edits are waiting to be applied. They include notification type keys.",
                    MessageType.Warning, (new GUIContent("Apply runtime"), problem == null && !needsRefactor), (new GUIContent("Discard edits"), true));
                if (choice is 0) Run(ApplyRuntime);
                if (choice is 1) LoadDraft(settings);
            } else if (problem == null && !PushKeys.Matches(PushKeys.Source(draft)) &&
                HelpBoxUtils.Draw("The C# notification type keys need to be written.", MessageType.Info, new GUIContent("Apply runtime"))) {
                Run(ApplyRuntime);
            }

            using (var runtime = Section.Foldout(RuntimeSection, "Runtime settings", "Settings that ship in the game.", onFold: (open, alt) => {
                if (alt) SetTypeFolds(open);
            })) {
                if (runtime.Open) DrawRuntime();
            }
            using (var build = Section.Foldout(BuildSection, "Build setup", "Review the mobile project and export changes.")) {
                if (build.Open) DrawBuild(settings);
            }
            if (needsRefactor) {
                HelpBoxUtils.Draw("Renamed keys need a caller preview. Refactoring scripts is separate from asset Undo.", MessageType.Info);
                if (GUILayout.Button("Preview renames")) Run(() => renameReview = PushKeys.Preview(applied, draft));
                if (renameReview != null) {
                    EditorGUILayout.LabelField("Caller references", renameReview.References.ToString());
                    foreach (var path in renameReview.Paths) EditorGUILayout.SelectableLabel(path, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(18));
                    if (GUILayout.Button("Refactor callers and apply runtime")) Run(() => ApplyRuntime(renameReview));
                }
            }
            DrawCompose(settings);
        }

        private static void DrawRuntime() {
            var asset = new SerializedObject(draft);
            asset.Update();
            Field(asset, "enabledForGame", "Enable Cloud");
            Field(asset, "gameSlug", "Game slug");
            ChoiceFieldUtils.Value(new GUIContent("Environment"), environments, draft.environment, picked => {
                if (draft == null) return;
                Undo.RecordObject(draft, "Select Cloud environment");
                draft.environment = picked;
            });
            Field(asset, "defaultLocale", "Default locale");
            Field(asset, "qaTopic", "QA cohort");
            Field(asset, "useAccentColor", "Accent override", "Set a custom Android notification accent color.");
            if (asset.FindProperty("useAccentColor").boolValue) Field(asset, "accentColor", "Accent color");
            Field(asset, "iosProductionSigning", "APNs production", "The exported entitlement must match the signing profile.");
            Field(asset, "iosImageExtension", "Image extension", "Enable after installing an iOS Notification Service Extension.");
            DrawTypes(asset);
            asset.ApplyModifiedProperties();

            static void Field(SerializedObject asset, string name, string label, string tooltip = null) { EditorGUILayout.PropertyField(asset.FindProperty(name), new GUIContent(label, tooltip)); }
        }

        private static void DrawBuild(PushSettings settings) {
            ChoiceFieldUtils.Value(new GUIContent("Target"), targets, targetIndex, picked => {
                targetIndex = picked;
                issues = null;
                showSetup = false;
            });
            if (GUILayout.Button("Check configuration")) Run(() => issues = PushBuildSetup.Collect(settings, Target));
            using (new EditorGUI.DisabledScope(Pending)) {
                if (GUILayout.Button("Preview push setup")) showSetup = !showSetup;
                if (showSetup) {
                    HelpBoxUtils.Draw(PushBuildSetup.Preview(settings, Target), MessageType.Info);
                    if (GUILayout.Button("Apply push setup")) Run(() => {
                        PushBuildSetup.Apply(settings, Target);
                        issues = PushBuildSetup.Collect(settings, Target);
                        showSetup = false;
                    });
                }
            }
        }

        private static void DrawIssue(PushIssue issue) {
            var label = issue.fix switch {
                PushFix.Setup => "Review setup",
                PushFix.Policy => "Review runtime",
                PushFix.LocalSettings => "Local Notifications",
                PushFix.PlayerSettings => "Player settings",
                PushFix.Apns => "APNs config",
                PushFix.FirebaseSettings => "Firebase settings",
                PushFix.FirebaseAsset => "Select config",
                PushFix.Packages => "Package Manager",
                _ => null
            };
            if (!HelpBoxUtils.Draw(issue.message, issue.blocking ? MessageType.Error : MessageType.Warning,
                label == null ? null : new GUIContent(label, issue.id))) return;
            switch (issue.fix) {
                case PushFix.Setup: SessionState.SetBool(BuildSection, true); showSetup = true; break;
                case PushFix.Policy: SessionState.SetBool(RuntimeSection, true); break;
                case PushFix.LocalSettings: SettingsService.OpenProjectSettings("Project/RiseOn/Notifications"); break;
                case PushFix.PlayerSettings: SettingsService.OpenProjectSettings("Project/Player"); break;
                case PushFix.Apns:
                    var project = FirebaseMessagingEditor.GetVerifiedProjectId(BuildTarget.iOS);
                    if (project == issue.destination && new PushProject(project, null, null, null, false).Apns is { } apns) Application.OpenURL(apns);
                    else SettingsService.OpenProjectSettings(FirebasePage);
                    break;
                case PushFix.FirebaseSettings: SettingsService.OpenProjectSettings(FirebasePage); break;
                case PushFix.FirebaseAsset:
                    var asset = AssetDatabase.LoadMainAssetAtPath(issue.destination);
                    if (asset != null) { Selection.activeObject = asset; EditorGUIUtility.PingObject(asset); }
                    else SettingsService.OpenProjectSettings(FirebasePage);
                    break;
                case PushFix.Packages: UnityEditor.PackageManager.UI.Window.Open(issue.destination); break;
            }
        }

        private static string RuntimeProblem(PushSettings settings) {
            try {
                if (settings.enabledForGame) settings.Validate();
                else settings.ValidateTypes();
                PushKeys.Source(settings);
                return null;
            } catch (Exception failure) { return failure.Message; }
        }

        private static void ApplyRuntime() { ApplyRuntime(null); }

        private static void ApplyRuntime(PushKeys.Review review) {
            if (RuntimeProblem(draft) is { } problem) throw new InvalidOperationException(problem);
            if (EditorJsonUtility.ToJson(applied) != appliedSnapshot)
                throw new InvalidOperationException("The applied asset changed. Discard the pending edits and edit the new version.");
            PushKeys.Apply(applied, draft, review);
            LoadDraft(applied);
        }

        private static void LoadDraft(PushSettings settings) {
            if (draft != null) UnityEngine.Object.DestroyImmediate(draft);
            renameReview = null;
            applied = settings;
            appliedSnapshot = EditorJsonUtility.ToJson(settings);
            draft = UnityEngine.Object.Instantiate(settings);
            draft.name = settings.name;
            // HideFlags are serialized by EditorJsonUtility.
            baseline = EditorJsonUtility.ToJson(draft);
            issues = null;
            showSetup = false;
            InvalidateCompose();
        }

        private static void Leave() {
            if (reloading || !Pending) return;
            var problem = RuntimeProblem(draft);
            if (problem == null && PushKeys.Renames(applied, draft).Count > 0) {
                if (EditorUtility.DisplayDialog("Unapplied Cloud renames", "Return to Cloud to preview callers and apply the rename. Keep these pending edits or discard them?", "Keep edits", "Discard edits")) return;
                LoadDraft(applied);
                return;
            }
            if (problem == null && EditorUtility.DisplayDialog("Unapplied Cloud runtime edits",
                    "Apply the runtime asset and regenerate the C# type keys, or discard these edits.", "Apply runtime", "Discard edits")) {
                Run(ApplyRuntime);
            } else if (problem == null || EditorUtility.DisplayDialog("Invalid Cloud runtime edits", problem, "Discard edits", "Keep edits")) {
                LoadDraft(applied);
            }
        }

        private static void Run(Action action) {
            try { action(); error = null; }
            catch (Exception failure) { error = failure.Message; }
        }
    }
}