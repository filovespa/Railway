using System.Collections;

namespace Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Small MSTest-backed replacements for assertion forms that xUnit exposed directly.
/// </summary>
public static class TestAssert
{
    public static T IsType<T>(object? value)
    {
        Assert.IsInstanceOfType<T>(value, out var typed);
        return typed;
    }

    public static T Single<T>(IEnumerable<T> collection)
    {
        var items = collection.ToArray();
        Assert.AreEqual(1, items.Length);
        return items[0];
    }

    public static T Single<T>(IEnumerable<T> collection, Func<T, bool> predicate)
    {
        var items = collection.Where(predicate).ToArray();
        Assert.AreEqual(1, items.Length);
        return items[0];
    }

    public static void Empty(IEnumerable collection)
    {
        Assert.AreEqual(0, collection.Cast<object?>().Count());
    }

    public static void Contains<T>(IEnumerable<T> collection, Func<T, bool> predicate)
    {
        Assert.IsTrue(collection.Any(predicate), "The collection does not contain a matching item.");
    }

    public static void DoesNotContain<T>(IEnumerable<T> collection, Func<T, bool> predicate)
    {
        Assert.IsFalse(collection.Any(predicate), "The collection contains a matching item.");
    }

    public static void All<T>(IEnumerable<T> collection, Action<T> assertion)
    {
        Assert.IsNotNull(assertion);
        foreach (var item in collection)
            assertion(item);
    }
}
