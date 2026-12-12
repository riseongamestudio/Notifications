using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Build;

namespace RiseOn.Notifications.Cloud.Editor {
    internal static class PushAndroidExport {
        private const string Generated = "RiseOn Notifications Cloud";
        private static readonly XNamespace android = "http://schemas.android.com/apk/res/android";
        private static readonly XName nameAttribute = android + "name";

        internal static void WriteGradleProject(string unityLibrary) {
            var source = Path.Combine(unityLibrary, "src", "main");
            var manifestPath = Path.Combine(source, "AndroidManifest.xml");
            var manifest = XDocument.Load(manifestPath);
            var metadata = XElement.Load(PushBuildSetup.AndroidManifest);
            Merge(manifest, metadata);
            manifest.Save(manifestPath);

            var colors = Path.Combine(source, "res", "values", "riseon_notifications_cloud_colors.xml");
            if (File.Exists(PushBuildSetup.AndroidColors)) {
                Directory.CreateDirectory(Path.GetDirectoryName(colors));
                File.Copy(PushBuildSetup.AndroidColors, colors, true);
            } else if (File.Exists(colors)) File.Delete(colors);
        }

        internal static void Merge(XDocument destination, XElement source) {
            var manifest = destination.Root;
            var app = manifest?.Element("application") ??
                throw new BuildFailedException("Notifications Cloud could not locate the unityLibrary application manifest.");
            foreach (var marker in app.Nodes().OfType<XComment>().Where(node => node.Value is Generated).ToArray()) {
                if (marker.NextNode is XElement metadata && metadata.Name is { LocalName: "meta-data", NamespaceName: "" }) metadata.Remove();
                marker.Remove();
            }

            foreach (var metadata in source.Element("application").Elements("meta-data")) {
                var name = (string)metadata.Attribute(nameAttribute);
                var matches = app.Elements("meta-data").Where(node => (string)node.Attribute(nameAttribute) == name).ToArray();
                if (matches.Length is 0) {
                    app.Add(new XComment(Generated), new XElement(metadata));
                    continue;
                }
                if (matches.Length > 1 || !HasSameAttributes(matches[0], metadata))
                    throw new BuildFailedException("Conflicting Android notification metadata: " + name + ".");
            }

            var permission = source.Element("uses-permission");
            if (!manifest.Elements("uses-permission").Any(node => (string)node.Attribute(nameAttribute) == (string)permission.Attribute(nameAttribute)))
                app.AddBeforeSelf(new XElement(permission));
        }

        private static bool HasSameAttributes(XElement existing, XElement expected) { return existing.Attributes().Count() == expected.Attributes().Count() &&
            expected.Attributes().All(attribute => (string)existing.Attribute(attribute.Name) == attribute.Value); }
    }

#if UNITY_ANDROID
    internal sealed class PushGradlePostprocess : UnityEditor.Android.IPostGenerateGradleAndroidProject {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path) => PushAndroidExport.WriteGradleProject(path);
    }
#endif
}