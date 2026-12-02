using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Tools.Analyzers
{
    /// <summary>
    /// Interdits de déterminisme que BannedApiAnalyzers 3.3.4 ne détecte pas (T-S0-06) :
    /// GSR0001 tout type à virgule flottante (déclaration, littéral, résultat d'appel, conversion) ;
    /// GSR0002 toute référence aux espaces de noms UnityEngine et UnityEditor.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class DeterminismAnalyzer : DiagnosticAnalyzer
    {
        public static readonly DiagnosticDescriptor FloatingPoint = new DiagnosticDescriptor(
            "GSR0001",
            "Virgule flottante interdite dans la simulation",
            "Type à virgule flottante « {0} » interdit dans la simulation : utiliser Fix (Q32.32) ou des entiers",
            "Determinisme",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor UnityApi = new DiagnosticDescriptor(
            "GSR0002",
            "API Unity interdite dans la simulation",
            "« {0} » appartient à {1} : la simulation ne dépend jamais d'Unity",
            "Determinisme",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(FloatingPoint, UnityApi);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzePredefinedType, SyntaxKind.PredefinedType);
            context.RegisterSyntaxNodeAction(AnalyzeIdentifier, SyntaxKind.IdentifierName);
            // Flottants sans mot-clé dans le source : `var x = 1.5f`, `Math.Sqrt(a)`, `MathF.PI`, `(double)a`.
            context.RegisterOperationAction(
                AnalyzeOperation,
                OperationKind.Literal,
                OperationKind.Invocation,
                OperationKind.FieldReference,
                OperationKind.PropertyReference,
                OperationKind.Conversion);
        }

        private static void AnalyzePredefinedType(SyntaxNodeAnalysisContext context)
        {
            var node = (PredefinedTypeSyntax)context.Node;
            if (node.Keyword.IsKind(SyntaxKind.FloatKeyword) || node.Keyword.IsKind(SyntaxKind.DoubleKeyword))
            {
                context.ReportDiagnostic(Diagnostic.Create(FloatingPoint, node.GetLocation(), node.Keyword.Text));
            }
        }

        private static void AnalyzeIdentifier(SyntaxNodeAnalysisContext context)
        {
            ISymbol? symbol = context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol;
            if (symbol == null)
            {
                return;
            }

            if (symbol is ITypeSymbol type && IsFloatingPoint(type))
            {
                context.ReportDiagnostic(Diagnostic.Create(FloatingPoint, context.Node.GetLocation(), type.Name));
                return;
            }

            string? root = UnityRoot(symbol as INamespaceSymbol ?? symbol.ContainingNamespace);
            if (root != null)
            {
                context.ReportDiagnostic(Diagnostic.Create(UnityApi, context.Node.GetLocation(), symbol.Name, root));
            }
        }

        private static void AnalyzeOperation(OperationAnalysisContext context)
        {
            IOperation operation = context.Operation;
            if (operation.IsImplicit && operation.Kind != OperationKind.Conversion)
            {
                return;
            }

            if (operation.Type != null && IsFloatingPoint(operation.Type))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(FloatingPoint, operation.Syntax.GetLocation(), operation.Type.Name));
            }
        }

        private static bool IsFloatingPoint(ITypeSymbol type)
        {
            return type.SpecialType == SpecialType.System_Single || type.SpecialType == SpecialType.System_Double;
        }

        /// <summary>Renvoie « UnityEngine » ou « UnityEditor » si l'espace de noms en descend, sinon null.</summary>
        private static string? UnityRoot(INamespaceSymbol? ns)
        {
            while (ns != null && !ns.IsGlobalNamespace)
            {
                if (ns.ContainingNamespace != null && ns.ContainingNamespace.IsGlobalNamespace &&
                    (ns.Name == "UnityEngine" || ns.Name == "UnityEditor"))
                {
                    return ns.Name;
                }

                ns = ns.ContainingNamespace;
            }

            return null;
        }
    }
}
