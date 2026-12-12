using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Propositions;
using UnityEngine;
using UnityEngine.TestTools;
namespace RiseOn.Notifications.Tests {
    public class NotificationSessionTests {
        private NotificationSettings settings;
        private NotificationDefinition type, other;
        private Store store;
        private Backend backend;
        private NotificationSession session;
        private DateTimeOffset now;
        private double elapsed;
        private TimeZoneInfo currentZone;
        private int zoneReads;
        [SetUp] public async Task SetUp() {
            now = new(2026, 12, 4, 22, 0, 0, TimeSpan.Zero); elapsed = 0; currentZone = TimeZoneInfo.Utc; zoneReads = 0;
            settings = ScriptableObject.CreateInstance<NotificationSettings>(); settings.autoRequestPermissionOnAppOpen = false;
            type = Definition("Energy"); other = Definition("Generic"); settings.definitions.AddRange(new[] { type, other });
            store = new(); backend = new(); session = NewSession(); await session.Initialize(); session.Complete();
        }
        [TearDown] public void TearDown() { LogAssert.ignoreFailingMessages = false; UnityEngine.Object.DestroyImmediate(settings); UnityEngine.Object.DestroyImmediate(type); UnityEngine.Object.DestroyImmediate(other); }
        private NotificationDefinition Definition(string key) { var value = ScriptableObject.CreateInstance<NotificationDefinition>(); value.guid = Guid.NewGuid().ToString("N"); value.key = key; value.content = new NotificationContentLiteral { variants = new() { new("Title", "Body", "en-US") } }; return value; }
        private NotificationSession NewSession() { return new(settings, store, backend, () => now, () => elapsed, () => { zoneReads++; return currentZone; }); }
        private NotificationRule Rule(IProposition condition = null, params double[] hours) { var rule = new NotificationRule { type = type, hours = hours.ToList(), condition = condition }; settings.rules.Add(rule); return rule; }
        private void Background() { elapsed += 60; session.Pause(true); }
        private static NativeOpen Open(NotificationDefinition type, string id) { return new() { native = "native-" + id, payload = NotificationPayload.Encode(new Occurrence { type = type.guid, id = id }) }; }
        [TestCase(NotificationPermission.Unknown)]
        [TestCase(NotificationPermission.Pending)]
        public void InconclusivePermissionReadKeepsPreviouslyScheduledReminder(NotificationPermission status) {
            session.SetReminder(type.Type, NotificationWhen.At(now.AddHours(1)), null, null);
            Background();
            var native = backend.pending.Keys.Single();
            backend.permission = status;
            session.SetReminder(type.Type, NotificationWhen.At(now.AddHours(2)), null, null);
            Assert.That(backend.pending.Keys, Is.EquivalentTo(new[] { native }));
            Assert.That(session.Snapshot.Results.Any(x => x.Outcome is NotificationOutcome.Failed && x.Operation is "Read permission"), Is.True);
            backend.permission = NotificationPermission.Denied;
            session.SetReminder(type.Type, NotificationWhen.At(now.AddHours(3)), null, null);
            Assert.That(backend.pending, Is.Empty);
        }

        [Test] public void NewTypesAreEnabledAndSetStoresWhileDenied() { backend.permission = NotificationPermission.Denied; Assert.That(session.GetEnabled(type.Type), Is.True); Assert.That(session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(2)), null, null).Outcome, Is.EqualTo(NotificationOutcome.Stored)); Assert.That(backend.pending, Is.Empty); Background(); Assert.That(session.Snapshot.Results.Any(x => x.Outcome is NotificationOutcome.PermissionNotAllowed), Is.True); Assert.That(store.value.desired.Count, Is.EqualTo(1)); }
        [Test] public async Task RestartRestoresWithoutSetAndResumeKeepsDesire() {
            session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(2)), null, null); var target = session.Snapshot.Reminders.Single().At;
            Background(); Assert.That(backend.pending.Count, Is.EqualTo(1)); session.Pause(false); Assert.That(backend.pending, Is.Empty); Assert.That(session.Snapshot.Reminders.Single().At, Is.EqualTo(target));
            session = NewSession(); await session.Initialize(); session.Complete(); Assert.That(session.Snapshot.Reminders.Single().At, Is.EqualTo(target)); Background(); Assert.That(backend.pending.Count, Is.EqualTo(1));
        }
        [Test] public void SameTypeUpsertAndRemovePreserveRulesAndPreferences() { Rule(null, 3); session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(1)), null, null); session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(2)), null, null); Assert.That(store.value.desired.Count, Is.EqualTo(1)); Background(); Assert.That(backend.pending.Count, Is.EqualTo(2)); session.RemoveReminder(type.Type); Assert.That(backend.pending.Count, Is.EqualTo(1)); Assert.That(session.GetEnabled(type.Type), Is.True); Assert.That(settings.rules.Count, Is.EqualTo(1)); }
        [Test] public void DisabledCancelsOnlyTypeAndKeepsDesired() { session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(2)), null, null); session.SetReminder(other.Type, NotificationWhen.After(TimeSpan.FromHours(3)), null, null); Background(); session.SetEnabled(type.Type, false); Assert.That(backend.pending.Count, Is.EqualTo(1)); Assert.That(store.value.desired.Count, Is.EqualTo(2)); Assert.That(backend.requests, Is.Zero); }
        [Test] public void FocusOnlyDoesNotSubmitAndPauseDeduplicates() { session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(1)), null, null); session.Focus(false); session.Focus(true); Assert.That(backend.pending.Count, Is.Zero); Background(); var submits = backend.submits; session.Pause(true); Assert.That(backend.submits, Is.EqualTo(submits)); session.Pause(false); Assert.That(backend.pending, Is.Empty); }
        [Test] public void MinimumSessionUsesUnscaledElapsed() { settings.minimumSessionDuration = 30; session.Pause(true); Assert.That(backend.submits, Is.Zero); session.Pause(false); elapsed += 31; session.Pause(true); Assert.That(backend.submits, Is.Zero); Rule(null, 2); session.Pause(false); elapsed += 31; session.Pause(true); Assert.That(backend.submits, Is.EqualTo(1)); }
        [Test] public void ConditionsOncePerRuleAndReevaluateWithoutFilteringDesired() { var leaf = new Leaf { value = false }; Rule(leaf, 1, 2, 3); session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(4)), null, null); Background(); Assert.That(leaf.calls, Is.EqualTo(1)); Assert.That(backend.pending.Count, Is.EqualTo(1)); Assert.That(session.Snapshot.Conditions.Single().Result, Is.EqualTo(NotificationCondition.ConditionFalse)); session.Pause(false); leaf.value = true; Background(); Assert.That(leaf.calls, Is.EqualTo(2)); Assert.That(backend.pending.Count, Is.EqualTo(4)); }
        [Test] public void ConditionExceptionRetainsRuleAndOtherSourcesContinue() { var error = new InvalidOperationException("state not ready"); Rule(new Leaf { error = error }, 1, 2); Rule(null, 4); LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("state not ready")); Background(); Assert.That(session.Snapshot.Conditions.First().Error, Is.SameAs(error)); Assert.That(session.Snapshot.Conditions.First().Result, Is.EqualTo(NotificationCondition.ConditionFailed)); Assert.That(backend.pending.Count, Is.EqualTo(1)); }
        [Test] public void ForeignPendingAndDeliveredSurvivePackCleanup() { backend.pending["foreign"] = "foreign"; backend.delivered.Add("foreign"); session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(1)), null, null); Background(); var own = store.value.owned.Last().native; backend.delivered.Add(own); session.Pause(false); Assert.That(backend.pending.Keys, Is.EquivalentTo(new[] { "foreign" })); Assert.That(backend.delivered, Is.EquivalentTo(new[] { "foreign" })); }
        [Test] public void Capacity65RejectsBeforeAnyNativeMutation() { backend.foreign = 64; Rule(null, 2); Background(); Assert.That(backend.submits, Is.Zero); Assert.That(backend.cancels, Is.Zero); Assert.That(session.Snapshot.Results.Any(x => x.Outcome is NotificationOutcome.CapacityExceeded), Is.True); }
        [Test] public void Capacity64SucceedsAndIdsExcludeMinusOne() { backend.foreign = 63; Rule(null, 2); Background(); Assert.That(backend.submits, Is.EqualTo(1)); Assert.That(int.Parse(store.value.owned.Single().native), Is.LessThan(-1)); }
        [Test] public void PastDueAndInvalidExpiryLeaveOldEntry() { session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(2)), null, null); Assert.That(session.SetReminder(type.Type, NotificationWhen.At(now.AddSeconds(-1)), null, null).Outcome, Is.EqualTo(NotificationOutcome.PastDue)); Assert.That(session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(2)), null, now.AddHours(1)).Outcome, Is.EqualTo(NotificationOutcome.InvalidPlan)); Assert.That(store.value.desired.Count, Is.EqualTo(1)); }
        [Test] public async Task ExpiredEntriesAreNotReplayedAfterRestart() { session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(1)), null, now.AddHours(2)); now += TimeSpan.FromHours(3); session = NewSession(); await session.Initialize(); session.Complete(); Assert.That(session.Snapshot.Reminders, Is.Empty); Background(); Assert.That(backend.pending, Is.Empty); }
        [Test] public void FailedPersistDoesNotReturnStoredOrChangeDesired() { store.fail = true; LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("disk unavailable")); var result = session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(2)), null, null); Assert.That(result.Outcome, Is.EqualTo(NotificationOutcome.Failed)); Assert.That(result.Error, Is.TypeOf<IOException>()); Assert.That(session.Snapshot.Reminders, Is.Empty); }
        [Test] public async Task CorruptStorageDoesNotResetAndBootInitializeThrows() { store.loadError = new InvalidDataException("corrupt ledger"); session = NewSession(); Assert.ThrowsAsync<InvalidDataException>(async () => await session.Initialize()); Assert.That(session.Ready, Is.False); await Task.CompletedTask; }
        [Test] public void ReserveBeforeSubmitAndPartialFailureRemainCancelable() { backend.submitErrorAt = 2; Rule(null, 1, 2, 3); LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("native enqueue failed")); Background(); Assert.That(store.value.owned.Count, Is.EqualTo(3)); Assert.That(store.value.owned.Count(x => x.requested), Is.EqualTo(1)); session.Pause(false); Assert.That(backend.pending, Is.Empty); Assert.That(store.value.owned.All(x => !x.pending), Is.True); }
        [Test] public async Task StickyPendingSurvivesRestartAndLateSubscribeIsSynchronousFifo() { var a = Guid.NewGuid().ToString("N"); var b = Guid.NewGuid().ToString("N"); session.Capture(Open(type, a)); session.Capture(Open(other, b)); session.ClearDelivered(null); session.RemoveReminder(type.Type); session.SetEnabled(type.Type, false); session = NewSession(); await session.Initialize(); session.Complete(); var received = new List<string>(); session.Subscribe(x => received.Add(x.Occurrence)); Assert.That(received, Is.EqualTo(new[] { a, b })); Assert.That(store.value.opens, Is.Empty); }
        [Test] public async Task DedupAThenBThenAAcrossRestartAndResubscribe() { var a = Guid.NewGuid().ToString("N"); var b = Guid.NewGuid().ToString("N"); var count = 0; Action<NotificationOpenContext> handler = _ => count++; session.Subscribe(handler); session.Capture(Open(type, a)); session.Capture(Open(type, b)); session.Capture(Open(type, a)); session.Unsubscribe(handler); session.Subscribe(handler); Assert.That(count, Is.EqualTo(2)); session = NewSession(); await session.Initialize(); session.Complete(); session.Subscribe(handler); session.Capture(Open(type, a)); Assert.That(count, Is.EqualTo(2)); }
        [Test] public async Task BeforeReadyListenerWaitsAndLateAsyncResponseDispatches() { session = NewSession(); var count = 0; session.Subscribe(_ => count++); await session.Initialize(); session.Capture(Open(type, Guid.NewGuid().ToString("N"))); Assert.That(count, Is.Zero); session.Complete(); Assert.That(count, Is.EqualTo(1)); backend.query = new(); session.Pause(true); session.Pause(false); Assert.That(count, Is.EqualTo(1)); backend.query.SetResult(Open(type, Guid.NewGuid().ToString("N"))); await Task.Yield(); Assert.That(count, Is.EqualTo(2)); }
        [Test] public void RemoteResponsesWaitForCloudAndKeepLocalOpensSeparate() {
            NotificationRemoteResponses.Reset();
            try {
                var data = new Dictionary<string, string> { ["ro_v"] = "1" };
                var a = new NativeOpen { remote = new RemoteNotificationResponse("first", "Title", "Body", data) };
                var b = new NativeOpen { remote = new RemoteNotificationResponse("second", "Title", "Body", data) };
                Assert.That(session.Capture(a), Is.True);
                Assert.That(session.Capture(b), Is.True);
                Assert.That(session.Capture(a), Is.True);
                Assert.That(session.Snapshot.PendingOpens, Is.Empty);
                var seen = new List<string>();
                NotificationRemoteResponses.Opened += value => seen.Add(value.Id);
                Assert.That(seen, Is.EqualTo(new[] { "first", "second" }));
            } finally { NotificationRemoteResponses.Reset(); }
        }

        [Test] public void SnapshotNeverConsumesPending() { session.Capture(Open(type, Guid.NewGuid().ToString("N"))); var a = session.Snapshot; var b = session.Snapshot; Assert.That(a.PendingOpens.Count, Is.EqualTo(1)); Assert.That(b.PendingOpens.Count, Is.EqualTo(1)); }
        [Test] public void MulticastExceptionAndReentrantSubscriptionDoNotReplayCurrent() { var calls = new List<string>(); Action<NotificationOpenContext> added = _ => calls.Add("added"); session.Subscribe(_ => { calls.Add("first"); session.Subscribe(added); throw new InvalidOperationException("handler failed"); }); session.Subscribe(_ => calls.Add("second")); LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("handler failed")); session.Capture(Open(type, Guid.NewGuid().ToString("N"))); Assert.That(calls, Is.EqualTo(new[] { "first", "second" })); Assert.That(store.value.dispatched.Count, Is.EqualTo(1)); var diagnostic = session.Snapshot.Results.Single(x => x.Operation.StartsWith("Opened handler subscriber", StringComparison.Ordinal)); Assert.That(diagnostic.Operation, Is.EqualTo("Opened handler subscriber 1/2")); Assert.That(diagnostic.Error.Message, Is.EqualTo("handler failed")); Assert.That(diagnostic.Error.StackTrace, Is.Not.Empty); Assert.That(diagnostic.Source, Is.EqualTo(store.value.dispatched[0])); }
        [Test] public async Task FailedDispatchCommitBlocksInSessionAndDocumentsCrashReplayWindow() { var id = Guid.NewGuid().ToString("N"); var calls = 0; Action<NotificationOpenContext> handler = _ => { calls++; store.fail = true; }; session.Subscribe(handler); LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("disk unavailable")); session.Capture(Open(type, id)); store.fail = false; session.Unsubscribe(handler); session.Subscribe(_ => calls++); Assert.That(calls, Is.EqualTo(1)); Assert.That(store.value.opens.Count, Is.EqualTo(1)); session = NewSession(); await session.Initialize(); session.Complete(); session.Subscribe(_ => calls++); Assert.That(calls, Is.EqualTo(2), "A crash before commit can replay; exactly-once across this boundary is not claimed."); }
        [Test] public async Task FailedCapturePersistPreventsCleanup() { session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(2)), null, null); Background(); backend.query = new(); session.Pause(false); store.fail = true; LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("disk unavailable")); backend.query.SetResult(Open(type, Guid.NewGuid().ToString("N"))); await Task.Yield(); Assert.That(backend.pending.Count, Is.EqualTo(1)); }
        [Test] public async Task AutoPermissionOnceAfterReadyAndConcurrentRequestsShareTask() { settings.autoRequestPermissionOnAppOpen = true; backend.request = new(); session = NewSession(); await session.Initialize(); Assert.That(backend.requests, Is.Zero); session.Complete(); Assert.That(backend.requests, Is.EqualTo(1)); var a = session.RequestPermission(); var b = session.RequestPermission(); Assert.That(a, Is.SameAs(b)); backend.request.SetResult(new(NotificationPermission.Denied, "Denied")); await a; session.Focus(true); session.Pause(true); session.Pause(false); Assert.That(backend.requests, Is.EqualTo(1)); Assert.That(session.GetEnabled(type.Type), Is.True); }
        [Test] public void ToggleOffNeverRequestsFromMutationsAndPause() { session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(1)), null, null); session.SetEnabled(type.Type, false); session.SetEnabled(type.Type, true); Background(); session.Pause(false); Assert.That(backend.requests, Is.Zero); }
        [Test] public async Task WrongThreadIsProgrammingError() { var error = await Task.Run(() => { try { session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(1)), null, null); return null; } catch (Exception exception) { return exception; } }); Assert.That(error, Is.TypeOf<InvalidOperationException>()); }
        [Test] public void InvalidPayloadNeverBecomesAnOpen() { session.Capture(new NativeOpen { payload = "foreign data" }); Assert.That(session.Snapshot.PendingOpens, Is.Empty); LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("UnsupportedPayload")); Assert.That(session.Capture(new NativeOpen { payload = "{\"owner\":\"com.riseon.notifications\",\"version\":2}" }), Is.False); Assert.That(session.Snapshot.PendingOpens, Is.Empty); }
        [Test] public void CalendarDayPlusTwoDiffersFrom48HoursAndWrapsSlots() { var rule = new NotificationRule { kind = NotificationRuleKind.CalendarDay, days = 2, slotMinutes = new() { 540, 720, 1260 } }; var at = rule.Resolve(now, TimeZoneInfo.Utc).Single(); Assert.That(at, Is.EqualTo(new DateTimeOffset(2026, 12, 6, 9, 0, 0, TimeSpan.Zero))); Assert.That((at - now).TotalHours, Is.EqualTo(35)); }
        [Test] public async Task NewBackgroundUsesChangedZoneButStoredLocalReminderKeepsItsInstant() {
            settings.rules.Add(new() { type = other, kind = NotificationRuleKind.CalendarDay, days = 2, slotMinutes = new() { 540 } });
            settings.rules.Add(new() { type = other, kind = NotificationRuleKind.CalendarDay, days = 3, slotMinutes = new() { 720 } });
            session.SetReminder(type.Type, NotificationWhen.Local(new DateTime(2026, 12, 7), TimeSpan.FromHours(9)), null, null);
            var saved = session.Snapshot.Reminders.Single().At;
            session.SetReminder(other.Type, NotificationWhen.After(TimeSpan.FromHours(1)), null, null);
            session.SetReminder(other.Type, NotificationWhen.At(saved), null, null); session.RemoveReminder(other.Type);
            Assert.That(zoneReads, Is.EqualTo(1)); Background(); Assert.That(zoneReads, Is.EqualTo(2));
            var oldRule = store.value.owned.First(x => x.source is not "Desired").at;
            session.Pause(false); currentZone = TimeZoneInfo.CreateCustomTimeZone("Test +07", TimeSpan.FromHours(7), "Test +07", "Test +07");
            session = NewSession(); await session.Initialize(); session.Complete(); Background();
            Assert.That(zoneReads, Is.EqualTo(3)); Assert.That(session.Snapshot.Reminders.Single().At, Is.EqualTo(saved));
            Assert.That(store.value.owned.Last(x => x.source is "Desired").at, Is.EqualTo(saved.ToUnixTimeMilliseconds()));
            Assert.That(store.value.owned.First(x => x.pending && x.source is not "Desired").at, Is.Not.EqualTo(oldRule));
            Assert.That(DateTimeOffset.FromUnixTimeMilliseconds(store.value.owned.First(x => x.pending && x.source is not "Desired").at), Is.EqualTo(new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.FromHours(7))));
        }
        [Test] public void TwoDailySlotsPlusD3D7AndHeartMakeFive() { settings.rules.Add(new() { type = other, kind = NotificationRuleKind.DailySlots, slotMinutes = new() { 720, 1200 }, count = 2, minimumLeadHours = 4 }); settings.rules.Add(new() { type = other, kind = NotificationRuleKind.CalendarDay, days = 3, slotMinutes = new() { 1200 } }); settings.rules.Add(new() { type = other, kind = NotificationRuleKind.CalendarDay, days = 7, slotMinutes = new() { 720 } }); session.SetReminder(type.Type, NotificationWhen.After(TimeSpan.FromHours(1)), null, null); Background(); Assert.That(backend.pending.Count, Is.EqualTo(5)); }
        [Test] public void DstGapAndAmbiguityRejectInsteadOfMoving() { var zone = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time"); Assert.Throws<ArgumentException>(() => NotificationWhen.Local(new DateTime(2026, 3, 8), TimeSpan.FromHours(2.5)).Resolve(now, zone)); Assert.Throws<ArgumentException>(() => NotificationWhen.Local(new DateTime(2026, 11, 1), TimeSpan.FromHours(1.5)).Resolve(now, zone)); }
        [Test] public async Task RetiredDefinitionRemovesOnlyItsDesiredEntryAndKeepsOtherSources() { session.SetReminder(type.Type, NotificationWhen.At(now.AddHours(1)), null, null); session.SetReminder(other.Type, NotificationWhen.At(now.AddHours(2)), null, null); session.SetEnabled(type.Type, false); settings.definitions.Remove(type); session = NewSession(); await session.Initialize(); session.Complete(); Assert.That(session.Snapshot.Reminders.Single().Type, Is.EqualTo(other.Type)); Assert.That(store.value.preferences.Single().type, Is.EqualTo(type.guid)); Background(); Assert.That(backend.pending.Count, Is.EqualTo(1)); }
        [Test] public async Task UnsupportedOpenDoesNotBlockReadinessOrEraseNativeEvidence() { session.SetReminder(type.Type, NotificationWhen.At(now.AddHours(1)), null, null); Background(); var native = store.value.owned.Single().native; backend.query = new(); backend.query.SetResult(new NativeOpen { native = native, payload = "{\"owner\":\"com.riseon.notifications\",\"version\":9}" }); backend.delivered.Add(native); session = NewSession(); LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("UnsupportedPayload")); await session.Initialize(); session.Complete(); Assert.That(session.Ready, Is.True); Assert.That(session.Snapshot.PendingOpens, Is.Empty); Assert.That(backend.delivered.Contains(native), Is.True); Assert.That(session.Snapshot.Results.Any(x => x.Operation.Contains("native evidence retained")), Is.True); }
        [Test] public async Task RetiredPendingOpenIsDiagnosedAndKeptWithoutRouting() { session.Capture(Open(type, Guid.NewGuid().ToString("N"))); settings.definitions.Remove(type); session = NewSession(); await session.Initialize(); session.Complete(); var count = 0; session.Subscribe(_ => count++); Assert.That(count, Is.Zero); Assert.That(session.Snapshot.PendingOpens.Single().Status, Is.EqualTo(NotificationOpenStatus.UnknownDefinition)); Assert.That(store.value.opens.Count, Is.EqualTo(1)); }
        [Test] public void ShortSessionDoesNotBecomeEligibleWhileBackgrounded() { settings.minimumSessionDuration = 30; elapsed += 5; session.Pause(true); elapsed += 100; session.SetReminder(type.Type, NotificationWhen.At(now.AddHours(1)), null, null); Assert.That(backend.submits, Is.Zero); }
        [Test] public void IdenticalAbsoluteReminderIsUnchanged() { var when = NotificationWhen.At(now.AddHours(1)); Assert.That(session.SetReminder(type.Type, when, null, null).Outcome, Is.EqualTo(NotificationOutcome.Stored)); Assert.That(session.SetReminder(type.Type, when, null, null).Outcome, Is.EqualTo(NotificationOutcome.Unchanged)); }
        [Test] public async Task ContentOverrideSurvivesLedgerSerialization() { session.SetReminder(type.Type, NotificationWhen.At(now.AddHours(1)), new NotificationContent("Override title", "Override body", "vi"), null); session = NewSession(); await session.Initialize(); session.Complete(); Assert.That(session.Snapshot.Reminders.Single().Content.Body, Is.EqualTo("Override body")); Background(); Assert.That(session.Snapshot.Owned.Last().Content.Body, Is.EqualTo("Override body")); }
        [Test] public void ConditionCanNotReenterMutationHalfPlan() { var leaf = new Reentrant { callback = () => session.SetEnabled(type.Type, false) }; Rule(leaf, 2); LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("cannot reenter")); Background(); Assert.That(session.Snapshot.Conditions.Single().Result, Is.EqualTo(NotificationCondition.ConditionFailed)); Assert.That(session.GetEnabled(type.Type), Is.True); }
        [Test] public async Task InitialBackgroundWaitsForForegroundBeforeAutoPermission() { settings.autoRequestPermissionOnAppOpen = true; session = NewSession(); await session.Initialize(); session.SetInitialBackground(true); session.Complete(); Assert.That(backend.requests, Is.Zero); session.Pause(false); Assert.That(backend.requests, Is.EqualTo(1)); }
        [TestCase(14, 0, true, true, 0)]
        [TestCase(20, 0, true, true, 1)]
        [TestCase(15, 0, true, true, 1)]
        [TestCase(14, 0, false, true, 1)]
        [TestCase(14, 0, false, false, 0)]
        [TestCase(20, 0, false, false, 0)]
        [TestCase(20, -10, true, true, 1)]
        public void DailyTargetUsesResolvedDateInsteadOfTodaysCompletion(int localHour, int offsetHours, bool completedToday, bool ready, int expected) {
            currentZone = TimeZoneInfo.CreateCustomTimeZone("Target zone " + offsetHours, TimeSpan.FromHours(offsetHours), "Target zone", "Target zone");
            var capturedZone = currentZone;
            now = new DateTimeOffset(2026, 12, 12, localHour, 0, 0, capturedZone.BaseUtcOffset);
            var today = now.Date; var legacy = new Leaf { value = true };
            var target = new TargetLeaf { evaluate = context => ready && (!completedToday || context.LocalTime.Date != today) };
            var rule = new NotificationRule { type = type, kind = NotificationRuleKind.DailySlots, slotMinutes = new() { 900 }, count = 1, condition = legacy, targetCondition = target };
            settings.rules.Add(rule);
            // Reproduce the existing game contract: a parameterless "not done today" leaf suppresses tomorrow too.
            rule.targetCondition = null; legacy.value = ready && !completedToday;
            Background(); Assert.That(backend.pending.Count, Is.EqualTo(ready && !completedToday ? 1 : 0));
            session.Pause(false); legacy.calls = 0; legacy.value = true; rule.targetCondition = target;
            var beforeReads = zoneReads;
            Background();
            var at = new DateTimeOffset(2026, 12, localHour < 15 ? 12 : 13, 15, 0, 0, capturedZone.BaseUtcOffset);
            Assert.That(legacy.calls, Is.EqualTo(1)); Assert.That(target.seen.Count, Is.EqualTo(1));
            Assert.That(zoneReads - beforeReads, Is.EqualTo(1));
            var context = target.seen.Single(); Assert.That(context.Rule, Is.EqualTo(rule.id)); Assert.That(context.Type, Is.EqualTo(type.Type));
            Assert.That(context.TimeZone, Is.SameAs(capturedZone)); Assert.That(context.At, Is.EqualTo(at)); Assert.That(context.LocalTime, Is.EqualTo(TimeZoneInfo.ConvertTime(at, capturedZone)));
            if (offsetHours == -10) Assert.That(context.At.UtcDateTime.Date, Is.Not.EqualTo(context.LocalTime.Date));
            Assert.That(backend.pending.Count, Is.EqualTo(expected));
            Assert.That(session.Snapshot.Conditions.Single().Result, Is.EqualTo(NotificationCondition.ConditionTrue));
            var observation = session.Snapshot.TargetConditions.Single(); Assert.That(observation.Target, Is.SameAs(context));
            Assert.That(observation.Result, Is.EqualTo(expected == 1 ? NotificationCondition.ConditionTrue : NotificationCondition.ConditionFalse));
            if (expected == 1) Assert.That(session.Snapshot.Owned.Single(x => x.Pending).At, Is.EqualTo(context.At));
        }
        [TestCase(false)] [TestCase(true)]
        public void TargetFailuresAndFalseExcludeOnlyTheirCandidateWithoutBackfill(bool reenter) {
            var legacy = new Leaf { value = true };
            var target = new TargetLeaf { evaluate = context => {
                var hour = (context.At - now).TotalHours;
                if (hour == 1) { if (reenter) session.SetEnabled(type.Type, false); throw new InvalidOperationException("target state not ready"); }
                return hour != 2;
            } };
            var rule = Rule(legacy, 1, 2, 3); rule.targetCondition = target;
            var otherTarget = new TargetLeaf { evaluate = _ => true }; var otherRule = Rule(null, 4); otherRule.targetCondition = otherTarget;
            var blocked = new TargetLeaf { evaluate = _ => throw new InvalidOperationException("must not evaluate") }; Rule(new Leaf { value = false }, 5).targetCondition = blocked;
            session.SetReminder(type.Type, NotificationWhen.At(now.AddHours(6)), null, null);
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(reenter ? "cannot reenter" : "target state not ready"));
            Background();
            Assert.That(legacy.calls, Is.EqualTo(1)); Assert.That(target.seen.Count, Is.EqualTo(3)); Assert.That(otherTarget.seen.Count, Is.EqualTo(1)); Assert.That(blocked.seen, Is.Empty);
            Assert.That(target.seen.Distinct().Count(), Is.EqualTo(3));
            Assert.That(session.Snapshot.TargetConditions.Select(x => x.Result), Is.EqualTo(new[] { NotificationCondition.ConditionFailed, NotificationCondition.ConditionFalse, NotificationCondition.ConditionTrue, NotificationCondition.ConditionTrue }));
            Assert.That(session.Snapshot.Owned.Where(x => x.Pending).Select(x => x.At), Is.EquivalentTo(new[] { now.AddHours(3), now.AddHours(4), now.AddHours(6) }));
            var diagnostic = session.Snapshot.Results.Single(x => x.Operation == "Target condition"); Assert.That(diagnostic.Source, Does.Contain(rule.id).And.Contain(target.seen[0].At.ToString("O")));
            Assert.That(session.Snapshot.Reminders.Count, Is.EqualTo(1)); Assert.That(session.GetEnabled(type.Type), Is.True);
            var frozen = session.Snapshot.TargetConditions; session.Pause(false);
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(reenter ? "cannot reenter" : "target state not ready")); Background();
            Assert.That(frozen.Count, Is.EqualTo(4), "Snapshots do not share the next plan observation list.");
        }
        private sealed class TargetLeaf : INotificationTargetCondition {
            internal Func<NotificationTargetContext, bool> evaluate;
            internal readonly List<NotificationTargetContext> seen = new();
            public bool Evaluate(NotificationTargetContext target) { seen.Add(target); return evaluate(target); }
        }
        [Serializable] private sealed class Reentrant : Proposition { internal Action callback; public override bool Evaluate() { callback(); return true; } }
        [Serializable] private sealed class Leaf : Proposition { internal bool value; internal int calls; internal Exception error; public override bool Evaluate() { calls++; if (error != null) throw error; return value; } }
        private sealed class Store : INotificationStore { internal NotificationLedger value = new(); internal bool fail; internal Exception loadError; public NotificationLedger Load() { if (loadError != null) throw loadError; return value.Copy(); } public void Save(NotificationLedger next) { if (fail) throw new IOException("disk unavailable"); value = next.Copy(); } }
        private sealed class Backend : INotificationBackend {
            internal readonly Dictionary<string, string> pending = new(); internal readonly HashSet<string> delivered = new();
            internal NotificationPermission permission = NotificationPermission.Allowed; internal int requests, submits, cancels, foreign, submitErrorAt;
            internal TaskCompletionSource<NotificationPermissionResult> request; internal TaskCompletionSource<NativeOpen> query;
            public NotificationSource Source => NotificationSource.Simulation;
            public void Initialize(NotificationSettings settings) { }
            public NotificationPermissionResult ReadPermission() { return new(permission, "Test " + permission, true); }
            public Task<NotificationPermissionResult> Request() { requests++; return request?.Task ?? Task.FromResult(ReadPermission()); }
            public Task<NativeOpen> QueryOpen() { return query?.Task ?? Task.FromResult<NativeOpen>(null); }
            public void Submit(Occurrence value, string payload) { if (++submits == submitErrorAt) throw new InvalidOperationException("native enqueue failed"); pending[value.native] = payload; }
            public void CancelPending(string id) { cancels++; pending.Remove(id); }
            public void ClearDelivered(string id) { delivered.Remove(id); }
            public int ForeignPending(IReadOnlyCollection<string> own) { return foreign; }
            public bool? ObservedPending(string id) { return pending.ContainsKey(id); }
            public void OpenSettings() { }
        }
    }
}