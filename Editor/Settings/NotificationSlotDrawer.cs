using System;
using System.Linq;
using RiseOn.Utils.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Notifications.Editor {
    internal sealed class NotificationSlotDrawer : OdinValueDrawer<int> {
        private static readonly (string Name, int Value)[] times = Enumerable.Range(0, 24 * 60).Select(minute => ($"{minute / 60:00}:{minute % 60:00}", minute)).ToArray();
        protected override void DrawPropertyLayout(GUIContent label) {
            if (Property.Tree.WeakTargets[0] is not NotificationSettings || Property.Parent?.Name is not "slotMinutes") { CallNextDrawer(label); return; }
            var rect = EditorGUILayout.GetControlRect(); if (label != null) rect = EditorGUI.PrefixLabel(rect, label);
            ChoiceFieldUtils.Value(rect, times, ValueEntry.SmartValue, picked => Property.Tree.DelayActionUntilRepaint(() => ValueEntry.SmartValue = picked), search: true);
        }
    }
}