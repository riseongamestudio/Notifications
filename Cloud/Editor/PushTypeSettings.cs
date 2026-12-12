using RiseOn.Utils.Editor;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Notifications.Cloud.Editor {
    internal static partial class PushSettingsProvider {
        private const string TypesSection = "RiseOn.Notifications.Cloud.Types";

        private static void SetTypeFolds(bool open) {
            SessionState.SetBool(TypesSection, open);
            for (var i = 0; i < (draft.types?.Count ?? 0); i++) SessionState.SetBool(TypeSection(i), open);
        }

        private static string TypeSection(int index) { return TypesSection + "." + index; }

        private static void DrawTypes(SerializedObject asset) {
            var list = asset.FindProperty("types");
            using var section = Section.Foldout(TypesSection, "Notification types", "Each type owns its Android channel and Firebase audience.",
                buttons: 1, onFold: (open, alt) => { if (alt) SetTypeFolds(open); });
            if (section.Button(0, SdfIconType.Plus, "Add a notification type")) {
                asset.ApplyModifiedProperties();
                Undo.RecordObject(draft, "Add Cloud notification type");
                draft.types ??= new();
                draft.types.Add(new PushType());
                SessionState.SetBool(TypesSection, true);
                SessionState.SetBool(TypeSection(draft.types.Count - 1), true);
                asset.Update();
            }
            if (!section.Open) return;
            for (var i = 0; i < list.arraySize; i++) {
                var type = list.GetArrayElementAtIndex(i);
                var name = type.FindPropertyRelative("displayName").stringValue;
                using var row = Section.Foldout(TypeSection(i), string.IsNullOrWhiteSpace(name) ? "New type" : name,
                    "Notification type and consent copy.", open: false, buttons: 1);
                if (row.Button(0, SdfIconType.X, "Remove this type")) {
                    asset.ApplyModifiedProperties();
                    var index = i;
                    Run(() => {
                        var selected = draft.types[index];
                        var previous = applied.types.Find(item => item.guid == selected.guid);
                        var usages = previous == null ? System.Array.Empty<string>() : PushKeys.Usages(applied, previous);
                        if (usages.Count > 0) throw new System.InvalidOperationException("Remove or reassign these callers first: " + string.Join(", ", usages));
                        if (!EditorUtility.DisplayDialog("Remove notification type", "No callers found. Remove this type from the pending runtime settings?", "Remove unused type", "Keep type")) return;
                        Undo.RecordObject(draft, "Remove Cloud notification type");
                        draft.types.RemoveAt(index);
                    });
                    asset.Update();
                    break;
                }
                if (!row.Open) continue;
                Field(type, "id", "Type ID");
                Field(type, "displayName", "Display name");
                Field(type, "channelId", "Channel ID");
                Field(type, "channelDescription", "Channel note");
                Field(type, "topicSuffix", "Topic suffix");
                Field(type, "requiresConsent", "Explicit consent");
                if (!type.FindPropertyRelative("requiresConsent").boolValue) continue;
                Field(type, "copyVersion", "Copy version");
                Field(type, "consentTitle", "Prompt title");
                Field(type, "consentBody", "Prompt body");
                Field(type, "accept", "Accept text");
                Field(type, "decline", "Decline text");
                Field(type, "viewPrefab", "View prefab");
                Field(type, "sortingOrder", "Sorting order");

            }

            static void Field(SerializedProperty type, string name, string label) { EditorGUILayout.PropertyField(type.FindPropertyRelative(name), new GUIContent(label)); }
        }
    }
}