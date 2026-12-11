# SDK lifetime

Wait for NotificationSdk.Boot.WhenReady() before mutations. The package owns its persistent host and pause/focus lifecycle; a game does not add a lifecycle component. Getters do not initialize the service.
