using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
namespace RiseOn.Notifications {
    internal sealed class NativeOpen { internal string payload, native; }
    internal interface INotificationBackend {
        NotificationSource Source { get; }
        void Initialize(NotificationSettings settings);
        NotificationPermissionResult ReadPermission();
        Task<NotificationPermissionResult> Request();
        Task<NativeOpen> QueryOpen();
        void Submit(Occurrence occurrence, string payload);
        void CancelPending(string id);
        void ClearDelivered(string id);
        int ForeignPending(IReadOnlyCollection<string> own);
        bool? ObservedPending(string id);
        void OpenSettings();
    }
    internal static class NotificationPlatform {
        internal const string Channel = "com.riseon.notifications.reminders";
        internal const string SmallIcon = "riseon_notification_small";
        internal const string LargeIcon = "riseon_notification_large";
        internal static Func<NotificationHost, INotificationBackend> android, ios;
        internal static INotificationBackend Create(NotificationHost host) {
            return Application.platform switch {
                RuntimePlatform.WindowsEditor or RuntimePlatform.OSXEditor or RuntimePlatform.LinuxEditor => new NotificationSimulation(),
                RuntimePlatform.Android => android?.Invoke(host) ?? throw new InvalidOperationException("Notifications Android adapter is missing."),
                RuntimePlatform.IPhonePlayer => ios?.Invoke(host) ?? throw new InvalidOperationException("Notifications iOS adapter is missing."),
                _ => throw new PlatformNotSupportedException("Notifications supports Android, iOS, and Editor simulation.")
            };
        }
    }
    internal sealed class NotificationSimulation : INotificationBackend {
        internal readonly Dictionary<string, string> pending = new();
        internal readonly HashSet<string> delivered = new();
        internal NativeOpen open;
        internal NotificationPermission permission = NotificationPermission.NotDetermined;
        public NotificationSource Source => NotificationSource.Simulation;
        public void Initialize(NotificationSettings settings) { }
        public NotificationPermissionResult ReadPermission() { return new(permission, "Simulation: " + permission, true); }
        public Task<NotificationPermissionResult> Request() { permission = NotificationPermission.Allowed; return Task.FromResult(ReadPermission()); }
        public Task<NativeOpen> QueryOpen() { var value = open; open = null; return Task.FromResult(value); }
        public void Submit(Occurrence value, string payload) { pending[value.native] = payload; }
        public void CancelPending(string id) { pending.Remove(id); }
        public void ClearDelivered(string id) { delivered.Remove(id); }
        public int ForeignPending(IReadOnlyCollection<string> own) { var count = 0; foreach (var id in pending.Keys) if (!own.ContainsId(id)) count++; return count; }
        public bool? ObservedPending(string id) { return pending.ContainsKey(id); }
        public void OpenSettings() { UnityEngine.Debug.Log("Simulation: OS notification settings would open."); }
    }
    internal static class NotificationCollectionUtils {
        internal static bool ContainsId(this IReadOnlyCollection<string> values, string id) { foreach (var value in values) if (value == id) return true; return false; }
    }
}