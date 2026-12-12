using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace RiseOn.Notifications {
    internal sealed class NotificationSession {
        private readonly NotificationSettings settings;
        private readonly INotificationStore store;
        private readonly INotificationBackend backend;
        private readonly Func<DateTimeOffset> clock;
        private readonly Func<double> elapsed;
        private readonly Func<TimeZoneInfo> zone;
        private readonly int thread;
        private NotificationLedger ledger;
        private Action<NotificationOpenContext> handlers;
        private bool busy, dispatching, autoRequested;
        private readonly HashSet<string> dispatchedInMemory = new();
        private readonly List<NotificationRuleObservation> conditions = new();
        private readonly List<NotificationResult> results = new();
        private readonly List<NotificationTargetObservation> targetConditions = new();
        private Task<NotificationPermissionResult> request;
        private Task foregroundQuery;
        private NotificationPermissionResult permission = new(NotificationPermission.Unknown, "Not observed");
        private double activeSince, sessionDuration;
        private readonly Func<bool> bootReady;
        private bool initialized, completed;
        internal bool Ready => initialized && (completed || bootReady?.Invoke() is true);
        internal bool Background { get; private set; }
        internal NotificationSession(NotificationSettings settings, INotificationStore store, INotificationBackend backend, Func<DateTimeOffset> clock, Func<double> elapsed, Func<TimeZoneInfo> zone, Func<bool> bootReady = null) {
            this.settings = settings; this.store = store; this.backend = backend; this.clock = clock; this.elapsed = elapsed; this.zone = zone;
            this.bootReady = bootReady; thread = Thread.CurrentThread.ManagedThreadId;
        }
        internal async Task Initialize() {
            CheckThread(); ledger = store.Load(); ledger.Validate(); backend.Initialize(settings);
            if (await Capture()) Cleanup(null, true); Prune(); permission = backend.ReadPermission(); activeSince = elapsed(); initialized = true;
            foreach (var item in ledger.opens.Where(x => !settings.definitions.Any(definition => definition.guid == x.type))) Add(NotificationOutcome.InvalidPlan, "Pending open has UnknownDefinition; inbox retained without dispatch", source: item.id);
        }
        internal void SetInitialBackground(bool paused) { CheckThread(); if (completed) throw new InvalidOperationException("Initial lifecycle state is already set."); Background = paused; }
        internal void Complete() { CheckThread(); completed = true; Dispatch(); NotificationSdk.NotifyPermissionObserved(permission); AutoRequest(); }
        internal void Subscribe(Action<NotificationOpenContext> value) { CheckThread(); handlers += value; if (Ready) Dispatch(); }
        internal void Unsubscribe(Action<NotificationOpenContext> value) { CheckThread(); handlers -= value; }
        internal NotificationSnapshot Snapshot {
            get {
                CheckThread();
                return new(Ready, backend.Source, permission,
                    Array.AsReadOnly(ledger?.desired.Select(x => new NotificationReminderSnapshot(x)).ToArray() ?? Array.Empty<NotificationReminderSnapshot>()),
                    Array.AsReadOnly(ledger?.owned.Select(x => new NotificationOccurrenceSnapshot(x)).ToArray() ?? Array.Empty<NotificationOccurrenceSnapshot>()),
                    Array.AsReadOnly(ledger?.opens.Select(x => new NotificationOpenContext(x.type, x.id, x.native, x.source, x.observed, settings.definitions.Any(definition => definition.guid == x.type) ? NotificationOpenStatus.Valid : NotificationOpenStatus.UnknownDefinition)).ToArray() ?? Array.Empty<NotificationOpenContext>()),
                    Array.AsReadOnly(conditions.ToArray()), Array.AsReadOnly(results.ToArray()), handlers?.GetInvocationList().Length ?? 0,
                    new System.Collections.ObjectModel.ReadOnlyDictionary<NotificationType, bool>(settings.definitions.ToDictionary(x => x.Type, x => Enabled(x.guid))), Array.AsReadOnly(targetConditions.ToArray()));
            }
        }
        internal void CheckThread() { if (Thread.CurrentThread.ManagedThreadId != thread) throw new InvalidOperationException("Notifications API must run on the Unity thread."); }
        private void Check() { CheckThread(); if (!Ready) throw new InvalidOperationException("Notifications Boot is not ready."); if (busy) throw new InvalidOperationException("A Notifications mutation cannot reenter plan construction/submission."); }
        private NotificationDefinition Definition(NotificationType type) { return settings.definitions.FirstOrDefault(x => x.guid == type.Id) ?? throw new ArgumentException("Unknown notification type: " + type); }
        private bool Enabled(string type) { return ledger?.preferences.FirstOrDefault(x => x.type == type)?.enabled ?? true; }
        internal bool GetEnabled(NotificationType type) { Check(); Definition(type); return Enabled(type.Id); }
        private void Commit(NotificationLedger next) { store.Save(next); ledger = next; }
        internal NotificationResult SetEnabled(NotificationType type, bool enabled) {
            Check(); Definition(type);
            return Mutation("Set enabled", () => {
                if (Enabled(type.Id) == enabled) return NotificationOutcome.Unchanged;
                var next = ledger.Copy(); next.preferences.RemoveAll(x => x.type == type.Id); next.preferences.Add(new Preference { type = type.Id, enabled = enabled }); Commit(next);
                if (!enabled) Cleanup(type.Id, false);
                else if (Background) Rebuild();
                return NotificationOutcome.Stored;
            });
        }
        internal NotificationResult SetReminder(NotificationType type, NotificationWhen when, NotificationContent content, DateTimeOffset? expires) {
            Check(); Definition(type);
            return Mutation("Set reminder", () => {
                DateTimeOffset at;
                try { at = when.Resolve(clock(), when.IsLocal ? zone() : TimeZoneInfo.Utc); } catch (ArgumentException error) { return Add(NotificationOutcome.InvalidPlan, "Set reminder", error).Outcome; }
                if (at <= clock() || expires.HasValue && expires <= clock()) return NotificationOutcome.PastDue;
                if (expires.HasValue && at >= expires.Value) return NotificationOutcome.InvalidPlan;
                try { content?.Validate(); } catch (Exception error) { return Add(NotificationOutcome.InvalidContent, "Set reminder", error).Outcome; }
                var value = new Desired { type = type.Id, at = at.ToUnixTimeMilliseconds(), expiry = expires?.ToUnixTimeMilliseconds() ?? 0, content = content, hasOverride = content != null, original = when.Original };
                var old = ledger.desired.FirstOrDefault(x => x.type == type.Id);
                if (old != null && old.at == value.at && old.expiry == value.expiry && old.original == value.original && old.hasOverride == value.hasOverride && (!value.hasOverride || UnityEngine.JsonUtility.ToJson(old.content) == UnityEngine.JsonUtility.ToJson(value.content))) return NotificationOutcome.Unchanged;
                var next = ledger.Copy(); next.desired.RemoveAll(x => x.type == type.Id); next.desired.Add(value); Commit(next);
                if (Background) Rebuild(); return NotificationOutcome.Stored;
            });
        }
        internal NotificationResult RemoveReminder(NotificationType type) {
            Check(); Definition(type);
            return Mutation("Remove reminder", () => {
                var next = ledger.Copy(); var count = next.desired.RemoveAll(x => x.type == type.Id); if (count > 0) Commit(next);
                Cleanup(type.Id, false, "Desired"); return count is 0 ? NotificationOutcome.Unchanged : NotificationOutcome.Removed;
            });
        }
        internal NotificationResult ClearDelivered(NotificationType? type) {
            Check(); if (type.HasValue) Definition(type.Value);
            return Mutation("Clear delivered", () => { foreach (var item in ledger.owned.Where(x => !type.HasValue || x.type == type.Value.Id)) backend.ClearDelivered(item.native); return NotificationOutcome.Removed; });
        }
        private NotificationResult Mutation(string operation, Func<NotificationOutcome> action) {
            busy = true; results.RemoveAll(x => x.Error == null);
            try { return Add(action(), operation); } catch (Exception error) { return Add(NotificationOutcome.Failed, operation, error); }
            finally { busy = false; }
        }
        private NotificationResult Add(NotificationOutcome outcome, string operation, Exception error = null, string source = null) {
            if (error != null) results.RemoveAll(x => x.Error != null && x.Operation == operation && x.Source == source);
            var result = new NotificationResult(outcome, operation, error, source); results.Add(result);
            if (error != null) UnityEngine.Debug.LogException(error);
            return result;
        }
        private void Prune() {
            var now = clock().ToUnixTimeMilliseconds(); var next = ledger.Copy();
            var retired = next.desired.Where(x => !settings.definitions.Any(definition => definition.guid == x.type)).ToArray();
            foreach (var entry in retired) next.desired.Remove(entry);
            var expired = next.desired.RemoveAll(x => x.at <= now || x.expiry is not 0 && x.expiry <= now);
            if (retired.Length + expired > 0) Commit(next);
            foreach (var entry in retired) Add(NotificationOutcome.Removed, "Definition removed from applied catalog", source: entry.type);
        }
        internal void Pause(bool paused) {
            CheckThread(); if (!Ready || Background == paused) return;
            if (busy) throw new InvalidOperationException("Lifecycle reentered Notifications.");
            Background = paused;
            if (paused) Mutation("Background", () => {
                sessionDuration = elapsed() - activeSince;
                var next = ledger.Copy(); next.anchor = clock().ToUnixTimeMilliseconds(); Commit(next);
                Build(); return NotificationOutcome.Unchanged;
            });
            else { activeSince = elapsed(); _ = Foreground(); }
        }
        internal void Focus(bool focused) { CheckThread(); if (Ready && focused && !Background) _ = Foreground(); }
        private Task Foreground() { return foregroundQuery is { IsCompleted: false } ? foregroundQuery : foregroundQuery = RefreshForeground(); }
        private async Task RefreshForeground() {
            try {
                var captured = await Capture();
                if (!Background) { busy = true; try { if (captured) Cleanup(null, true); Prune(); ReadObservedPermission("Read foreground permission"); } finally { busy = false; } Dispatch(); NotificationSdk.NotifyPermissionObserved(permission); AutoRequest(); }
            } catch (Exception error) { Add(NotificationOutcome.Failed, "Capture/foreground cleanup", error); }
        }
        private void Cleanup(string type, bool delivered, string source = null) {
            foreach (var item in ledger.owned.Where(x => (type == null || x.type == type) && (source == null || x.source == source)).ToArray()) {
                if (item.pending) {
                    backend.CancelPending(item.native);
                    var next = ledger.Copy(); var record = next.owned.First(x => x.id == item.id); record.pending = false; record.content = null; Commit(next);
                }
                if (delivered) backend.ClearDelivered(item.native);
            }
        }
        private void Rebuild() {
            try { Build(); } catch (Exception error) { Add(NotificationOutcome.Failed, "Rebuild background plan after stored mutation", error); }
        }
        private void Build() {
            if (sessionDuration < settings.minimumSessionDuration) { Add(NotificationOutcome.Unchanged, "Minimum session duration"); return; }
            Prune(); conditions.Clear(); targetConditions.Clear();
            var plan = new List<Occurrence>();
            var planZone = zone();
            foreach (var rule in settings.rules) {
                bool eligible;
                try { eligible = rule.condition?.Evaluate() ?? true; conditions.Add(new(rule.id, rule.condition == null ? NotificationCondition.Unconditional : eligible ? NotificationCondition.ConditionTrue : NotificationCondition.ConditionFalse)); }
                catch (Exception error) { conditions.Add(new(rule.id, NotificationCondition.ConditionFailed, error)); Add(NotificationOutcome.Failed, "Condition", error, rule.id); continue; }
                if (!eligible) continue;
                DateTimeOffset[] targets;
                try { targets = rule.Resolve(DateTimeOffset.FromUnixTimeMilliseconds(ledger.anchor), planZone).ToArray(); }
                catch (Exception error) { Add(NotificationOutcome.InvalidPlan, "Resolve rule time", error, rule.id); return; }
                foreach (var resolved in targets) {
                    // The native plan and durable ledger store millisecond precision; expose that exact instant.
                    var at = DateTimeOffset.FromUnixTimeMilliseconds(resolved.ToUnixTimeMilliseconds());
                    var target = new NotificationTargetContext(rule.id, rule.type == null ? default : rule.type.Type, at, planZone);
                    bool allowed;
                    try { allowed = rule.targetCondition?.Evaluate(target) ?? true; targetConditions.Add(new(target, rule.targetCondition == null ? NotificationCondition.Unconditional : allowed ? NotificationCondition.ConditionTrue : NotificationCondition.ConditionFalse)); }
                    catch (Exception error) { targetConditions.Add(new(target, NotificationCondition.ConditionFailed, error)); Add(NotificationOutcome.Failed, "Target condition", error, rule.id + " at " + at.ToString("O", System.Globalization.CultureInfo.InvariantCulture)); continue; }
                    if (!allowed) continue;
                    try { AddCandidate(this, plan, rule.type, at, "Rule " + rule.id, null); }
                    catch (Exception error) { Add(NotificationOutcome.InvalidContent, "Resolve rule content", error, rule.id); return; }
                }
            }
            foreach (var entry in ledger.desired) {
                var definition = settings.definitions.FirstOrDefault(x => x.guid == entry.type);
                if (definition == null) { Add(NotificationOutcome.InvalidPlan, "Unknown desired definition", source: entry.type); return; }
                try { AddCandidate(this, plan, definition, DateTimeOffset.FromUnixTimeMilliseconds(entry.at), "Desired", entry.hasOverride ? entry.content : null); }
                catch (Exception error) { Add(NotificationOutcome.InvalidContent, "Resolve desired content", error, entry.type); return; }
            }
            permission = backend.ReadPermission();
            if (permission.Error != null || permission.Status is NotificationPermission.Unknown or NotificationPermission.Pending) {
                Add(NotificationOutcome.Failed, "Read permission", permission.Error, permission.NativeStatus);
                return;
            }
            if (permission.Status is not (NotificationPermission.Allowed or NotificationPermission.Provisional or NotificationPermission.Ephemeral)) { Add(NotificationOutcome.PermissionNotAllowed, "Submit plan"); Cleanup(null, false); return; }
            if (permission.ChannelAllowed is false) { Add(NotificationOutcome.ChannelBlocked, "Submit plan"); Cleanup(null, false); return; }
            var foreign = backend.ForeignPending(ledger.owned.Select(x => x.native).ToArray());
            if (plan.Count + foreign > 64) { Add(NotificationOutcome.CapacityExceeded, "Submit plan", source: "Own " + plan.Count + ", observed foreign " + foreign); return; }
            // Reserve the entire mapping before the first native mutation.
            var reserve = ledger.Copy();
            foreach (var item in plan) {
                if (reserve.nextAndroid is int.MinValue) throw new InvalidOperationException("Android notification ID space exhausted.");
                item.native = backend.Source is NotificationSource.Simulation || UnityEngine.Application.platform is UnityEngine.RuntimePlatform.Android ? (reserve.nextAndroid--).ToString(System.Globalization.CultureInfo.InvariantCulture) : "com.riseon.notifications." + item.id;
                reserve.owned.Add(item);
            }
            Commit(reserve);
            var fresh = new HashSet<string>(plan.Select(x => x.id));
            foreach (var old in ledger.owned.Where(x => x.pending && !fresh.Contains(x.id)).ToArray()) {
                backend.CancelPending(old.native); var next = ledger.Copy(); var canceled = next.owned.First(x => x.id == old.id); canceled.pending = false; canceled.content = null; Commit(next);
            }
            foreach (var item in plan) {
                backend.Submit(item, NotificationPayload.Encode(item));
                var next = ledger.Copy(); next.owned.First(x => x.id == item.id).requested = true; Commit(next);
                Add(backend.Source is NotificationSource.Simulation ? NotificationOutcome.Simulated : NotificationOutcome.Requested, "Submit", source: item.id);
                if (backend.ObservedPending(item.native) is true) Add(NotificationOutcome.Unchanged, "ObservedPending", source: item.id);
            }
            static void AddCandidate(NotificationSession context, List<Occurrence> plan, NotificationDefinition definition, DateTimeOffset at, string source, NotificationContent content) {
                if (definition == null) throw new InvalidOperationException("Rule notification definition is missing: " + source);
                if (at <= context.clock()) { context.Add(NotificationOutcome.PastDue, "Plan", source: source); return; }
                if (!context.Enabled(definition.guid)) { context.Add(NotificationOutcome.DisabledByPlayer, "Plan", source: definition.guid); return; }
                var resolved = content ?? definition.content?.Resolve() ?? throw new InvalidOperationException("Content source is missing: " + definition.key);
                resolved.Validate(); plan.Add(new Occurrence { id = Guid.NewGuid().ToString("N"), type = definition.guid, at = at.ToUnixTimeMilliseconds(), source = source, content = resolved, pending = true });
            }
        }
        internal async Task<bool> Capture() {
            var native = await backend.QueryOpen(); return native == null || Capture(native);
        }
        internal bool Capture(NativeOpen native) {
            CheckThread();
            if (native.remote != null) { NotificationRemoteResponses.Capture(native.remote); return true; }
            NotificationPayload payload;
            try {
                payload = NotificationPayload.Decode(native.payload); if (payload == null) return true;
                if (!settings.definitions.Any(x => x.guid == payload.type)) throw new FormatException("UnknownDefinition: " + payload.type);
            } catch (Exception error) when (error is FormatException or ArgumentException) { Add(NotificationOutcome.Failed, "Decode open; native evidence retained", error, native.native); return false; }
            if (ledger.dispatched.Contains(payload.occurrence) || ledger.opens.Any(x => x.id == payload.occurrence) || dispatchedInMemory.Contains(payload.occurrence)) return true;
            var next = ledger.Copy(); next.opens.Add(new OpenRecord { id = payload.occurrence, type = payload.type, native = native.native, observed = clock().ToUnixTimeMilliseconds(), source = backend.Source }); Commit(next);
            if (Ready) Dispatch(); return true;
        }
        private void Dispatch() {
            if (!Ready || handlers == null || dispatching || busy) return;
            dispatching = true;
            try {
                while (handlers != null) {
                    var item = ledger.opens.FirstOrDefault(x => !dispatchedInMemory.Contains(x.id) && settings.definitions.Any(definition => definition.guid == x.type));
                    if (item == null) break;
                    var listeners = handlers.GetInvocationList(); dispatchedInMemory.Add(item.id);
                    for (var index = 0; index < listeners.Length; index++) {
                        try { ((Action<NotificationOpenContext>)listeners[index])(item.Context); }
                        catch (Exception error) { Add(NotificationOutcome.Failed, "Opened handler subscriber " + (index + 1) + "/" + listeners.Length, error, item.id); }
                    }
                    try { var next = ledger.Copy(); next.opens.RemoveAll(x => x.id == item.id); next.dispatched.Add(item.id); Commit(next); }
                    catch (Exception error) { Add(NotificationOutcome.Failed, "Persist Dispatched", error, item.id); }
                }
            } finally { dispatching = false; }
        }
        internal NotificationPermissionResult RefreshPermission() {
            Check();
            foreach (var item in ledger.owned.Where(x => x.pending && x.requested)) if (backend.ObservedPending(item.native) is false) Add(NotificationOutcome.Unchanged, "Owned request not observed pending (cache/async/external change); mapping retained", source: item.id);
            return ReadObservedPermission("Refresh permission");
        }
        private NotificationPermissionResult ReadObservedPermission(string operation) {
            try { return permission = backend.ReadPermission(); }
            catch (Exception error) { Add(NotificationOutcome.Failed, operation, error); return permission = new(NotificationPermission.Unknown, "Read failed", error: error); }
        }
        internal Task<NotificationPermissionResult> RequestPermission() {
            Check(); if (request is { IsCompleted: false }) return request;
            var completion = new TaskCompletionSource<NotificationPermissionResult>(); request = completion.Task; _ = RunRequest(completion); return request;
        }
        private async Task RunRequest(TaskCompletionSource<NotificationPermissionResult> completion) {
            try { permission = new(NotificationPermission.Pending, "Pending"); permission = await backend.Request(); completion.TrySetResult(permission); NotificationSdk.NotifyPermissionObserved(permission); if (permission.Error != null) Add(NotificationOutcome.Failed, "Request permission", permission.Error); }
            catch (Exception error) { permission = new(NotificationPermission.Unknown, "Request failed", error: error); Add(NotificationOutcome.Failed, "Request permission", error); completion.TrySetResult(permission); NotificationSdk.NotifyPermissionObserved(permission); }
        }
        private void AutoRequest() { if (!Ready || Background || autoRequested || !settings.autoRequestPermissionOnAppOpen) return; autoRequested = true; _ = RequestPermission(); }
        internal NotificationResult OpenSettings() { Check(); return Mutation("Open settings", () => { backend.OpenSettings(); return backend.Source is NotificationSource.Simulation ? NotificationOutcome.Simulated : NotificationOutcome.Requested; }); }
    }
}