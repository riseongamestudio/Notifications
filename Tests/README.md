# Notifications tests

Tests run in an isolated copy with Unity 6000.3.19f1 in batchmode and a finite timeout. Do not run Unity against the source package or a game project. The Odin profile installs the licensed SDK and defines ODIN_INSPECTOR; the no-Odin profile is expected to stop at the package requirement assembly.

Prepare the fixture with RiseOn.Notifications.Tests.NotificationBatch.Prepare, then run EditMode tests with -runTests -testPlatform EditMode -assemblyNames RiseOn.Notifications.Tests. The batch entry points CompileTargets, BuildAndroid, and ExportIOS are explicit fixture commands.

Canonical hash stability is checked by RunCanonicalHashProcesses.ps1, which invokes NotificationBatch.WriteCanonicalHash in two sequential Editor processes and fails on a timeout, missing output, invalid digest, or mismatch. The Editor suite also covers every serialized authoring property type and verifies that changing a string, an array element, or an object reference changes the hash.

Keep test results and Unity logs outside the package. Device behavior still requires separate Android/iOS acceptance; simulation is not delivery evidence.
