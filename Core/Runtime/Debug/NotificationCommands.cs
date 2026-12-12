using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RiseOn.Debug;
namespace RiseOn.Notifications {
    internal static partial class NotificationCommands {
        private static DebugResult Available() { return NotificationSdk.Snapshot?.Ready is true ? DebugResult.Success() : DebugResult.Unavailable("Notifications Boot is not ready."); }
        private static DebugResult HasTypes() { var result = Available(); return result.Outcome is DebugOutcome.Succeeded && NotificationSettings.Current.definitions.Count is 0 ? DebugResult.Unavailable("No notification types. Configure and Apply in Project Settings.") : result; }
        private static IReadOnlyList<DebugChoice<int>> Types() { if (NotificationSdk.Snapshot?.Ready is not true) return Array.Empty<DebugChoice<int>>(); var choices = new List<DebugChoice<int>>(); var items = NotificationSettings.Current.definitions; for (var i = 0; i < items.Count; i++) choices.Add(new(items[i].displayName, i)); return choices; }
        private static NotificationType Type(int index) { var items = NotificationSettings.Current.definitions; if (index < 0 || index >= items.Count) throw new ArgumentOutOfRangeException(nameof(index), "Catalog changed; select a type again."); return items[index].Type; }
        [DebugAction("Show status", Category = "Notifications", Availability = nameof(Available))]
        private static DebugResult Status() {
            var snapshot = NotificationSdk.Snapshot;
            var lines = new List<string> { snapshot.Source + ": " + snapshot.Permission.NativeStatus + "; observed " + snapshot.Permission.ObservedAt.ToString("O") + "; listeners " + snapshot.Listeners };
            foreach (var definition in NotificationSettings.Current.definitions) lines.Add(definition.displayName + ": player enabled=" + snapshot.Preferences[definition.Type]);
            foreach (var entry in snapshot.Reminders) lines.Add("Desired " + entry.Type + " at " + entry.At.ToString("O") + "; expires " + entry.ExpiresAt + "; " + entry.Original);
            foreach (var entry in snapshot.Owned) if (entry.Pending) lines.Add("Owned " + entry.NativeIdentifier + ": " + entry.Source + " at " + entry.At.ToString("O") + "; requested=" + entry.Requested);
            foreach (var rule in snapshot.Conditions) lines.Add("Rule " + rule.Rule + ": " + rule.Result + (rule.Error == null ? "" : " " + rule.Error));
            foreach (var entry in snapshot.TargetConditions) lines.Add("Target " + entry.Target.Rule + " at " + entry.Target.At.ToString("O") + " (" + entry.Target.TimeZone.Id + ", local " + entry.Target.LocalTime.ToString("O") + "): " + entry.Result + (entry.Error == null ? "" : " " + entry.Error));
            foreach (var entry in snapshot.PendingOpens) lines.Add("Pending open " + entry.Occurrence + ": " + entry.Status);
            foreach (var result in snapshot.Results) lines.Add(result.ToString());
            return DebugResult.Success(string.Join("\n", lines));
        }
        [DebugAction("Request permission", Category = "Notifications", Availability = nameof(Available))]
        private static async Task<DebugResult> RequestPermission() { var result = await NotificationSdk.RequestPermission(); return result.Error == null ? DebugResult.Success(result.NativeStatus) : DebugResult.Failed(result.Error.ToString()); }
        [DebugAction("Open settings", Category = "Notifications", Availability = nameof(Available))]
        private static DebugResult OpenSettings() { return Result(NotificationSdk.OpenSettings()); }
        [DebugAction("Schedule test notification", Category = "Notifications", Availability = nameof(HasTypes), Confirmation = "This replaces the selected type's desired reminder. It is submitted only after the app goes to the background, with production permission and preference gates.")]
        private static DebugResult Test([DebugParameter(Choices = nameof(Types))] int type, float delaySeconds) { return Result(NotificationSdk.SetReminder(Type(type), NotificationWhen.After(TimeSpan.FromSeconds(delaySeconds)))); }
        [DebugAction("Remove reminder", Category = "Notifications", Availability = nameof(HasTypes), Confirmation = "Remove this type's desired reminder. Rules, preferences and delivered notifications remain.")]
        private static DebugResult Remove([DebugParameter(Choices = nameof(Types))] int type) { return Result(NotificationSdk.RemoveReminder(Type(type))); }
        [DebugAction("Clear delivered", Category = "Notifications", Availability = nameof(HasTypes), Confirmation = "Clear delivered notifications belonging to the selected type. Other sources and desired reminders remain.")]
        private static DebugResult ClearDelivered([DebugParameter(Choices = nameof(Types))] int type) { return Result(NotificationSdk.ClearDelivered(Type(type))); }
        private static DebugResult Result(NotificationResult result) {
            return result.Outcome is NotificationOutcome.Stored or NotificationOutcome.Removed or NotificationOutcome.Unchanged or NotificationOutcome.Requested or NotificationOutcome.Simulated ? DebugResult.Success(result + "; Stored does not mean OS delivery.") : DebugResult.Failed(result.ToString());
        }
    }
}