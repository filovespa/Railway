using System.Text.Json;
using System.Text.Json.Serialization;
using Railway.Core;

namespace Railway.Json;

internal sealed class ResultConverter<T> : JsonConverter<Result<T>>
{
    public override Result<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("A Result must be a JSON object.");

        bool? isSuccess = null;
        // Copie del reader: value ed error si leggono solo alla fine, quando isSuccess è noto.
        Utf8JsonReader value = default;
        Utf8JsonReader error = default;

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();

            if (name == "isSuccess")
                isSuccess = reader.GetBoolean();
            else if (name == "value")
                value = reader;
            else if (name == "error")
                error = reader;

            // TrySkip e non Skip, che lancia se il JSON arriva a blocchi da uno stream.
            reader.TrySkip();
        }

        var hasValue = value.TokenType != JsonTokenType.None;
        var hasError = error.TokenType is not (JsonTokenType.None or JsonTokenType.Null);

        return (isSuccess, hasValue, hasError) switch
        {
            (true, true, false) => Result<T>.Success(JsonSerializer.Deserialize<T>(ref value, options)!),
            (false, _, true) => Result<T>.Failure(JsonSerializer.Deserialize<Error>(ref error, ErrorJson.Options)!),
            _ => throw new JsonException("A Result needs isSuccess true with a value, or isSuccess false with an error."),
        };
    }

    public override void Write(Utf8JsonWriter writer, Result<T> value, JsonSerializerOptions options)
    {
        if (value is { IsFailure: true, Error: { Code: null } or { Message: null } })
            throw new JsonException("An error without code or message could not be read back.");

        writer.WriteStartObject();
        writer.WriteBoolean("isSuccess", value.IsSuccess);

        if (value.IsSuccess)
        {
            writer.WritePropertyName("value");
            JsonSerializer.Serialize(writer, value.Value, options);
        }
        else
        {
            writer.WritePropertyName("error");
            // Conta il tipo statico, Error: i dati degli errori derivati, es. l'eccezione, restano fuori.
            JsonSerializer.Serialize(writer, value.Error, ErrorJson.Options);
        }

        writer.WriteEndObject();
    }
}
