using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RiseOn.Notifications.Cloud.Editor {
    internal enum PushTarget { All, Language, Version, Platform, Condition, Token, Fid, TypeTopic }

    internal sealed class PushDraft {
        internal string typeId = "";
        internal PushTarget target;
        internal string audience = "", title = "", body = "", campaign = "", route = "", image = "", label = "", androidTag = "";
        internal bool androidHigh, omitIosImage;
        internal int ttl = 3600;
        internal string customData = "";

        internal PushPreview Preview(PushSettings settings, DateTimeOffset now) { return Build(settings, now, out _, out _); }

        internal PushPreview Build(PushSettings settings, DateTimeOffset now, out JObject request, out string exactTarget) {
            settings.Validate();
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body))
                throw new ArgumentException("Fill in the title and body.");
            if (!Regex.IsMatch(campaign ?? "", @"\A[A-Za-z0-9_.-]{1,64}\z"))
                throw new ArgumentException("Set a campaign ID of 1–64 letters, digits, dots, underscores or hyphens.");
            if (!string.IsNullOrEmpty(route) && !PushMessage.IsInternalRoute(route))
                throw new ArgumentException("Use an internal route such as events/summer.");
            if (!string.IsNullOrEmpty(label) && !Regex.IsMatch(label, @"\A[A-Za-z0-9_.~-]{1,50}\z"))
                throw new ArgumentException("Use a valid analytics label of up to 50 characters.");
            if (ttl is < 0 or > 2419200) throw new ArgumentException("Use TTL between 0 and 2,419,200 seconds.");

            if (!settings.enabledForGame) throw new InvalidOperationException("Enable and apply Notifications Cloud settings first.");
            var type = settings.FindType(typeId) ?? throw new ArgumentException("Select a declared message type.");
            var destination = Destination(settings, type);
            exactTarget = destination.value;
            var mayReachIos = target is not PushTarget.Platform || audience is not "android";
            var hasImage = !string.IsNullOrWhiteSpace(image);
            var iosImage = hasImage && mayReachIos && !omitIosImage;
            if (hasImage && (!Uri.TryCreate(image, UriKind.Absolute, out var uri) || uri.Scheme is not "https" || uri.UserInfo.Length is not 0))
                throw new ArgumentException("Use an HTTPS image URL without embedded credentials.");
            if (iosImage && (!settings.iosImageExtension || string.IsNullOrEmpty(System.IO.Path.GetExtension(new Uri(image).AbsolutePath))))
                throw new ArgumentException("Install the iOS Notification Service Extension, use an image URL with an extension, or omit the iOS image.");

            var data = ParseData(type.id);
            var androidAlert = new JObject { ["channel_id"] = type.channelId };
            if (hasImage) androidAlert["image"] = image;
            if (!string.IsNullOrEmpty(androidTag)) androidAlert["tag"] = androidTag;
            var android = new JObject {
                ["ttl"] = ttl.ToString(CultureInfo.InvariantCulture) + "s",
                ["priority"] = androidHigh ? "HIGH" : "NORMAL",
                ["notification"] = androidAlert
            };
            var apns = new JObject {
                ["headers"] = new JObject {
                    ["apns-push-type"] = "alert",
                    ["apns-priority"] = "10",
                    ["apns-expiration"] = (ttl is 0 ? 0L : now.AddSeconds(ttl).ToUnixTimeSeconds()).ToString(CultureInfo.InvariantCulture)
                }
            };
            if (iosImage) {
                apns["payload"] = new JObject { ["aps"] = new JObject { ["mutable-content"] = 1 } };
                apns["fcm_options"] = new JObject { ["image"] = image };
            }
            var message = new JObject {
                [destination.key] = destination.value,
                ["notification"] = new JObject { ["title"] = title, ["body"] = body },
                ["data"] = data,
                ["android"] = android,
                ["apns"] = apns
            };
            if (!string.IsNullOrEmpty(label)) message["fcm_options"] = new JObject { ["analytics_label"] = label };

            // Count the full UTF-8 message conservatively before redacting the test target.
            var bytes = Encoding.UTF8.GetByteCount(message.ToString(Formatting.None));
            var maximum = destination.key is "topic" or "condition" ? 2048 : 4096;
            if (bytes > maximum) throw new ArgumentException($"Message exceeds the {maximum} byte preview limit.");
            request = new JObject { ["message"] = message };
            message = (JObject)message.DeepClone();
            if (destination.key is "token" or "fid") message[destination.key] = "[redacted]";
            var json = new JObject { ["message"] = message }.ToString(Formatting.Indented);
            return new PushPreview(destination.display, json, bytes, type.requiresConsent, settings.IsProduction || destination.all);
        }

        private JObject ParseData(string type) {
            JObject data;
            try {
                if (string.IsNullOrWhiteSpace(customData)) data = new JObject();
                else {
                    using var text = new StringReader(customData);
                    using var json = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None, MaxDepth = 16 };
                    data = JObject.Load(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                    if (json.Read()) throw new JsonReaderException("Extra content after the data object.");
                }
            } catch (JsonException) { throw new ArgumentException("Enter custom data as a JSON object with unique keys and string values."); }
            foreach (var entry in data.Properties()) {
                var key = entry.Name;
                if (entry.Value.Type is not JTokenType.String || string.IsNullOrWhiteSpace(key) || key is "from" or "message_type" ||
                    key.StartsWith("google", StringComparison.OrdinalIgnoreCase) || key.StartsWith("gcm", StringComparison.OrdinalIgnoreCase) ||
                    key.StartsWith("ro_", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Custom data needs string values and keys outside the FCM and ro_ namespaces.");
            }
            data["ro_v"] = "1";
            data["ro_campaign_id"] = campaign;
            data["ro_kind"] = type;
            if (!string.IsNullOrEmpty(route)) data["ro_route"] = route;
            return data;
        }

        private (string key, string value, string display, bool all) Destination(PushSettings settings, PushType type) {
            var prefix = settings.TypeTopic(type);
            if (type.requiresConsent) {
                if (target is not PushTarget.TypeTopic || !string.IsNullOrWhiteSpace(audience))
                    throw new ArgumentException("This type requires its own opt-in topic.");
                return Topic(prefix);
            }
            switch (target) {
                case PushTarget.All: return ("topic", prefix + ".all", prefix + ".all", true);
                case PushTarget.Language: return Topic(prefix + ".lang." + PushSettings.NormalizeLocale(audience));
                case PushTarget.Version:
                    if (!Regex.IsMatch(audience ?? "", @"\A[0-9]+_[0-9]+\z")) throw new ArgumentException("Use a major_minor version target.");
                    return Topic(prefix + ".version." + audience);
                case PushTarget.Platform:
                    if (audience is not ("android" or "ios")) throw new ArgumentException("Choose android or ios.");
                    return Topic(prefix + ".platform." + audience);
                case PushTarget.Condition: return ("condition", audience, audience, ValidateCondition(prefix, audience, settings.qaTopic && !settings.IsProduction));
                case PushTarget.Token:
                case PushTarget.Fid:
                    if (!Regex.IsMatch(audience ?? "", @"\A[A-Za-z0-9_:-]{16,4096}\z") ||
                        (target is PushTarget.Fid && !Regex.IsMatch(audience, @"\A[A-Za-z0-9_-]{22}\z")))
                        throw new ArgumentException("Enter a valid test device identifier.");
                    var key = target is PushTarget.Fid ? "fid" : "token";
                    return (key, audience, key + " [redacted]", false);
                default: throw new ArgumentException("Select one destination.");
            }

            static (string, string, string, bool) Topic(string topic) { return ("topic", topic, topic, false); }
        }

        private static bool ValidateCondition(string prefix, string expression, bool qa) {
            if (string.IsNullOrWhiteSpace(expression) || expression.Length > 900) throw new ArgumentException("Enter a topic condition.");
            var tokens = new Regex(@"\G\s*(?:'(?<topic>[a-z0-9._-]+)'\s+in\s+topics|(?<op>\&\&|\|\|)|(?<open>\()|(?<close>\)))");
            var allowed = new Regex(@"\A" + Regex.Escape(prefix) + @"\.(?:all|" + (qa ? "qa|" : "") + @"lang\.[a-z0-9-]+|version\.[0-9]+_[0-9]+|platform\.(?:android|ios))\z");
            var depth = 0;
            var cursor = 0;
            var operand = true;
            var audiences = new HashSet<string>();
            foreach (Match token in tokens.Matches(expression)) {
                cursor += token.Length;
                var topic = token.Groups["topic"];
                if (operand && token.Groups["open"].Success) { depth++; continue; }
                if (operand && topic.Success && allowed.IsMatch(topic.Value)) { audiences.Add(topic.Value); operand = false; continue; }
                if (!operand && token.Groups["op"].Success) { operand = true; continue; }
                if (!operand && depth > 0 && token.Groups["close"].Success) { depth--; continue; }
                throw new ArgumentException("Use only topics belonging to the selected type.");
            }
            if (expression.Skip(cursor).Any(c => !char.IsWhiteSpace(c)) || depth is not 0 || operand || audiences.Count is < 1 or > 5)
                throw new ArgumentException("Use a condition with 1–5 topics, parentheses and && / ||.");
            return audiences.Contains(prefix + ".all");
        }
    }

    internal readonly struct PushPreview {
        internal readonly string target, json;
        internal readonly int bytes;
        internal readonly bool explicitConsent, confirm;

        internal PushPreview(string target, string json, int bytes, bool explicitConsent, bool confirm) {
            this.target = target;
            this.json = json;
            this.bytes = bytes;
            this.explicitConsent = explicitConsent;
            this.confirm = confirm;
        }
    }
}