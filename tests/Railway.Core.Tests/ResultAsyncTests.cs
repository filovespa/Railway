using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.Core.Tests;

/// <summary>Ogni operatore async, da Result e da Task, con funzione sincrona e asincrona.</summary>
public class ResultAsyncTests
{
    private static readonly Error Boom = Error.Failure("Boom", "boom");
    private static readonly Error Other = Error.Conflict("Other", "other");

    private static Result<int> Ok => Result.Success(5);
    private static Result<int> Failed => Result.Failure<int>(Boom);
    private static Task<Result<int>> OkTask => Task.FromResult(Ok);
    private static Task<Result<int>> FailedTask => Task.FromResult(Failed);

    private static async Task<T> Later<T>(T value)
    {
        await Task.Yield();
        return value;
    }

    [TestMethod]
    public void Success_InfersInterfaceType()
    {
        IReadOnlyList<int> items = [1, 2];

        Result<IReadOnlyList<int>> result = Result.Success(items);

        Assert.AreSame(items, result.Value);
    }

    [TestMethod]
    public async Task EnsureAsync_ChecksPredicate()
    {
        Assert.AreEqual(5, (await Ok.EnsureAsync(x => Later(x == 5), Other)).Value);
        Assert.AreEqual(Other, (await Ok.EnsureAsync(x => Later(x != 5), Other)).Error);
        Assert.AreEqual(Other, (await OkTask.EnsureAsync(x => x != 5, Other)).Error);
        Assert.AreEqual(Other, (await OkTask.EnsureAsync(async x => await Later(x != 5), Other)).Error);
        Assert.AreEqual(Boom, (await Failed.EnsureAsync(_ => Later(false), Other)).Error);
        Assert.AreEqual(Boom, (await FailedTask.EnsureAsync(_ => Later(false), Other)).Error);
    }

    [TestMethod]
    public async Task MapAsync_TransformsValue()
    {
        Result<string> fromResult = await Ok.MapAsync(x => Later($"{x}"));
        Result<string> fromTask = await OkTask.MapAsync(x => $"{x}");
        Result<string> fromTaskAsync = await OkTask.MapAsync(async x => await Later($"{x}"));

        Assert.AreEqual(["5", "5", "5"], new[] { fromResult.Value, fromTask.Value, fromTaskAsync.Value });
        Assert.AreEqual(Boom, (await Failed.MapAsync(x => Later($"{x}"))).Error);
        Assert.AreEqual(Boom, (await FailedTask.MapAsync(x => Later($"{x}"))).Error);
    }

    [TestMethod]
    public async Task BindAsync_ChainsNextResult()
    {
        Assert.AreEqual(6, (await Ok.BindAsync(x => Later(Result.Success(x + 1)))).Value);
        Assert.AreEqual(6, (await OkTask.BindAsync(x => Result.Success(x + 1))).Value);
        Assert.AreEqual(6, (await OkTask.BindAsync(async x => await Later(Result.Success(x + 1)))).Value);
        Assert.AreEqual(Boom, (await Failed.BindAsync(x => Later(Result.Success(x)))).Error);
        Assert.AreEqual(Boom, (await FailedTask.BindAsync(x => Result.Success(x))).Error);
    }

    [TestMethod]
    public async Task TapAsync_RunsOnlyOnSuccess()
    {
        var seen = new List<int>();

        await OkTask.TapAsync(x => seen.Add(x));
        await OkTask.TapAsync(async x => { await Task.Yield(); seen.Add(x); });
        await FailedTask.TapAsync(x => seen.Add(x));
        await FailedTask.TapAsync(async x => { await Task.Yield(); seen.Add(x); });

        Assert.AreEqual([5, 5], seen);
    }

    [TestMethod]
    public async Task TapErrorAsync_RunsOnlyOnFailure()
    {
        var seen = new List<Error>();

        await FailedTask.TapErrorAsync(e => seen.Add(e));
        await FailedTask.TapErrorAsync(async e => { await Task.Yield(); seen.Add(e); });
        await OkTask.TapErrorAsync(e => seen.Add(e));
        await OkTask.TapErrorAsync(async e => { await Task.Yield(); seen.Add(e); });

        Assert.AreEqual([Boom, Boom], seen);
    }

    [TestMethod]
    public async Task MapErrorAsync_TransformsOnlyFailures()
    {
        Assert.AreEqual(Other, (await Failed.MapErrorAsync(_ => Later(Other))).Error);
        Assert.AreEqual(Other, (await FailedTask.MapErrorAsync(_ => Other)).Error);
        Assert.AreEqual(Other, (await FailedTask.MapErrorAsync(async _ => await Later(Other))).Error);
        Assert.AreEqual(5, (await Ok.MapErrorAsync(_ => Later(Other))).Value);
        Assert.AreEqual(5, (await OkTask.MapErrorAsync(_ => Other)).Value);
    }

    [TestMethod]
    public async Task MatchAsync_AwaitsChosenBranch()
    {
        string fromResult = await Ok.MatchAsync(x => Later($"{x}"), e => Later(e.Code));
        string fromFailure = await Failed.MatchAsync(x => Later($"{x}"), e => Later(e.Code));
        string fromTask = await OkTask.MatchAsync(async x => await Later($"{x}"), async e => await Later(e.Code));

        Assert.AreEqual(["5", "Boom", "5"], new[] { fromResult, fromFailure, fromTask });
    }

    [TestMethod]
    public async Task Exception_InAsyncStep_ReachesCaller() =>
        await Assert.ThrowsExceptionAsync<FormatException>(() =>
            OkTask.TapAsync(async _ => { await Task.Yield(); throw new FormatException(); }));

    [TestMethod]
    public async Task EnsureAsync_WithErrorFactory_UsesValue()
    {
        static Error Bad(int x) => Error.Failure("Bad", $"{x}");

        Assert.AreEqual("5", (await Ok.EnsureAsync(_ => Later(false), Bad)).Error.Message);
        Assert.AreEqual("5", (await OkTask.EnsureAsync(_ => false, Bad)).Error.Message);
        Assert.AreEqual("5", (await OkTask.EnsureAsync(_ => Later(false), Bad)).Error.Message);
    }

    [TestMethod]
    public async Task TryAsync_ConvertsExceptionButNotCancellation()
    {
        Assert.AreEqual(5, (await Result.TryAsync(async () => await Later(5))).Value);
        Assert.AreEqual(Result.Success(Unit.Value), await Result.TryAsync(async () => { await Task.Yield(); }));

        var failed = await Result.TryAsync(async () => { await Task.Yield(); throw new FormatException(); });
        TestAssert.IsType<FormatException>(TestAssert.IsType<ExceptionError>(failed.Error).Exception);

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            Result.TryAsync(() => Task.Delay(1, new CancellationToken(canceled: true))));
    }

    /// <summary>Simula il thread UI: ogni continuazione che vi ritorna vede questo contesto come corrente.</summary>
    private sealed class UiContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) =>
            ThreadPool.QueueUserWorkItem(_ =>
            {
                SetSynchronizationContext(this);
                d(state);
            });
    }

    [TestMethod]
    public async Task Callbacks_StayInCallerContext()
    {
        var ui = new UiContext();
        SynchronizationContext.SetSynchronizationContext(ui);
        var outside = new List<string>();

        T Seen<T>(string step, T value)
        {
            if (SynchronizationContext.Current != ui)
                outside.Add(step);

            return value;
        }

        async Task<T> SeenLater<T>(string step, T value)
        {
            Seen(step, value);
            await Task.Delay(1).ConfigureAwait(false);
            return value;
        }

        await SeenLater("start", Ok)
            .EnsureAsync(_ => Seen("Ensure", true), Other)
            .EnsureAsync(_ => SeenLater("Ensure async", true), Other)
            .MapAsync(x => Seen("Map", x))
            .MapAsync(x => SeenLater("Map async", x))
            .BindAsync(x => Seen("Bind", Result.Success(x)))
            .BindAsync(x => SeenLater("Bind async", Result.Success(x)))
            .TapAsync(x => { Seen("Tap", x); })
            .TapAsync(x => (Task)SeenLater("Tap async", x))
            .MatchAsync(x => SeenLater("Match async", x), _ => SeenLater("Match async", 0));
        await SeenLater("start", Ok)
            .EnsureAsync(_ => SeenLater("Ensure factory", false), _ => Seen("Ensure factory", Other))
            .MapErrorAsync(e => Seen("MapError", e))
            .MapErrorAsync(e => SeenLater("MapError async", e))
            .TapErrorAsync(e => { Seen("TapError", e); })
            .TapErrorAsync(e => (Task)SeenLater("TapError async", e))
            .MatchAsync(x => Seen("Match", x), _ => Seen("Match", 0));

        Assert.AreEqual(0, outside.Count);
    }
}
