using Railway.Core;
using Railway.Validation;

namespace Railway.Sample.WebApi;

public sealed record Email
{
    public string Value { get; }

    private Email(string value) => Value = value;

    /// <summary>Fail-fast: si ferma alla prima regola che fallisce (come nell'esempio originale del video).</summary>
    public static Result<Email> CreateFailFast(string input) =>
        Result<string>.Success(input)
            .Ensure(s => !string.IsNullOrWhiteSpace(s), Error.Validation("Email.Empty", "L'email è obbligatoria"))
            .Ensure(s => s.Length <= 255, Error.Validation("Email.TooLong", "L'email è troppo lunga"))
            .Ensure(s => s.Split('@') is [{ Length: > 0 }, { Length: > 0 }], Error.Validation("Email.Format", "Formato email non valido"))
            .Map(s => new Email(s));

    /// <summary>Aggregato: raccoglie tutte le regole fallite (ma si ferma se manca il valore), utile per restituire un errore completo al client.</summary>
    public static ValidationResult<Email> CreateWithAllErrors(string input) =>
        Validator.For(input)
            .EnsureOrStop(s => !string.IsNullOrWhiteSpace(s), Error.Validation("Email.Empty", "L'email è obbligatoria"))
            .EnsureAll(s => s.Length <= 255, Error.Validation("Email.TooLong", "L'email è troppo lunga"))
            .EnsureAll(s => s.Split('@') is [{ Length: > 0 }, { Length: > 0 }], Error.Validation("Email.Format", "Formato email non valido"))
            .Build()
            .Map(s => new Email(s));
}
