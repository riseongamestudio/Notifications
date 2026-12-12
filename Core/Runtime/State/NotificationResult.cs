using System;
using System.Collections.Generic;
namespace RiseOn.Notifications {
    public enum NotificationOutcome { Stored, Removed, Unchanged, Requested, Simulated, DisabledByPlayer, PermissionNotAllowed, ChannelBlocked, PastDue, CapacityExceeded, InvalidPlan, InvalidContent, NotReady, Failed }
    public enum NotificationPermission { Unknown, NotDetermined, Pending, Allowed, Denied, BlockedForApp, Provisional, Ephemeral }
    public enum NotificationSource { Device, Simulation }
    public enum NotificationCondition { Unconditional, ConditionTrue, ConditionFalse, ConditionFailed }
    public sealed class NotificationResult {
        internal NotificationResult(NotificationOutcome outcome, string operation, Exception error = null, string source = null) { Outcome = outcome; Operation = operation; Error = error; Source = source; }
        public NotificationOutcome Outcome { get; }
        public string Operation { get; }
        public string Source { get; }
        public Exception Error { get; }
        public override string ToString() { return Operation + ": " + Outcome + (Source == null ? "" : " [" + Source + "]") + (Error == null ? "" : " " + Error); }
    }
    public sealed class NotificationPermissionResult {
        internal NotificationPermissionResult(NotificationPermission status, string native, bool? channel = null, bool? alert = null, bool? sound = null, bool? badge = null, bool? center = null, Exception error = null) { Status = status; NativeStatus = native; ChannelAllowed = channel; Alert = alert; Sound = sound; Badge = badge; NotificationCenter = center; Error = error; ObservedAt = DateTimeOffset.UtcNow; }
        public NotificationPermission Status { get; }
        public string NativeStatus { get; }
        public bool? ChannelAllowed { get; }
        public bool? Alert { get; }
        public bool? Sound { get; }
        public bool? Badge { get; }
        public bool? NotificationCenter { get; }
        public DateTimeOffset ObservedAt { get; }
        public Exception Error { get; }
    }
    public enum NotificationOpenStatus { Valid, UnknownDefinition }
    public sealed class NotificationOpenContext {
        internal NotificationOpenContext(string type, string occurrence, string native, NotificationSource source, long observed, NotificationOpenStatus status = NotificationOpenStatus.Valid) { Status = status; Type = new(type); Occurrence = occurrence; NativeIdentifier = native; Source = source; ObservedAt = DateTimeOffset.FromUnixTimeMilliseconds(observed); }
        public NotificationType Type { get; }
        public string Occurrence { get; }
        public string NativeIdentifier { get; }
        public NotificationOpenStatus Status { get; }
        public NotificationSource Source { get; }
        public DateTimeOffset ObservedAt { get; }
    }
    public sealed class NotificationRuleObservation {
        internal NotificationRuleObservation(string rule, NotificationCondition result, Exception error = null) { Rule = rule; Result = result; Error = error; }
        public string Rule { get; }
        public NotificationCondition Result { get; }
        public Exception Error { get; }
    }
    public sealed class NotificationReminderSnapshot {
        internal NotificationReminderSnapshot(Desired entry) { Type = new(entry.type); At = DateTimeOffset.FromUnixTimeMilliseconds(entry.at); ExpiresAt = entry.expiry is 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds(entry.expiry); Original = entry.original; Content = entry.hasOverride ? entry.content : null; }
        public NotificationType Type { get; }
        public DateTimeOffset At { get; }
        public DateTimeOffset? ExpiresAt { get; }
        public string Original { get; }
        public NotificationContent Content { get; }
    }
    public sealed class NotificationOccurrenceSnapshot {
        internal NotificationOccurrenceSnapshot(Occurrence entry) { Type = new(entry.type); Occurrence = entry.id; NativeIdentifier = entry.native; At = DateTimeOffset.FromUnixTimeMilliseconds(entry.at); Source = entry.source; Pending = entry.pending; Requested = entry.requested; Content = entry.pending ? entry.content : null; }
        public NotificationType Type { get; }
        public string Occurrence { get; }
        public string NativeIdentifier { get; }
        public DateTimeOffset At { get; }
        public string Source { get; }
        public bool Pending { get; }
        public bool Requested { get; }
        public NotificationContent Content { get; }
    }
    public sealed class NotificationSnapshot {
        internal NotificationSnapshot(bool ready, NotificationSource source, NotificationPermissionResult permission, IReadOnlyList<NotificationReminderSnapshot> reminders, IReadOnlyList<NotificationOccurrenceSnapshot> owned, IReadOnlyList<NotificationOpenContext> pending, IReadOnlyList<NotificationRuleObservation> conditions, IReadOnlyList<NotificationResult> results, int listeners, IReadOnlyDictionary<NotificationType, bool> preferences, IReadOnlyList<NotificationTargetObservation> targetConditions = null) { TargetConditions = targetConditions ?? Array.Empty<NotificationTargetObservation>(); Ready = ready; Source = source; Permission = permission; Reminders = reminders; Owned = owned; PendingOpens = pending; Conditions = conditions; Results = results; Listeners = listeners; Preferences = preferences; }
        public bool Ready { get; }
        public NotificationSource Source { get; }
        public NotificationPermissionResult Permission { get; }
        public IReadOnlyList<NotificationReminderSnapshot> Reminders { get; }
        public IReadOnlyList<NotificationOccurrenceSnapshot> Owned { get; }
        public IReadOnlyList<NotificationOpenContext> PendingOpens { get; }
        public IReadOnlyList<NotificationRuleObservation> Conditions { get; }
        public IReadOnlyList<NotificationTargetObservation> TargetConditions { get; }
        public IReadOnlyList<NotificationResult> Results { get; }
        public IReadOnlyDictionary<NotificationType, bool> Preferences { get; }
        public int Listeners { get; }
    }
}