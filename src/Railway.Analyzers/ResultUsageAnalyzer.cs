using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Railway.Analyzers;

/// <summary>
/// RW0001: un Result restituito e ignorato, quindi un errore perso.
/// RW0002: Value letto senza nessun controllo, quindi una possibile eccezione.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ResultUsageAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor IgnoredResult = new(
        "RW0001",
        "Result ignorato",
        "Il valore {0} restituito viene ignorato e un eventuale errore va perso: gestiscilo, oppure scartalo in modo esplicito con '_ ='",
        "Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor UncheckedValue = new(
        "RW0002",
        "Value letto senza controllo",
        "Value di {0} letto senza controllo lancia un'eccezione se il valore manca: controlla prima l'esito, oppure usa Match",
        "Usage",
        DiagnosticSeverity.Info,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [IgnoredResult, UncheckedValue];

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var results = FindTypes(start.Compilation, "Railway.Core.Result`1", "Railway.Validation.ValidationResult`1");
            var withValue = results.Union(FindTypes(start.Compilation, "Railway.Core.Maybe`1"));
            if (withValue.IsEmpty)
                return;

            var wrappers = FindTypes(
                start.Compilation, "System.Nullable`1", "System.Threading.Tasks.Task`1", "System.Threading.Tasks.ValueTask`1");

            start.RegisterOperationAction(
                operation => ReportIgnoredResult(operation, results, wrappers), OperationKind.ExpressionStatement);
            start.RegisterOperationBlockAction(block => ReportUncheckedValues(block, withValue));
        });
    }

    private static ImmutableHashSet<ISymbol> FindTypes(Compilation compilation, params string[] metadataNames) =>
        metadataNames
            .Select(compilation.GetTypeByMetadataName)
            .OfType<ISymbol>()
            .ToImmutableHashSet(SymbolEqualityComparer.Default);

    private static void ReportIgnoredResult(
        OperationAnalysisContext context, ImmutableHashSet<ISymbol> results, ImmutableHashSet<ISymbol> wrappers)
    {
        // Le altre espressioni usabili come istruzione sono assegnazioni: lì il Result non è perso.
        var expression = ((IExpressionStatementOperation)context.Operation).Operation;
        if (expression is not (IInvocationOperation or IAwaitOperation or IConditionalAccessOperation))
            return;

        var type = expression.Type;
        while (type is INamedTypeSymbol wrapper && wrappers.Contains(wrapper.OriginalDefinition))
            type = wrapper.TypeArguments[0];

        if (type is not null && results.Contains(type.OriginalDefinition) && !IsHandled(SourceOf(expression)))
            context.ReportDiagnostic(Diagnostic.Create(IgnoredResult, expression.Syntax.GetLocation(), NameOf(type)));
    }

    private static bool IsHandled(IOperation? lastCall) =>
        lastCall is IInvocationOperation call && call.TargetMethod.Name switch
        {
            "TapError" or "TapErrorAsync" => true,
            "Tap" or "TapAsync" => SourceOf(ReceiverOf(call)) is var receiver
                && (ReferencedSymbol(receiver) is not null || IsHandled(receiver)),
            _ => false,
        };

    // Tap è un extension method: il ricevente è il primo parametro, non Instance.
    private static IOperation? ReceiverOf(IInvocationOperation call) =>
        call.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == 0)?.Value;

    // shortcut: niente analisi di flusso, un controllo in qualunque punto del membro basta; usare ControlFlowGraph se sfuggono troppi errori reali.
    private static void ReportUncheckedValues(OperationBlockAnalysisContext context, ImmutableHashSet<ISymbol> types)
    {
        var reads = context.OperationBlocks
            .SelectMany(block => block.DescendantsAndSelf())
            .OfType<IPropertyReferenceOperation>()
            .Where(read => types.Contains(read.Property.ContainingType.OriginalDefinition) && read.Parent is not INameOfOperation)
            .ToArray();

        var checkedSymbols = reads
            .Where(read => read.Property.Name is "IsSuccess" or "IsFailure" or "HasValue" or "HasNoValue")
            .Select(CheckedSymbol)
            .ToImmutableHashSet(SymbolEqualityComparer.Default);

        foreach (var read in reads.Where(read => read.Property.Name == "Value"))
            if (IsUnchecked(read, checkedSymbols))
                context.ReportDiagnostic(Diagnostic.Create(
                    UncheckedValue, read.Syntax.GetLocation(), NameOf(read.Property.ContainingType)));
    }

    private static bool IsUnchecked(IPropertyReferenceOperation read, ImmutableHashSet<ISymbol?> checkedSymbols)
    {
        if (checkedSymbols.Contains(read.Instance?.Type))
            return false;

        var source = SourceOf(read.Instance);
        if (source is IInvocationOperation)
            return true;

        // Di un indicizzatore non si sa quale elemento è stato controllato.
        return ReferencedSymbol(source) is { } symbol and not IPropertySymbol { IsIndexer: true }
            && !checkedSymbols.Contains(symbol);
    }

    // Un pattern o una lambda, come Where(r => r.IsSuccess), non dice quale valore controlla: vale per tutti quelli del tipo.
    private static ISymbol? CheckedSymbol(IPropertyReferenceOperation check) => check.Instance switch
    {
        IInstanceReferenceOperation pattern => pattern.Type,
        IParameterReferenceOperation { Parameter.ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.AnonymousFunction } } lambda =>
            lambda.Type,
        var instance => ReferencedSymbol(SourceOf(instance)),
    };

    /// <summary>La chiamata o il riferimento da cui arriva il valore, attraverso await, ConfigureAwait e <c>?.</c>.</summary>
    private static IOperation? SourceOf(IOperation? operation) => operation switch
    {
        IAwaitOperation awaited => SourceOf(awaited.Operation),
        IConditionalAccessOperation access => SourceOf(access.WhenNotNull),
        IInvocationOperation { TargetMethod.Name: "ConfigureAwait", Instance: { } task } => SourceOf(task),
        _ => operation,
    };

    private static ISymbol? ReferencedSymbol(IOperation? operation) => operation switch
    {
        ILocalReferenceOperation reference => reference.Local,
        IParameterReferenceOperation reference => reference.Parameter,
        IFieldReferenceOperation reference => reference.Field,
        IPropertyReferenceOperation reference => reference.Property,
        _ => null,
    };

    private static string NameOf(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
}
