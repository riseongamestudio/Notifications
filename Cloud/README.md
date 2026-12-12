# RiseOn Notifications Cloud

Game developers use this package for Firebase Cloud Messaging and game-owned routing. Operators send immediately from Unity Editor or schedule in Firebase Console.

Boot waits for Firebase readiness and initial policy/registration/topic synchronization. Initial transport failure produces retryable Failed; cancellation cancels startup. Later policy-refresh failures retain one cancellable worker with bounded backoff. Successful Boot with notifications denied does not imply FCM registration.

## iOS platform verification

iOS real-device foreground delivery was observed in gate8. FCM/APNs registration, topic synchronization, and real-device background/cold Opened are not yet verified and remain deferred. The Simulator gate uses an injected Firebase native stub: simctl push supplies the APNs payload shape, and XCUITest taps notifications while backgrounded, terminated, and boot-delayed. It covers didReceiveNotificationResponse where iOS emits it, Unity's cold-launch last-response query, and managed Opened routing. It does not validate live FCM transport or APNs behavior.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Types and consent](#types-and-consent)
- [Opening notifications](#opening-notifications)
- [Sending and scheduling](#sending-and-scheduling)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

| Dependency | Version | Installation | Purpose |
|---|---|---|---|
| Unity | 6000.3 | Unity Hub | Editor and mobile Players |
| Odin Inspector | Compatible with Unity 6000.3 | Asset Store | Settings and authoring |
| `com.riseon.notifications` | 3.0.0 | RiseOn registry | OS permission, icons, channels, iOS taps |
| `com.riseon.firebase` | 6.1.0 | RiseOn registry | Firebase app, configuration verification, Editor FCM access |
| `com.google.firebase.messaging` | 13.17.0 | RiseOn registry | FCM registration, topics, push reception |
| `com.google.firebase.app` | 13.17.0 | RiseOn registry | App SDK pinned with Messaging |
| `com.riseon.bootstrapper` | 4.0.2 | RiseOn registry | Startup step |
| `com.riseon.utils` | 6.1.3 | RiseOn registry | Project Settings controls |
| `com.unity.mobile.notifications` | 2.5.0 | Unity Package Manager | Android/iOS integration |
| `com.unity.modules.uielements` | 1.0.0 | Unity module | Consent dialog |
| `com.riseon.debug` | 3.0.3 | RiseOn registry | Diagnostics and QA commands |
| `com.unity.nuget.newtonsoft-json` | 3.2.1 | Unity Package Manager | Payloads and send history |

## Installation

In Packages/manifest.json, use RiseOn scopes com.riseon and com.google.firebase, and OpenUPM for UniTask, LitMotion, and EDM4U:

```json
{"scopedRegistries":[{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon","com.google.firebase"]},{"name":"OpenUPM","url":"https://package.openupm.com","scopes":["com.google","com.cysharp","com.annulusgames"]}]}
```

<!-- riseon:self-install -->
```json
{"dependencies":{"com.riseon.notifications.cloud":"1.0.1"}}
```
<!-- /riseon:self-install -->

For local checkouts use `file:D:/Unity/Projects/Notifications/Core` and `file:D:/Unity/Projects/Notifications/Cloud`. Git URLs are `https://github.com/riseongamestudio/Notifications.git?path=/Cloud` and `https://github.com/riseongamestudio/Notifications.git?path=/Core`, followed by the desired ref fragment. Upgrading from root-level Core requires changing both path and ref to the split release.

## Overview

Core owns OS permission and shared iOS tap reception. Cloud synchronizes enabled types, permission, and Firebase cohorts. The game owns in-app choices, foreground banners, and its router.

## Quick start

1. Open **RiseOn > Notifications > Cloud**, create settings, and choose game slug, QA/Production, and default locale. Use separate Firebase projects for QA and production.
2. Declare Notification types and click Apply runtime to save the asset and generate PushTypes.cs under Assets/RiseOn/Notifications.Cloud/Generated/. For ID changes, Preview renames, review callers/reference counts, then Refactor callers and apply runtime. Each type's GUID preserves choices across rename/restart. Removal requires no remaining callers. Asset Undo does not undo script refactoring: after Undo of an applied asset, Redo it and change IDs through draft/Preview. Apply blocks asset/output key mismatches. Keep topic suffixes and channel IDs stable across updates; commit settings and generated code in the game repo.
3. In Local Notifications, disable Automatically request permission on app open, Apply the catalog, and choose an Android small icon. In Cloud, select the target, Check configuration, Preview push setup, then Apply push setup. Repeat for each shipped platform. Check the APNs key in Cloud Messaging and inspect entitlements in the signed iOS build.
4. Add PushSdk.Boot to the profile; it defaults to Background and requires Firebase and Notifications Core. With Consent, run Consent before Firebase. Android pre-init disables Messaging auto-init and Analytics collection when Cloud is enabled. Firebase Analytics 5.0.1 applies collection policy after Consent and when choices change. With Cloud disabled, the manifest sets only the Messaging flag.
5. On the Unity thread, call PushSdk.SetLocale(savedGameLocale) before starting the profile when known, and on language changes. Cloud persists installation locale for the next launch; null selects configured locale.
6. After onboarding, request permission through NotificationSdk.RequestPermission() from a player action. After denial, the game may offer NotificationSdk.OpenSettings().

Android writes the notification-open activity from the manifest launcher: default com.google.firebase.MessagingUnityPlayerActivity, or the declared custom activity/alias class. Reapply and rebuild after launcher changes.

Do not edit PushTypes.cs manually. Apply compares the complete output with applied settings, including the gate and initializer. Restore committed file/assets before draft edits if output differs. If output writing fails after refactoring, Apply restores callers, output, and asset. Restoration failures are reported with the original error for repair before retrying.

## Types and consent

Ordinary types default to enabled. After successful Boot use PushSdk.IsEnabled(PushTypes.Event) and PushSdk.SetEnabled(PushTypes.Event, enabled) for in-game switches. Each type has an Android channel the player may disable in OS settings.

Explicit-consent types configure text and text version. Call await PushSdk.RequestConsent(PushTypes.Offer) from a player action to ask at most once for each decision at the current version. Custom UI can call PushSdk.SetEnabled(PushTypes.Offer, true, "v1") after acceptance of that text version. Disable with PushSdk.SetEnabled(PushTypes.Offer, false). GetConsent returns decision/time/version; IsEnabled applies the current version.

The default UI Toolkit dialog follows Light/Dark and provides scrollable terms. Custom prefabs require a root UIDocument, consent-title/consent-body Labels, and consent-accept/consent-decline Buttons; the pack supplies type-specific content.

| Type | Topics |
|---|---|
| Ordinary | ro.<game>.<env>.<suffix>.all, .lang.<locale>, .platform.<android-or-ios>, .version.<major>_<minor>, and .qa when enabled in QA |
| Explicit consent | ro.<game>.<env>.<suffix> |

Disabling a type immediately stops Cloud banners/routes and removes topics. Offline removal retries on app open or refresh. Alerts already delivered to the OS may remain in the tray. Promotional types require explicit recorded consent and in-app withdrawal. [Apple 4.5.4](https://developer.apple.com/app-store/review/guidelines/#apple-ecosystem), [Google Play policy](https://support.google.com/googleplay/android-developer/answer/9969861), [GDPR Articles 7/21](https://eur-lex.europa.eu/eli/reg/2016/679/oj), and [ePrivacy Article 13](https://eur-lex.europa.eu/eli/dir/2002/58/oj).

## Opening notifications

Subscribe to Opened after the router/player data is ready; += may synchronously deliver a pending tap on the Unity thread. Unsubscribe when replacing/destroying the router. Use ReceivedInForeground for in-app banners and the same handler when the player taps a banner.

```csharp
using RiseOn.Notifications.Cloud;

public interface IGameRouter {
    bool CanOpenEvent(string eventId);
    void OpenEvent(string eventId, string campaignId, string tab);
}

public sealed class PushRouting : System.IDisposable {
    private readonly IGameRouter router;

    public PushRouting(IGameRouter readyRouter) {
        router = readyRouter;
        PushSdk.Opened += Route;
    }

    public void Dispose() => PushSdk.Opened -= Route;

    private void Route(PushMessage message) {
        if (message.Route is not "events/summer" || message.CampaignId is not "summer-launch") return;
        if (!message.Type.Equals(PushTypes.Event) || !router.CanOpenEvent("summer")) return;
        var tab = message.Data.TryGetValue("tab", out var value) && value is "challenges" ? "challenges" : "overview";
        router.OpenEvent("summer", message.CampaignId, tab);
    }
}
```

Console payloads require ro_v=1, ro_kind=event (the exact type ID), ro_campaign_id=summer-launch, ro_route=events/summer, and optional tab=challenges. Unknown routes/schemas only open the app. Tap/receipt queues last only within the same process.

## Sending and scheduling

In Compose, check project ID, app IDs, and environment. Android-only/iOS-only games need valid configuration for that platform; every configuration present must be valid and identify the same project. Select access under RiseOn > Firebase; Cloud uses the Firebase facade and stores no credentials.

| Access | Compose send/validate |
|---|---|
| Firebase CLI | No public FCM bearer command; the page links to the alternatives |
| Google Cloud CLI (ADC) | Google account, no service-account key |
| Service Account | Choose JSON outside the project on the Firebase page |

Install gcloud, choose its mode, and Sign in to run gcloud auth application-default login in a terminal. Complete login, then Refresh. Firebase CLI login or gcloud auth login does not replace ADC. Firebase obtains print-access-token, caches until one minute before expiry, shows tokeninfo email or gcloud ADC, and supplies bearer plus x-goog-user-project for the verified target. No set-quota-project is needed.

The account needs cloudmessaging.messages.create (Firebase Cloud Messaging API Admin); ADC also needs serviceusage.services.use (Service Usage Consumer). Enable Firebase Cloud Messaging API (fcm.googleapis.com). A 401 requests re-login/check/Refresh; 403 points to IAM/scope; disabled API is reported separately. [ADC and REST](https://cloud.google.com/docs/authentication/rest).

Choose type/target, compose content, then Preview payload. Explicit-consent types permit only their configured opt-in topic. Validate without sending uses FCM validate_only. Send notification requires retyping the exact project ID and target for production or .all. Regenerate preview if project, account, or draft changes. Redacted token/FID history is stored at UserSettings/RiseOn/Notifications.Cloud/history.jsonl. Analytics labels help compare delivery in Console. [FCM HTTP v1](https://firebase.google.com/docs/reference/fcm/rest/v1/projects.messages/send).

Open Notifications Composer configures schedule, timezone, repeats, Analytics audiences, or A/B tests in the verified project's Firebase Console. Explicit-consent campaigns must select the opted-in topic and correct type ID in data. Android Console sends must choose the declared type channel ID; Compose fills it automatically. [Firebase Composer](https://firebase.google.com/docs/cloud-messaging/send/firebase-console).

QA checks real devices with verified token/FID, warm/cold taps, muted channels, iOS images through a Notification Service Extension, and correct APNs signing/environment. Non-Final Debug Notifications Cloud offers status and simulated tap/foreground commands. Android Firebase Messaging 13.17 uses RegisterAsync and RegistrationReceived for FID when firebase_messaging_installation_id_enabled=true; deprecated GetTokenAsync/TokenReceived are disabled in that mode. Copy QA registration ID and use Test FID in Compose. firebase_messaging_auto_init_enabled=false disables only automatic registration; Cloud registers explicitly after policy/permission allow. [Unity 13.17 source](https://github.com/firebase/firebase-unity-sdk/blob/v13.17.0/messaging/src/FirebaseMessaging.cs), [Android FCM](https://firebase.google.com/docs/cloud-messaging/android/get-started), [HTTP v1 targets](https://firebase.google.com/docs/reference/fcm/rest/v1/projects.messages#Message).

## Components

| Component | Reader |
|---|---|
| PushSdk and PushTypes | Game developers: Boot, choices, locale, callbacks |
| Cloud setup | Build developers: configuration, channels, icons, APNs |
| Compose | Operators: compose, validate, send, inspect history |

## Change log

Read [CHANGELOG](CHANGELOG.md).

## License

See [LICENSE](LICENSE.md).
