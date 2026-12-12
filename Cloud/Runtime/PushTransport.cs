using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using RiseOn.Firebase;
#if UNITY_ANDROID && !UNITY_EDITOR
using Firebase.Messaging;
#endif

namespace RiseOn.Notifications.Cloud {
    internal sealed class PushTransport : IDisposable {
        private readonly Action<PushMessage, bool> receive;
        private readonly SynchronizationContext unityThread;
        private bool disposed;
        private readonly HashSet<string> openedIds = new(StringComparer.Ordinal);
        internal bool Ready { get; private set; }
        internal string Registration { get; private set; }
        internal bool? ApnsReady {
            get {
#if UNITY_IOS && !UNITY_EDITOR
                return NativeApnsReady() is not 0;
#else
                return null;
#endif
            }
        }

        internal PushTransport(Action<PushMessage, bool> receive) {
            this.receive = receive;
            unityThread = SynchronizationContext.Current;
#if UNITY_ANDROID && !UNITY_EDITOR
            FirebaseMessaging.RegistrationOnInitEnabled = false;
            FirebaseMessaging.RegistrationReceived += Registered;
            try { FirebaseMessaging.MessageReceived += Received; }
            catch { FirebaseMessaging.RegistrationReceived -= Registered; throw; }
#elif UNITY_IOS && !UNITY_EDITOR
            NotificationRemoteResponses.Opened += Opened;
            try { NotificationRemoteResponses.ReceivedInForeground += Foreground; }
            catch { NotificationRemoteResponses.Opened -= Opened; throw; }
#endif
        }

        internal async Task Register(CancellationToken token) {
            if (Ready) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            await FirebaseMessaging.RegisterAsync();
            await WaitFor(() => !string.IsNullOrEmpty(Registration), token, "FCM registration callback");
#elif UNITY_IOS && !UNITY_EDITOR
            await FirebaseInit.WaitUntilReadyAsync(token);
            if (NativeFirebaseReady() is not 1) throw new InvalidOperationException("Firebase native app is not ready.");
            EnsureDelegate("register-apns");
            RegisterApns();
            await WaitFor(() => NativeApnsReady() is not 0, token, "APNs registration");
            await RunNative(0, null, token);
#else
            await Task.CompletedTask;
#endif
            Ready = true;
        }

        internal async Task Unregister(CancellationToken token) {
#if UNITY_ANDROID && !UNITY_EDITOR
            await FirebaseMessaging.UnregisterAsync();
#elif UNITY_IOS && !UNITY_EDITOR
            await RunNative(3, null, token);
#else
            await Task.CompletedTask;
#endif
            Ready = false;
            Registration = null;
        }

        internal Task SetTopic(string topic, bool subscribe, CancellationToken token) {
#if UNITY_ANDROID && !UNITY_EDITOR
            return subscribe ? FirebaseMessaging.SubscribeAsync(topic) : FirebaseMessaging.UnsubscribeAsync(topic);
#elif UNITY_IOS && !UNITY_EDITOR
            return RunNative(subscribe ? 1 : 2, topic, token);
#else
            return Task.CompletedTask;
#endif
        }

#if UNITY_EDITOR || DEBUG_TOOLS
        internal async Task<string> GetTestRegistrationId(CancellationToken token) {
            if (!Ready) throw new InvalidOperationException("Enable push and wait for registration first.");
#if UNITY_ANDROID && !UNITY_EDITOR
            // Messaging 13.17 uses the FID registration API when installation-id metadata is enabled.
            // The deprecated GetTokenAsync API is disabled in that mode; return the received FID instead.
            await Task.CompletedTask;
            return Registration;
#elif UNITY_IOS && !UNITY_EDITOR
            var request = await RunNative(4, null, token, keepResult: true);
            try { return Marshal.PtrToStringUTF8(NativeValue(request)); }
            finally { NativeForget(request); }
#else
            await Task.CompletedTask;
            throw new PlatformNotSupportedException("FCM registration IDs require a mobile player.");
#endif
        }
#endif

        internal void CaptureAndroidIntent() {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            using var extras = intent?.Call<AndroidJavaObject>("getExtras");
            if (extras == null) return;
            var id = extras.Call<string>("getString", "google.message_id") ?? extras.Call<string>("getString", "message_id");
            if (string.IsNullOrEmpty(id) || !extras.Call<bool>("containsKey", "google.sent_time")) return;
            using var keys = extras.Call<AndroidJavaObject>("keySet");
            using var iterator = keys.Call<AndroidJavaObject>("iterator");
            var data = new Dictionary<string, string>(StringComparer.Ordinal);
            while (iterator.Call<bool>("hasNext")) {
                using var item = iterator.Call<AndroidJavaObject>("next");
                var key = item.Call<string>("toString");
                if (key.StartsWith("google.", StringComparison.Ordinal) || key.StartsWith("gcm.", StringComparison.Ordinal) ||
                    key is "from" or "message_id" or "collapse_key") continue;
                var value = extras.Call<string>("getString", key);
                if (value != null) data[key] = value;
            }
            Deliver(new PushMessage(PushSource.Android, id, null, null, DateTimeOffset.UtcNow, data), true);
#endif
        }

        private void Deliver(PushMessage value, bool opened) {
            if (opened && !string.IsNullOrEmpty(value.MessageId) && !openedIds.Add(value.MessageId)) return;
            receive(value, opened);
        }

        private void Opened(RemoteNotificationResponse value) => Accept(value, true);
        private void Foreground(RemoteNotificationResponse value) => Accept(value, false);
        private void Accept(RemoteNotificationResponse value, bool opened) {
            UnityEngine.Debug.Log("ROPush managed hop=UnityNotificationRemoteResponses opened=" + opened + " id=" + value.Id);
            Deliver(new PushMessage(PushSource.IOS, value.Id, value.Title, value.Body, value.ObservedAt, value.Data), opened);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void Registered(object sender, RegistrationReceivedEventArgs args) {
            var id = args.InstallationId;
            unityThread.Post(_ => { if (!disposed) Registration = id; }, null);
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        private void Received(object sender, MessageReceivedEventArgs args) {
            var value = args.Message;
            var message = new PushMessage(PushSource.Android, value.MessageId, value.Notification?.Title,
                value.Notification?.Body, DateTimeOffset.UtcNow, value.Data);
            var opened = value.NotificationOpened;
            unityThread.Post(_ => { if (!disposed) Deliver(message, opened); }, null);
        }
#endif

        public void Dispose() {
            if (disposed) return;
            disposed = true;
#if UNITY_ANDROID && !UNITY_EDITOR
            FirebaseMessaging.MessageReceived -= Received;
            FirebaseMessaging.RegistrationReceived -= Registered;
#elif UNITY_IOS && !UNITY_EDITOR
            NotificationRemoteResponses.Opened -= Opened;
            NotificationRemoteResponses.ReceivedInForeground -= Foreground;
#else
            NotificationRemoteResponses.Opened -= Opened;
            NotificationRemoteResponses.ReceivedInForeground -= Foreground;
#endif
        }

        private static async Task WaitFor(Func<bool> ready, CancellationToken token, string phase) {
            var timeout = System.Diagnostics.Stopwatch.StartNew();
            while (!ready()) {
                token.ThrowIfCancellationRequested();
                if (timeout.Elapsed > TimeSpan.FromSeconds(25)) throw new TimeoutException(phase + " did not complete.");
                await Task.Yield();
            }
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal", EntryPoint = "ROPushRegisterAPNS")] private static extern void RegisterApns();
        [DllImport("__Internal", EntryPoint = "ROPushEnsureNotificationDelegate")] private static extern int NativeEnsureDelegate(string phase);
        [DllImport("__Internal", EntryPoint = "ROPushFirebaseReady")] private static extern int NativeFirebaseReady();
        [DllImport("__Internal", EntryPoint = "ROPushAPNSReady")] private static extern int NativeApnsReady();
        [DllImport("__Internal", EntryPoint = "ROPushBegin")] private static extern int NativeBegin(int operation, string topic);
        [DllImport("__Internal", EntryPoint = "ROPushStatus")] private static extern int NativeStatus(int request);
        [DllImport("__Internal", EntryPoint = "ROPushValue")] private static extern IntPtr NativeValue(int request);
        [DllImport("__Internal", EntryPoint = "ROPushForget")] private static extern void NativeForget(int request);
        [DllImport("__Internal", EntryPoint = "ROPushInstallationDirectory")] private static extern IntPtr NativeDirectory();

        internal static string InstallationDirectory() { return Marshal.PtrToStringUTF8(NativeDirectory()) ??
            throw new InvalidOperationException("Cannot create a backup-excluded push installation directory."); }

        internal static void LogDelegate(string phase) { EnsureDelegate(phase); }

        private static void EnsureDelegate(string phase) {
            if (NativeEnsureDelegate(phase) is not 1)
                throw new InvalidOperationException("Unity Mobile Notifications callback owner is unavailable.");
        }

        private static async Task<int> RunNative(int operation, string topic, CancellationToken token, bool keepResult = false) {
            var request = NativeBegin(operation, topic);
            var keep = false;
            try {
                await WaitFor(() => NativeStatus(request) is not 0, token, "FCM native operation " + operation);
                var result = NativeStatus(request);
                if (result is not 1) throw new InvalidOperationException("FCM native operation " + operation + " failed (" + result + ").");
                keep = keepResult;
                return request;
            } finally {
                if (!keep) NativeForget(request);
            }
        }
#endif
    }
}