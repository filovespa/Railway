using System.Text.Json;
using System.Text.Json.Serialization;
using Railway.Core;

namespace Railway.Json;

// Generato in compilazione: gli errori funzionano anche nelle app senza reflection.
[JsonSerializable(typeof(Error))]
internal sealed partial class ErrorJsonContext : JsonSerializerContext;

internal static class ErrorJson
{
    /// <summary>Formato fisso dell'errore, indipendente dalle opzioni di chi chiama. Codice e messaggio sono obbligatori.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        TypeInfoResolver = ErrorJsonContext.Default,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new ErrorTypeConverter() },
    };

    // JsonStringEnumConverter legge anche gli elenchi: "Validation, NotFound" diventerebbe Conflict (1 | 2).
    private sealed class ErrorTypeConverter : JsonConverter<ErrorType>
    {
        public override ErrorType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.GetString() is { } name && Enum.IsDefined(typeof(ErrorType), name)
                ? Enum.Parse<ErrorType>(name)
                : throw new JsonException("Unknown error type.");

        public override void Write(Utf8JsonWriter writer, ErrorType value, JsonSerializerOptions options) =>
            writer.WriteStringValue(Enum.GetName(value) ?? throw new JsonException($"Unknown error type {value}."));
    }
}
