using System;
using System.Collections;
using System.Threading.Tasks;
using RiseOn.Bootstrapper;
using UnityEngine;
namespace RiseOn.Notifications {
    internal sealed class NotificationHost : MonoBehaviour {
        internal NotificationSession session;
        private bool finished;
        private bool paused;
        private void Update() {
            if (finished || session == null) return;
            var ready = NotificationSdk.Boot.WhenReady();
            if (!ready.IsCompleted) return;
            finished = true;
            if (ready.IsCompletedSuccessfully && ready.Result.Outcome is BootOutcome.Succeeded) { session.SetInitialBackground(paused); NotificationSdk.FinishBoot(); }
        }
        private void OnApplicationPause(bool paused) { this.paused = paused; session?.Pause(paused); }
        private void OnApplicationFocus(bool focused) { session?.Focus(focused); }
        internal Task<T> Poll<T>(Func<bool> waiting, Func<T> result) {
            var task = new TaskCompletionSource<T>(); StartCoroutine(Run(waiting, result, task)); return task.Task;
            static IEnumerator Run(Func<bool> waiting, Func<T> result, TaskCompletionSource<T> task) {
                while (true) {
                    bool pending;
                    try { pending = waiting(); if (!pending) { task.TrySetResult(result()); yield break; } }
                    catch (Exception error) { task.TrySetException(error); yield break; }
                    yield return null;
                }
            }
        }
    }
}