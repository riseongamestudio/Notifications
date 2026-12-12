using System;
using System.IO;
using System.Linq;
using RiseOn.Firebase.Editor;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Notifications.Cloud.Editor {
    internal static partial class PushSettingsProvider {
        private const string ComposeSection = "RiseOn.Notifications.Cloud.Compose";
        private static readonly PushDraft sendDraft = new();
        private static readonly PushSender sender = new(FirebaseMessagingEditor.GetAccessAsync);
        private static readonly (string, PushTarget)[] ordinaryTargets = {
            ("All subscribers", PushTarget.All), ("Language", PushTarget.Language), ("Version", PushTarget.Version),
            ("Platform", PushTarget.Platform), ("Condition", PushTarget.Condition), ("Test token", PushTarget.Token), ("Test FID", PushTarget.Fid)
        };
        private static PushSendPlan preview;
        private static string confirmedProject = "", confirmedTarget = "", sendResult;
        private static bool sending;
        private static Vector2 previewScroll;

        private static void InvalidateCompose() {
            preview = null;
            confirmedProject = confirmedTarget = "";
        }

        private static PushProject ReadProject() {
            var id = FirebaseMessagingEditor.VerifiedProjectId;
            if (id == null) return default;
            var account = FirebaseMessagingEditor.DescribeAccess(out var supportsMessaging, out var problem);
            return new PushProject(id, FirebaseMessagingEditor.AndroidAppId,
                FirebaseMessagingEditor.IosAppId, account, supportsMessaging, problem);
        }

        private static void DrawCompose(PushSettings settings) {
            using var section = Section.Foldout(ComposeSection, "Compose", "Preview and send an immediate notification, or open Firebase Composer.", open: false);
            if (!section.Open) return;
            var project = ReadProject();
            if (!project.Verified) {
                if (HelpBoxUtils.Draw("Verify at least one mobile app config. All present configs must be valid and name the same Firebase project.", MessageType.Warning, new GUIContent("Firebase settings")))
                    SettingsService.OpenProjectSettings(FirebasePage);
            } else {
                Value("Firebase project", project.id);
                Value("Android app", project.androidApp);
                Value("iOS app", project.iosApp);
                Value("Sending account", project.account ?? "Unavailable");
                if (GUILayout.Button("Open Notifications Composer")) {
                    if (ReadProject().Composer is { } composer) Application.OpenURL(composer);
                }
                if (!project.CanSend &&
                    HelpBoxUtils.Draw(project.supportsMessaging ? project.accessProblem ?? "Check Google Cloud CLI ADC or select a service account key." :
                        "Select Google Cloud CLI or Service Account mode to validate or send using FCM HTTP v1.", MessageType.Info, new GUIContent("Firebase settings")))
                    SettingsService.OpenProjectSettings(FirebasePage);
            }
            if (sendResult != null) HelpBoxUtils.Draw(sendResult, MessageType.Info);
            if (File.Exists(PushSender.HistoryPath) && GUILayout.Button("Reveal send history"))
                EditorUtility.RevealInFinder(Path.GetFullPath(PushSender.HistoryPath));

            if (Pending || !settings.enabledForGame || RuntimeProblem(settings) != null) {
                HelpBoxUtils.Draw(Pending ? "Apply the runtime edits before composing." : "Apply an enabled Cloud configuration with a game slug and notification types.",
                    MessageType.Info);
                return;
            }

            Value("Environment", settings.IsProduction ? "Production" : "QA");
            using var busy = new EditorGUI.DisabledScope(sending);
            var choices = settings.types.Select(type => (type.displayName, type.id)).ToArray();
            ChoiceFieldUtils.Value(new GUIContent("Message type"), choices, sendDraft.typeId, picked => {
                sendDraft.typeId = picked;
                sendDraft.target = settings.FindType(picked).requiresConsent ? PushTarget.TypeTopic : PushTarget.All;
                sendDraft.audience = "";
                InvalidateCompose();
            });
            var selected = settings.FindType(sendDraft.typeId);
            if (selected == null) return;

            EditorGUI.BeginChangeCheck();
            if (selected.requiresConsent) {
                Value("Opt-in topic", settings.TypeTopic(selected));
            } else {
                ChoiceFieldUtils.Value(new GUIContent("Destination"), ordinaryTargets, sendDraft.target, picked => {
                    sendDraft.target = picked;
                    sendDraft.audience = "";
                    InvalidateCompose();
                });
                switch (sendDraft.target) {
                    case PushTarget.Token:
                    case PushTarget.Fid:
                        sendDraft.audience = EditorGUILayout.PasswordField("Test device ID", sendDraft.audience);
                        break;
                    case PushTarget.All:
                        Value("Subscriber topic", settings.TypeTopic(selected) + ".all");
                        break;
                    case PushTarget.Platform:
                        ChoiceFieldUtils.Value(new GUIContent("Platform"), new[] { ("Android", "android"), ("iOS", "ios") }, sendDraft.audience,
                            picked => { sendDraft.audience = picked; InvalidateCompose(); });
                        break;
                    default:
                        sendDraft.audience = EditorGUILayout.TextField("Target value", sendDraft.audience);
                        break;
                }
            }
            sendDraft.title = EditorGUILayout.TextField("Title", sendDraft.title);
            EditorGUILayout.LabelField("Body");
            sendDraft.body = EditorGUILayout.TextArea(sendDraft.body, GUILayout.MinHeight(44));
            sendDraft.campaign = EditorGUILayout.TextField("Campaign ID", sendDraft.campaign);
            sendDraft.route = EditorGUILayout.TextField("Internal route", sendDraft.route);
            sendDraft.image = EditorGUILayout.TextField("HTTPS image URL", sendDraft.image);
            if (!string.IsNullOrWhiteSpace(sendDraft.image)) sendDraft.omitIosImage = EditorGUILayout.Toggle("Omit iOS image", sendDraft.omitIosImage);
            sendDraft.ttl = EditorGUILayout.IntField("TTL (seconds)", sendDraft.ttl);
            sendDraft.androidHigh = EditorGUILayout.Toggle("High priority", sendDraft.androidHigh);
            sendDraft.androidTag = EditorGUILayout.TextField("Android tray tag", sendDraft.androidTag);
            sendDraft.label = EditorGUILayout.TextField("Analytics label", sendDraft.label);
            EditorGUILayout.LabelField("Custom data (JSON)");
            sendDraft.customData = EditorGUILayout.TextArea(sendDraft.customData, GUILayout.MinHeight(44));
            if (EditorGUI.EndChangeCheck()) InvalidateCompose();
            if (GUILayout.Button("Preview payload")) Run(() => { InvalidateCompose(); preview = ReadPlan(); });
            if (preview == null) return;
            Value(preview.preview.explicitConsent ? "Opt-in topic" : "Destination", preview.preview.target);
            Value("Message size", preview.preview.bytes + " UTF-8 bytes");
            previewScroll = EditorGUILayout.BeginScrollView(previewScroll, GUILayout.Height(160));
            EditorGUILayout.SelectableLabel(preview.preview.json, EditorStyles.textArea, GUILayout.MinHeight(260));
            EditorGUILayout.EndScrollView();

            if (preview.preview.confirm) {
                HelpBoxUtils.Draw("Confirm the destination and Firebase project ID before sending. Recipient count is unknown.", MessageType.Warning);
                confirmedProject = EditorGUILayout.TextField("Confirm project", confirmedProject);
                confirmedTarget = sendDraft.target is PushTarget.Token or PushTarget.Fid
                    ? EditorGUILayout.PasswordField("Confirm target", confirmedTarget)
                    : EditorGUILayout.TextField("Confirm target", confirmedTarget);
            }
            using (new EditorGUI.DisabledScope(!project.CanSend)) {
                if (GUILayout.Button("Validate without sending")) Submit(true);
                using (new EditorGUI.DisabledScope(preview.preview.confirm &&
                    (confirmedProject != preview.project.id || confirmedTarget != preview.target))) {
                    if (GUILayout.Button("Send notification")) Submit(false);
                }
            }

            static void Value(string label, string value) { EditorGUILayout.LabelField(new GUIContent(label), new GUIContent(value, value)); }

            static PushSendPlan ReadPlan() {
                if (Pending) throw new InvalidOperationException("Apply the runtime edits and create a new preview.");
                var current = PushBuildSetup.ReadSettings() ?? throw new InvalidOperationException("The Cloud settings were removed.");
                return new PushSendPlan(ReadProject(), current, sendDraft, DateTimeOffset.UtcNow);
            }

            static async void Submit(bool dryRun) {
                sending = true;
                var revision = preview.revision;
                try { sendResult = await sender.Submit(ReadPlan, revision, dryRun, confirmedProject, confirmedTarget); }
                catch (Exception error) { sendResult = error.Message; }
                finally {
                    if (!dryRun) InvalidateCompose();
                    sending = false;
                    UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                }
            }
        }
    }
}