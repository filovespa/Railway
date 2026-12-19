using System.Text.Json;
using Railway.Core;
using Xunit;

namespace Railway.Json.Tests;

public class MaybeJsonTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddRailway();

    private sealed record Contact(string Name, Maybe<string> Email, Maybe<int> Age);

    [Fact]
    public void Some_IsTheBareValue()
    {
        Assert.Equal("5", JsonSerializer.Serialize(Maybe<int>.Some(5), Options));
        Assert.Equal(Maybe<int>.Some(5), JsonSerializer.Deserialize<Maybe<int>>("5", Options));
        Assert.Equal(Maybe<string>.Some(""), JsonSerializer.Deserialize<Maybe<string>>("\"\"", Options));
    }

    [Fact]
    public void None_IsNull()
    {
        Assert.Equal("null", JsonSerializer.Serialize(Maybe<int>.None(), Options));
        Assert.Equal(Maybe<int>.None(), JsonSerializer.Deserialize<Maybe<int>>("null", Options));
        Assert.Equal(Maybe<string>.None(), JsonSerializer.Deserialize<Maybe<string>>("null", Options));
    }

    [Fact]
    public void Property_RoundTrips()
    {
        var contact = new Contact("Ada", Maybe<string>.Some("ada@x.it"), Maybe<int>.None());

        var json = JsonSerializer.Serialize(contact, Options);

        Assert.Equal("""{"Name":"Ada","Email":"ada@x.it","Age":null}""", json);
        Assert.Equal(contact, JsonSerializer.Deserialize<Contact>(json, Options));
    }

    [Fact]
    public void MissingProperty_IsNone()
    {
        var contact = JsonSerializer.Deserialize<Contact>("""{"Name":"Ada"}""", Options)!;

        Assert.True(contact.Email.HasNoValue);
        Assert.True(contact.Age.HasNoValue);
    }

    [Fact]
    public void Array_KeepsEmptyItems()
    {
        Maybe<int>[] items = [Maybe<int>.Some(1), Maybe<int>.None(), Maybe<int>.Some(3)];

        var json = JsonSerializer.Serialize(items, Options);

        Assert.Equal("[1,null,3]", json);
        Assert.Equal(items, JsonSerializer.Deserialize<Maybe<int>[]>(json, Options));
    }

    [Theory]
    [InlineData("\"x\"")]
    [InlineData("{}")]
    [InlineData("")]
    public void WrongToken_Throws(string json) =>
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Maybe<int>>(json, Options));
}
