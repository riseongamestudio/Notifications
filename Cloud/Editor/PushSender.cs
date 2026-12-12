using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RiseOn.Notifications.Cloud.Editor {
    internal readonly struct PushProject {
        internal readonly string id, androidApp, iosApp, account, accessProblem;
        internal readonly bool supportsMessaging;

        internal PushProject(string id, string androidApp, string iosApp, string account, bool supportsMessaging, string accessProblem = null) {
            this.id = id;
            this.androidApp = androidApp;
            this.iosApp = iosApp;
            this.account = account;
            this.supportsMessaging = supportsMessaging;
            this.accessProblem = accessProblem;
        }

        // Compose supplies the facade-verified ID, or null; Firebase owns validation.
        internal bool Verified => !string.IsNullOrEmpty(id);
        internal bool CanSend => Verified && supportsMessaging && !string.IsNullOrEmpty(account);
        internal string Composer => Verified ? $"https://console.firebase.google.com/project/{id}/notification" : null;
        internal string Apns => Verified ? $"https://console.firebase.google.com/project/{id}/settings/cloudmessaging" : null;
    }

    internal sealed class PushSendPlan {
        internal readonly PushProject project;
        internal readonly PushPreview preview;
        internal readonly string revision, target, campaign, label, environment;
        internal readonly JObject request;

        internal PushSendPlan(PushProject project, PushSettings settings, PushDraft draft, DateTimeOffset now) {
            this.project = project;
            preview = draft.Build(settings, now, out request, out target);
            campaign = draft.campaign;
            label = draft.label;
            environment = settings.environment;
            draft.Build(settings, DateTimeOffset.UnixEpoch, out var stable, out _);
            using var sha = SHA256.Create();
            var key = new JArray(project.id, project.androidApp, project.iosApp, project.account, project.supportsMessaging, environment, stable);
            revision = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(key.ToString(Formatting.None))));
        }
    }

    internal sealed class PushSender {
        internal const string HistoryPath = "UserSettings/RiseOn/Notifications.Cloud/history.jsonl";
        private static readonly HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false }) {
            Timeout = TimeSpan.FromSeconds(30)
        };

        private readonly Func<string, string, Task<(string Bearer, string QuotaProject)>> access;
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> post;
        private readonly Action<string> history;

        internal PushSender(Func<string, string, Task<(string Bearer, string QuotaProject)>> access, Func<HttpRequestMessage, Task<HttpResponseMessage>> post = null,
            Action<string> history = null) {
            this.access = access;
            this.post = post ?? (request => http.SendAsync(request));
            this.history = history ?? WriteHistory;
        }

        internal async Task<string> Submit(Func<PushSendPlan> readCurrent, string expectedRevision, bool dryRun,
            string confirmedProject, string confirmedTarget) {
            var plan = ReadExpected(readCurrent, expectedRevision);
            if (!plan.project.CanSend) throw new InvalidOperationException("Select Google Cloud CLI or Service Account mode in Firebase settings and verify every mobile app config present in the project.");
            if (!dryRun && plan.preview.confirm && (confirmedProject != plan.project.id || confirmedTarget != plan.target))
                throw new InvalidOperationException("Confirm the exact project ID and destination for this preview.");

            string result;
            (string Bearer, string QuotaProject) credential;
            try { credential = await access(plan.project.id, plan.project.account); }
            catch (InvalidOperationException error) { return Complete(history, plan, dryRun, error.Message); }
            catch (Exception) { return Complete(history, plan, dryRun, "OAuth authorization failed. Review Google Cloud CLI or Service Account in Firebase settings."); }
            plan = ReadExpected(readCurrent, expectedRevision);
            var payload = (JObject)plan.request.DeepClone();
            if (dryRun) payload["validate_only"] = true;
            using var request = new HttpRequestMessage(HttpMethod.Post, $"https://fcm.googleapis.com/v1/projects/{plan.project.id}/messages:send");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential.Bearer);
            if (credential.QuotaProject != null) request.Headers.Add("x-goog-user-project", credential.QuotaProject);
            request.Content = new StringContent(payload.ToString(Formatting.None), Encoding.UTF8, "application/json");
            try {
                using var response = await post(request);
                var body = await response.Content.ReadAsStringAsync();
                result = DescribeResponse(response, body, dryRun, plan.project.id);
            } catch (OperationCanceledException) { result = "FCM timed out. Delivery status is unknown."; }
            catch (HttpRequestException) { result = "FCM network request failed. Delivery status is unknown."; }
            catch (IOException) { result = "The FCM response could not be read. Delivery status is unknown."; }
            return Complete(history, plan, dryRun, result);

            static PushSendPlan ReadExpected(Func<PushSendPlan> readCurrent, string expectedRevision) {
                var current = readCurrent();
                if (current.revision != expectedRevision) throw new InvalidOperationException("The project, account or draft changed. Create a new preview.");
                return current;
            }

            static string Complete(Action<string> history, PushSendPlan plan, bool dryRun, string status) {
                try {
                    history(new JObject {
                        ["atUtc"] = DateTimeOffset.UtcNow, ["project"] = plan.project.id, ["environment"] = plan.environment,
                        ["target"] = plan.preview.target, ["campaign"] = plan.campaign, ["analyticsLabel"] = plan.label,
                        ["operation"] = dryRun ? "validate" : "send", ["result"] = status
                    }.ToString(Formatting.None));
                } catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
                    return status + " The local history could not be saved.";
                }
                return status;
            }
        }

        private static string DescribeResponse(HttpResponseMessage response, string body, bool dryRun, string project) {
            JObject json;
            try { json = JObject.Parse(body); }
            catch (JsonException) { json = null; }
            if (!response.IsSuccessStatusCode) {
                var status = (json?["error"] as JObject)?["status"]?.ToString();
                var detail = ((json?["error"] as JObject)?["details"] as JArray)?.OfType<JObject>()
                    .Select(item => item["errorCode"]?.ToString()).FirstOrDefault(code => SafeErrorCode(code));
                var reasons = ((json?["error"] as JObject)?["details"] as JArray)?.OfType<JObject>();
                if (reasons?.Any(item => item["reason"]?.ToString() is "SERVICE_DISABLED" &&
                    (item["metadata"] as JObject)?["service"]?.ToString() is "fcm.googleapis.com") is true)
                    return "FCM API is not enabled. Enable Firebase Cloud Messaging API (fcm.googleapis.com) in the target project's Google Cloud Console.";
                if (detail is "THIRD_PARTY_AUTH_ERROR" or "APNS_AUTH_ERROR")
                    return $"FCM HTTP {(int)response.StatusCode} / {detail}. Check the target project's APNs credentials and signing environment.";
                if (detail is "SENDER_ID_MISMATCH")
                    return $"FCM HTTP {(int)response.StatusCode} / {detail}. Verify that the test token belongs to the target Firebase project.";
                if ((int)response.StatusCode is 401)
                    return "FCM HTTP 401. The sending token was rejected. For Google Cloud CLI, run gcloud auth application-default login and refresh Firebase access; otherwise check the service account. Check Firebase Cloud Messaging API Admin and Service Usage Consumer on the target project.";
                if ((int)response.StatusCode is 403)
                    return "FCM HTTP 403. Check Firebase Cloud Messaging API Admin (cloudmessaging.messages.create) and, for Google Cloud CLI, Service Usage Consumer (serviceusage.services.use) on the target project. Check OAuth scopes and enable the FCM API.";
                return $"FCM HTTP {(int)response.StatusCode}" + (SafeErrorCode(status) ? " " + status : "") +
                    (detail == null ? "." : " / " + detail + ".");
            }
            if (dryRun) return "FCM validated the request.";
            var id = json?["name"]?.ToString();
            if (id != null && System.Text.RegularExpressions.Regex.IsMatch(id,
                @"\Aprojects/" + System.Text.RegularExpressions.Regex.Escape(project) + @"/messages/[A-Za-z0-9_:%.-]{1,256}\z"))
                return "FCM accepted " + id;
            return "FCM accepted the request without a readable message ID.";
        }

        private static bool SafeErrorCode(string code) { return code is "INVALID_ARGUMENT" or "UNAUTHENTICATED" or "PERMISSION_DENIED"
            or "NOT_FOUND" or "RESOURCE_EXHAUSTED" or "UNAVAILABLE" or "INTERNAL" or "UNREGISTERED"
            or "SENDER_ID_MISMATCH" or "THIRD_PARTY_AUTH_ERROR" or "QUOTA_EXCEEDED" or "APNS_AUTH_ERROR"; }

        private static void WriteHistory(string entry) {
            Directory.CreateDirectory(Path.GetDirectoryName(HistoryPath));
            File.AppendAllText(HistoryPath, entry + "\n", new UTF8Encoding(false));
        }
    }
}