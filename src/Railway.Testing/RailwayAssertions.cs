using System.Diagnostics;
using Railway.Core;
using Railway.Validation;

namespace Railway.Testing;

/// <summary>
/// Asserzioni su Result, ValidationResult e Maybe. Se falliscono lanciano
/// <see cref="RailwayAssertionException"/> con ciò che era atteso e ciò che è stato trovato; se l'errore
/// trovato è un <see cref="ExceptionError"/>, la sua eccezione è in <see cref="Exception.InnerException"/>.
/// </summary>
[StackTraceHidden]
public static class RailwayAssertions
{
    /// <summary>Verifica che il risultato sia un successo e ne ritorna il valore.</summary>
    public static T ShouldBeSuccess<T>(this Result<T> result) =>
        result.IsSuccess ? result.Value : throw FoundErrors("un successo", [result.Error]);

    /// <inheritdoc cref="ShouldBeSuccess{T}(Result{T})"/>
    public static T ShouldBeSuccess<T>(this ValidationResult<T> result) =>
        result.IsSuccess ? result.Value : throw FoundErrors("un successo", result.Errors);

    /// <summary>
    /// Verifica che il risultato sia un fallimento e ne ritorna l'errore. Per un errore derivato:
    /// <c>result.ShouldFail().ShouldBe&lt;InsufficientFunds&gt;()</c>.
    /// Un risultato mai inizializzato (<c>default</c>) non passa: nasconderebbe un mock non configurato.
    /// </summary>
    public static Error ShouldFail<T>(this Result<T> result)
    {
        if (result.IsSuccess)
            throw FoundSuccess("un fallimento", result.Value);

        return result.Error == Error.None ? throw FoundErrors("un fallimento", [result.Error]) : result.Error;
    }

    /// <summary>Verifica che il risultato sia un fallimento con il codice <paramref name="code"/> e ne ritorna l'errore.</summary>
    public static Error ShouldFailWith<T>(this Result<T> result, string code)
    {
        var expected = $"un fallimento con codice [{code}]";
        if (result.IsSuccess)
            throw FoundSuccess(expected, result.Value);

        return result.Error.Code == code ? result.Error : throw FoundErrors(expected, [result.Error]);
    }

    /// <summary>
    /// Verifica che i codici falliti siano esattamente <paramref name="codes"/>, in qualsiasi ordine e
    /// contando i duplicati, e ritorna gli errori nell'ordine originale.
    /// </summary>
    public static IReadOnlyList<Error> ShouldFailWith<T>(this ValidationResult<T> result, params string[] codes)
    {
        var expected = $"un fallimento con esattamente i codici [{string.Join(", ", codes)}]";
        if (result.IsSuccess)
            throw FoundSuccess(expected, result.Value);

        return result.Errors.Select(e => e.Code).Order(StringComparer.Ordinal).SequenceEqual(codes.Order(StringComparer.Ordinal))
            ? result.Errors
            : throw FoundErrors(expected, result.Errors);
    }

    /// <summary>Verifica che l'errore sia di tipo <typeparamref name="TError"/>, o derivato, e lo ritorna tipizzato.</summary>
    public static TError ShouldBe<TError>(this Error error) where TError : Error =>
        error as TError ?? throw FoundErrors($"un errore di tipo {typeof(TError).Name}", [error]);

    /// <summary>Verifica che il Maybe contenga un valore e lo ritorna.</summary>
    public static T ShouldBeSome<T>(this Maybe<T> maybe) =>
        maybe.HasValue ? maybe.Value : throw new RailwayAssertionException("Atteso un valore (Some), trovato None.");

    /// <summary>Verifica che il Maybe sia vuoto.</summary>
    public static void ShouldBeNone<T>(this Maybe<T> maybe)
    {
        if (maybe.HasValue)
            throw new RailwayAssertionException($"Atteso None, trovato il valore {Describe(maybe.Value)}.");
    }

    private static RailwayAssertionException FoundSuccess<T>(string expected, T value) =>
        new($"Atteso {expected}, trovato un successo con valore {Describe(value)}.");

    private static RailwayAssertionException FoundErrors(string expected, IReadOnlyList<Error> errors) =>
        new($"Atteso {expected}, trovato:{string.Concat(errors.Select(e => $"{Environment.NewLine}  - {Describe(e)}"))}",
            errors.OfType<ExceptionError>().FirstOrDefault()?.Exception);

    // Error.None arriva da un default(Result<T>): nei test è quasi sempre un mock non configurato.
    private static string Describe(Error error) =>
        $"{error.GetType().Name} [{error.Code}] {error.Message} (tipo {error.Type}{(error.Field is null ? "" : $", campo {error.Field}")})"
        + (error == Error.None ? ": risultato mai inizializzato (default), es. un mock non configurato" : "");

    private static string Describe<T>(T value) => value switch
    {
        null => "null",
        string text => $"\"{text}\"",
        _ => $"{value}",
    };
}
