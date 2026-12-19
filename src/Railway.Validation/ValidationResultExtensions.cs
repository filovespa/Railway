using Railway.Core;

namespace Railway.Validation;

public static class ValidationResultExtensions
{
    public static ValidationResult<TOut> Map<T, TOut>(this ValidationResult<T> result, Func<T, TOut> map) =>
        result.IsSuccess
            ? ValidationResult<TOut>.Success(map(result.Value))
            : ValidationResult<TOut>.Failure(result.Errors);

    /// <summary>Versioni per il risultato di Combine: <c>Check.Combine(email, name).Map((e, n) =&gt; new Member(e, n))</c>.</summary>
    public static ValidationResult<TOut> Map<T1, T2, TOut>(
        this ValidationResult<(T1, T2)> result, Func<T1, T2, TOut> map) =>
        result.Map(v => map(v.Item1, v.Item2));

    /// <inheritdoc cref="Map{T1, T2, TOut}"/>
    public static ValidationResult<TOut> Map<T1, T2, T3, TOut>(
        this ValidationResult<(T1, T2, T3)> result, Func<T1, T2, T3, TOut> map) =>
        result.Map(v => map(v.Item1, v.Item2, v.Item3));

    /// <inheritdoc cref="Map{T1, T2, TOut}"/>
    public static ValidationResult<TOut> Map<T1, T2, T3, T4, TOut>(
        this ValidationResult<(T1, T2, T3, T4)> result, Func<T1, T2, T3, T4, TOut> map) =>
        result.Map(v => map(v.Item1, v.Item2, v.Item3, v.Item4));

    /// <summary>Converte in un Result fail-fast, mantenendo solo il primo errore se la validazione è fallita.</summary>
    public static Result<T> ToResult<T>(this ValidationResult<T> validation) =>
        validation.IsSuccess
            ? Result<T>.Success(validation.Value)
            : Result<T>.Failure(validation.Errors[0]);
}
