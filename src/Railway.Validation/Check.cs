using Railway.Core;

namespace Railway.Validation;

/// <summary>
/// Punto di ingresso della validazione: <c>Check.For(x)</c> apre le regole su un valore,
/// <c>Check.Combine(a, b)</c> unisce risultati indipendenti raccogliendo tutti gli errori.
/// Non si chiama Validator o ValidationResult perché System.ComponentModel.DataAnnotations usa già quei nomi.
/// </summary>
public static class Check
{
    public static Validator<T> For<T>(T value) => new(value, [], stopped: false);

    // shortcut: massimo 4 valori di tipo diverso, per averne di più si annidano le Combine.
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
