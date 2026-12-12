# RiseOn Notifications

| Package | Directory | Purpose |
|---|---|---|
| `com.riseon.notifications` | [Core](Core/README.md) | Local reminders and notification permission |
| `com.riseon.notifications.cloud` | [Cloud](Cloud/README.md) | Firebase Cloud Messaging push |

## iOS platform verification

Real-device foreground delivery was observed in gate8. FCM/APNs registration and topic synchronization, plus real-device background/cold Opened delivery, are not yet verified. The iOS Simulator gate uses a test-only Firebase native stub and verifies tap/Opened routing for background, cold-start, and boot-delayed launches with simctl push and XCUITest. Simulator evidence does not establish live FCM or APNs behavior; see [Cloud](Cloud/README.md).

When upgrading from Core at the repository root, change Git installation URLs to `?path=/Core` before the ref fragment, or point local file: dependencies to `Core`. Install push with `?path=/Cloud` or the `Cloud` directory. Core 3.0.0 retains the canonical authoring hash correction released in 2.0.2 and introduces the shared Core/Cloud public APIs.
