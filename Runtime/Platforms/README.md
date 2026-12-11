# Native adapters and simulation

Android and iOS use Unity Mobile Notifications 2.5.0. The Editor uses a permission stand-in and does not call native permission coroutines. Native builds require the active target, readable icons, and real platform resources. The package never clears another owner's notifications, channels, or badge.
