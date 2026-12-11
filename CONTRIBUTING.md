# Contributing

Read the RiseOn contribution rules and the linked code, documentation, Editor UI, and release standards before changing this package.

Keep C# files BOM plus CRLF with no final newline. Keep comments and reader-facing documentation in American English. Runtime code must not use reflection for game integration. Preserve deterministic generated input, stable asset GUIDs, explicit failure results, and the package Bootstrapper ownership boundaries.

Run the isolated tests from Tests/README.md, the pinned package validator, and repo-meta --check before handing off a change. Do not push or tag from a development worktree.
