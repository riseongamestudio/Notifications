using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RiseOn.Notifications.Cloud.PlayTests {
    public sealed class PushConsentDialogTests {
        [UnityTest]
        public IEnumerator DialogUsesConfiguredCopyAndWaitsForAnExplicitChoice() {
            var type = new PushType();
            type.consentTitle = "Your choice";
            type.consentBody = "Receive optional in-game offer notifications.";
            type.accept = "Receive offers";
            type.decline = "Keep disabled";
            type.sortingOrder = 16027;
            var dialog = PushConsentDialog.Show(type);
            try {
                yield return null;
                var document = dialog.GetComponent<UIDocument>();
                var root = document.rootVisualElement;
                Assert.That(document.panelSettings.sortingOrder, Is.EqualTo(16027));
                Assert.That(root.Q<Label>("consent-body").text, Is.EqualTo(type.consentBody));
                Assert.That(dialog.Choice.IsCompleted, Is.False);
                var button = root.Q<Button>("consent-decline");
                Assert.That(button.text, Is.EqualTo("Keep disabled"));
                using var submit = NavigationSubmitEvent.GetPooled();
                submit.target = button;
                button.SendEvent(submit);
                Assert.That(dialog.Choice.IsCompletedSuccessfully, Is.True);
                Assert.That(dialog.Choice.Result, Is.False);
            } finally {
                if (dialog != null) UnityEngine.Object.Destroy(dialog.gameObject);
            }
        }
    }
}