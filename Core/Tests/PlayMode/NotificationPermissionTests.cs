using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RiseOn.Notifications.Tests {
    public class NotificationPermissionTests {
        [UnityTest]
        public IEnumerator PermissionWaitsForChoiceAndUsesConfiguredPanelWithoutEventSystem() {
            var host = new GameObject("Permission test host").AddComponent<NotificationHost>();
            var settings = ScriptableObject.CreateInstance<NotificationSettings>();
            settings.editorPermissionSortingOrder = 12345;
            var backend = NotificationPlatform.Create(host);
            backend.Initialize(settings);
            Time.timeScale = 0;
            try {
                var pending = backend.Request();
                Assert.That(pending.IsCompleted, Is.False);
                Assert.That(backend.Request(), Is.SameAs(pending));
                yield return null;
                var document = host.GetComponentInChildren<UIDocument>();
                Assert.That(document, Is.Not.Null);
                Assert.That(document.panelSettings.sortingOrder, Is.EqualTo(12345));
                Assert.That(document.GetComponentsInChildren<Component>(), Has.None.TypeOf<Canvas>());
                Assert.That(UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None), Is.Empty);
                Submit(document.rootVisualElement.Q<Button>("deny"));
                var deadline = Time.realtimeSinceStartupAsDouble + 3;
                while (!pending.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Assert.That(pending.IsCompleted, Is.True);
                Assert.That(pending.Result.Status, Is.EqualTo(NotificationPermission.Denied));
                Assert.That(backend.ReadPermission().Status, Is.EqualTo(NotificationPermission.Denied));
                var repeated = backend.Request();
                Assert.That(repeated.Result.Status, Is.EqualTo(NotificationPermission.Denied));
                var fresh = NotificationPlatform.Create(host);
                fresh.Initialize(settings);
                var granted = fresh.Request();
                yield return null;
                document = host.GetComponentInChildren<UIDocument>();
                Submit(document.rootVisualElement.Q<Button>("allow"));
                deadline = Time.realtimeSinceStartupAsDouble + 3;
                while (!granted.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Assert.That(granted.IsCompleted, Is.True);
                Assert.That(granted.Result.Status, Is.EqualTo(NotificationPermission.Allowed));
                Assert.That(fresh.Request().IsCompleted, Is.True);
                Assert.That(host.GetComponentInChildren<UIDocument>(), Is.Null);
            } finally { Time.timeScale = 1; UnityEngine.Object.Destroy(host.gameObject); UnityEngine.Object.Destroy(settings); }
        }

        [UnityTest]
        public IEnumerator DestroyingHostDismissesRequestWithoutGrantingPermission() {
            var host = new GameObject("Permission teardown host").AddComponent<NotificationHost>();
            var settings = ScriptableObject.CreateInstance<NotificationSettings>();
            try {
                var backend = NotificationPlatform.Create(host);
                backend.Initialize(settings);
                var pending = backend.Request();
                yield return null;
                var panel = host.GetComponentInChildren<UIDocument>().panelSettings;
                UnityEngine.Object.Destroy(host.gameObject);
                yield return null;
                yield return null;
                Assert.That(pending.IsCompleted, Is.True);
                Assert.That(pending.Result.Status, Is.EqualTo(NotificationPermission.NotDetermined));
                Assert.That(pending.Result.NativeStatus, Does.Contain("dismissed"));
                Assert.That(panel == null, Is.True);
            } finally { if (host != null) UnityEngine.Object.Destroy(host.gameObject); UnityEngine.Object.Destroy(settings); }
        }

        [UnityTest]
        public IEnumerator NavigationStaysInDialogAndThemeMatchesEditorSkin() {
            var host = new GameObject("Permission navigation host").AddComponent<NotificationHost>();
            var settings = ScriptableObject.CreateInstance<NotificationSettings>();
            try {
                var backend = NotificationPlatform.Create(host);
                backend.Initialize(settings);
                var pending = backend.Request();
                yield return null;
                yield return null;
                var root = host.GetComponentInChildren<UIDocument>().rootVisualElement;
                var deny = root.Q<Button>("deny"); var allow = root.Q<Button>("allow");
                deny.Focus();
                using (var move = NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Right)) { move.target = deny; deny.SendEvent(move); }
                Assert.That(root.focusController.focusedElement, Is.SameAs(allow));
                using (var tab = KeyDownEvent.GetPooled('\t', KeyCode.Tab, EventModifiers.None)) { tab.target = allow; allow.SendEvent(tab); }
                Assert.That(root.focusController.focusedElement, Is.SameAs(deny));
                using (var cancel = NavigationCancelEvent.GetPooled()) { cancel.target = deny; deny.SendEvent(cancel); }
                Assert.That(pending.IsCompleted, Is.False);
#if UNITY_EDITOR
                Assert.That(root.ClassListContains("dark"), Is.EqualTo(UnityEditor.EditorGUIUtility.isProSkin));
#endif
            } finally { UnityEngine.Object.Destroy(host.gameObject); UnityEngine.Object.Destroy(settings); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator SceneUnloadDismissesRequestAndReleasesPanel() {
            var scene = UnityEngine.SceneManagement.SceneManager.CreateScene("Notification permission temporary scene");
            var host = new GameObject("Permission scene host").AddComponent<NotificationHost>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host.gameObject, scene);
            var settings = ScriptableObject.CreateInstance<NotificationSettings>();
            try {
                var backend = NotificationPlatform.Create(host);
                backend.Initialize(settings);
                var pending = backend.Request();
                yield return null;
                var panel = host.GetComponentInChildren<UIDocument>().panelSettings;
                yield return UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
                yield return null;
                Assert.That(pending.IsCompleted, Is.True);
                Assert.That(pending.Result.Status, Is.EqualTo(NotificationPermission.NotDetermined));
                Assert.That(panel == null, Is.True);
            } finally { if (host != null) UnityEngine.Object.Destroy(host.gameObject); UnityEngine.Object.Destroy(settings); }
        }

        private static void Submit(Button button) {
            Assert.That(button, Is.Not.Null);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button; button.SendEvent(submit);
        }
    }
}