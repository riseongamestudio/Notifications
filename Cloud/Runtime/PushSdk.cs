using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RiseOn.Bootstrapper;
using RiseOn.Firebase;
using UnityEngine;

namespace RiseOn.Notifications.Cloud {
    public static partial class PushSdk {
        public static BootStep Boot { get; } = new PushBootStep();
        private static PushSession session;
        private static Task<bool> startup;
        private static readonly Inbox receipts = new();
        private static readonly Inbox opens = new();
        private static int thread;

        public static event Action<PushMessage> ReceivedInForeground {
            add { CheckThread(); receipts.Add(value); }
            remove { CheckThread(); receipts.Remove(value); }
        }

        public static event Action<PushMessage> Opened {
            add { CheckThread(); opens.Add(value); }
            remove { CheckThread(); opens.Remove(value); }
        }

        private static string initialLocale;

        public static bool IsEnabled(PushTypeKey key) { return Current.State.Enabled(Current.Type(key)); }

        public static PushConsent GetConsent(PushTypeKey key) {
            var current = Current;
            var type = current.Type(key);
            if (!type.requiresConsent) throw new ArgumentException("This type does not require consent.", nameof(key));
            var decision = current.State.Find(type);
            return decision == null ? null : new PushConsent(decision.enabled, decision.version,
                DateTimeOffset.FromUnixTimeMilliseconds(decision.changedAt));
        }

        /// <summary>Enabling an explicit-consent type records the player's acceptance of the specified copy.</summary>
        public static void SetEnabled(PushTypeKey key, bool enabled, string copyVersion = null) {
            var current = Current;
            var type = current.Type(key);
            current.SetEnabled(type, enabled, copyVersion);
            if (consentDialogs.TryGetValue(type.id, out var dialog)) dialog.Close(null);
        }

        /// <summary>Supply the game's saved locale before Boot and whenever it changes. Pass null to use the configured default.</summary>
        public static void SetLocale(string locale) {
            CheckThread();
            var normalized = string.IsNullOrWhiteSpace(locale) ? "" : PushSettings.NormalizeLocale(locale);
            if (session == null) initialLocale = normalized;
            else session.SetLocale(normalized);
        }

        private static PushSession Current {
            get {
                CheckThread();
                return session ?? throw new InvalidOperationException("Run PushSdk.Boot and check its outcome first.");
            }
        }

        private static void CheckThread() {
            if (thread != Thread.CurrentThread.ManagedThreadId) throw new InvalidOperationException("Use PushSdk on the Unity thread.");
        }

        internal static Task<bool> InitializeAsync(CancellationToken token) {
            CheckThread();
            if (startup == null || startup.IsFaulted || startup.IsCanceled) startup = InitializeCoreAsync(token);
            return startup;

            static async Task<bool> InitializeCoreAsync(CancellationToken token) {
                CheckThread();
                if (session != null) return true;
                var settings = Resources.Load<PushSettings>(PushSettings.Resource) ??
                    throw new InvalidOperationException("Create Notifications > Cloud settings.");
                if (!settings.enabledForGame) return false;
                settings.Validate();
                if (!FirebaseInit.IsReady) throw new InvalidOperationException("FirebaseInit.Boot is not ready.");
                if (!Application.isEditor && FirebaseInit.IsSimulated) throw new InvalidOperationException("Push needs a native Firebase app.");
                var project = "simulation";
    #if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
                project = global::Firebase.FirebaseApp.DefaultInstance.Options.ProjectId;
                if (string.IsNullOrEmpty(project) || !System.Text.RegularExpressions.Regex.IsMatch(project, "^[a-z][a-z0-9-]{3,62}$"))
                    throw new InvalidOperationException("The Firebase project ID is missing or invalid.");
    #endif
                var candidate = new PushSession(settings, project, Receive);
                session = candidate;
                try { await candidate.StartAsync(initialLocale, token: token); }
                catch { if (ReferenceEquals(session, candidate)) session = null; candidate.Dispose(); throw; }
                return true;
            }
        }

        private static void Receive(PushMessage message, bool opened) {
            UnityEngine.Debug.Log("ROPush managed hop=PushSdk.Receive opened=" + opened + " id=" + message.MessageId);
            if (message.CampaignId == null) {
                if (message.Data.ContainsKey("ro_v")) UnityEngine.Debug.LogWarning("A push used an invalid RiseOn payload schema or type.");
                return;
            }
            if (session?.Allows(message) is true) (opened ? opens : receipts).Enqueue(message);
        }

        internal static void DiscardDisabled() {
            opens.Discard(message => session?.Allows(message) is not true);
            receipts.Discard(message => session?.Allows(message) is not true);
        }

#if UNITY_EDITOR || DEBUG_TOOLS
        internal static string Diagnostics() => Current.Diagnostics() + "\r\nPending receipts: " + receipts.Count + ", opens: " + opens.Count;
        internal static Task<string> GetTestRegistrationIdAsync() => Current.GetTestRegistrationId();
        internal static void Simulate(bool opened, string route) {
            var current = Current;
            var type = current.Settings.types.FirstOrDefault(candidate => current.State.Enabled(candidate)) ??
                throw new InvalidOperationException("Enable a notification type before simulating a push.");
            var message = new PushMessage(PushSource.Simulation, Guid.NewGuid().ToString("N"), "Game update", "Push simulation",
                DateTimeOffset.UtcNow, new Dictionary<string, string> {
                    ["ro_v"] = "1", ["ro_campaign_id"] = "simulation", ["ro_kind"] = type.id, ["ro_route"] = route
                });
            Receive(message, opened);
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() {
            foreach (var dialog in new List<PushConsentDialog>(consentDialogs.Values)) dialog.Close(null);
            consentDialogs.Clear();
            consentRequests.Clear();
            initialLocale = null;
            session?.Dispose();
            session = null;
            startup = null;
            opens.Clear();
            receipts.Clear();
            thread = Thread.CurrentThread.ManagedThreadId;
            PushBootStep.Reset();
        }

        private sealed class Inbox {
            private readonly Queue<PushMessage> pending = new();
            private Action<PushMessage> handlers;
            private bool dispatching;
            internal int Count => pending.Count;

            internal void Add(Action<PushMessage> handler) { handlers += handler; Dispatch(); }
            internal void Remove(Action<PushMessage> handler) { handlers -= handler; }
            internal void Enqueue(PushMessage value) { pending.Enqueue(value); Dispatch(); }

            internal void Discard(Predicate<PushMessage> predicate) {
                var count = pending.Count;
                for (var i = 0; i < count; i++) {
                    var item = pending.Dequeue();
                    if (!predicate(item)) pending.Enqueue(item);
                }
            }

            internal void Clear() { pending.Clear(); handlers = null; dispatching = false; }

            private void Dispatch() {
                if (dispatching) return;
                dispatching = true;
                try {
                    while (handlers != null && pending.Count > 0) {
                        var value = pending.Dequeue();
                        foreach (Action<PushMessage> handler in handlers.GetInvocationList()) {
                            try { handler(value); }
                            catch (Exception error) { UnityEngine.Debug.LogWarning("Push callback failed (" + error.GetType().Name + ")."); }
                        }
                    }
                } finally { dispatching = false; }
            }
        }
    }

    internal enum PushBootStage { Initialize }

    internal sealed class PushBootStep : BootStep {
        private static bool reportedUnsupported;
        private readonly Func<CancellationToken, Task> waitUntilReady;
        private readonly Func<CancellationToken, Task<bool>> initialize;

        internal PushBootStep(Func<CancellationToken, Task> waitUntilReady = null, Func<CancellationToken, Task<bool>> initialize = null) {
            this.waitUntilReady = waitUntilReady ?? FirebaseInit.WaitUntilReadyAsync;
            this.initialize = initialize ?? PushSdk.InitializeAsync;
        }
        internal static void Reset() => reportedUnsupported = false;

        public override string Name => "Notifications Cloud";
        public override bool CanRetry => true;

        public override BootStepSettings CreateDefaults() {
            var settings = new BootStepSettings { Background = true };
            settings.Stages.Add(new(nameof(PushBootStage.Initialize), "Preparing push notifications"));
            return settings;
        }

        public override void Declare(BootDeclaration declaration) {
            declaration.Stages<PushBootStage>();
            if (Application.isEditor || Application.platform is RuntimePlatform.Android or RuntimePlatform.IPhonePlayer) {
                declaration.Requires(FirebaseInit.Boot);
                declaration.Requires(NotificationSdk.Boot);
            }
        }

        public override async Task<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
            token.ThrowIfCancellationRequested();
            context?.Begin(PushBootStage.Initialize);
            if (!NotificationPlatformSupported()) {
                const string reason = "Push notifications support Android, iOS and Editor simulation.";
                if (!reportedUnsupported) { reportedUnsupported = true; UnityEngine.Debug.LogError(reason); }
                return BootResult.NotApplicable(reason);
            }
            try {
                await waitUntilReady(token);
                token.ThrowIfCancellationRequested();
                var initialized = await initialize(token);
#if UNITY_IOS && !UNITY_EDITOR
                PushTransport.LogDelegate("after-boot");
#endif
                return initialized ? BootResult.Succeeded("Push policy and callbacks ready") :
                    BootResult.Skipped("Notifications Cloud disabled in project settings");
            } catch (OperationCanceledException) when (token.IsCancellationRequested) {
                return BootResult.Canceled("Push startup canceled");
            } catch (Exception error) {
                return BootResult.Failed(new BootFailure("Notifications Cloud", error.GetType().Name, "Initialize",
                    "Push setup failed", error.Message, new[] { BootAction.Retry }, exception: error));
            }
        }

        public override Task<BootResult> RecoverAsync(BootAction action, BootContext context, CancellationToken token) {
            if (action is not BootAction.Retry) throw new ArgumentException("Push initialization supports Retry.", nameof(action));
            return ExecuteAsync(context, token);
        }

        private static bool NotificationPlatformSupported() { return Application.isEditor ||
            Application.platform is RuntimePlatform.Android or RuntimePlatform.IPhonePlayer; }
    }
}