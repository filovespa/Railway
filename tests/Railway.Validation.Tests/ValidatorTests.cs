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
}
