// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.Drawing.Printing.Tests;

/// <summary>
///  Tests the managed collection without querying a printer.
/// </summary>
public class PaperSizeCollectionTests
{
    [Fact]
    public void Ctor_EmptyArray_CreatesEmptyCollection()
    {
        // An empty collection has no entries to enumerate, index, or copy.
        var collection = new PrinterSettings.PaperSizeCollection([]);
        ICollection items = collection;

        collection.Count.Should().Be(0);
        items.Count.Should().Be(0);
        Assert.False(collection.GetEnumerator().MoveNext());
        Assert.Throws<IndexOutOfRangeException>(() => collection[0]);
        collection.CopyTo([], 0);
        items.CopyTo(Array.Empty<object>(), 0);
    }

    [Fact]
    public void Ctor_Array_PreservesItemsAndExposesCollectionFlags()
    {
        // Both views report the supplied count, and indexing reflects the original array and later slot replacements.
        PaperSize first = new();
        PaperSize second = new();
        PaperSize[] source = [first, second];
        var collection = new PrinterSettings.PaperSizeCollection(source);
        ICollection items = collection;

        Assert.Equal(2, collection.Count);
        Assert.Equal(2, items.Count);
        Assert.Same(first, collection[0]);
        Assert.Same(second, collection[1]);
        Assert.False(items.IsSynchronized);
        Assert.Same(collection, items.SyncRoot);

        PaperSize replacement = new();
        source[1] = replacement;
        Assert.Same(replacement, collection[1]);
    }

    [Fact]
    public void Ctor_NullArray_DefersFailureUntilUse()
    {
        // The constructor retains a null array; reading the count then requires an array.
        var collection = new PrinterSettings.PaperSizeCollection(null!);

        Assert.Throws<NullReferenceException>(() => collection.Count);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Item_InvalidIndex_ThrowsIndexOutOfRangeException(int index)
    {
        // Neither a negative index nor the index just past the last entry can be read.
        var collection = new PrinterSettings.PaperSizeCollection([new PaperSize()]);

        Assert.Throws<IndexOutOfRangeException>(() => collection[index]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Add_AppendsItemAndReturnsNewCount(bool startEmpty)
    {
        // Adding to either an empty or a populated collection appends the same instance and returns the new count.
        PaperSize first = new();
        PaperSize second = new();
        PaperSize added = new();
        var collection = new PrinterSettings.PaperSizeCollection(startEmpty ? [] : [first, second]);
        int expectedCount = startEmpty ? 1 : 3;

        Assert.Equal(expectedCount, collection.Add(added));
        Assert.Equal(expectedCount, collection.Count);
        Assert.Equal(expectedCount, ((ICollection)collection).Count);
        Assert.Same(added, collection[expectedCount - 1]);
        if (!startEmpty)
        {
            Assert.Same(first, collection[0]);
            Assert.Same(second, collection[1]);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetEnumerator_EnumeratesIndependentlyAndRestartsAfterReset(bool throughInterface)
    {
        // Each entry point creates independent cursors that visit the original instances in order and can be reset.
        PaperSize first = new();
        PaperSize second = new();
        var collection = new PrinterSettings.PaperSizeCollection([first, second]);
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
        // Each overload copies the original instances in order without overwriting the destination tail.
        PaperSize first = new();
        PaperSize second = new();
        PaperSize extra = new();
        var collection = new PrinterSettings.PaperSizeCollection([first, second]);
        PaperSize[] typedDestination = [new(), new(), extra];
        object[] interfaceDestination = [new(), new(), extra];

        collection.CopyTo(typedDestination, 0);
        ((ICollection)collection).CopyTo(interfaceDestination, 0);

        Assert.Same(first, typedDestination[0]);
        Assert.Same(second, typedDestination[1]);
        Assert.Same(extra, typedDestination[2]);
        Assert.Same(first, interfaceDestination[0]);
        Assert.Same(second, interfaceDestination[1]);
        Assert.Same(extra, interfaceDestination[2]);
    }

    [Fact]
    public void CopyTo_InvalidArguments_Throws()
    {
        // Neither overload can copy to a null or short destination, or accept a negative index.
        var collection = new PrinterSettings.PaperSizeCollection([new PaperSize()]);
        ICollection items = collection;
        PaperSize[] typedDestination = new PaperSize[1];
        object[] interfaceDestination = new object[1];

        Assert.Throws<ArgumentNullException>(() => collection.CopyTo(null!, 0));
        Assert.Throws<ArgumentNullException>(() => items.CopyTo(null!, 0));
        Assert.Throws<ArgumentException>(() => collection.CopyTo([], 0));
        Assert.Throws<ArgumentException>(() => items.CopyTo(Array.Empty<object>(), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => collection.CopyTo(typedDestination, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => items.CopyTo(interfaceDestination, -1));
    }

    [Fact]
    public void ICollectionCopyTo_IncompatibleDestination_Throws()
    {
        // The interface overload accepts Array, but copying requires a compatible element type and rank.
        ICollection items = new PrinterSettings.PaperSizeCollection([new PaperSize()]);

        Assert.Throws<ArrayTypeMismatchException>(() => items.CopyTo(new string[1], 0));
        Assert.Throws<RankException>(() => items.CopyTo(new PaperSize[1, 1], 0));
    }
}
