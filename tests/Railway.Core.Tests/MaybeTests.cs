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

    [Fact]
    public void FromNullable_HandlesValueAndReferenceTypes()
    {
        int? number = 5;
        int? noNumber = null;
        string? noText = null;

        Assert.Equal(Maybe<int>.Some(5), Maybe.FromNullable(number));
        Assert.Equal(Maybe<int>.None(), Maybe.FromNullable(noNumber));
        Assert.Equal(Maybe<string>.Some("x"), Maybe.FromNullable("x"));
        Assert.Equal(Maybe<string>.None(), Maybe.FromNullable(noText));
    }

    [Fact]
    public void Bind_ChainsOptionalValues()
    {
        static Maybe<int> Half(int x) => x % 2 == 0 ? Maybe<int>.Some(x / 2) : Maybe<int>.None();

        Assert.Equal(Maybe<int>.Some(2), Maybe<int>.Some(4).Bind(Half));
        Assert.Equal(Maybe<int>.None(), Maybe<int>.Some(5).Bind(Half));
        Assert.Equal(Maybe<int>.None(), Maybe<int>.None().Bind(Half));
    }

    [Fact]
    public void Match_And_GetValueOrDefault_CoverBothCases()
    {
        Assert.Equal("5", Maybe<int>.Some(5).Match(x => $"{x}", () => "none"));
        Assert.Equal("none", Maybe<int>.None().Match(x => $"{x}", () => "none"));
        Assert.Equal(5, Maybe<int>.Some(5).GetValueOrDefault(9));
        Assert.Equal(9, Maybe<int>.None().GetValueOrDefault(9));
    }

    [Fact]
    public void Or_EvaluatesAlternativeOnlyWhenEmpty()
    {
        Assert.Equal(Maybe<int>.Some(9), Maybe<int>.None().Or(() => Maybe<int>.Some(9)));
        Assert.Equal(Maybe<int>.Some(5), Maybe<int>.Some(5).Or(() => throw new InvalidOperationException()));
    }

    [Fact]
    public void ToString_ShowsContent()
    {
        Assert.Equal("Some(5)", Maybe<int>.Some(5).ToString());
        Assert.Equal("None", Maybe<int>.None().ToString());
    }

    [Fact]
    public void ToResult_And_Map_KeepValue()
    {
        Assert.Equal(Result.Success(5), Maybe<int>.Some(5).ToResult(Error.NotFound("X", "x")));
        Assert.Equal(Maybe<string>.Some("5"), Maybe<int>.Some(5).Map(x => $"{x}"));
        Assert.Equal(Maybe<string>.None(), Maybe<int>.None().Map(x => $"{x}"));
    }
}
