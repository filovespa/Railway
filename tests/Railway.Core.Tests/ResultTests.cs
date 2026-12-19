using Railway.Core;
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
}
