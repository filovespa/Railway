using System.Text;
using System.Text.Json;
using Railway.Core;
using Xunit;

namespace Railway.Json.Tests;

public class ResultJsonTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddRailway();

    private sealed record Address(string StreetName, Maybe<string> ZipCode);

    private sealed record Job(int Id, Result<int> Outcome);

    private sealed record InsufficientFunds(decimal Missing) : Error("Funds.Insufficient", "Saldo insufficiente");

    private static Result<T> RoundTrip<T>(Result<T> result) =>
        JsonSerializer.Deserialize<Result<T>>(JsonSerializer.Serialize(result, Options), Options);

    [Fact]
    public void AddRailway_ReturnsTheSameOptions()
    {
        var options = new JsonSerializerOptions();

        Assert.Same(options, options.AddRailway());
    }

    [Fact]
    public void Success_HasValueOnly()
    {
        var json = JsonSerializer.Serialize(Result.Success(5), Options);

        Assert.Equal("""{"isSuccess":true,"value":5}""", json);
        Assert.Equal(Result.Success(5), JsonSerializer.Deserialize<Result<int>>(json, Options));
    }

    [Fact]
    public void Failure_HasErrorOnly()
    {
        var result = Result.Failure<int>(Error.Validation("Email.Invalid", "not valid", "email"));

        var json = JsonSerializer.Serialize(result, Options);

        Assert.Equal(
            """{"isSuccess":false,"error":{"code":"Email.Invalid","message":"not valid","type":"Validation","field":"email"}}""",
            json);
        Assert.Equal(result, JsonSerializer.Deserialize<Result<int>>(json, Options));
    }

    [Fact]
    public void Failure_OmitsNullField() =>
        Assert.Equal(
            """{"isSuccess":false,"error":{"code":"X","message":"x","type":"NotFound"}}""",
            JsonSerializer.Serialize(Result.Failure<int>(Error.NotFound("X", "x")), Options));

    [Fact]
    public void EveryErrorType_RoundTrips() =>
        Assert.All(Enum.GetValues<ErrorType>(), type =>
        {
            var result = Result.Failure<int>(new Error("X", "x", type));
            Assert.Equal(result, RoundTrip(result));
        });

    [Fact]
    public void SuccessWithNull_RoundTrips()
    {
        var result = RoundTrip(Result.Success<string?>(null));

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
    }

    [Fact]
    public void Unit_RoundTrips()
    {
        Assert.Equal(Result.Success(Unit.Value), RoundTrip(Result.Success(Unit.Value)));
        Assert.True(RoundTrip(Result.Failure<Unit>(Error.Conflict("X", "x"))).IsFailure);
    }

    [Fact]
    public void Default_StaysAFailure() =>
        Assert.Equal(Error.None, RoundTrip(default(Result<int>)).Error);

    [Fact]
    public void Nested_RoundTrips()
    {
        var none = Result.Success(Maybe<int>.None());
        var some = Maybe<Result<int>>.Some(Error.Conflict("X", "x"));
        var job = new Job(1, Error.Forbidden("X", "x"));

        Assert.Equal(none, RoundTrip(none));
        Assert.Equal(some, JsonSerializer.Deserialize<Maybe<Result<int>>>(JsonSerializer.Serialize(some, Options), Options));
        Assert.Equal(job, JsonSerializer.Deserialize<Job>(JsonSerializer.Serialize(job, Options), Options));
    }

    [Fact]
    public void Value_FollowsCallerOptions_EnvelopeDoesNot()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseUpper }.AddRailway();
        var success = Result.Success(new Address("Via Roma", Maybe<string>.Some("20100")));
        var failure = Result.Failure<Address>(Error.Validation("X", "x", "zip"));

        var successJson = JsonSerializer.Serialize(success, options);
        var failureJson = JsonSerializer.Serialize(failure, options);

        Assert.Equal("""{"isSuccess":true,"value":{"STREET_NAME":"Via Roma","ZIP_CODE":"20100"}}""", successJson);
        Assert.Equal(
            """{"isSuccess":false,"error":{"code":"X","message":"x","type":"Validation","field":"zip"}}""", failureJson);
        Assert.Equal(success, JsonSerializer.Deserialize<Result<Address>>(successJson, options));
        Assert.Equal(failure, JsonSerializer.Deserialize<Result<Address>>(failureJson, options));
    }

    [Fact]
    public void DerivedError_WritesBaseFieldsOnly_AndIsReadAsError()
    {
        var json = JsonSerializer.Serialize(Result.Failure<int>(new InsufficientFunds(12.5m)), Options);

        Assert.Equal(
            """{"isSuccess":false,"error":{"code":"Funds.Insufficient","message":"Saldo insufficiente","type":"Failure"}}""",
            json);
        Assert.Equal(
            Error.Failure("Funds.Insufficient", "Saldo insufficiente"),
            JsonSerializer.Deserialize<Result<int>>(json, Options).Error);
    }

    [Fact]
    public void ExceptionError_KeepsMessageButNotException()
    {
        var result = Result.Failure<int>(new ExceptionError(new InvalidOperationException("boom")));

        Assert.Equal(
            """{"isSuccess":false,"error":{"code":"Exception","message":"boom","type":"Unexpected"}}""",
            JsonSerializer.Serialize(result, Options));
    }

    [Theory]
    [InlineData("""{"value":5,"isSuccess":true}""")]
    [InlineData("""{"extra":{"isSuccess":false,"a":[1,{}]},"isSuccess":true,"more":[[1],2],"value":5,"last":null}""")]
    [InlineData("""{"isSuccess":true,"value":5,"error":null}""")]
    public void Success_IgnoresOrderAndUnknownProperties(string json) =>
        Assert.Equal(Result.Success(5), JsonSerializer.Deserialize<Result<int>>(json, Options));

    [Theory]
    [InlineData("""{"error":{"field":"f","type":"Conflict","message":"m","code":"c"},"isSuccess":false}""")]
    [InlineData("""{"isSuccess":false,"error":{"extra":{"code":1},"code":"c","message":"m","type":"Conflict","field":"f"}}""")]
    [InlineData("""{"value":null,"isSuccess":false,"error":{"code":"c","message":"m","type":"Conflict","field":"f"}}""")]
    public void Failure_IgnoresOrderAndUnknownProperties(string json) =>
        Assert.Equal(
            Result.Failure<int>(new Error("c", "m", ErrorType.Conflict, "f")),
            JsonSerializer.Deserialize<Result<int>>(json, Options));

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("5")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"value":5}""")]
    [InlineData("""{"error":{"code":"c","message":"m","type":"Failure"}}""")]
    [InlineData("""{"isSuccess":null,"value":5}""")]
    [InlineData("""{"isSuccess":"true","value":5}""")]
    [InlineData("""{"isSuccess":1,"value":5}""")]
    [InlineData("""{"isSuccess":{},"value":5}""")]
    [InlineData("""{"isSuccess":true}""")]
    [InlineData("""{"isSuccess":true,"value":null}""")]
    [InlineData("""{"isSuccess":true,"value":"x"}""")]
    [InlineData("""{"isSuccess":true,"value":5""")]
    [InlineData("""{"isSuccess":true,"value":5,"error":{"code":"c","message":"m","type":"Failure"}}""")]
    [InlineData("""{"isSuccess":false}""")]
    [InlineData("""{"isSuccess":false,"value":5}""")]
    [InlineData("""{"isSuccess":false,"error":null}""")]
    [InlineData("""{"isSuccess":false,"error":"boom"}""")]
    [InlineData("""{"isSuccess":false,"error":[]}""")]
    [InlineData("""{"isSuccess":false,"error":{}}""")]
    [InlineData("""{"isSuccess":false,"error":{"message":"m","type":"Failure"}}""")]
    [InlineData("""{"isSuccess":false,"error":{"code":"c","type":"Failure"}}""")]
    [InlineData("""{"isSuccess":false,"error":{"code":null,"message":"m","type":"Failure"}}""")]
    [InlineData("""{"isSuccess":false,"error":{"code":"c","message":"m","type":"Boh"}}""")]
    [InlineData("""{"isSuccess":false,"error":{"code":"c","message":"m","type":""}}""")]
    [InlineData("""{"isSuccess":false,"error":{"code":"c","message":"m","type":null}}""")]
    [InlineData("""{"isSuccess":false,"error":{"code":"c","message":"m","type":1}}""")]
    [InlineData("""{"isSuccess":false,"error":{"code":"c","message":"m","type":"1"}}""")]
    [InlineData("""{"isSuccess":false,"error":{"code":"c","message":"m","type":"Validation, NotFound"}}""")]
    public void Malformed_Throws(string json) =>
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Result<int>>(json, Options));

    [Fact]
    public void UndefinedErrorType_ThrowsOnWrite() =>
        Assert.ThrowsAny<JsonException>(() =>
            JsonSerializer.Serialize(Result.Failure<int>(new Error("X", "x", (ErrorType)99)), Options));

    [Fact]
    public void ErrorWithoutCodeOrMessage_ThrowsOnWrite()
    {
        foreach (var error in new[] { Error.Failure(null!, "x"), Error.Failure("X", null!) })
            Assert.Throws<JsonException>(() => JsonSerializer.Serialize(Result.Failure<int>(error), Options));
    }

    [Fact]
    public async Task Stream_ReadInSmallBlocks_RoundTrips()
    {
        var options = new JsonSerializerOptions { DefaultBufferSize = 16 }.AddRailway();
        var text = new string('x', 5_000);
        Result<Address>[] results =
        [
            Result.Success(new Address(text, Maybe<string>.None())),
            Result.Failure<Address>(Error.NotFound("X", text)),
        ];

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(results, options)));

        Assert.Equal(results, await JsonSerializer.DeserializeAsync<Result<Address>[]>(stream, options));
    }
}
