namespace Railway.Core;

/// <summary>
/// Categoria dell'errore. Usata da Railway.AspNetCore per scegliere lo status code HTTP corretto,
/// ma resta utile anche fuori da contesti HTTP (es. logging, retry policy).
/// </summary>
public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Unauthorized = 4,
    Unexpected = 5,
    Forbidden = 6,
}
