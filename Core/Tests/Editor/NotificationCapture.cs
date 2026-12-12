using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Linq;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;
using RiseOn.Notifications.Editor;
namespace RiseOn.Notifications.Tests {
    public static class NotificationCapture {
        private static EditorWindow window;
        private static int frames, index;
        private static readonly int[] widths = { 320, 320, 320, 360, 800, 320 };
        private static readonly string[] names = { "duration-320", "calendar-320", "daily-320", "daily-360", "daily-800", "empty-320" };
        private static NotificationProjectSettings settings;
        private static NotificationDefinition[] definitions;
        private static NotificationRule[] rules;
        public static void Run() {
            if (!Application.isBatchMode) throw new InvalidOperationException("Capture must run only in an isolated batchmode fixture.");
            settings = NotificationProjectSettings.Find(); definitions = settings.data.definitions.ToArray(); rules = settings.data.rules.ToArray();
            settings.data.rules.Clear();
            if (definitions.Length > 0) settings.data.rules.Add(new NotificationRule { type = definitions[0], kind = NotificationRuleKind.Duration, hours = new() { 24, 72 }, days = 2, count = 2, minimumLeadHours = 4, slotMinutes = new() { 540, 720, 1260 }, condition = new RiseOn.Propositions.PropositionTrue() });
            window = ScriptableObject.CreateInstance<NotificationSettingsCaptureWindow>(); window.titleContent = new GUIContent("Notifications Settings"); window.position = new Rect(-20000, -20000, widths[0], 1600); window.ShowPopup();
            window.position = new Rect(-20000, -20000, widths[0], 1600);
            SessionState.SetBool("RiseOn.Notifications.Schedule", true); SessionState.SetBool("RiseOn.Notifications.Android", true); SessionState.SetBool("RiseOn.Notifications.Setup", true); SessionState.SetBool("RiseOn.Notifications.Inspection", true);
            EditorApplication.update += Tick;
        }
        private static void Tick() {
            try {
                window.Repaint();
                frames++;
                if (frames is 10) Expand();
                if (frames < 40) return;
                var parent = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                var view = typeof(EditorWindow).Assembly.GetType("UnityEditor.GUIView");
                view.GetMethod("RepaintImmediately", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(parent, null);
                var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var rect = (Rect)parent.GetType().GetProperty("position", flags).GetValue(parent);
                var scale = EditorGUIUtility.pixelsPerPoint;
                var width = Mathf.RoundToInt(rect.width * scale); var height = Mathf.RoundToInt(rect.height * scale);
                File.AppendAllText("Library/notifications-capture-layout.txt", "Window " + window.position + " / view " + rect + " / scale " + scale + " / pixels " + width + "x" + height + "\n");
                var texture = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                var previous = RenderTexture.active; var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
                try {
                    view.GetMethod("GrabPixels", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(parent, new object[] { texture, new Rect(0, 0, width, height) });
                    RenderTexture.active = texture; image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                    var original = image.GetPixels32(); var flipped = new Color32[original.Length];
                    for (var row = 0; row < height; row++) Array.Copy(original, row * width, flipped, (height - row - 1) * width, width);
                    image.SetPixels32(flipped); image.Apply();
                    Directory.CreateDirectory("Library/NotificationsScreens"); File.WriteAllBytes("Library/NotificationsScreens/review1-" + names[index] + ".png", image.EncodeToPNG());
                } finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(texture); UnityEngine.Object.DestroyImmediate(image); }
                if (++index == widths.Length) { Restore(); EditorApplication.update -= Tick; window.Close(); EditorApplication.Exit(0); return; }
                if (index is 5) { settings.data.definitions.Clear(); settings.data.rules.Clear(); }
                else if (settings.data.rules.Count > 0) settings.data.rules[0].kind = index is 1 ? NotificationRuleKind.CalendarDay : NotificationRuleKind.DailySlots;
                frames = 0; window.position = new Rect(-20000, -20000, widths[index], 1600);
            } catch (Exception error) { Restore(); File.WriteAllText("Library/notifications-capture-error.txt", error.ToString()); UnityEngine.Debug.LogException(error); EditorApplication.update -= Tick; EditorApplication.Exit(1); }
        }
        private static void Expand() {
            var flags = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var field = typeof(SettingsTree).GetField("tree", flags);
            var data = field.GetValue(typeof(NotificationSettingsProvider).GetField("dataTree", flags).GetValue(null));
            ExpandTree(data, "rules");
            var trees = (IDictionary)typeof(NotificationSettingsProvider).GetField("definitionTrees", flags).GetValue(null);
            foreach (DictionaryEntry entry in trees) ExpandTree(field.GetValue(entry.Value), "content");
            static void ExpandTree(object tree, string name) {
                if (tree == null) return;
                var root = tree.GetType().GetProperty("RootProperty").GetValue(tree);
                var children = root.GetType().GetProperty("Children").GetValue(root);
                var property = children.GetType().GetProperty("Item", new[] { typeof(string) }).GetValue(children, new object[] { name });
                typeof(Section).GetMethod("SetExpandedRecursively", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { property, true });
            }
        }
        private static void Restore() {
            if (settings == null) return;
            settings.data.definitions = definitions.ToList(); settings.data.rules = rules.ToList(); EditorUtility.SetDirty(settings.data); AssetDatabase.SaveAssetIfDirty(settings.data);
        }
    }
    internal sealed class NotificationSettingsCaptureWindow : EditorWindow {
        private Vector2 scroll;
        private void OnDisable() { NotificationSettingsProvider.Dispose(); }
        private void OnGUI() { scroll = EditorGUILayout.BeginScrollView(scroll); NotificationSettingsProvider.Draw(); EditorGUILayout.EndScrollView(); }
    }
}