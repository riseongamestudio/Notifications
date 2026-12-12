using System;
using System.Threading.Tasks;
using RiseOn.Debug;
using UnityEngine;

namespace RiseOn.Notifications.Cloud.Debug {
    internal static partial class PushCommands {
        [DebugAction("Show push status", Category = "Notifications Cloud")]
        private static DebugResult Status() {
            try { return DebugResult.Success(PushSdk.Diagnostics()); }
            catch (InvalidOperationException error) { return DebugResult.Unavailable(error.Message); }
        }

        [DebugAction("Copy QA registration ID", Category = "Notifications Cloud", Confirmation = "Copy the QA device registration ID to the clipboard?")]
        private static async Task<DebugResult> CopyRegistrationId() {
            try {
                GUIUtility.systemCopyBuffer = await PushSdk.GetTestRegistrationIdAsync();
                return DebugResult.Success("QA registration ID copied (Android uses FID targeting).");
            } catch (Exception error) { return DebugResult.Failed("Could not copy a QA registration ID (" + error.GetType().Name + ")."); }
        }

        [DebugAction("Simulate foreground push", Category = "Notifications Cloud")]
        private static DebugResult Foreground() {
            PushSdk.Simulate(false, "events/sample");
            return DebugResult.Success();
        }

        [DebugAction("Simulate notification tap", Category = "Notifications Cloud")]
        private static DebugResult Tap() {
            PushSdk.Simulate(true, "events/sample");
            return DebugResult.Success();
        }
    }
}