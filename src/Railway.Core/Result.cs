namespace Railway.Core;

/// <summary>
/// Rappresenta l'esito di un'operazione: un <see cref="Success"/> con un valore di tipo
/// <typeparamref name="T"/>, oppure un <see cref="Failure"/> con un <see cref="Core.Error"/>.
/// Semantica fail-fast: gli operatori concatenati (Ensure/Map/Bind/...) si interrompono al
/// primo fallimento.
/// </summary>
/// <remarks>
/// <see cref="Result{T}"/> è una readonly struct per evitare allocazioni sull'heap nel percorso
/// di successo (il caso più comune). Il valore di default non inizializzato,
/// <c>default(Result&lt;T&gt;)</c>, si comporta come un Failure con
/// <see cref="Core.Error.None"/> — fallisce in modo sicuro invece di comportarsi silenziosamente come un successo.
/// Attenzione: se <typeparamref name="T"/> è <see cref="Error"/>, gli operatori impliciti di
/// conversione diventano ambigui; in quel caso usa i factory method <see cref="Success"/> e
/// <see cref="Failure"/> esplicitamente.
/// </remarks>
public readonly record struct Result<T>
{
    private readonly T _value;
    private readonly Error? _error;

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;

    public T Value => IsSuccess
        ? _value
        : throw new InvalidOperationException(
            $"Cannot access Value of a failed Result. Error: [{Error.Code}] {Error.Message}");

    public Error Error => IsFailure
        ? _error ?? Error.None
        : throw new InvalidOperationException("Cannot access Error of a successful Result.");

    private Result(bool isSuccess, T value, Error? error)
    {
        IsSuccess = isSuccess;
        _value = value;
        _error = error;
    }

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(false, default!, error);
    }

    public override string ToString() =>
        IsSuccess ? $"Success({_value})" : $"Failure([{Error.Code}] {Error.Message})";

    public static implicit operator Result<T>(T value) => Success(value);
    public static implicit operator Result<T>(Error error) => Failure(error);
}

/// <summary>
/// Factory con tipo inferito: <c>Result.Success(x)</c>. Serve anche quando <c>x</c> è di tipo
/// interfaccia, caso in cui C# non applica la conversione implicita.
/// </summary>
public static class Result
{
    public static Result<T> Success<T>(T value) => Result<T>.Success(value);
    public static Result<T> Failure<T>(Error error) => Result<T>.Failure(error);

    /// <summary>
    /// Esegue <paramref name="func"/> e converte un'eccezione in <see cref="ExceptionError"/>; per un
    /// errore specifico usa MapError. Un annullamento non viene catturato, un timeout sì.
    /// </summary>
    public static Result<T> Try<T>(Func<T> func)
    {
        try
        {
            return Success(func());
        }
        catch (Exception exception) when (!IsCancellation(exception))
        {
            return Failure<T>(new ExceptionError(exception));
        }
    }

    /// <inheritdoc cref="Try{T}(Func{T})"/>
    public static Result<Unit> Try(Action action) =>
        Try(() =>
        {
            action();
            return Unit.Value;
        });

    /// <inheritdoc cref="Try{T}(Func{T})"/>
    public static async Task<Result<T>> TryAsync<T>(Func<Task<T>> func)
    {
        try
        {
            return Success(await func());
        }
        catch (Exception exception) when (!IsCancellation(exception))
        {
            return Failure<T>(new ExceptionError(exception));
        }
    }

    /// <inheritdoc cref="Try{T}(Func{T})"/>
    public static Task<Result<Unit>> TryAsync(Func<Task> action) =>
        TryAsync(async () =>
        {
            await action();
            return Unit.Value;
        });

    // HttpClient segnala un timeout come annullamento con TimeoutException all'interno.
    private static bool IsCancellation(Exception exception) =>
        exception is OperationCanceledException { InnerException: not TimeoutException };

    /// <summary>Blocca in compilazione le funzioni async: Try non le attende e non ne vedrebbe le eccezioni.</summary>
    [Obsolete("Usa TryAsync: Try non attende la funzione asincrona.", error: true)]
    public static Result<T> Try<T>(Func<Task<T>> func) =>
        throw new NotSupportedException();

    /// <inheritdoc cref="Try{T}(Func{Task{T}})"/>
    [Obsolete("Usa TryAsync: Try non attende la funzione asincrona.", error: true)]
    public static Result<Unit> Try(Func<Task> action) =>
        throw new NotSupportedException();
}
