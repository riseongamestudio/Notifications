using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RiseOn.Notifications.Cloud {
    public enum PushSource { Android, IOS, Simulation }

    public sealed class PushMessage {
        public PushSource Source { get; }
        public string MessageId { get; }
        public string Title { get; }
        public string Body { get; }
        public DateTimeOffset ObservedAt { get; }
        public IReadOnlyDictionary<string, string> Data { get; }
        public PushTypeKey Type { get; }
        public string CampaignId { get; }
        public string Route { get; }

        internal PushMessage(PushSource source, string messageId, string title, string body, DateTimeOffset observedAt, IEnumerable<KeyValuePair<string, string>> data) {
            Source = source;
            MessageId = messageId;
            Title = title;
            Body = body;
            ObservedAt = observedAt;
            var copy = new Dictionary<string, string>(StringComparer.Ordinal);
            if (data != null) foreach (var pair in data) copy[pair.Key] = pair.Value;
            Data = new ReadOnlyDictionary<string, string>(copy);
            if (!copy.TryGetValue("ro_v", out var version) || version is not "1" ||
                !copy.TryGetValue("ro_kind", out var kind) || !PushSettings.IsId(kind) ||
                !copy.TryGetValue("ro_campaign_id", out var campaign) || string.IsNullOrWhiteSpace(campaign)) return;
            Type = new PushTypeKey(kind);
            CampaignId = campaign;
            if (copy.TryGetValue("ro_route", out var route) && IsInternalRoute(route)) Route = route;
        }

        internal static bool IsInternalRoute(string value) {
            if (string.IsNullOrEmpty(value) || value.Length > 256 || value.StartsWith("/", StringComparison.Ordinal)) return false;
            foreach (var segment in value.Split('/')) {
                if (segment is "" or "." or "..") return false;
                foreach (var c in segment) if (!(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_' or '.')) return false;
            }
            return true;
        }
    }

    public sealed class PushConsent {
        public bool Accepted { get; }
        public string CopyVersion { get; }
        public DateTimeOffset ChangedAt { get; }

        internal PushConsent(bool accepted, string copyVersion, DateTimeOffset changedAt) {
            Accepted = accepted;
            CopyVersion = copyVersion;
            ChangedAt = changedAt;
        }
    }
}