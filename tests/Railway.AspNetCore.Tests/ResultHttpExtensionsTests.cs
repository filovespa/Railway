using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Railway.AspNetCore;
using Railway.Core;
using Railway.Validation;
using Xunit;

namespace Railway.AspNetCore.Tests;

/// <summary>Ogni caso esegue davvero la risposta sia come Minimal API sia come MVC: le regole devono coincidere.</summary>
public class ResultHttpExtensionsTests
{
    private static readonly IServiceProvider Services = BuildServices();

    [Fact]
    public void Success_MapsTo_Ok() =>
        Assert.Equal(42, Assert.IsType<Ok<int>>(Result<int>.Success(42).ToHttpResult()).Value);

    [Theory]
    [InlineData(ErrorType.Failure, 422)]
    [InlineData(ErrorType.Validation, 400)]
    [InlineData(ErrorType.Unauthorized, 401)]
    [InlineData(ErrorType.Forbidden, 403)]
    [InlineData(ErrorType.NotFound, 404)]
    [InlineData(ErrorType.Conflict, 409)]
    [InlineData(ErrorType.Unexpected, 500)]
    public async Task Error_MapsTypeToStatus_WithCodeAndStandardTitle(ErrorType type, int status)
    {
        foreach (var (actual, body) in await Run(Result<int>.Failure(new Error("X.Code", "the message", type))))
        {
            Assert.Equal(status, actual);
            Assert.Equal("X.Code", body.GetProperty("code").GetString());
            Assert.NotEqual("X.Code", body.GetProperty("title").GetString());
            Assert.Equal(type != ErrorType.Unexpected, body.GetRawText().Contains("the message"));
        }
    }

    [Fact]
    public async Task UnitSuccess_MapsTo_204()
    {
        foreach (var (status, _) in await Run(Result<Unit>.Success(Unit.Value)))
            Assert.Equal(204, status);

        foreach (var (status, _) in await Run(ValidationResult<Unit>.Success(Unit.Value)))
            Assert.Equal(204, status);
    }

    [Fact]
    public async Task ValidationSuccess_MapsTo_200()
    {
        foreach (var (status, body) in await Run(ValidationResult<int>.Success(42)))
        {
            Assert.Equal(200, status);
            Assert.Equal(42, body.GetInt32());
        }
    }

    [Fact]
    public async Task ValidationErrors_AreKeyedByField_OrCodeWhenMissing()
    {
        var result = ValidationResult<int>.Failure(
        [
            Error.Validation("Email.Empty", "empty", "email"),
            Error.Validation("Email.Format", "format", "email"),
            Error.Validation("Terms", "terms"),
        ]);

        foreach (var (status, body) in await Run(result))
        {
            Assert.Equal(400, status);
            var errors = body.GetProperty("errors");
            Assert.Equal(["empty", "format"], errors.GetProperty("email").EnumerateArray().Select(e => e.GetString()));
            Assert.Equal("terms", errors.GetProperty("Terms")[0].GetString());
        }
    }

    [Fact]
    public async Task ValidationResult_WithConflict_MapsTo_409()
    {
        var result = ValidationResult<int>.Failure(
            [Error.Validation("Email.Format", "format"), Error.Conflict("Email.Taken", "taken")]);

        foreach (var (status, body) in await Run(result))
        {
            Assert.Equal(409, status);
            Assert.Equal("Email.Taken", body.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task DefaultResults_MapTo_500()
    {
        foreach (var (status, _) in await Run(default(Result<int>)))
            Assert.Equal(500, status);

        foreach (var (status, _) in await Run(default(ValidationResult<int>)))
            Assert.Equal(500, status);
    }

    [Fact]
    public async Task SingleError_ExposesFieldOnlyWhenPresent()
    {
        var error = Error.Conflict("Email.Taken", "taken");

        foreach (var (_, body) in await Run(Result.Failure<int>(error with { Field = "email" })))
            Assert.Equal("email", body.GetProperty("field").GetString());

        foreach (var (_, body) in await Run(Result.Failure<int>(error)))
            Assert.False(body.TryGetProperty("field", out _));
    }

    [Fact]
    public async Task ValidationErrors_AreIdenticalInMinimalApiAndMvc()
    {
        var errors = Enumerable.Range(0, 250).Select(i => Error.Validation("X", "m", $"field{i}"))
            .Append(Error.Validation("X", "lower", "email"))
            .Append(Error.Validation("X", "upper", "Email"))
            .Append(Error.Validation("X", "", "empty"))
            .ToArray();

        var responses = await Run(ValidationResult<int>.Failure(errors));

        Assert.Equal(253, responses[0].Body.GetProperty("errors").EnumerateObject().Count());
        foreach (var property in new[] { "type", "title", "status", "errors" })
            Assert.Equal(responses[0].Body.GetProperty(property).GetRawText(), responses[1].Body.GetProperty(property).GetRawText());
        Assert.True(responses[1].Body.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task String_IsJsonInMinimalApiAndMvc()
    {
        foreach (var (status, body) in await Run(Result.Success("hello")))
            Assert.Equal((200, "hello"), (status, body.GetString()));
    }

    [Fact]
    public void ToActionResult_IgnoresExistingModelState()
    {
        var controller = new TestController();
        controller.ModelState.AddModelError("old", "stale");

        var response = ValidationResult<int>.Failure(Error.Validation("X", "x")).ToActionResult(controller);

        var problem = Assert.IsType<ValidationProblemDetails>(Assert.IsType<BadRequestObjectResult>(response).Value);
        Assert.Equal(["X"], problem.Errors.Keys);
        Assert.Equal(400, problem.Status);
    }

    private static Task<(int Status, JsonElement Body)[]> Run<T>(Result<T> result) =>
        Run(result.ToHttpResult(), c => result.ToActionResult(c));

    private static Task<(int Status, JsonElement Body)[]> Run<T>(ValidationResult<T> result) =>
        Run(result.ToHttpResult(), c => result.ToActionResult(c));

    private static async Task<(int Status, JsonElement Body)[]> Run(IResult minimal, Func<ControllerBase, IActionResult> mvc) =>
    [
        await Execute(minimal.ExecuteAsync),
        await Execute(http =>
        {
            var context = new ControllerContext { HttpContext = http, RouteData = new RouteData() };
            return mvc(new TestController { ControllerContext = context }).ExecuteResultAsync(context);
        }),
    ];

    private static async Task<(int Status, JsonElement Body)> Execute(Func<HttpContext, Task> execute)
    {
        var body = new MemoryStream();
        var http = new DefaultHttpContext { RequestServices = Services, Response = { Body = body } };

        await execute(http);

        return (http.Response.StatusCode, body.Length == 0 ? default : JsonDocument.Parse(body.ToArray()).RootElement);
    }

    private static IServiceProvider BuildServices()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddControllers();
        return services.BuildServiceProvider();
    }

    private sealed class TestController : ControllerBase;
}
