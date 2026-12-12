# Changelog

Upgraders read these changes following Keep a Changelog.

## [Unreleased]

## [3.1.0] - 2026-12-12

### Added

- Optional game-owned target conditions receive the actual resolved instant, captured scheduling timezone, corresponding local time, rule GUID, and notification type.
- Per-target observations distinguish candidate decisions from the existing once-per-rule Proposition decision. False or failed target conditions exclude only that finite candidate; desired reminders and unrelated rules continue.
- Authoring persists target conditions through Apply and Revert without evaluating game state; missing managed-reference types remain validation errors.

## [3.0.0] - 2026-12-12

- The package moves to Core/ and exposes shared permission, Android channel, and iOS push-response APIs. Update Git package paths to /Core and install Cloud separately. This public API change requires Core 3.0.0.
- iOS push callbacks use a static local function with explicit Unity context and generation.
- Normalize the iOS notification backend source to the required C# byte format.

## [2.0.2] - 2026-12-12

### Fixed

- Authoring hashes include escaped, length-prefixed string values, array sizes, and every array element.
- Persistent object references hash GUID/local file ID as leaves without traversing session IDs. Other session state is excluded or normalized, keeping identical authoring stable across Editor processes.

### Dependencies

- Use served Bootstrapper 4.0.2, Debug 3.0.3, Propositions 2.1.2, Utils 6.1.3, and Serializables 3.0.1.

## [2.0.1] - 2026-12-09

- Removed the proposal label from the released version-history heading.

## [2.0.0] - 2026-12-08

- Rename checks use the compiled Notifications type namespace rather than requiring a fixed fixture namespace.

### Changed

- Developers configure Boot schedules through Bootstrapper 4.0.0 profiles. The pack declares CreateDefaults() and retains its own business configuration.
- Waiting before activation or on a profile-disabled step fails explicitly. RiseOn dependencies match versions verified in the local sandbox.

## [1.1.4] - 2026-12-07

- Verified minimum dependencies: com.riseon.bootstrapper 3.0.1, com.riseon.debug 3.0.0, com.riseon.utils 5.1.1, com.riseon.propositions 2.1.1, and com.riseon.serializables 3.0.0.
- Desktop/WebGL builds are no longer blocked by validation. Boot logs one error and returns NotApplicable without a native backend or requiring a catalog on unsupported Players.
- Leaving with edits offers Apply or Discard authoring. Invalid output assemblies still offer Discard/Keep before generating code. Revert restores authoring snapshots only, without undoing source refactoring or Unity notification setup.
- Generated code requires Odin. Optional-assembly output lives under Assets/RiseOn/Notifications/Generated/ and connects through an asmref. Keep authoring assets/.meta. To migrate old output, delete Assets/RiseOn/Notifications/Notifications.RiseOnNotificationsGenerator.additionalfile and <asmdef folder>/Notifications.Generated/Notifications.g.cs, then Apply to regenerate under Generated/. Opening the page never moves assets automatically.
- Debug's Notifications commands start with verbs.
- Rename tests restore all refactored callers in shared sandboxes so other pack fixtures remain intact.

## [1.1.3] - 2026-12-05

### Dependencies

- Bootstrapper 2.0.0, Debug 2.0.0, Utils 5.0.0, Serializables 2.3.1, and Propositions 2.1.0 are served from the RiseOn registry. Notifications APIs, data, and behavior are unchanged.

## [1.1.2] - 2026-12-05

### Documentation

- Installation uses the version in its manifest example, without a separate introductory version number that can drift.

## [1.1.1] - 2026-12-05

### Fixed

- The Roslyn harness reports full exceptions on stderr and exit 1, including framework-reference initialization failures; success returns 0.
- Permission-view construction and waiting use static local helpers with explicit context, retaining the shared task, fade, and teardown.
- Installation text and manifest examples consistently use 1.1.0.

## [1.1.0] - 2026-12-05

### Changed

- Testers choose Allow/Don't allow in the Editor UI Toolkit permission stand-in. Boot becomes ready before the choice; native Android/iOS and NotificationContentSource remain unchanged.
- Editor sorting order is configurable under Permission (default 31600). The dialog follows skin changes immediately, creates no EventSystem, and has no prefab picker for an Editor-only view.
- Tests cover Allow/Deny, concurrent requests, teardown/scene unload without granting, keyboard navigation, custom sorting order, and timeScale=0.

### Upgrade

- Apply definitions and code once to update catalog/hash with Editor sorting order.
- Editor/PlayMode tests must click allow or deny on the notification-permission UIDocument before awaiting RequestPermission. Automatic Allowed behavior changed: Allow returns Allowed and Don't allow returns Denied. Host destruction/reset preserves prior permission and reports Simulation dismissed.
- Public APIs and reminder data are unchanged; upgraders update Editor tests for the explicit permission choice.

## [1.0.0] - 2026-12-04

### Released

- Bootstrapper 1.0.0, Debug 1.0.0, Propositions 2.1.0, Serializables 2.2.0, and Utils 4.1.0 use registry versions instead of temporary file: dependencies.

### Added

- Typed catalog, Apply/Preview/Refactor/Revert, and symbol-based renaming.
- Proposition rules, persistent SDK reminders/preferences, Boot, and lifecycle submission only on backgrounding.
- Sticky Opened FIFO/dedup, native permission/channel/icon adapters, Editor simulation, and non-Final Debug contribution.
- Validation, Roslyn NTF100, and isolated batchmode checks.
- Zone refresh for each new calendar plan while preserving stored desired instants across restarts/zone changes.

### Fixed

- Apply rejects a game assembly without a runtime reference, including GUID references, and preserves applied output on validation failure.
- NotificationDefinition became internal, runtime diagnostics no longer query MethodInfo, and local helpers became static.
- Play inspection shows the complete snapshot; Schedule groups minimum session and indents timing fields.
- Native setup Undo/Redo synchronizes Unity Mobile Notifications' cache with its settings file.

### Known limitations

- During development, Bootstrapper/Debug dependencies still used local checkouts.
- A crash between an open callback and commit can replay; device delivery needs separate acceptance.
