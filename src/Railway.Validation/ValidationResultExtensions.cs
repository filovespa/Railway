using Railway.Core;

namespace Railway.Validation;

public static class ValidationResultExtensions
{
    public static ValidationResult<TOut> Map<T, TOut>(this ValidationResult<T> result, Func<T, TOut> map) =>
        result.IsSuccess
            ? ValidationResult<TOut>.Success(map(result.Value))
            : ValidationResult<TOut>.Failure(result.Errors);

    /// <summary>Combina più ValidationResult indipendenti in uno solo, unendo tutti gli errori.</summary>
    public static ValidationResult<Unit> Combine(params ValidationResult<Unit>[] results)
    {
        var errors = new List<Error>();
        foreach (var result in results)
        {
            if (result.IsFailure)
                errors.AddRange(result.Errors);
        }

        return errors.Count == 0
            ? ValidationResult<Unit>.Success(Unit.Value)
            : ValidationResult<Unit>.Failure(errors);
    }

    /// <summary>Converte in un Result fail-fast, mantenendo solo il primo errore se la validazione è fallita.</summary>
    public static Result<T> ToResult<T>(this ValidationResult<T> validation) =>
        validation.IsSuccess
            ? Result<T>.Success(validation.Value)
            : Result<T>.Failure(validation.Errors[0]);
}
