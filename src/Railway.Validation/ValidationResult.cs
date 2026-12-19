using Railway.Core;

namespace Railway.Validation;

/// <summary>
/// Esito di una validazione aggregata: un Success con il valore validato, oppure un Failure
/// con OGNI regola che è fallita (non solo la prima). Va costruito tramite <see cref="Validator{T}"/>,
/// non direttamente. <c>default</c> è un Failure con il solo <see cref="Error.None"/>, come per
/// <see cref="Result{T}"/>: <see cref="Errors"/> non è mai vuoto.
/// </summary>
public readonly struct ValidationResult<T>
{
    private readonly T _value;
    private readonly IReadOnlyList<Error>? _errors;

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;

    public T Value => IsSuccess
        ? _value
        : throw new InvalidOperationException("Cannot access Value of a failed ValidationResult.");

    public IReadOnlyList<Error> Errors => IsFailure
        ? _errors ?? new[] { Error.None }
        : throw new InvalidOperationException("Cannot access Errors of a successful ValidationResult.");

    internal ValidationResult(bool isSuccess, T value, IReadOnlyList<Error> errors)
    {
        IsSuccess = isSuccess;
        _value = value;
        _errors = errors;
    }

    public static ValidationResult<T> Success(T value) => new(true, value, Array.Empty<Error>());

    /// <exception cref="ArgumentException"><paramref name="errors"/> è vuoto o contiene null.</exception>
    public static ValidationResult<T> Failure(IReadOnlyList<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count == 0 || errors.Contains(null!))
            throw new ArgumentException("A failed ValidationResult needs at least one error, and none can be null.", nameof(errors));
        return new(false, default!, errors.ToArray());
    }

    public static ValidationResult<T> Failure(Error error) => Failure(new[] { error });
}

/// <summary>Combina ValidationResult indipendenti in uno solo, unendo tutti gli errori.</summary>
// shortcut: massimo 4 valori di tipo diverso, per averne di più si annidano le Combine.
public static class ValidationResult
{
    public static ValidationResult<(T1, T2)> Combine<T1, T2>(
        ValidationResult<T1> first, ValidationResult<T2> second)
    {
        Error[] errors = [.. ErrorsOf(first), .. ErrorsOf(second)];

        return errors.Length == 0
            ? ValidationResult<(T1, T2)>.Success((first.Value, second.Value))
            : ValidationResult<(T1, T2)>.Failure(errors);
    }

    public static ValidationResult<(T1, T2, T3)> Combine<T1, T2, T3>(
        ValidationResult<T1> first, ValidationResult<T2> second, ValidationResult<T3> third)
    {
        Error[] errors = [.. ErrorsOf(first), .. ErrorsOf(second), .. ErrorsOf(third)];

        return errors.Length == 0
            ? ValidationResult<(T1, T2, T3)>.Success((first.Value, second.Value, third.Value))
            : ValidationResult<(T1, T2, T3)>.Failure(errors);
    }

    public static ValidationResult<(T1, T2, T3, T4)> Combine<T1, T2, T3, T4>(
        ValidationResult<T1> first, ValidationResult<T2> second, ValidationResult<T3> third, ValidationResult<T4> fourth)
    {
        Error[] errors = [.. ErrorsOf(first), .. ErrorsOf(second), .. ErrorsOf(third), .. ErrorsOf(fourth)];

        return errors.Length == 0
            ? ValidationResult<(T1, T2, T3, T4)>.Success((first.Value, second.Value, third.Value, fourth.Value))
            : ValidationResult<(T1, T2, T3, T4)>.Failure(errors);
    }

    public static ValidationResult<Unit> Combine(params ValidationResult<Unit>[] results)
    {
        var errors = results.SelectMany(ErrorsOf).ToArray();

        return errors.Length == 0
            ? ValidationResult<Unit>.Success(Unit.Value)
            : ValidationResult<Unit>.Failure(errors);
    }

    private static IReadOnlyList<Error> ErrorsOf<T>(ValidationResult<T> result) =>
        result.IsFailure ? result.Errors : [];
}
