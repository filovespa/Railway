using System.Text.Json;
using System.Text.Json.Serialization;
using Railway.Core;

namespace Railway.Json;

internal sealed class MaybeConverter<T> : JsonConverter<Maybe<T>>
{
    public override Maybe<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType != JsonTokenType.Null && JsonSerializer.Deserialize<T>(ref reader, options) is { } value
            ? Maybe<T>.Some(value)
            : Maybe<T>.None();

    public override void Write(Utf8JsonWriter writer, Maybe<T> value, JsonSerializerOptions options)
    {
        if (value.HasValue)
            JsonSerializer.Serialize(writer, value.Value, options);
        else
            writer.WriteNullValue();
    }
}
