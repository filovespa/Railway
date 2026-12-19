using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Railway.Core;
using Railway.Validation;

namespace Railway.AspNetCore;

/// <summary>
/// Mappa i tipi Result/ValidationResult di Railway verso le risposte ASP.NET Core, usando
/// ProblemDetails (RFC 7807) per i fallimenti.
/// </summary>
public static class ResultHttpExtensions
{
    // ---- Minimal API (IResult) ----

    public static IResult ToHttpResult<T>(this Result<T> result) =>
        result.IsSuccess
            ? Results.Ok(result.Value)
            : ToProblem(result.Error);

    public static IResult ToHttpResult<T>(this ValidationResult<T> result)
    {
        if (result.IsSuccess) return Results.Ok(result.Value);

        var errorsByCode = result.Errors
            .GroupBy(e => e.Code)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray());

        return Results.ValidationProblem(errorsByCode);
    }

    // ---- MVC (IActionResult) ----

    public static IActionResult ToActionResult<T>(this Result<T> result, ControllerBase controller) =>
        result.IsSuccess
            ? controller.Ok(result.Value)
            : controller.Problem(
                detail: result.Error.Message,
                statusCode: MapStatusCode(result.Error.Type),
                title: result.Error.Code);

    public static IActionResult ToActionResult<T>(this ValidationResult<T> result, ControllerBase controller)
    {
        if (result.IsSuccess) return controller.Ok(result.Value);

        foreach (var error in result.Errors)
        {
            controller.ModelState.AddModelError(error.Code, error.Message);
        }

        return controller.ValidationProblem(controller.ModelState);
    }

    // ---- mapping condiviso ----

    private static IResult ToProblem(Error error) =>
        Results.Problem(detail: error.Message, statusCode: MapStatusCode(error.Type), title: error.Code);

    private static int MapStatusCode(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Unexpected => StatusCodes.Status500InternalServerError,
        _ => StatusCodes.Status500InternalServerError,
    };
}
