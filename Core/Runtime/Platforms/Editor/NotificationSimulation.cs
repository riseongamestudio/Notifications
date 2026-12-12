using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
namespace RiseOn.Notifications {
    internal sealed class NotificationSimulation : INotificationBackend {
        private readonly NotificationHost host;
        private NotificationSettings settings;
        private Task<NotificationPermissionResult> request;
        internal NotificationSimulation(NotificationHost host) { this.host = host; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register() { NotificationPlatform.editor = host => new NotificationSimulation(host); }
        internal readonly Dictionary<string, string> pending = new();
        internal readonly HashSet<string> delivered = new();
        internal NativeOpen open;
        internal NotificationPermission permission = NotificationPermission.NotDetermined;
        public NotificationSource Source => NotificationSource.Simulation;
        public void Initialize(NotificationSettings settings) { this.settings = settings; }
        public NotificationPermissionResult ReadPermission() { return new(permission, "Simulation: " + permission, true); }
        public Task<NotificationPermissionResult> Request() {
            if (request is { IsCompleted: false }) return request;
            if (permission is not NotificationPermission.NotDetermined) return Task.FromResult(ReadPermission());
            return request = RequestDialog(this);

            static async Task<NotificationPermissionResult> RequestDialog(NotificationSimulation context) {
                var choice = await NotificationPermissionDialog.Show(context.host, context.settings.editorPermissionSortingOrder);
                if (choice.HasValue) context.permission = choice.Value ? NotificationPermission.Allowed : NotificationPermission.Denied;
                return new(context.permission, choice.HasValue ? "Simulation: " + context.permission : "Simulation dismissed: " + context.permission, true);
            }
        }
        public Task<NativeOpen> QueryOpen() { var value = open; open = null; return Task.FromResult(value); }
        public void Submit(Occurrence value, string payload) { pending[value.native] = payload; }
        public void CancelPending(string id) { pending.Remove(id); }
        public void ClearDelivered(string id) { delivered.Remove(id); }
        public int ForeignPending(IReadOnlyCollection<string> own) { var count = 0; foreach (var id in pending.Keys) if (!own.ContainsId(id)) count++; return count; }
        public bool? ObservedPending(string id) { return pending.ContainsKey(id); }
        public void OpenSettings() { UnityEngine.Debug.Log("Simulation: OS notification settings would open."); }
    }
}