using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Railway.AspNetCore;
using Railway.Core;
using Railway.Validation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.AspNetCore.Tests;

/// <summary>Ogni caso esegue davvero la risposta sia come Minimal API sia come MVC: le regole devono coincidere.</summary>
public class ResultHttpExtensionsTests
{
    private static readonly IServiceProvider Services = BuildServices();

    [TestMethod]
    public void Success_MapsTo_Ok() =>
        Assert.AreEqual(42, TestAssert.IsType<Ok<int>>(Result<int>.Success(42).ToHttpResult()).Value);

        [TestMethod]
        [DataRow(ErrorType.Failure, 422)]
    [DataRow(ErrorType.Validation, 400)]
    [DataRow(ErrorType.Unauthorized, 401)]
    [DataRow(ErrorType.Forbidden, 403)]
    [DataRow(ErrorType.NotFound, 404)]
    [DataRow(ErrorType.Conflict, 409)]
    [DataRow(ErrorType.Unexpected, 500)]
    public async Task Error_MapsTypeToStatus_WithCodeAndStandardTitle(ErrorType type, int status)
    {
        foreach (var (actual, body) in await Run(Result<int>.Failure(new Error("X.Code", "the message", type))))
        {
            Assert.AreEqual(status, actual);
            Assert.AreEqual("X.Code", body.GetProperty("code").GetString());
            Assert.AreNotEqual("X.Code", body.GetProperty("title").GetString());
            Assert.AreEqual(type != ErrorType.Unexpected, body.GetRawText().Contains("the message"));
        }
    }

    [TestMethod]
    public async Task UnitSuccess_MapsTo_204()
    {
        foreach (var (status, _) in await Run(Result<Unit>.Success(Unit.Value)))
            Assert.AreEqual(204, status);

        foreach (var (status, _) in await Run(ValidationResult<Unit>.Success(Unit.Value)))
            Assert.AreEqual(204, status);
    }

    [TestMethod]
    public async Task ValidationSuccess_MapsTo_200()
    {
        foreach (var (status, body) in await Run(ValidationResult<int>.Success(42)))
        {
            Assert.AreEqual(200, status);
            Assert.AreEqual(42, body.GetInt32());
        }
    }

    [TestMethod]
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
            Assert.AreEqual(400, status);
            var errors = body.GetProperty("errors");
            Assert.AreEqual(["empty", "format"], errors.GetProperty("email").EnumerateArray().Select(e => e.GetString()));
            Assert.AreEqual("terms", errors.GetProperty("Terms")[0].GetString());
        }
    }

    [TestMethod]
    public async Task ValidationResult_WithConflict_MapsTo_409()
    {
        var result = ValidationResult<int>.Failure(
            [Error.Validation("Email.Format", "format"), Error.Conflict("Email.Taken", "taken")]);

        foreach (var (status, body) in await Run(result))
        {
            Assert.AreEqual(409, status);
            Assert.AreEqual("Email.Taken", body.GetProperty("code").GetString());
        }
    }

    [TestMethod]
    public async Task DefaultResults_MapTo_500()
    {
        foreach (var (status, _) in await Run(default(Result<int>)))
            Assert.AreEqual(500, status);

        foreach (var (status, _) in await Run(default(ValidationResult<int>)))
            Assert.AreEqual(500, status);
    }

    [TestMethod]
    public async Task SingleError_ExposesFieldOnlyWhenPresent()
    {
        var error = Error.Conflict("Email.Taken", "taken");

        foreach (var (_, body) in await Run(Result.Failure<int>(error with { Field = "email" })))
            Assert.AreEqual("email", body.GetProperty("field").GetString());

        foreach (var (_, body) in await Run(Result.Failure<int>(error)))
            Assert.IsFalse(body.TryGetProperty("field", out _));
    }

    [TestMethod]
    public async Task ValidationErrors_AreIdenticalInMinimalApiAndMvc()
    {
        var errors = Enumerable.Range(0, 250).Select(i => Error.Validation("X", "m", $"field{i}"))
            .Append(Error.Validation("X", "lower", "email"))
            .Append(Error.Validation("X", "upper", "Email"))
            .Append(Error.Validation("X", "", "empty"))
            .ToArray();

        var responses = await Run(ValidationResult<int>.Failure(errors));

        Assert.AreEqual(253, responses[0].Body.GetProperty("errors").EnumerateObject().Count());
        foreach (var property in new[] { "type", "title", "status", "errors" })
            Assert.AreEqual(responses[0].Body.GetProperty(property).GetRawText(), responses[1].Body.GetProperty(property).GetRawText());
        Assert.IsTrue(responses[1].Body.TryGetProperty("traceId", out _));
    }

    [TestMethod]
    public async Task String_IsJsonInMinimalApiAndMvc()
    {
        foreach (var (status, body) in await Run(Result.Success("hello")))
            Assert.AreEqual((200, "hello"), (status, body.GetString()));
    }

    [TestMethod]
    public void ToActionResult_IgnoresExistingModelState()
    {
        var controller = new TestController();
        controller.ModelState.AddModelError("old", "stale");

        var response = ValidationResult<int>.Failure(Error.Validation("X", "x")).ToActionResult(controller);

        var problem = TestAssert.IsType<ValidationProblemDetails>(TestAssert.IsType<BadRequestObjectResult>(response).Value);
        Assert.AreEqual(["X"], problem.Errors.Keys);
        Assert.AreEqual(400, problem.Status);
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
