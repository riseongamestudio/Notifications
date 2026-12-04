using System;
using UnityEngine;
namespace RiseOn.Notifications {
    [Serializable] internal sealed class NotificationPayload {
        public string owner;
        public int version;
        public string type, occurrence;
        internal static string Encode(Occurrence value) { return JsonUtility.ToJson(new NotificationPayload { owner = "com.riseon.notifications", version = 1, type = value.type, occurrence = value.id }); }
        internal static NotificationPayload Decode(string value) {
            if (string.IsNullOrEmpty(value) || !value.Contains("com.riseon.notifications")) return null;
            var parsed = JsonUtility.FromJson<NotificationPayload>(value);
            if (parsed == null || parsed.owner is not "com.riseon.notifications") return null;
            if (parsed.version is not 1) throw new FormatException("UnsupportedPayload: Notifications schema " + parsed.version);
            if (!Guid.TryParseExact(parsed.type, "N", out _) || !Guid.TryParseExact(parsed.occurrence, "N", out _)) throw new FormatException("MalformedPayload: invalid definition/occurrence GUID.");
            return parsed;
        }
    }
}