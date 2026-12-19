using Railway.Core;
using Railway.Validation;

namespace Railway.Sample.WebApi;

public sealed record Email
{
    public string Value { get; }

    private Email(string value) => Value = value;

    /// <summary>Aggregato: raccoglie tutte le regole fallite (ma si ferma se manca il valore), utile per restituire un errore completo al client.</summary>
    public static ValidationResult<Email> CreateWithAllErrors(string input) =>
        Validator.For(input)
            .EnsureOrStop(s => !string.IsNullOrWhiteSpace(s), Error.Validation("Email.Empty", "L'email è obbligatoria", "email"))
            .EnsureAll(s => s.Length <= 255, Error.Validation("Email.TooLong", "L'email è troppo lunga", "email"))
            .EnsureAll(s => s.Split('@') is [{ Length: > 0 }, { Length: > 0 }], Error.Validation("Email.Format", "Formato email non valido", "email"))
            .Build()
            .Map(s => new Email(s));
}
