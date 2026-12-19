namespace Railway.Core;

/// <summary>
/// Rappresenta un errore strutturato: un codice leggibile da macchina, un messaggio leggibile da
/// umano, e un tipo usato dai consumer (es. Railway.AspNetCore) per mappare la risposta corretta.
/// Si può derivare per aggiungere dati tipizzati:
/// <c>record InsufficientFunds(decimal Missing) : Error("Funds.Insufficient", "Saldo insufficiente")</c>.
/// </summary>
/// <param name="Code">Codice leggibile da macchina.</param>
/// <param name="Message">Messaggio leggibile da umano.</param>
/// <param name="Type">Categoria dell'errore.</param>
/// <param name="Field">Campo di input a cui l'errore si riferisce, se esiste.</param>
public record Error(string Code, string Message, ErrorType Type = ErrorType.Failure, string? Field = null)
{
    /// <summary>Errore di un risultato mai inizializzato (<c>default</c>): è un bug, quindi Unexpected.</summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Unexpected);

    public static Error Failure(string code, string message) => new(code, message, ErrorType.Failure);
    public static Error Validation(string code, string message, string? field = null) => new(code, message, ErrorType.Validation, field);
    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);
    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);
    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized);
    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden);
    public static Error Unexpected(string code, string message) => new(code, message, ErrorType.Unexpected);
}
