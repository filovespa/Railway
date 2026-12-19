using Xunit;

namespace Railway.Core.Tests;

public class MaybeTests
{
    [Fact]
    public void Some_HasValue()
    {
        var maybe = Maybe<int>.Some(5);

        Assert.True(maybe.HasValue);
        Assert.Equal(5, maybe.Value);
    }

    [Fact]
    public void None_ThrowsOnValueAccess()
    {
        var maybe = Maybe<int>.None();

        Assert.True(maybe.HasNoValue);
        Assert.Throws<InvalidOperationException>(() => maybe.Value);
    }

    [Fact]
    public void ToResult_MapsNoneToFailure()
    {
        var result = Maybe<int>.None().ToResult(Error.NotFound("Item.NotFound", "not found"));

        Assert.True(result.IsFailure);
        Assert.Equal("Item.NotFound", result.Error.Code);
    }

    [Fact]
    public void Some_RejectsNull() =>
        Assert.Throws<ArgumentNullException>(() => Maybe<string>.Some(null!));

    [Fact]
    public void Map_ReturningNull_GivesNone() =>
        Assert.True(Maybe<string>.Some("x").Map(_ => (string?)null).HasNoValue);

    [Fact]
    public void Where_KeepsValueOnlyWhenPredicateMatches()
    {
        Assert.Equal(5, Maybe<int>.Some(5).Where(x => x > 1).Value);
        Assert.True(Maybe<int>.Some(5).Where(x => x > 10).HasNoValue);
        Assert.True(Maybe<int>.None().Where(_ => throw new InvalidOperationException()).HasNoValue);
    }
}
