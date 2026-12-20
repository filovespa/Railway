using System.Text.Json;
using Railway.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Railway.Json.Tests;

public class MaybeJsonTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddRailway();

    private sealed record Contact(string Name, Maybe<string> Email, Maybe<int> Age);

    [TestMethod]
    public void Some_IsTheBareValue()
    {
        Assert.AreEqual("5", JsonSerializer.Serialize(Maybe<int>.Some(5), Options));
        Assert.AreEqual(Maybe<int>.Some(5), JsonSerializer.Deserialize<Maybe<int>>("5", Options));
        Assert.AreEqual(Maybe<string>.Some(""), JsonSerializer.Deserialize<Maybe<string>>("\"\"", Options));
    }

    [TestMethod]
    public void None_IsNull()
    {
        Assert.AreEqual("null", JsonSerializer.Serialize(Maybe<int>.None(), Options));
        Assert.AreEqual(Maybe<int>.None(), JsonSerializer.Deserialize<Maybe<int>>("null", Options));
        Assert.AreEqual(Maybe<string>.None(), JsonSerializer.Deserialize<Maybe<string>>("null", Options));
    }

    [TestMethod]
    public void Property_RoundTrips()
    {
        var contact = new Contact("Ada", Maybe<string>.Some("ada@x.it"), Maybe<int>.None());

        var json = JsonSerializer.Serialize(contact, Options);

        Assert.AreEqual("""{"Name":"Ada","Email":"ada@x.it","Age":null}""", json);
        Assert.AreEqual(contact, JsonSerializer.Deserialize<Contact>(json, Options));
    }

    [TestMethod]
    public void MissingProperty_IsNone()
    {
        var contact = JsonSerializer.Deserialize<Contact>("""{"Name":"Ada"}""", Options)!;

        Assert.IsTrue(contact.Email.HasNoValue);
        Assert.IsTrue(contact.Age.HasNoValue);
    }

    [TestMethod]
    public void Array_KeepsEmptyItems()
    {
        Maybe<int>[] items = [Maybe<int>.Some(1), Maybe<int>.None(), Maybe<int>.Some(3)];

        var json = JsonSerializer.Serialize(items, Options);

        Assert.AreEqual("[1,null,3]", json);
        Assert.AreEqual(items, JsonSerializer.Deserialize<Maybe<int>[]>(json, Options));
    }

        [TestMethod]
        [DataRow("\"x\"")]
    [DataRow("{}")]
    [DataRow("")]
    public void WrongToken_Throws(string json) =>
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<Maybe<int>>(json, Options));
}
