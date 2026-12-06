using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using RiseOn.Bootstrapper;
using UnityEngine;
namespace RiseOn.Notifications {
    public static class NotificationSdk {
        public static Notification Boot { get; } = new();
        private static NotificationSession session;
        private static Action<NotificationOpenContext> waiting;
        private static int thread;
        private static NotificationHost host;
        private static void CheckThread() { if (thread is 0) thread = Thread.CurrentThread.ManagedThreadId; if (thread != Thread.CurrentThread.ManagedThreadId) throw new InvalidOperationException("Notifications API must run on the Unity thread."); }
        public static NotificationSnapshot Snapshot { get { CheckThread(); return session?.Snapshot; } }
        public static event Action<NotificationOpenContext> Opened {
            add { CheckThread(); waiting += value; session?.Subscribe(value); }
            remove { CheckThread(); waiting -= value; session?.Unsubscribe(value); }
        }
        private static NotificationSession Current { get { CheckThread(); return session is { Ready: true } ? session : throw new InvalidOperationException("Await NotificationSdk.Boot.WhenReady() and check its outcome first."); } }
        public static Task<NotificationPermissionResult> RequestPermission() { return Current.RequestPermission(); }
        public static NotificationPermissionResult RefreshPermission() { return Current.RefreshPermission(); }
        public static NotificationResult OpenSettings() { return Current.OpenSettings(); }
        public static bool GetEnabled(NotificationType type) { return Current.GetEnabled(type); }
        public static NotificationResult SetEnabled(NotificationType type, bool enabled) { return session is { Ready: true } ? Current.SetEnabled(type, enabled) : NotReady("Set enabled"); }
        public static NotificationResult SetReminder(NotificationType type, NotificationWhen when, NotificationContent contentOverride = null, DateTimeOffset? expiresAt = null) { return session is { Ready: true } ? Current.SetReminder(type, when, contentOverride, expiresAt) : NotReady("Set reminder"); }
        public static NotificationResult RemoveReminder(NotificationType type) { return session is { Ready: true } ? Current.RemoveReminder(type) : NotReady("Remove reminder"); }
        public static NotificationResult ClearDelivered(NotificationType type) { return session is { Ready: true } ? Current.ClearDelivered(type) : NotReady("Clear delivered"); }
        public static NotificationResult ClearAllDelivered() { return session is { Ready: true } ? Current.ClearDelivered(null) : NotReady("Clear all owned delivered"); }
        private static NotificationResult NotReady(string operation) { CheckThread(); return new(NotificationOutcome.NotReady, operation); }
        internal static async Task Initialize(CancellationToken token) {
            CheckThread(); token.ThrowIfCancellationRequested();
            if (session != null) throw new InvalidOperationException("Notifications has already initialized this session.");
            var settings = NotificationSettings.Current;
            host = new GameObject("RiseOn Notifications").AddComponent<NotificationHost>(); UnityEngine.Object.DontDestroyOnLoad(host.gameObject);
            try {
                var backend = NotificationPlatform.Create(host);
                var path = Path.Combine(Application.persistentDataPath, backend.Source is NotificationSource.Simulation ? "RiseOnNotifications.simulation.json" : "RiseOnNotifications.json");
                session = new(settings, new NotificationStore(path), backend, () => DateTimeOffset.UtcNow, () => Time.realtimeSinceStartupAsDouble, ReadLocalZone, () => Boot.WhenReady().IsCompletedSuccessfully && Boot.WhenReady().Result.Outcome is BootOutcome.Succeeded);
                if (waiting != null) foreach (Action<NotificationOpenContext> handler in waiting.GetInvocationList()) session.Subscribe(handler);
                await session.Initialize(); token.ThrowIfCancellationRequested(); host.session = session;
            } catch { if (host != null) UnityEngine.Object.Destroy(host.gameObject); session = null; throw; }
        }
        private static TimeZoneInfo ReadLocalZone() {
            // The OS may have changed zones since the previous foreground session.
            TimeZoneInfo.ClearCachedData(); return TimeZoneInfo.Local;
        }
        internal static void SimulateOpen(NotificationType type, string occurrence) {
            if (Current.Snapshot.Source is not NotificationSource.Simulation) throw new InvalidOperationException("SimulateOpen requires Editor simulation.");
            var id = string.IsNullOrEmpty(occurrence) ? Guid.NewGuid().ToString("N") : Guid.ParseExact(occurrence, "N").ToString("N");
            Current.Capture(new NativeOpen { native = "simulation:" + id, payload = NotificationPayload.Encode(new Occurrence { type = type.Id, id = id }) });
        }
        internal static void FinishBoot() { session?.Complete(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() { if (host != null) UnityEngine.Object.Destroy(host.gameObject); session = null; waiting = null; thread = Thread.CurrentThread.ManagedThreadId; host = null; }
    }
    internal enum NotificationStage { Initialize }
    public sealed class Notification : BootStep {
        private static bool unsupportedReported;
        private readonly BootStepSettings defaultSettings = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetUnsupported() { unsupportedReported = false; }
        internal Notification() { defaultSettings.Stages.Add(new(nameof(NotificationStage.Initialize), "Preparing reminders")); }
        public override bool CanRetry => true;
        public override Task<BootResult> RecoverAsync(BootAction action, BootContext context, CancellationToken token) {
            if (action is not BootAction.Retry) throw new InvalidOperationException("Notifications supports Retry recovery only.");
            return ExecuteAsync(context, token);
        }
        public override BootStepSettings Settings {
            get {
                if (!NotificationPlatform.Supports(Application.platform)) return defaultSettings;
                var settings = Resources.Load<NotificationSettings>(NotificationSettings.ResourceName);
                return settings == null ? defaultSettings : settings.boot;
            }
        }
        public override UnityEngine.Object SettingsOwner {
            get {
                if (NotificationPlatform.Supports(Application.platform)) return Resources.Load<NotificationSettings>(NotificationSettings.ResourceName);
                return null;
            }
        }
        public override void Declare(BootDeclaration declaration) { declaration.Stages<NotificationStage>(); }
        public override async Task<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
            context.Begin(NotificationStage.Initialize);
            if (!NotificationPlatform.Supports(Application.platform)) {
                const string reason = "Notifications is unsupported on this platform; use Android, iOS, or Editor simulation.";
                if (!unsupportedReported) { unsupportedReported = true; UnityEngine.Debug.LogError(reason); }
                return BootResult.NotApplicable(reason);
            }
            try { await NotificationSdk.Initialize(token); return BootResult.Succeeded("Notifications ledger and backend initialized"); }
            catch (OperationCanceledException) { throw; }
            catch (Exception error) { return BootResult.Failed(new BootFailure("Notifications", "Initialize", "Initialize", "Notifications failed", error.Message, new[] { BootAction.Retry }, exception: error)); }
        }
    }
}