using System;
using System.Linq;
using RiseOn.Utils.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Notifications.Editor {
    internal sealed class NotificationDefinitionDrawer : OdinValueDrawer<NotificationDefinition> {
        protected override void DrawPropertyLayout(GUIContent label) {
            if (Property.Tree.WeakTargets[0] is not NotificationSettings settings) { CallNextDrawer(label); return; }
            var choices = new[] { (Name: "None", Value: (NotificationDefinition)null) }.Concat(settings.definitions.Where(x => x != null).Select(x => (x.displayName + " (" + x.key + ")", x))).ToArray();
            ChoiceFieldUtils.Value(label ?? new GUIContent("Notification type"), choices, ValueEntry.SmartValue, picked => Property.Tree.DelayActionUntilRepaint(() => ValueEntry.SmartValue = picked));
        }
    }
}