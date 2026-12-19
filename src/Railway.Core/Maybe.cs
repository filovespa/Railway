namespace Railway.Core;

/// <summary>
/// Rappresenta un valore opzionale senza affidarsi a null. Complementa <see cref="Result{T}"/>:
/// usa Maybe dove l'assenza non è di per sé un errore, e converti a Result nel punto in cui
/// l'assenza deve diventare un Error (vedi <see cref="MaybeExtensions.ToResult{T}"/>).
/// </summary>
public readonly record struct Maybe<T>
{
    private readonly T _value;

    public bool HasValue { get; }
    public bool HasNoValue => !HasValue;

    public T Value => HasValue
        ? _value
        : throw new InvalidOperationException("Cannot access Value of an empty Maybe.");

    private Maybe(bool hasValue, T value)
    {
        HasValue = hasValue;
        _value = value;
    }

    /// <exception cref="ArgumentNullException"><paramref name="value"/> è null: usa <see cref="FromNullable"/>.</exception>
    public static Maybe<T> Some(T value) =>
        value is null ? throw new ArgumentNullException(nameof(value)) : new(true, value);

    public static Maybe<T> None() => new(false, default!);

    public static Maybe<T> FromNullable(T? value) => value is null ? None() : Some(value);

    public override string ToString() => HasValue ? $"Some({_value})" : "None";
}

/// <summary>Factory con tipo inferito. Gestisce anche i value type: <c>int?</c> diventa <c>Maybe&lt;int&gt;</c>.</summary>
public static class Maybe
{
    public static Maybe<T> FromNullable<T>(T? value) where T : class => Maybe<T>.FromNullable(value);

    public static Maybe<T> FromNullable<T>(T? value) where T : struct =>
        value.HasValue ? Maybe<T>.Some(value.Value) : Maybe<T>.None();
}
