using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using RiseOn.Bootstrapper;
using RiseOn.Bootstrapper.Testing;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
namespace RiseOn.Notifications.Tests {
    [PrebuildSetup("RiseOn.Bootstrapper.Testing.BootTestSetup")]
    public class NotificationSdkTests {
        [UnityTest] public IEnumerator SdkBootStoresRemindersAndStickyWarmOpenAtZeroTimeScale() {
            NotificationSdk.Reset();
            var callbacks = 0; NotificationSdk.Opened += _ => callbacks++;
            using var harness = new BootHarness(null, NotificationSdk.Boot); harness.Start();
            for (var frame = 0; !harness.Completed.IsCompleted && frame < 120; frame++) { harness.Tick(); yield return null; }
            Assert.That(harness.Completed.IsCompleted, Is.True); var ready = NotificationSdk.Boot.WhenReady(); Assert.That(ready.IsCompletedSuccessfully, Is.True); Assert.That(ready.Result.Outcome, Is.EqualTo(BootOutcome.Succeeded));
            Assert.That(NotificationSdk.Snapshot.Ready, Is.True, "Boot readiness must be immediately observable without waiting for another host Update."); Assert.That(NotificationSdk.Snapshot.Source, Is.EqualTo(NotificationSource.Simulation));
            var permission = NotificationSdk.RequestPermission();
            yield return null;
            var dialog = UnityEngine.Object.FindAnyObjectByType<NotificationHost>().GetComponentInChildren<UIDocument>();
            Assert.That(dialog, Is.Not.Null);
            using (var click = NavigationSubmitEvent.GetPooled()) { click.target = dialog.rootVisualElement.Q<Button>("allow"); dialog.rootVisualElement.Q<Button>("allow").SendEvent(click); }
            var deadline = Time.realtimeSinceStartupAsDouble + 3;
            while (!permission.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(permission.IsCompleted, Is.True);
            Assert.That(permission.Result.Status, Is.EqualTo(NotificationPermission.Allowed));
            var type = NotificationSettings.Current.definitions[0].Type; Time.timeScale = 0;
            try {
                Assert.That(NotificationSdk.SetReminder(type, NotificationWhen.After(TimeSpan.FromHours(2))).Outcome, Is.EqualTo(NotificationOutcome.Stored));
                var host = UnityEngine.Object.FindAnyObjectByType<NotificationHost>(); host.SendMessage("OnApplicationPause", true); Assert.That(NotificationSdk.Snapshot.Owned.Any(x => x.Pending && x.Requested), Is.True); host.SendMessage("OnApplicationPause", false); Assert.That(NotificationSdk.Snapshot.Owned.All(x => !x.Pending), Is.True);
                var id = Guid.NewGuid().ToString("N"); NotificationSdk.SimulateOpen(type, id); Assert.That(callbacks, Is.EqualTo(1)); NotificationSdk.SimulateOpen(type, id); Assert.That(callbacks, Is.EqualTo(1));
                Assert.That(NotificationSdk.Snapshot.Reminders.Count, Is.EqualTo(1)); NotificationSdk.RemoveReminder(type);
            } finally { Time.timeScale = 1; NotificationSdk.Reset(); }
        }
    }
}