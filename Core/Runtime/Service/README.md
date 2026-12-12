# SDK and lifetime

Developers await NotificationSdk.Boot.WhenReady and check the outcome before mutations. The pack initializes only through Boot, creates its persistent host, and owns pause/focus; the game neither attaches a component nor forwards lifecycle calls. Foreground stores desired state only, background builds a plan, and foreground captures opens before cleanup. Minimum session uses foreground time recorded at pause and does not grow in the background. APIs run on the Unity thread and getters never initialize. Bootstrapper owns Retry for initialization/storage/backend failures.

[Root README](../../README.md)
