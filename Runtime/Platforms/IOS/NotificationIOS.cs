using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Notifications.iOS;
using UnityEngine;
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]
namespace RiseOn.Notifications {
    internal sealed class NotificationIOS : INotificationBackend {
        private readonly NotificationHost host;
        internal NotificationIOS(NotificationHost host) { this.host = host; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() { NotificationPlatform.ios = host => new NotificationIOS(host); }
        public NotificationSource Source => NotificationSource.Device;
        public void Initialize(NotificationSettings settings) { iOSNotificationCenter.GetNotificationSettings(); }
        public NotificationPermissionResult ReadPermission() {
            var settings = iOSNotificationCenter.GetNotificationSettings();
            return new(settings.AuthorizationStatus switch { AuthorizationStatus.NotDetermined => NotificationPermission.NotDetermined, AuthorizationStatus.Authorized => NotificationPermission.Allowed, AuthorizationStatus.Denied => NotificationPermission.Denied, AuthorizationStatus.Provisional => NotificationPermission.Provisional, AuthorizationStatus.Ephemeral => NotificationPermission.Ephemeral, _ => NotificationPermission.Unknown }, settings.AuthorizationStatus.ToString(), alert: Setting(settings.AlertSetting), sound: Setting(settings.SoundSetting), badge: Setting(settings.BadgeSetting), center: Setting(settings.NotificationCenterSetting));
            static bool? Setting(NotificationSetting value) { return value is NotificationSetting.NotSupported ? null : value is NotificationSetting.Enabled; }
        }
        public async Task<NotificationPermissionResult> Request() {
            var current = ReadPermission(); if (current.Status is NotificationPermission.Allowed) return current;
            using var operation = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Sound, false);
            return await host.Poll(() => !operation.IsFinished, () => {
                if (!string.IsNullOrEmpty(operation.Error)) throw new InvalidOperationException(operation.Error);
                return ReadPermission();
            });
        }
        public Task<NativeOpen> QueryOpen() {
            var operation = iOSNotificationCenter.QueryLastRespondedNotification();
            return host.Poll(() => operation.keepWaiting, () => operation.State is QueryLastRespondedNotificationState.HaveRespondedNotification ? new NativeOpen { native = operation.Notification.Identifier, payload = operation.Notification.Data } : null);
        }
        public void Submit(Occurrence value, string payload) {
            var utc = DateTimeOffset.FromUnixTimeMilliseconds(value.at).UtcDateTime;
            var notification = new iOSNotification(value.native) {
                Title = value.content.Title, Body = value.content.Body, Data = payload, Badge = -1, ShowInForeground = false,
                Trigger = new iOSNotificationCalendarTrigger { Year = utc.Year, Month = utc.Month, Day = utc.Day, Hour = utc.Hour, Minute = utc.Minute, Second = utc.Second, UtcTime = true, Repeats = false }
            };
            iOSNotificationCenter.ScheduleNotification(notification);
        }
        public void CancelPending(string id) { iOSNotificationCenter.RemoveScheduledNotification(id); }
        public void ClearDelivered(string id) { iOSNotificationCenter.RemoveDeliveredNotification(id); }
        public int ForeignPending(IReadOnlyCollection<string> own) { var count = 0; foreach (var item in iOSNotificationCenter.GetScheduledNotifications()) if (!own.ContainsId(item.Identifier)) count++; return count; }
        public bool? ObservedPending(string id) { foreach (var item in iOSNotificationCenter.GetScheduledNotifications()) if (item.Identifier == id) return true; return false; }
        public void OpenSettings() { iOSNotificationCenter.OpenNotificationSettings(); }
    }
}