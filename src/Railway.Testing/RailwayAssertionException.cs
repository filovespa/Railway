namespace Railway.Testing;

/// <summary>
/// Asserzione di Railway.Testing fallita. Non dipende da un framework di test: xUnit, NUnit e MSTest
/// segnano come fallito un test che lancia un'eccezione qualsiasi.
/// </summary>
public sealed class RailwayAssertionException : Exception
{
    internal RailwayAssertionException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
