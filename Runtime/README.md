# Runtime

NotificationSdk exposes boot readiness, desired reminders, preferences, native ownership, outcomes, and sticky opened occurrences. Mutations run on the Unity thread after Boot. Native state and the ledger are separate; partial failures remain visible and are not reported as success.
