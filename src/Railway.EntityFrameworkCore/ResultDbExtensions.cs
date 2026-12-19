using Microsoft.EntityFrameworkCore;
using Railway.Core;

namespace Railway.EntityFrameworkCore;

/// <summary>Porta in <see cref="Result{T}"/> i due esiti attesi di Entity Framework Core: riga non trovata e salvataggio concorrente.</summary>
public static class ResultDbExtensions
{
    /// <summary>
    /// Ritorna la prima riga, oppure <paramref name="error"/> se non ce n'è nessuna:
    /// <c>db.Members.Where(m =&gt; m.Id == id).FirstOrErrorAsync(Error.NotFound("Member.NotFound", "Membro non trovato"))</c>.
    /// </summary>
    /// <remarks>
    /// Conta solo se la riga esiste, non il suo valore: una proiezione che vale 0 o null è un successo
    /// che contiene 0 o null. Se null deve valere come assente, escludilo prima con Where.
    /// Gli errori del database (connessione interrotta, query non traducibile) restano eccezioni: sono
    /// guasti o bug, non righe mancanti.
    /// </remarks>
    public static async Task<Result<T>> FirstOrErrorAsync<T>(
        this IQueryable<T> query, Error error, CancellationToken cancellationToken = default)
    {
        // L'involucro distingue "nessuna riga" da una riga che vale default(T).
        var row = await query.Select(value => new { Value = value }).FirstOrDefaultAsync(cancellationToken);

        return row is null ? Result.Failure<T>(error) : Result.Success(row.Value);
    }

    /// <summary>
    /// Salva e ritorna il numero di righe scritte. Se un'altra operazione ha modificato o eliminato una riga
    /// nel frattempo, l'errore è di tipo Conflict con codice <c>Db.Concurrency</c>; ogni altra eccezione
    /// diventa un normale <see cref="ExceptionError"/>. In entrambi i casi l'eccezione originale resta in
    /// <see cref="ExceptionError.Exception"/>. Un annullamento si propaga come eccezione.
    /// </summary>
    /// <remarks>
    /// La violazione di un vincolo unique si riconosce solo dal provider: usa MapErrorAsync, es. con PostgreSQL:
    /// <code>
    /// await db.SaveChangesResultAsync()
    ///     .MapErrorAsync(error =&gt; error is ExceptionError
    ///         { Exception: DbUpdateException { InnerException: PostgresException { SqlState: "23505" } } }
    ///             ? Error.Conflict("Member.EmailTaken", "Email già registrata")
    ///             : error);
    /// </code>
    /// </remarks>
    public static Task<Result<int>> SaveChangesResultAsync(
        this DbContext context, CancellationToken cancellationToken = default) =>
        Result.TryAsync(() => context.SaveChangesAsync(cancellationToken))
            .MapErrorAsync(error => error switch
            {
                ExceptionError { Exception: DbUpdateConcurrencyException } => error with
                {
                    Code = "Db.Concurrency",
                    Message = "The record was changed or deleted by someone else. Reload it and try again.",
                    Type = ErrorType.Conflict,
                },
                // Alcuni provider (es. SQL Server) segnalano l'annullamento con una propria eccezione, non con OperationCanceledException.
                ExceptionError { Exception: var exception } when cancellationToken.IsCancellationRequested =>
                    throw new OperationCanceledException(exception.Message, exception, cancellationToken),
                _ => error,
            });
}
