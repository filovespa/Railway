namespace Railway.Core;

/// <summary>
/// Operatori Railway per <see cref="Result{T}"/>: Ensure (valida), Map (trasforma il valore),
/// Bind (concatena un'altra operazione che ritorna Result), Tap (side-effect), MapError, Match.
/// Le versioni <c>…Async</c> partono da <c>Result&lt;T&gt;</c> (con funzione asincrona) o da
/// <c>Task&lt;Result&lt;T&gt;&gt;</c> (con funzione sincrona o asincrona), così le catene non
/// devono spezzarsi con await intermedi.
/// </summary>
public static class ResultExtensions
{
    public static Result<T> Ensure<T>(this Result<T> result, Func<T, bool> predicate, Error error)
    {
        if (result.IsFailure)
            return result;
        return predicate(result.Value) ? result : Result<T>.Failure(error);
    }

    /// <summary>Come Ensure, ma crea l'errore solo se serve e può usare il valore.</summary>
    public static Result<T> Ensure<T>(this Result<T> result, Func<T, bool> predicate, Func<T, Error> error)
    {
        if (result.IsFailure)
            return result;

        return predicate(result.Value) ? result : Result<T>.Failure(error(result.Value));
    }

    public static Result<TOut> Map<T, TOut>(this Result<T> result, Func<T, TOut> map) =>
        result.IsSuccess ? Result<TOut>.Success(map(result.Value)) : Result<TOut>.Failure(result.Error);

    public static Result<TOut> Bind<T, TOut>(this Result<T> result, Func<T, Result<TOut>> bind) =>
        result.IsSuccess ? bind(result.Value) : Result<TOut>.Failure(result.Error);

    public static Result<T> Tap<T>(this Result<T> result, Action<T> action)
    {
        if (result.IsSuccess)
            action(result.Value);
        return result;
    }

    public static Result<T> TapError<T>(this Result<T> result, Action<Error> action)
    {
        if (result.IsFailure)
            action(result.Error);
        return result;
    }

    /// <summary>Blocca in compilazione le lambda async, che con Action diventerebbero async void.</summary>
    [Obsolete("Usa TapAsync: Tap non attende l'azione asincrona.", error: true)]
    public static Result<T> Tap<T>(this Result<T> result, Func<T, Task> action) =>
        throw new NotSupportedException();

    /// <inheritdoc cref="Tap{T}(Result{T}, Func{T, Task})"/>
    [Obsolete("Usa TapErrorAsync: TapError non attende l'azione asincrona.", error: true)]
    public static Result<T> TapError<T>(this Result<T> result, Func<Error, Task> action) =>
        throw new NotSupportedException();

    public static Result<T> MapError<T>(this Result<T> result, Func<Error, Error> map) =>
        result.IsFailure ? Result<T>.Failure(map(result.Error)) : result;

    public static TOut Match<T, TOut>(this Result<T> result, Func<T, TOut> onSuccess, Func<Error, TOut> onFailure) =>
        result.IsSuccess ? onSuccess(result.Value) : onFailure(result.Error);

    // ---- Da Result<T>, con funzione asincrona ----

    public static Task<Result<T>> EnsureAsync<T>(
        this Result<T> result, Func<T, Task<bool>> predicate, Error error) =>
        result.EnsureAsync(predicate, _ => error);

    public static async Task<Result<T>> EnsureAsync<T>(
        this Result<T> result, Func<T, Task<bool>> predicate, Func<T, Error> error)
    {
        if (result.IsFailure)
            return result;

        return await predicate(result.Value).ConfigureAwait(false) ? result : Result<T>.Failure(error(result.Value));
    }

    public static async Task<Result<TOut>> MapAsync<T, TOut>(this Result<T> result, Func<T, Task<TOut>> map) =>
        result.IsSuccess
            ? Result<TOut>.Success(await map(result.Value).ConfigureAwait(false))
            : Result<TOut>.Failure(result.Error);

    public static async Task<Result<TOut>> BindAsync<T, TOut>(
        this Result<T> result, Func<T, Task<Result<TOut>>> bind) =>
        result.IsSuccess
            ? await bind(result.Value).ConfigureAwait(false)
            : Result<TOut>.Failure(result.Error);

    public static async Task<Result<T>> TapAsync<T>(this Result<T> result, Func<T, Task> action)
    {
        if (result.IsSuccess)
            await action(result.Value).ConfigureAwait(false);

        return result;
    }

    public static async Task<Result<T>> TapErrorAsync<T>(this Result<T> result, Func<Error, Task> action)
    {
        if (result.IsFailure)
            await action(result.Error).ConfigureAwait(false);

        return result;
    }

    public static async Task<Result<T>> MapErrorAsync<T>(this Result<T> result, Func<Error, Task<Error>> map) =>
        result.IsFailure ? Result<T>.Failure(await map(result.Error).ConfigureAwait(false)) : result;

    public static Task<TOut> MatchAsync<T, TOut>(
        this Result<T> result, Func<T, Task<TOut>> onSuccess, Func<Error, Task<TOut>> onFailure) =>
        result.Match(onSuccess, onFailure);

    // ---- Da Task<Result<T>>, con funzione sincrona ----

    public static async Task<Result<T>> EnsureAsync<T>(
        this Task<Result<T>> resultTask, Func<T, bool> predicate, Error error) =>
        (await resultTask.ConfigureAwait(false)).Ensure(predicate, error);

    public static async Task<Result<T>> EnsureAsync<T>(
        this Task<Result<T>> resultTask, Func<T, bool> predicate, Func<T, Error> error) =>
        (await resultTask.ConfigureAwait(false)).Ensure(predicate, error);

    public static async Task<Result<TOut>> MapAsync<T, TOut>(
        this Task<Result<T>> resultTask, Func<T, TOut> map) =>
        (await resultTask.ConfigureAwait(false)).Map(map);

    public static async Task<Result<TOut>> BindAsync<T, TOut>(
        this Task<Result<T>> resultTask, Func<T, Result<TOut>> bind) =>
        (await resultTask.ConfigureAwait(false)).Bind(bind);

    public static async Task<Result<T>> TapAsync<T>(this Task<Result<T>> resultTask, Action<T> action) =>
        (await resultTask.ConfigureAwait(false)).Tap(action);

    public static async Task<Result<T>> TapErrorAsync<T>(this Task<Result<T>> resultTask, Action<Error> action) =>
        (await resultTask.ConfigureAwait(false)).TapError(action);

    public static async Task<Result<T>> MapErrorAsync<T>(
        this Task<Result<T>> resultTask, Func<Error, Error> map) =>
        (await resultTask.ConfigureAwait(false)).MapError(map);

    public static async Task<TOut> MatchAsync<T, TOut>(
        this Task<Result<T>> resultTask, Func<T, TOut> onSuccess, Func<Error, TOut> onFailure) =>
        (await resultTask.ConfigureAwait(false)).Match(onSuccess, onFailure);

    // ---- Da Task<Result<T>>, con funzione asincrona ----

    public static async Task<Result<T>> EnsureAsync<T>(
        this Task<Result<T>> resultTask, Func<T, Task<bool>> predicate, Error error) =>
        await (await resultTask.ConfigureAwait(false)).EnsureAsync(predicate, error).ConfigureAwait(false);

    public static async Task<Result<T>> EnsureAsync<T>(
        this Task<Result<T>> resultTask, Func<T, Task<bool>> predicate, Func<T, Error> error) =>
        await (await resultTask.ConfigureAwait(false)).EnsureAsync(predicate, error).ConfigureAwait(false);

    public static async Task<Result<TOut>> MapAsync<T, TOut>(
        this Task<Result<T>> resultTask, Func<T, Task<TOut>> map) =>
        await (await resultTask.ConfigureAwait(false)).MapAsync(map).ConfigureAwait(false);

    public static async Task<Result<TOut>> BindAsync<T, TOut>(
        this Task<Result<T>> resultTask, Func<T, Task<Result<TOut>>> bind) =>
        await (await resultTask.ConfigureAwait(false)).BindAsync(bind).ConfigureAwait(false);

    public static async Task<Result<T>> TapAsync<T>(this Task<Result<T>> resultTask, Func<T, Task> action) =>
        await (await resultTask.ConfigureAwait(false)).TapAsync(action).ConfigureAwait(false);

    public static async Task<Result<T>> TapErrorAsync<T>(
        this Task<Result<T>> resultTask, Func<Error, Task> action) =>
        await (await resultTask.ConfigureAwait(false)).TapErrorAsync(action).ConfigureAwait(false);

    public static async Task<Result<T>> MapErrorAsync<T>(
        this Task<Result<T>> resultTask, Func<Error, Task<Error>> map) =>
        await (await resultTask.ConfigureAwait(false)).MapErrorAsync(map).ConfigureAwait(false);

    public static async Task<TOut> MatchAsync<T, TOut>(
        this Task<Result<T>> resultTask, Func<T, Task<TOut>> onSuccess, Func<Error, Task<TOut>> onFailure) =>
        await (await resultTask.ConfigureAwait(false)).MatchAsync(onSuccess, onFailure).ConfigureAwait(false);
}
