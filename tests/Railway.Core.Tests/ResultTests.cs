using Xunit;

namespace Railway.Core.Tests;

public class ResultTests
{
    [Fact]
    public void Success_ExposesValue()
    {
        var result = Result<int>.Success(42);

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Failure_ThrowsOnValueAccess()
    {
        var result = Result<int>.Failure(Error.Failure("Test.Code", "boom"));

        Assert.True(result.IsFailure);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Ensure_FailsWhenPredicateIsFalse()
    {
        var result = Result<int>.Success(5)
            .Ensure(x => x > 10, Error.Validation("Number.TooSmall", "must be > 10"));

        Assert.True(result.IsFailure);
        Assert.Equal("Number.TooSmall", result.Error.Code);
    }

    [Fact]
    public void Ensure_ShortCircuitsAfterFirstFailure()
    {
        var calls = 0;

        var result = Result<int>.Success(5)
            .Ensure(x => { calls++; return x > 10; }, Error.Validation("First", "first rule"))
            .Ensure(x => { calls++; return x > 20; }, Error.Validation("Second", "second rule"));

        Assert.True(result.IsFailure);
        Assert.Equal("First", result.Error.Code);
        Assert.Equal(1, calls); // la seconda Ensure non viene mai valutata
    }

    [Fact]
    public void Map_TransformsOnlyOnSuccess()
    {
        var result = Result<int>.Success(5).Map(x => x.ToString());

        Assert.True(result.IsSuccess);
        Assert.Equal("5", result.Value);
    }

    [Fact]
    public void Bind_ChainsAnotherResult()
    {
        Result<int> Parse(string s) =>
            int.TryParse(s, out var n)
                ? Result<int>.Success(n)
                : Result<int>.Failure(Error.Validation("Parse", "not a number"));

        var result = Result<string>.Success("42").Bind(Parse);

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Match_ReturnsCorrectBranch()
    {
        var success = Result<int>.Success(1).Match(v => "ok", e => "fail");
        var failure = Result<int>.Failure(Error.Failure("X", "x")).Match(v => "ok", e => "fail");

        Assert.Equal("ok", success);
        Assert.Equal("fail", failure);
    }

    [Fact]
    public void DefaultResult_IsFailureWithErrorNone()
    {
        var error = default(Result<int>).Error;

        Assert.Equal(Error.None, error);
        Assert.Equal("", error.Code);
        Assert.Equal("", error.Message);
    }

    [Fact]
    public async Task TapAsync_AwaitsActionOnlyOnSuccess()
    {
        var calls = 0;
        async Task Action(int _) { await Task.Yield(); calls++; }

        await Result<int>.Success(1).TapAsync(Action);
        await Result<int>.Failure(Error.Failure("X", "x")).TapAsync(Action);

        Assert.Equal(1, calls);
        await Assert.ThrowsAsync<FormatException>(() =>
            Result<int>.Success(1).TapAsync(async _ => { await Task.Yield(); throw new FormatException(); }));
    }

    [Fact]
    public async Task TapErrorAsync_AwaitsActionOnlyOnFailure()
    {
        var calls = 0;
        async Task Action(Error _) { await Task.Yield(); calls++; }

        await Result<int>.Success(1).TapErrorAsync(Action);
        await Result<int>.Failure(Error.Failure("X", "x")).TapErrorAsync(Action);

        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(nameof(ResultExtensions.Tap))]
    [InlineData(nameof(ResultExtensions.TapError))]
    public void SyncTap_WithAsyncAction_IsCompileError(string name)
    {
        var overload = Assert.Single(typeof(ResultExtensions).GetMethods(), m =>
            m.Name == name && m.GetParameters()[1].ParameterType.Name.StartsWith("Func"));

        var obsolete = (ObsoleteAttribute)Attribute.GetCustomAttribute(overload, typeof(ObsoleteAttribute))!;
        Assert.True(obsolete.IsError);
    }

    private static readonly Error Boom = Error.Failure("Boom", "boom");

    [Fact]
    public void MapError_TransformsOnlyFailures()
    {
        Assert.Equal("Mapped", Result<int>.Failure(Boom).MapError(_ => Error.Conflict("Mapped", "m")).Error.Code);
        Assert.Equal(1, Result<int>.Success(1).MapError(_ => throw new InvalidOperationException()).Value);
    }

    [Fact]
    public async Task AsyncChain_OnSuccess_RunsEveryStep()
    {
        var text = await Task.FromResult(Result<int>.Success(5))
            .EnsureAsync(x => x > 1, Boom)
            .MapAsync(x => x * 2)
            .BindAsync(async x => { await Task.Yield(); return Result<string>.Success($"n{x}"); })
            .MatchAsync(v => v, e => e.Code);

        Assert.Equal("n10", text);
    }

    [Fact]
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

        Assert.Equal("Boom", code);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task BindAsync_PropagatesFailureOfNextStep()
    {
        var result = await Task.FromResult(Result<int>.Success(5))
            .BindAsync(_ => Task.FromResult(Result<string>.Failure(Boom)));

        Assert.Equal(Boom, result.Error);
    }

    private sealed record InsufficientFunds(decimal Missing) : Error("Funds.Insufficient", "not enough");

    [Fact]
    public void CustomError_KeepsItsTypeThroughTheChain()
    {
        Result<int> result = new InsufficientFunds(5m);

        var error = result.Ensure(x => x > 0, Boom).Map(x => x.ToString()).Bind(Result<string>.Success).Error;

        Assert.Equal(5m, Assert.IsType<InsufficientFunds>(error).Missing);
    }

    [Fact]
    public void Failure_RejectsNullError() =>
        Assert.Throws<ArgumentNullException>(() => Result<int>.Failure(null!));

    [Fact]
    public void DefaultResult_ThrowsInvalidOperationOnValueAccess() =>
        Assert.Throws<InvalidOperationException>(() => default(Result<int>).Value);

    [Fact]
    public void Equality_ComparesOutcomeValueAndError()
    {
        Assert.True(Result.Success(5) == Result.Success(5));
        Assert.True(Result.Success(5) != Result.Success(6));
        Assert.True(Result.Failure<int>(Boom) == Result.Failure<int>(Error.Failure("Boom", "boom")));
        Assert.True(Result.Success(0) != Result.Failure<int>(Boom));
    }

    [Fact]
    public void ToString_ShowsOutcome()
    {
        Assert.Equal("Success(5)", Result.Success(5).ToString());
        Assert.Equal("Failure([Boom] boom)", Result.Failure<int>(Boom).ToString());
        Assert.Equal("Failure([] )", default(Result<int>).ToString());
    }

    [Fact]
    public void Ensure_WithErrorFactory_BuildsErrorOnlyOnFailure()
    {
        static Error TooSmall(int x) => Error.Validation("TooSmall", $"{x} is too small");

        Assert.Equal("5 is too small", Result.Success(5).Ensure(x => x > 10, TooSmall).Error.Message);
        Assert.Equal(5, Result.Success(5).Ensure(x => x > 1, _ => throw new InvalidOperationException()).Value);
        Assert.Equal(Boom, Result.Failure<int>(Boom).Ensure(x => x > 10, TooSmall).Error);
    }

    [Fact]
    public void Try_ConvertsExceptionAndKeepsIt()
    {
        Assert.Equal(5, Result.Try(() => int.Parse("5")).Value);

        var error = Assert.IsType<ExceptionError>(Result.Try(() => int.Parse("x")).Error);
        Assert.IsType<FormatException>(error.Exception);
        Assert.Equal(ErrorType.Unexpected, error.Type);
    }

    [Fact]
    public void Try_WithAction_ReturnsUnit()
    {
        var list = new List<int>();

        Assert.Equal(Result.Success(Unit.Value), Result.Try(() => list.Add(1)));
        Assert.IsType<ArgumentOutOfRangeException>(
            Assert.IsType<ExceptionError>(Result.Try(() => list.RemoveAt(9)).Error).Exception);
    }

    [Fact]
    public void Try_DoesNotCatchCancellation() =>
        Assert.Throws<OperationCanceledException>(() =>
            Result.Try(() => new CancellationToken(canceled: true).ThrowIfCancellationRequested()));

    [Fact]
    public void Success_ThrowsOnErrorAccess() =>
        Assert.Throws<InvalidOperationException>(() => Result.Success(1).Error);

    [Fact]
    public async Task Try_ConvertsTimeoutReportedAsCancellation()
    {
        static int Timeout() => throw new TaskCanceledException("timeout", new TimeoutException());

        Assert.IsType<ExceptionError>(Result.Try(Timeout).Error);
        Assert.IsType<ExceptionError>((await Result.TryAsync(async () => { await Task.Yield(); return Timeout(); })).Error);
    }
}
