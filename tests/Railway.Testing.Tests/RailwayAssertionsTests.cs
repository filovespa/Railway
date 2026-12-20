using Railway.Core;
using Railway.Validation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.Testing.Tests;

public class RailwayAssertionsTests
{
    private record InsufficientFunds(decimal Missing) : Error("Funds.Insufficient", "Saldo insufficiente");

    private static readonly Error NotFound = Error.NotFound("Order.NotFound", "Ordine inesistente");

    [TestMethod]
    public void ShouldBeSuccess_ReturnsValue()
    {
        Assert.AreEqual(5, Result.Success(5).ShouldBeSuccess());
        Assert.AreEqual(5, ValidationResult<int>.Success(5).ShouldBeSuccess());
        Assert.IsNull(Result.Success<string?>(null).ShouldBeSuccess());
    }

    [TestMethod]
    public void ShouldBeSuccess_OnFailure_ReportsTheActualError()
    {
        var exception = Fails(() => Result.Failure<int>(NotFound).ShouldBeSuccess());

        Assert.AreEqual(
            Lines("Atteso un successo, trovato:", "  - Error [Order.NotFound] Ordine inesistente (tipo NotFound)"),
            exception.Message);
        Assert.IsNull(exception.InnerException);
    }

    [TestMethod]
    public void ShouldBeSuccess_OnFailedValidation_ReportsEveryError()
    {
        var exception = Fails(() => Invalid(Error.Validation("A", "primo", "Email"), new InsufficientFunds(3)).ShouldBeSuccess());

        Assert.AreEqual(
            Lines(
                "Atteso un successo, trovato:",
                "  - Error [A] primo (tipo Validation, campo Email)",
                "  - InsufficientFunds [Funds.Insufficient] Saldo insufficiente (tipo Failure)"),
            exception.Message);
    }

    [TestMethod]
    public void DefaultResults_AreReportedAsNeverInitialized()
    {
        StringAssert.Contains("mai inizializzato", Fails(() => default(Result<int>).ShouldBeSuccess()).Message);
        StringAssert.Contains("mai inizializzato", Fails(() => default(ValidationResult<int>).ShouldBeSuccess()).Message);
        StringAssert.Contains("mai inizializzato", Fails(() => default(Result<int>).ShouldFailWith("A")).Message);
        StringAssert.Contains("mai inizializzato", Fails(() => default(Result<int>).ShouldFail()).Message);
    }

    [TestMethod]
    public void StackTrace_StartsFromTheTest()
    {
        var stackTrace = Fails(() => Result.Success(1).ShouldFail()).StackTrace;
        Assert.IsNotNull(stackTrace);
        Assert.IsFalse(stackTrace.Contains("RailwayAssertions.", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ExceptionError_KeepsOriginalExceptionAsInner()
    {
        var result = Result.Try(() => int.Parse("boom"));
        var original = TestAssert.IsType<ExceptionError>(result.Error).Exception;

        Assert.AreSame(original, Fails(() => result.ShouldBeSuccess()).InnerException);
        Assert.AreSame(original, Fails(() => result.ShouldFailWith("A")).InnerException);
        Assert.AreSame(original, Fails(() => result.ShouldFail().ShouldBe<InsufficientFunds>()).InnerException);
        Assert.AreSame(original, Fails(() => Invalid(NotFound, result.Error).ShouldBeSuccess()).InnerException);
        StringAssert.Contains($"ExceptionError [Exception] {original.Message} (tipo Unexpected)", Fails(() => result.ShouldBeSuccess()).Message);
    }

    [TestMethod]
    public void ShouldFailWith_MatchingCode_ReturnsError() =>
        Assert.AreSame(NotFound, Result.Failure<int>(NotFound).ShouldFailWith("Order.NotFound"));

        [TestMethod]
        [DataRow("Order.Conflict")]
    [DataRow("order.notfound")]
    [DataRow("")]
    public void ShouldFailWith_OtherCode_ReportsBoth(string code)
    {
        var message = Fails(() => Result.Failure<int>(NotFound).ShouldFailWith(code)).Message;

        StringAssert.StartsWith($"Atteso un fallimento con codice [{code}], trovato:", message);
        StringAssert.Contains("[Order.NotFound] Ordine inesistente (tipo NotFound)", message);
    }

    [TestMethod]
    public void FailureExpected_OnSuccess_ReportsTheValue()
    {
        Assert.AreEqual("Atteso un fallimento, trovato un successo con valore 5.", Fails(() => Result.Success(5).ShouldFail()).Message);
        Assert.AreEqual("Atteso un fallimento con codice [A], trovato un successo con valore \"\".", Fails(() => Result.Success("").ShouldFailWith("A")).Message);
        Assert.AreEqual("Atteso un fallimento con codice [A], trovato un successo con valore null.", Fails(() => Result.Success<string?>(null).ShouldFailWith("A")).Message);
        Assert.AreEqual(
            "Atteso un fallimento con esattamente i codici [A, B], trovato un successo con valore 5.",
            Fails(() => ValidationResult<int>.Success(5).ShouldFailWith("A", "B")).Message);
    }

    [TestMethod]
    public void ShouldFail_ThenShouldBe_ReturnsTypedError()
    {
        var result = Result.Failure<int>(new InsufficientFunds(12));

        Assert.AreEqual(12, result.ShouldFail().ShouldBe<InsufficientFunds>().Missing);
    }

    [TestMethod]
    public void ShouldBe_OtherType_ReportsBoth()
    {
        var message = Fails(() => Result.Failure<int>(NotFound).ShouldFail().ShouldBe<InsufficientFunds>()).Message;

        StringAssert.StartsWith("Atteso un errore di tipo InsufficientFunds, trovato:", message);
        StringAssert.Contains("Error [Order.NotFound] Ordine inesistente (tipo NotFound)", message);
    }

    [TestMethod]
    public void ShouldFailWith_Codes_IgnoresOrderAndReturnsErrorsInOriginalOrder()
    {
        var errors = Invalid(Code("B"), Code("A"), Code("B")).ShouldFailWith("A", "B", "B");

        Assert.AreEqual(["B", "A", "B"], errors.Select(e => e.Code));
    }

        [TestMethod]
        [DataRow("A")]
    [DataRow("A", "B", "C")]
    [DataRow("A", "B", "B")]
    [DataRow("A", "b")]
    [DataRow]
    public void ShouldFailWith_CodesNotExactlyTheSame_ReportsBoth(params string[] codes)
    {
        var message = Fails(() => Invalid(Code("A"), Code("B")).ShouldFailWith(codes)).Message;

        StringAssert.StartsWith($"Atteso un fallimento con esattamente i codici [{string.Join(", ", codes)}], trovato:", message);
        StringAssert.Contains("Error [A] A (tipo Validation)", message);
        StringAssert.Contains("Error [B] B (tipo Validation)", message);
    }

    [TestMethod]
    public void Maybe_MatchingState_Passes()
    {
        Assert.AreEqual("x", Maybe<string>.Some("x").ShouldBeSome());
        Maybe<int>.None().ShouldBeNone();
        default(Maybe<int>).ShouldBeNone();
    }

    [TestMethod]
    public void Maybe_OppositeState_ReportsWhatWasFound()
    {
        Assert.AreEqual("Atteso un valore (Some), trovato None.", Fails(() => Maybe<int>.None().ShouldBeSome()).Message);
        Assert.AreEqual("Atteso None, trovato il valore 0.", Fails(() => Maybe<int>.Some(0).ShouldBeNone()).Message);
    }

    private static RailwayAssertionException Fails(Action assertion) => Assert.ThrowsException<RailwayAssertionException>(assertion);

    private static Error Code(string code) => Error.Validation(code, code);

    private static ValidationResult<int> Invalid(params Error[] errors) => ValidationResult<int>.Failure(errors);

    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);
}
