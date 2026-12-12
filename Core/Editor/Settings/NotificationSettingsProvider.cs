using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiseOn.Utils.Editor;
using RiseOn.Utils.Editor.SearchWindow;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Notifications.Editor {
    [InitializeOnLoad]
    internal static class NotificationSettingsProvider {
        private static bool reloading;
        static NotificationSettingsProvider() { AssemblyReloadEvents.beforeAssemblyReload += () => reloading = true; }
        internal const string Page = "Project/RiseOn/Notifications";
        private static readonly SettingsTree projectTree = new(), dataTree = new();
        private static readonly Dictionary<NotificationDefinition, SettingsTree> definitionTrees = new();
        private static readonly SectionRows definitions = new(), schedule = new();
        private static CodeRename.Plan renamePlan;
        private static string previewHash, error;
        private static int testType;
        private static string simulationOccurrence = "";
        [MenuItem("RiseOn/Notifications/Local")]
        private static void Open() { SettingsService.OpenProjectSettings(Page); }
        [SettingsProvider]
        private static SettingsProvider Create() {
            return new(Page, SettingsScope.Project) { guiHandler = _ => Draw(), deactivateHandler = () => Leave(EditorUtility.DisplayDialog), keywords = new[] { "reminder", "notification", "permission", "schedule", "channel", "icon", "Opened" } };
        }
        internal static void Leave(Func<string, string, string, string, bool> confirm) {
            try {
                var settings = NotificationProjectSettings.Find();
                if (reloading || settings == null) return;
                var valid = NotificationValidator.Issues(settings, false).Length is 0;
                if (valid && NotificationCompiler.IsApplied(settings)) return;
                const string message = "Apply writes the notification catalog and generated code. Discard restores the last applied authoring snapshot. Neither action undoes refactored scripts or Unity notification setup.";
                var canDiscard = File.Exists(NotificationCompiler.Snapshot);
                var canApply = valid && (NotificationCompiler.Renames(settings).Count is 0 || File.Exists(NotificationCompiler.Refactored) && File.ReadAllText(NotificationCompiler.Refactored) == NotificationCompiler.Hash(settings));
                if (!canApply) {
                    if (canDiscard && confirm("Unapplied Notifications edits", message + " Resolve validation or preview and refactor renamed callers before Apply.", "Discard authoring edits", "Keep authoring edits")) Run(() => NotificationCompiler.Revert(settings), repaint: false);
                    else if (!canDiscard) confirm("Unapplied Notifications edits", "No applied snapshot is available. Keep the edits and resolve validation or refactor renamed callers before Apply.", "Keep authoring edits", "");
                } else if (confirm("Unapplied Notifications edits", message + (canDiscard ? "" : " No applied snapshot is available to discard."), "Apply definitions and code", canDiscard ? "Discard authoring edits" : "Keep authoring edits")) Run(() => NotificationCompiler.Apply(settings), repaint: false);
                else if (canDiscard) Run(() => NotificationCompiler.Revert(settings), repaint: false);
            } finally { Dispose(); }
        }
        internal static void Dispose() { projectTree.Dispose(); dataTree.Dispose(); foreach (var tree in definitionTrees.Values) tree.Dispose(); definitionTrees.Clear(); }
        private static void Run(Action action, bool repaint = true) { try { action(); error = null; } catch (Exception exception) { error = exception.Message; UnityEngine.Debug.LogException(exception); } if (repaint) RepaintUtils.Request(); }
        internal static void Draw() {
            using var page = SettingsPage.Begin();
            NotificationProjectSettings settings;
            try { settings = NotificationProjectSettings.Find(); } catch (Exception exception) { EditorGUILayout.HelpBox(exception.Message, MessageType.Error); return; }
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            foreach (var issue in NotificationValidator.Issues(settings, true)) {
                EditorGUILayout.HelpBox(issue, MessageType.Error);
                if (GUILayout.Button(issue.Contains("icon") || issue.Contains("Android channel") ? "Edit Android settings" : issue.Contains("Unity") || issue.Contains("inexact") ? "Review local setup" : "Show Notifications authoring")) {
                    if (issue.Contains("icon") || issue.Contains("Android channel")) SessionState.SetBool("RiseOn.Notifications.Android", true);
                    else if (issue.Contains("Unity") || issue.Contains("inexact")) SessionState.SetBool("RiseOn.Notifications.Setup", true);
                    else if (settings != null) EditorGUIUtility.PingObject(settings);
                }
            }
            if (settings == null) { if (GUILayout.Button("Create Notifications settings")) Run(() => NotificationProjectSettings.Create()); return; }
            bool applied;
            try { applied = NotificationCompiler.IsApplied(settings); } catch (Exception exception) { applied = false; EditorGUILayout.HelpBox(exception.Message, MessageType.Error); }
            EditorGUILayout.HelpBox(applied ? "Applied. No rules or desired entries means no reminders. Each new type starts enabled." : "Authoring has unapplied changes. Preview and Refactor changed keys before Apply.", applied ? MessageType.Info : MessageType.Warning);
            if (GUILayout.Button("Apply definitions and code")) Run(() => NotificationCompiler.Apply(settings));
            if (GUILayout.Button("Revert unapplied authoring")) Run(() => {
                if (EditorUtility.DisplayDialog("Revert unapplied authoring", "Restore the last applied authoring snapshot. Refactored scripts, generated code, and Unity notification setup remain unchanged.", "Revert unapplied authoring", "Keep authoring edits")) NotificationCompiler.Revert(settings);
            });
            if (File.Exists(NotificationCompiler.Input) && GUILayout.Button("Show generated input")) EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(NotificationCompiler.Input));
            using (var section = new Section("Notifications", "Definitions keep their .meta identity when renamed or moved. Removing a type first previews callers and bindings.", buttons: 1, padded: false)) {
                if (section.Button(0, SdfIconType.Plus, "Create a notification type")) Run(() => settings.Add());
                definitions.Draw(settings.data.definitions.Count, index => DrawDefinition(settings, index), "Add a type to start.",
                    (from, to) => Run(() => { Undo.RecordObject(settings.data, "Reorder notification types"); var item = settings.data.definitions[from]; settings.data.definitions.RemoveAt(from); settings.data.definitions.Insert(to, item); EditorUtility.SetDirty(settings.data); DeferredSave.Request(settings.data); }),
                    index => Run(() => {
                        var item = settings.data.definitions[index];
                        if (item == null) throw new InvalidOperationException("Restore the missing definition asset/.meta before previewing deletion. A lookup failure is not zero usages.");
                        var usages = NotificationCompiler.Usages(settings, item);
                        if (!EditorUtility.DisplayDialog("Remove notification type", "Callers and bindings:\n" + (usages.Length is 0 ? "None found in the current Editor compilation and asset bindings." : string.Join("\n", usages)) + "\nThe definition asset remains available for Undo/Revert. Remove or reassign remaining usages before Apply.", "Remove from catalog", "Keep")) return;
                        Undo.RecordObject(settings.data, "Remove notification type"); settings.data.definitions.RemoveAt(index); EditorUtility.SetDirty(settings.data); DeferredSave.Request(settings.data);
                    }));
                var project = projectTree.Begin(settings);
                project.Children["outputNamespace"].Draw(new GUIContent("Namespace")); project.Children["outputAssembly"].Draw(new GUIContent("Game assembly")); projectTree.End();
            }
            var renames = NotificationCompiler.Renames(settings);
            if (renames.Count > 0) {
                EditorGUILayout.LabelField("Changed keys", string.Join(", ", renames.Select(x => x.From + " → " + x.To)), EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("Preview renames")) Run(() => { renamePlan = CodeRename.Preview(NotificationCompiler.OutputType(settings), renames); previewHash = NotificationCompiler.Hash(settings); });
                if (renamePlan != null) {
                    foreach (var path in renamePlan.Paths) EditorGUILayout.SelectableLabel(path, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(18));
                    if (GUILayout.Button("Refactor reviewed callers")) Run(() => {
                        if (previewHash != NotificationCompiler.Hash(settings)) throw new InvalidOperationException("Authoring changed. Preview renames again.");
                        CodeRename.Apply(renamePlan); File.WriteAllText(NotificationCompiler.Refactored, previewHash); renamePlan = null; AssetDatabase.Refresh();
                    });
                }
            }
            var root = dataTree.Begin(settings.data);
            using (var section = Section.Foldout("RiseOn.Notifications.Schedule", "Schedule", "Rules build the background plan after the minimum foreground session. Empty means SDK reminders only.", buttons: 1, padded: false, onFold: (open, alt) => { if (alt) Section.SetExpandedRecursively(root.Children["rules"], open); })) {
                if (section.Button(0, SdfIconType.Plus, "Add a schedule rule")) Run(() => { Undo.RecordObject(settings.data, "Add notification rule"); settings.data.rules.Add(new()); EditorUtility.SetDirty(settings.data); DeferredSave.Request(settings.data); });
                if (section.Open) {
                    root.Children["minimumSessionDuration"].Draw(new GUIContent("Min session (s)", "Minimum foreground duration before submitting the whole plan. Time spent in the background does not count."));
                    schedule.Draw(settings.data.rules.Count, index => root.Children["rules"].Children[index].Draw(null), "Add a rule or use SDK reminders.",
                        (from, to) => Run(() => { Undo.RecordObject(settings.data, "Reorder notification rules"); var item = settings.data.rules[from]; settings.data.rules.RemoveAt(from); settings.data.rules.Insert(to, item); EditorUtility.SetDirty(settings.data); DeferredSave.Request(settings.data); }),
                        index => Run(() => { Undo.RecordObject(settings.data, "Remove notification rule"); settings.data.rules.RemoveAt(index); EditorUtility.SetDirty(settings.data); DeferredSave.Request(settings.data); }));
                }
            }
            using (var section = new Section("Permission", "iOS usually asks once. Android 13+ may ask at most twice after denials, depending on OS/target. Target 32 or older may stop after one denial. Swipe-away does not change permission. RequestPermission does not guarantee a prompt; the player may open Settings.")) {
                root.Children["editorPermissionSortingOrder"].Draw(new GUIContent("Editor sorting order", "Permission simulation only. Default 31600 is in the native simulation band. OS notification UI keeps its own order."));
                root.Children["autoRequestPermissionOnAppOpen"].Draw(new GUIContent("Ask on app open", "Enabled by default. Disable for contextual game UI that calls RequestPermission after explaining the benefit. The pack performs one request operation after Boot, without blocking readiness; resume only refreshes."));
            }
            using (var section = Section.Foldout("RiseOn.Notifications.Android", "Android", "One stable Reminders channel. User channel choices are preserved; the pack never deletes a channel.", onFold: (open, alt) => { if (alt) { Section.SetExpandedRecursively(root.Children["channelName"], open); Section.SetExpandedRecursively(root.Children["channelDescription"], open); } })) {
                if (section.Open) {
                    root.Children["channelName"].Draw(new GUIContent("Channel")); root.Children["channelDescription"].Draw(new GUIContent("Description")); DrawIcons();
                }
            }
            dataTree.End();
            using (var section = Section.Foldout("RiseOn.Notifications.Setup", "Setup", "Explicit local-only changes to Unity Mobile Notifications settings. Push capability and remote registration remain owned by their consumer.", onFold: (_, _) => { })) {
                if (section.Open) {
                    EditorGUILayout.LabelField("Changes: iOS launch authorization off; Android reboot reschedule on; exact scheduling and its exemption permissions off.", EditorStyles.wordWrappedLabel);
                    if (GUILayout.Button("Apply local notification setup")) Run(NotificationSetup.Apply);
                    if (GUILayout.Button("Open Unity notification settings")) SettingsService.OpenProjectSettings("Project/Mobile Notification Settings");
                    if (GUILayout.Button("Open Notifications Boot step")) SettingsService.OpenProjectSettings("Project/RiseOn/Bootstrapper");
                }
            }
            using (var section = Section.Foldout("RiseOn.Notifications.Inspection", "Preview and Play inspection", "Preview resolves times only. Conditions run once per rule; target conditions run per resolved candidate on background plan construction, never by this page.", onFold: (_, _) => { })) {
                if (section.Open) DrawInspection(settings);
            }
            static void DrawDefinition(NotificationProjectSettings settings, int index) {
                var item = settings.data.definitions[index]; if (item == null) { EditorGUILayout.LabelField("Missing definition asset"); return; }
                if (!definitionTrees.TryGetValue(item, out var tree)) definitionTrees[item] = tree = new SettingsTree();
                var value = tree.Begin(item); value.Children["key"].Draw(); value.Children["displayName"].Draw(); value.Children["content"].Draw(); tree.End();
                EditorGUILayout.LabelField("Scheduling", settings.data.rules.Any(x => x.type == item) ? "Rules; SDK reminder may also coexist" : "SDK reminder only until a rule is added", EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("Duplicate type")) Run(() => settings.Add(item));
            }
        }
        private static void DrawIcons() {
            var data = NotificationSetup.Read();
            try {
                foreach (var large in new[] { false, true }) {
                    var id = large ? NotificationPlatform.LargeIcon : NotificationPlatform.SmallIcon;
                    var current = data.DrawableResources.FirstOrDefault(x => x.Id == id)?.Asset;
                    var field = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), new GUIContent(large ? "Large icon" : "Small icon", large ? "Optional. A square texture of at least 192 pixels, with Read/Write enabled." : "Required for active types. A square alpha silhouette of at least 48 pixels, with Read/Write enabled."));
                    if (GUI.Button(field, new GUIContent(current == null ? "None" : current.name, current == null ? null : AssetPreview.GetMiniThumbnail(current)), EditorStyles.objectField)) ObjectSearchWindow.Open(field, large ? "Large icon" : "Small icon", node => Run(() => NotificationSetup.Bind(node.Data as Texture2D, large)), typeof(Texture2D), allowSceneObjects: false, current: current, mode: SearchWindowMode.DropDown);
                    if (field.Contains(Event.current.mousePosition) && Event.current.type is EventType.DragUpdated or EventType.DragPerform) {
                        var dropped = DragAndDrop.objectReferences.OfType<Texture2D>().FirstOrDefault(AssetDatabase.Contains);
                        if (dropped != null) { DragAndDrop.visualMode = DragAndDropVisualMode.Copy; if (Event.current.type is EventType.DragPerform) { DragAndDrop.AcceptDrag(); Run(() => NotificationSetup.Bind(dropped, large)); } Event.current.Use(); }
                    }
                    if (current != null && !current.isReadable && GUILayout.Button("Enable icon Read/Write")) Run(() => {
                        var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(current));
                        Undo.RecordObject(importer, "Enable Notifications icon Read/Write"); importer.isReadable = true; importer.SaveAndReimport();
                    });
                    if (current != null && !large) { var rect = GUILayoutUtility.GetRect(64, 64, GUILayout.ExpandWidth(false)); EditorGUI.DrawTextureAlpha(rect, current); }
                }
            } finally { UnityEngine.Object.DestroyImmediate(data); }
        }
        internal static IEnumerable<(string Label, string Value)> InspectionRows(NotificationProjectSettings settings, NotificationSnapshot snapshot) {
            yield return ("Source / ready", snapshot.Source + " / " + snapshot.Ready);
            var permission = snapshot.Permission;
            yield return ("Permission", permission.Status + " / " + permission.NativeStatus + " @ " + permission.ObservedAt.ToString("O"));
            yield return ("Channel allowed", Capability(permission.ChannelAllowed));
            yield return ("Alert / sound", Capability(permission.Alert) + " / " + Capability(permission.Sound));
            yield return ("Badge / notification center", Capability(permission.Badge) + " / " + Capability(permission.NotificationCenter));
            if (permission.Error != null) yield return ("Permission error", permission.Error.ToString());
            foreach (var entry in snapshot.Preferences) yield return ("Preference " + TypeName(settings, entry.Key), entry.Value ? "Enabled" : "Disabled");
            var plan = snapshot.Owned.Where(x => x.Pending).ToArray();
            yield return ("Reserved plan count", plan.Length.ToString());
            yield return ("Requested / last observed pending", plan.Count(x => x.Requested) + " / " + plan.Count(x => snapshot.Results.Any(result => result.Operation is "ObservedPending" && result.Source == x.Occurrence)));
            yield return ("Observation", "Cached submission observations; requested does not prove delivery. No native query runs on repaint.");
            yield return ("Listeners / pending opens", snapshot.Listeners + " / " + snapshot.PendingOpens.Count);
            foreach (var entry in snapshot.Reminders) {
                yield return ("Desired " + TypeName(settings, entry.Type), entry.At.ToString("O") + " / expires " + entry.ExpiresAt + " / " + entry.Original);
                yield return ("Desired content", Content(entry.Content, "No override; content is resolved when building the plan."));
            }
            foreach (var entry in snapshot.Owned) {
                yield return ("Owned " + TypeName(settings, entry.Type), entry.Occurrence + " / native " + entry.NativeIdentifier + " / " + entry.Source + " / " + entry.At.ToString("O") + " / pending " + entry.Pending + " / requested " + entry.Requested);
                yield return ("Resolved content", Content(entry.Content, "No retained resolved content."));
            }
            foreach (var entry in snapshot.Conditions) yield return ("Condition " + entry.Rule, entry.Result + " " + entry.Error);
            foreach (var entry in snapshot.TargetConditions) yield return ("Target condition " + entry.Target.Rule + " at " + entry.Target.At.ToString("O"), entry.Result + " / " + entry.Target.TimeZone.Id + " / local " + entry.Target.LocalTime.ToString("O") + " " + entry.Error);
            foreach (var entry in snapshot.PendingOpens) yield return ("Pending open " + TypeName(settings, entry.Type), entry.Occurrence + " / " + entry.Status + " / " + entry.Source + " @ " + entry.ObservedAt.ToString("O"));
            foreach (var result in snapshot.Results) yield return ("Operation / persist / dispatch", result.ToString());
            static string Capability(bool? value) { return value.HasValue ? value.Value.ToString() : "Not observed / unsupported"; }
            static string TypeName(NotificationProjectSettings settings, NotificationType type) {
                var definition = settings.data.definitions.FirstOrDefault(x => x != null && x.Type.Equals(type));
                return definition == null ? type.ToString() : definition.displayName + " (" + definition.key + ")";
            }
            static string Content(NotificationContent content, string empty) { return content == null ? empty : "Title: " + content.Title + "\nBody: " + content.Body + "\nLocale: " + (string.IsNullOrEmpty(content.Locale) ? "Unspecified" : content.Locale); }
        }
        private static void DrawInspection(NotificationProjectSettings settings) {
            if (!EditorApplication.isPlaying) {
                var anchor = DateTimeOffset.Now; EditorGUILayout.LabelField("Preview anchor", anchor.ToString("yyyy-MM-dd HH:mm:ss zzz"), EditorStyles.wordWrappedLabel); EditorGUILayout.LabelField("Time zone", TimeZoneInfo.Local.Id);
                foreach (var rule in settings.data.rules) {
                    EditorGUILayout.LabelField(rule.type == null ? "Missing type" : rule.type.key, "Condition not evaluated", EditorStyles.wordWrappedLabel);
                    try { foreach (var at in rule.Resolve(anchor, TimeZoneInfo.Local)) EditorGUILayout.LabelField(at.ToString("O"), EditorStyles.wordWrappedLabel); }
                    catch (Exception exception) { EditorGUILayout.LabelField(exception.Message, EditorStyles.wordWrappedLabel); }
                }
                return;
            }
            var snapshot = NotificationSdk.Snapshot;
            if (snapshot == null) { EditorGUILayout.LabelField("Notifications Boot has not initialized."); return; }
            foreach (var row in InspectionRows(settings, snapshot)) EditorGUILayout.LabelField(row.Label + ": " + row.Value, EditorStyles.wordWrappedLabel);
            if (!snapshot.Ready) return;
            if (GUILayout.Button("Request permission")) Run(() => _ = NotificationSdk.RequestPermission());
            if (settings.data.definitions.Count is 0) return;
            testType = Mathf.Clamp(testType, 0, settings.data.definitions.Count - 1);
            ChoiceFieldUtils.Value(new GUIContent("Simulation type"), settings.data.definitions.Select((x, i) => (x.displayName, i)).ToArray(), testType, selected => testType = selected);
            simulationOccurrence = EditorGUILayout.TextField("Occurrence (blank = new)", simulationOccurrence);
            if (GUILayout.Button("Simulate open")) Run(() => NotificationSdk.SimulateOpen(settings.data.definitions[testType].Type, simulationOccurrence));
        }
    }
    [CustomEditor(typeof(NotificationProjectSettings))]
    internal class NotificationSettingsInspector : UnityEditor.Editor {
        public override void OnInspectorGUI() { if (GUILayout.Button("Open Notifications settings")) SettingsService.OpenProjectSettings(NotificationSettingsProvider.Page); }
    }
    [CustomEditor(typeof(NotificationDefinition))]
    internal sealed class NotificationDefinitionInspector : NotificationSettingsInspector { }
    [CustomEditor(typeof(NotificationSettings))]
    internal sealed class NotificationCatalogInspector : NotificationSettingsInspector { }
}