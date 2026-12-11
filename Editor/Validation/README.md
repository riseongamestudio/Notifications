# Validation boundaries

Builds require catalog/input/C# with the same hash, valid GUIDs/keys/namespace/assembly, an output assembly under Assets directly referencing RiseOn.Notifications by name or GUID, a finite rule budget, and exportable content/native bindings.

Condition preflight uses SerializedProperty on Formula/Not/External: a null root is valid; missing references, cycles, and missing types are errors. It never evaluates conditions or invokes internal checkers through reflection. Game leaves and custom sources own their data validation. The validator checks Notifications only, not another pack's graph or configuration.

[Root README](../../README.md)
