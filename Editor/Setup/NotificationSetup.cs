using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Notifications;
using UnityEditor;
using UnityEngine;
using NativeSettings = Unity.Notifications.NotificationSettings;
namespace RiseOn.Notifications.Editor {
    [Serializable] internal sealed class NativeValues {
        public List<string> m_Keys = new(), m_Values = new();
        internal string Get(string key) { var index = m_Keys.IndexOf(key); return index < 0 || index >= m_Values.Count ? null : m_Values[index]; }
    }
    [Serializable] internal sealed class NativeIcon { public string Id; public NotificationIconType Type; public Texture2D Asset; }
    internal sealed class NotificationNativeData : ScriptableObject {
        public NativeValues m_iOSNotificationSettingsValues = new(), m_AndroidNotificationSettingsValues = new();
        public List<NativeIcon> DrawableResources = new();
    }
    internal sealed class NotificationNativeUndo : ScriptableObject { public string json; }
    [InitializeOnLoad]
    internal static class NotificationSetup {
        internal const string Path = "ProjectSettings/NotificationsSettings.asset";
        private static NotificationNativeUndo undo;
        private static string observed;
        static NotificationSetup() { Undo.undoRedoPerformed += RestoreUndo; }
        internal static NotificationNativeData Read() {
            var value = ScriptableObject.CreateInstance<NotificationNativeData>(); value.hideFlags = HideFlags.HideAndDontSave;
            if (File.Exists(Path)) EditorJsonUtility.FromJsonOverwrite(File.ReadAllText(Path), value);
            return value;
        }
        internal static string[] Issues(bool icons) {
            var data = Read();
            try {
                var issues = new List<string>();
                if (!File.Exists(Path) || data.m_iOSNotificationSettingsValues.Get("UnityNotificationRequestAuthorizationOnAppLaunch") is not "False") issues.Add("Disable Unity iOS Request Authorization on App Launch with Apply local notification setup.");
                if (data.m_AndroidNotificationSettingsValues.Get("UnityNotificationAndroidRescheduleOnDeviceRestart") is not "True") issues.Add("Enable Unity Android reschedule on restart with Apply local notification setup.");
                if (data.m_AndroidNotificationSettingsValues.Get("UnityNotificationAndroidScheduleExactAlarms") is not "0") issues.Add("Use inexact Android notifications with Apply local notification setup.");
                if (icons && !data.DrawableResources.Any(x => x.Id is NotificationPlatform.SmallIcon && x.Type is NotificationIconType.Small && x.Asset != null)) issues.Add("Assign a monochrome Android small icon on this page; application-icon fallback is not supported.");
                if (icons) foreach (var binding in data.DrawableResources.Where(x => x.Id is NotificationPlatform.SmallIcon or NotificationPlatform.LargeIcon && x.Asset != null)) {
                    if (!binding.Asset.isReadable) issues.Add("Enable Read/Write on the Notifications icon texture: " + AssetDatabase.GetAssetPath(binding.Asset));
                    var minimum = binding.Type is NotificationIconType.Small ? 48 : 192;
                    if (binding.Asset.width != binding.Asset.height || binding.Asset.width < minimum) issues.Add("Notifications " + binding.Type + " icon must be square and at least " + minimum + " × " + minimum + " pixels: " + AssetDatabase.GetAssetPath(binding.Asset));
                }
                return issues.ToArray();
            } finally { UnityEngine.Object.DestroyImmediate(data); }
        }
        internal static void Apply() {
            Change("Apply local notification setup", () => {
                NativeSettings.iOSSettings.RequestAuthorizationOnAppLaunch = false;
                NativeSettings.AndroidSettings.RescheduleOnDeviceRestart = true;
                NativeSettings.AndroidSettings.ExactSchedulingOption = 0;
            });
        }
        internal static void Bind(Texture2D value, bool large) {
            Change("Change Notifications icon", () => {
                var id = large ? NotificationPlatform.LargeIcon : NotificationPlatform.SmallIcon;
                NativeSettings.AndroidSettings.RemoveDrawableResource(id);
                if (value != null) NativeSettings.AndroidSettings.AddDrawableResource(id, value, large ? NotificationIconType.Large : NotificationIconType.Small);
            });
        }
        private static void Change(string label, Action action) {
            if (undo == null) { undo = ScriptableObject.CreateInstance<NotificationNativeUndo>(); undo.hideFlags = HideFlags.HideAndDontSave; }
            undo.json = File.Exists(Path) ? File.ReadAllText(Path) : "";
            Undo.RecordObject(undo, label); action(); undo.json = File.ReadAllText(Path); observed = undo.json;
            Undo.FlushUndoRecordObjects();
        }
        private static void RestoreUndo() {
            if (undo == null || observed == undo.json) return;
            if (undo.json.Length is 0) { if (File.Exists(Path)) File.Delete(Path); }
            else File.WriteAllText(Path, undo.json);
            if (undo.json.Length > 0) {
                foreach (var manager in Resources.FindObjectsOfTypeAll<ScriptableObject>().Where(x => x.GetType().FullName is "Unity.Notifications.NotificationSettingsManager")) EditorJsonUtility.FromJsonOverwrite(undo.json, manager);
                var data = Read();
                try {
                    // Vendor setting objects cache Value separately from their serialized collections.
                    if (data.m_iOSNotificationSettingsValues.Get("UnityNotificationRequestAuthorizationOnAppLaunch") is { } authorization) NativeSettings.iOSSettings.RequestAuthorizationOnAppLaunch = bool.Parse(authorization);
                    if (data.m_AndroidNotificationSettingsValues.Get("UnityNotificationAndroidRescheduleOnDeviceRestart") is { } restart) NativeSettings.AndroidSettings.RescheduleOnDeviceRestart = bool.Parse(restart);
                    if (data.m_AndroidNotificationSettingsValues.Get("UnityNotificationAndroidScheduleExactAlarms") is { } exact) NativeSettings.AndroidSettings.ExactSchedulingOption = (AndroidExactSchedulingOption)int.Parse(exact, System.Globalization.CultureInfo.InvariantCulture);
                } finally { UnityEngine.Object.DestroyImmediate(data); }
                File.WriteAllText(Path, undo.json);
            }
            observed = undo.json; SettingsService.RepaintAllSettingsWindow();
        }
    }
}