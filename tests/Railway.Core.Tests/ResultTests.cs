using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.Core.Tests;

public class ResultTests
{
    [TestMethod]
    public void Success_ExposesValue()
    {
        var result = Result<int>.Success(42);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(42, result.Value);
    }

    [TestMethod]
    public void Failure_ThrowsOnValueAccess()
    {
        var result = Result<int>.Failure(Error.Failure("Test.Code", "boom"));

        Assert.IsTrue(result.IsFailure);
        Assert.ThrowsException<InvalidOperationException>(() => result.Value);
    }

    [TestMethod]
    public void Ensure_FailsWhenPredicateIsFalse()
    {
        var result = Result<int>.Success(5)
            .Ensure(x => x > 10, Error.Validation("Number.TooSmall", "must be > 10"));

        Assert.IsTrue(result.IsFailure);
        Assert.AreEqual("Number.TooSmall", result.Error.Code);
    }

    [TestMethod]
    public void Ensure_ShortCircuitsAfterFirstFailure()
    {
        var calls = 0;

        var result = Result<int>.Success(5)
            .Ensure(x => { calls++; return x > 10; }, Error.Validation("First", "first rule"))
            .Ensure(x => { calls++; return x > 20; }, Error.Validation("Second", "second rule"));

        Assert.IsTrue(result.IsFailure);
        Assert.AreEqual("First", result.Error.Code);
        Assert.AreEqual(1, calls); // la seconda Ensure non viene mai valutata
    }

    [TestMethod]
    public void Map_TransformsOnlyOnSuccess()
    {
        var result = Result<int>.Success(5).Map(x => x.ToString());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("5", result.Value);
    }

    [TestMethod]
    public void Bind_ChainsAnotherResult()
    {
        Result<int> Parse(string s) =>
            int.TryParse(s, out var n)
                ? Result<int>.Success(n)
                : Result<int>.Failure(Error.Validation("Parse", "not a number"));

        var result = Result<string>.Success("42").Bind(Parse);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(42, result.Value);
    }

    [TestMethod]
    public void Match_ReturnsCorrectBranch()
    {
        var success = Result<int>.Success(1).Match(v => "ok", e => "fail");
        var failure = Result<int>.Failure(Error.Failure("X", "x")).Match(v => "ok", e => "fail");

        Assert.AreEqual("ok", success);
        Assert.AreEqual("fail", failure);
    }

    [TestMethod]
    public void DefaultResult_IsFailureWithErrorNone()
    {
        var error = default(Result<int>).Error;

        Assert.AreEqual(Error.None, error);
        Assert.AreEqual("", error.Code);
        Assert.AreEqual("", error.Message);
    }

    [TestMethod]
    public async Task TapAsync_AwaitsActionOnlyOnSuccess()
    {
        var calls = 0;
        async Task Action(int _) { await Task.Yield(); calls++; }

        await Result<int>.Success(1).TapAsync(Action);
        await Result<int>.Failure(Error.Failure("X", "x")).TapAsync(Action);

        Assert.AreEqual(1, calls);
        await Assert.ThrowsExceptionAsync<FormatException>(() =>
            Result<int>.Success(1).TapAsync(async _ => { await Task.Yield(); throw new FormatException(); }));
    }

    [TestMethod]
    public async Task TapErrorAsync_AwaitsActionOnlyOnFailure()
    {
        var calls = 0;
        async Task Action(Error _) { await Task.Yield(); calls++; }

        await Result<int>.Success(1).TapErrorAsync(Action);
        await Result<int>.Failure(Error.Failure("X", "x")).TapErrorAsync(Action);

        Assert.AreEqual(1, calls);
    }

        [TestMethod]
        [DataRow(nameof(ResultExtensions.Tap))]
    [DataRow(nameof(ResultExtensions.TapError))]
    public void SyncTap_WithAsyncAction_IsCompileError(string name)
    {
        var overload = TestAssert.Single(typeof(ResultExtensions).GetMethods(), m =>
            m.Name == name && m.GetParameters()[1].ParameterType.Name.StartsWith("Func"));

        var obsolete = (ObsoleteAttribute)Attribute.GetCustomAttribute(overload, typeof(ObsoleteAttribute))!;
        Assert.IsTrue(obsolete.IsError);
    }

    private static readonly Error Boom = Error.Failure("Boom", "boom");

    [TestMethod]
    public void MapError_TransformsOnlyFailures()
    {
        Assert.AreEqual("Mapped", Result<int>.Failure(Boom).MapError(_ => Error.Conflict("Mapped", "m")).Error.Code);
        Assert.AreEqual(1, Result<int>.Success(1).MapError(_ => throw new InvalidOperationException()).Value);
    }

    [TestMethod]
    public async Task AsyncChain_OnSuccess_RunsEveryStep()
    {
        var text = await Task.FromResult(Result<int>.Success(5))
            .EnsureAsync(x => x > 1, Boom)
            .MapAsync(x => x * 2)
            .BindAsync(async x => { await Task.Yield(); return Result<string>.Success($"n{x}"); })
            .MatchAsync(v => v, e => e.Code);

        Assert.AreEqual("n10", text);
    }

    [TestMethod]
    public async Task AsyncChain_AfterFailure_SkipsLaterStepsAndKeepsFirstError()
    {
        var calls = 0;

        var code = await Task.FromResult(Result<int>.Success(5))
            .EnsureAsync(x => x > 10, Boom)
            .EnsureAsync(_ => { calls++; return false; }, Error.Failure("Second", "second"))
            .MapAsync(x => { calls++; return x; })
            .BindAsync(x => { calls++; return Task.FromResult(Result<int>.Success(x)); })
            .TapAsync(_ => { calls++; return Task.CompletedTask; })
            .MatchAsync(_ => "ok", e => e.Code);

        Assert.AreEqual("Boom", code);
        Assert.AreEqual(0, calls);
    }

    [TestMethod]
    public async Task BindAsync_PropagatesFailureOfNextStep()
    {
        var result = await Task.FromResult(Result<int>.Success(5))
            .BindAsync(_ => Task.FromResult(Result<string>.Failure(Boom)));

        Assert.AreEqual(Boom, result.Error);
    }

    private sealed record InsufficientFunds(decimal Missing) : Error("Funds.Insufficient", "not enough");

    [TestMethod]
    public void CustomError_KeepsItsTypeThroughTheChain()
    {
        Result<int> result = new InsufficientFunds(5m);

        var error = result.Ensure(x => x > 0, Boom).Map(x => x.ToString()).Bind(Result<string>.Success).Error;

        Assert.AreEqual(5m, TestAssert.IsType<InsufficientFunds>(error).Missing);
    }

    [TestMethod]
    public void Failure_RejectsNullError() =>
        Assert.ThrowsException<ArgumentNullException>(() => Result<int>.Failure(null!));

    [TestMethod]
    public void DefaultResult_ThrowsInvalidOperationOnValueAccess() =>
        Assert.ThrowsException<InvalidOperationException>(() => default(Result<int>).Value);

    [TestMethod]
    public void Equality_ComparesOutcomeValueAndError()
    {
        Assert.IsTrue(Result.Success(5) == Result.Success(5));
        Assert.IsTrue(Result.Success(5) != Result.Success(6));
        Assert.IsTrue(Result.Failure<int>(Boom) == Result.Failure<int>(Error.Failure("Boom", "boom")));
        Assert.IsTrue(Result.Success(0) != Result.Failure<int>(Boom));
    }

    [TestMethod]
    public void ToString_ShowsOutcome()
    {
        Assert.AreEqual("Success(5)", Result.Success(5).ToString());
        Assert.AreEqual("Failure([Boom] boom)", Result.Failure<int>(Boom).ToString());
        Assert.AreEqual("Failure([] )", default(Result<int>).ToString());
    }

    [TestMethod]
    public void Ensure_WithErrorFactory_BuildsErrorOnlyOnFailure()
    {
        static Error TooSmall(int x) => Error.Validation("TooSmall", $"{x} is too small");

        Assert.AreEqual("5 is too small", Result.Success(5).Ensure(x => x > 10, TooSmall).Error.Message);
        Assert.AreEqual(5, Result.Success(5).Ensure(x => x > 1, _ => throw new InvalidOperationException()).Value);
        Assert.AreEqual(Boom, Result.Failure<int>(Boom).Ensure(x => x > 10, TooSmall).Error);
    }

    [TestMethod]
    public void Try_ConvertsExceptionAndKeepsIt()
    {
        Assert.AreEqual(5, Result.Try(() => int.Parse("5")).Value);

        var error = TestAssert.IsType<ExceptionError>(Result.Try(() => int.Parse("x")).Error);
        TestAssert.IsType<FormatException>(error.Exception);
        Assert.AreEqual(ErrorType.Unexpected, error.Type);
    }

    [TestMethod]
    public void Try_WithAction_ReturnsUnit()
    {
        var list = new List<int>();

        Assert.AreEqual(Result.Success(Unit.Value), Result.Try(() => list.Add(1)));
        TestAssert.IsType<ArgumentOutOfRangeException>(
            TestAssert.IsType<ExceptionError>(Result.Try(() => list.RemoveAt(9)).Error).Exception);
    }

    [TestMethod]
    public void Try_DoesNotCatchCancellation() =>
        Assert.ThrowsException<OperationCanceledException>(() =>
            Result.Try(() => new CancellationToken(canceled: true).ThrowIfCancellationRequested()));

    [TestMethod]
    public void Success_ThrowsOnErrorAccess() =>
        Assert.ThrowsException<InvalidOperationException>(() => Result.Success(1).Error);

    [TestMethod]
    public async Task Try_ConvertsTimeoutReportedAsCancellation()
    {
        static int Timeout() => throw new TaskCanceledException("timeout", new TimeoutException());

        TestAssert.IsType<ExceptionError>(Result.Try(Timeout).Error);
        TestAssert.IsType<ExceptionError>((await Result.TryAsync(async () => { await Task.Yield(); return Timeout(); })).Error);
    }
}
