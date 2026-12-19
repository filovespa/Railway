using Railway.Core;

namespace Railway.Validation;

/// <summary>
/// Esito di una validazione aggregata: un Success con il valore validato, oppure un Failure
/// con OGNI regola che è fallita (non solo la prima). Va costruito tramite <see cref="Validator{T}"/>,
/// non direttamente.
/// </summary>
public readonly struct ValidationResult<T>
{
    private readonly T _value;
    private readonly IReadOnlyList<Error> _errors;

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;

    public T Value => IsSuccess
        ? _value
        : throw new InvalidOperationException("Cannot access Value of a failed ValidationResult.");

    public IReadOnlyList<Error> Errors => IsFailure
        ? _errors
        : throw new InvalidOperationException("Cannot access Errors of a successful ValidationResult.");

    internal ValidationResult(bool isSuccess, T value, IReadOnlyList<Error> errors)
    {
        IsSuccess = isSuccess;
        _value = value;
        _errors = errors;
    }

    public static ValidationResult<T> Success(T value) => new(true, value, Array.Empty<Error>());
    public static ValidationResult<T> Failure(IReadOnlyList<Error> errors) => new(false, default!, errors);
    public static ValidationResult<T> Failure(Error error) => Failure(new[] { error });
}
