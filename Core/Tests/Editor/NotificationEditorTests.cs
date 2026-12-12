using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Notifications.Editor;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Notifications.Tests {
    public class NotificationEditorTests {
        [Test]
        public void ForegroundPushQueuedBeforeCloudSubscriptionIsDeliveredAfterSubscription() {
            NotificationRemoteResponses.Reset();
            var received = 0;
            Action<RemoteNotificationResponse> handler = _ => received++;
            var value = new RemoteNotificationResponse("queued", "title", "body", Array.Empty<System.Collections.Generic.KeyValuePair<string, string>>());
            try {
                NotificationRemoteResponses.Receive(value);
                NotificationRemoteResponses.ReceivedInForeground += handler;
                Assert.That(received, Is.EqualTo(1));
            } finally {
                NotificationRemoteResponses.ReceivedInForeground -= handler;
                NotificationRemoteResponses.Reset();
            }
        }
        [Test]
        public void OpenedPushCapturedBeforeCloudSubscriptionIsDeliveredAfterSubscription() {
            NotificationRemoteResponses.Reset();
            var received = 0;
            Action<RemoteNotificationResponse> handler = _ => received++;
            var value = new RemoteNotificationResponse("opened", "title", "body", Array.Empty<System.Collections.Generic.KeyValuePair<string, string>>());
            try {
                NotificationRemoteResponses.Capture(value);
                NotificationRemoteResponses.Opened += handler;
                Assert.That(received, Is.EqualTo(1));
            } finally {
                NotificationRemoteResponses.Opened -= handler;
                NotificationRemoteResponses.Reset();
            }
        }
        private static IEnumerable<TestCaseData> AuthoringPropertyTypes() {
            var settings = NotificationProjectSettings.Find();
            foreach (var item in Properties("project", new SerializedObject(settings))) yield return item;
            foreach (var item in Properties("data", new SerializedObject(settings.data))) yield return item;
            foreach (var definition in settings.data.definitions.Where(x => x != null)) {
                var owner = "definition:" + definition.guid;
                foreach (var item in Properties(owner, new SerializedObject(definition))) yield return item;
            }
            static IEnumerable<TestCaseData> Properties(string owner, SerializedObject serialized) {
                var iterator = serialized.GetIterator();
                if (iterator.Next(true)) do {
                    if (iterator.name is not "m_Script" and not "hash") yield return new TestCaseData(owner, iterator.propertyPath, iterator.propertyType);
                } while (iterator.Next(false));
            }
        }
        private static SerializedProperty AuthoringProperty(string owner, string path) {
            var settings = NotificationProjectSettings.Find();
            SerializedObject serialized = owner switch {
                "project" => new SerializedObject(settings),
                "data" => new SerializedObject(settings.data),
                _ when owner.StartsWith("definition:", StringComparison.Ordinal) => new SerializedObject(settings.data.definitions.Single(x => x != null && x.guid == owner.Substring("definition:".Length))),
                _ => throw new ArgumentException("Unknown authoring property owner: " + owner)
            };
            return serialized.FindProperty(path);
        }
        [TestCaseSource(nameof(AuthoringPropertyTypes))]
        public void CanonicalPropertyTableCoversAuthoringTypes(string owner, string path, SerializedPropertyType type) {
            var property = AuthoringProperty(owner, path);
            Assert.That(property, Is.Not.Null, owner + ":" + path);
            Assert.DoesNotThrow(() => NotificationCompiler.CanonicalProperty(property), owner + ":" + path);
            Assert.That(NotificationCompiler.CanonicalProperty(property), Does.Contain(":" + type + ":"), owner + ":" + path);
        }
        [Test] public void MissingCatalogKeepsBootMetadataReadableWithoutInitializingAService() {
            const string held = "Assets/NotificationsHeldCatalog.asset";
            NotificationSdk.Reset();
            Assert.That(AssetDatabase.MoveAsset(NotificationCompiler.Catalog, held), Is.Empty);
            try {
                Assert.That(NotificationSdk.Boot.CreateDefaults(), Is.Not.Null);
                Assert.That(NotificationSdk.Snapshot, Is.Null);
                Assert.Throws<InvalidOperationException>(() => _ = NotificationSettings.Current);
            } finally { Assert.That(AssetDatabase.MoveAsset(held, NotificationCompiler.Catalog), Is.Empty); }
        }
        [TestCase(true)] [TestCase(false)]
        public void LeavingValidEditsAppliesOrDiscardsOnlyAuthoring(bool apply) {
            var settings = NotificationProjectSettings.Find(); var previous = settings.data.minimumSessionDuration;
            try {
                settings.data.minimumSessionDuration = previous + 1;
                var asked = false;
                NotificationSettingsProvider.Leave((title, message, accept, cancel) => {
                    asked = true;
                    Assert.That(accept, Is.EqualTo("Apply definitions and code"));
                    Assert.That(cancel, Is.EqualTo("Discard authoring edits"));
                    Assert.That(message, Does.Contain("Neither action undoes refactored scripts"));
                    return apply;
                });
                Assert.That(asked, Is.True);
                Assert.That(settings.data.minimumSessionDuration, Is.EqualTo(apply ? previous + 1 : previous));
                Assert.That(NotificationCompiler.IsApplied(settings), Is.True);
            } finally { settings.data.minimumSessionDuration = previous; NotificationCompiler.Apply(settings); }
        }
        [TestCase(true)] [TestCase(false)]
        public void LeavingInvalidEditsOffersDiscardOrKeepWithoutApplying(bool discard) {
            var settings = NotificationProjectSettings.Find(); var previous = settings.outputNamespace;
            var output = File.ReadAllBytes(NotificationCompiler.OutputPath(settings));
            try {
                settings.outputNamespace = "invalid namespace";
                NotificationSettingsProvider.Leave((title, message, accept, cancel) => {
                    Assert.That(accept, Is.EqualTo("Discard authoring edits")); Assert.That(cancel, Is.EqualTo("Keep authoring edits")); return discard;
                });
                Assert.That(settings.outputNamespace, Is.EqualTo(discard ? previous : "invalid namespace"));
                Assert.That(File.ReadAllBytes(NotificationCompiler.OutputPath(settings)), Is.EqualTo(output));
            } finally { settings.outputNamespace = previous; }
        }
        [TestCase(true)] [TestCase(false)]
        public void LeavingMissingAssemblyOffersDiscardOrKeepBeforeFormatting(bool discard) {
            var settings = NotificationProjectSettings.Find(); var previous = settings.outputAssembly;
            var path = NotificationCompiler.OutputPath(settings); var output = File.ReadAllBytes(path);
            var asked = false;
            try {
                settings.outputAssembly = "Missing.Game.Assembly";
                NotificationSettingsProvider.Leave((title, message, accept, cancel) => {
                    asked = true;
                    Assert.That(accept, Is.EqualTo("Discard authoring edits")); Assert.That(cancel, Is.EqualTo("Keep authoring edits"));
                    return discard;
                });
                Assert.That(asked, Is.True);
                Assert.That(settings.outputAssembly, Is.EqualTo(discard ? previous : "Missing.Game.Assembly"));
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(output));
            } finally { settings.outputAssembly = previous; }
        }
        [TestCase(RuntimePlatform.WindowsPlayer, false)]
        [TestCase(RuntimePlatform.LinuxPlayer, false)]
        [TestCase(RuntimePlatform.OSXPlayer, false)]
        [TestCase(RuntimePlatform.WebGLPlayer, false)]
        [TestCase(RuntimePlatform.Android, true)]
        [TestCase(RuntimePlatform.IPhonePlayer, true)]
        [TestCase(RuntimePlatform.WindowsEditor, true)]
        [TestCase(RuntimePlatform.OSXEditor, true)]
        [TestCase(RuntimePlatform.LinuxEditor, true)]
        public void OnlySupportedPlatformsUseNotificationBackends(RuntimePlatform platform, bool expected) {
            Assert.That(NotificationPlatform.Supports(platform), Is.EqualTo(expected));
        }
        [Test] public void CustomAssemblyOutputStaysInThePackGeneratedFolder() {
            const string folder = "Assets/NotificationsAssemblyProbe";
            var settings = NotificationProjectSettings.Find(); var previous = settings.outputAssembly;
            Directory.CreateDirectory(folder);
            File.WriteAllText(folder + "/Game.NotificationsProbe.asmdef", "{\"name\":\"Game.NotificationsProbe\",\"references\":[\"RiseOn.Notifications\"],\"defineConstraints\":[\"ODIN_INSPECTOR\"]}");
            AssetDatabase.ImportAsset(folder + "/Game.NotificationsProbe.asmdef");
            try {
                settings.outputAssembly = "Game.NotificationsProbe";
                Assert.That(NotificationCompiler.OutputPath(settings), Is.EqualTo("Assets/RiseOn/Notifications/Generated/Notifications.g.cs"));
            } finally { settings.outputAssembly = previous; AssetDatabase.DeleteAsset(folder); }
        }
        [Test] public void ApplyUpdatesBusinessCatalogWithoutOwningBootScheduling() {
            var settings = NotificationProjectSettings.Find(); var auto = settings.data.autoRequestPermissionOnAppOpen;
            settings.data.autoRequestPermissionOnAppOpen = !auto;
            try { NotificationCompiler.Apply(settings); Assert.That(NotificationSettings.Current.autoRequestPermissionOnAppOpen, Is.EqualTo(!auto)); }
            finally { settings.data.autoRequestPermissionOnAppOpen = auto; NotificationCompiler.Apply(settings); }
        }

        [Test] public void FreshSettingsAndMissingNewPermissionFieldDefaultToTrue() {
            var fresh = ScriptableObject.CreateInstance<NotificationSettings>();
            try { Assert.That(fresh.autoRequestPermissionOnAppOpen, Is.True); EditorJsonUtility.FromJsonOverwrite("{}", fresh); Assert.That(fresh.autoRequestPermissionOnAppOpen, Is.True); }
            finally { UnityEngine.Object.DestroyImmediate(fresh); }
        }
        [Test] public void AppliedCatalogHasMatchingCompiledHashAndDeterministicInput() {
            var settings = NotificationProjectSettings.Find(); Assert.That(settings, Is.Not.Null);
            var before = File.ReadAllBytes(NotificationCompiler.Input); var time = File.GetLastWriteTimeUtc(NotificationCompiler.Input);
            NotificationCompiler.Apply(settings); Assert.That(File.ReadAllBytes(NotificationCompiler.Input), Is.EqualTo(before)); Assert.That(File.GetLastWriteTimeUtc(NotificationCompiler.Input), Is.EqualTo(time));
            Assert.That(NotificationCompiler.IsApplied(settings), Is.True); NotificationValidator.Validate(false);
        }
        [Test] public void PermissionOrderDefaultsAndAppliedCatalogTrackSettings() {
            var fresh = ScriptableObject.CreateInstance<NotificationSettings>();
            try {
                EditorJsonUtility.FromJsonOverwrite("{}", fresh);
                Assert.That(fresh.editorPermissionSortingOrder, Is.EqualTo(31600));
            } finally { UnityEngine.Object.DestroyImmediate(fresh); }
            var settings = NotificationProjectSettings.Find(); var previous = settings.data.editorPermissionSortingOrder;
            try {
                settings.data.editorPermissionSortingOrder = 12345;
                Assert.That(NotificationCompiler.IsApplied(settings), Is.False);
                NotificationCompiler.Apply(settings);
                Assert.That(AssetDatabase.LoadAssetAtPath<NotificationSettings>(NotificationCompiler.Catalog).editorPermissionSortingOrder, Is.EqualTo(12345));
                Assert.That(NotificationCompiler.IsApplied(settings), Is.True);
            } finally { settings.data.editorPermissionSortingOrder = previous; NotificationCompiler.Apply(settings); }
        }
        [Test] public void ReorderDefinitionsDoesNotChangeInput() {
            var settings = NotificationProjectSettings.Find(); var item = ScriptableObject.CreateInstance<NotificationDefinition>(); item.guid = Guid.NewGuid().ToString("N"); item.key = "AnotherReminder";
            settings.data.definitions.Add(item);
            var one = new NotificationRule { type = item, hours = new() { 24 } }; var two = new NotificationRule { type = settings.data.definitions[0], hours = new() { 72 } }; settings.data.rules.AddRange(new[] { one, two });
            var before = NotificationCompiler.BuildInput(settings); File.WriteAllText("Library/notifications-canonical-before.txt", NotificationCompiler.Canonical(settings));
            settings.data.definitions.Reverse(); settings.data.rules.Reverse(); File.WriteAllText("Library/notifications-canonical-after.txt", NotificationCompiler.Canonical(settings));
            try { Assert.That(NotificationCompiler.BuildInput(settings), Is.EqualTo(before)); }
            finally { settings.data.definitions.Reverse(); settings.data.rules.Reverse(); settings.data.definitions.Remove(item); settings.data.rules.Remove(one); settings.data.rules.Remove(two); UnityEngine.Object.DestroyImmediate(item); }
        }
        [Test] public void CanonicalChangesForStringArrayElementAndReference() {
            var settings = NotificationProjectSettings.Find();
            var rule = new NotificationRule { type = settings.data.definitions[0], slotMinutes = new List<int> { 10, 20 } }; settings.data.rules.Add(rule);
            try {
                var before = NotificationCompiler.Hash(settings); var oldKey = settings.data.definitions[0].key; settings.data.definitions[0].key = oldKey + "Changed";
                Assert.That(NotificationCompiler.Hash(settings), Is.Not.EqualTo(before), "Changing a string must change the hash."); settings.data.definitions[0].key = oldKey;
                before = NotificationCompiler.Hash(settings); rule.slotMinutes[1] = 21;
                Assert.That(NotificationCompiler.Hash(settings), Is.Not.EqualTo(before), "Changing an array element must change the hash."); rule.slotMinutes[1] = 20;
                before = NotificationCompiler.Hash(settings); rule.type = null;
                Assert.That(NotificationCompiler.Hash(settings), Is.Not.EqualTo(before), "Changing an object reference must change the hash.");
            } finally { settings.data.rules.Remove(rule); }
        }
        [Test] public void StaleAuthoringIsDetectedAndRevertRestoresAppliedSnapshot() {
            var settings = NotificationProjectSettings.Find(); var key = settings.data.definitions[0].key; settings.data.definitions[0].key = "ChangedKey";
            Assert.That(NotificationCompiler.IsApplied(settings), Is.False); Assert.That(NotificationCompiler.Renames(settings).Single().To, Is.EqualTo("ChangedKey"));
            Assert.Throws<InvalidOperationException>(() => NotificationCompiler.Apply(settings)); NotificationCompiler.Revert(settings); Assert.That(settings.data.definitions[0].key, Is.EqualTo(key)); Assert.That(NotificationCompiler.IsApplied(settings), Is.True);
        }
        [Test] public void RenamePreviewUsesCompiledSymbolAndRejectsStaleCallers() {
            var settings = NotificationProjectSettings.Find(); var key = settings.data.definitions[0].key; var type = NotificationCompiler.OutputType(settings);
            var path = "Assets/NotificationsRenameProbe.cs"; var original = "using Alias = global::" + type.FullName + "; using static global::" + type.FullName + "; class NotificationsRenameProbe { object A = Alias." + key + "; object B = " + key + "; string C = nameof(Alias." + key + "); string Literal = \"" + key + "\"; }";
            original += "\r\n/// <see cref=\"" + type.FullName + "." + key + "\"/>\r\nclass DocumentedProbe {}\r\nnamespace Other { class Notifications { public static object " + key + "; } }\r\nclass OtherProbe { object Value = Other.Notifications." + key + "; }";
            File.WriteAllText(path, original); AssetDatabase.ImportAsset(path);
            var originals = new System.Collections.Generic.Dictionary<string, byte[]>();
            try {
                var plan = CodeRename.Preview(type, new[] { (key, "RenamedReminder") }); Assert.That(plan.Paths.Any(x => x.EndsWith("NotificationsRenameProbe.cs", StringComparison.Ordinal)), Is.True);
                foreach (var caller in plan.Paths) originals[caller] = File.ReadAllBytes(caller);
                CodeRename.Apply(plan);
                var changed = File.ReadAllText(path); Assert.That(changed.Contains("Alias.RenamedReminder"), Is.True); Assert.That(changed.Contains("nameof(Alias.RenamedReminder)"), Is.True); Assert.That(changed.Contains("string Literal = \"" + key + "\""), Is.True);
                Assert.That(changed.Contains("cref=\"" + type.FullName + ".RenamedReminder\""), Is.True);
                Assert.That(changed.Contains("Other.Notifications." + key), Is.True);
                File.WriteAllText(path, original + " // caller changed"); Assert.Throws<InvalidOperationException>(() => CodeRename.Apply(plan)); Assert.That(File.ReadAllText(path).Contains("RenamedReminder"), Is.False);
            } finally { foreach (var caller in originals) File.WriteAllBytes(caller.Key, caller.Value); AssetDatabase.DeleteAsset(path); }
        }
        [Test] public void NativeIconValidationBlocksUnreadableAndUndersizedTextures() {
            var native = NotificationSetup.Read(); var old = native.DrawableResources.FirstOrDefault(x => x.Id is NotificationPlatform.SmallIcon)?.Asset; UnityEngine.Object.DestroyImmediate(native);
            var path = "Assets/NotificationsBadIconProbe.png"; var texture = new Texture2D(16, 16); File.WriteAllBytes(path, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture); AssetDatabase.ImportAsset(path);
            try {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path); importer.isReadable = false; importer.SaveAndReimport(); NotificationSetup.Bind(AssetDatabase.LoadAssetAtPath<Texture2D>(path), false);
                var issues = NotificationSetup.Issues(true); Assert.That(issues.Any(x => x.Contains("Read/Write")), Is.True); Assert.That(issues.Any(x => x.Contains("at least 48")), Is.True);
            } finally { NotificationSetup.Bind(old, false); AssetDatabase.DeleteAsset(path); }
        }
        [Test] public void NativeSetupHasOneUndoAndDoesNotChangePushOwnership() {
            var original = File.ReadAllText(NotificationSetup.Path);
            try {
                Unity.Notifications.NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch = true;
                Unity.Notifications.NotificationSettings.AndroidSettings.RescheduleOnDeviceRestart = false;
                Unity.Notifications.NotificationSettings.AndroidSettings.ExactSchedulingOption = Unity.Notifications.AndroidExactSchedulingOption.ExactWhenAvailable;
                var before = File.ReadAllText(NotificationSetup.Path); var data = NotificationSetup.Read(); var push = data.m_iOSNotificationSettingsValues.Get("UnityAddRemoteNotificationCapability"); UnityEngine.Object.DestroyImmediate(data);
                Undo.IncrementCurrentGroup(); NotificationSetup.Apply(); Undo.IncrementCurrentGroup();
                var applied = File.ReadAllText(NotificationSetup.Path); var after = NotificationSetup.Read();
                Assert.That(after.m_iOSNotificationSettingsValues.Get("UnityAddRemoteNotificationCapability"), Is.EqualTo(push)); UnityEngine.Object.DestroyImmediate(after);
                Assert.That(NotificationSetup.Issues(false), Is.Empty); Assert.That(applied, Is.Not.EqualTo(before));
                Undo.PerformUndo(); Assert.That(File.ReadAllText(NotificationSetup.Path), Is.EqualTo(before));
                Assert.That(Unity.Notifications.NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch, Is.True);
                Assert.That(Unity.Notifications.NotificationSettings.AndroidSettings.RescheduleOnDeviceRestart, Is.False);
                Assert.That(Unity.Notifications.NotificationSettings.AndroidSettings.ExactSchedulingOption, Is.EqualTo(Unity.Notifications.AndroidExactSchedulingOption.ExactWhenAvailable));
                Undo.PerformRedo(); Assert.That(File.ReadAllText(NotificationSetup.Path), Is.EqualTo(applied)); Assert.That(NotificationSetup.Issues(false), Is.Empty);
                Assert.That(Unity.Notifications.NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch, Is.False); Assert.That(Unity.Notifications.NotificationSettings.AndroidSettings.RescheduleOnDeviceRestart, Is.True); Assert.That((int)Unity.Notifications.NotificationSettings.AndroidSettings.ExactSchedulingOption, Is.Zero);
            } finally {
                File.WriteAllText(NotificationSetup.Path, original);
                foreach (var manager in Resources.FindObjectsOfTypeAll<ScriptableObject>().Where(x => x.GetType().FullName is "Unity.Notifications.NotificationSettingsManager")) EditorJsonUtility.FromJsonOverwrite(original, manager);
            }
        }
        [TestCase(false, false)] [TestCase(true, false)] [TestCase(true, true)]
        public void OutputAssemblyReferencesAreValidatedBeforeAnyApplyWrites(bool referenced, bool guid) {
            var settings = NotificationProjectSettings.Find(); var previous = settings.outputAssembly;
            var folder = "Assets/NotificationsAssemblyProbe"; var assembly = "NotificationsAssemblyProbe";
            var input = File.ReadAllBytes(NotificationCompiler.Input); var catalog = File.ReadAllBytes(NotificationCompiler.Catalog); var snapshot = File.ReadAllBytes(NotificationCompiler.Snapshot); var output = File.ReadAllBytes(NotificationCompiler.OutputPath(settings));
            Directory.CreateDirectory(folder);
            var reference = guid ? "GUID:" + AssetDatabase.AssetPathToGUID(UnityEditor.Compilation.CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName("RiseOn.Notifications")) : "RiseOn.Notifications";
            File.WriteAllText(folder + "/Probe.asmdef", "{\"name\":\"" + assembly + "\",\"references\":[" + (referenced ? "\"" + reference + "\"" : "") + "]}");
            File.WriteAllText(folder + "/Marker.cs", "internal class NotificationsAssemblyProbeMarker {} "); AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            try {
                settings.outputAssembly = assembly;
                Assert.That(UnityEditor.Compilation.CompilationPipeline.GetAssemblies(UnityEditor.Compilation.AssembliesType.Player).Any(x => x.name == assembly), Is.True, "The probe must be a real Player assembly.");
                var issues = NotificationValidator.Issues(settings, false);
                if (referenced) Assert.That(issues, Is.Empty);
                else {
                    Assert.That(issues.Any(x => x.Contains("must directly reference RiseOn.Notifications") && x.Contains(folder + "/Probe.asmdef")), Is.True);
                    Assert.Throws<InvalidOperationException>(() => NotificationCompiler.Apply(settings));
                    Assert.That(File.ReadAllBytes(NotificationCompiler.OutputPath(settings)), Is.EqualTo(output));
                    Assert.That(File.ReadAllBytes(NotificationCompiler.Input), Is.EqualTo(input)); Assert.That(File.ReadAllBytes(NotificationCompiler.Catalog), Is.EqualTo(catalog)); Assert.That(File.ReadAllBytes(NotificationCompiler.Snapshot), Is.EqualTo(snapshot));
                    settings.outputAssembly = previous; Assert.That(File.ReadAllBytes(NotificationCompiler.OutputPath(settings)), Is.EqualTo(output));
                }
            } finally { settings.outputAssembly = previous; AssetDatabase.DeleteAsset(folder); }
        }
        [Test] public void PlayInspectionUsesSnapshotCapabilitiesContentPreferencesAndUnknownOpenStatus() {
            var settings = NotificationProjectSettings.Find(); var type = settings.data.definitions[0].Type; var missing = Guid.NewGuid().ToString("N");
            var content = new NotificationContent("Observed title", "Observed body", "vi-VN");
            var snapshot = new NotificationSnapshot(true, NotificationSource.Simulation, new NotificationPermissionResult(NotificationPermission.Allowed, "Authorized", false, true, false),
                new[] { new NotificationReminderSnapshot(new Desired { type = type.Id, at = 1000, hasOverride = true, content = content }) },
                new[] { new NotificationOccurrenceSnapshot(new Occurrence { type = type.Id, id = "observed-id", native = "-1", at = 1000, pending = true, requested = true, content = content }) },
                new[] { new NotificationOpenContext(missing, "unknown-open", "-2", NotificationSource.Simulation, 1000, NotificationOpenStatus.UnknownDefinition) },
                Array.Empty<NotificationRuleObservation>(), new[] { new NotificationResult(NotificationOutcome.Unchanged, "ObservedPending", source: "observed-id"), new NotificationResult(NotificationOutcome.Failed, "Persist Dispatched", new IOException("persist failed")) }, 2,
                new System.Collections.Generic.Dictionary<NotificationType, bool> { [type] = false });
            var rows = NotificationSettingsProvider.InspectionRows(settings, snapshot).ToArray();
            Assert.That(rows.Single(x => x.Label is "Channel allowed").Value, Is.EqualTo("False"));
            Assert.That(rows.Single(x => x.Label is "Alert / sound").Value, Is.EqualTo("True / False"));
            Assert.That(rows.Any(x => x.Label.Contains(settings.data.definitions[0].key) && x.Value is "Disabled"), Is.True);
            Assert.That(rows.Single(x => x.Label is "Reserved plan count").Value, Is.EqualTo("1"));
            Assert.That(rows.Single(x => x.Label is "Requested / last observed pending").Value, Is.EqualTo("1 / 1"));
            var text = string.Join("\r\n", rows.Select(x => x.Label + x.Value));
            foreach (var expected in new[] { "Observed title", "Observed body", "vi-VN", "UnknownDefinition", "unknown-open", missing, "Persist Dispatched", "persist failed", "Not observed / unsupported" }) Assert.That(text, Does.Contain(expected));
            Assert.That(snapshot.PendingOpens.Count, Is.EqualTo(1));
        }
        [Test] public void LedgerFileUsesReplaceAndRejectsCorruptStorage() {
            var folder = "Library/NotificationsLedgerTest"; Directory.CreateDirectory(folder); var path = folder + "/ledger.json"; if (File.Exists(path)) File.Delete(path);
            var store = new NotificationStore(path); store.Save(new()); var value = store.Load(); value.anchor = 1234; store.Save(value); Assert.That(store.Load().anchor, Is.EqualTo(1234));
            File.WriteAllText(path, "broken"); Assert.Throws<ArgumentException>(() => store.Load());
        }
        [Serializable] private sealed class TargetAuthoringProbe : INotificationTargetCondition {
            [SerializeField] internal int marker = 7;
            internal static int calls;
            public bool Evaluate(NotificationTargetContext target) { calls++; throw new InvalidOperationException("Authoring must not evaluate target conditions."); }
        }
        [Test] public void TargetConditionPersistsThroughApplyRevertAndRejectsMissingTypeWithoutEvaluation() {
            var settings = NotificationProjectSettings.Find(); var previous = settings.data; var rules = previous.rules.ToArray();
            const string missingPath = "Assets/NotificationsMissingTargetProbe.asset";
            TargetAuthoringProbe.calls = 0;
            var rule = new NotificationRule { type = previous.definitions[0], hours = new() { 24 }, targetCondition = new TargetAuthoringProbe() };
            previous.rules.Add(rule);
            try {
                Assert.That(NotificationValidator.Issues(settings, false), Is.Empty);
                NotificationCompiler.Apply(settings);
                var input = File.ReadAllText(NotificationCompiler.Input);
                var catalog = AssetDatabase.LoadAssetAtPath<NotificationSettings>(NotificationCompiler.Catalog);
                Assert.That(((TargetAuthoringProbe)catalog.rules.Single(x => x.id == rule.id).targetCondition).marker, Is.EqualTo(7));
                ((TargetAuthoringProbe)rule.targetCondition).marker = 9;
                Assert.That(NotificationCompiler.BuildInput(settings), Is.Not.EqualTo(input));
                NotificationCompiler.Revert(settings);
                Assert.That(((TargetAuthoringProbe)settings.data.rules.Single(x => x.id == rule.id).targetCondition).marker, Is.EqualTo(7));
                Assert.That(NotificationCompiler.IsApplied(settings), Is.True);
                var copy = UnityEngine.Object.Instantiate(settings.data); AssetDatabase.CreateAsset(copy, missingPath); AssetDatabase.SaveAssets();
                var yaml = File.ReadAllText(missingPath); Assert.That(yaml, Does.Contain("TargetAuthoringProbe"));
                File.WriteAllText(missingPath, yaml.Replace("TargetAuthoringProbe", "MissingTargetProbe"));
                AssetDatabase.ImportAsset(missingPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                settings.data = AssetDatabase.LoadAssetAtPath<NotificationSettings>(missingPath);
                Assert.That(SerializationUtility.HasManagedReferencesWithMissingTypes(settings.data), Is.True);
                Assert.That(NotificationValidator.Issues(settings, false).Any(x => x.Contains("missing managed-reference condition type")), Is.True);
                Assert.Throws<InvalidOperationException>(() => NotificationCompiler.Apply(settings));
                Assert.That(TargetAuthoringProbe.calls, Is.Zero);
            } finally {
                settings.data = previous; previous.rules.Clear(); previous.rules.AddRange(rules); NotificationCompiler.Apply(settings); AssetDatabase.DeleteAsset(missingPath);
            }
        }
        [Test] public void ValidatorAllowsNullRootAndRejectsMissingStandardNodeChildren() {
            var settings = NotificationProjectSettings.Find(); var rule = new NotificationRule { type = settings.data.definitions[0], hours = new() { 24 } }; settings.data.rules.Add(rule);
            try { Assert.That(NotificationValidator.Issues(settings, false), Is.Empty); rule.condition = new RiseOn.Propositions.PropositionNot(); Assert.That(NotificationValidator.Issues(settings, false).Any(x => x.Contains("missing operand")), Is.True); }
            finally { settings.data.rules.Remove(rule); }
        }
    }
}