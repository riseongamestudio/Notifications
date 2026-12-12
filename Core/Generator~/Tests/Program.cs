using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using RiseOn.Notifications.Generator;
internal static class Program {
    private static int checks;
    private static MetadataReference[] framework;
    private const string Stub = "namespace RiseOn.Notifications { public readonly struct NotificationType { public NotificationType(string s) {} } public static class NotificationSdk {} }";
    private static async Task<int> Main() {
        try {
            framework = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(x => MetadataReference.CreateFromFile(x)).ToArray();
            var pack = Reference("RiseOn.Notifications", Stub);
            var native = Reference("Unity.Notifications.Android", "namespace Unity.Notifications.Android { public static class AndroidNotificationCenter { public static int Status => 0; public static int Id; public static void CancelAllNotifications() {} public static event System.Action Received; } public class AndroidNotification { public AndroidNotification() {} } } namespace Unity.Notifications { public static class NotificationCenter { public static void OpenSettings() {} } } namespace Unity.Notifications.iOS { public static class iOSNotificationCenter { public static void RemoveAllDeliveredNotifications() {} } }");
            var head = "V|1\nH|" + new string('a', 64) + "\nA|Game\nN|GameApi\n";
            string a = "T|00000000000000000000000000000002|Energy\n", b = "T|00000000000000000000000000000001|Generic\n";
            var good = Generate(head + a + b, pack); Check(!good.Diagnostics.Any(x => x.Severity is DiagnosticSeverity.Error), "valid input");
            Check(!CSharpSyntaxTree.ParseText(good.Source).GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.FieldDeclarationSyntax>().Any(), "no generated fields without Odin");
            var gated = CSharpCompilation.Create("WithoutOdin", new[] { CSharpSyntaxTree.ParseText(good.Source) }, framework, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            Check(!gated.GetDiagnostics().Any(x => x.Severity is DiagnosticSeverity.Error), "generated output compiles without Odin or Notifications assembly");
            var enabled = CSharpCompilation.Create("WithOdin", new[] { CSharpSyntaxTree.ParseText(good.Source, new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: new[] { "ODIN_INSPECTOR" })) }, framework.Concat(new[] { pack }), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            Check(!enabled.GetDiagnostics().Any(x => x.Severity is DiagnosticSeverity.Error), "generated output compiles with Odin and Notifications assembly");
            Check(good.Source.Contains("NotificationType Energy") && good.Source.Contains("NotificationType Generic"), "typed fields");
            Check(good.Source.IndexOf("Generic", StringComparison.Ordinal) < good.Source.IndexOf("Energy", StringComparison.Ordinal), "GUID sort");
            Check(Generate(head + b + a, pack).Source == good.Source, "reorder deterministic");
            Check(Generate(head + a + b, pack).Source == good.Source, "repeat deterministic");
            foreach (var input in new[] { head + a + a, head + a + "T|00000000000000000000000000000003|Energy", head + "T|bad|Key", head + "T|00000000000000000000000000000001|class", head + "T|00000000000000000000000000000001|Notifications", head + "T|00000000000000000000000000000001|CatalogHash", head.Replace("N|GameApi", "N|invalid namespace") }) Check(Generate(input, pack).Diagnostics.Any(x => x.Id is "NTF001"), "invalid input rejected");
            var materialized = head + "O|Assets/Notifications.g.cs\n" + a + b;
            Check(!Generate(materialized, pack, good.Source).Diagnostics.Any(x => x.Severity is DiagnosticSeverity.Error), "materialized output validates");
            Check(Generate(materialized, pack, good.Source + " // changed").Diagnostics.Any(x => x.Id is "NTF001"), "modified output diagnosed");
            Check(Generate(materialized, pack).Diagnostics.Any(x => x.Id is "NTF001"), "missing output diagnosed");
            var noOutput = Generate(head.Replace("A|Game", "A|Other"), pack); Check(noOutput.Source.Length is 0, "only selected assembly");
            foreach (var code in new[] {
                "Unity.Notifications.Android.AndroidNotificationCenter.CancelAllNotifications();",
                "Unity.Notifications.iOS.iOSNotificationCenter.RemoveAllDeliveredNotifications();",
                "Unity.Notifications.NotificationCenter.OpenSettings();",
                "var value = new Unity.Notifications.Android.AndroidNotification();",
                "var value = Unity.Notifications.Android.AndroidNotificationCenter.Status;",
                "Unity.Notifications.Android.AndroidNotificationCenter.Id = 3;",
                "Unity.Notifications.Android.AndroidNotificationCenter.Received += () => {};"
            }) Check((await Analyze("Game", "class C { void M() { " + code + " } }", pack, native)).Any(x => x.Id is "NTF100"), "direct API diagnosed: " + code);
            Check((await Analyze("Game", "using static Unity.Notifications.Android.AndroidNotificationCenter; class C {void M(){CancelAllNotifications();}}", pack, native)).Length is 1, "using static");
            Check((await Analyze("Game", "using A = Unity.Notifications.Android.AndroidNotificationCenter; class C {void M(){A.CancelAllNotifications();}}", pack, native)).Length is 1, "type alias");
            Check((await Analyze("Game", "#pragma warning disable NTF100\nclass C {void M(){Unity.Notifications.NotificationCenter.OpenSettings();}}", pack, native)).Length is 0, "local pragma suppression");
            Check((await Analyze("Game", "class C {void M(){Unity.Notifications.NotificationCenter.OpenSettings();}}", native)).Length is 0, "no pack reference exemption");
            foreach (var name in new[] { "RiseOn.Notifications", "RiseOn.Notifications.Android", "RiseOn.Notifications.IOS", "RiseOn.Notifications.Editor", "RiseOn.Notifications.Debug" }) Check((await Analyze(name, "class C {void M(){Unity.Notifications.NotificationCenter.OpenSettings();}}", pack, native)).Length is 0, "owner adapter exemption");
            Check((await Analyze("Game", "class AndroidNotificationCenter {public static void CancelAllNotifications(){}} class C {void M(){AndroidNotificationCenter.CancelAllNotifications();}}", pack, native)).Length is 0, "unrelated matching name");
            Console.WriteLine("Generator/analyzer checks passed: " + checks);
            return 0;
        } catch (Exception exception) {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }
    private static (string Source, ImmutableArray<Diagnostic> Diagnostics) Generate(string input, MetadataReference pack, string output = null) {
        var compilation = CSharpCompilation.Create("Game", new[] { CSharpSyntaxTree.ParseText("class C {}", new CSharpParseOptions(LanguageVersion.CSharp9)) }.Concat(output == null ? Array.Empty<SyntaxTree>() : new[] { CSharpSyntaxTree.ParseText(output, new CSharpParseOptions(LanguageVersion.CSharp9), "Assets/Notifications.g.cs") }), framework.Concat(new[] { pack }), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new NotificationGenerator() }, new[] { new FileInput(input) }, new CSharpParseOptions(LanguageVersion.CSharp9));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var updated, out var diagnostics);
        var result = driver.GetRunResult(); return (string.Join("\n", result.GeneratedTrees.Select(x => x.ToString())), diagnostics.AddRange(updated.GetDiagnostics().Where(x => x.Severity is DiagnosticSeverity.Error)));
    }
    private static async Task<ImmutableArray<Diagnostic>> Analyze(string name, string code, params MetadataReference[] references) {
        var compilation = CSharpCompilation.Create(name, new[] { CSharpSyntaxTree.ParseText(code) }, framework.Concat(references), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return await compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new NotificationAnalyzer())).GetAnalyzerDiagnosticsAsync();
    }
    private static MetadataReference Reference(string name, string source) { var compilation = CSharpCompilation.Create(name, new[] { CSharpSyntaxTree.ParseText(source) }, framework, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)); using var stream = new MemoryStream(); var result = compilation.Emit(stream); if (!result.Success) throw new Exception(string.Join("\n", result.Diagnostics)); return MetadataReference.CreateFromImage(stream.ToArray()); }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    private sealed class FileInput : AdditionalText { private readonly string text; internal FileInput(string text) { this.text = text; } public override string Path => "Notifications.RiseOnNotificationsGenerator.additionalfile"; public override SourceText GetText(System.Threading.CancellationToken token = default) { return SourceText.From(text); } }
}