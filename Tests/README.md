# Notifications tests

Testers use an isolated project/package copy and Unity 6000.3.19f1 in batchmode with a finite timeout, never the source package or a game project. Install licensed Odin and define ODIN_INSPECTOR for Editor/Android/iOS. Add Notifications and Bootstrapper to testables for BootHarness/PrebuildSetup. The optional Odin Mathematics module requires com.unity.mathematics. Without Odin, only the independent Requirements assemblies may report the Odin requirement.

Create a game-assembly marker script, call RiseOn.Notifications.Tests.NotificationBatch.Prepare, and wait for compilation. The fixture creates catalog/content and local setup. Configure Debug settings as documented by Debug before Play. Run EditMode with `-runTests -testPlatform EditMode -assemblyNames RiseOn.Notifications.Tests` and PlayMode with `-testFilter RiseOn.Notifications.Tests`. Give each run its own -testResults and do not pass -quit to the test runner. CompileTargets, BuildAndroid, and ExportIOS on NotificationBatch are explicit fixture commands.

| Group | Automated evidence |
|---|---|
| Storage/restore/state | NotificationSessionTests: persistence failure, corruption, upsert/remove, restart without Set again, expiry/pruning |
| Lifecycle/ownership | Pause/focus/initial transition/minimum realtime, owned cancellation/foreign survivors, reserve/partial submit, 64/65 |
| Conditions/content | Null/true/false/exception on the correct rule, once per rule, state changes, desired entries not filtered, calendar +2/daily/DST |
| Preference/permission | New type enabled, Stored while denied, type-scoped cancellation, toggle off, automatic request after readiness, shared pending task |
| Sticky open | FIFO across restart, late/pre-ready, warm async, A-to-B-to-A, non-consuming Snapshot, multicast/reentrancy, handler/persist failure and crash replay window |
| Editor | Stable/stale apply and Revert unapplied authoring, symbol rename/stale callers, assembly name/GUID references, failed apply preserving output, Snapshot-only Play inspection, setup ownership and Undo/Redo of file/vendor cache, ledger replace, condition preflight |
| Editor permission | NotificationPermissionTests: explicit Deny/Allow, shared task, custom order, no EventSystem, timeScale=0, Tab/navigation, host destruction/scene unload retaining permission and releasing the panel |
| SDK/Boot | PlayMode through BootHarness, SDK, host pause/resume at timeScale=0, simulation-open dedup |
| Roslyn | Generator~/Tests: deterministic types, invalid input, wrapper diagnostics, alias/static/pragma/exemptions |

Canonical hash stability is also checked by RunCanonicalHashProcesses.ps1. It launches NotificationBatch.WriteCanonicalHash in two sequential Editor processes with a finite timeout and rejects nonzero exits, missing/invalid digests, and mismatches. The table-driven Editor suite covers every serialized authoring property type and verifies that changing a string, array element, or reference changes the hash.

Simulation does not prove device delivery. Fresh install, denial/swipe, OS settings, channel mute, real cold/warm taps, reboot/Doze/Focus/Summary, clock/zone changes while stopped, force-stop, and release stripping require Android/iOS acceptance. There is no absolute exactly-once guarantee for a crash after callback and before commit. Keep each acceptance run's XML/logs outside the repository.

For native builds, select the active target when starting Unity: `-buildTarget Android -executeMethod RiseOn.Notifications.Tests.NotificationBatch.BuildAndroid` or `-buildTarget iOS -executeMethod RiseOn.Notifications.Tests.NotificationBatch.ExportIOS`. BuildPlayerOptions.target alone, while Editor is on another target, does not compile Unity Notifications' native processor; validation blocks it. Both commands require -batchmode, -projectPath to the copy, -quit, -logFile, and a runner timeout. The Android fixture uses ARM64 IL2CPP, Minimal stripping, and minifyRelease, without a game keystore.

[Root README](../README.md)
