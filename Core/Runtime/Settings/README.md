# Catalog and rules

Developers edit data at Project Settings > RiseOn > Notifications. Each authoring definition is an asset with its own .meta GUID. The Resources catalog holds baked data so Players do not use AssetDatabase. Each rule has its own identity, type, finite timing, and optional Condition plus Target condition. Condition runs once per rule; the target predicate receives each resolved candidate and the captured scheduling timezone before content is resolved. False or an exception excludes only that candidate, without backfill. Desired reminders remain independent. Apply, Revert, generation and inspection never evaluate either predicate. Game leaves read loaded state; a null root is unconditional and a null child node is an error. Boot fields are edited only on the Bootstrapper page; Apply definitions and code preserves them.

[Root README](../../README.md)
