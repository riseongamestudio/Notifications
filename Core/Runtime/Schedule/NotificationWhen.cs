using System;
namespace RiseOn.Notifications {
    public readonly struct NotificationWhen {
        private readonly DateTimeOffset at;
        private readonly DateTime local;
        private readonly TimeSpan delay;
        private readonly int kind;
        private NotificationWhen(DateTimeOffset at, DateTime local, TimeSpan delay, int kind) { this.at = at; this.local = local; this.delay = delay; this.kind = kind; }
        public static NotificationWhen At(DateTimeOffset instant) { return new(instant, default, default, 1); }
        public static NotificationWhen After(TimeSpan delay) { return new(default, default, delay, 2); }
        public static NotificationWhen Local(DateTime date, TimeSpan time) { return new(default, date.Date.Add(time), default, 3); }
        internal DateTimeOffset Resolve(DateTimeOffset now, TimeZoneInfo zone) {
            return kind switch { 1 => at, 2 => now.Add(delay), 3 => ResolveLocal(local, zone), _ => throw new ArgumentException("Choose At, After, or Local.") };
        }
        internal bool IsLocal => kind is 3;
        internal string Original => kind switch { 1 => "At " + at.ToString("O"), 2 => "After " + delay, 3 => "Local " + local.ToString("O"), _ => "Invalid" };
        internal static DateTimeOffset ResolveLocal(DateTime value, TimeZoneInfo zone) {
            value = DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(value) || zone.IsAmbiguousTime(value)) throw new ArgumentException("Invalid or ambiguous local time: " + value.ToString("O") + " in " + zone.Id);
            return new DateTimeOffset(value, zone.GetUtcOffset(value));
        }
    }
}