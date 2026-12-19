namespace Railway.Core;

/// <summary>
/// Operatori Railway per <see cref="Result{T}"/>: Ensure (valida), Map (trasforma il valore),
/// Bind (concatena un'altra operazione che ritorna Result), Tap (side-effect), MapError, Match.
/// Ogni operatore ha un overload <c>Task&lt;Result&lt;T&gt;&gt;</c> così le catene async non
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

    // ---- Overload async: permettono di concatenare senza un await esplicito ad ogni passo ----

    public static async Task<Result<T>> EnsureAsync<T>(
        this Task<Result<T>> resultTask, Func<T, bool> predicate, Error error)
    {
        var result = await resultTask.ConfigureAwait(false);
        return result.Ensure(predicate, error);
    }

    public static async Task<Result<TOut>> MapAsync<T, TOut>(
        this Task<Result<T>> resultTask, Func<T, TOut> map)
    {
        var result = await resultTask.ConfigureAwait(false);
        return result.Map(map);
    }

    public static async Task<Result<TOut>> BindAsync<T, TOut>(
        this Task<Result<T>> resultTask, Func<T, Task<Result<TOut>>> bind)
    {
        var result = await resultTask.ConfigureAwait(false);
        return result.IsSuccess
            ? await bind(result.Value).ConfigureAwait(false)
            : Result<TOut>.Failure(result.Error);
    }

    public static async Task<Result<T>> TapAsync<T>(
        this Task<Result<T>> resultTask, Func<T, Task> action)
    {
        var result = await resultTask.ConfigureAwait(false);
        if (result.IsSuccess)
            await action(result.Value).ConfigureAwait(false);
        return result;
    }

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

    public static async Task<TOut> MatchAsync<T, TOut>(
        this Task<Result<T>> resultTask, Func<T, TOut> onSuccess, Func<Error, TOut> onFailure)
    {
        var result = await resultTask.ConfigureAwait(false);
        return result.Match(onSuccess, onFailure);
    }
}
