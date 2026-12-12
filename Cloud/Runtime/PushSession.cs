using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RiseOn.Notifications.Cloud {
    internal sealed class PushSession : IDisposable {
        private readonly CancellationTokenSource lifetime = new();
        private readonly PushInstallation installation;
        private readonly Action<PushMessage, bool> receive;
        private readonly Func<NotificationPermissionResult> readPermission;
        private readonly Func<string, bool?> readChannel;
        private readonly bool android;
        private readonly Func<CancellationToken, Task> register;
        private readonly Func<TimeSpan, CancellationToken, Task> retryDelay;
        private readonly string platform;
        private readonly string version;
        private PushTransport transport;
        private Task sync;
        private bool dirty;
        private bool disposed;
        private NotificationPermission permission;
        internal string SyncDiagnostic { get; private set; } = "Idle";

        internal PushSettings Settings { get; }
        internal PushInstallation.State State => installation.Current;
        internal string Locale => string.IsNullOrEmpty(State.locale) ? PushSettings.NormalizeLocale(Settings.defaultLocale) : State.locale;
        internal IReadOnlyDictionary<string, bool?> Channels => channels;
        private readonly Dictionary<string, bool?> channels = new(StringComparer.Ordinal);

        internal PushSession(PushSettings settings, string project, Action<PushMessage, bool> receive)
            : this(settings, new PushInstallation(project, Application.isEditor), receive, NotificationSdk.RefreshPermission,
                NotificationAndroidChannels.ReadAllowed, Application.platform is RuntimePlatform.Android, Application.version) { }

        internal PushSession(PushSettings settings, PushInstallation installation, Action<PushMessage, bool> receive,
            Func<NotificationPermissionResult> readPermission, Func<string, bool?> readChannel, bool android, string version,
            Func<CancellationToken, Task> register = null, Func<TimeSpan, CancellationToken, Task> retryDelay = null) {
            Settings = settings;
            this.receive = receive;
            this.installation = installation;
            this.readPermission = readPermission;
            this.readChannel = readChannel;
            this.android = android;
            this.register = register;
            this.retryDelay = retryDelay ?? Task.Delay;
            platform = android || Application.isEditor ? "android" : "ios";
            this.version = PushSettings.VersionTopic(version);
        }

        internal void Start(string initialLocale = null, bool registerChannels = true) {
            Prepare(initialLocale, registerChannels);
            _ = QueueSync();
        }

        internal async Task StartAsync(string initialLocale = null, bool registerChannels = true, CancellationToken token = default) {
            Prepare(initialLocale, registerChannels);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, token);
            await AwaitWithCancellation(QueueSync(linked.Token, failFast: true), linked.Token);
            linked.Token.ThrowIfCancellationRequested();

            static async Task AwaitWithCancellation(Task operation, CancellationToken token) {
                token.ThrowIfCancellationRequested();
                if (!token.CanBeCanceled) { await operation; return; }
                var canceled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                using (token.Register(() => canceled.TrySetResult(true))) {
                    var completed = await Task.WhenAny(operation, canceled.Task);
                    if (ReferenceEquals(completed, canceled.Task)) throw new OperationCanceledException(token);
                    await operation;
                }
            }
        }

        private void Prepare(string initialLocale, bool registerChannels) {
            if (initialLocale != null) SaveLocale(initialLocale);
            if (android && registerChannels) foreach (var type in Settings.types)
                NotificationAndroidChannels.Register(type.channelId, type.displayName, type.channelDescription ?? "");
            transport = new PushTransport(receive);
            NotificationSdk.PermissionObserved += Observe;
            if (registerChannels) CaptureAndroidIntent();
        }

        internal PushType Type(PushTypeKey key) => Settings.FindType(key.Id) ??
            throw new ArgumentException("Select a declared Notifications Cloud type.", nameof(key));

        internal bool Allows(PushMessage message) => Settings.FindType(message.Type.Id) is { } type &&
            State.Enabled(type) && (!android || !channels.TryGetValue(type.id, out var allowed) || allowed is not false);

        internal void SetLocale(string value) {
            SaveLocale(value);
            _ = QueueSync();
        }

        private void SaveLocale(string value) {
            var normalized = string.IsNullOrWhiteSpace(value) ? "" : PushSettings.NormalizeLocale(value);
            if ((State.locale ?? "") != normalized) installation.Update(next => next.locale = normalized);
        }

        internal void SetEnabled(PushType type, bool enabled, string copyVersion) {
            if (type.requiresConsent && (enabled || copyVersion != null) && copyVersion != type.copyVersion)
                throw new ArgumentException("The decision must match the configured consent copy version.", nameof(copyVersion));
            var version = type.requiresConsent ? type.copyVersion : "";
            installation.Update(next => {
                next.decisions.RemoveAll(decision => decision.typeGuid == type.guid);
                next.decisions.Add(new() { typeGuid = type.guid, enabled = enabled, version = version,
                    changedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
            });
            PushSdk.DiscardDisabled();
            _ = QueueSync();
        }

        private void Observe(NotificationPermissionResult result) {
            CaptureAndroidIntent();
            _ = QueueSync();
        }

        private void CaptureAndroidIntent() {
            if (!android) return;
            try { transport.CaptureAndroidIntent(); }
            catch (Exception error) { UnityEngine.Debug.LogWarning("Cannot read Android push intent (" + error.GetType().Name + ")."); }
        }

        internal Task QueueSync(bool failFast = false) {
            if (disposed) return Task.CompletedTask;
            return QueueSync(lifetime.Token, failFast);
        }

        private Task QueueSync(CancellationToken token, bool failFast) {
            if (disposed) return Task.CompletedTask;
            dirty = true;
            if (sync == null || sync.IsCompleted) sync = Sync(token, failFast);
            return sync;
        }

        private async Task Sync(CancellationToken token, bool failFast = false) {
            await Task.Yield();
            var failures = 0;
            while (dirty && !token.IsCancellationRequested) {
                dirty = false;
                var phase = "permission.read";
                try {
                    var result = readPermission();
                    permission = result.Status;
                    var uncertain = result.Error != null || permission is NotificationPermission.Unknown or NotificationPermission.Pending;
                    var desired = new HashSet<string>(StringComparer.Ordinal);
                    var known = new List<string>();
                    var channelUncertain = false;
                    var anyEnabled = false;
                    foreach (var type in Settings.types) {
                        var prefix = Settings.TypeTopic(type);
                        if (!State.Enabled(type)) {
                            known.Add(prefix);
                            continue;
                        }
                        anyEnabled = true;
                        if (uncertain) continue;
                        if (permission is not NotificationPermission.Allowed) {
                            known.Add(prefix);
                            continue;
                        }
                        if (android) {
                            try { channels[type.id] = readChannel(type.channelId); }
                            catch (Exception) { channels[type.id] = null; }
                            if (channels[type.id] == null) {
                                channelUncertain = true;
                                continue;
                            }
                        }
                        known.Add(prefix);
                        if (!android || channels[type.id] is true)
                            desired.UnionWith(PushInstallation.Topics(Settings, type, Locale, platform, version));
                    }

                    var stale = State.topics.Where(topic => !desired.Contains(topic) &&
                        (!anyEnabled || (!uncertain && !channelUncertain) || known.Any(prefix => Owns(prefix, topic)))).ToArray();

                    if (desired.Count is not 0 || stale.Length is not 0) {
                        phase = "registration.start";
                        if (!State.registered) installation.Update(next => next.registered = true);
                        // The native SDK queues topic operations until registration is received.
                        await (register?.Invoke(token) ?? transport.Register(token));
                        token.ThrowIfCancellationRequested();
                    }
                    phase = "topics.remove";
                    Exception removalError = null;
                    foreach (var topic in stale) {
                        token.ThrowIfCancellationRequested();
                        if (dirty) break;
                        try {
                            await transport.SetTopic(topic, false, token);
                            token.ThrowIfCancellationRequested();
                            installation.Remember(topic, false);
                        } catch (Exception error) when (!token.IsCancellationRequested) { removalError ??= error; }
                    }
                    if (dirty) continue;
                    if (desired.Count is not 0) {
                        phase = "topics.subscribe";
                        foreach (var topic in desired.OrderBy(topic => topic, StringComparer.Ordinal)) {
                            token.ThrowIfCancellationRequested();
                            if (dirty) break;
                            // A subscribe can succeed after the process goes away.
                            installation.Remember(topic, true);
                            await transport.SetTopic(topic, true, token);
                        }
                    } else if (removalError == null && (State.registered || transport.Ready || stale.Length is not 0) &&
                        (!anyEnabled || (!uncertain && !channelUncertain))) {
                        phase = "registration.stop";
                        await transport.Unregister(token);
                        token.ThrowIfCancellationRequested();
                        installation.Update(next => next.registered = false);
                    }
                    if (removalError != null) { phase = "topics.remove"; throw removalError; }
                    SyncDiagnostic = uncertain ? "permission.read: " + (result.Error?.GetType().Name ?? permission.ToString()) :
                        channelUncertain ? "channel.read: unavailable" : "Synchronized";
                    failures = 0;
                } catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
                catch (Exception error) {
                    if (token.IsCancellationRequested) return;
                    SyncDiagnostic = phase + ": " + error.GetType().Name;
                    if (failFast) throw;
                    // Keep one cancellable synchronization worker alive through native/network failures.
                    var delay = TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, Math.Min(failures++, 5))));
                    UnityEngine.Debug.LogWarning("Push synchronization deferred (" + SyncDiagnostic + "). Retrying in " + delay.TotalSeconds + " seconds.");
                    dirty = true;
                    try { await retryDelay(delay, token); }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
                    continue;
                }
                if (SyncDiagnostic is not "Synchronized")
                    UnityEngine.Debug.LogWarning("Push synchronization deferred (" + SyncDiagnostic + "). Policy will be checked on the next refresh.");
            }

            static bool Owns(string prefix, string topic) { return topic == prefix || topic.StartsWith(prefix + ".", StringComparison.Ordinal); }
        }

#if UNITY_EDITOR || DEBUG_TOOLS
        internal Task<string> GetTestRegistrationId() {
            if (Settings.IsProduction) throw new InvalidOperationException("Test registration access requires the QA environment.");
            return transport.GetTestRegistrationId(lifetime.Token);
        }

        internal string Diagnostics() { return $"Permission: {permission}, APNs ready: {transport.ApnsReady}, FCM ready: {transport.Ready}\n" +
            $"Channels: {string.Join(", ", Channels.Select(channel => channel.Key + "=" + channel.Value))}\n" +
            $"Sync: {SyncDiagnostic}\nTopics: {string.Join(", ", State.topics)}"; }
#endif

        public void Dispose() {
            if (disposed) return;
            disposed = true;
            NotificationSdk.PermissionObserved -= Observe;
            lifetime.Cancel();
            transport?.Dispose();
            lifetime.Dispose();
        }
    }
}