# Runtime Notifications

Game developers use NotificationSdk after the Boot outcome permits dependents. Mutations run on the Unity thread; getters never initialize. SetReminder persists one entry per type before returning Stored, including the resolved instant and expiry. At preserves an instant, After resolves at call time, and Local(date,time) uses the zone at call time. Restart never resets delay or changes the stored desired zone. Ambiguous/invalid DST times are rejected; expired times are not clamped.

The pack owns pause handling. Active-to-background records an anchor, evaluates rules, and builds a finite plan with desired entries. Focus loss alone never schedules. Resume/focus captures opens before cleanup. Foreground removes owned pending/delivered notifications while preserving desired entries, inbox, preferences, and dedup. Session duration uses unscaled realtime, with minimum 0 by default. State changes while backgrounded use the same pipeline.

Snapshot is null before initialization and reports readiness, permission/capabilities with observation time, preferences, desired entries, owned IDs, conditions, outcomes, and Pending opens. Stored confirms desired-state persistence only. Requested confirms a Unity API call, without proving OS acceptance or delivery. Simulated is not real permission/delivery. Unknown/error never becomes Allowed; denial/channel mute never disables a preference. iOS cache and pending count are best effort, not an OS transaction.

Android uses negative IDs starting at -2, never -1; reserved mappings are persisted before submit. iOS identifiers use the pack namespace. ClearDelivered/ClearAllDelivered operate only on owned mappings, never native All. They never delete channels or reset the badge. iOS fills Body, uses Badge=-1, and requests Alert+Sound with remote registration=false. Android uses channel Default, inexact scheduling, and no foreground alert.

Failures retain Failed/InvalidPlan/InvalidContent/CapacityExceeded and the original exception. Plans are validated before native mutation. Partial native/persistence failures keep records still needed for cleanup and do not pretend to roll back. A failing condition records ConditionFailed with its rule/exception; other rules and desired entries can still submit. Rules never filter desired entries of the same type.

The plan plus observed foreign pending notifications is limited to 64, without trimming or canceling foreign IDs. There is no background refill, exact scheduling, quiet hours, delivery callback, custom receiver, or deadline veto after OS delay. Clock/zone changes while the app is stopped retain backend semantics. Resume removes the old plan; the next background transition resolves the calendar again. Android reboot uses Unity's receiver. Integrators verify minify/IL2CPP, native rendering, Doze/OEM/Focus/Summary, and coexistence on devices.

Opened persists Pending before cleanup, dispatches FIFO when ready with a listener, and persists Dispatched after callbacks. Throwing handlers still count as notified; all snapshotted handlers run and errors retain occurrence/stack. A post-callback persist failure prevents replay in-session while disk remains Pending, so a crash can replay. Dedup markers are retained because recent intents can repeat; they are not arbitrarily trimmed by TTL/count.

Removing a definition from an applied catalog retires that GUID's desired reminder at the next restore/prune; Snapshot reports Removed after persistence. Preferences, native ownership, and dedup remain for cleanup/open handling. Pending opens for retired definitions remain UnknownDefinition and are not routed. Malformed/unsupported/unknown payloads retain diagnostics/native evidence without blocking readiness. Real query/persistence failures still follow the Boot/lifecycle failure contract.

Read by topic: [Types](Types/README.md), [Content](Content/README.md), [Settings](Settings/README.md), [Schedule](Schedule/README.md), [Service](Service/README.md), [State](State/README.md), [Open](Open/README.md), [Platforms](Platforms/README.md), and [Debug](Debug/README.md).

[Root README](../README.md)
