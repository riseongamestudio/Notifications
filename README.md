# RiseOn Notifications

Unity local notifications for persistent reminders, permission-aware scheduling, and Editor simulation. The package uses Unity Mobile Notifications 2.5.0 on Android and iOS, while the Editor uses an isolated simulation.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

| Dependency | How to provide it | Used for |
|---|---|---|
| Unity 6000.3 | Unity Hub | Editor and Android/iOS players |
| Odin Inspector | Install the licensed Asset Store SDK | Authoring UI and RiseOn assembly gates |
| com.unity.modules.uielements 1.0.0 | Unity module from package.json | Editor permission stand-in |
| com.unity.mobile.notifications 2.5.0 | Unity Package Manager | Native scheduling, permission, channels, icons, and reboot |
| com.riseon.bootstrapper 4.0.0 | RiseOn registry | NotificationSdk.Boot |
| com.riseon.debug 3.0.1 | RiseOn registry | Debug commands and build contracts |
| com.riseon.propositions 2.1.1 | RiseOn registry | Rule conditions |
| com.riseon.utils 6.1.0 | RiseOn registry | Settings controls and code rename |
| com.riseon.serializables 3.0.1 | RiseOn registry | Authoring proposition data |

## Installation

Configure the RiseOn registry, then add the package version from the manifest.

    {"scopedRegistries":[{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon"]}]}

<!-- riseon:self-install -->
    {"dependencies":{"com.riseon.notifications":"2.0.2"}}
<!-- /riseon:self-install -->

**Git URL:** use **Package Manager > Add package from git URL** with `https://github.com/riseongamestudio/Notifications.git` and the package folder `.`. **Local folder:** use `"com.riseon.notifications": "file:D:/Unity/Projects/Notifications"`.

## Overview

Create notification definitions and rules in Project Settings > RiseOn > Notifications, then choose Apply definitions and code. Each definition keeps its asset GUID; generated code and the runtime catalog use a deterministic input hash. Rules support duration, calendar-day, and daily-slot schedules, with optional proposition conditions.

NotificationSdk.Boot.WhenReady() must complete before gameplay mutations. SetReminder stores desired state and RemoveReminder removes the selected reminder. Native delivery is owned by Android/iOS; desktop and WebGL return NotApplicable, while the Editor provides a simulation.

Permission requests, opens, and background scheduling are explicit. Opened occurrences are queued FIFO until a listener is ready. A crash after a callback and before the dispatch commit can replay an occurrence, so important game side effects should be idempotent by occurrence ID.

## Quick start

1. Create settings and a definition such as EnergyFull.
2. Add rules and content, select the game namespace and assembly, then apply.
3. Configure the Bootstrapper graph so game state is loaded before background evaluation.
4. Subscribe and update reminders from the state owner.

    var boot = await NotificationSdk.Boot.WhenReady();
    if (!boot.AllowsDependents) return;
    NotificationSdk.Opened += OnNotificationOpened;
    NotificationSdk.SetReminder(Notifications.EnergyFull,
        NotificationWhen.At(fullEnergyAt));

Remove the listener when its owner is destroyed. Use GetEnabled and SetEnabled for preferences; turning a type off cancels its owned native work while preserving desired state.

## Components

| Component | Contract |
|---|---|
| Runtime/README.md | Lifecycle, scheduling, ownership, outcomes, and platform limits |
| Editor/README.md | Authoring, apply/revert, setup, rename, and validation |
| Tests/README.md | Isolated batchmode fixtures and acceptance evidence |
| Generator~/README.md | Roslyn analyzer build and diagnostics |

## Change log

See CHANGELOG.md.

## License

Distributed under the MIT license in LICENSE.md.
