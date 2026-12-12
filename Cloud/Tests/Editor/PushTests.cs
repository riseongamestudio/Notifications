using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using UnityEngine.TestTools;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;
using RiseOn.Bootstrapper;
using RiseOn.Notifications.Cloud.Editor;
using UnityEngine;

namespace RiseOn.Notifications.Cloud.Tests {
    public sealed class PushTests {
        private PushSettings settings;
        private string statePath;
        private PushType offers, reminders;

        [SetUp]
        public void SetUp() {
            statePath = Path.Combine(Path.GetTempPath(), "riseon-push-test-" + Guid.NewGuid().ToString("N") + ".json");
            settings = ScriptableObject.CreateInstance<PushSettings>();
            settings.gameSlug = "puzzle";
            offers = Explicit("offer", "offers");
            reminders = Explicit("reminder", "reminders");
            settings.types.AddRange(new[] { offers, reminders });
        }

        [TearDown]
        public void TearDown() {
            File.Delete(statePath);
            File.Delete(statePath + ".tmp");
            UnityEngine.Object.DestroyImmediate(settings);
        }

        [Test]
        public async Task ConsentAndLocaleSurviveRestart() {
            using (var first = Session()) {
                first.Start("vi");
                Assert.That(first.State.Enabled(settings.types[0]), Is.True);
                Assert.That(first.State.Enabled(offers), Is.False);
                Assert.That(first.State.Enabled(reminders), Is.False);
                first.SetEnabled(offers, true, "v1");
                first.SetEnabled(reminders, false, "v1");
                Assert.Throws<ArgumentException>(() => first.SetEnabled(reminders, false, "stale"));
                await first.QueueSync();
                Assert.That(first.State.topics, Does.Contain("ro.puzzle.qa.offers").And.Not.Contain("ro.puzzle.qa.reminders"));
            }
            using var second = Session();
            second.Start();
            await second.QueueSync();
            Assert.That(second.State.ConsentChoice(reminders), Is.False);
            reminders.copyVersion = "v2";
            Assert.That(second.State.ConsentChoice(reminders), Is.Null);
            reminders.copyVersion = "v1";
            Assert.That(second.State.Find(reminders).version, Is.EqualTo("v1"));
            Assert.That(second.State.Find(reminders).changedAt, Is.GreaterThan(0));
            Assert.That(second.State.topics, Does.Contain("ro.puzzle.qa.event.lang.vi").And.Not.Contain("ro.puzzle.qa.event.lang.en"));
            second.SetLocale("en");
            offers.copyVersion = "v2";
            await second.QueueSync();
            Assert.That(second.State.Enabled(offers), Is.False);
            Assert.That(second.State.topics, Does.Contain("ro.puzzle.qa.event.lang.en").And.Not.Contain("ro.puzzle.qa.event.lang.vi").And.Not.Contain("ro.puzzle.qa.offers"));
            second.SetEnabled(offers, true, "v2");
            second.SetEnabled(reminders, true, "v1");
            await second.QueueSync();
            Assert.That(second.State.topics, Does.Contain("ro.puzzle.qa.offers").And.Contain("ro.puzzle.qa.reminders"));
            second.SetEnabled(offers, false, null);
            await second.QueueSync();
            Assert.That(second.State.topics, Does.Not.Contain("ro.puzzle.qa.offers").And.Contain("ro.puzzle.qa.reminders"));
        }

        [Test]
        public async Task StoredTopicsFromAnOlderStateCanBeCleanedUp() {
            File.WriteAllText(statePath, "{\"topics\":[\"ro.puzzle.qa.old\"]}");
            using var session = Session();
            session.Start();
            await session.QueueSync();
            Assert.That(session.State.topics, Does.Not.Contain("ro.puzzle.qa.old").And.Contain("ro.puzzle.qa.event.all"));
            Assert.That(session.State.Enabled(offers), Is.False);
        }

        [Test]
        public async Task FailedPermissionReadRetainsTopicsAndAllowsExplicitOptOut() {
            var status = NotificationPermission.Allowed;
            Exception error = null;
            using var session = Session(() => new NotificationPermissionResult(status, "test", error: error));
            session.Start();
            session.SetEnabled(offers, true, "v1");
            await session.QueueSync();
            var topics = session.State.topics.ToArray();
            error = new InvalidOperationException();
            status = NotificationPermission.Unknown;
            await session.QueueSync();
            Assert.That(session.SyncDiagnostic, Does.StartWith("permission.read:"));
            Assert.That(session.State.topics, Is.EquivalentTo(topics));
            session.SetEnabled(offers, false, null);
            await session.QueueSync();
            Assert.That(session.State.topics, Is.EquivalentTo(topics.Where(topic => !topic.EndsWith(".offers"))));
            error = null;
            status = NotificationPermission.Allowed;
            await session.QueueSync();
            Assert.That(session.SyncDiagnostic, Is.EqualTo("Synchronized"));
            status = NotificationPermission.Denied;
            await session.QueueSync();
            Assert.That(session.State.topics, Is.Empty);
            Assert.That(session.State.registered, Is.False);
        }

        [Test]
        public async Task MutedAndUnreadableAndroidChannelsAreIndependent() {
            bool? offer = true;
            bool? events = true;
            using var session = Session(channel: id => id == offers.channelId ? offer : events);
            session.Start(registerChannels: false);
            session.SetEnabled(offers, true, "v1");
            await session.QueueSync();
            Assert.That(session.State.topics, Does.Contain("ro.puzzle.qa.offers"));
            offer = null;
            events = false;
            await session.QueueSync();
            Assert.That(session.State.topics, Is.EquivalentTo(new[] { "ro.puzzle.qa.offers" }));
            Assert.That(session.SyncDiagnostic, Does.StartWith("channel.read:"));
            offer = false;
            await session.QueueSync();
            Assert.That(session.State.topics, Is.Empty);
        }

        [Test]
        public async Task RegistrationFailureRetriesWithoutRefreshAndDisposalCancelsTheWorker() {
            var attempts = 0;
            var waits = new List<TimeSpan>();
            var retry = new TaskCompletionSource<bool>();
            var waiting = new TaskCompletionSource<bool>();
            CancellationToken delayToken = default;
            using var session = new PushSession(settings, new PushInstallation(statePath), (_, _) => { },
                () => new NotificationPermissionResult(NotificationPermission.Allowed, "test"), null, false, "1.2.3",
                register: _ => ++attempts < 3 ? Task.FromException(new InvalidOperationException()) : Task.CompletedTask,
                retryDelay: async (delay, token) => {
                    waits.Add(delay);
                    delayToken = token;
                    waiting.TrySetResult(true);
                    await retry.Task;
                    token.ThrowIfCancellationRequested();
                });
            LogAssert.Expect(LogType.Warning, new Regex("Push synchronization deferred .* Retrying in 1 seconds"));
            LogAssert.Expect(LogType.Warning, new Regex("Push synchronization deferred .* Retrying in 2 seconds"));
            session.Start();
            await waiting.Task;
            var first = session.QueueSync();
            Assert.That(session.QueueSync(), Is.SameAs(first));
            Assert.That(session.State.topics, Is.Empty);
            retry.SetResult(true);
            await first;
            Assert.That(attempts, Is.EqualTo(3));
            Assert.That(waits, Is.EqualTo(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) }));
            Assert.That(session.SyncDiagnostic, Is.EqualTo("Synchronized"));
            Assert.That(session.State.topics, Does.Contain("ro.puzzle.qa.event.all"));

            // A later failure must also retry; disposal cancels the pending delay and prevents registration.
            attempts = 0;
            retry = new TaskCompletionSource<bool>();
            waiting = new TaskCompletionSource<bool>();
            LogAssert.Expect(LogType.Warning, new Regex("Push synchronization deferred .* Retrying in 1 seconds"));
            var later = session.QueueSync();
            await waiting.Task;
            session.Dispose();
            Assert.That(delayToken.IsCancellationRequested, Is.True);
            retry.SetResult(true);
            await later;
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(session.QueueSync().IsCompleted, Is.True);
        }

        [Test]
        public async Task InitialRegistrationFailureFailsBootAttemptInsteadOfReportingSuccess() {
            var normal = new PushType { id = "event", guid = Guid.NewGuid().ToString("N"), displayName = "Event", topicSuffix = "event" };
            settings.types.Add(normal);
            var attempts = 0;
            using var session = new PushSession(settings, new PushInstallation(statePath), (_, _) => { },
                () => new NotificationPermissionResult(NotificationPermission.Allowed, "test"), null, false, "1.2.3",
                register: _ => { attempts++; return Task.FromException(new InvalidOperationException("native not ready")); });
            Exception error = null;
            try { await session.StartAsync(); }
            catch (Exception caught) { error = caught; }
            Assert.That(error, Is.TypeOf<InvalidOperationException>());
            Assert.That(error.Message, Is.EqualTo("native not ready"));
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(session.SyncDiagnostic, Is.EqualTo("registration.start: InvalidOperationException"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task InitialRegistrationHonorsBootCancellation(bool vendorIgnoresCancellation) {
            var normal = new PushType { id = "event", guid = Guid.NewGuid().ToString("N"), displayName = "Event", topicSuffix = "event" };
            settings.types.Add(normal);
            using var cancellation = new CancellationTokenSource();
            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var session = new PushSession(settings, new PushInstallation(statePath), (_, _) => { },
                () => new NotificationPermissionResult(NotificationPermission.Allowed, "test"), null, false, "1.2.3",
                register: token => {
                    entered.TrySetResult(true);
                    return vendorIgnoresCancellation ? pending.Task : Task.Delay(Timeout.InfiniteTimeSpan, token);
                });
            var starting = session.StartAsync(token: cancellation.Token);
            await entered.Task;
            var worker = session.QueueSync();
            cancellation.Cancel();
            Exception canceled = null;
            try { await starting; }
            catch (Exception error) { canceled = error; }
            Assert.That(canceled, Is.InstanceOf<OperationCanceledException>());
            if (vendorIgnoresCancellation) pending.SetException(new InvalidOperationException("late native failure"));
            await worker;
            Assert.That(worker.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(session.State.topics, Is.Empty);
        }

        [Test]
        public async Task BootWaitsForReadinessAndReportsRegistrationFailureBeforeRetry() {
            var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var registrations = 0;
            var step = new PushBootStep(_ => ready.Task, _ => {
                registrations++;
                return registrations is 1 ? Task.FromException<bool>(new InvalidOperationException("registration failed")) : Task.FromResult(true);
            });
            var starting = step.ExecuteAsync(null, default);
            Assert.That(starting.IsCompleted, Is.False);
            Assert.That(registrations, Is.Zero);
            ready.SetResult(true);
            var failed = await starting;
            Assert.That(failed.Outcome, Is.EqualTo(BootOutcome.Failed));
            Assert.That(failed.Failure.Actions, Does.Contain(BootAction.Retry));
            var retry = await step.RecoverAsync(BootAction.Retry, null, default);
            Assert.That(retry.Outcome, Is.EqualTo(BootOutcome.Succeeded));
            Assert.That(registrations, Is.EqualTo(2));
        }

        [TestCase("events/summer", "events/summer")]
        [TestCase("https://example.com", null)]
        [TestCase("events/../summer", null)]
        public void MessageUsesOnlyInternalRoutes(string route, string expected) {
            var data = new Dictionary<string, string> { ["ro_v"] = "1", ["ro_campaign_id"] = "c", ["ro_kind"] = "offer", ["ro_route"] = route, ["item"] = "hat" };
            var message = Message(data);
            Assert.That(message.Type.Id, Is.EqualTo("offer"));
            Assert.That(message.CampaignId, Is.EqualTo("c"));
            Assert.That(message.Data["item"], Is.EqualTo("hat"));
            Assert.That(message.Route, Is.EqualTo(expected));
            data["ro_v"] = "unknown";
            Assert.That(Message(data).Route, Is.Null);
        }

        [Test]
        public void SenderUsesOnlyTheSelectedTypeAndItsChannel() {
            var draft = Draft();
            draft.typeId = "offer";
            Assert.Throws<ArgumentException>(() => draft.Preview(settings, DateTimeOffset.UnixEpoch));
            draft.target = PushTarget.TypeTopic;
            var preview = draft.Preview(settings, DateTimeOffset.UnixEpoch);
            Assert.That(preview.target, Is.EqualTo("ro.puzzle.qa.offers"));
            Assert.That(preview.json, Does.Contain("\"ro_kind\": \"offer\"").And.Contain("\"channel_id\": \"game.offer\""));
            draft.typeId = "event";
            draft.target = PushTarget.Condition;
            draft.audience = "'ro.puzzle.qa.offers' in topics";
            Assert.Throws<ArgumentException>(() => draft.Preview(settings, DateTimeOffset.UnixEpoch));
            draft.audience = "'ro.puzzle.qa.event.all' in topics";
            Assert.That(draft.Preview(settings, DateTimeOffset.UnixEpoch).confirm, Is.True);
        }

        [TestCase("2.1.0", true)]
        [TestCase("2.1.1", true)]
        [TestCase("2.2.0", true)]
        [TestCase("2.0.9", false)]
        [TestCase("3.0.0", false)]
        [TestCase("2.1.0-preview.1", false)]
        public void RiseOnPreflightAcceptsCompatibleReleases(string version, bool compatible) { Assert.That(PushBuildSetup.CompatibleVersion(version, "2.1.0"), Is.EqualTo(compatible)); }

        [Test]
        public void KeysAndPolicyRejectInvalidTypesAndEnvironment() {
            Assert.That(PushKeys.Source(settings), Does.Contain("PushTypeKey Reminder = new(\"reminder\")"));
            settings.environment = "merged-conflict";
            Assert.Throws<InvalidOperationException>(settings.Validate);
            Assert.That(settings.environment, Is.EqualTo("merged-conflict"));
            settings.environment = "qa";
            offers.channelId = reminders.channelId;
            Assert.Throws<InvalidOperationException>(settings.Validate);
        }

        [Test]
        public void DateShapedDataIsStillAString() {
            var draft = Draft();
            draft.customData = "{\"start\":\"2026-12-10T00:00:00Z\"}";
            Assert.That(draft.Preview(settings, DateTimeOffset.UnixEpoch).json, Does.Contain("2026-12-10T00:00:00Z"));
        }

        [TestCase("{\"ro_kind\":\"offer\"}")]
        [TestCase("{\"feature\":true}")]
        [TestCase("{\"feature\":\"one\",\"feature\":\"two\"}")]
        public void PayloadRejectsReservedAndNonStringData(string value) {
            var draft = Draft();
            draft.customData = value;
            Assert.Throws<ArgumentException>(() => draft.Preview(settings, DateTimeOffset.UnixEpoch));
        }

        [Test]
        public void BuildMetadataAndExportClearAnalyticsSuppressionWhenCloudIsDisabled() {
            settings.useAccentColor = true;
            var enabled = PushBuildSetup.Manifest(settings);
            Assert.That(enabled, Does.Contain("android.permission.POST_NOTIFICATIONS").And.Contain("com.riseon.notifications.cloud"));
            Assert.That(enabled, Does.Contain("@drawable/riseon_notification_small").And.Contain("@color/riseon_notifications_cloud_accent"));
            Assert.That(enabled, Does.Contain("firebase_analytics_collection_enabled\" android:value=\"false\""));
            Assert.That(enabled, Does.Contain(PushBuildSetup.ActivityMetadata).And.Contain("com.google.firebase.MessagingUnityPlayerActivity"));
            var export = XDocument.Parse("<manifest xmlns:android='http://schemas.android.com/apk/res/android'><application/></manifest>");
            PushAndroidExport.Merge(export, XElement.Parse(enabled));
            PushAndroidExport.Merge(export, XElement.Parse(enabled));
            Assert.That(export.Descendants("meta-data").Count(), Is.EqualTo(7));
            Assert.That(export.Descendants("meta-data").Single(node => (string)node.Attribute(XName.Get("name", "http://schemas.android.com/apk/res/android")) == "firebase_messaging_installation_id_enabled").Attribute(XName.Get("value", "http://schemas.android.com/apk/res/android")).Value, Is.EqualTo("true"));
            settings.enabledForGame = false;
            var disabled = PushBuildSetup.Manifest(settings);
            Assert.That(disabled, Does.Contain("firebase_messaging_auto_init_enabled").And.Not.Contain("firebase_analytics_collection_enabled").And.Not.Contain("firebase_messaging_installation_id_enabled"));
            PushAndroidExport.Merge(export, XElement.Parse(disabled));
            Assert.That(export.Descendants("meta-data").Count(), Is.EqualTo(1));
            Assert.That(export.Descendants("uses-permission").Count(), Is.EqualTo(1));
        }

        [TestCase(null, "com.google.firebase.MessagingUnityPlayerActivity")]
        [TestCase("com.game.CustomActivity", "com.game.CustomActivity")]
        [TestCase(".MainActivity", "com.game.MainActivity")]
        [TestCase("MainActivity", "com.game.MainActivity")]
        public void NotificationOpensUseTheDeclaredLauncher(string name, string expected) {
            var manifest = name == null ? null : "<manifest xmlns:android='http://schemas.android.com/apk/res/android' package='com.game'><application><activity android:name='" + name + "'><intent-filter><action android:name='android.intent.action.MAIN'/><category android:name='android.intent.category.LAUNCHER'/></intent-filter></activity><activity android:name='com.google.android.gms.common.api.GoogleApiActivity'/></application></manifest>";
            Assert.That(PushBuildSetup.AndroidActivity(manifest), Is.EqualTo(expected));
        }

        [Test]
        public void NotificationOpensResolveAliasesAndRejectAmbiguousOrDisabledLaunchers() {
            const string activity = "<activity-alias android:name='.Alias' android:targetActivity='.MainActivity'><intent-filter><action android:name='android.intent.action.MAIN'/><category android:name='android.intent.category.LAUNCHER'/></intent-filter></activity-alias>";
            const string prefix = "<manifest xmlns:android='http://schemas.android.com/apk/res/android' package='com.game'><application>";
            const string suffix = "</application></manifest>";
            Assert.That(PushBuildSetup.AndroidActivity(prefix + activity + suffix), Is.EqualTo("com.game.MainActivity"));
            Assert.Throws<FormatException>(() => PushBuildSetup.AndroidActivity(prefix + suffix));
            Assert.Throws<FormatException>(() => PushBuildSetup.AndroidActivity(prefix + activity + activity + suffix));
            Assert.Throws<FormatException>(() => PushBuildSetup.AndroidActivity(prefix + activity.Replace("android:name='.Alias'", "android:name='.Alias' android:enabled='false'") + suffix));
            Assert.Throws<FormatException>(() => PushBuildSetup.AndroidActivity(prefix.Replace(" package='com.game'", "") + activity + suffix));
            Assert.Throws<System.Xml.XmlException>(() => PushBuildSetup.AndroidActivity("<manifest>"));
        }

        [Test]
        public async Task PushBootDefaultsToBackgroundAndCanRetrySetupFailure() {
            var step = PushSdk.Boot;
            Assert.That(step.CreateDefaults().Background, Is.True);
            var result = await step.ExecuteAsync(null, default);
            Assert.That(result.Outcome, Is.EqualTo(BootOutcome.Failed));
            Assert.That(step.CanRetry, Is.True);
            Assert.That((await step.RecoverAsync(BootAction.Retry, null, default)).Outcome, Is.EqualTo(BootOutcome.Failed));
        }

        private PushSession Session(Func<NotificationPermissionResult> permission = null, Func<string, bool?> channel = null) =>
            new(settings, new PushInstallation(statePath), (_, _) => { },
                permission ?? (() => new NotificationPermissionResult(NotificationPermission.Allowed, "test")), channel, channel != null, "1.2.3");
        private static PushType Explicit(string id, string suffix) => new() { id = id, displayName = id, channelId = "game." + id, topicSuffix = suffix,
            requiresConsent = true, copyVersion = "v1" };
        private static PushMessage Message(Dictionary<string, string> data) => new(PushSource.Simulation, "test", "Title", "Body", DateTimeOffset.UtcNow, data);
        private static PushDraft Draft() => new() { typeId = "event", title = "Game update", body = "A summer update", campaign = "summer" };
    }
}