# Apply definitions and code and symbol refactoring

Maintainers keep one NotificationCode formatter shared by Editor and Roslyn. Hashes and output use fixed GUID ordering; object references use persistent GUID/local file ID rather than instance ID, and traversal stays within the subtree depth. Strings, array sizes, and array elements contribute to the canonical hash. Session state is excluded or made stable.

Apply definitions and code never runs merely on opening the page, import, or build. Materialized C# lets CodeRename bind callers in the same assembly; preview before changing symbols. Revert unapplied authoring restores only the authoring snapshot and does not undo scripts changed by Refactor reviewed callers. Old output is removed only while it still matches the applied snapshot.

[Root README](../../README.md)
