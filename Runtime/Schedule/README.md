# Time semantics

Developers use At for an instant, After for duration from call time, and Local for date/time in the current zone. Desired entries store an instant once and do not recompute delay/zone after restart. Rules resolve from the last background transition: duration differs from calendar day +N; daily slots have finite counts and lead time. DST gaps/ambiguities are rejected rather than shifted; past times are not replayed. Occurrences with the same type or time remain intentionally independent.

The SDK refreshes the BCL TimeZoneInfo cache when resolving Local and captures one zone per new plan to observe system zone changes. At/After and stored desired entries do not move with a new zone. The BCL cache is process-wide: do not retain TimeZoneInfo.Local/Utc references as identity in ConvertTime; reacquire properties as needed, following [Microsoft's guidance](https://learn.microsoft.com/en-us/dotnet/api/system.timezoneinfo.clearcacheddata). There is no polling or custom native receiver.

[Root README](../../README.md)
