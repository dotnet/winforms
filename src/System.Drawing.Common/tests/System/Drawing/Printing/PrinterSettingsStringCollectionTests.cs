// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.Drawing.Printing.Tests;

/// <summary>
///  Tests the managed printer-name collection without querying installed printers.
/// </summary>
public class PrinterSettingsStringCollectionTests
{
    [Fact]
    public void Add_AppendsToSnapshotAndUpdatesBothCounts()
    {
        // Changing the input array does not replace a stored name, and adding a duplicate appends it.
        string[] input = ["Office", "Lab"];
        PrinterSettings.StringCollection names = new(input);
        ICollection collection = names;

        input[0] = "Changed";
        Assert.Equal(2, names.Count);
        Assert.Equal(names.Count, collection.Count);

        Assert.Equal(3, names.Add("Lab"));
        Assert.Equal(3, names.Count);
        Assert.Equal(names.Count, collection.Count);
        Assert.Equal("Office", names[0]);
        Assert.Equal("Lab", names[1]);
        Assert.Equal("Lab", names[2]);
    }

    [Fact]
    public void ICollection_SynchronizationPropertiesRemainStableAfterAdd()
    {
        // Adding a printer name does not change the collection's synchronization properties.
        PrinterSettings.StringCollection names = new([]);
        ICollection collection = names;
        object syncRoot = collection.SyncRoot;

        Assert.NotNull(syncRoot);
        Assert.False(collection.IsSynchronized);
#pragma warning disable xUnit2013 // The Count property itself is under test.
        Assert.Equal(0, names.Count);
#pragma warning restore xUnit2013
        Assert.Equal(names.Count, collection.Count);

        Assert.Equal(1, names.Add("Office"));
#pragma warning disable xUnit2013 // The Count property itself is under test.
        Assert.Equal(1, collection.Count);
#pragma warning restore xUnit2013
        Assert.False(collection.IsSynchronized);
        Assert.Same(syncRoot, collection.SyncRoot);
    }

    [Fact]
    public void GetEnumerator_AllEntryPointsPreserveOrderAndDuplicates()
    {
        // Each entry point enumerates the appended name and preserves the original order and duplicates.
        PrinterSettings.StringCollection names = new(["Office", "Lab"]);
        names.Add("Lab");
        string[] expected = ["Office", "Lab", "Lab"];

        IEnumerator direct = names.GetEnumerator();
        IEnumerator nonGeneric = ((IEnumerable)names).GetEnumerator();
        using IEnumerator<string> generic = ((IEnumerable<string>)names).GetEnumerator();

        foreach (string name in expected)
        {
            Assert.True(direct.MoveNext());
            Assert.True(nonGeneric.MoveNext());
            Assert.True(generic.MoveNext());
            Assert.Equal(name, direct.Current);
            Assert.Equal(name, nonGeneric.Current);
            Assert.Equal(name, generic.Current);
        }

        Assert.False(direct.MoveNext());
        Assert.False(nonGeneric.MoveNext());
        Assert.False(generic.MoveNext());
    }

    [Fact]
    public void GetEnumerator_NonGenericCurrentAndResetBehaveAfterExhaustion()
    {
        // A non-generic iterator cannot expose a name outside traversal and can restart after exhaustion.
        PrinterSettings.StringCollection names = new(["Office", "Lab"]);
        IEnumerator enumerator = ((IEnumerable)names).GetEnumerator();

        Assert.Throws<InvalidOperationException>(() => enumerator.Current);
        Assert.True(enumerator.MoveNext());
        Assert.True(enumerator.MoveNext());
        Assert.False(enumerator.MoveNext());
        Assert.Throws<InvalidOperationException>(() => enumerator.Current);

        enumerator.Reset();
        Assert.Throws<InvalidOperationException>(() => enumerator.Current);
        Assert.True(enumerator.MoveNext());
        Assert.Equal("Office", enumerator.Current);
    }

    [Fact]
    public void CopyTo_NonZeroOffsetPreservesSurroundingEntries()
    {
        // Both copy overloads fill only the requested slice, including an appended duplicate.
        PrinterSettings.StringCollection names = new(["Office", "Lab"]);
        names.Add("Lab");
        string[] strings = ["Before", "", "", "", "After"];
        object[] objects = ["Before", "", "", "", "After"];

        names.CopyTo(strings, 1);
        ((ICollection)names).CopyTo(objects, 1);

        Assert.Equal(new[] { "Before", "Office", "Lab", "Lab", "After" }, strings);
        Assert.Equal(new object[] { "Before", "Office", "Lab", "Lab", "After" }, objects);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void Indexer_OutOfRange_ThrowsArgumentOutOfRangeException(int index)
    {
        // The printer-name indexer rejects positions before the first and just past the last name.
        PrinterSettings.StringCollection names = new(["Office", "Lab"]);

        Assert.Throws<ArgumentOutOfRangeException>(() => names[index]);
    }

    [Fact]
    public void CopyTo_NullDestinationInvalidOffsetOrInsufficientSpace_Throws()
    {
        // Both copy overloads reject a missing array, a negative offset, or too little space at the offset.
        PrinterSettings.StringCollection names = new(["Office", "Lab"]);
        ICollection collection = names;
        string[] destination = ["Before", "After"];

        Assert.Throws<ArgumentNullException>(() => names.CopyTo(null!, 0));
        Assert.Throws<ArgumentNullException>(() => collection.CopyTo(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => names.CopyTo(destination, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => collection.CopyTo(destination, -1));
        Assert.Throws<ArgumentException>(() => names.CopyTo(destination, 1));
        Assert.Throws<ArgumentException>(() => collection.CopyTo(destination, 1));
    }

    [Fact]
    public void ICollection_CopyTo_IncompatibleElementTypeOrRank_ThrowsArgumentException()
    {
        // The array-based copy rejects a destination that cannot hold a one-dimensional sequence of names.
        ICollection names = new PrinterSettings.StringCollection(["Office"]);

        Assert.Throws<ArgumentException>(() => names.CopyTo(new int[1], 0));
        Assert.Throws<ArgumentException>(() => names.CopyTo(new string[1, 1], 0));
    }
}
