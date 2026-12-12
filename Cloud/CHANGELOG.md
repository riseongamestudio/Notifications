# Change log

## [Unreleased]

## [1.0.1] - 2026-12-12

- Boot awaits Firebase's per-attempt readiness and initial policy/registration/topic synchronization. Initial failures are retryable, cancellation terminates startup, and late canceled vendor failures do not fault abandoned workers.
- Native iOS registration awaits Firebase/APNs readiness and uses the typed Unity Notifications callback owner without a C# Messaging listener. Later registration/topic failures retry with cancellable bounded backoff. Real-device foreground delivery was observed; FCM registration/topic synchronization and real-device background/cold Opened remain deferred.
- Register before topic synchronization, including old-topic cleanup after restart/namespace changes, avoiding native queue deadlock with auto-init disabled. With no enabled types, remove topics then unregister.
- Android enables FID registration when Cloud is active. QA copies the registered FID and uses Test FID instead of disabled deprecated token APIs. Disabling Cloud removes FID metadata; reapply Android push setup and rebuild.
- Android setup writes the notification-open activity from the declared launcher, including custom activities/aliases, avoiding Core startup failure after Firebase adds another activity. Reapply setup and rebuild.
- Dependency checks, sending/history, and settings helpers use static local functions with explicit parameters.
- Apply compares all generated code against applied settings, preserving the Odin gate and initializer. Utils rollback restores callers/output/assets on write failure; import occurs only after completion.
- Compose uses Firebase's verified project result, sharing identity rules with build/settings.
- Authoring tests own scripts/metas inside AssetDatabase and clean up after assertions; missing compiled fixtures fail rather than skip.
- Compose sends/validates with Google Cloud CLI (ADC) or Service Account through Firebase. ADC requests include quota-project headers; 401/403/disabled-API failures provide guidance.
- Rename IDs through Preview renames then Refactor callers and apply runtime; GUIDs preserve opt-outs and consent decisions across restart. Cloud UI and Apply block removal with callers.
- Generated keys use the Odin gate. Single-mobile-platform projects can open Composer and validate sending.
- Development users must Apply runtime and commit settings/generated output before integration. Decisions store GUIDs; no game has integrated this schema and no shim is supplied for experimental ID-based state.
- Use Notifications Core 3.0.0 and the served Firebase 6.1.0 readiness contract.

## [1.0.0] - 2026-12-10

- Initial unreleased draft: background startup, game-authored types/Android channels, installation locale, per-type consent, and notification-open queue.
- Cloud settings, C# key authoring, mobile setup checks, and Compose over FCM HTTP v1 with validation, confirmation, and history.
