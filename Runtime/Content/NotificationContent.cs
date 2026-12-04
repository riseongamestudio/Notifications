using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using RiseOn.Utils;
using UnityEngine;
namespace RiseOn.Notifications {
    [Serializable, Sirenix.OdinInspector.InlineProperty, Sirenix.OdinInspector.HideReferenceObjectPicker]
    public sealed class NotificationContent {
        [SerializeField] private string title, body, locale;
        public NotificationContent() { }
        public NotificationContent(string title, string body, string locale = null) { this.title = title; this.body = body; this.locale = locale; }
        public string Title => title;
        public string Body => body;
        public string Locale => locale;
        internal void Validate() { if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body)) throw new ArgumentException("Notification title and body are required."); }
    }
    [Serializable]
    public abstract class NotificationContentSource { public abstract NotificationContent Resolve(); }
    [Serializable, TypeRegistryItem("Literal")]
    public class NotificationContentLiteral : NotificationContentSource {
        [SerializeField, SectionList(Item = "variant")] internal List<NotificationContent> variants = new();
        public override NotificationContent Resolve() {
            if (variants.Count is 0) throw new InvalidOperationException("Add at least one content variant.");
            var content = variants[UnityEngine.Random.Range(0, variants.Count)];
            if (content == null) throw new InvalidOperationException("Content variant is missing.");
            content.Validate(); return content;
        }
    }
}