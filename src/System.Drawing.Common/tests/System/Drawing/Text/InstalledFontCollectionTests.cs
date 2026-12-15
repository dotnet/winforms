// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;

namespace System.Drawing.Text.Tests;

public class InstalledFontCollectionTests
{
    [Fact]
    public void Ctor_Default()
    {
        using InstalledFontCollection fontCollection = new();
        Assert.NotEmpty(fontCollection.Families);
    }

    [Fact]
    public void Families_GetWhenDisposed_ReturnsNonEmpty()
    {
        InstalledFontCollection fontCollection = new();
        fontCollection.Dispose();

        Assert.NotEmpty(fontCollection.Families);
    }

    [Fact]
    public void Dispose_MultipleTimes_Nop()
    {
        InstalledFontCollection fontCollection = new();
        fontCollection.Dispose();
        fontCollection.Dispose();
    }

    // Every installed family has a name and appears only once. Each enumeration returns a new array of new wrappers
    // that the caller owns, and another installed collection instance enumerates the same families because all
    // instances share the same system collection.
    [Fact]
    public void Families_Get_ReturnsNamedDistinctFamiliesInNewWrappersEachTime()
    {
        using InstalledFontCollection fontCollection = new();
        using InstalledFontCollection otherCollection = new();

        FontFamily[] families = fontCollection.Families;
        FontFamily[] familiesAgain = fontCollection.Families;

        Assert.NotEmpty(families);
        Assert.NotSame(families, familiesAgain);
        Assert.All(families, family => Assert.False(string.IsNullOrWhiteSpace(family.Name)));
        Assert.Equal(families.Length, families.Distinct().Count());

        Assert.Empty(families.Intersect(familiesAgain, ReferenceEqualityComparer.Instance));
        Assert.Equal(GetSortedNames(families), GetSortedNames(familiesAgain));
        Assert.Equal(GetSortedNames(families), GetSortedNames(otherCollection.Families));
    }

    // Installed families are owned by the system, so disposing every enumerated wrapper (even repeatedly) does not
    // release the collection: it still enumerates the same families afterwards.
    [Fact]
    public void Families_DisposeReturnedFamilies_CollectionStillEnumeratesSameFamilies()
    {
        using InstalledFontCollection fontCollection = new();
        FontFamily[] families = fontCollection.Families;
        string[] expectedNames = GetSortedNames(families);

        foreach (FontFamily family in families)
        {
            family.Dispose();
            family.Dispose();
        }

        Assert.Equal(expectedNames, GetSortedNames(fontCollection.Families));
    }

    // The protected dispose path of an installed collection, whether called for disposal or finalization, must not
    // release the shared system collection: the collection keeps enumerating, families can still be looked up in it,
    // and other installed collection instances are unaffected.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dispose_ProtectedDisposeBool_DoesNotReleaseSystemCollection(bool disposing)
    {
        InstalledFontCollection fontCollection = new();
        using InstalledFontCollection otherCollection = new();
        string[] expectedNames = GetSortedNames(otherCollection.Families);

        InvokeProtectedDispose(fontCollection, disposing);
        InvokeProtectedDispose(fontCollection, disposing);
        fontCollection.Dispose();

        Assert.Equal(expectedNames, GetSortedNames(fontCollection.Families));
        Assert.Equal(expectedNames, GetSortedNames(otherCollection.Families));

        using FontFamily byName = new(expectedNames[0], fontCollection);
        Assert.Equal(expectedNames[0], byName.Name);
    }

    // The order of installed families is not part of the contract, so compare their sorted names.
    private static string[] GetSortedNames(FontFamily[] families) =>
        [.. families.Select(family => family.Name).Order(StringComparer.Ordinal)];

    private static void InvokeProtectedDispose(FontCollection fontCollection, bool disposing) =>
        typeof(FontCollection)
            .GetMethod("Dispose", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(bool)])!
            .Invoke(fontCollection, [disposing]);
}
