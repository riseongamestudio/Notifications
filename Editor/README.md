# Editor

The authoring page owns definitions, rules, generated input, catalog application, code rename preview, native setup, and validation. Apply writes deterministic generated code and a runtime catalog; Revert restores the last local authoring snapshot.

The compiler canonicalizes every serialized property used by authoring assets. Persistent object references are leaves represented by asset GUID and local file ID. Strings are escaped and length-prefixed, arrays include size and elements, managed references omit session IDs, and session-only entity IDs are excluded.
