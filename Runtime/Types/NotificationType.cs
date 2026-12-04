using System;
namespace RiseOn.Notifications {
    [Serializable]
    public readonly struct NotificationType : IEquatable<NotificationType> {
        private readonly string id;
        public NotificationType(string guid) { id = Guid.ParseExact(guid, "N").ToString("N"); }
        internal string Id => id;
        public bool Equals(NotificationType other) { return id == other.id; }
        public override bool Equals(object obj) { return obj is NotificationType other && Equals(other); }
        public override int GetHashCode() { return id?.GetHashCode() ?? 0; }
        public static bool operator ==(NotificationType a, NotificationType b) { return a.Equals(b); }
        public static bool operator !=(NotificationType a, NotificationType b) { return !a.Equals(b); }
        public override string ToString() { return id ?? "Uninitialized notification type"; }
    }
}