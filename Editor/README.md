# Authoring and validation

Developers work in Project Settings > RiseOn > Notifications. Authoring settings and definitions live in `Assets/RiseOn/Notifications/Editor`; every definition has its own `.meta`. The runtime catalog is `Assets/RiseOn/Notifications/Resources/RiseOnNotificationCatalog.asset`. Definitions are cloned into subassets and rules remapped by GUID, keeping Editor-only data out of the Player. Boot fields are edited only through Bootstrapper on the catalog; Apply definitions and code preserves them.

Choose the game's output namespace and assembly. The default output is `Assets/RiseOn/Notifications/Generated/Notifications.g.cs`. For an asmdef under Assets, output stays in the same Generated folder and an asmref with a GUID connects it to the chosen assembly. Keep generated code and input in that folder. Apply definitions and code writes the same hash into catalog/input/type, uses fixed GUID order and no timestamp, and does not rewrite unchanged code/input. Do not edit generated files. The formatter is compiled into Editor and the Roslyn DLL; the generator verifies output against input. Refactoring does not use regex.

When changing a key, use Preview renames and Refactor reviewed callers before Apply definitions and code. CodeRename uses the Editor compile context and writable scripts in Assets or embedded packages. It resolves same-assembly callers from materialized C#. Stale previews and symbol/tool failures retain their causes. The definition/code helper checks all originals before sequential writes and does not promise I/O rollback. Removing a type previews script/rule/asset bindings and preserves the original asset for Undo/Revert unapplied authoring. Remove or reassign remaining usages before applying.

Build validation blocks stale catalog/generated output; invalid or duplicate keys/GUIDs; invalid rule/count/content/config/platform settings; and missing icon/setup. SerializedProperty preflight checks standard Formula/Not/External conditions for cycles and missing references. It never calls evaluators or private checkers through reflection and does not validate game leaf business logic. Custom leaves/sources validate their own data and read loaded state.

Apply local notification setup is separate: iOS launch authorization off, Android reboot rescheduling on, exact/exemption flags off. Icon fields read real Unity bindings and write through Unity APIs on developer edits, with no string-ID mirror. One Undo record covers native settings. The tool does not change push configuration. Outside Play, preview resolves time only and shows Condition not evaluated. Play inspection does not receive events on the game's behalf.

Enable texture Read/Write as required by Unity Notifications. Small icons must be square and at least 48 x 48; large icons square and at least 192 x 192. Validation blocks bindings that cannot be exported. Enable icon Read/Write is an explicit action; opening the page never changes an importer.

Changing the output assembly removes old output only if it exactly matches the old input snapshot. Modified or missing files stop the operation and require restoration, preventing duplicate generated classes across assemblies. A namespace change is not a member-key refactor: use IDE tools to update namespace references before applying the new configuration.

Read by topic: [Authoring](Authoring/README.md), [Settings](Settings/README.md), [Setup](Setup/README.md), and [Validation](Validation/README.md).

[Root README](../README.md)
