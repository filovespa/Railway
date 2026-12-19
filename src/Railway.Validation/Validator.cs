using Railway.Core;

namespace Railway.Validation;

/// <summary>
/// Builder che accumula errori di validazione. A differenza di Ensure di Railway.Core
/// (fail-fast), EnsureAll valuta ogni regola contro il valore originale e colleziona
/// ogni errore, così chi chiama ottiene la lista COMPLETA di cosa non va — non solo la prima
/// violazione.
/// </summary>
public readonly struct Validator<T>
{
    private readonly T _value;
    private readonly IReadOnlyList<Error> _errors;
    private readonly bool _stopped;

    private Validator(T value, IReadOnlyList<Error> errors, bool stopped)
    {
        _value = value;
        _errors = errors;
        _stopped = stopped;
    }

    public static Validator<T> For(T value) => new(value, Array.Empty<Error>(), stopped: false);

    public Validator<T> EnsureAll(Func<T, bool> predicate, Error error) =>
        Check(predicate, error, stopOnFailure: false);

    /// <summary>
    /// Come <see cref="EnsureAll"/>, ma se la regola fallisce le successive non vengono valutate.
    /// Serve per le precondizioni, es. non-null prima di regole che leggono il valore.
    /// </summary>
    public Validator<T> EnsureOrStop(Func<T, bool> predicate, Error error) =>
        Check(predicate, error, stopOnFailure: true);

    private Validator<T> Check(Func<T, bool> predicate, Error error, bool stopOnFailure)
    {
        if (_stopped || predicate(_value)) return this;

        var errors = new List<Error>(_errors) { error };
        return new Validator<T>(_value, errors, stopOnFailure);
    }

    public ValidationResult<T> Build() =>
        _errors.Count == 0
            ? ValidationResult<T>.Success(_value)
            : ValidationResult<T>.Failure(_errors);
}

/// <summary>Factory non generica per abilitare l'inferenza del tipo: <c>Validator.For(x)</c> invece di <c>Validator&lt;X&gt;.For(x)</c>.</summary>
public static class Validator
{
    public static Validator<T> For<T>(T value) => Validator<T>.For(value);
}
