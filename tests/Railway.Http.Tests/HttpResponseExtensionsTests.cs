using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Railway.Core;
using Railway.Http;
using Railway.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.Http.Tests;

public class HttpResponseExtensionsTests
{
    private sealed record Member(int Id, string FullName);

    private const string Url = "http://api.test/members/1";

    // ---- successo ----

    [TestMethod]
    public async Task Success_ReadsValue_WithWebDefaults()
    {
        var client = Responding(200, """{"id":"1","fullName":"Zoë"}""");

        Assert.AreEqual(new Member(1, "Zoë"), (await client.GetAsync(Url).ReadResultAsync<Member>()).Value);
        Assert.AreEqual(new Member(1, "Zoë"), (await client.PostAsJsonAsync(Url, 1).ReadValidationResultAsync<Member>()).Value);
    }

    [TestMethod]
    public async Task Success_UsesGivenOptions()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

        var result = await Responding(200, """{"id":1,"full_name":"Ann"}""").GetAsync(Url).ReadResultAsync<Member>(options);

        Assert.AreEqual("Ann", result.Value.FullName);
    }

    [TestMethod]
    public async Task Success_HonorsCharsetOfResponse()
    {
        var response = new HttpResponseMessage { Content = new StringContent("\"però\"", Encoding.Latin1, "application/json") };

        Assert.AreEqual("però", (await Task.FromResult(response).ReadResultAsync<string>()).Value);
    }

        [TestMethod]
        [DataRow(HttpStatusCode.OK)]
    [DataRow(HttpStatusCode.Accepted)]
    [DataRow(HttpStatusCode.NoContent)]
    public async Task Unit_SucceedsWithoutReadingBody(HttpStatusCode status)
    {
        var response = new HttpResponseMessage(status) { Content = new BrokenContent() };

        Assert.IsTrue((await Task.FromResult(response).ReadResultAsync<Unit>()).IsSuccess);
    }

        [TestMethod]
        [DataRow("")]
    [DataRow(" \r\n")]
    [DataRow("null")]
    [DataRow(" null ")]
    public async Task EmptyOrNullBody_IsFailure(string body)
    {
        await AssertEmpty<Member>();
        await AssertEmpty<string>();
        await AssertEmpty<int?>();

        async Task AssertEmpty<T>()
        {
            var error = (await Responding(200, body).GetAsync(Url).ReadResultAsync<T>()).Error;

            Assert.AreEqual("Http.EmptyBody", error.Code);
            Assert.AreEqual(ErrorType.Unexpected, error.Type);
        }
    }

    [TestMethod]
    public async Task NullBody_IsNone_ForMaybe()
    {
        var options = new JsonSerializerOptions().AddRailway();

        Assert.AreEqual(
            Result.Success(Maybe<int>.None()),
            await Responding(200, "null").GetAsync(Url).ReadResultAsync<Maybe<int>>(options));
    }

    [TestMethod]
    public async Task DefaultValues_AreNotMistakenForEmptyBody()
    {
        Assert.AreEqual(0, (await Responding(200, "0").GetAsync(Url).ReadResultAsync<int>()).Value);
        Assert.AreEqual("", (await Responding(200, "\"\"").GetAsync(Url).ReadResultAsync<string>()).Value);
    }

        [TestMethod]
        [DataRow("<html>login</html>")]
    [DataRow("""{"id":1,""")]
    [DataRow("[]")]
    public async Task MalformedSuccessBody_IsExceptionError(string body)
    {
        var error = (await Responding(200, body).GetAsync(Url).ReadResultAsync<Member>()).Error;

        TestAssert.IsType<JsonException>(TestAssert.IsType<ExceptionError>(error).Exception);
    }

    // ---- fallimento ----

        [TestMethod]
        [DataRow(422, ErrorType.Failure)]
    [DataRow(400, ErrorType.Validation)]
    [DataRow(401, ErrorType.Unauthorized)]
    [DataRow(403, ErrorType.Forbidden)]
    [DataRow(404, ErrorType.NotFound)]
    [DataRow(409, ErrorType.Conflict)]
    [DataRow(304, ErrorType.Unexpected)]
    [DataRow(418, ErrorType.Unexpected)]
    [DataRow(503, ErrorType.Unexpected)]
    public async Task FailureWithoutBody_ComesFromStatus(int status, ErrorType type)
    {
        var client = Responding(status, "");

        var error = (await client.GetAsync(Url).ReadResultAsync<Member>()).Error;

        Assert.AreEqual($"Http.{status}", error.Code);
        Assert.AreEqual(type, error.Type);
        Assert.IsFalse(string.IsNullOrEmpty(error.Message));
        Assert.IsNull(error.Field);
        Assert.AreEqual(error, (await client.GetAsync(Url).ReadResultAsync<Unit>()).Error);
    }

    [TestMethod]
    public async Task ProblemDetails_RestoresCodeMessageAndField()
    {
        var client = Responding(409, """{"title":"Conflict","detail":"Già usata","code":"Email.Taken","field":"email"}""");

        var result = await client.GetAsync(Url).ReadResultAsync<Member>();

        Assert.AreEqual(new Error("Email.Taken", "Già usata", ErrorType.Conflict, "email"), result.Error);
    }

        [TestMethod]
        [DataRow("""{"title":"No member","detail":"Member 1 is missing"}""", "Member 1 is missing")]
    [DataRow("""{"title":"No member"}""", "No member")]
    [DataRow("""{"title":"No member","detail":""}""", "No member")]
    [DataRow("""{"title":"","detail":null,"code":"","field":""}""", "Not Found")]
    [DataRow("""{"title":[],"detail":{},"code":42,"field":true,"errors":["x"]}""", "Not Found")]
    [DataRow("""{"message":"other API"}""", "Not Found")]
    [DataRow("<html>404</html>", "Not Found")]
    [DataRow("""{"title":"trunc""", "Not Found")]
    [DataRow("""{"title":"\ud800"}""", "Not Found")]
    [DataRow("[1]", "Not Found")]
    [DataRow("\"text\"", "Not Found")]
    [DataRow("null", "Not Found")]
    public async Task ForeignErrorBody_FallsBackFieldByField(string body, string message)
    {
        var result = await Responding(404, body).GetAsync(Url).ReadValidationResultAsync<Member>();

        Assert.AreEqual([Error.NotFound("Http.404", message)], result.Errors);
    }

    [TestMethod]
    public async Task UnreadableCharset_FallsBackToStatus()
    {
        var response = new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new ByteArrayContent("{}"u8.ToArray()) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "nope" };

        Assert.AreEqual("Http.404", (await Task.FromResult(response).ReadResultAsync<Member>()).Error.Code);
    }

    [TestMethod]
    public async Task UnknownStatusWithoutReason_StillHasMessage()
    {
        var error = (await Responding(599, "").GetAsync(Url).ReadResultAsync<Member>()).Error;

        Assert.AreEqual(Error.Unexpected("Http.599", "HTTP 599"), error);
    }

    // ---- validazione ----

        [TestMethod]
        [DataRow(400)]
    [DataRow(422)]
    public async Task ValidationProblem_RestoresEveryMessage(int status)
    {
        var client = Responding(status, """
            {"title":"Invalid","errors":{"email":["empty","format"],"skipped":"text","":["whole",null,7],"age":[]}}
            """);

        var all = await client.GetAsync(Url).ReadValidationResultAsync<Member>();
        var first = await client.GetAsync(Url).ReadResultAsync<Member>();

        Assert.AreEqual(
            [
                Error.Validation($"Http.{status}", "empty", "email"),
                Error.Validation($"Http.{status}", "format", "email"),
                Error.Validation($"Http.{status}", "whole", ""),
            ],
            all.Errors);
        Assert.AreEqual(all.Errors[0], first.Error);
    }

        [TestMethod]
        [DataRow("{}")]
    [DataRow("""{"email":[]}""")]
    [DataRow("""["email"]""")]
    [DataRow("null")]
    public async Task ValidationProblemWithoutMessages_IsSingleError(string errors)
    {
        var client = Responding(400, $$"""{"title":"Invalid","errors":{{errors}}}""");

        var result = await client.GetAsync(Url).ReadValidationResultAsync<Member>();

        Assert.AreEqual([Error.Validation("Http.400", "Invalid")], result.Errors);
    }

    [TestMethod]
    public async Task ErrorsOnOtherStatus_KeepTypeOfStatus()
    {
        var client = Responding(409, """{"title":"Conflict","errors":{"email":["taken"]}}""");

        var result = await client.GetAsync(Url).ReadValidationResultAsync<Member>();

        Assert.AreEqual([Error.Conflict("Http.409", "Conflict")], result.Errors);
    }

    // ---- rete, timeout, annullamento ----

    [TestMethod]
    public async Task NetworkFailure_IsExceptionError()
    {
        var exception = new HttpRequestException("no route");
        var client = Client((_, _) => throw exception);

        var error = (await client.GetAsync(Url).ReadResultAsync<Member>()).Error;
        var errors = (await client.DeleteAsync(Url).ReadValidationResultAsync<Unit>()).Errors;

        Assert.AreSame(exception, TestAssert.IsType<ExceptionError>(error).Exception);
        Assert.AreSame(exception, TestAssert.IsType<ExceptionError>(TestAssert.Single(errors)).Exception);
    }

        [TestMethod]
        [DataRow(HttpStatusCode.OK)]
    [DataRow(HttpStatusCode.NotFound)]
    public async Task ConnectionLostWhileReadingBody_IsExceptionError(HttpStatusCode status)
    {
        var response = new HttpResponseMessage(status) { Content = new BrokenContent() };

        var error = (await Task.FromResult(response).ReadResultAsync<Member>()).Error;

        TestAssert.IsType<HttpRequestException>(TestAssert.IsType<ExceptionError>(error).Exception);
    }

    [TestMethod]
    public async Task ClientTimeout_IsExceptionError()
    {
        var client = Client(NeverResponds);
        client.Timeout = TimeSpan.FromMilliseconds(50);

        var error = (await client.GetAsync(Url).ReadResultAsync<Member>()).Error;

        TestAssert.IsType<TimeoutException>(TestAssert.IsType<ExceptionError>(error).Exception.InnerException);
    }

    [TestMethod]
    public async Task CancelledRequest_Propagates()
    {
        using var source = new CancellationTokenSource(50);

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            Client(NeverResponds).GetAsync(Url, source.Token).ReadResultAsync<Member>(cancellationToken: source.Token));
    }

        [TestMethod]
        [DataRow(HttpStatusCode.OK)]
    [DataRow(HttpStatusCode.NotFound)]
    public async Task CancelledWhileReadingBody_PropagatesAndDisposes(HttpStatusCode status)
    {
        using var source = new CancellationTokenSource(50);
        var response = new TrackedResponse(status) { Content = new StreamContent(new NeverEndingStream()) };

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            Task.FromResult<HttpResponseMessage>(response).ReadResultAsync<Member>(cancellationToken: source.Token)
                .WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.IsTrue(response.Disposed);
    }

    [TestMethod]
    public async Task AlreadyCancelled_PropagatesAndDisposes()
    {
        var response = new TrackedResponse(HttpStatusCode.OK);

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            Task.FromResult<HttpResponseMessage>(response).ReadResultAsync<Unit>(cancellationToken: new(canceled: true)));

        Assert.IsTrue(response.Disposed);
    }

    // ---- rilascio ----

        [TestMethod]
        [DataRow(200, "1")]
    [DataRow(200, "")]
    [DataRow(200, "{")]
    [DataRow(404, "{}")]
    [DataRow(404, "<html>")]
    public async Task Response_IsAlwaysDisposed(int status, string body)
    {
        var forValue = new TrackedResponse((HttpStatusCode)status) { Content = new StringContent(body) };
        var forUnit = new TrackedResponse((HttpStatusCode)status) { Content = new StringContent(body) };

        await Task.FromResult<HttpResponseMessage>(forValue).ReadResultAsync<int>();
        await Task.FromResult<HttpResponseMessage>(forUnit).ReadValidationResultAsync<Unit>();

        Assert.IsTrue(forValue.Disposed);
        Assert.IsTrue(forUnit.Disposed);
    }

    // ---- supporto ----

    private static HttpClient Client(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
        new(new FakeHandler(send));

    private static HttpClient Responding(int status, string body) =>
        Client((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) }));

    private static async Task<HttpResponseMessage> NeverResponds(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        throw new InvalidOperationException("unreachable");
    }

    private sealed class TrackedResponse(HttpStatusCode status) : HttpResponseMessage(status)
    {
        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class BrokenContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new IOException("connection reset");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class NeverEndingStream : MemoryStream
    {
        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) =>
            await Task.Delay(Timeout.Infinite, cancellationToken);
    }
}
