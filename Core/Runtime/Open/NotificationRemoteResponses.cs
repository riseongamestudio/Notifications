using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace RiseOn.Notifications {
    public sealed class RemoteNotificationResponse {
        public string Id { get; }
        public string Title { get; }
        public string Body { get; }
        public IReadOnlyDictionary<string, string> Data { get; }
        public DateTimeOffset ObservedAt { get; }

        internal RemoteNotificationResponse(string id, string title, string body, IEnumerable<KeyValuePair<string, string>> data) {
            Id = id;
            Title = title;
            Body = body;
            Data = new ReadOnlyDictionary<string, string>(data.ToDictionary(pair => pair.Key, pair => pair.Value));
            ObservedAt = DateTimeOffset.UtcNow;
        }
    }

    /// <summary>Remote default actions captured by the Core host on the Unity thread.</summary>
    public static class NotificationRemoteResponses {
        private static readonly HashSet<string> captured = new(StringComparer.Ordinal);
        private static readonly Queue<RemoteNotificationResponse> pending = new();
        private static Action<RemoteNotificationResponse> handlers;
        private static bool publishing;
        internal static Action<bool> listen;
        private static Action<RemoteNotificationResponse> receipts;
        private static readonly Queue<RemoteNotificationResponse> pendingReceipts = new();

        public static event Action<RemoteNotificationResponse> ReceivedInForeground {
            add {
                if (value == null) return;
                if (receipts is null) listen?.Invoke(true);
                receipts += value;
                while (pendingReceipts.Count != 0) Receive(pendingReceipts.Dequeue());
            }
            remove { if (receipts is null) return; receipts -= value; if (receipts is null) listen?.Invoke(false); }
        }

        internal static void Receive(RemoteNotificationResponse response) {
            if (receipts is null) { pendingReceipts.Enqueue(response); UnityEngine.Debug.Log("ROPush managed hop=NotificationRemoteResponses queued-no-subscriber id=" + response.Id); return; }
            UnityEngine.Debug.Log("ROPush managed hop=NotificationRemoteResponses received id=" + response.Id);
            foreach (Action<RemoteNotificationResponse> handler in receipts.GetInvocationList()) {
                try { handler(response); } catch (Exception error) { UnityEngine.Debug.LogException(error); }
            }
        }

        public static event Action<RemoteNotificationResponse> Opened {
            add { handlers += value; Publish(); }
            remove { handlers -= value; }
        }

        internal static void Capture(RemoteNotificationResponse response) {
            if (!captured.Add(response.Id)) return;
            pending.Enqueue(response);
            Publish();
        }

        private static void Publish() {
            if (publishing) return;
            publishing = true;
            try {
                while (handlers != null && pending.Count is not 0) {
                    var response = pending.Dequeue();
                    foreach (Action<RemoteNotificationResponse> handler in handlers.GetInvocationList()) {
                        try { handler(response); } catch (Exception error) { UnityEngine.Debug.LogException(error); }
                    }
                }
            } finally { publishing = false; }
        }

        internal static void Reset() { if (receipts is not null) listen?.Invoke(false); receipts = null; captured.Clear(); pending.Clear(); pendingReceipts.Clear(); handlers = null; publishing = false; }
    }
}