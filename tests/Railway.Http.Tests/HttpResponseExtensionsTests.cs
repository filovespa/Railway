using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Railway.Core;
using Railway.Http;
using Railway.Json;
using Xunit;

namespace Railway.Http.Tests;

public class HttpResponseExtensionsTests
{
    private sealed record Member(int Id, string FullName);

    private const string Url = "http://api.test/members/1";

    // ---- successo ----

    [Fact]
    public async Task Success_ReadsValue_WithWebDefaults()
    {
        var client = Responding(200, """{"id":"1","fullName":"Zoë"}""");

        Assert.Equal(new Member(1, "Zoë"), (await client.GetAsync(Url).ReadResultAsync<Member>()).Value);
        Assert.Equal(new Member(1, "Zoë"), (await client.PostAsJsonAsync(Url, 1).ReadValidationResultAsync<Member>()).Value);
    }

    [Fact]
    public async Task Success_UsesGivenOptions()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

        var result = await Responding(200, """{"id":1,"full_name":"Ann"}""").GetAsync(Url).ReadResultAsync<Member>(options);

        Assert.Equal("Ann", result.Value.FullName);
    }

    [Fact]
    public async Task Success_HonorsCharsetOfResponse()
    {
        var response = new HttpResponseMessage { Content = new StringContent("\"però\"", Encoding.Latin1, "application/json") };

        Assert.Equal("però", (await Task.FromResult(response).ReadResultAsync<string>()).Value);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.Accepted)]
    [InlineData(HttpStatusCode.NoContent)]
    public async Task Unit_SucceedsWithoutReadingBody(HttpStatusCode status)
    {
        var response = new HttpResponseMessage(status) { Content = new BrokenContent() };

        Assert.True((await Task.FromResult(response).ReadResultAsync<Unit>()).IsSuccess);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \r\n")]
    [InlineData("null")]
    [InlineData(" null ")]
    public async Task EmptyOrNullBody_IsFailure(string body)
    {
        await AssertEmpty<Member>();
        await AssertEmpty<string>();
        await AssertEmpty<int?>();

        async Task AssertEmpty<T>()
        {
            var error = (await Responding(200, body).GetAsync(Url).ReadResultAsync<T>()).Error;

            Assert.Equal("Http.EmptyBody", error.Code);
            Assert.Equal(ErrorType.Unexpected, error.Type);
        }
    }

    [Fact]
    public async Task NullBody_IsNone_ForMaybe()
    {
        var options = new JsonSerializerOptions().AddRailway();

        Assert.Equal(
            Result.Success(Maybe<int>.None()),
            await Responding(200, "null").GetAsync(Url).ReadResultAsync<Maybe<int>>(options));
    }

    [Fact]
    public async Task DefaultValues_AreNotMistakenForEmptyBody()
    {
        Assert.Equal(0, (await Responding(200, "0").GetAsync(Url).ReadResultAsync<int>()).Value);
        Assert.Equal("", (await Responding(200, "\"\"").GetAsync(Url).ReadResultAsync<string>()).Value);
    }

    [Theory]
    [InlineData("<html>login</html>")]
    [InlineData("""{"id":1,""")]
    [InlineData("[]")]
    public async Task MalformedSuccessBody_IsExceptionError(string body)
    {
        var error = (await Responding(200, body).GetAsync(Url).ReadResultAsync<Member>()).Error;

        Assert.IsType<JsonException>(Assert.IsType<ExceptionError>(error).Exception);
    }

    // ---- fallimento ----

    [Theory]
    [InlineData(422, ErrorType.Failure)]
    [InlineData(400, ErrorType.Validation)]
    [InlineData(401, ErrorType.Unauthorized)]
    [InlineData(403, ErrorType.Forbidden)]
    [InlineData(404, ErrorType.NotFound)]
    [InlineData(409, ErrorType.Conflict)]
    [InlineData(304, ErrorType.Unexpected)]
    [InlineData(418, ErrorType.Unexpected)]
    [InlineData(503, ErrorType.Unexpected)]
    public async Task FailureWithoutBody_ComesFromStatus(int status, ErrorType type)
    {
        var client = Responding(status, "");

        var error = (await client.GetAsync(Url).ReadResultAsync<Member>()).Error;

        Assert.Equal($"Http.{status}", error.Code);
        Assert.Equal(type, error.Type);
        Assert.NotEmpty(error.Message);
        Assert.Null(error.Field);
        Assert.Equal(error, (await client.GetAsync(Url).ReadResultAsync<Unit>()).Error);
    }

    [Fact]
    public async Task ProblemDetails_RestoresCodeMessageAndField()
    {
        var client = Responding(409, """{"title":"Conflict","detail":"Già usata","code":"Email.Taken","field":"email"}""");

        var result = await client.GetAsync(Url).ReadResultAsync<Member>();

        Assert.Equal(new Error("Email.Taken", "Già usata", ErrorType.Conflict, "email"), result.Error);
    }

    [Theory]
    [InlineData("""{"title":"No member","detail":"Member 1 is missing"}""", "Member 1 is missing")]
    [InlineData("""{"title":"No member"}""", "No member")]
    [InlineData("""{"title":"No member","detail":""}""", "No member")]
    [InlineData("""{"title":"","detail":null,"code":"","field":""}""", "Not Found")]
    [InlineData("""{"title":[],"detail":{},"code":42,"field":true,"errors":["x"]}""", "Not Found")]
    [InlineData("""{"message":"other API"}""", "Not Found")]
    [InlineData("<html>404</html>", "Not Found")]
    [InlineData("""{"title":"trunc""", "Not Found")]
    [InlineData("""{"title":"\ud800"}""", "Not Found")]
    [InlineData("[1]", "Not Found")]
    [InlineData("\"text\"", "Not Found")]
    [InlineData("null", "Not Found")]
    public async Task ForeignErrorBody_FallsBackFieldByField(string body, string message)
    {
        var result = await Responding(404, body).GetAsync(Url).ReadValidationResultAsync<Member>();

        Assert.Equal([Error.NotFound("Http.404", message)], result.Errors);
    }

    [Fact]
    public async Task UnreadableCharset_FallsBackToStatus()
    {
        var response = new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new ByteArrayContent("{}"u8.ToArray()) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "nope" };

        Assert.Equal("Http.404", (await Task.FromResult(response).ReadResultAsync<Member>()).Error.Code);
    }

    [Fact]
    public async Task UnknownStatusWithoutReason_StillHasMessage()
    {
        var error = (await Responding(599, "").GetAsync(Url).ReadResultAsync<Member>()).Error;

        Assert.Equal(Error.Unexpected("Http.599", "HTTP 599"), error);
    }

    // ---- validazione ----

    [Theory]
    [InlineData(400)]
    [InlineData(422)]
    public async Task ValidationProblem_RestoresEveryMessage(int status)
    {
        var client = Responding(status, """
            {"title":"Invalid","errors":{"email":["empty","format"],"skipped":"text","":["whole",null,7],"age":[]}}
            """);

        var all = await client.GetAsync(Url).ReadValidationResultAsync<Member>();
        var first = await client.GetAsync(Url).ReadResultAsync<Member>();

        Assert.Equal(
            [
                Error.Validation($"Http.{status}", "empty", "email"),
                Error.Validation($"Http.{status}", "format", "email"),
                Error.Validation($"Http.{status}", "whole", ""),
            ],
            all.Errors);
        Assert.Equal(all.Errors[0], first.Error);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"email":[]}""")]
    [InlineData("""["email"]""")]
    [InlineData("null")]
    public async Task ValidationProblemWithoutMessages_IsSingleError(string errors)
    {
        var client = Responding(400, $$"""{"title":"Invalid","errors":{{errors}}}""");

        var result = await client.GetAsync(Url).ReadValidationResultAsync<Member>();

        Assert.Equal([Error.Validation("Http.400", "Invalid")], result.Errors);
    }

    [Fact]
    public async Task ErrorsOnOtherStatus_KeepTypeOfStatus()
    {
        var client = Responding(409, """{"title":"Conflict","errors":{"email":["taken"]}}""");

        var result = await client.GetAsync(Url).ReadValidationResultAsync<Member>();

        Assert.Equal([Error.Conflict("Http.409", "Conflict")], result.Errors);
    }

    // ---- rete, timeout, annullamento ----

    [Fact]
    public async Task NetworkFailure_IsExceptionError()
    {
        var exception = new HttpRequestException("no route");
        var client = Client((_, _) => throw exception);

        var error = (await client.GetAsync(Url).ReadResultAsync<Member>()).Error;
        var errors = (await client.DeleteAsync(Url).ReadValidationResultAsync<Unit>()).Errors;

        Assert.Same(exception, Assert.IsType<ExceptionError>(error).Exception);
        Assert.Same(exception, Assert.IsType<ExceptionError>(Assert.Single(errors)).Exception);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task ConnectionLostWhileReadingBody_IsExceptionError(HttpStatusCode status)
    {
        var response = new HttpResponseMessage(status) { Content = new BrokenContent() };

        var error = (await Task.FromResult(response).ReadResultAsync<Member>()).Error;

        Assert.IsType<HttpRequestException>(Assert.IsType<ExceptionError>(error).Exception);
    }

    [Fact]
    public async Task ClientTimeout_IsExceptionError()
    {
        var client = Client(NeverResponds);
        client.Timeout = TimeSpan.FromMilliseconds(50);

        var error = (await client.GetAsync(Url).ReadResultAsync<Member>()).Error;

        Assert.IsType<TimeoutException>(Assert.IsType<ExceptionError>(error).Exception.InnerException);
    }

    [Fact]
    public async Task CancelledRequest_Propagates()
    {
        using var source = new CancellationTokenSource(50);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Client(NeverResponds).GetAsync(Url, source.Token).ReadResultAsync<Member>(cancellationToken: source.Token));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task CancelledWhileReadingBody_PropagatesAndDisposes(HttpStatusCode status)
    {
        using var source = new CancellationTokenSource(50);
        var response = new TrackedResponse(status) { Content = new StreamContent(new NeverEndingStream()) };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Task.FromResult<HttpResponseMessage>(response).ReadResultAsync<Member>(cancellationToken: source.Token)
                .WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.True(response.Disposed);
    }

    [Fact]
    public async Task AlreadyCancelled_PropagatesAndDisposes()
    {
        var response = new TrackedResponse(HttpStatusCode.OK);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Task.FromResult<HttpResponseMessage>(response).ReadResultAsync<Unit>(cancellationToken: new(canceled: true)));

        Assert.True(response.Disposed);
    }

    // ---- rilascio ----

    [Theory]
    [InlineData(200, "1")]
    [InlineData(200, "")]
    [InlineData(200, "{")]
    [InlineData(404, "{}")]
    [InlineData(404, "<html>")]
    public async Task Response_IsAlwaysDisposed(int status, string body)
    {
        var forValue = new TrackedResponse((HttpStatusCode)status) { Content = new StringContent(body) };
        var forUnit = new TrackedResponse((HttpStatusCode)status) { Content = new StringContent(body) };

        await Task.FromResult<HttpResponseMessage>(forValue).ReadResultAsync<int>();
        await Task.FromResult<HttpResponseMessage>(forUnit).ReadValidationResultAsync<Unit>();

        Assert.True(forValue.Disposed);
        Assert.True(forUnit.Disposed);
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
