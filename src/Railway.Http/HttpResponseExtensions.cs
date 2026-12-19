using System.Text.Json;
using Railway.Core;
using Railway.Validation;

namespace Railway.Http;

/// <summary>
/// Legge la risposta di HttpClient come Result/ValidationResult, con qualsiasi verbo:
/// <c>await client.GetAsync("/members/1").ReadResultAsync&lt;Member&gt;()</c>.
/// È l'inverso di Railway.AspNetCore, ma funziona anche con le altre API: senza ProblemDetails l'errore
/// nasce dallo status code. Errori di rete, timeout e JSON non valido diventano un <see cref="ExceptionError"/>.
/// </summary>
public static class HttpResponseExtensions
{
    /// <summary>
    /// Come <see cref="ReadValidationResultAsync{T}"/>, ma di più errori di validazione tiene solo il primo.
    /// </summary>
    /// <inheritdoc cref="ReadValidationResultAsync{T}"/>
    public static async Task<Result<T>> ReadResultAsync<T>(
        this Task<HttpResponseMessage> response,
        JsonSerializerOptions? options = null,
        CancellationToken cancellationToken = default) =>
        (await response.ReadValidationResultAsync<T>(options, cancellationToken)).ToResult();

    /// <summary>
    /// Legge il valore, o tutti gli errori. Con <see cref="Unit"/> basta uno status 2xx e il corpo è ignorato;
    /// con un altro tipo, un corpo vuoto o letto come <c>null</c> è il fallimento <c>Http.EmptyBody</c>.
    /// </summary>
    /// <remarks>
    /// Di più errori di validazione tornano messaggio e campo, ma non il codice, che Railway.AspNetCore non invia:
    /// al suo posto c'è <c>Http.&lt;status&gt;</c>.
    /// Per leggere un Maybe o un Result servono opzioni con AddRailway di Railway.Json: senza, un Maybe è sempre None.
    /// </remarks>
    /// <param name="response">La richiesta in corso. La risposta viene sempre rilasciata.</param>
    /// <param name="options">Opzioni per il valore; se assenti, <see cref="JsonSerializerOptions.Web"/>.</param>
    /// <param name="cancellationToken">Annulla la lettura del corpo, che con ResponseHeadersRead non rientra nel Timeout di HttpClient; per annullare l'invio passalo anche alla richiesta.</param>
    public static Task<ValidationResult<T>> ReadValidationResultAsync<T>(
        this Task<HttpResponseMessage> response,
        JsonSerializerOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Result.TryAsync(async () =>
        {
            using var message = await response;
            // Un corpo già in memoria si legge senza guardare il token.
            cancellationToken.ThrowIfCancellationRequested();

            return message.IsSuccessStatusCode
                ? await ReadValueAsync<T>(message, options, cancellationToken)
                : ValidationResult<T>.Failure(await ReadErrorsAsync(message, cancellationToken));
        })
        .MatchAsync(result => result, error => ValidationResult<T>.Failure(error));

    private static async Task<ValidationResult<T>> ReadValueAsync<T>(
        HttpResponseMessage message, JsonSerializerOptions? options, CancellationToken cancellationToken)
    {
        if (typeof(T) == typeof(Unit))
            return ValidationResult<T>.Success(default!);

        // shortcut: il corpo passa da una stringa, usare lo stream se servono risposte di molti MB.
        var body = await message.Content.ReadAsStringAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(body)
            || JsonSerializer.Deserialize<T>(body, options ?? JsonSerializerOptions.Web) is not { } value)
            return ValidationResult<T>.Failure(Error.Unexpected("Http.EmptyBody", "The response body is empty or null."));

        return ValidationResult<T>.Success(value);
    }

    private static async Task<Error[]> ReadErrorsAsync(HttpResponseMessage message, CancellationToken cancellationToken)
    {
        var status = (int)message.StatusCode;
        var reason = string.IsNullOrEmpty(message.ReasonPhrase) ? $"HTTP {status}" : message.ReasonPhrase;
        var fallback = new Error($"Http.{status}", reason, MapErrorType(status));

        try
        {
            var body = JsonElement.Parse(await message.Content.ReadAsStringAsync(cancellationToken));
            var error = fallback with
            {
                Code = TextOf(body, "code") ?? fallback.Code,
                Message = TextOf(body, "detail") ?? TextOf(body, "title") ?? fallback.Message,
                Field = TextOf(body, "field"),
            };

            // Altre API usano 422 per la validazione; con gli altri status conta il tipo dato dallo status.
            var validationErrors = status is 400 or 422 ? ValidationErrorsOf(body, error.Code) : [];

            return validationErrors.Length > 0 ? validationErrors : [error];
        }
        // InvalidOperationException: JSON che non è un oggetto, charset sconosciuto o testo non decodificabile.
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return [fallback];
        }
    }

    // La chiave è "Field ?? Code" e il codice originale è perso: meglio Http.<status> che un campo spacciato per codice.
    private static Error[] ValidationErrorsOf(JsonElement body, string code) =>
        body.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object
            ? errors.EnumerateObject()
                .Where(field => field.Value.ValueKind == JsonValueKind.Array)
                .SelectMany(field => field.Value.EnumerateArray()
                    .Where(text => text.ValueKind == JsonValueKind.String)
                    .Select(text => Error.Validation(code, text.GetString()!, field.Name)))
                .ToArray()
            : [];

    private static string? TextOf(JsonElement body, string name) =>
        body.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    private static ErrorType MapErrorType(int status) => status switch
    {
        422 => ErrorType.Failure,
        400 => ErrorType.Validation,
        401 => ErrorType.Unauthorized,
        403 => ErrorType.Forbidden,
        404 => ErrorType.NotFound,
        409 => ErrorType.Conflict,
        _ => ErrorType.Unexpected,
    };
}
