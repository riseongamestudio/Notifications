# Content

Developers define title/body/locale per definition. Literal variants belong only to their type. Custom sources derive from NotificationContentSource and resolve synchronously from loaded text/locale. The pack chooses one variant per occurrence and keeps it with the native mapping. Content overrides are stored with the desired entry; without an override, each new plan resolves the current definition. Missing content is an error, with no fallback to another text or English.

[Root README](../../README.md)
