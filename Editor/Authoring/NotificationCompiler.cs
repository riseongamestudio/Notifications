using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RiseOn.Utils.Editor;
using RiseOn.Notifications.Generation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;
using UnityEngine;
namespace RiseOn.Notifications.Editor {
    internal static class NotificationCompiler {
        internal const string Input = "Assets/RiseOn/Notifications/Generated/Notifications.RiseOnNotificationsGenerator.additionalfile";
        internal const string Catalog = "Assets/RiseOn/Notifications/Resources/RiseOnNotificationCatalog.asset";
        internal const string Snapshot = "UserSettings/RiseOnNotificationsSnapshot.json";
        internal const string Refactored = "UserSettings/RiseOnNotificationsRefactored.txt";
        [Serializable] private sealed class Saved { public string project, data; public SavedDefinition[] definitions; }
        [Serializable] private sealed class SavedDefinition { public string guid, json; }
        internal static string Hash(NotificationProjectSettings settings) {
            using var sha = SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Canonical(settings)))).Replace("-", "").ToLowerInvariant();
        }
        internal static string Canonical(NotificationProjectSettings settings) {
            var visited = new HashSet<string>();
            var text = new StringBuilder(settings.outputNamespace + "|" + settings.outputAssembly + "|" + settings.data.autoRequestPermissionOnAppOpen + "|" + settings.data.minimumSessionDuration.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + settings.data.editorPermissionSortingOrder + "|" + settings.data.channelName + "|" + settings.data.channelDescription);
            // Serialized properties preserve object GUIDs rather than session-dependent instance IDs.
            foreach (var definition in settings.data.definitions.Where(x => x != null).OrderBy(x => x.guid, StringComparer.Ordinal)) Append(new SerializedObject(definition), text, visited);
            var serialized = new SerializedObject(settings.data); var rules = serialized.FindProperty("rules");
            foreach (var i in Enumerable.Range(0, rules.arraySize).OrderBy(i => rules.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue, StringComparer.Ordinal)) AppendProperty(rules.GetArrayElementAtIndex(i), text, visited);
            return text.ToString();
            static void Append(SerializedObject value, StringBuilder text, HashSet<string> visited) { var it = value.GetIterator(); if (it.Next(true)) do { if (it.name is not "m_Script") AppendProperty(it, text, visited); } while (it.Next(false)); }
            static void AppendProperty(SerializedProperty property, StringBuilder text, HashSet<string> visited) {
                text.Append('|').Append(property.name.StartsWith("data[", StringComparison.Ordinal) ? "item" : property.name).Append(':').Append(property.type);
                if (property.propertyType is SerializedPropertyType.ObjectReference) { var reference = property.objectReferenceValue; if (reference != null) { AssetDatabase.TryGetGUIDAndLocalFileIdentifier(reference, out var guid, out long id); text.Append(guid).Append(':').Append(id); } }
                else if (property.propertyType is SerializedPropertyType.ManagedReference) text.Append(property.managedReferenceFullTypename);
                else if (!property.hasChildren) text.Append(property.propertyType switch { SerializedPropertyType.String => property.stringValue, SerializedPropertyType.Boolean => property.boolValue.ToString(), SerializedPropertyType.Integer or SerializedPropertyType.Enum => property.longValue.ToString(), SerializedPropertyType.Float => property.doubleValue.ToString("R", System.Globalization.CultureInfo.InvariantCulture), _ => property.propertyType.ToString() });
                if (!property.hasChildren) return;
                string referenceId = null;
                if (property.propertyType is SerializedPropertyType.ManagedReference) {
                    referenceId = property.serializedObject.targetObject.GetInstanceID() + ":" + property.managedReferenceId;
                    if (!visited.Add(referenceId)) { text.Append("|cycle"); return; }
                }
                var child = property.Copy();
                if (child.Next(true)) while (child.depth > property.depth) { AppendProperty(child, text, visited); if (!child.Next(false)) break; }
                if (referenceId != null) visited.Remove(referenceId);
            }
        }
        internal static string OutputPath(NotificationProjectSettings settings) {
            if (settings.outputAssembly is "Assembly-CSharp") return "Assets/RiseOn/Notifications/Generated/Notifications.g.cs";
            var asmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(settings.outputAssembly);
            if (string.IsNullOrEmpty(asmdef) || !asmdef.StartsWith("Assets/", StringComparison.Ordinal)) throw new InvalidOperationException("Choose a game assembly defined under Assets.");
            return "Assets/RiseOn/Notifications/Generated/Notifications.g.cs";
        }
        internal static string BuildCode(NotificationProjectSettings settings) { return NotificationCode.Build(settings.outputNamespace, Hash(settings), settings.data.definitions.Select(x => (x.guid, x.key))); }
        internal static string BuildInput(NotificationProjectSettings settings) {
            return "V|1\nH|" + Hash(settings) + "\nA|" + settings.outputAssembly + "\nN|" + settings.outputNamespace + "\nO|" + OutputPath(settings) + "\n" + string.Join("\n", settings.data.definitions.OrderBy(x => x.guid, StringComparer.Ordinal).Select(x => "T|" + x.guid + "|" + x.key));
        }
        internal static bool IsApplied(NotificationProjectSettings settings) { return settings != null && File.Exists(Input) && File.ReadAllText(Input).Replace("\r\n", "\n") == BuildInput(settings) && File.Exists(OutputPath(settings)) && File.ReadAllText(OutputPath(settings)).Replace("\r\n", "\n") == BuildCode(settings) && AssetDatabase.LoadAssetAtPath<NotificationSettings>(Catalog)?.hash == Hash(settings); }
        internal static Type OutputType(NotificationProjectSettings settings) {
            return AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(x => x.GetName().Name == settings.outputAssembly)?.GetType(settings.outputNamespace + ".Notifications") ?? throw new InvalidOperationException("The last applied Notifications type is not compiled/resolvable. Restore that type before previewing usages or renames.");
        }
        internal static List<(string From, string To)> Renames(NotificationProjectSettings settings) {
            var old = Previous(); return settings.data.definitions.Where(x => old.TryGetValue(x.guid, out var key) && key != x.key).Select(x => (old[x.guid], x.key)).ToList();
        }
        private static Dictionary<string, string> Previous() { return !File.Exists(Input) ? new() : File.ReadAllLines(Input).Select(x => x.Split('|')).Where(x => x.Length is 3 && x[0] is "T").ToDictionary(x => x[1], x => x[2]); }
        internal static string[] Usages(NotificationProjectSettings settings, NotificationDefinition definition) {
            var found = new List<string>();
            foreach (var rule in settings.data.rules.Where(x => x.type == definition)) found.Add("Rule " + rule.id);
            var old = Previous();
            if (old.TryGetValue(definition.guid, out var key)) {
                var plan = CodeRename.Preview(OutputType(settings), new[] { (key, "__DeletedNotification" + definition.guid) }); found.AddRange(plan.Paths);
            }
            foreach (var path in AssetFindUtils.Paths("t:Object").Where(x => x.StartsWith("Assets/", StringComparison.Ordinal) && !x.EndsWith(".cs", StringComparison.Ordinal) && x != NotificationProjectSettings.Path && x != Catalog && !x.StartsWith(NotificationProjectSettings.Folder + "/Editor/Definitions/", StringComparison.Ordinal))) {
                if (AssetDatabase.GetDependencies(path, false).Contains(AssetDatabase.GetAssetPath(definition))) found.Add(path);
            }
            return found.Distinct().ToArray();
        }
        internal static void Apply(NotificationProjectSettings settings) {
            var issues = NotificationValidator.Issues(settings, false); if (issues.Length > 0) throw new InvalidOperationException(string.Join("\n", issues));
            if (IsApplied(settings)) return;
            if (Renames(settings).Count > 0 && (!File.Exists(Refactored) || File.ReadAllText(Refactored) != Hash(settings))) throw new InvalidOperationException("Preview renames, then Refactor before Apply.");
            var old = Previous(); var current = new HashSet<string>(settings.data.definitions.Select(x => x.guid));
            foreach (var deleted in old.Where(x => !current.Contains(x.Key))) {
                var plan = CodeRename.Preview(OutputType(settings), new[] { (deleted.Value, "__DeletedNotification" + deleted.Key) });
                if (plan.Paths.Count > 0) throw new InvalidOperationException("Deleted type still has callers: " + string.Join(", ", plan.Paths));
                if (settings.data.rules.Any(x => x.type != null && x.type.guid == deleted.Key)) throw new InvalidOperationException("Deleted type still has rule bindings.");
            }
            string previousOutput = null;
            if (File.Exists(Input)) {
                var rows = File.ReadAllLines(Input).Select(x => x.Split('|')).ToArray();
                previousOutput = Value(rows, "O");
                if (previousOutput != null && previousOutput != OutputPath(settings)) {
                    var expected = NotificationCode.Build(Value(rows, "N"), Value(rows, "H"), rows.Where(x => x.Length is 3 && x[0] is "T").Select(x => (x[1], x[2])));
                    if (!previousOutput.StartsWith("Assets/", StringComparison.Ordinal) || !previousOutput.EndsWith(".cs", StringComparison.Ordinal) || !File.Exists(previousOutput) || File.ReadAllText(previousOutput).Replace("\r\n", "\n") != expected) throw new InvalidOperationException("Restore the last applied generated output before moving its assembly: " + previousOutput);
                }
            }
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Catalog)); AssetDatabase.Refresh();
            var catalog = AssetDatabase.LoadAssetAtPath<NotificationSettings>(Catalog);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<NotificationSettings>(); AssetDatabase.CreateAsset(catalog, Catalog); }
            Undo.RecordObject(catalog, "Apply Notifications catalog"); var boot = JsonUtility.FromJson<RiseOn.Bootstrapper.BootStepSettings>(JsonUtility.ToJson(catalog.boot));
            EditorUtility.CopySerialized(settings.data, catalog); catalog.boot = boot;
            var existing = AssetDatabase.LoadAllAssetsAtPath(Catalog).OfType<NotificationDefinition>().ToDictionary(x => x.guid);
            catalog.definitions = settings.data.definitions.OrderBy(x => x.guid, StringComparer.Ordinal).Select(source => {
                if (!existing.TryGetValue(source.guid, out var target)) { target = ScriptableObject.CreateInstance<NotificationDefinition>(); AssetDatabase.AddObjectToAsset(target, catalog); }
                if (EditorJsonUtility.ToJson(target) != EditorJsonUtility.ToJson(source)) { Undo.RecordObject(target, "Apply notification definition"); EditorUtility.CopySerialized(source, target); target.name = source.key; EditorUtility.SetDirty(target); }
                return target;
            }).ToList();
            foreach (var rule in catalog.rules) rule.type = catalog.definitions.Single(x => x.guid == rule.type.guid);
            foreach (var removed in existing.Values.Where(x => !current.Contains(x.guid))) Undo.DestroyObjectImmediate(removed);
            catalog.hash = Hash(settings); EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssetIfDirty(catalog);
            var output = OutputPath(settings); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output));
            const string assemblyReference = "Assets/RiseOn/Notifications/Generated/Notifications.asmref";
            if (settings.outputAssembly is "Assembly-CSharp") {
                if (File.Exists(assemblyReference) && !AssetDatabase.DeleteAsset(assemblyReference)) throw new IOException("Could not remove Notifications assembly reference.");
            } else {
                var asmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(settings.outputAssembly);
                var reference = "{\"reference\":\"GUID:" + AssetDatabase.AssetPathToGUID(asmdef) + "\"}";
                if (!File.Exists(assemblyReference) || File.ReadAllText(assemblyReference) != reference) File.WriteAllText(assemblyReference, reference, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(assemblyReference);
            }
            var code = BuildCode(settings).Replace("\n", "\r\n"); if (!File.Exists(output) || File.ReadAllText(output) != code) File.WriteAllText(output, code, new UTF8Encoding(true));
            if (previousOutput != null && previousOutput != output && !AssetDatabase.DeleteAsset(previousOutput)) throw new IOException("Could not remove the previous Notifications generated output: " + previousOutput);
            var input = BuildInput(settings); if (!File.Exists(Input) || File.ReadAllText(Input) != input) File.WriteAllText(Input, input, new UTF8Encoding(false));
            var snapshot = new Saved { project = EditorJsonUtility.ToJson(settings), data = EditorJsonUtility.ToJson(settings.data), definitions = settings.data.definitions.Select(x => new SavedDefinition { guid = x.guid, json = EditorJsonUtility.ToJson(x) }).ToArray() };
            Directory.CreateDirectory("UserSettings"); File.WriteAllText(Snapshot, JsonUtility.ToJson(snapshot));
            if (File.Exists(Refactored)) File.Delete(Refactored);
            AssetDatabase.ImportAsset(output); AssetDatabase.ImportAsset(Input); CompilationPipeline.RequestScriptCompilation();
            static string Value(string[][] rows, string key) { return rows.SingleOrDefault(x => x.Length is 2 && x[0] == key)?[1]; }
        }
        internal static void Revert(NotificationProjectSettings settings) {
            if (!File.Exists(Snapshot)) throw new InvalidOperationException("No matching local Apply snapshot.");
            var saved = JsonUtility.FromJson<Saved>(File.ReadAllText(Snapshot));
            Undo.RecordObjects(new UnityEngine.Object[] { settings, settings.data }.Concat(settings.data.definitions.Cast<UnityEngine.Object>()).ToArray(), "Revert Notifications authoring");
            EditorJsonUtility.FromJsonOverwrite(saved.project, settings); EditorJsonUtility.FromJsonOverwrite(saved.data, settings.data);
            foreach (var item in saved.definitions) {
                var definition = AssetDatabase.LoadAssetAtPath<NotificationDefinition>(AssetDatabase.GUIDToAssetPath(item.guid)) ?? throw new InvalidOperationException("Restore missing definition asset/meta: " + item.guid);
                EditorJsonUtility.FromJsonOverwrite(item.json, definition); EditorUtility.SetDirty(definition); DeferredSave.Request(definition);
            }
            EditorUtility.SetDirty(settings); EditorUtility.SetDirty(settings.data); DeferredSave.Request(settings); DeferredSave.Request(settings.data);
        }
    }
}