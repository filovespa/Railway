using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Railway.AspNetCore;
using Railway.Core;
using Railway.Http;
using Railway.Validation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.Http.Tests;

/// <summary>Il server risponde con il vero Railway.AspNetCore: se il suo formato cambia, questi test falliscono.</summary>
public class AspNetCoreRoundTripTests
{
    private sealed record Member(int Id, string Name);

    private sealed record InsufficientFunds(decimal Missing) : Error("Funds.Insufficient", "Saldo insufficiente");

    private static readonly IServiceProvider Services = new ServiceCollection().AddLogging().BuildServiceProvider();

    [TestMethod]
    public async Task Success_RoundTrips()
    {
        var member = new Member(1, "Zoë");

        Assert.AreEqual(member, (await Send(Result.Success(member).ToHttpResult()).ReadResultAsync<Member>()).Value);
        Assert.IsTrue((await Send(Result.Success(Unit.Value).ToHttpResult()).ReadResultAsync<Unit>()).IsSuccess);
    }

        [TestMethod]
        [DataRow(ErrorType.Failure)]
    [DataRow(ErrorType.Validation)]
    [DataRow(ErrorType.Unauthorized)]
    [DataRow(ErrorType.Forbidden)]
    [DataRow(ErrorType.NotFound)]
    [DataRow(ErrorType.Conflict)]
    public async Task Error_RoundTripsUnchanged(ErrorType type)
    {
        foreach (var error in new[] { new Error("X.Code", "però <b>", type), new Error("X.Code", "m", type, "email") })
            Assert.AreEqual(error, (await Send(Result.Failure<Member>(error).ToHttpResult()).ReadResultAsync<Member>()).Error);
    }

    [TestMethod]
    public async Task UnexpectedError_KeepsCode_ButNotHiddenMessage()
    {
        var response = Send(Result.Failure<Member>(Error.Unexpected("Db.Down", "secret host")).ToHttpResult());

        var error = (await response.ReadResultAsync<Member>()).Error;

        Assert.AreEqual(("Db.Down", ErrorType.Unexpected), (error.Code, error.Type));
        Assert.IsFalse(string.IsNullOrEmpty(error.Message));
        Assert.IsFalse(error.Message.Contains("secret", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task UninitializedResult_HasCodeOfStatus() =>
        Assert.AreEqual("Http.500", (await Send(default(Result<Member>).ToHttpResult()).ReadResultAsync<Member>()).Error.Code);

    [TestMethod]
    public async Task CustomError_ComesBackAsPlainError()
    {
        var response = Send(Result.Failure<Member>(new InsufficientFunds(5)).ToHttpResult());

        Assert.AreEqual(
            Error.Failure("Funds.Insufficient", "Saldo insufficiente"),
            (await response.ReadResultAsync<Member>()).Error);
    }

    [TestMethod]
    public async Task ValidationErrors_KeepFieldsAndMessages()
    {
        var sent = ValidationResult<Member>.Failure(
        [
            Error.Validation("Email.Empty", "empty", "email"),
            Error.Validation("Terms", "terms"),
            Error.Validation("Email.Format", "format", "email"),
        ]);

        var all = await Send(sent.ToHttpResult()).ReadValidationResultAsync<Member>();
        var first = await Send(sent.ToHttpResult()).ReadResultAsync<Member>();

        Assert.AreEqual(
            [
                Error.Validation("Http.400", "empty", "email"),
                Error.Validation("Http.400", "format", "email"),
                Error.Validation("Http.400", "terms", "Terms"),
            ],
            all.Errors);
        Assert.AreEqual(all.Errors[0], first.Error);
    }

    [TestMethod]
    public async Task ValidationWithConflict_ComesBackAsConflict()
    {
        var conflict = Error.Conflict("Email.Taken", "taken");
        var sent = ValidationResult<Member>.Failure([Error.Validation("Email.Format", "format"), conflict]);

        Assert.AreEqual([conflict], (await Send(sent.ToHttpResult()).ReadValidationResultAsync<Member>()).Errors);
    }

    private static Task<HttpResponseMessage> Send(IResult result) =>
        new HttpClient(new FakeHandler((_, _) => Execute(result))).GetAsync("http://api.test/");

    private static async Task<HttpResponseMessage> Execute(IResult result)
    {
        var body = new MemoryStream();
        var http = new DefaultHttpContext { RequestServices = Services, Response = { Body = body } };

        await result.ExecuteAsync(http);

        var response = new HttpResponseMessage((HttpStatusCode)http.Response.StatusCode)
        {
            Content = new ByteArrayContent(body.ToArray()),
        };
        if (http.Response.ContentType is { } contentType)
            response.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);

        return response;
    }
}
