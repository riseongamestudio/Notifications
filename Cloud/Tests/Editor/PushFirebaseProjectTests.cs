using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;

namespace RiseOn.Notifications.Cloud.Tests {
    public sealed class PushFirebaseProjectTests {
        [TestCase("android", "review-project")]
        [TestCase("ios", "review-project")]
        [TestCase("both", "review-project")]
        [TestCase("conflict", null)]
        [TestCase("none", null)]
        [TestCase("duplicate", null)]
        [TestCase("unreadable", null)]
        [TestCase("wrong-app", null)]
        [TestCase("invalid-project", null)]
        public void SenderVerifiesEveryPresentConfig(string scenario, string expected) {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var editor = Array.Find(AppDomain.CurrentDomain.GetAssemblies(), assembly => assembly.GetName().Name is "RiseOn.Firebase.Editor");
            var files = editor.GetType("RiseOn.Firebase.Editor.FirebaseProjectFiles", true);
            var config = editor.GetType("RiseOn.Firebase.Editor.FirebaseConfigFile", true);
            var facade = editor.GetType("RiseOn.Firebase.Editor.FirebaseMessagingEditor", true);
            var android = files.GetField("android", flags);
            var ios = files.GetField("ios", flags);
            var previousAndroid = android.GetValue(null);
            var previousIos = ios.GetValue(null);
            var ctor = config.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)[0];
            try {
                var androidId = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
                var iosId = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS);
                android.SetValue(null, ctor.Invoke(new object[] {
                    scenario is "ios" or "none" ? Array.Empty<string>() : new[] { "Assets/synthetic-android" },
                    scenario is "ios" or "none" ? null : "review-project", new[] { androidId }, null }));
                ios.SetValue(null, ctor.Invoke(new object[] {
                    scenario is "android" or "none" ? Array.Empty<string>() : scenario is "duplicate" ? new[] { "Assets/synthetic-ios", "Assets/synthetic-ios2" } : new[] { "Assets/synthetic-ios" },
                    scenario is "android" or "none" ? null : scenario is "conflict" ? "other-project" : scenario is "invalid-project" ? "INVALID" : "review-project",
                    new[] { scenario is "wrong-app" ? "wrong.app" : iosId }, scenario is "unreadable" ? "synthetic read failure" : null }));
                Assert.That(facade.GetProperty("VerifiedProjectId").GetValue(null), Is.EqualTo(expected));
                if (scenario is "android" or "ios")
                    Assert.That(facade.GetMethod("GetVerifiedProjectId").Invoke(null, new object[] { scenario is "ios" ? BuildTarget.iOS : BuildTarget.Android }), Is.EqualTo(expected));
            } finally {
                android.SetValue(null, previousAndroid);
                ios.SetValue(null, previousIos);
            }
        }
    }
}