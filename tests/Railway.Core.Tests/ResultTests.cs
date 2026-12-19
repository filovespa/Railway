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
}
