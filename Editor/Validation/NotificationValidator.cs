using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEngine;
namespace RiseOn.Notifications.Editor {
    internal sealed class NotificationValidator : IPreprocessBuildWithReport {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report) {
            if (report.summary.platform is not (BuildTarget.Android or BuildTarget.iOS)) throw new BuildFailedException("Notifications supports Android and iOS Players only.");
            if (EditorUserBuildSettings.activeBuildTarget != report.summary.platform) throw new BuildFailedException("Switch the Editor active build target to " + report.summary.platform + " before building Notifications. Unity Mobile Notifications compiles its native export processor only for the active platform; batchmode must use -buildTarget " + report.summary.platform + ".");
            Validate(true);
        }
        internal static void Validate(bool native) {
            var settings = NotificationProjectSettings.Find(); var issues = Issues(settings, native);
            if (issues.Length > 0) throw new BuildFailedException(string.Join("\n", issues));
            if (!NotificationCompiler.IsApplied(settings)) throw new BuildFailedException("Notifications authoring/generated catalog is stale. Open Project Settings > RiseOn > Notifications and Apply.");
            var type = NotificationCompiler.OutputType(settings);
            var hash = (string)type.GetField("CatalogHash", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetRawConstantValue();
            if (hash != NotificationCompiler.Hash(settings)) throw new BuildFailedException("Notifications generated type is not compiled. Wait for compilation after Apply.");
        }
        internal static string[] Issues(NotificationProjectSettings settings, bool native) {
            var issues = new List<string>();
            if (settings == null || settings.data == null) return new[] { "Create Notifications settings in this page." };
            if (!Identifier(settings.outputNamespace, true)) issues.Add("Output namespace must be a valid C# namespace.");
            var assemblies = CompilationPipeline.GetAssemblies(AssembliesType.Player);
            var output = assemblies.SingleOrDefault(x => x.name == settings.outputAssembly);
            var asmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(settings.outputAssembly);
            if (settings.outputAssembly.StartsWith("RiseOn.", StringComparison.Ordinal) || output == null) issues.Add("Choose an existing game Player assembly for generated Notifications.");
            else {
                if (settings.outputAssembly is not "Assembly-CSharp" && (string.IsNullOrEmpty(asmdef) || !asmdef.Replace('\\', '/').StartsWith("Assets/", StringComparison.Ordinal))) issues.Add("Choose a game assembly defined under Assets: " + asmdef);
                // Unity resolves both name and GUID asmdef references in this graph.
                if (!output.assemblyReferences.Any(x => x.name is "RiseOn.Notifications")) issues.Add("Generated output assembly " + settings.outputAssembly + " (" + (string.IsNullOrEmpty(asmdef) ? "predefined assembly" : asmdef) + ") must directly reference RiseOn.Notifications. Add that reference in the assembly definition Inspector before Apply.");
            }
            var catalogs = AssetFindUtils.Paths("t:NotificationSettings").Where(x => x.Replace('\\', '/').Contains("/Resources/") && System.IO.Path.GetFileNameWithoutExtension(x) is NotificationSettings.ResourceName).ToArray();
            if (catalogs.Length > 1) issues.Add("Keep one runtime Notifications catalog: " + string.Join(", ", catalogs));
            if (!File.Exists(NotificationCompiler.Input) && AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == settings.outputAssembly)?.GetType(settings.outputNamespace + ".Notifications") != null) issues.Add("The selected output type already exists. Choose a different game namespace before Apply.");
            var definitions = settings.data.definitions;
            if (definitions.Any(x => x == null)) issues.Add("Notifications contains a missing definition asset.");
            if (definitions.Where(x => x != null).Select(x => x.key).Distinct().Count() != definitions.Count) issues.Add("Notification keys must be unique.");
            if (definitions.Where(x => x != null).Select(x => x.guid).Distinct().Count() != definitions.Count) issues.Add("Notification GUIDs must be unique.");
            foreach (var definition in definitions.Where(x => x != null)) {
                if (!Identifier(definition.key, false) || definition.key is "Notifications" or "CatalogHash") issues.Add("Invalid notification key: " + definition.key);
                if (!Guid.TryParseExact(definition.guid, "N", out _) || AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(definition)) != definition.guid) issues.Add("Definition identity does not match its .meta GUID: " + AssetDatabase.GetAssetPath(definition));
                if (definition.content == null) issues.Add(definition.key + ": content source is missing.");
                if (definition.content is NotificationContentLiteral literal) {
                    if (literal.variants.Count is 0) issues.Add(definition.key + ": add at least one content variant.");
                    foreach (var content in literal.variants) { try { if (content == null) throw new InvalidOperationException("Variant is missing."); content.Validate(); } catch (Exception error) { issues.Add(definition.key + ": " + error.Message); } }
                }
                if (SerializationUtility.HasManagedReferencesWithMissingTypes(definition)) issues.Add(definition.key + ": missing content managed-reference type.");
            }
            if (SerializationUtility.HasManagedReferencesWithMissingTypes(settings.data)) issues.Add("Schedule has a missing managed-reference condition type.");
            if (settings.data.minimumSessionDuration < 0 || float.IsNaN(settings.data.minimumSessionDuration) || float.IsInfinity(settings.data.minimumSessionDuration)) issues.Add("Minimum session duration must be finite and nonnegative.");
            if (string.IsNullOrWhiteSpace(settings.data.channelName) || string.IsNullOrWhiteSpace(settings.data.channelDescription)) issues.Add("Android channel name and description are required.");
            var ruleIds = new HashSet<string>(); var budget = 0;
            var serialized = new SerializedObject(settings.data); var rules = serialized.FindProperty("rules");
            for (var i = 0; i < settings.data.rules.Count; i++) {
                var rule = settings.data.rules[i]; var source = "Schedule rule " + (i + 1) + " (" + rule.id + ")";
                if (rule.kind is not (NotificationRuleKind.Duration or NotificationRuleKind.CalendarDay or NotificationRuleKind.DailySlots)) issues.Add(source + ": unknown schedule kind.");
                if (!Guid.TryParseExact(rule.id, "N", out _) || !ruleIds.Add(rule.id)) issues.Add(source + ": invalid/duplicate rule identity.");
                if (rule.type == null || !definitions.Contains(rule.type)) issues.Add(source + ": choose a configured notification type.");
                if (rule.kind is NotificationRuleKind.Duration) {
                    if (rule.hours.Count is 0 || rule.hours.Any(x => x <= 0 || double.IsInfinity(x) || double.IsNaN(x))) issues.Add(source + ": duration offsets must be positive and finite.");
                    budget += rule.hours.Count;
                } else {
                    if (rule.slotMinutes.Count is 0 || rule.slotMinutes.Any(x => x < 0 || x >= 1440) || rule.slotMinutes.Distinct().Count() != rule.slotMinutes.Count) issues.Add(source + ": add distinct slots in minutes after midnight, 0–1439.");
                    if (rule.days < 0 || rule.count < 1 || rule.count > 64 || rule.minimumLeadHours < 0 || double.IsInfinity(rule.minimumLeadHours) || double.IsNaN(rule.minimumLeadHours)) issues.Add(source + ": invalid calendar day/count/lead time.");
                    budget += rule.kind is NotificationRuleKind.DailySlots ? rule.count : 1;
                }
                // Preflight serialized standard nodes without evaluating game state or accessing private fields by reflection.
                CheckCondition(rules.GetArrayElementAtIndex(i).FindPropertyRelative("condition"), false, new HashSet<string>(), source, issues);
            }
            if (budget > 64) issues.Add("Worst-case rules exceed the whole-app iOS ceiling of 64. Runtime also budgets actual desired reminders and observed foreign requests.");
            if (native) issues.AddRange(NotificationSetup.Issues(definitions.Count > 0));
            return issues.ToArray();
        }
        private static bool Identifier(string value, bool dotted) {
            if (string.IsNullOrEmpty(value)) return false;
            return (dotted ? value.Split('.') : new[] { value }).All(x => Regex.IsMatch(x, "^[A-Za-z_][A-Za-z0-9_]*$") && !keywords.Contains(x));
        }
        private static readonly HashSet<string> keywords = new("abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while".Split(' '));
        private static void CheckCondition(SerializedProperty node, bool required, HashSet<string> path, string source, List<string> issues) {
            if (node == null) { issues.Add(source + ": missing serialized condition structure."); return; }
            if (node.managedReferenceValue == null) { if (required) issues.Add(source + ": missing operand at " + node.propertyPath); return; }
            var id = node.serializedObject.targetObject.GetInstanceID() + ":" + node.managedReferenceId;
            if (!path.Add(id)) { issues.Add(source + ": condition cycle at " + node.propertyPath); return; }
            switch (node.managedReferenceValue) {
                case RiseOn.Propositions.PropositionNot:
                    CheckCondition(node.FindPropertyRelative("proposition"), true, path, source, issues); break;
                case RiseOn.Propositions.PropositionFormula:
                    var connective = node.FindPropertyRelative("connective"); if (connective?.managedReferenceValue == null) issues.Add(source + ": Formula connective is missing.");
                    var operands = node.FindPropertyRelative("operands.items");
                    if (operands == null || operands.arraySize is 0) issues.Add(source + ": Formula operands are missing.");
                    else for (var i = 0; i < operands.arraySize; i++) CheckCondition(operands.GetArrayElementAtIndex(i).FindPropertyRelative("value"), true, path, source, issues);
                    break;
                case RiseOn.Propositions.PropositionExternal:
                    var asset = node.FindPropertyRelative("source.value")?.objectReferenceValue;
                    if (asset == null) issues.Add(source + ": External source is missing.");
                    else {
                        var key = "asset:" + asset.GetInstanceID();
                        if (!path.Add(key)) issues.Add(source + ": External asset cycle.");
                        else {
                            var serialized = new SerializedObject(asset); var proposition = serialized.FindProperty("proposition");
                            if (proposition != null) CheckCondition(proposition, true, path, source + " / " + AssetDatabase.GetAssetPath(asset), issues);
                            path.Remove(key);
                        }
                    }
                    break;
            }
            path.Remove(id);
        }
    }
    [InitializeOnLoad] internal static class NotificationPlayValidation {
        static NotificationPlayValidation() {
            EditorApplication.playModeStateChanged += state => {
                if (state is not PlayModeStateChange.ExitingEditMode) return;
                try { NotificationValidator.Validate(false); }
                catch (Exception error) { EditorApplication.isPlaying = false; UnityEngine.Debug.LogException(error); }
            };
        }
    }
}