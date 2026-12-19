using System.Text;
using System.Text.Json;
using Railway.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.Json.Tests;

public class ResultJsonTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddRailway();

    private sealed record Address(string StreetName, Maybe<string> ZipCode);

    private sealed record Job(int Id, Result<int> Outcome);

    private sealed record InsufficientFunds(decimal Missing) : Error("Funds.Insufficient", "Saldo insufficiente");

    private static Result<T> RoundTrip<T>(Result<T> result) =>
        JsonSerializer.Deserialize<Result<T>>(JsonSerializer.Serialize(result, Options), Options);

    [TestMethod]
    public void AddRailway_ReturnsTheSameOptions()
    {
        var options = new JsonSerializerOptions();

        Assert.AreSame(options, options.AddRailway());
    }

    [TestMethod]
    public void Success_HasValueOnly()
    {
        var json = JsonSerializer.Serialize(Result.Success(5), Options);

        Assert.AreEqual("""{"isSuccess":true,"value":5}""", json);
        Assert.AreEqual(Result.Success(5), JsonSerializer.Deserialize<Result<int>>(json, Options));
    }

    [TestMethod]
    public void Failure_HasErrorOnly()
    {
        var result = Result.Failure<int>(Error.Validation("Email.Invalid", "not valid", "email"));

        var json = JsonSerializer.Serialize(result, Options);

        Assert.AreEqual(
            """{"isSuccess":false,"error":{"code":"Email.Invalid","message":"not valid","type":"Validation","field":"email"}}""",
            json);
        Assert.AreEqual(result, JsonSerializer.Deserialize<Result<int>>(json, Options));
    }

    [TestMethod]
    public void Failure_OmitsNullField() =>
        Assert.AreEqual(
            """{"isSuccess":false,"error":{"code":"X","message":"x","type":"NotFound"}}""",
            JsonSerializer.Serialize(Result.Failure<int>(Error.NotFound("X", "x")), Options));

    [TestMethod]
    public void EveryErrorType_RoundTrips() =>
        TestAssert.All(Enum.GetValues<ErrorType>(), type =>
        {
            var result = Result.Failure<int>(new Error("X", "x", type));
            Assert.AreEqual(result, RoundTrip(result));
        });

    [TestMethod]
    public void SuccessWithNull_RoundTrips()
    {
        var result = RoundTrip(Result.Success<string?>(null));

        Assert.IsTrue(result.IsSuccess);
        Assert.IsNull(result.Value);
    }

    [TestMethod]
    public void Unit_RoundTrips()
    {
        Assert.AreEqual(Result.Success(Unit.Value), RoundTrip(Result.Success(Unit.Value)));
        Assert.IsTrue(RoundTrip(Result.Failure<Unit>(Error.Conflict("X", "x"))).IsFailure);
    }

    [TestMethod]
    public void Default_StaysAFailure() =>
        Assert.AreEqual(Error.None, RoundTrip(default(Result<int>)).Error);

    [TestMethod]
    public void Nested_RoundTrips()
    {
        var none = Result.Success(Maybe<int>.None());
        var some = Maybe<Result<int>>.Some(Error.Conflict("X", "x"));
        var job = new Job(1, Error.Forbidden("X", "x"));

        Assert.AreEqual(none, RoundTrip(none));
        Assert.AreEqual(some, JsonSerializer.Deserialize<Maybe<Result<int>>>(JsonSerializer.Serialize(some, Options), Options));
        Assert.AreEqual(job, JsonSerializer.Deserialize<Job>(JsonSerializer.Serialize(job, Options), Options));
    }

    [TestMethod]
    public void Value_FollowsCallerOptions_EnvelopeDoesNot()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseUpper }.AddRailway();
        var success = Result.Success(new Address("Via Roma", Maybe<string>.Some("20100")));
        var failure = Result.Failure<Address>(Error.Validation("X", "x", "zip"));

        var successJson = JsonSerializer.Serialize(success, options);
        var failureJson = JsonSerializer.Serialize(failure, options);

        Assert.AreEqual("""{"isSuccess":true,"value":{"STREET_NAME":"Via Roma","ZIP_CODE":"20100"}}""", successJson);
        Assert.AreEqual(
            """{"isSuccess":false,"error":{"code":"X","message":"x","type":"Validation","field":"zip"}}""", failureJson);
        Assert.AreEqual(success, JsonSerializer.Deserialize<Result<Address>>(successJson, options));
        Assert.AreEqual(failure, JsonSerializer.Deserialize<Result<Address>>(failureJson, options));
    }

    [TestMethod]
    public void DerivedError_WritesBaseFieldsOnly_AndIsReadAsError()
    {
        var json = JsonSerializer.Serialize(Result.Failure<int>(new InsufficientFunds(12.5m)), Options);

        Assert.AreEqual(
            """{"isSuccess":false,"error":{"code":"Funds.Insufficient","message":"Saldo insufficiente","type":"Failure"}}""",
            json);
        Assert.AreEqual(
            Error.Failure("Funds.Insufficient", "Saldo insufficiente"),
            JsonSerializer.Deserialize<Result<int>>(json, Options).Error);
    }

    [TestMethod]
    public void ExceptionError_KeepsMessageButNotException()
    {
        var result = Result.Failure<int>(new ExceptionError(new InvalidOperationException("boom")));

        Assert.AreEqual(
            """{"isSuccess":false,"error":{"code":"Exception","message":"boom","type":"Unexpected"}}""",
            JsonSerializer.Serialize(result, Options));
    }

        [TestMethod]
        [DataRow("""{"value":5,"isSuccess":true}""")]
    [DataRow("""{"extra":{"isSuccess":false,"a":[1,{}]},"isSuccess":true,"more":[[1],2],"value":5,"last":null}""")]
    [DataRow("""{"isSuccess":true,"value":5,"error":null}""")]
    public void Success_IgnoresOrderAndUnknownProperties(string json) =>
        Assert.AreEqual(Result.Success(5), JsonSerializer.Deserialize<Result<int>>(json, Options));

        [TestMethod]
        [DataRow("""{"error":{"field":"f","type":"Conflict","message":"m","code":"c"},"isSuccess":false}""")]
    [DataRow("""{"isSuccess":false,"error":{"extra":{"code":1},"code":"c","message":"m","type":"Conflict","field":"f"}}""")]
    [DataRow("""{"value":null,"isSuccess":false,"error":{"code":"c","message":"m","type":"Conflict","field":"f"}}""")]
    public void Failure_IgnoresOrderAndUnknownProperties(string json) =>
        Assert.AreEqual(
            Result.Failure<int>(new Error("c", "m", ErrorType.Conflict, "f")),
            JsonSerializer.Deserialize<Result<int>>(json, Options));

        [TestMethod]
        [DataRow("")]
    [DataRow("null")]
    [DataRow("5")]
    [DataRow("[]")]
    [DataRow("{}")]
    [DataRow("""{"value":5}""")]
    [DataRow("""{"error":{"code":"c","message":"m","type":"Failure"}}""")]
    [DataRow("""{"isSuccess":null,"value":5}""")]
    [DataRow("""{"isSuccess":"true","value":5}""")]
    [DataRow("""{"isSuccess":1,"value":5}""")]
    [DataRow("""{"isSuccess":{},"value":5}""")]
    [DataRow("""{"isSuccess":true}""")]
    [DataRow("""{"isSuccess":true,"value":null}""")]
    [DataRow("""{"isSuccess":true,"value":"x"}""")]
    [DataRow("""{"isSuccess":true,"value":5""")]
    [DataRow("""{"isSuccess":true,"value":5,"error":{"code":"c","message":"m","type":"Failure"}}""")]
    [DataRow("""{"isSuccess":false}""")]
    [DataRow("""{"isSuccess":false,"value":5}""")]
    [DataRow("""{"isSuccess":false,"error":null}""")]
    [DataRow("""{"isSuccess":false,"error":"boom"}""")]
    [DataRow("""{"isSuccess":false,"error":[]}""")]
    [DataRow("""{"isSuccess":false,"error":{}}""")]
    [DataRow("""{"isSuccess":false,"error":{"message":"m","type":"Failure"}}""")]
    [DataRow("""{"isSuccess":false,"error":{"code":"c","type":"Failure"}}""")]
    [DataRow("""{"isSuccess":false,"error":{"code":null,"message":"m","type":"Failure"}}""")]
    [DataRow("""{"isSuccess":false,"error":{"code":"c","message":"m","type":"Boh"}}""")]
    [DataRow("""{"isSuccess":false,"error":{"code":"c","message":"m","type":""}}""")]
    [DataRow("""{"isSuccess":false,"error":{"code":"c","message":"m","type":null}}""")]
    [DataRow("""{"isSuccess":false,"error":{"code":"c","message":"m","type":1}}""")]
    [DataRow("""{"isSuccess":false,"error":{"code":"c","message":"m","type":"1"}}""")]
    [DataRow("""{"isSuccess":false,"error":{"code":"c","message":"m","type":"Validation, NotFound"}}""")]
    public void Malformed_Throws(string json) =>
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<Result<int>>(json, Options));

    [TestMethod]
    public void UndefinedErrorType_ThrowsOnWrite() =>
        Assert.ThrowsException<JsonException>(() =>
            JsonSerializer.Serialize(Result.Failure<int>(new Error("X", "x", (ErrorType)99)), Options));

    [TestMethod]
    public void ErrorWithoutCodeOrMessage_ThrowsOnWrite()
    {
        foreach (var error in new[] { Error.Failure(null!, "x"), Error.Failure("X", null!) })
            Assert.ThrowsException<JsonException>(() => JsonSerializer.Serialize(Result.Failure<int>(error), Options));
    }

    [TestMethod]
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

        Assert.AreEqual(results, await JsonSerializer.DeserializeAsync<Result<Address>[]>(stream, options));
    }
}
