# Changelog

All notable changes follow Keep a Changelog.

## [Unreleased]

## [2.0.2] - 2026-12-12

- Fixed authoring hashes so strings and arrays contribute their values.
- Fixed object-reference hashing so persistent GUID and local ID values remain stable across Editor sessions.

## [2.0.1] - 2026-12-09

- Clarified the heading for the released version history.

## [2.0.0] - 2026-12-08

- Made rename checks use the compiled Notifications namespace.
- Added Bootstrapper profile defaults and explicit readiness failures.
- Kept dependency versions aligned with the verified local sandbox.

## [1.1.4] - 2026-12-07

- Kept unsupported desktop and WebGL players valid with NotApplicable.
- Added explicit authoring apply/discard and snapshot revert behavior.
- Kept generated output under the pack folder and gated generated code with ODIN_INSPECTOR.

## [1.1.3] - 2026-12-05

- Updated the verified Bootstrapper, Debug, Utils, Serializables, and Propositions dependencies.

## [1.1.2] - 2026-12-05

- Made installation documentation use the manifest version.

## [1.1.1] - 2026-12-05

- Improved Roslyn harness failure reporting and permission-view teardown.

## [1.1.0] - 2026-12-05

- Added the Editor permission stand-in, configurable sorting order, and deterministic authoring apply flow.
