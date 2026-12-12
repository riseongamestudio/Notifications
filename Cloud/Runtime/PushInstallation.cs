using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace RiseOn.Notifications.Cloud {
    internal sealed class PushInstallation {
        [Serializable]
        internal sealed class Decision {
            public string typeGuid;
            public bool enabled;
            public string version;
            public long changedAt;
        }

        [Serializable]
        internal sealed class State {
            public string locale;
            public bool registered;
            public List<Decision> decisions = new();
            public List<string> topics = new();

            internal Decision Find(PushType type) { return decisions.FirstOrDefault(decision => decision.typeGuid == type.guid); }
            internal bool? ConsentChoice(PushType type) {
                var decision = Find(type);
                return decision != null && decision.version == type.copyVersion ? decision.enabled : null;
            }

            internal bool Enabled(PushType type) {
                var decision = Find(type);
                if (type.requiresConsent) return ConsentChoice(type) is true;
                return decision == null || (!string.IsNullOrEmpty(decision.version) || decision.enabled);
            }
        }

        private readonly string path;
        internal State Current { get; private set; }

        internal PushInstallation(string project, bool simulation) : this(InstallationPath(simulation ? "simulation" : project)) { }

        internal PushInstallation(string path) {
            this.path = path;
            Current = File.Exists(path) ? JsonUtility.FromJson<State>(File.ReadAllText(path)) : new State();
            if (Current?.topics == null) throw new InvalidDataException("The push installation state is invalid.");
            Current.decisions ??= new();
        }

        private static string InstallationPath(string name) {
            var directory = Application.persistentDataPath;
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var noBackup = activity.Call<AndroidJavaObject>("getNoBackupFilesDir");
            directory = noBackup.Call<string>("getAbsolutePath");
#elif UNITY_IOS && !UNITY_EDITOR
            directory = PushTransport.InstallationDirectory();
#endif
            return Path.Combine(directory, "RiseOnPush." + name + ".json");
        }

        internal void Update(Action<State> edit) {
            var next = JsonUtility.FromJson<State>(JsonUtility.ToJson(Current));
            edit(next);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(next));
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
            Current = next;
        }

        internal void Remember(string topic, bool subscribed) {
            if (Current.topics.Contains(topic) == subscribed) return;
            Update(next => {
                if (subscribed) next.topics.Add(topic);
                else next.topics.Remove(topic);
            });
        }

        internal static IEnumerable<string> Topics(PushSettings settings, PushType type, string locale, string platform, string version) {
            var prefix = settings.TypeTopic(type);
            if (type.requiresConsent) {
                yield return prefix;
                yield break;
            }
            yield return prefix + ".all";
            yield return prefix + ".lang." + locale;
            yield return prefix + ".platform." + platform;
            yield return prefix + ".version." + version;
            if (settings.qaTopic && !settings.IsProduction) yield return prefix + ".qa";
        }
    }
}