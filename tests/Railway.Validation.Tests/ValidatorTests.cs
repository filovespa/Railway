using Railway.Core;
using Railway.Validation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.Validation.Tests;

public class ValidatorTests
{
    [TestMethod]
    public void EnsureAll_CollectsEveryFailedRule_NotJustTheFirst()
    {
        var result = Check.For("")
            .EnsureAll(s => !string.IsNullOrWhiteSpace(s), Error.Validation("Email.Empty", "required"))
            .EnsureAll(s => s.Length <= 5, Error.Validation("Email.TooLong", "too long"))
            .EnsureAll(s => s.Contains('@'), Error.Validation("Email.Format", "must contain @"))
            .Build();

        Assert.IsTrue(result.IsFailure);
        // "" fallisce sia la regola Empty che Format (non TooLong, dato che "".Length <= 5)
        Assert.AreEqual(2, result.Errors.Count);
        TestAssert.Contains(result.Errors, e => e.Code == "Email.Empty");
        TestAssert.Contains(result.Errors, e => e.Code == "Email.Format");
    }

    [TestMethod]
    public void EnsureAll_AllRulesPass_ReturnsSuccess()
    {
        var result = Check.For("test@example.com")
            .EnsureAll(s => !string.IsNullOrWhiteSpace(s), Error.Validation("Email.Empty", "required"))
            .EnsureAll(s => s.Contains('@'), Error.Validation("Email.Format", "must contain @"))
            .Build();

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("test@example.com", result.Value);
    }

    [TestMethod]
    public void EnsureOrStop_WhenFailed_SkipsLaterRules()
    {
        var result = Check.For((string)null!)
            .EnsureOrStop(s => s is not null, Error.Validation("Required", "required"))
            .EnsureAll(s => s.Length <= 5, Error.Validation("TooLong", "too long"))
            .EnsureOrStop(s => s.Contains('@'), Error.Validation("Format", "format"))
            .Build();

        Assert.AreEqual("Required", TestAssert.Single(result.Errors).Code);
    }

    [TestMethod]
    public void EnsureOrStop_WhenPassed_KeepsCollecting()
    {
        var result = Check.For("abcdef")
            .EnsureOrStop(s => s is not null, Error.Validation("Required", "required"))
            .EnsureAll(s => s.Length <= 5, Error.Validation("TooLong", "too long"))
            .EnsureAll(s => s.Contains('@'), Error.Validation("Format", "format"))
            .Build();

        Assert.AreEqual(new[] { "TooLong", "Format" }, result.Errors.Select(e => e.Code));
    }

    [TestMethod]
    public void DefaultValidationResult_IsFailureWithErrorNone()
    {
        Assert.AreEqual(Error.None, TestAssert.Single(default(ValidationResult<int>).Errors));
        Assert.AreEqual(Error.None, default(ValidationResult<int>).ToResult().Error);
        Assert.IsTrue(Check.Combine(default(ValidationResult<Unit>)).IsFailure);
    }

    [TestMethod]
    public void Failure_RejectsEmptyList() =>
        Assert.ThrowsException<ArgumentException>(() => ValidationResult<int>.Failure(new List<Error>()));

    [TestMethod]
    public void Failure_CopiesCallerList()
    {
        var errors = new List<Error> { Error.Validation("A", "a") };
        var result = ValidationResult<int>.Failure(errors);

        errors.Clear();

        TestAssert.Single(result.Errors);
    }

    [TestMethod]
    public void Failure_RejectsNullItems()
    {
        Assert.ThrowsException<ArgumentException>(() => ValidationResult<int>.Failure((Error)null!));
        Assert.ThrowsException<ArgumentException>(() => ValidationResult<int>.Failure([Error.Validation("A", "a"), null!]));
    }

    [TestMethod]
    public void Combine_DifferentTypes_MapsAllValues()
    {
        var two = Check.Combine(Valid("a"), Valid(1)).Map((s, i) => $"{s}{i}");
        var three = Check.Combine(Valid("a"), Valid(1), Valid(true)).Map((s, i, b) => $"{s}{i}{b}");
        var four = Check.Combine(Valid("a"), Valid(1), Valid(true), Valid('z')).Map((s, i, b, c) => $"{s}{i}{b}{c}");

        Assert.AreEqual(["a1", "a1True", "a1Truez"], new[] { two.Value, three.Value, four.Value });
    }

    [TestMethod]
    public void Combine_DifferentTypes_CollectsEveryErrorInOrder()
    {
        var two = Check.Combine(Invalid<string>("A", "B"), Invalid<int>("C"));
        var three = Check.Combine(Invalid<string>("A"), Valid(1), Invalid<bool>("C"));
        var four = Check.Combine(Invalid<string>("A"), Valid(1), Invalid<bool>("C"), Invalid<char>("D"));

        Assert.AreEqual(["A", "B", "C"], two.Errors.Select(e => e.Code));
        Assert.AreEqual(["A", "C"], three.Errors.Select(e => e.Code));
        Assert.AreEqual(["A", "C", "D"], four.Errors.Select(e => e.Code));
    }

    [TestMethod]
    public void Combine_Units_StaysUnit()
    {
        ValidationResult<Unit> ok = Check.Combine(Valid(Unit.Value), Valid(Unit.Value));
        ValidationResult<Unit> failed = Check.Combine(Invalid<Unit>("A"), Valid(Unit.Value), Invalid<Unit>("B"));

        Assert.IsTrue(ok.IsSuccess);
        Assert.AreEqual(["A", "B"], failed.Errors.Select(e => e.Code));
    }

    private static ValidationResult<T> Valid<T>(T value) => ValidationResult<T>.Success(value);

    private static ValidationResult<T> Invalid<T>(params string[] codes) =>
        ValidationResult<T>.Failure(codes.Select(c => Error.Validation(c, c)).ToArray());

    [TestMethod]
    public void AccessingTheWrongSide_Throws()
    {
        Assert.ThrowsException<InvalidOperationException>(() => Invalid<int>("A").Value);
        Assert.ThrowsException<InvalidOperationException>(() => Valid(1).Errors);
        Assert.ThrowsException<ArgumentNullException>(() => ValidationResult<int>.Failure((IReadOnlyList<Error>)null!));
    }

    [TestMethod]
    public void Map_And_ToResult_KeepOutcome()
    {
        Assert.AreEqual(["A", "B"], Invalid<int>("A", "B").Map(x => $"{x}").Errors.Select(e => e.Code));
        Assert.AreEqual(5, Valid(5).ToResult().Value);
        Assert.AreEqual("A", Invalid<int>("A", "B").ToResult().Error.Code);
    }
}
