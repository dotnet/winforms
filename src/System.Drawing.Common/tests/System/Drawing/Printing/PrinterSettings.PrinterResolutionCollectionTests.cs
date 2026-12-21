// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.Drawing.Printing.Tests;

/// <summary>
///  Tests the managed collection without querying an installed printer.
/// </summary>
public class PrinterResolutionCollectionTests
{
    private static PrinterResolution CreateResolution(PrinterResolutionKind kind, int x, int y) => new()
    {
        Kind = kind,
        X = x,
        Y = y
    };

    [Fact]
    public void Ctor_EmptyArray_CreatesEmptyCollection()
    {
        // An empty collection has no entries to enumerate, index, or copy.
        var collection = new PrinterSettings.PrinterResolutionCollection([]);
        ICollection items = collection;

        collection.Count.Should().Be(0);
        items.Count.Should().Be(0);
        Assert.False(collection.GetEnumerator().MoveNext());
        Assert.False(((IEnumerable)collection).GetEnumerator().MoveNext());
        Assert.Throws<IndexOutOfRangeException>(() => collection[0]);
        collection.CopyTo([], 0);
        items.CopyTo(Array.Empty<object>(), 0);
    }

    [Fact]
    public void Ctor_Array_PreservesItemsAndExposesCollectionFlags()
    {
        // Both views report the supplied count, indexing returns the original resolutions with their kinds and
        // dots-per-inch values, and later slot replacements in the supplied array are visible.
        PrinterResolution high = CreateResolution(PrinterResolutionKind.High, -4, -1);
        PrinterResolution draft = CreateResolution(PrinterResolutionKind.Draft, -1, -1);
        PrinterResolution custom = CreateResolution(PrinterResolutionKind.Custom, 600, 300);
        PrinterResolution[] source = [high, draft, custom];
        var collection = new PrinterSettings.PrinterResolutionCollection(source);
        ICollection items = collection;

        Assert.Equal(3, collection.Count);
        Assert.Equal(3, items.Count);
        Assert.Same(high, collection[0]);
        Assert.Same(draft, collection[1]);
        Assert.Same(custom, collection[2]);
        Assert.Equal(PrinterResolutionKind.High, collection[0].Kind);
        Assert.Equal(PrinterResolutionKind.Draft, collection[1].Kind);
        Assert.Equal(PrinterResolutionKind.Custom, collection[2].Kind);
        Assert.Equal(600, collection[2].X);
        Assert.Equal(300, collection[2].Y);
        Assert.False(items.IsSynchronized);
        Assert.Same(collection, items.SyncRoot);

        PrinterResolution replacement = CreateResolution(PrinterResolutionKind.Custom, 1200, 1200);
        source[1] = replacement;
        Assert.Same(replacement, collection[1]);
    }

    [Fact]
    public void Ctor_NullArray_DefersFailureUntilUse()
    {
        // The constructor retains a null array; reading the count or an entry then requires an array.
        var collection = new PrinterSettings.PrinterResolutionCollection(null!);

        Assert.Throws<NullReferenceException>(() => collection.Count);
        Assert.Throws<NullReferenceException>(() => collection[0]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void Item_InvalidIndex_ThrowsIndexOutOfRangeException(int index)
    {
        // Negative indices and indices at or beyond the entry count cannot be read.
        var collection = new PrinterSettings.PrinterResolutionCollection([new PrinterResolution()]);

        Assert.Throws<IndexOutOfRangeException>(() => collection[index]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Add_AppendsItemAndReturnsNewCount(bool startEmpty)
    {
        // Adding to either an empty or a populated collection appends the same instance, returns the new count,
        // keeps earlier entries in order for indexing and enumeration, and leaves the supplied array unchanged.
        PrinterResolution first = CreateResolution(PrinterResolutionKind.Medium, -3, -1);
        PrinterResolution second = CreateResolution(PrinterResolutionKind.Custom, 300, 300);
        PrinterResolution added = CreateResolution(PrinterResolutionKind.Custom, 1200, 600);
        PrinterResolution[] source = startEmpty ? [] : [first, second];
        var collection = new PrinterSettings.PrinterResolutionCollection(source);
        PrinterResolution[] expected = startEmpty ? [added] : [first, second, added];

        Assert.Equal(expected.Length, collection.Add(added));
        Assert.Equal(expected.Length, collection.Count);
        Assert.Equal(expected.Length, ((ICollection)collection).Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Same(expected[i], collection[i]);
        }

        List<object?> enumerated = [];
        foreach (object? item in collection)
        {
            enumerated.Add(item);
        }

        Assert.Equal(expected.Length, enumerated.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Same(expected[i], enumerated[i]);
        }

        Assert.Equal(startEmpty ? 0 : 2, source.Length);
        if (!startEmpty)
        {
            Assert.Same(first, source[0]);
            Assert.Same(second, source[1]);
        }
    }

    [Fact]
    public void Add_Null_AppendsNullEntry()
    {
        // The append method does not validate its argument, so a null entry is stored after the existing entries.
        PrinterResolution first = new();
        var collection = new PrinterSettings.PrinterResolutionCollection([first]);

        Assert.Equal(2, collection.Add(null!));
        Assert.Equal(2, collection.Count);
        Assert.Same(first, collection[0]);
        Assert.Null(collection[1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetEnumerator_EnumeratesIndependentlyAndRestartsAfterReset(bool throughInterface)
    {
        // Each entry point creates independent cursors that visit the original instances in order and can be reset.
        PrinterResolution first = CreateResolution(PrinterResolutionKind.Low, -2, -1);
        PrinterResolution second = CreateResolution(PrinterResolutionKind.Custom, 600, 600);
        var collection = new PrinterSettings.PrinterResolutionCollection([first, second]);
        IEnumerator enumerator = throughInterface ? ((IEnumerable)collection).GetEnumerator() : collection.GetEnumerator();

        Assert.True(enumerator.MoveNext());
        Assert.Same(first, enumerator.Current);

        IEnumerator other = throughInterface ? ((IEnumerable)collection).GetEnumerator() : collection.GetEnumerator();
        Assert.True(other.MoveNext());
        Assert.Same(first, other.Current);

        Assert.True(enumerator.MoveNext());
        Assert.Same(second, enumerator.Current);
        Assert.False(enumerator.MoveNext());
        Assert.True(other.MoveNext());
        Assert.Same(second, other.Current);
        Assert.False(other.MoveNext());

        enumerator.Reset();
        Assert.True(enumerator.MoveNext());
        Assert.Same(first, enumerator.Current);
    }

    [Fact]
    public void CopyTo_ZeroIndex_PreservesOrderAndLeavesRemainingSlotsUntouched()
    {
        // Each overload copies the original instances in order into exactly sized or larger typed or object
        // destinations without overwriting the destination tail.
        PrinterResolution first = CreateResolution(PrinterResolutionKind.High, -4, -1);
        PrinterResolution second = CreateResolution(PrinterResolutionKind.Custom, 300, 150);
        PrinterResolution extra = new();
        var collection = new PrinterSettings.PrinterResolutionCollection([first, second]);
        ICollection items = collection;
        PrinterResolution[] typedExactDestination = new PrinterResolution[2];
        object[] interfaceExactDestination = new object[2];
        PrinterResolution[] typedDestination = [new(), new(), extra];
        PrinterResolution[] interfaceTypedDestination = [new(), new(), extra];
        object[] interfaceObjectDestination = [new(), new(), extra];

        collection.CopyTo(typedExactDestination, 0);
        items.CopyTo(interfaceExactDestination, 0);
        collection.CopyTo(typedDestination, 0);
        items.CopyTo(interfaceTypedDestination, 0);
        items.CopyTo(interfaceObjectDestination, 0);

        Assert.Same(first, typedExactDestination[0]);
        Assert.Same(second, typedExactDestination[1]);
        Assert.Same(first, interfaceExactDestination[0]);
        Assert.Same(second, interfaceExactDestination[1]);
        Assert.Same(first, typedDestination[0]);
        Assert.Same(second, typedDestination[1]);
        Assert.Same(extra, typedDestination[2]);
        Assert.Same(first, interfaceTypedDestination[0]);
        Assert.Same(second, interfaceTypedDestination[1]);
        Assert.Same(extra, interfaceTypedDestination[2]);
        Assert.Same(first, interfaceObjectDestination[0]);
        Assert.Same(second, interfaceObjectDestination[1]);
        Assert.Same(extra, interfaceObjectDestination[2]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void CopyTo_PositiveIndex_CopiesAtDestinationOffset(int index)
    {
        // The index is the first destination slot, so each overload writes the entries in order starting there
        // (in the middle or flush with the end) and leaves every neighboring destination entry unchanged.
        PrinterResolution first = CreateResolution(PrinterResolutionKind.Draft, -1, -1);
        PrinterResolution second = CreateResolution(PrinterResolutionKind.Custom, 720, 360);
        var collection = new PrinterSettings.PrinterResolutionCollection([first, second]);
        ICollection items = collection;
        PrinterResolution[] sentinels = [new(), new(), new(), new()];
        PrinterResolution[] typedDestination = (PrinterResolution[])sentinels.Clone();
        PrinterResolution[] interfaceTypedDestination = (PrinterResolution[])sentinels.Clone();
        object[] interfaceObjectDestination = [.. sentinels];

        collection.CopyTo(typedDestination, index);
        items.CopyTo(interfaceTypedDestination, index);
        items.CopyTo(interfaceObjectDestination, index);

        foreach (object[] destination in new object[][] { typedDestination, interfaceTypedDestination, interfaceObjectDestination })
        {
            for (int i = 0; i < destination.Length; i++)
            {
                object expected = i == index ? first : i == index + 1 ? second : sentinels[i];
                Assert.Same(expected, destination[i]);
            }
        }
    }

    [Fact]
    public void CopyTo_EmptyCollection_AcceptsIndexAtDestinationEnd()
    {
        // Copying no entries is valid at any index up to the destination length and leaves the destination unchanged.
        var collection = new PrinterSettings.PrinterResolutionCollection([]);
        ICollection items = collection;
        PrinterResolution existing = new();
        PrinterResolution[] typedDestination = [existing, existing];
        object[] interfaceDestination = [existing, existing];

        collection.CopyTo(typedDestination, 2);
        items.CopyTo(interfaceDestination, 2);

        Assert.All(typedDestination, item => Assert.Same(existing, item));
        Assert.All(interfaceDestination, item => Assert.Same(existing, item));
        Assert.Throws<ArgumentException>(() => collection.CopyTo(typedDestination, 3));
        Assert.Throws<ArgumentException>(() => items.CopyTo(interfaceDestination, 3));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(int.MaxValue)]
    public void CopyTo_IndexWithoutRoomForAllEntries_ThrowsArgumentException(int index)
    {
        // A destination index that leaves too few slots, lies past the end, or would overflow when the entry count
        // is added, is rejected without a partial copy.
        var collection = new PrinterSettings.PrinterResolutionCollection([new PrinterResolution(), new PrinterResolution()]);
        ICollection items = collection;
        PrinterResolution[] typedDestination = new PrinterResolution[4];
        object[] interfaceDestination = new object[4];

        Assert.Throws<ArgumentException>(() => collection.CopyTo(typedDestination, index));
        Assert.Throws<ArgumentException>(() => items.CopyTo(interfaceDestination, index));
        Assert.All(typedDestination, item => Assert.Null(item));
        Assert.All(interfaceDestination, item => Assert.Null(item));
    }

    [Fact]
    public void CopyTo_InvalidArguments_Throws()
    {
        // Neither overload can copy to a null or short destination, or accept a negative destination index.
        var collection = new PrinterSettings.PrinterResolutionCollection([new PrinterResolution(), new PrinterResolution()]);
        ICollection items = collection;
        PrinterResolution[] typedDestination = new PrinterResolution[2];
        object[] interfaceDestination = new object[2];

        Assert.Throws<ArgumentNullException>(() => collection.CopyTo(null!, 0));
        Assert.Throws<ArgumentNullException>(() => items.CopyTo(null!, 0));
        Assert.Throws<ArgumentException>(() => collection.CopyTo(new PrinterResolution[1], 0));
        Assert.Throws<ArgumentException>(() => items.CopyTo(new object[1], 0));
        Assert.Throws<ArgumentOutOfRangeException>("destinationIndex", () => collection.CopyTo(typedDestination, -1));
        Assert.Throws<ArgumentOutOfRangeException>("destinationIndex", () => items.CopyTo(interfaceDestination, -1));
        Assert.All(typedDestination, item => Assert.Null(item));
        Assert.All(interfaceDestination, item => Assert.Null(item));
    }

    [Fact]
    public void ICollectionCopyTo_IncompatibleDestination_Throws()
    {
        // The interface overload accepts Array, but copying requires a compatible element type and rank.
        ICollection items = new PrinterSettings.PrinterResolutionCollection([new PrinterResolution()]);

        Assert.Throws<ArrayTypeMismatchException>(() => items.CopyTo(new string[1], 0));
        Assert.Throws<RankException>(() => items.CopyTo(new PrinterResolution[1, 1], 0));
    }
}
