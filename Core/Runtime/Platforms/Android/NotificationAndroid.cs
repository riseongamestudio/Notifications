using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Unity.Notifications.Android;
using UnityEngine;
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]
namespace RiseOn.Notifications {
    internal sealed class NotificationAndroid : INotificationBackend {
        private readonly NotificationHost host;
        internal NotificationAndroid(NotificationHost host) { this.host = host; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() {
            NotificationPlatform.android = host => new NotificationAndroid(host);
            NotificationAndroidChannels.register = RegisterChannel;
            NotificationAndroidChannels.read = ReadChannel;
        }
        public NotificationSource Source => NotificationSource.Device;
        public void Initialize(NotificationSettings settings) {
            if (!AndroidNotificationCenter.Initialize()) throw new InvalidOperationException("Unity Android Notifications initialization failed.");
            RegisterChannel(NotificationPlatform.Channel, settings.channelName, settings.channelDescription);
        }
        public NotificationPermissionResult ReadPermission() {
            var status = AndroidNotificationCenter.UserPermissionToPost;
            var allowed = ReadChannel(NotificationPlatform.Channel);
            return new(status switch { PermissionStatus.Allowed => NotificationPermission.Allowed, PermissionStatus.Denied => NotificationPermission.Denied, PermissionStatus.NotificationsBlockedForApp => NotificationPermission.BlockedForApp, PermissionStatus.DeniedDontAskAgain => NotificationPermission.Denied, PermissionStatus.NotRequested => NotificationPermission.NotDetermined, PermissionStatus.RequestPending => NotificationPermission.Pending, _ => NotificationPermission.Unknown }, status.ToString(), allowed);
        }
        private static void RegisterChannel(string id, string name, string description) {
            AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(id, name, description, Importance.Default));
        }
        private static bool? ReadChannel(string id) {
            var channel = AndroidNotificationCenter.GetNotificationChannel(id);
            return channel.Id == null ? null : channel.Importance is not Importance.None;
        }
        public async Task<NotificationPermissionResult> Request() {
            var current = ReadPermission(); if (current.Status is not NotificationPermission.NotDetermined) return current;
            var operation = new PermissionRequest();
            return await host.Poll(() => operation.Status is PermissionStatus.RequestPending, ReadPermission);
        }
        public Task<NativeOpen> QueryOpen() {
            var value = AndroidNotificationCenter.GetLastNotificationIntent();
            return Task.FromResult(value == null ? null : new NativeOpen { native = value.Id.ToString(CultureInfo.InvariantCulture), payload = value.Notification.IntentData });
        }
        public void Submit(Occurrence value, string payload) {
            var notification = new AndroidNotification {
                Title = value.content.Title, Text = value.content.Body, IntentData = payload,
                FireTime = DateTimeOffset.FromUnixTimeMilliseconds(value.at).LocalDateTime,
                SmallIcon = NotificationPlatform.SmallIcon, LargeIcon = NotificationPlatform.LargeIcon,
                ShowInForeground = false, ShouldAutoCancel = true
            };
            AndroidNotificationCenter.SendNotificationWithExplicitID(notification, NotificationPlatform.Channel, int.Parse(value.native, CultureInfo.InvariantCulture));
        }
        public void CancelPending(string id) { AndroidNotificationCenter.CancelScheduledNotification(int.Parse(id, CultureInfo.InvariantCulture)); }
        public void ClearDelivered(string id) { AndroidNotificationCenter.CancelDisplayedNotification(int.Parse(id, CultureInfo.InvariantCulture)); }
        public int ForeignPending(IReadOnlyCollection<string> own) { return 0; }
        public bool? ObservedPending(string id) { return AndroidNotificationCenter.CheckScheduledNotificationStatus(int.Parse(id, CultureInfo.InvariantCulture)) is NotificationStatus.Scheduled; }
        public void OpenSettings() { AndroidNotificationCenter.OpenNotificationSettings(); }
    }
}