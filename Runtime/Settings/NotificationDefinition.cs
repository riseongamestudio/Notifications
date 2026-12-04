using System;
using Sirenix.OdinInspector;
using UnityEngine;
namespace RiseOn.Notifications {
    internal sealed class NotificationDefinition : ScriptableObject {
        [SerializeField] internal string key = "NewReminder";
        [SerializeField] internal string displayName = "New reminder";
        [SerializeReference] internal NotificationContentSource content = new NotificationContentLiteral();
        [SerializeField, HideInInspector] internal string guid;
        internal NotificationType Type => new(guid);
    }
}