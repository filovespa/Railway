namespace Railway.Core;

/// <summary>
/// Rappresenta un errore strutturato: un codice leggibile da macchina, un messaggio leggibile da
/// umano, e un tipo usato dai consumer (es. Railway.AspNetCore) per mappare la risposta corretta.
/// </summary>
public readonly record struct Error(string Code, string Message, ErrorType Type = ErrorType.Failure)
{
    /// <summary>Rappresenta "nessun errore". Usato internamente come valore di default per un Result riuscito.</summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    public static Error Failure(string code, string message) => new(code, message, ErrorType.Failure);
    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);
    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);
    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);
    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized);
    public static Error Unexpected(string code, string message) => new(code, message, ErrorType.Unexpected);
}
