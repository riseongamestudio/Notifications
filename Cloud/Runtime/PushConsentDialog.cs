using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Notifications.Cloud {
    public static partial class PushSdk {
        private static readonly Dictionary<string, PushConsentDialog> consentDialogs = new();
        private static readonly Dictionary<string, Task<bool>> consentRequests = new();

        /// <summary>Shows the configured consent prompt once per copy version. Dismissal leaves the choice open.</summary>
        public static Task<bool> RequestConsent(PushTypeKey key) {
            var session = Current;
            var type = session.Type(key);
            if (!type.requiresConsent) throw new ArgumentException("This type does not require consent.", nameof(key));
            if (session.State.ConsentChoice(type) is { } prior) return Task.FromResult(prior);
            if (consentRequests.TryGetValue(type.id, out var request)) return request;
            if (consentRequests.Count is not 0) throw new InvalidOperationException("Wait for the open consent prompt to close.");
            if (!type.HasDialogCopy) throw new InvalidOperationException("Configure the consent title, body and buttons for this type.");
            var dialog = PushConsentDialog.Show(type);
            consentDialogs.Add(type.id, dialog);
            return consentRequests[type.id] = RecordChoice(session, type, dialog);

            static async Task<bool> RecordChoice(PushSession session, PushType type, PushConsentDialog dialog) {
                var version = type.copyVersion;
                try {
                    var choice = await dialog.Choice;
                    if (choice.HasValue) session.SetEnabled(type, choice.Value, version);
                    return choice is true;
                } finally {
                    consentDialogs.Remove(type.id);
                    consentRequests.Remove(type.id);
                }
            }
        }
    }

    internal sealed class PushConsentDialog : MonoBehaviour {
        private readonly TaskCompletionSource<bool?> choice = new();
        private PanelSettings panel;
        private UIDocument document;
        private Button accept, decline;
        internal Task<bool?> Choice => choice.Task;

        internal static PushConsentDialog Show(PushType type) {
            GameObject root = null;
            try {
                root = type.viewPrefab == null
                    ? new GameObject("RiseOn push consent", typeof(UIDocument))
                    : Instantiate(type.viewPrefab);
                DontDestroyOnLoad(root);
                var dialog = root.AddComponent<PushConsentDialog>();
                dialog.Attach(type);
                return dialog;
            } catch {
                if (root != null) Destroy(root);
                throw;
            }
        }

        private void Attach(PushType type) {
            document = GetComponent<UIDocument>();
            if (document == null) throw new InvalidOperationException("The push consent view prefab needs a root UIDocument.");

            var custom = type.viewPrefab != null;
            var theme = Resources.Load<ThemeStyleSheet>("RiseOnPushConsentTheme");
            if (theme == null) throw new InvalidOperationException("The push consent UI theme is missing.");
            panel = document.panelSettings != null ? Instantiate(document.panelSettings) : ScriptableObject.CreateInstance<PanelSettings>();
            if (panel.themeStyleSheet == null) panel.themeStyleSheet = theme;
            if (!custom) {
                panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panel.referenceResolution = new Vector2Int(960, 600);
                panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                panel.match = 0.5f;
            }
            panel.sortingOrder = type.sortingOrder;
            document.panelSettings = panel;
            var root = document.rootVisualElement ?? throw new InvalidOperationException("The push consent view UIDocument must be enabled.");
            root.EnableInClassList("riseon-consent-dark", IsDark());
            if (!custom) Build(root);
            Find<Label>(root, "consent-title").text = type.consentTitle;
            Find<Label>(root, "consent-body").text = type.consentBody;
            accept = Find<Button>(root, "consent-accept");
            decline = Find<Button>(root, "consent-decline");
            accept.text = type.accept;
            decline.text = type.decline;
            accept.clicked += Accept;
            decline.clicked += Decline;
        }

        private static void Build(VisualElement root) {
            var style = Resources.Load<StyleSheet>("RiseOnPushConsent");
            if (style == null) throw new InvalidOperationException("The push consent stylesheet is missing.");
            root.styleSheets.Add(style);
            var overlay = new VisualElement();
            overlay.AddToClassList("riseon-consent-overlay");
            var card = new VisualElement();
            card.AddToClassList("riseon-consent-card");
            var buttons = new VisualElement();
            buttons.AddToClassList("riseon-consent-buttons");
            card.Add(new Label { name = "consent-title" });
            var scroll = new ScrollView();
            scroll.Add(new Label { name = "consent-body" });
            card.Add(scroll);
            buttons.Add(new Button { name = "consent-decline" });
            buttons.Add(new Button { name = "consent-accept" });
            card.Add(buttons);
            overlay.Add(card);
            root.Add(overlay);
        }

        private static T Find<T>(VisualElement root, string name) where T : VisualElement { return root.Q<T>(name) ?? throw new InvalidOperationException("The push consent view is missing " + name + "."); }

        private static bool IsDark() {
#if UNITY_EDITOR
            return UnityEditor.EditorGUIUtility.isProSkin;
#elif UNITY_ANDROID
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var resources = activity.Call<AndroidJavaObject>("getResources");
            using var configuration = resources.Call<AndroidJavaObject>("getConfiguration");
            return (configuration.Get<int>("uiMode") & 0x30) is 0x20;
#elif UNITY_IOS
            return IOSUsesDarkAppearance() is not 0;
#else
            return false;
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal", EntryPoint = "ROPushUsesDarkAppearance")]
        private static extern int IOSUsesDarkAppearance();
#endif

        private void Accept() => Close(true);
        private void Decline() => Close(false);

        internal void Close(bool? result) {
            if (document != null) document.enabled = false;
            choice.TrySetResult(result);
            Destroy(gameObject);
        }

        private void OnDestroy() {
            if (accept != null) accept.clicked -= Accept;
            if (decline != null) decline.clicked -= Decline;
            choice.TrySetResult(null);
            if (panel != null) Destroy(panel);
        }
    }
}