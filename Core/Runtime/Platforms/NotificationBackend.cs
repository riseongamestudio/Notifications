using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
namespace RiseOn.Notifications {
    internal sealed class NativeOpen { internal string payload, native; internal RemoteNotificationResponse remote; }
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
        internal const string SmallIcon = NotificationAndroidChannels.SmallIcon;
        internal const string LargeIcon = "riseon_notification_large";
        internal static Func<NotificationHost, INotificationBackend> android, ios, editor;
        internal static bool Supports(RuntimePlatform platform) { return platform is RuntimePlatform.Android or RuntimePlatform.IPhonePlayer or RuntimePlatform.WindowsEditor or RuntimePlatform.OSXEditor or RuntimePlatform.LinuxEditor; }
        internal static INotificationBackend Create(NotificationHost host) {
            return Application.platform switch {
                RuntimePlatform.WindowsEditor or RuntimePlatform.OSXEditor or RuntimePlatform.LinuxEditor => editor?.Invoke(host) ?? throw new InvalidOperationException("Notifications Editor adapter is missing."),
                RuntimePlatform.Android => android?.Invoke(host) ?? throw new InvalidOperationException("Notifications Android adapter is missing."),
                RuntimePlatform.IPhonePlayer => ios?.Invoke(host) ?? throw new InvalidOperationException("Notifications iOS adapter is missing."),
                _ => throw new PlatformNotSupportedException("Notifications supports Android, iOS, and Editor simulation.")
            };
        }
    }
    internal static class NotificationCollectionUtils {
        internal static bool ContainsId(this IReadOnlyCollection<string> values, string id) { foreach (var value in values) if (value == id) return true; return false; }
    }
}