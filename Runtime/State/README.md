# Ledger and outcomes

Maintainers preserve the version header, atomic file replacement, and persistence before Stored. Desired entries, preferences, owned native mappings, and Pending/Dispatched are separate consumers: cleanup never deletes desired entries/inbox and opt-out never changes OS permission. Ledger and OS share no transaction. Reserve before submit so crash cleanup can cancel; expose partial failures explicitly. Report Requested/ObservedPending only when actually observed, never Delivered. Corruption never resets storage to first install; dedup is not trimmed by arbitrary counts/TTL.

[Root README](../../README.md)
