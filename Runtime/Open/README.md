# Sticky opened events

Opened occurrences remain FIFO-pending across restart until a listener is ready. Dispatch snapshots handlers, records handler exceptions, and commits after callbacks. A crash before that commit may replay the occurrence, so consumers should be idempotent by occurrence ID.
