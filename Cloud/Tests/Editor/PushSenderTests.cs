using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Notifications.Cloud.Editor;
using UnityEngine;

namespace RiseOn.Notifications.Cloud.Tests {
    public sealed class PushSenderTests {
        private PushSettings settings;
        private PushDraft draft;
        private PushProject project;

        [SetUp]
        public void SetUp() {
            settings = ScriptableObject.CreateInstance<PushSettings>();
            settings.gameSlug = "puzzle";
            draft = new PushDraft { typeId = "event", title = "Title", body = "Body", campaign = "test" };
            project = new PushProject("verified-project", "game.android", "game.ios", "mock@example.invalid", true);
        }

        [TearDown]
        public void TearDown() { UnityEngine.Object.DestroyImmediate(settings); }

        [TestCase(false)]
        [TestCase(true)]
        public async Task HttpValidationAndSendUseVerifiedProjectAndRedactTargetAndErrors(bool fid) {
            const string testId = "aaaaaaaaaaaaaaaaaaaaaa";
            draft.target = fid ? PushTarget.Fid : PushTarget.Token;
            draft.audience = testId;
            settings.environment = "prod";
            var revision = Read().revision;
            var calls = 0;
            var history = new List<string>();
            var sender = new PushSender((id, account) => {
                Assert.That(id, Is.EqualTo(project.id));
                Assert.That(account, Is.EqualTo(project.account));
                return Task.FromResult(("test-bearer", (string)null));
            }, async request => {
                Assert.That(request.RequestUri.AbsoluteUri, Is.EqualTo("https://fcm.googleapis.com/v1/projects/verified-project/messages:send"));
                var body = await request.Content.ReadAsStringAsync();
                Assert.That(body, Does.Contain(testId));
                Assert.That(body, Does.Contain(fid ? "\"fid\":" : "\"token\":"));
                Assert.That(body, Does.Not.Contain(fid ? "\"token\":" : "\"fid\":"));
                calls++;
                if (calls is 1) {
                    Assert.That(body, Does.Contain("\"validate_only\":true"));
                    return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent(
                        "{\"error\":{\"status\":\"INVALID_ARGUMENT\",\"message\":\"" + testId + "\"}}") };
                }
                Assert.That(body, Does.Not.Contain("validate_only"));
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(
                    "{\"name\":\"projects/verified-project/messages/123\"}") };
            }, history.Add);
            Assert.That(Read().preview.json, Does.Not.Contain(testId));
            Assert.That(await sender.Submit(Read, revision, true, null, null), Does.Contain("FCM HTTP 400 INVALID_ARGUMENT"));
            Assert.ThrowsAsync<InvalidOperationException>(async () => await sender.Submit(Read, revision, false, "other", testId));
            Assert.That(await sender.Submit(Read, revision, false, project.id, testId), Does.Contain("messages/123"));
            Assert.That(calls, Is.EqualTo(2));
            Assert.That(string.Join("\n", history), Does.Not.Contain(testId).And.Not.Contain("test-bearer"));
            Assert.That(project.Composer, Is.EqualTo("https://console.firebase.google.com/project/verified-project/notification"));
            Assert.That(project.Apns, Does.EndWith("/verified-project/settings/cloudmessaging"));
        }

        [Test]
        public void RecheckAfterOAuthRejectsChangedDraftBeforeNetwork() {
            var revision = Read().revision;
            var sender = new PushSender((_, _) => { draft.title = "Moved"; return Task.FromResult(("bearer", (string)null)); },
                _ => throw new AssertionException("A stale draft must never reach HTTP."));
            Assert.ThrowsAsync<InvalidOperationException>(async () => await sender.Submit(Read, revision, false, project.id, Read().target));
        }

        [Test]
        public async Task SenderReportsNetworkFailureWithoutRetryOrRawException() {
            var calls = 0;
            var sender = new PushSender((_, _) => Task.FromResult(("bearer", (string)null)), _ => {
                calls++;
                throw new HttpRequestException("private request detail");
            }, record => Assert.That(record, Does.Not.Contain("private request detail")));
            Assert.That(await sender.Submit(Read, Read().revision, true, null, null), Does.Contain("network"));
            Assert.That(calls, Is.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task AdcSendsQuotaHeaderOnValidateAndSend(bool dryRun) {
            project = new PushProject("verified-project", "game.android", "game.ios", "gcloud ADC", true);
            Assert.That(project.CanSend, Is.True);
            var sender = new PushSender((_, _) => Task.FromResult(("adc-bearer", project.id)), request => {
                Assert.That(request.Headers.Authorization.Parameter, Is.EqualTo("adc-bearer"));
                Assert.That(request.Headers.GetValues("x-goog-user-project"), Is.EqualTo(new[] { project.id }));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });
            }, _ => { });
            await sender.Submit(Read, Read().revision, dryRun, project.id, Read().target);
        }

        [TestCase(401, "{}", "application-default login")]
        [TestCase(401, "{\"error\":{\"details\":[{\"errorCode\":\"THIRD_PARTY_AUTH_ERROR\"}]}}", "APNs credentials")]
        [TestCase(403, "{\"error\":{\"details\":[{\"errorCode\":\"SENDER_ID_MISMATCH\"}]}}", "SENDER_ID_MISMATCH")]
        [TestCase(403, "{}", "cloudmessaging.messages.create")]
        [TestCase(403, "{\"error\":{\"details\":[{\"reason\":\"SERVICE_DISABLED\",\"metadata\":\"unexpected\"}]}}", "FCM HTTP 403")]
        [TestCase(403, "{\"error\":{\"details\":[{\"reason\":\"SERVICE_DISABLED\",\"metadata\":{\"service\":\"fcm.googleapis.com\"}}]}}", "FCM API is not enabled")]
        public async Task AccessFailuresExplainRecoveryWithoutEchoingServerBody(int status, string json, string expected) {
            var sender = new PushSender((_, _) => Task.FromResult(("adc-bearer", project.id)), _ =>
                Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(json) }), _ => { });
            Assert.That(await sender.Submit(Read, Read().revision, true, null, null), Does.Contain(expected).And.Not.Contain("adc-bearer"));
        }

        [Test]
        public void FirebaseCliCannotSendAndPointsToBothSupportedModes() {
            project = new PushProject("verified-project", "game.android", "game.ios", "cli@example.invalid", false);
            Assert.That(project.CanSend, Is.False);
            var sender = new PushSender((_, _) => throw new AssertionException("CLI must not request a bearer."));
            var error = Assert.ThrowsAsync<InvalidOperationException>(async () => await sender.Submit(Read, Read().revision, true, null, null));
            Assert.That(error.Message, Does.Contain("Google Cloud CLI").And.Contain("Service Account"));
        }

        private PushSendPlan Read() { return new(project, settings, draft, DateTimeOffset.UtcNow); }
    }
}