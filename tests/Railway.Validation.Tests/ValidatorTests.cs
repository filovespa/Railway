using Railway.Core;
using Railway.Validation;
using Xunit;

namespace Railway.Validation.Tests;

public class ValidatorTests
{
    [Fact]
    public void EnsureAll_CollectsEveryFailedRule_NotJustTheFirst()
    {
        var result = Check.For("")
            .EnsureAll(s => !string.IsNullOrWhiteSpace(s), Error.Validation("Email.Empty", "required"))
            .EnsureAll(s => s.Length <= 5, Error.Validation("Email.TooLong", "too long"))
            .EnsureAll(s => s.Contains('@'), Error.Validation("Email.Format", "must contain @"))
            .Build();

        Assert.True(result.IsFailure);
        // "" fallisce sia la regola Empty che Format (non TooLong, dato che "".Length <= 5)
        Assert.Equal(2, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.Code == "Email.Empty");
        Assert.Contains(result.Errors, e => e.Code == "Email.Format");
    }

    [Fact]
    public void EnsureAll_AllRulesPass_ReturnsSuccess()
    {
        var result = Check.For("test@example.com")
            .EnsureAll(s => !string.IsNullOrWhiteSpace(s), Error.Validation("Email.Empty", "required"))
            .EnsureAll(s => s.Contains('@'), Error.Validation("Email.Format", "must contain @"))
            .Build();

        Assert.True(result.IsSuccess);
        Assert.Equal("test@example.com", result.Value);
    }

    [Fact]
    public void EnsureOrStop_WhenFailed_SkipsLaterRules()
    {
        var result = Check.For((string)null!)
            .EnsureOrStop(s => s is not null, Error.Validation("Required", "required"))
            .EnsureAll(s => s.Length <= 5, Error.Validation("TooLong", "too long"))
            .EnsureOrStop(s => s.Contains('@'), Error.Validation("Format", "format"))
            .Build();

        Assert.Equal("Required", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void EnsureOrStop_WhenPassed_KeepsCollecting()
    {
        var result = Check.For("abcdef")
            .EnsureOrStop(s => s is not null, Error.Validation("Required", "required"))
            .EnsureAll(s => s.Length <= 5, Error.Validation("TooLong", "too long"))
            .EnsureAll(s => s.Contains('@'), Error.Validation("Format", "format"))
            .Build();

        Assert.Equal(new[] { "TooLong", "Format" }, result.Errors.Select(e => e.Code));
    }

    [Fact]
    public void DefaultValidationResult_IsFailureWithErrorNone()
    {
        Assert.Equal(Error.None, Assert.Single(default(ValidationResult<int>).Errors));
        Assert.Equal(Error.None, default(ValidationResult<int>).ToResult().Error);
        Assert.True(Check.Combine(default(ValidationResult<Unit>)).IsFailure);
    }

    [Fact]
    public void Failure_RejectsEmptyList() =>
        Assert.Throws<ArgumentException>(() => ValidationResult<int>.Failure(new List<Error>()));

    [Fact]
    public void Failure_CopiesCallerList()
    {
        var errors = new List<Error> { Error.Validation("A", "a") };
        var result = ValidationResult<int>.Failure(errors);

        errors.Clear();

        Assert.Single(result.Errors);
    }

    [Fact]
    public void Failure_RejectsNullItems()
    {
        Assert.Throws<ArgumentException>(() => ValidationResult<int>.Failure((Error)null!));
        Assert.Throws<ArgumentException>(() => ValidationResult<int>.Failure([Error.Validation("A", "a"), null!]));
    }

    [Fact]
    public void Combine_DifferentTypes_MapsAllValues()
    {
        var two = Check.Combine(Valid("a"), Valid(1)).Map((s, i) => $"{s}{i}");
        var three = Check.Combine(Valid("a"), Valid(1), Valid(true)).Map((s, i, b) => $"{s}{i}{b}");
        var four = Check.Combine(Valid("a"), Valid(1), Valid(true), Valid('z')).Map((s, i, b, c) => $"{s}{i}{b}{c}");

        Assert.Equal(["a1", "a1True", "a1Truez"], new[] { two.Value, three.Value, four.Value });
    }

    [Fact]
    public void Combine_DifferentTypes_CollectsEveryErrorInOrder()
    {
        var two = Check.Combine(Invalid<string>("A", "B"), Invalid<int>("C"));
        var three = Check.Combine(Invalid<string>("A"), Valid(1), Invalid<bool>("C"));
        var four = Check.Combine(Invalid<string>("A"), Valid(1), Invalid<bool>("C"), Invalid<char>("D"));

        Assert.Equal(["A", "B", "C"], two.Errors.Select(e => e.Code));
        Assert.Equal(["A", "C"], three.Errors.Select(e => e.Code));
        Assert.Equal(["A", "C", "D"], four.Errors.Select(e => e.Code));
    }

    [Fact]
    public void Combine_Units_StaysUnit()
    {
        ValidationResult<Unit> ok = Check.Combine(Valid(Unit.Value), Valid(Unit.Value));
        ValidationResult<Unit> failed = Check.Combine(Invalid<Unit>("A"), Valid(Unit.Value), Invalid<Unit>("B"));

        Assert.True(ok.IsSuccess);
        Assert.Equal(["A", "B"], failed.Errors.Select(e => e.Code));
    }

    private static ValidationResult<T> Valid<T>(T value) => ValidationResult<T>.Success(value);

    private static ValidationResult<T> Invalid<T>(params string[] codes) =>
        ValidationResult<T>.Failure(codes.Select(c => Error.Validation(c, c)).ToArray());

    [Fact]
    public void AccessingTheWrongSide_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Invalid<int>("A").Value);
        Assert.Throws<InvalidOperationException>(() => Valid(1).Errors);
        Assert.Throws<ArgumentNullException>(() => ValidationResult<int>.Failure((IReadOnlyList<Error>)null!));
    }

    [Fact]
    public void Map_And_ToResult_KeepOutcome()
    {
        Assert.Equal(["A", "B"], Invalid<int>("A", "B").Map(x => $"{x}").Errors.Select(e => e.Code));
        Assert.Equal(5, Valid(5).ToResult().Value);
        Assert.Equal("A", Invalid<int>("A", "B").ToResult().Error.Code);
    }
}
