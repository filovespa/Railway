using Railway.Core;
using Railway.Validation;
using Xunit;

namespace Railway.Validation.Tests;

public class ValidatorTests
{
    [Fact]
    public void EnsureAll_CollectsEveryFailedRule_NotJustTheFirst()
    {
        var result = Validator.For("")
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
        var result = Validator.For("test@example.com")
            .EnsureAll(s => !string.IsNullOrWhiteSpace(s), Error.Validation("Email.Empty", "required"))
            .EnsureAll(s => s.Contains('@'), Error.Validation("Email.Format", "must contain @"))
            .Build();

        Assert.True(result.IsSuccess);
        Assert.Equal("test@example.com", result.Value);
    }

    [Fact]
    public void EnsureOrStop_WhenFailed_SkipsLaterRules()
    {
        var result = Validator.For((string)null!)
            .EnsureOrStop(s => s is not null, Error.Validation("Required", "required"))
            .EnsureAll(s => s.Length <= 5, Error.Validation("TooLong", "too long"))
            .EnsureOrStop(s => s.Contains('@'), Error.Validation("Format", "format"))
            .Build();

        Assert.Equal("Required", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void EnsureOrStop_WhenPassed_KeepsCollecting()
    {
        var result = Validator.For("abcdef")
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
        Assert.True(ValidationResultExtensions.Combine(default(ValidationResult<Unit>)).IsFailure);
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
}
