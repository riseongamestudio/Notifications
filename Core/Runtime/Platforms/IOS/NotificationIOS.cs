using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using Unity.Notifications.iOS;
using UnityEngine;
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]
namespace RiseOn.Notifications {
    internal sealed class NotificationIOS : INotificationBackend {
        private readonly NotificationHost host;
        private static iOSNotificationCenter.NotificationReceivedCallback foreground;
        private static int foregroundGeneration;
        internal NotificationIOS(NotificationHost host) { this.host = host; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() {
            NotificationPlatform.ios = host => new NotificationIOS(host);
            NotificationRemoteResponses.listen = ListenForPush;
        }

        private static void ListenForPush(bool enabled) {
            var generation = ++foregroundGeneration;
            if (foreground != null) {
                iOSNotificationCenter.OnNotificationReceived -= foreground;
                foreground = null;
            }
            if (!enabled) return;
            var context = SynchronizationContext.Current ??
                throw new InvalidOperationException("Subscribe to remote notifications on the Unity thread.");
            foreground = value => Receive(value, context, generation);
            iOSNotificationCenter.OnNotificationReceived += foreground;

            static void Receive(iOSNotification value, SynchronizationContext context, int generation) {
                if (value.Trigger is not iOSNotificationPushTrigger) return;
                UnityEngine.Debug.Log("ROPush native hop=UnityNotificationManager willPresent id=" + value.Identifier);
                var message = Remote(value);
                context.Post(_ => { if (generation == foregroundGeneration) NotificationRemoteResponses.Receive(message); }, null);
            }
        }

        private static RemoteNotificationResponse Remote(iOSNotification value) => new(value.Identifier, value.Title, value.Body, value.UserInfo);
        public NotificationSource Source => NotificationSource.Device;
        public void Initialize(NotificationSettings settings) { iOSNotificationCenter.GetNotificationSettings(); }
        public NotificationPermissionResult ReadPermission() {
            var settings = iOSNotificationCenter.GetNotificationSettings();
            return new(settings.AuthorizationStatus switch { AuthorizationStatus.NotDetermined => NotificationPermission.NotDetermined, AuthorizationStatus.Authorized => NotificationPermission.Allowed, AuthorizationStatus.Denied => NotificationPermission.Denied, AuthorizationStatus.Provisional => NotificationPermission.Provisional, AuthorizationStatus.Ephemeral => NotificationPermission.Ephemeral, _ => NotificationPermission.Unknown }, settings.AuthorizationStatus.ToString(), alert: Setting(settings.AlertSetting), sound: Setting(settings.SoundSetting), badge: Setting(settings.BadgeSetting), center: Setting(settings.NotificationCenterSetting));
            static bool? Setting(NotificationSetting value) { return value is NotificationSetting.NotSupported ? null : value is NotificationSetting.Enabled; }
        }
        public async Task<NotificationPermissionResult> Request() {
            var current = ReadPermission(); if (current.Status is not NotificationPermission.NotDetermined) return current;
            using var operation = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Sound, false);
            return await host.Poll(() => !operation.IsFinished, () => {
                if (!string.IsNullOrEmpty(operation.Error)) throw new InvalidOperationException(operation.Error);
                return ReadPermission();
            });
        }
        public async Task<NativeOpen> QueryOpen() {
            // Unity's manager records a running-app response in didReceiveNotificationResponse.
            // That callback can arrive just after applicationWillEnterForeground, so one query
            // is racy for a warm tap. Repeat the documented short query window a few times.
            for (var attempt = 1; attempt <= 40; attempt++) {
                var operation = iOSNotificationCenter.QueryLastRespondedNotification();
                var result = await host.Poll<NativeOpen>(() => operation.keepWaiting, () => {
                    if (operation.State is not QueryLastRespondedNotificationState.HaveRespondedNotification) return null;
                    var value = operation.Notification;
                    if (value.Trigger is iOSNotificationPushTrigger) {
                        if (operation.ActionId is not (null or "" or "com.apple.UNNotificationDefaultActionIdentifier")) return null;
                        return new NativeOpen { remote = Remote(value) };
                    }
                    return new NativeOpen { native = value.Identifier, payload = value.Data };
                });
                if (result != null) {
                    UnityEngine.Debug.Log("ROPush managed hop=QueryLastRespondedNotification result=received attempt=" + attempt + " id=" + (result.remote?.Id ?? result.native));
                    return result;
                }
                await Task.Delay(100);
            }
            UnityEngine.Debug.Log("ROPush managed hop=QueryLastRespondedNotification result=none");
            return null;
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