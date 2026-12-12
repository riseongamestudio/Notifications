using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
namespace RiseOn.Notifications.Tests {
    [InitializeOnLoad] internal static class NotificationTestProgress {
        static NotificationTestProgress() { var api = ScriptableObject.CreateInstance<TestRunnerApi>(); api.RegisterCallbacks(new Progress()); }
        private sealed class Progress : ICallbacks {
            public void RunStarted(ITestAdaptor tests) { File.WriteAllText("Library/notifications-test-progress.txt", "Started " + tests.FullName + "\n"); }
            public void RunFinished(ITestResultAdaptor result) { File.AppendAllText("Library/notifications-test-progress.txt", "Finished " + result.ResultState + "\n"); }
            public void TestStarted(ITestAdaptor test) { File.AppendAllText("Library/notifications-test-progress.txt", "Start " + test.FullName + "\n"); }
            public void TestFinished(ITestResultAdaptor result) { File.AppendAllText("Library/notifications-test-progress.txt", result.ResultState + " " + result.Test.FullName + " " + result.Message + "\n"); }
        }
    }
}