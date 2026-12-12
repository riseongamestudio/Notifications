using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace RiseOn.Notifications.Cloud {
    [Serializable]
    internal sealed class PushType {
        [SerializeField, HideInInspector] internal string guid = Guid.NewGuid().ToString("N");
        [SerializeField] internal string id;
        [SerializeField] internal string displayName;
        [SerializeField] internal bool requiresConsent;
        [SerializeField] internal string channelId;
        [SerializeField] internal string channelDescription;
        [SerializeField] internal string topicSuffix;
        [SerializeField] internal string copyVersion;
        [SerializeField] internal string consentTitle;
        [SerializeField, TextArea] internal string consentBody;
        [SerializeField] internal string accept;
        [SerializeField] internal string decline;
        [SerializeField] internal GameObject viewPrefab;
        [SerializeField] internal int sortingOrder = 16000;

        internal bool HasDialogCopy => !string.IsNullOrWhiteSpace(consentTitle) && !string.IsNullOrWhiteSpace(consentBody) &&
            !string.IsNullOrWhiteSpace(accept) && !string.IsNullOrWhiteSpace(decline) &&
            !string.Equals(accept.Trim(), decline.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    internal sealed class PushSettings : ScriptableObject {
        internal const string Resource = "RiseOnPushSettings";
        [SerializeField] internal bool enabledForGame = true;
        [SerializeField] internal string gameSlug = "";
        [SerializeField] internal string environment = "qa";
        [SerializeField] internal string defaultLocale = "en";
        [SerializeField] internal bool qaTopic;
        [SerializeField] internal Color32 accentColor = new(255, 255, 255, 255);
        [SerializeField] internal bool useAccentColor;
        [SerializeField] internal bool iosProductionSigning;
        [SerializeField] internal bool iosImageExtension;
        [SerializeField] internal List<PushType> types = new() {
            new() { id = "event", displayName = "Game events", channelId = "com.riseon.notifications.cloud",
                channelDescription = "Game events", topicSuffix = "event" }
        };

        internal bool HasNamespace => IsId(gameSlug) && environment is "qa" or "prod";
        internal string Prefix => "ro." + gameSlug + "." + environment;
        internal bool IsProduction => environment is "prod";
        internal PushType DefaultType => types?.FirstOrDefault(type => type != null && !type.requiresConsent);
        internal PushType FindType(string id) => types?.FirstOrDefault(type => type != null && type.id == id);
        internal string TypeTopic(PushType type) => Prefix + "." + type.topicSuffix;
        internal static bool IsId(string value) => Regex.IsMatch(value ?? "", @"\A[a-z0-9][a-z0-9-]{0,62}\z");

        internal void Validate() {
            if (!HasNamespace) throw new InvalidOperationException("Set a lowercase game slug and select QA or Production in Notifications > Cloud.");
            ValidateTypes();
            NormalizeLocale(defaultLocale);
        }

        internal void ValidateTypes() {
            if (types == null || types.Count is 0) throw new InvalidOperationException("Declare at least one notification type.");
            var identities = new HashSet<string>(StringComparer.Ordinal);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var channels = new HashSet<string>(StringComparer.Ordinal);
            var topics = new HashSet<string>(StringComparer.Ordinal);
            foreach (var type in types) {
                if (type == null || !Guid.TryParseExact(type.guid, "N", out var identity) || identity.ToString("N") != type.guid || !identities.Add(type.guid))
                    throw new InvalidOperationException("Every notification type needs a unique persistent GUID. Restore the settings asset or recreate the type.");
                if (!IsId(type.id) || !ids.Add(type.id) || string.IsNullOrWhiteSpace(type.displayName))
                    throw new InvalidOperationException("Every notification type needs a unique lowercase ID and a display name.");
                if (!Regex.IsMatch(type.channelId ?? "", @"\A[a-z0-9][a-z0-9._-]{0,99}\z") ||
                    type.channelId is "com.riseon.notifications.reminders" || !channels.Add(type.channelId))
                    throw new InvalidOperationException("Give each notification type a unique Android channel ID separate from local reminders.");
                if (!IsId(type.topicSuffix) || !topics.Add(type.topicSuffix))
                    throw new InvalidOperationException("Give each notification type a unique lowercase topic suffix.");
                if (type.requiresConsent && string.IsNullOrWhiteSpace(type.copyVersion))
                    throw new InvalidOperationException("Set a consent copy version for every type that requires explicit consent.");
            }
        }

        internal static string NormalizeLocale(string value) {
            if (string.IsNullOrWhiteSpace(value) || !Regex.IsMatch(value, @"\A[a-zA-Z]{2,8}(-[a-zA-Z0-9]{1,8})*\z"))
                throw new ArgumentException("Use a BCP 47 locale, such as en or vi-VN.", nameof(value));
            return CultureInfo.GetCultureInfo(value).Name.ToLowerInvariant();
        }

        internal static string VersionTopic(string value) {
            var match = Regex.Match(value ?? "", @"\A([0-9]+)\.([0-9]+)(?:[.\-+]|\z)");
            if (!match.Success) throw new ArgumentException("Set a game version with numeric major and minor components.", nameof(value));
            return match.Groups[1].Value + "_" + match.Groups[2].Value;
        }
    }
}