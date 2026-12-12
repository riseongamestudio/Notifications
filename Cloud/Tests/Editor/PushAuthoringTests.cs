using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Notifications.Cloud.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Notifications.Cloud.Tests {
    public sealed class PushAuthoringTests {
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task ApplyRenameRefactorsCallersAndPreservesDecisionsAcrossRestart(bool explicitConsent, bool enabled) {
            var settings = ScriptableObject.CreateInstance<PushSettings>();
            settings.gameSlug = "review";
            settings.types[0].requiresConsent = explicitConsent;
            settings.types[0].copyVersion = "v1";
            var draft = UnityEngine.Object.Instantiate(settings);
            var state = Path.Combine(Path.GetTempPath(), "push-authoring-" + Guid.NewGuid().ToString("N") + ".json");
            using var scripts = new ScriptFixture();
            var caller = scripts.folder + "/PushAuthoringCaller.cs";
            var otherCaller = scripts.folder + "/PushAuthoringOther.cs";
            try {
                if (!AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name is "Assembly-CSharp" && assembly.GetType("PushTypes")?.GetField("Event") != null))
                    Assert.Fail("Apply the default Cloud type keys before running the caller integration fixture.");
                PushKeys.Write(PushKeys.Source(settings));
                File.WriteAllText(caller, "using Alias = global::PushTypes; using static global::PushTypes; class PushAuthoringCaller { object A = Alias.Event; object B = Event; string C = nameof(Alias.Event); string Literal = \"Event\"; }");
                File.WriteAllText(otherCaller, "class PushAuthoringOther { object Value = PushTypes.Event; }");
                long time;
                using (var first = Session(settings, state)) {
                    first.Start();
                    first.SetEnabled(settings.types[0], enabled, explicitConsent ? "v1" : null);
                    await first.QueueSync();
                    time = first.State.Find(settings.types[0]).changedAt;
                }
                draft.types[0].id = "game-event";
                Assert.Throws<InvalidOperationException>(() => PushKeys.Apply(settings, draft));
                var preview = PushKeys.Preview(settings, draft);
                Assert.That(preview.Paths.Any(path => path.EndsWith("PushAuthoringCaller.cs", StringComparison.Ordinal)), Is.True);
                Assert.That(preview.References, Is.GreaterThanOrEqualTo(4));
                foreach (var path in preview.Paths) scripts.Preserve(path);
                PushKeys.Apply(settings, draft, preview);
                var source = File.ReadAllText(caller);
                Assert.That(source, Does.Contain("Alias.GameEvent").And.Contain("object B = GameEvent").And.Contain("nameof(Alias.GameEvent)").And.Contain("\"Event\""));
                Assert.That(PushKeys.Matches(PushKeys.Source(settings)), Is.True);
                Assert.That(settings.types[0].guid, Is.EqualTo(draft.types[0].guid));
                // Asset Undo must not silently regenerate old keys over refactored callers.
                settings.types[0].id = "event";
                Assert.Throws<InvalidOperationException>(() => PushKeys.Apply(settings, settings));
                Assert.That(File.ReadAllText(caller), Does.Contain("Alias.GameEvent"));
                settings.types[0].id = "game-event";
                using var second = Session(settings, state);
                second.Start();
                await second.QueueSync();
                Assert.That(second.State.Enabled(settings.types[0]), Is.EqualTo(enabled));
                Assert.That(second.State.Find(settings.types[0]).changedAt, Is.EqualTo(time));
                Assert.That(second.State.Find(settings.types[0]).version, Is.EqualTo(explicitConsent ? "v1" : ""));
                if (explicitConsent) Assert.That(second.State.ConsentChoice(settings.types[0]), Is.EqualTo(enabled));
                Assert.That(second.State.topics.Contains("ro.review.qa.event"), Is.EqualTo(explicitConsent && enabled));
            } finally {
                File.Delete(state);
                File.Delete(state + ".tmp");
                UnityEngine.Object.DestroyImmediate(draft);
                UnityEngine.Object.DestroyImmediate(settings);
            }

            static PushSession Session(PushSettings settings, string state) { return new(settings, new PushInstallation(state), (_, _) => { },
                () => new NotificationPermissionResult(NotificationPermission.Allowed, "test"), null, false, "1.2.3"); }
        }

        [Test]
        public void ApplyRejectsStalePreviewAndDeletionWithCallers() {
            var settings = ScriptableObject.CreateInstance<PushSettings>();
            settings.gameSlug = "review";
            var draft = UnityEngine.Object.Instantiate(settings);
            using var scripts = new ScriptFixture();
            var caller = scripts.folder + "/PushAuthoringStale.cs";
            try {
                if (!AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name is "Assembly-CSharp" && assembly.GetType("PushTypes")?.GetField("Event") != null))
                    Assert.Fail("Apply the default Cloud type keys before running the caller integration fixture.");
                PushKeys.Write(PushKeys.Source(settings));
                File.WriteAllText(caller, "class PushAuthoringStale { object Value = PushTypes.Event; }");
                draft.types[0].id = "game-event";
                var preview = PushKeys.Preview(settings, draft);
                File.AppendAllText(caller, " // changed after preview");
                Assert.Throws<InvalidOperationException>(() => PushKeys.Apply(settings, draft, preview));
                Assert.That(settings.types[0].id, Is.EqualTo("event"));
                Assert.That(File.ReadAllText(caller), Does.Contain("PushTypes.Event"));
                preview = PushKeys.Preview(settings, draft);
                draft.defaultLocale = "vi";
                Assert.Throws<InvalidOperationException>(() => PushKeys.Apply(settings, draft, preview));
                draft.types.Clear();
                draft.types.Add(new PushType { id = "replacement", displayName = "Replacement", channelId = "replacement", topicSuffix = "replacement" });
                Assert.Throws<InvalidOperationException>(() => PushKeys.Apply(settings, draft));
                Assert.That(File.ReadAllText(caller), Does.Contain("PushTypes.Event"));
                AssetDatabase.DeleteAsset(caller);
                if (PushKeys.Usages(settings, settings.types[0]).Count > 0) {
                    Assert.Throws<InvalidOperationException>(() => PushKeys.Apply(settings, draft));
                } else {
                    PushKeys.Apply(settings, draft);
                    Assert.That(settings.types[0].id, Is.EqualTo("replacement"));
                }
            } finally {
                UnityEngine.Object.DestroyImmediate(draft);
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [TestCase("comment")]
        [TestCase("initializer")]
        [TestCase("gate")]
        public void ApplyRejectsAnyChangedGeneratedContractBeforeWriting(string mutation) {
            var settings = ScriptableObject.CreateInstance<PushSettings>();
            settings.gameSlug = "review";
            using var scripts = new ScriptFixture();
            try {
                var source = PushKeys.Source(settings);
                var changed = mutation switch {
                    "comment" => source.Replace("    public static readonly", "    // public static readonly"),
                    "initializer" => source.Replace("new(\"event\")", "new(\"another\")"),
                    "gate" => source.Replace("#if ODIN_INSPECTOR", "#if NEVER_DEFINED"),
                    _ => throw new ArgumentOutOfRangeException(nameof(mutation))
                };
                PushKeys.Write(changed);
                Assert.Throws<InvalidOperationException>(() => PushKeys.Apply(settings, settings));
                Assert.That(PushKeys.Matches(changed), Is.True);
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OutputFailureRollsBackEveryRefactoredCallerAndSettings(bool locked) {
            var settings = ScriptableObject.CreateInstance<PushSettings>();
            settings.gameSlug = "review";
            var draft = UnityEngine.Object.Instantiate(settings);
            using var scripts = new ScriptFixture();
            var caller = scripts.folder + "/PushAuthoringRollback.cs";
            try {
                PushKeys.Write(PushKeys.Source(settings));
                var before = File.ReadAllBytes(PushKeys.Path);
                var source = "class PushAuthoringRollback { object Value = PushTypes.Event; }";
                File.WriteAllText(caller, source);
                draft.types[0].id = "game-event";
                var preview = PushKeys.Preview(settings, draft);
                foreach (var path in preview.Paths) scripts.Preserve(path);
                // Reads remain possible, but atomic replacement must fail after refactoring.
                var attributes = File.GetAttributes(PushKeys.Path);
                using var handle = locked ? File.Open(PushKeys.Path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
                if (!locked) File.SetAttributes(PushKeys.Path, attributes | FileAttributes.ReadOnly);
                try {
                    var error = Assert.Catch<Exception>(() => PushKeys.Apply(settings, draft, preview));
                    Assert.That(error, Is.InstanceOf<IOException>().Or.InstanceOf<UnauthorizedAccessException>());
                }
                finally { if (!locked) File.SetAttributes(PushKeys.Path, attributes); }
                Assert.That(File.ReadAllText(caller), Is.EqualTo(source));
                Assert.That(File.ReadAllBytes(PushKeys.Path), Is.EqualTo(before));
                Assert.That(settings.types[0].id, Is.EqualTo("event"));
                Assert.That(Directory.GetFiles("Library", "PushRename-*.json"), Is.Empty);
                Assert.That(Directory.GetFiles(Path.GetDirectoryName(PushKeys.Path), "PushTypes.cs.*.tmp"), Is.Empty);
            } finally {
                UnityEngine.Object.DestroyImmediate(draft);
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ScriptFixtureRestoresSourceMetadataAndGraphAfterAnException(bool existingOutput) {
            using var outer = new ScriptFixture();
            if (!existingOutput) AssetDatabase.DeleteAsset(PushKeys.Path);
            var source = File.Exists(PushKeys.Path) ? File.ReadAllBytes(PushKeys.Path) : null;
            var meta = File.Exists(PushKeys.Path + ".meta") ? File.ReadAllBytes(PushKeys.Path + ".meta") : null;
            string folder = null;
            Assert.Throws<InvalidOperationException>(() => {
                using var inner = new ScriptFixture();
                folder = inner.folder;
                File.WriteAllText(folder + "/ScopedProbe.cs", "class ScopedProbe {}");
                File.WriteAllText(PushKeys.Path, "class TemporaryPushKeys {}");
                AssetDatabase.Refresh();
                throw new InvalidOperationException("Simulated assertion failure");
            });
            Assert.That(Directory.Exists(folder), Is.False);
            Assert.That(File.Exists(PushKeys.Path), Is.EqualTo(source != null));
            if (source != null) Assert.That(File.ReadAllBytes(PushKeys.Path), Is.EqualTo(source));
            Assert.That(File.Exists(PushKeys.Path + ".meta"), Is.EqualTo(meta != null));
            if (meta != null) Assert.That(File.ReadAllBytes(PushKeys.Path + ".meta"), Is.EqualTo(meta));
            Assert.That(UnityEditor.Compilation.CompilationPipeline.GetAssemblies().SelectMany(assembly => assembly.sourceFiles)
                .Any(path => path.Replace('\\', '/').Contains(folder)), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OutputBoundaryFailureRestoresCommittedCallerAndPartialOutput(bool afterWrite) {
            var settings = ScriptableObject.CreateInstance<PushSettings>();
            settings.gameSlug = "review";
            var draft = UnityEngine.Object.Instantiate(settings);
            using var scripts = new ScriptFixture();
            var caller = scripts.folder + "/PushBoundaryCaller.cs";
            try {
                PushKeys.Write(PushKeys.Source(settings));
                var before = File.ReadAllBytes(PushKeys.Path);
                var source = "class PushBoundaryCaller { object Value = PushTypes.Event; }";
                File.WriteAllText(caller, source);
                draft.types[0].id = "game-event";
                var preview = PushKeys.Preview(settings, draft);
                var beforeCallers = preview.Paths.ToDictionary(path => path, File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
                foreach (var path in beforeCallers.Keys) scripts.Preserve(path);
                var reached = false;
                Assert.Throws<IOException>(() => PushKeys.Apply(settings, draft, preview, output => {
                    reached = true;
                    Assert.That(File.ReadAllText(caller), Does.Contain("PushTypes.GameEvent"));
                    if (afterWrite) PushKeys.Write(output);
                    throw new IOException("Injected output boundary failure");
                }));
                Assert.That(reached, Is.True, "The fault must occur after CodeRename has committed its files.");
                Assert.That(File.ReadAllText(caller), Is.EqualTo(source));
                foreach (var entry in beforeCallers) Assert.That(File.ReadAllBytes(entry.Key), Is.EqualTo(entry.Value), entry.Key);
                Assert.That(File.ReadAllBytes(PushKeys.Path), Is.EqualTo(before));
                Assert.That(settings.types[0].id, Is.EqualTo("event"));
                Assert.That(Directory.GetFiles("Library", "PushRename-*.json"), Is.Empty);
            } finally {
                UnityEngine.Object.DestroyImmediate(draft);
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        // No intermediate script graph may escape a test, including a failed assertion.
        private sealed class ScriptFixture : IDisposable {
            internal readonly string folder = "Assets/PushAuthoring-" + Guid.NewGuid().ToString("N");
            private readonly Dictionary<string, byte[]> originals = new(StringComparer.OrdinalIgnoreCase);

            internal ScriptFixture() {
                Preserve(PushKeys.Path);
                Preserve(PushKeys.Path + ".meta");
                AssetDatabase.DisallowAutoRefresh();
                AssetDatabase.StartAssetEditing();
                Directory.CreateDirectory(folder);
            }

            internal void Preserve(string path) {
                if (!originals.ContainsKey(path)) originals.Add(path, File.Exists(path) ? File.ReadAllBytes(path) : null);
            }

            public void Dispose() {
                try {
                    foreach (var entry in originals) {
                        if (entry.Value == null) AssetDatabase.DeleteAsset(entry.Key);
                        else File.WriteAllBytes(entry.Key, entry.Value);
                    }
                    AssetDatabase.DeleteAsset(folder);
                } finally {
                    AssetDatabase.StopAssetEditing();
                    AssetDatabase.AllowAutoRefresh();
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                }
            }
        }

        [Test]
        public void TypesRequireDistinctPersistentIdentities() {
            var settings = ScriptableObject.CreateInstance<PushSettings>();
            try {
                var copy = JsonUtility.FromJson<PushType>(JsonUtility.ToJson(settings.types[0]));
                copy.id = "another";
                copy.channelId = "another";
                copy.topicSuffix = "another";
                settings.types.Add(copy);
                Assert.Throws<InvalidOperationException>(settings.ValidateTypes);
                copy.guid = "ABCDEF0123456789ABCDEF0123456789";
                Assert.Throws<InvalidOperationException>(settings.ValidateTypes);
                copy.guid = Guid.NewGuid().ToString("N");
                Assert.DoesNotThrow(settings.ValidateTypes);
                copy.guid = "invalid";
                Assert.Throws<InvalidOperationException>(settings.ValidateTypes);
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
    }
}