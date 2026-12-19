namespace Railway.Core;

public static class MaybeExtensions
{
    public static Result<T> ToResult<T>(this Maybe<T> maybe, Error error) =>
        maybe.HasValue ? Result<T>.Success(maybe.Value) : Result<T>.Failure(error);

    /// <summary>Trasforma il valore; se <paramref name="map"/> ritorna null il risultato è None.</summary>
    public static Maybe<TOut> Map<T, TOut>(this Maybe<T> maybe, Func<T, TOut> map) =>
        maybe.HasValue ? Maybe<TOut>.FromNullable(map(maybe.Value)) : Maybe<TOut>.None();

    public static Maybe<T> Where<T>(this Maybe<T> maybe, Func<T, bool> predicate) =>
        maybe.HasValue && predicate(maybe.Value) ? maybe : Maybe<T>.None();

    public static Maybe<TOut> Bind<T, TOut>(this Maybe<T> maybe, Func<T, Maybe<TOut>> bind) =>
        maybe.HasValue ? bind(maybe.Value) : Maybe<TOut>.None();

    public static TOut Match<T, TOut>(this Maybe<T> maybe, Func<T, TOut> onSome, Func<TOut> onNone) =>
        maybe.HasValue ? onSome(maybe.Value) : onNone();

    public static T GetValueOrDefault<T>(this Maybe<T> maybe, T defaultValue) =>
        maybe.HasValue ? maybe.Value : defaultValue;

    /// <summary>Se manca il valore prova <paramref name="alternative"/>, altrimenti non la valuta.</summary>
    public static Maybe<T> Or<T>(this Maybe<T> maybe, Func<Maybe<T>> alternative) =>
        maybe.HasValue ? maybe : alternative();
}
