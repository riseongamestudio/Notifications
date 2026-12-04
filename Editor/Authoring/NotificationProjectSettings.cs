using System;
using System.IO;
using System.Linq;
using RiseOn.Utils;
using RiseOn.Utils.Editor;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Notifications.Editor {
    internal sealed class NotificationProjectSettings : ScriptableObject {
        internal const string Folder = "Assets/RiseOn/Notifications";
        internal const string Path = Folder + "/Editor/Notifications.asset";
        [SerializeField] internal string outputNamespace = "Game", outputAssembly = "Assembly-CSharp";
        [SerializeField, HideInInspector] internal NotificationSettings data;
        internal static NotificationProjectSettings Find() {
            var paths = AssetFindUtils.Paths("t:NotificationProjectSettings").ToArray();
            if (paths.Length > 1) throw new InvalidOperationException("Multiple Notifications authoring assets: " + string.Join(", ", paths));
            return paths.Length is 0 ? null : AssetDatabase.LoadAssetAtPath<NotificationProjectSettings>(paths[0]);
        }
        internal static NotificationProjectSettings Create() {
            if (Find() != null) throw new InvalidOperationException("Notifications settings already exist.");
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)); AssetDatabase.Refresh();
            var asset = CreateInstance<NotificationProjectSettings>(); asset.data = CreateInstance<NotificationSettings>(); asset.data.name = "Notification authoring";
            AssetDatabase.CreateAsset(asset, Path); AssetDatabase.AddObjectToAsset(asset.data, asset); Undo.RegisterCreatedObjectUndo(asset, "Create Notifications settings"); DeferredSave.Request(asset); return asset;
        }
        internal NotificationDefinition Add(NotificationDefinition duplicate = null) {
            Directory.CreateDirectory(Folder + "/Editor/Definitions"); AssetDatabase.Refresh();
            var item = duplicate == null ? CreateInstance<NotificationDefinition>() : Instantiate(duplicate);
            item.key = duplicate == null ? "NewReminder" : duplicate.key + "Copy";
            var path = AssetDatabase.GenerateUniqueAssetPath(Folder + "/Editor/Definitions/" + item.key + ".asset");
            AssetDatabase.CreateAsset(item, path); Undo.RegisterCreatedObjectUndo(item, "Create notification type");
            item.guid = AssetDatabase.AssetPathToGUID(path); EditorUtility.SetDirty(item);
            Undo.RecordObject(data, "Add notification type"); data.definitions.Add(item); EditorUtility.SetDirty(data); DeferredSave.Request(data); return item;
        }
    }
}