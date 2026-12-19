using Railway.Core;
using Railway.Validation;
using Xunit;

namespace Railway.Testing.Tests;

public class RailwayAssertionsTests
{
    private record InsufficientFunds(decimal Missing) : Error("Funds.Insufficient", "Saldo insufficiente");

    private static readonly Error NotFound = Error.NotFound("Order.NotFound", "Ordine inesistente");

    [Fact]
    public void ShouldBeSuccess_ReturnsValue()
    {
        Assert.Equal(5, Result.Success(5).ShouldBeSuccess());
        Assert.Equal(5, ValidationResult<int>.Success(5).ShouldBeSuccess());
        Assert.Null(Result.Success<string?>(null).ShouldBeSuccess());
    }

    [Fact]
    public void ShouldBeSuccess_OnFailure_ReportsTheActualError()
    {
        var exception = Fails(() => Result.Failure<int>(NotFound).ShouldBeSuccess());

        Assert.Equal(
            Lines("Atteso un successo, trovato:", "  - Error [Order.NotFound] Ordine inesistente (tipo NotFound)"),
            exception.Message);
        Assert.Null(exception.InnerException);
    }

    [Fact]
    public void ShouldBeSuccess_OnFailedValidation_ReportsEveryError()
    {
        var exception = Fails(() => Invalid(Error.Validation("A", "primo", "Email"), new InsufficientFunds(3)).ShouldBeSuccess());

        Assert.Equal(
            Lines(
                "Atteso un successo, trovato:",
                "  - Error [A] primo (tipo Validation, campo Email)",
                "  - InsufficientFunds [Funds.Insufficient] Saldo insufficiente (tipo Failure)"),
            exception.Message);
    }

    [Fact]
    public void DefaultResults_AreReportedAsNeverInitialized()
    {
        Assert.Contains("mai inizializzato", Fails(() => default(Result<int>).ShouldBeSuccess()).Message);
        Assert.Contains("mai inizializzato", Fails(() => default(ValidationResult<int>).ShouldBeSuccess()).Message);
        Assert.Contains("mai inizializzato", Fails(() => default(Result<int>).ShouldFailWith("A")).Message);
        Assert.Contains("mai inizializzato", Fails(() => default(Result<int>).ShouldFail()).Message);
    }

    [Fact]
    public void StackTrace_StartsFromTheTest() =>
        Assert.DoesNotContain("RailwayAssertions.", Fails(() => Result.Success(1).ShouldFail()).StackTrace);

    [Fact]
    public void ExceptionError_KeepsOriginalExceptionAsInner()
    {
        var result = Result.Try(() => int.Parse("boom"));
        var original = Assert.IsType<ExceptionError>(result.Error).Exception;

        Assert.Same(original, Fails(() => result.ShouldBeSuccess()).InnerException);
        Assert.Same(original, Fails(() => result.ShouldFailWith("A")).InnerException);
        Assert.Same(original, Fails(() => result.ShouldFail().ShouldBe<InsufficientFunds>()).InnerException);
        Assert.Same(original, Fails(() => Invalid(NotFound, result.Error).ShouldBeSuccess()).InnerException);
        Assert.Contains($"ExceptionError [Exception] {original.Message} (tipo Unexpected)", Fails(() => result.ShouldBeSuccess()).Message);
    }

    [Fact]
    public void ShouldFailWith_MatchingCode_ReturnsError() =>
        Assert.Same(NotFound, Result.Failure<int>(NotFound).ShouldFailWith("Order.NotFound"));

    [Theory]
    [InlineData("Order.Conflict")]
    [InlineData("order.notfound")]
    [InlineData("")]
    public void ShouldFailWith_OtherCode_ReportsBoth(string code)
    {
        var message = Fails(() => Result.Failure<int>(NotFound).ShouldFailWith(code)).Message;

        Assert.StartsWith($"Atteso un fallimento con codice [{code}], trovato:", message);
        Assert.Contains("[Order.NotFound] Ordine inesistente (tipo NotFound)", message);
    }

    [Fact]
    public void FailureExpected_OnSuccess_ReportsTheValue()
    {
        Assert.Equal("Atteso un fallimento, trovato un successo con valore 5.", Fails(() => Result.Success(5).ShouldFail()).Message);
        Assert.Equal("Atteso un fallimento con codice [A], trovato un successo con valore \"\".", Fails(() => Result.Success("").ShouldFailWith("A")).Message);
        Assert.Equal("Atteso un fallimento con codice [A], trovato un successo con valore null.", Fails(() => Result.Success<string?>(null).ShouldFailWith("A")).Message);
        Assert.Equal(
            "Atteso un fallimento con esattamente i codici [A, B], trovato un successo con valore 5.",
            Fails(() => ValidationResult<int>.Success(5).ShouldFailWith("A", "B")).Message);
    }

    [Fact]
    public void ShouldFail_ThenShouldBe_ReturnsTypedError()
    {
        var result = Result.Failure<int>(new InsufficientFunds(12));

        Assert.Equal(12, result.ShouldFail().ShouldBe<InsufficientFunds>().Missing);
    }

    [Fact]
    public void ShouldBe_OtherType_ReportsBoth()
    {
        var message = Fails(() => Result.Failure<int>(NotFound).ShouldFail().ShouldBe<InsufficientFunds>()).Message;

        Assert.StartsWith("Atteso un errore di tipo InsufficientFunds, trovato:", message);
        Assert.Contains("Error [Order.NotFound] Ordine inesistente (tipo NotFound)", message);
    }

    [Fact]
    public void ShouldFailWith_Codes_IgnoresOrderAndReturnsErrorsInOriginalOrder()
    {
        var errors = Invalid(Code("B"), Code("A"), Code("B")).ShouldFailWith("A", "B", "B");

        Assert.Equal(["B", "A", "B"], errors.Select(e => e.Code));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("A", "B", "C")]
    [InlineData("A", "B", "B")]
    [InlineData("A", "b")]
    [InlineData]
    public void ShouldFailWith_CodesNotExactlyTheSame_ReportsBoth(params string[] codes)
    {
        var message = Fails(() => Invalid(Code("A"), Code("B")).ShouldFailWith(codes)).Message;

        Assert.StartsWith($"Atteso un fallimento con esattamente i codici [{string.Join(", ", codes)}], trovato:", message);
        Assert.Contains("Error [A] A (tipo Validation)", message);
        Assert.Contains("Error [B] B (tipo Validation)", message);
    }

    [Fact]
    public void Maybe_MatchingState_Passes()
    {
        Assert.Equal("x", Maybe<string>.Some("x").ShouldBeSome());
        Maybe<int>.None().ShouldBeNone();
        default(Maybe<int>).ShouldBeNone();
    }

    [Fact]
    public void Maybe_OppositeState_ReportsWhatWasFound()
    {
        Assert.Equal("Atteso un valore (Some), trovato None.", Fails(() => Maybe<int>.None().ShouldBeSome()).Message);
        Assert.Equal("Atteso None, trovato il valore 0.", Fails(() => Maybe<int>.Some(0).ShouldBeNone()).Message);
    }

    private static RailwayAssertionException Fails(Action assertion) => Assert.Throws<RailwayAssertionException>(assertion);

    private static Error Code(string code) => Error.Validation(code, code);

    private static ValidationResult<int> Invalid(params Error[] errors) => ValidationResult<int>.Failure(errors);

    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);
}
