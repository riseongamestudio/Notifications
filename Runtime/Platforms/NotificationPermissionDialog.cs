#if UNITY_EDITOR
using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Notifications {
    internal sealed class NotificationPermissionDialog : MonoBehaviour {
        private readonly TaskCompletionSource<bool?> completion = new();
        private PanelSettings panel;
        private VisualElement overlay, previousFocus;
        private Button allow, deny;
        private bool? dark, choice;
        private bool closing;
        private double closeAt;

        internal static Task<bool?> Show(NotificationHost host, int sortingOrder) {
            var view = new GameObject("Notification permission simulation", typeof(UIDocument)).AddComponent<NotificationPermissionDialog>();
            view.transform.SetParent(host.transform, false);
            try { view.Build(sortingOrder); return view.completion.Task; }
            catch { Destroy(view.gameObject); throw; }
        }

        private void Build(int sortingOrder) {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.sortingOrder = sortingOrder;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(360, 640);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0;
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("NotificationPermissionTheme");
            if (panel.themeStyleSheet == null) throw new InvalidOperationException("Notifications permission theme is missing.");
            var document = GetComponent<UIDocument>();
            document.panelSettings = panel;
            overlay = document.rootVisualElement;
            overlay.name = "notification-permission";
            overlay.AddToClassList("notification-permission");
            var card = new ScrollView(ScrollViewMode.Vertical);
            card.AddToClassList("card");
            overlay.Add(card);
            var title = new Label("Allow notifications?");
            title.AddToClassList("title");
            card.Add(title);
            var message = new Label(Application.productName + " would like to send you notifications.");
            message.AddToClassList("message");
            card.Add(message);
            var hint = new Label("Editor simulation. This choice does not change device permission.");
            hint.AddToClassList("message");
            card.Add(hint);
            var actions = new VisualElement();
            actions.AddToClassList("actions");
            card.Add(actions);
            deny = new Button(() => Pick(false)) { name = "deny", text = "Don't allow" };
            allow = new Button(() => Pick(true)) { name = "allow", text = "Allow" };
            actions.Add(deny); actions.Add(allow);
            overlay.RegisterCallback<NavigationMoveEvent>(e => {
                if (e.direction is NavigationMoveEvent.Direction.None) return;
                MoveFocus(); overlay.focusController.IgnoreEvent(e); e.StopPropagation();
            });
            overlay.RegisterCallback<KeyDownEvent>(e => {
                if (e.keyCode is not KeyCode.Tab) return;
                MoveFocus(); e.StopPropagation();
            });
            overlay.RegisterCallback<NavigationCancelEvent>(e => e.StopPropagation());
            overlay.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            ApplyTheme();
            overlay.style.opacity = 0;
            overlay.schedule.Execute(() => {
                previousFocus = overlay.focusController.focusedElement as VisualElement;
                overlay.style.opacity = 1; deny.Focus();
            }).ExecuteLater(16);
        }

        private void MoveFocus() {
            if (closing) return;
            if (overlay.focusController.focusedElement == deny) allow.Focus(); else deny.Focus();
        }

        private void ApplyTheme() {
            var current = EditorGUIUtility.isProSkin;
            if (dark == current) return;
            dark = current;
            overlay.EnableInClassList("dark", current);
        }

        private void Pick(bool allowed) {
            if (closing) return;
            closing = true; choice = allowed;
            allow.SetEnabled(false); deny.SetEnabled(false);
            overlay.style.opacity = 0;
            closeAt = Time.realtimeSinceStartupAsDouble + 0.12;
        }

        private void Update() {
            if (overlay == null) return;
            ApplyTheme();
            if (closing && Time.realtimeSinceStartupAsDouble >= closeAt) Destroy(gameObject);
        }

        private void OnDisable() {
            if (panel != null) { Destroy(panel); panel = null; }
            previousFocus?.Focus();
            completion.TrySetResult(choice);
        }

        private void OnDestroy() { completion.TrySetResult(choice); }
    }
}
#endif