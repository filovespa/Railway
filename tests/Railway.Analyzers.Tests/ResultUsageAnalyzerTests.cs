using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.Analyzers.Tests;

public class ResultUsageAnalyzerTests
{
    private static readonly MetadataReference[] References =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path))
            .ToArray();

    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;
        using Railway.Core;
        using Railway.Validation;

        """;

    private const string Api = """

        class Service
        {
            public Result<int> Current => 1;
            public Result<int> Save(int x) => x;
            public Task<Result<int>> SaveAsync(int x) => Task.FromResult(Save(x));
        }

        static class Api
        {
            public static Result<int> Save(int x) => x;
            public static Result<int>? SaveNullable(int x) => x;
            public static ValidationResult<int> Validate(int x) => Check.For(x).Build();
            public static Maybe<int> Find(int x) => Maybe<int>.Some(x);
            public static Task<Result<int>> SaveAsync(int x) => Task.FromResult(Save(x));
            public static Task<ValidationResult<int>> ValidateAsync(int x) => Task.FromResult(Validate(x));
            public static Task<Maybe<int>> FindAsync(int x) => Task.FromResult(Find(x));
            public static ValueTask<Result<int>> SaveValueTask(int x) => new(Save(x));
            public static Task<int> CountAsync() => Task.FromResult(1);
            public static T Run<T>(Func<T> func) => func();
            public static void Run(Action action) => action();
            public static void Use(object? value) { }
            public static void Log(object? value) { }
        }
        """;

    // ---- RW0001 ----

        [TestMethod]
        [DataRow("Save(1);", "Save(1)")]
    [DataRow("Validate(1);", "Validate(1)")]
    [DataRow("SaveNullable(1);", "SaveNullable(1)")]
    [DataRow("SaveAsync(1);", "SaveAsync(1)")]
    [DataRow("await SaveAsync(1);", "await SaveAsync(1)")]
    [DataRow("await ValidateAsync(1);", "await ValidateAsync(1)")]
    [DataRow("SaveValueTask(1);", "SaveValueTask(1)")]
    [DataRow("await SaveValueTask(1);", "await SaveValueTask(1)")]
    [DataRow("await SaveAsync(1).ConfigureAwait(false);", "await SaveAsync(1).ConfigureAwait(false)")]
    [DataRow("service?.Save(1);", "service?.Save(1)")]
    [DataRow("if (flag) Save(1);", "Save(1)")]
    [DataRow("for (Save(1); flag;) { }", "Save(1)")]
    [DataRow("Func<Result<int>> save = () => 1; save();", "save()")]
    [DataRow("Run(() => Save(1));", "Run(() => Save(1))")]
    public async Task IgnoredResult_IsReported(string statement, string expected) =>
        Assert.AreEqual([$"RW0001 {expected}"], await AnalyzeStatement(statement));

        [TestMethod]
        [DataRow("Action a = () => Save(1);", "Save(1)")]
    [DataRow("Action<int> a = x => { Save(x); };", "Save(x)")]
    [DataRow("Action a = async () => await SaveAsync(1);", "await SaveAsync(1)")]
    [DataRow("Func<Task> f = async () => await SaveAsync(1);", "await SaveAsync(1)")]
    [DataRow("new List<int>().ForEach(x => Save(x));", "Save(x)")]
    [DataRow("void Local() => Save(1);", "Save(1)")]
    [DataRow("async Task Local() => await SaveAsync(1);", "await SaveAsync(1)")]
    public async Task IgnoredResult_InVoidLambdaOrLocalFunction_IsReported(string statement, string expected) =>
        Assert.AreEqual([$"RW0001 {expected}"], await AnalyzeStatement(statement));

        [TestMethod]
        [DataRow("Save(1).Map(x => x + 1);", "Save(1).Map(x => x + 1)")]
    [DataRow("Save(1).TapError(Log).Map(x => x + 1);", "Save(1).TapError(Log).Map(x => x + 1)")]
    [DataRow("Save(1).Tap(x => Log(x));", "Save(1).Tap(x => Log(x))")]
    [DataRow("await SaveAsync(1).TapAsync(x => Log(x));", "await SaveAsync(1).TapAsync(x => Log(x))")]
    [DataRow("parameter.Map(x => x + 1);", "parameter.Map(x => x + 1)")]
    public async Task IgnoredChain_IsReported(string statement, string expected) =>
        Assert.AreEqual([$"RW0001 {expected}"], await AnalyzeStatement(statement));

        [TestMethod]
        [DataRow("_ = Save(1);")]
    [DataRow("_ = SaveAsync(1);")]
    [DataRow("_ = await SaveAsync(1);")]
    [DataRow("Action a = () => _ = Save(1);")]
    [DataRow("Result<int> saved; saved = Save(1);")]
    [DataRow("Func<Result<int>> f = () => Save(1);")]
    [DataRow("Func<Task<Result<int>>> f = () => SaveAsync(1);")]
    [DataRow("Result<int> Local() => Save(1);")]
    [DataRow("Find(1);")]
    [DataRow("await CountAsync();")]
    [DataRow("Save(1).Match(x => x, e => 0);")]
    [DataRow("Log(Save(1));")]
    public async Task UsedOrDiscardedResult_IsNotReported(string statement) =>
        Assert.AreEqual(0, (await AnalyzeStatement(statement)).Length);

        [TestMethod]
        [DataRow("Save(1).TapError(Log);")]
    [DataRow("Save(1).Tap(x => Log(x)).TapError(Log);")]
    [DataRow("await SaveAsync(1).TapErrorAsync(Log);")]
    [DataRow("await SaveAsync(1).TapErrorAsync(Log).ConfigureAwait(false);")]
    [DataRow("SaveAsync(1).TapErrorAsync(Log);")]
    [DataRow("service?.Save(1).TapError(Log);")]
    [DataRow("Action a = () => Save(1).TapError(Log);")]
    public async Task ChainEndingWithTapError_IsNotReported(string statement) =>
        Assert.AreEqual(0, (await AnalyzeStatement(statement)).Length);

        [TestMethod]
        [DataRow("var local = Save(1); local.Tap(x => Log(x));")]
    [DataRow("parameter.Tap(x => Log(x));")]
    [DataRow("_field.Tap(x => Log(x));")]
    [DataRow("service.Current.Tap(x => Log(x));")]
    [DataRow("await parameter.TapAsync(x => Task.CompletedTask);")]
    [DataRow("var task = SaveAsync(1); await task.TapAsync(x => Log(x));")]
    [DataRow("ResultExtensions.Tap(action: x => Log(x), result: parameter);")]
    [DataRow("var task = SaveAsync(1); (await task).Tap(x => Log(x));")]
    [DataRow("parameter.Tap(x => Log(x)).Tap(x => Log(x));")]
    [DataRow("Save(1).TapError(Log).Tap(x => Log(x));")]
    [DataRow("await SaveAsync(1).TapErrorAsync(Log).TapAsync(x => Log(x));")]
    public async Task TapOnStoredOrHandledResult_IsNotReported(string statement) =>
        Assert.AreEqual(0, (await AnalyzeStatement(statement)).Length);

    [TestMethod]
    public async Task IgnoredResult_InExpressionBodiedMembers_IsReported()
    {
        const string code = """
            class C
            {
                C() => Api.Save(1);
                void M() => Api.Save(2);
                int P { set => Api.Save(value); }
            }
            """;

        Assert.AreEqual(
            ["RW0001 Api.Save(1)", "RW0001 Api.Save(2)", "RW0001 Api.Save(value)"], await Analyze(Usings + code + Api));
    }

    // ---- RW0002 ----

        [TestMethod]
        [DataRow("Use(Save(1).Value);", "Save(1).Value")]
    [DataRow("Use(Validate(1).Value);", "Validate(1).Value")]
    [DataRow("Use(Find(1).Value);", "Find(1).Value")]
    [DataRow("Use((await SaveAsync(1)).Value);", "(await SaveAsync(1)).Value")]
    [DataRow("Use((await FindAsync(1).ConfigureAwait(false)).Value);", "(await FindAsync(1).ConfigureAwait(false)).Value")]
    [DataRow("if (Save(1).IsSuccess) Use(Save(1).Value);", "Save(1).Value")]
    [DataRow("var local = Save(1); Use(local.Value);", "local.Value")]
    [DataRow("var local = Find(1); Use(local.Value);", "local.Value")]
    [DataRow("Use(parameter.Value);", "parameter.Value")]
    [DataRow("Use(_field.Value);", "_field.Value")]
    [DataRow("Use(service.Current.Value);", "service.Current.Value")]
    [DataRow("var other = Save(1); if (other.IsSuccess) Use(parameter.Value);", "parameter.Value")]
    [DataRow("Func<int> f = () => parameter.Value;", "parameter.Value")]
    [DataRow("Use(new[] { parameter }.Select(r => r.Value));", "r.Value")]
    public async Task UncheckedValue_IsReported(string statement, string expected) =>
        Assert.AreEqual([$"RW0002 {expected}"], await AnalyzeStatement(statement));

        [TestMethod]
        [DataRow("var local = Save(1); if (local.IsSuccess) Use(local.Value);")]
    [DataRow("var local = Validate(1); if (local.IsFailure) return; Use(local.Value);")]
    [DataRow("var local = Find(1); if (local.HasValue) Use(local.Value);")]
    [DataRow("var local = Find(1); Use(local.HasNoValue ? 0 : local.Value);")]
    [DataRow("if (_field.IsSuccess) Use(_field.Value);")]
    [DataRow("if (service.Current.IsSuccess) Use(service.Current.Value);")]
    [DataRow("if (parameter.IsFailure) return; Func<int> f = () => parameter.Value;")]
    [DataRow("Use(new[] { parameter }.First(r => r.IsSuccess).Value);")]
    [DataRow("int Local() => parameter.Value; if (parameter.IsSuccess) Use(Local());")]
    [DataRow("var task = SaveAsync(1); if ((await task).IsSuccess) Use((await task).Value);")]
    [DataRow("if (parameter is { IsSuccess: true }) Use(parameter.Value);")]
    [DataRow("if (parameter is { IsSuccess: true, Value: var value }) Use(value);")]
    [DataRow("Use(Save(1) switch { { IsSuccess: true, Value: var value } => value, _ => 0 });")]
    public async Task CheckedValue_IsNotReported(string statement) =>
        Assert.AreEqual(0, (await AnalyzeStatement(statement)).Length);

        [TestMethod]
        [DataRow("Use(results.Where(r => r.IsSuccess).Select(r => r.Value));")]
    [DataRow("foreach (var r in results.Where(x => x.IsSuccess)) Use(r.Value);")]
    [DataRow("Use(from r in results where r.IsSuccess select r.Value);")]
    [DataRow("Use(from x in new[] { 1 } let r = Save(x) where r.IsSuccess select r.Value);")]
    [DataRow("if (results[0].IsSuccess) Use(results[0].Value);")]
    [DataRow("if (results.All(r => r.IsSuccess)) Use(results[0].Value);")]
    public async Task ValueOfCheckedSequence_IsNotReported(string statement) =>
        Assert.AreEqual(0, (await AnalyzeStatement(statement)).Length);

        [TestMethod]
        [DataRow("Use(nameof(parameter.Value));")]
    [DataRow("int? number = 1; Use(number.Value);")]
    [DataRow("Use(new KeyValuePair<int, int>(1, 1).Value);")]
    [DataRow("Use(Unit.Value);")]
    [DataRow("Use(Save(1).Match(x => x, e => 0));")]
    public async Task OtherValues_AreNotReported(string statement) =>
        Assert.AreEqual(0, (await AnalyzeStatement(statement)).Length);

    [TestMethod]
    public async Task UncheckedValue_InFieldAndPropertyInitializers_IsReported()
    {
        const string code = """
            class C
            {
                int _field = Api.Save(1).Value;
                int P { get; } = Api.Find(2).Value;
                int Q => Api.Validate(3).Value;
            }
            """;

        Assert.AreEqual(
            ["RW0002 Api.Save(1).Value", "RW0002 Api.Find(2).Value", "RW0002 Api.Validate(3).Value"],
            await Analyze(Usings + code + Api));
    }

    // ---- Tutto il resto ----

    [TestMethod]
    public async Task TopLevelStatements_AreAnalyzed()
    {
        const string code = """
            var found = Api.Find(1);
            var saved = Api.Save(1);
            Api.Save(2);
            await Api.SaveAsync(3);
            Api.Use(found.Value);
            Api.Use(saved.IsSuccess ? saved.Value : 0);
            """;

        Assert.AreEqual(
            ["RW0001 Api.Save(2)", "RW0001 await Api.SaveAsync(3)", "RW0002 found.Value"],
            await Analyze(Usings + code + Api, OutputKind.ConsoleApplication));
    }

    [TestMethod]
    public async Task GeneratedCode_IsSkipped() =>
        TestAssert.Empty(await Analyze("// <auto-generated/>\n#nullable enable\n" + Usings + "class C { void M() => Api.Save(Api.Save(1).Value); }" + Api));

    [TestMethod]
    public async Task WithoutRailway_SameNamesAreIgnored()
    {
        const string code = """
            struct Result<T> { public T Value => default!; }

            class C
            {
                Result<int> Save() => default;
                void M() => Save();
                int N() => Save().Value;
            }
            """;

        Assert.AreEqual(0, (await Analyze(code, withRailway: false)).Length);
    }

    [TestMethod]
    public async Task CoreWithoutValidation_IsAnalyzed() =>
        Assert.AreEqual(
            ["RW0001 M(1)"],
            await Analyze("class C { Railway.Core.Result<int> M(int x) => x; void N() => M(1); }", withValidation: false));

    [TestMethod]
    public async Task IncompleteCode_NeverThrows()
    {
        const string code = Usings + """
            class C
            {
                Result<int> Save(int x) => x;
                Task<Result<int>> SaveAsync(int x) => Task.FromResult(Save(x));
                async Task M(Result<int> r, Service s)
                {
                    Action a = () => Save(1); s?.Save(nameof(r.Value)); await SaveAsync(2).TapAsync(x => { }).ConfigureAwait(false);
                    ResultExtensions.Tap(action: x => { }); r.Tap(); Save(1, 2).TapError(); Missing(r.Value).Value.Value;
                    if (r is { IsSuccess: true, Value: var v }) Save(v).Value.ToString();
                    var q = from y in new[] { r } where y.IsSuccess select y.Value;
                }
            }
            """;

        // Il codice mentre viene scritto: troncato dopo ogni token. Un'eccezione dell'analyzer diventa AD0001.
        foreach (var token in CSharpSyntaxTree.ParseText(code).GetRoot().DescendantTokens())
            TestAssert.DoesNotContain(
                await Analyze(code[..token.Span.End], mustCompile: false),
                diagnostic => diagnostic.StartsWith("AD", StringComparison.Ordinal));
    }

    private static Task<string[]> AnalyzeStatement(string statement) =>
        Analyze($$"""
            {{Usings}}
            using static Api;

            class C
            {
                Result<int> _field = 1;

                async Task M(Result<int> parameter, List<Result<int>> results, Service service, bool flag)
                {
                    {{statement}}
                }
            }
            {{Api}}
            """);

    /// <summary>Le diagnostiche come "ID testo segnalato", nell'ordine del sorgente.</summary>
    private static async Task<string[]> Analyze(
        string code, OutputKind kind = OutputKind.DynamicallyLinkedLibrary, bool mustCompile = true,
        bool withRailway = true, bool withValidation = true)
    {
        var references = References
            .Where(reference => withRailway || !Path.GetFileName(reference.Display!).StartsWith("Railway.", StringComparison.Ordinal))
            .Where(reference => withValidation || Path.GetFileName(reference.Display) != "Railway.Validation.dll");

        var compilation = CSharpCompilation.Create(
            "Consumer",
            [CSharpSyntaxTree.ParseText(code)],
            references,
            new CSharpCompilationOptions(kind, nullableContextOptions: NullableContextOptions.Enable));

        if (mustCompile)
            Assert.AreEqual(0, compilation.GetDiagnostics().Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        var diagnostics = await compilation
            .WithAnalyzers([new ResultUsageAnalyzer()])
            .GetAnalyzerDiagnosticsAsync();

        return diagnostics
            .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
            .Select(diagnostic => $"{diagnostic.Id} {code[diagnostic.Location.SourceSpan.Start..diagnostic.Location.SourceSpan.End]}")
            .ToArray();
    }
}
