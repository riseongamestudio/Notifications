using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using RiseOn.Notifications.Generation;
namespace RiseOn.Notifications.Generator {
    [Generator]
    public sealed class NotificationGenerator : ISourceGenerator {
        private static readonly DiagnosticDescriptor invalid = new("NTF001", "Invalid Notifications catalog", "{0}", "Notifications", DiagnosticSeverity.Error, true);
        public void Initialize(GeneratorInitializationContext context) { }
        public void Execute(GeneratorExecutionContext context) {
            if (context.Compilation.GetTypeByMetadataName("RiseOn.Notifications.NotificationType") == null) return;
            var inputs = context.AdditionalFiles.Where(x => Path.GetFileName(x.Path) is "Notifications.RiseOnNotificationsGenerator.additionalfile").ToArray();
            if (inputs.Length is 0) return;
            if (inputs.Length is not 1) { Error(context, "Use one Notifications generated input."); return; }
            var rows = inputs[0].GetText(context.CancellationToken)?.ToString().Replace("\r", "").Split('\n').Where(x => x.Length > 0).Select(x => x.Split('|')).ToArray();
            if (rows == null || !rows.Any(x => x.Length is 2 && x[0] is "V" && x[1] is "1")) { Error(context, "Unsupported Notifications input."); return; }
            var assembly = Value(rows, "A"); if (context.Compilation.AssemblyName != assembly) return;
            var ns = Value(rows, "N"); var hash = Value(rows, "H");
            if (string.IsNullOrEmpty(ns) || ns.Split('.').Any(x => !Identifier(x)) || hash == null || hash.Length is not 64) { Error(context, "Invalid generated namespace/hash."); return; }

            var types = rows.Where(x => x[0] is "T").OrderBy(x => x.Length > 1 ? x[1] : "", StringComparer.Ordinal).ToArray();
            var ids = new HashSet<string>(); var keys = new HashSet<string>();
            foreach (var row in types) {
                if (row.Length is not 3 || !Guid.TryParseExact(row[1], "N", out _) || !Identifier(row[2]) || row[2] is "Notifications" or "CatalogHash" || !ids.Add(row[1]) || !keys.Add(row[2])) { Error(context, "Invalid/duplicate notification identity or key."); return; }
            }
            var source = NotificationCode.Build(ns, hash, types.Select(x => (x[1], x[2])));
            var output = Value(rows, "O");
            if (output != null) {
                var tree = context.Compilation.SyntaxTrees.SingleOrDefault(x => x.FilePath.Replace('\\', '/').EndsWith(output, StringComparison.Ordinal));
                if (tree == null || tree.GetText(context.CancellationToken).ToString().Replace("\r\n", "\n").TrimStart('\uFEFF') != source) Error(context, "Notifications generated C# is missing or modified. Apply in Project Settings > RiseOn > Notifications.");
                return;
            }
            if (context.Compilation.GetTypeByMetadataName(ns + ".Notifications") != null) { Error(context, "Notifications output type already exists: " + ns); return; }
            context.AddSource("Notifications.g.cs", SourceText.From(source, Encoding.UTF8));
            static string Value(string[][] rows, string key) { var row = rows.SingleOrDefault(x => x[0] == key); return row?.Length is 2 ? row[1] : null; }
            static void Error(GeneratorExecutionContext context, string message) { context.ReportDiagnostic(Diagnostic.Create(invalid, Location.None, message)); }
        }
        private static bool Identifier(string value) { return SyntaxFacts.IsValidIdentifier(value) && SyntaxFacts.GetKeywordKind(value) is SyntaxKind.None; }
    }
}