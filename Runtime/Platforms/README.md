# Native adapters and simulation

Testers distinguish Device from Simulation. Android/iOS use Unity Mobile Notifications 2.5.0; Editor never calls the native permission coroutine. Android IDs start at -2, never -1; iOS identifiers use the pack namespace. The pack never uses native All, deletes a channel, or clears the badge. The Reminders/Default channel and icon resources belong to the pack; OS/users own mute and presentation. iOS cache/count is a best-effort observation. Native builds require the correct active target, Read/Write icons, and real resources; see device checks in the [tests README](../../Tests/README.md).

The Editor permission stand-in uses UI Toolkit. Choose Allow/Don't allow to complete a request; pending calls share the view. Allow lasts for the session and Deny can be retried. Reset/host closure preserves the permission from before the request and returns Simulation dismissed. Developers change Editor sorting order in settings and apply definitions and code; native OS UI does not receive Unity sorting order. The stand-in follows Editor skin, creates no EventSystem, and has no custom prefab because it appears only in Editor.

[Root README](../../README.md)
