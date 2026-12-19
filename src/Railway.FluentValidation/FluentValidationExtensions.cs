using FluentValidation;
using FluentValidation.Results;
using Railway.Core;
using Railway.Validation;

namespace Railway.FluentValidation;

/// <summary>
/// Porta l'esito di FluentValidation dentro Railway come <see cref="ValidationResult{T}"/>, pronto per
/// <see cref="Check"/>.Combine e Map. Ogni <see cref="ValidationFailure"/> diventa un <see cref="Error"/> di tipo
/// Validation: ErrorCode in Code ("Validation" se manca), ErrorMessage in Message, PropertyName in Field
/// (null se l'errore riguarda l'intero modello).
/// </summary>
public static class FluentValidationExtensions
{
    /// <summary>
    /// Converte un esito già calcolato, utile anche con i RuleSet. Il successo segue IsValid di FluentValidation:
    /// ogni errore conta come fallimento qualunque sia la sua Severity, anche Warning e Info.
    /// </summary>
    // global:: perché qui FluentValidation da solo indica Railway.FluentValidation.
    public static ValidationResult<T> ToValidationResult<T>(
        this global::FluentValidation.Results.ValidationResult result, T value) =>
        result.IsValid
            ? ValidationResult<T>.Success(value)
            : ValidationResult<T>.Failure([.. result.Errors.Select(ToError)]);

    /// <summary>
    /// Valida <paramref name="value"/> e converte l'esito come <see cref="ToValidationResult"/>. Se FluentValidation
    /// o una regola lancia un'eccezione, l'esito è un Failure con il solo <see cref="ExceptionError"/>: succede anche
    /// con <paramref name="value"/> null, a meno che il validator non lo gestisca in PreValidate, e con regole
    /// asincrone, che richiedono <see cref="ValidateToResultAsync"/>.
    /// </summary>
    public static ValidationResult<T> ValidateToResult<T>(this IValidator<T> validator, T value) =>
        Result.Try(() => validator.Validate(value))
            .Match(result => result.ToValidationResult(value), ValidationResult<T>.Failure);

    /// <summary>
    /// Come <see cref="ValidateToResult"/>, ma esegue anche le regole asincrone. Un annullamento si propaga come
    /// eccezione, un timeout diventa un Failure.
    /// </summary>
    public static Task<ValidationResult<T>> ValidateToResultAsync<T>(
        this IValidator<T> validator, T value, CancellationToken cancellationToken = default) =>
        Result.TryAsync(() => validator.ValidateAsync(value, cancellationToken))
            .MatchAsync(result => result.ToValidationResult(value), ValidationResult<T>.Failure);

    // I ValidationFailure creati a mano (es. AddFailure in una regola Custom) possono non avere codice o messaggio.
    private static Error ToError(ValidationFailure failure) =>
        Error.Validation(
            string.IsNullOrEmpty(failure.ErrorCode) ? "Validation" : failure.ErrorCode,
            failure.ErrorMessage ?? string.Empty,
            string.IsNullOrEmpty(failure.PropertyName) ? null : failure.PropertyName);
}
