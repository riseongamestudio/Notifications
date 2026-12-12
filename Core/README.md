# RiseOn Notifications

Game developers use this package for local reminder schedules and persistent state-based deadlines. It restores reminders across restarts, submits to the OS only when the app enters the background, and removes its own schedules when the player returns. Android/iOS use Unity Mobile Notifications 2.5.0; Editor uses simulation. Testers choose Allow/Don't allow in the Editor UI Toolkit permission dialog. Developers set Editor sorting order under Permission (default 31600, in the native-simulation band); the OS owns native presentation order and theme. The Editor dialog follows the current skin, creates no EventSystem, and has no View Prefab because it never appears in a real build.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [Boot profiles](#boot-profiles)
- [License](#license)

## Requirements

| Dependency | How to provide it | Used for |
|---|---|---|
| Unity 6000.3 | Unity Hub | Editor and Android/iOS Players |
| Odin Inspector | Licensed Asset Store SDK | Authoring and RiseOn assembly gates |
| com.unity.modules.uielements 1.0.0 | Unity module from package.json | Editor permission stand-in |
| com.unity.mobile.notifications 2.5.0 | UPM from package.json | Native scheduling, permission, channels, icons, reboot |
| com.riseon.bootstrapper 4.0.2 | RiseOn registry | NotificationSdk.Boot |
| com.riseon.debug 3.0.3 | RiseOn registry | Non-Final commands and build contract |
| com.riseon.propositions 2.1.2 | RiseOn registry | Runtime rule conditions |
| com.riseon.utils 6.1.3 | RiseOn registry | Settings controls and CodeRename |
| com.riseon.serializables 3.0.1 | RiseOn registry | Proposition authoring |

Install dependencies through package.json. Compilation does not replace device-delivery acceptance.

## Installation

Configure the RiseOn registry:

```json
{"scopedRegistries":[{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon"]}]}
```

Then add the version shown in the manifest example:

<!-- riseon:self-install -->
```json
{"dependencies":{"com.riseon.notifications":"3.1.0"}}
```
<!-- /riseon:self-install -->

**Git URL:** in **Package Manager > Add package from git URL**, use `https://github.com/riseongamestudio/Notifications.git?path=/Core` with package folder `Core`. **Local folder:** use `"com.riseon.notifications": "file:D:/Unity/Projects/Notifications/Core"`. Publishers follow [CONTRIBUTING](https://github.com/riseongamestudio/Notifications/blob/com.riseon.notifications/3.1.0/CONTRIBUTING.md) before publishing a registry version.

## Overview

Define types/content at Project Settings > RiseOn > Notifications, add rules if needed, then Apply definitions and code. Each definition has its own .meta GUID; changing a key or moving its asset preserves preferences and saved reminders. Apply writes the runtime catalog, generated input, and Notifications.g.cs into the chosen game assembly. Materialized C# lets Utils CodeRename resolve same-assembly callers, using the formatter shared with the Roslyn DLL. Opening the page, import, Play, and build validate only and never apply automatically.

Rules support duration offsets, calendar day +N with slots, or N daily slots with lead time. A null root Proposition condition is unconditional; game leaves must read loaded state and be pure/synchronous. The existing Condition is evaluated once per rule per background plan, before resolving its finite candidates.

An optional **Target condition** implements `INotificationTargetCondition.Evaluate(NotificationTargetContext target)`. Assign a serializable game implementation in the rule's Target condition picker. It runs once per actual resolved candidate, after the existing Condition passes and timing resolves, before content or native submission. It must be pure and synchronous: read loaded game state, do not mutate Notifications or start asynchronous work. A null target condition is unconditional; false or an exception excludes only that candidate, with no replacement/backfill beyond the rule's configured finite count. An exception records the rule and candidate instant and leaves unrelated rules and desired reminders eligible.

The immutable context exposes `Rule` (stable rule GUID), `Type`, `At` (the exact candidate instant at the ledger/native plan's millisecond precision), `TimeZone` (the one timezone captured for this plan), and `LocalTime` (`At` converted using that same timezone). Use `target.LocalTime.Date` to read completion for the **target day**. Do not infer the day from `DateTime.Now` or resolve the schedule again. For a daily 15:00 slot, backgrounding after 15:00 resolves tomorrow; completing today's daily level must not suppress tomorrow's reminder. At exactly 15:00 the resolver also selects the next day's slot. A timezone conversion can place the target's local date on a different day from its UTC date.

```csharp
[Serializable]
public sealed class DailyLevelTargetCondition : INotificationTargetCondition {
    public bool Evaluate(NotificationTargetContext target) {
        return DailyLevel.IsReady && DailyLevel.IsUnlocked
            && !DailyLevel.IsCompletedOn(target.LocalTime.Date);
    }
}
```

`DailyLevel` above is the game's own loaded-state API. Keep all-day readiness/unlock checks game-owned. The settings page, validation, Apply, Revert, and catalog generation never call the predicate. `Snapshot.Conditions` retains whole-rule observations; `Snapshot.TargetConditions` reports each `Target` context, `Result`, and `Error`. Debug status and Play inspection show both decisions with candidate instant and scheduling timezone. A false rule never cancels a desired reminder of the same type; call RemoveReminder when state no longer needs it. The pack provides no manager, quiet hours, infinite repeat, badge counter, or automatic routing/Analytics.

## Quick start

1. Click Create settings, add a type such as EnergyFull, enter title/body, and choose the game namespace/assembly before Apply definitions and code. An empty list does not create a campaign.
2. Add rules/Condition/Target condition according to game policy. Each type's variants are independent; custom content derives from NotificationContentSource.Resolve().
3. Bind a typed Android small-icon asset (alpha silhouette); the large icon is optional. Click Apply local notification setup to disable Unity iOS launch authorization, enable Android rescheduling, and use inexact scheduling. This never changes push capability/remote registration.
4. Apply, wait for compilation, and configure RiseOn > Bootstrapper so game state is loaded before rules run at backgrounding. NotificationSdk.Boot is the only initialization path.
5. Connect SDK mutations where state/deadline/eligibility actually changes:

```csharp
var boot = await NotificationSdk.Boot.WhenReady();
if (!boot.AllowsDependents) return;
// Notifications is generated in the selected game namespace.
NotificationResult result = NotificationSdk.SetReminder(
    Notifications.EnergyFull, NotificationWhen.At(fullEnergyAt));
// Remove when energy is full or the reminder is no longer useful.
NotificationSdk.RemoveReminder(Notifications.EnergyFull);
```

Do not call Set/Remove again on loading the same save; the ledger restores it. Cloud-save restoration, account changes, first migration, and eligibility changes detected outside the app are real state changes: update affected entries in those flows. A process kill without pause preserves desired state but does not create an OS schedule that was never submitted.

Build preference UI with GetEnabled(type)/SetEnabled(type, bool); new types default to enabled. Disabling cancels that type's pending notifications while retaining desired state. Re-enabling neither replays past times nor requests permission.

Automatically request permission on app open defaults to enabled. The host requests after Boot and never waits for a prompt to become ready. In Editor, testers must choose a permission result; pending requests share one dialog. Allow lasts for the session; Deny permits another RequestPermission attempt. Host closure/reset/Play exit preserves the prior permission and returns Simulation dismissed, never auto-granting. Developers gate raw gameplay input if needed while the dialog is open. UI Toolkit uses default input without an EventSystem; mixed uGUI scenes need game-configured modules/actions for the active backend. Disable the toggle to request after a game explanation. iOS normally prompts once; Android 13+ may prompt twice after Deny depending on OS/target, while target <=32 may stop after one denial. Swipe-away preserves permission. An SDK call does not guarantee a prompt. Call OpenSettings only when the player requests it. Unity iOS launch auto-request must stay off so there is one owner.

Prepare game state/routes before subscribing: += can dispatch immediately and synchronously.

```csharp
NotificationSdk.Opened += OnNotificationOpened;
// Dispose the game-owned listener when its owner is destroyed.
NotificationSdk.Opened -= OnNotificationOpened;
```

Pending opens remain FIFO without a listener, including across restarts. Warm responses dispatch automatically without polling the SDK or resubscribing on resume. Each dispatch snapshots handlers. Handler failures are recorded and not automatically retried. Per-occurrence dedup retains A-to-B-to-A history. A crash after callback but before the Dispatched commit can replay after restart; important game side effects need idempotency by context.Occurrence. There is no pull/ack API or exactly-once promise at that boundary.

For key changes use Preview renames, Refactor reviewed callers, then Apply definitions and code. Preview uses compiled symbols and preserves GUIDs; failures/stale previews stop before writing rather than replacing text. Revert unapplied authoring restores the local applied authoring snapshot and does not undo refactored scripts. Check #if/Player branches outside CodeRename's Editor context separately. Type removal previews usages/bindings and cannot apply while callers/rules still use the removed type.

Testers use Debug's Notifications commands: Show status, Request permission, Open settings, Schedule test notification, Remove reminder, and Clear delivered. Test replaces the chosen type's desired entry and still requires backgrounding; it has no immediate-submit path. Final has no commands. Editor inspection separates desired/owned pending/Pending opens and labels Simulation; inspection never consumes opens or evaluates extra conditions.

Enable Read/Write on icon textures as required by Unity Notifications. Small icons are square and at least 48 x 48; large icons square and at least 192 x 192. Validation blocks unexportable bindings. Enable icon Read/Write is explicit; opening the page never changes importers.

Desktop/WebGL retain the normal build pipeline. Notifications Boot logs one error and returns NotApplicable before creating a host/native backend; unsupported Players need no Notifications catalog. Reminders are supported only on Android/iOS and in Editor simulation.

Apply writes Assets/RiseOn/Notifications/Generated/Notifications.g.cs and a GUID asmref for a selected asmdef, only on the developer's action. Generated code requires ODIN_INSPECTOR. When leaving with unapplied changes, choose Apply definitions and code or Discard authoring edits. Unfinished validation/rename can keep edits for repair or discard when a local snapshot exists. Revert unapplied authoring restores that snapshot and never undoes source refactoring or Unity notification setup.

## Components

| Component | Reader / contract |
|---|---|
| [Runtime](Runtime/README.md) | Game developers: lifetime, outcomes, ownership, OS limits |
| [Editor](Editor/README.md) | Authors: apply, rename, setup, validation |
| [Tests](Tests/README.md) | Testers: isolated batchmode fixtures and coverage |
| [Generator~](https://github.com/riseongamestudio/Notifications/blob/com.riseon.notifications/3.1.0/Core/Generator~/README.md) | Maintainers: DLL builds and NTF100 |

## Change log

Upgraders read [CHANGELOG](CHANGELOG.md).

## Boot profiles

Configure enabled state, blocking/background execution, predecessors, weight, text, failure actions, and slow thresholds per profile in Project Settings > RiseOn > Bootstrapper. This pack declares only CreateDefaults() and required dependencies; its business settings stay here.

Auto starts Boot once from the first scene (unassigned scenes use Default). For explicit start, disable Auto and call BootSdk.Start(BootProfiles.Gameplay) after applying profile keys. It returns immediately and returns the same BootRun for repeated calls with the same profile. Await BootSdk.Completed for blocking steps or the pack's BootStep.WhenReady() for its outcome. Waiting before activation or on a disabled step fails explicitly; switching profiles after activation is rejected. Snapshot/Report includes background steps.

## License

Distributors read the [MIT license](LICENSE.md).
