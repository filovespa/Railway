using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Railway.Core;
using Railway.Validation;

namespace Railway.AspNetCore;

/// <summary>
/// Mappa i tipi Result/ValidationResult di Railway verso le risposte ASP.NET Core, usando
/// ProblemDetails (RFC 7807) per i fallimenti, con il codice dell'errore nel campo <c>code</c>.
/// Un errore Unexpected non espone il proprio messaggio al client: registralo con TapError.
/// Per una risposta diversa da quella standard usa Match.
/// </summary>
public static class ResultHttpExtensions
{
    // ---- Minimal API (IResult) ----

    public static IResult ToHttpResult<T>(this Result<T> result) =>
        result.IsSuccess ? ToSuccess(result.Value) : ToProblem(result.Error);

    public static IResult ToHttpResult<T>(this ValidationResult<T> result)
    {
        if (result.IsSuccess)
            return ToSuccess(result.Value);

        if (FirstNonValidation(result.Errors) is { } error)
            return ToProblem(error);

        return Results.ValidationProblem(result.Errors
            .GroupBy(KeyOf)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray()));
    }

    private static IResult ToSuccess<T>(T value) =>
        value is Unit ? Results.NoContent() : Results.Ok(value);

    private static IResult ToProblem(Error error) =>
        Results.Problem(detail: DetailOf(error), statusCode: MapStatusCode(error.Type), extensions: ExtensionsOf(error));

    // ---- MVC (IActionResult) ----

    public static IActionResult ToActionResult<T>(this Result<T> result, ControllerBase controller) =>
        result.IsSuccess ? ToSuccess(result.Value, controller) : ToProblem(result.Error, controller);

    public static IActionResult ToActionResult<T>(this ValidationResult<T> result, ControllerBase controller)
    {
        if (result.IsSuccess)
            return ToSuccess(result.Value, controller);

        if (FirstNonValidation(result.Errors) is { } error)
            return ToProblem(error, controller);

        foreach (var validationError in result.Errors)
            controller.ModelState.AddModelError(KeyOf(validationError), validationError.Message);

        return controller.ValidationProblem(controller.ModelState);
    }

    private static IActionResult ToSuccess<T>(T value, ControllerBase controller) =>
        value is Unit ? controller.NoContent() : controller.Ok(value);

    private static IActionResult ToProblem(Error error, ControllerBase controller) =>
        controller.Problem(detail: DetailOf(error), statusCode: MapStatusCode(error.Type), extensions: ExtensionsOf(error));

    // ---- mapping condiviso ----

    private static Error? FirstNonValidation(IReadOnlyList<Error> errors) =>
        errors.FirstOrDefault(e => e.Type != ErrorType.Validation);

    private static string KeyOf(Error error) => error.Field ?? error.Code;

    private static string? DetailOf(Error error) =>
        MapStatusCode(error.Type) == StatusCodes.Status500InternalServerError ? null : error.Message;

    private static Dictionary<string, object?> ExtensionsOf(Error error) => new() { ["code"] = error.Code };

    private static int MapStatusCode(ErrorType type) => type switch
    {
        ErrorType.Failure => StatusCodes.Status422UnprocessableEntity,
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError,
    };
}
