using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
namespace RiseOn.Notifications {
    [Serializable] internal sealed class NotificationLedger {
        public int version = 1;
        public int nextAndroid = -2;
        public long anchor;
        public List<Desired> desired = new();
        public List<Preference> preferences = new();
        public List<Occurrence> owned = new();
        public List<OpenRecord> opens = new();
        public List<string> dispatched = new();
        internal NotificationLedger Copy() { return JsonUtility.FromJson<NotificationLedger>(JsonUtility.ToJson(this)); }
        internal void Validate() {
            if (version is not 1 || nextAndroid >= -1 || desired == null || preferences == null || owned == null || opens == null || dispatched == null) throw new InvalidDataException("Invalid Notifications ledger structure/version.");
            if (desired.Select(x => x.type).Distinct().Count() != desired.Count || owned.Select(x => x.id).Distinct().Count() != owned.Count || opens.Select(x => x.id).Distinct().Count() != opens.Count) throw new InvalidDataException("Duplicate ledger identities.");
            if (preferences.Select(x => x.type).Distinct().Count() != preferences.Count || dispatched.Distinct().Count() != dispatched.Count || owned.Select(x => x.native).Distinct().Count() != owned.Count || owned.Any(x => string.IsNullOrWhiteSpace(x.native))) throw new InvalidDataException("Duplicate or missing ledger preference/native identities.");
            foreach (var entry in desired) { DateTimeOffset.FromUnixTimeMilliseconds(entry.at); if (entry.expiry is not 0) DateTimeOffset.FromUnixTimeMilliseconds(entry.expiry); if (entry.hasOverride) { if (entry.content == null) throw new InvalidDataException("Desired content override is missing."); entry.content.Validate(); } }
            foreach (var entry in opens) DateTimeOffset.FromUnixTimeMilliseconds(entry.observed);
            foreach (var id in desired.Select(x => x.type).Concat(preferences.Select(x => x.type)).Concat(owned.SelectMany(x => new[] {x.type, x.id})).Concat(opens.SelectMany(x => new[] {x.type, x.id})).Concat(dispatched)) if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("Invalid ledger GUID: " + id);
        }
    }
    [Serializable] internal sealed class Desired { public string type, original; public long at, expiry; public bool hasOverride; public NotificationContent content; }
    [Serializable] internal sealed class Preference { public string type; public bool enabled; }
    [Serializable] internal sealed class Occurrence { public string id, type, native, source; public long at; public bool pending, requested; public NotificationContent content; }
    [Serializable] internal sealed class OpenRecord { public string id, type, native; public long observed; public NotificationSource source; internal NotificationOpenContext Context => new(type, id, native, source, observed); }
    internal interface INotificationStore { NotificationLedger Load(); void Save(NotificationLedger value); }
    [Serializable] internal sealed class NotificationLedgerHeader { public int version; }
    internal sealed class NotificationStore : INotificationStore {
        private readonly string path;
        internal NotificationStore(string path) { this.path = path; }
        public NotificationLedger Load() {
            if (!File.Exists(path)) return new();
            var json = File.ReadAllText(path);
            if (JsonUtility.FromJson<NotificationLedgerHeader>(json)?.version is not 1) throw new InvalidDataException("Notifications ledger has a missing or unsupported version: " + path);
            var value = JsonUtility.FromJson<NotificationLedger>(json);
            if (value == null) throw new InvalidDataException("Notifications ledger is empty: " + path);
            value.Validate(); return value;
        }
        public void Save(NotificationLedger value) {
            value.Validate(); Directory.CreateDirectory(Path.GetDirectoryName(path));
            var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(value)); var temp = path + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)) { file.Write(bytes, 0, bytes.Length); file.Flush(true); }
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
    }
}