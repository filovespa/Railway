using System.Text.Json;
using System.Text.Json.Serialization;
using Railway.Core;

namespace Railway.Json;

internal sealed class RailwayConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => ConverterFor(typeToConvert) is not null;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(
            ConverterFor(typeToConvert)!.MakeGenericType(typeToConvert.GenericTypeArguments))!;

    private static Type? ConverterFor(Type type)
    {
        var definition = type.IsGenericType ? type.GetGenericTypeDefinition() : null;

        return definition == typeof(Maybe<>) ? typeof(MaybeConverter<>)
            : definition == typeof(Result<>) ? typeof(ResultConverter<>)
            : null;
    }
}
