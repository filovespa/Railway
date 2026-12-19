using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.Core.Tests;

public class MaybeTests
{
    [TestMethod]
    public void Some_HasValue()
    {
        var maybe = Maybe<int>.Some(5);

        Assert.IsTrue(maybe.HasValue);
        Assert.AreEqual(5, maybe.Value);
    }

    [TestMethod]
    public void None_ThrowsOnValueAccess()
    {
        var maybe = Maybe<int>.None();

        Assert.IsTrue(maybe.HasNoValue);
        Assert.ThrowsException<InvalidOperationException>(() => maybe.Value);
    }

    [TestMethod]
    public void ToResult_MapsNoneToFailure()
    {
        var result = Maybe<int>.None().ToResult(Error.NotFound("Item.NotFound", "not found"));

        Assert.IsTrue(result.IsFailure);
        Assert.AreEqual("Item.NotFound", result.Error.Code);
    }

    [TestMethod]
    public void Some_RejectsNull() =>
        Assert.ThrowsException<ArgumentNullException>(() => Maybe<string>.Some(null!));

    [TestMethod]
    public void Map_ReturningNull_GivesNone() =>
        Assert.IsTrue(Maybe<string>.Some("x").Map(_ => (string?)null).HasNoValue);

    [TestMethod]
    public void Where_KeepsValueOnlyWhenPredicateMatches()
    {
        Assert.AreEqual(5, Maybe<int>.Some(5).Where(x => x > 1).Value);
        Assert.IsTrue(Maybe<int>.Some(5).Where(x => x > 10).HasNoValue);
        Assert.IsTrue(Maybe<int>.None().Where(_ => throw new InvalidOperationException()).HasNoValue);
    }

    [TestMethod]
    public void FromNullable_HandlesValueAndReferenceTypes()
    {
        int? number = 5;
        int? noNumber = null;
        string? noText = null;

        Assert.AreEqual(Maybe<int>.Some(5), Maybe.FromNullable(number));
        Assert.AreEqual(Maybe<int>.None(), Maybe.FromNullable(noNumber));
        Assert.AreEqual(Maybe<string>.Some("x"), Maybe.FromNullable("x"));
        Assert.AreEqual(Maybe<string>.None(), Maybe.FromNullable(noText));
    }

    [TestMethod]
    public void Bind_ChainsOptionalValues()
    {
        static Maybe<int> Half(int x) => x % 2 == 0 ? Maybe<int>.Some(x / 2) : Maybe<int>.None();

        Assert.AreEqual(Maybe<int>.Some(2), Maybe<int>.Some(4).Bind(Half));
        Assert.AreEqual(Maybe<int>.None(), Maybe<int>.Some(5).Bind(Half));
        Assert.AreEqual(Maybe<int>.None(), Maybe<int>.None().Bind(Half));
    }

    [TestMethod]
    public void Match_And_GetValueOrDefault_CoverBothCases()
    {
        Assert.AreEqual("5", Maybe<int>.Some(5).Match(x => $"{x}", () => "none"));
        Assert.AreEqual("none", Maybe<int>.None().Match(x => $"{x}", () => "none"));
        Assert.AreEqual(5, Maybe<int>.Some(5).GetValueOrDefault(9));
        Assert.AreEqual(9, Maybe<int>.None().GetValueOrDefault(9));
    }

    [TestMethod]
    public void Or_EvaluatesAlternativeOnlyWhenEmpty()
    {
        Assert.AreEqual(Maybe<int>.Some(9), Maybe<int>.None().Or(() => Maybe<int>.Some(9)));
        Assert.AreEqual(Maybe<int>.Some(5), Maybe<int>.Some(5).Or(() => throw new InvalidOperationException()));
    }

    [TestMethod]
    public void ToString_ShowsContent()
    {
        Assert.AreEqual("Some(5)", Maybe<int>.Some(5).ToString());
        Assert.AreEqual("None", Maybe<int>.None().ToString());
    }

    [TestMethod]
    public void ToResult_And_Map_KeepValue()
    {
        Assert.AreEqual(Result.Success(5), Maybe<int>.Some(5).ToResult(Error.NotFound("X", "x")));
        Assert.AreEqual(Maybe<string>.Some("5"), Maybe<int>.Some(5).Map(x => $"{x}"));
        Assert.AreEqual(Maybe<string>.None(), Maybe<int>.None().Map(x => $"{x}"));
    }
}
