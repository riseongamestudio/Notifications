using System;
using System.Collections.Generic;
using RiseOn.Bootstrapper;
using RiseOn.Propositions;
using RiseOn.Utils;
using Sirenix.OdinInspector;
using UnityEngine;
namespace RiseOn.Notifications {
    internal sealed class NotificationSettings : ScriptableObject {
        internal const string ResourceName = "RiseOnNotificationCatalog";
        [SerializeField] internal bool autoRequestPermissionOnAppOpen = true;
        [SerializeField] internal int editorPermissionSortingOrder = 31600;
        [SerializeField, MinValue(0)] internal float minimumSessionDuration;
        [SerializeField] internal string channelName = "Reminders", channelDescription = "Game reminders";
        [SerializeField] internal List<NotificationDefinition> definitions = new();
        [SerializeField] internal List<NotificationRule> rules = new();
        [SerializeField, HideInInspector] internal string hash;
        internal static NotificationSettings Current => Resources.Load<NotificationSettings>(ResourceName) ?? throw new InvalidOperationException("Create and Apply Notifications settings in Project Settings > RiseOn > Notifications.");
    }
    internal enum NotificationRuleKind { Duration, CalendarDay, DailySlots }
    [Serializable, InlineProperty, HideReferenceObjectPicker]
    internal sealed class NotificationRule {
        [SerializeField, HideInInspector] internal string id = Guid.NewGuid().ToString("N");
        [SerializeField] internal NotificationDefinition type;
        [SerializeField] internal NotificationRuleKind kind;
        [SerializeField, Indent, ShowIf("@kind == NotificationRuleKind.Duration"), SectionList(Item = "offset"), LabelText("After (hours)")] internal List<double> hours = new();
        [SerializeField, Indent, ShowIf("@kind == NotificationRuleKind.CalendarDay"), MinValue(0)] internal int days;
        [SerializeField, Indent, HideIf("@kind == NotificationRuleKind.Duration"), SectionList(Item = "time"), LabelText("Time slots")] internal List<int> slotMinutes = new();
        [SerializeField, Indent, ShowIf("@kind == NotificationRuleKind.DailySlots"), MinValue(1)] internal int count = 1;
        [SerializeField, Indent, ShowIf("@kind == NotificationRuleKind.DailySlots"), MinValue(0), LabelText("Min lead (h)")] internal double minimumLeadHours;
        [SerializeReference, LabelText("Condition"), Tooltip("Optional. Empty means unconditional. Evaluated once per rule when the app goes to the background, never by this settings page.")] internal IProposition condition;
        [SerializeReference, LabelText("Target condition"), Tooltip("Optional pure synchronous predicate. Evaluated per resolved target before content, never by this settings page. False excludes only that candidate, without backfill.")] internal INotificationTargetCondition targetCondition;
        internal IEnumerable<DateTimeOffset> Resolve(DateTimeOffset anchor, TimeZoneInfo zone) {
            if (kind is NotificationRuleKind.Duration) { foreach (var hour in hours) yield return anchor.AddHours(hour); yield break; }
            var local = TimeZoneInfo.ConvertTime(anchor, zone).DateTime;
            var slots = new List<int>(slotMinutes); slots.Sort();
            if (slots.Count is 0) throw new ArgumentException("Calendar rule needs slots.");
            if (kind is NotificationRuleKind.CalendarDay) {
                var selected = slots.Find(x => x > local.TimeOfDay.TotalMinutes);
                if (!slots.Exists(x => x > local.TimeOfDay.TotalMinutes)) selected = slots[0];
                yield return NotificationWhen.ResolveLocal(local.Date.AddDays(days).AddMinutes(selected), zone); yield break;
            }
            var emitted = 0;
            for (var day = 0; emitted < count; day++) foreach (var slot in slots) {
                var at = NotificationWhen.ResolveLocal(local.Date.AddDays(day).AddMinutes(slot), zone);
                if (at <= anchor || at < anchor.AddHours(minimumLeadHours)) continue;
                yield return at; if (++emitted == count) yield break;
            }
        }
    }
}