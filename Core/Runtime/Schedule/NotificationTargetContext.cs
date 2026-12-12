using System;
namespace RiseOn.Notifications {
    /// <summary>A pure, synchronous game predicate for one resolved rule target. Null means unconditional.</summary>
    public interface INotificationTargetCondition {
        bool Evaluate(NotificationTargetContext target);
    }
    /// <summary>The actual candidate and the single scheduling timezone captured for its plan.</summary>
    public sealed class NotificationTargetContext {
        internal NotificationTargetContext(string rule, NotificationType type, DateTimeOffset at, TimeZoneInfo timeZone) { Rule = rule; Type = type; At = at; TimeZone = timeZone; LocalTime = TimeZoneInfo.ConvertTime(at, timeZone); }
        public string Rule { get; }
        public NotificationType Type { get; }
        public DateTimeOffset At { get; }
        public TimeZoneInfo TimeZone { get; }
        public DateTimeOffset LocalTime { get; }
    }
    public sealed class NotificationTargetObservation {
        internal NotificationTargetObservation(NotificationTargetContext target, NotificationCondition result, Exception error = null) { Target = target; Result = result; Error = error; }
        public NotificationTargetContext Target { get; }
        public NotificationCondition Result { get; }
        public Exception Error { get; }
    }
}