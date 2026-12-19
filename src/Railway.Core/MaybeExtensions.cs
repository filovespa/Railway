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
}
