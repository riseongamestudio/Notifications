using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
namespace RiseOn.Notifications.Generator {
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class NotificationAnalyzer : DiagnosticAnalyzer {
        private static readonly DiagnosticDescriptor direct = new("NTF100", "Use the Notifications owner", "Use RiseOn.Notifications.NotificationSdk instead of {0}; direct calls bypass reminder persistence and ownership. Suppress locally with #pragma warning disable NTF100 for intentional integration.", "Notifications", DiagnosticSeverity.Warning, true);
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(direct);
        public override void Initialize(AnalysisContext context) {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None); context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start => {
                var name = start.Compilation.AssemblyName;
                if (name is "RiseOn.Notifications" or "RiseOn.Notifications.Android" or "RiseOn.Notifications.IOS" or "RiseOn.Notifications.Editor" or "RiseOn.Notifications.Debug" or "RiseOn.Notifications.Tests" or "RiseOn.Notifications.PlayTests") return;
                if (!start.Compilation.SourceModule.ReferencedAssemblySymbols.Any(x => x.Name is "RiseOn.Notifications")) return;
                start.RegisterOperationAction(operation => {
                    var member = operation.Operation switch {
                        IInvocationOperation call => (ISymbol)call.TargetMethod,
                        IObjectCreationOperation creation => creation.Constructor,
                        IMemberReferenceOperation reference => reference.Member,
                        _ => null
                    };
                    var ns = member?.ContainingNamespace?.ToDisplayString();
                    if (ns is "Unity.Notifications" || ns?.StartsWith("Unity.Notifications.", System.StringComparison.Ordinal) is true) operation.ReportDiagnostic(Diagnostic.Create(direct, operation.Operation.Syntax.GetLocation(), member.ToDisplayString()));
                }, OperationKind.Invocation, OperationKind.ObjectCreation, OperationKind.PropertyReference, OperationKind.FieldReference, OperationKind.EventReference);
            });
        }
    }
}