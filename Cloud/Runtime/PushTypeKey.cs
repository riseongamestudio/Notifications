using System;

namespace RiseOn.Notifications.Cloud {
    /// <summary>A notification type ID declared in Notifications Cloud settings.</summary>
    public readonly struct PushTypeKey : IEquatable<PushTypeKey> {
        public string Id { get; }

        public PushTypeKey(string id) {
            if (!PushSettings.IsId(id)) throw new ArgumentException("Use a declared lowercase type ID.", nameof(id));
            Id = id;
        }

        public bool Equals(PushTypeKey other) => string.Equals(Id, other.Id, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is PushTypeKey other && Equals(other);
        public override int GetHashCode() => Id == null ? 0 : StringComparer.Ordinal.GetHashCode(Id);
        public override string ToString() => Id ?? "";
    }
}