namespace Railway.Core;

/// <summary>Errore nato da un'eccezione (vedi Result.Try). Conserva l'eccezione originale, utile per i log.</summary>
public sealed record ExceptionError(Exception Exception)
    : Error("Exception", Exception.Message, ErrorType.Unexpected);
