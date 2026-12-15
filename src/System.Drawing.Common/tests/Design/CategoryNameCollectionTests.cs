// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.Drawing.Design.Tests;

public class CategoryNameCollectionTests
{
    [Fact]
    public void Ctor_StringArray()
    {
        string[] value = ["1", "2", "3"];
        CategoryNameCollection collection = new(value);
        Assert.Equal(value, collection.Cast<string>());
    }

    [Fact]
    public void Ctor_CategoryNameCollection()
    {
        string[] value = ["1", "2", "3"];
        CategoryNameCollection sourceCollection = new(value);

        CategoryNameCollection collection = new(sourceCollection);
        Assert.Equal(value, collection.Cast<string>());
    }

    [Fact]
    public void Indexer_Get_ReturnsExpected()
    {
        string[] value = ["1", "2", "3"];
        CategoryNameCollection sourceCollection = new(value);

        for (int i = 0; i < sourceCollection.Count; i++)
        {
            string expectedValue = value[i];
            Assert.Equal(expectedValue, sourceCollection[i]);
            Assert.True(sourceCollection.Contains(expectedValue));
            Assert.Equal(i, sourceCollection.IndexOf(expectedValue));
        }
    }

    [Fact]
    public void CopyTo_Valid_Success()
    {
        string[] value = ["1", "2", "3"];
        CategoryNameCollection sourceCollection = new(value);

        string[] destination = new string[5];
        sourceCollection.CopyTo(destination, 1);

        Assert.Equal(new string[] { null, "1", "2", "3", null }, destination);
    }

    // Constructing from a null array or a null collection is rejected rather than producing an empty collection.
    [Fact]
    public void Ctor_NullArgument_ThrowsArgumentNullException()
    {
        Action fromArray = () => new CategoryNameCollection((string[])null!);
        Action fromCollection = () => new CategoryNameCollection((CategoryNameCollection)null!);

        fromArray.Should().Throw<ArgumentNullException>();
        fromCollection.Should().Throw<ArgumentNullException>();
    }

    // An empty input array yields an empty collection that reports no matches and copies nothing.
    [Fact]
    public void Ctor_EmptyArray_CreatesEmptyCollection()
    {
        CategoryNameCollection collection = new([]);

        collection.Count.Should().Be(0);
        collection.Cast<string>().Should().BeEmpty();
        collection.Contains("1").Should().BeFalse();
        collection.Contains(null!).Should().BeFalse();
        collection.IndexOf("1").Should().Be(-1);

        string[] destination = ["x"];
        collection.CopyTo(destination, 1);
        destination.Should().Equal("x");

        new CategoryNameCollection(collection).Count.Should().Be(0);
    }

    // The collection snapshots its input, so later changes to the source array do not leak into it.
    [Fact]
    public void Ctor_StringArray_CopiesValues()
    {
        string[] value = ["1", "2"];
        CategoryNameCollection collection = new(value);

        value[0] = "changed";

        collection[0].Should().Be("1");
        collection.Contains("changed").Should().BeFalse();
    }

    // Order, duplicates and null entries are preserved exactly as supplied, including through the copy constructor.
    [Fact]
    public void Ctor_DuplicatesAndNulls_PreservesOrder()
    {
        string[] value = ["b", null!, "a", "b", null!];
        CategoryNameCollection collection = new(value);
        CategoryNameCollection copy = new(collection);

        collection.Count.Should().Be(5);
        collection.Cast<string>().Should().Equal(value);
        copy.Count.Should().Be(5);
        copy.Cast<string>().Should().Equal(value);
        collection[1].Should().BeNull();
        copy[4].Should().BeNull();
    }

    // Lookups find null entries and return the first index when a value appears more than once.
    [Fact]
    public void Lookup_DuplicatesAndNulls_ReturnsFirstMatch()
    {
        CategoryNameCollection collection = new(["b", null!, "a", "b", null!]);

        collection.Contains("b").Should().BeTrue();
        collection.IndexOf("b").Should().Be(0);
        collection.Contains(null!).Should().BeTrue();
        collection.IndexOf(null!).Should().Be(1);
        collection.IndexOf("a").Should().Be(2);
    }

    // Lookups use ordinal value equality: equal strings from another instance match, while different case,
    // strings that only differ by an ignorable character, or absent values do not.
    [Fact]
    public void Lookup_ValueEquality_IsCaseSensitive()
    {
        CategoryNameCollection collection = new(["Layout", "Appearance"]);
        string equalInstance = new(['L', 'a', 'y', 'o', 'u', 't']);

        collection.Contains(equalInstance).Should().BeTrue();
        collection.IndexOf(equalInstance).Should().Be(0);
        collection.Contains("layout").Should().BeFalse();
        collection.IndexOf("layout").Should().Be(-1);
        collection.Contains("Lay\0out").Should().BeFalse();
        collection.IndexOf("Lay\0out").Should().Be(-1);
        collection.Contains("Behavior").Should().BeFalse();
        collection.IndexOf("Behavior").Should().Be(-1);
        collection.Contains(null!).Should().BeFalse();
        collection.IndexOf(null!).Should().Be(-1);
    }

    // Reading an index outside the populated range throws instead of returning a value.
    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void Indexer_InvalidIndex_ThrowsArgumentOutOfRangeException(int index)
    {
        CategoryNameCollection collection = new(["1", "2", "3"]);

        collection.Invoking(c => c[index]).Should().Throw<ArgumentOutOfRangeException>();
    }

    // Copying into a destination that exactly fits, from the start or a later index, fills only the target slots.
    [Fact]
    public void CopyTo_ExactFit_Success()
    {
        CategoryNameCollection collection = new(["1", null!, "1"]);

        string[] fromStart = ["x", "y", "z"];
        collection.CopyTo(fromStart, 0);
        fromStart.Should().Equal(new string[] { "1", null, "1" });

        string[] fromOffset = ["x", "y", "z", "w"];
        collection.CopyTo(fromOffset, 1);
        fromOffset.Should().Equal(new string[] { "x", "1", null, "1" });
    }

    // A null destination array is rejected.
    [Fact]
    public void CopyTo_NullArray_ThrowsArgumentNullException()
    {
        CategoryNameCollection collection = new(["1"]);

        collection.Invoking(c => c.CopyTo(null!, 0)).Should().Throw<ArgumentNullException>();
    }

    // A negative destination index is rejected and leaves the destination untouched.
    [Fact]
    public void CopyTo_NegativeIndex_ThrowsArgumentOutOfRangeException()
    {
        CategoryNameCollection collection = new(["1"]);
        string[] destination = ["x", "y"];

        collection.Invoking(c => c.CopyTo(destination, -1)).Should().Throw<ArgumentOutOfRangeException>();
        destination.Should().Equal("x", "y");
    }

    // A destination without enough room after the index is rejected and left untouched.
    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(3, 3)]
    [InlineData(3, 4)]
    public void CopyTo_InsufficientSpace_ThrowsArgumentException(int length, int index)
    {
        CategoryNameCollection collection = new(["1", "2", "3"]);
        string[] destination = new string[length];

        collection.Invoking(c => c.CopyTo(destination, index)).Should().ThrowExactly<ArgumentException>();
        destination.Should().OnlyContain(s => s == null);
    }

    // The collection is read-only: it exposes no mutable list interface, is not synchronized,
    // and its non-generic copy and enumeration return the stored values in order.
    [Fact]
    public void Collection_IsReadOnlyCollection()
    {
        CategoryNameCollection collection = new(["1", null!, "1"]);
        ICollection iCollection = collection;

        collection.Should().NotBeAssignableTo<IList>();
        iCollection.IsSynchronized.Should().BeFalse();
        iCollection.SyncRoot.Should().NotBeNull();

        object[] destination = new object[4];
        iCollection.CopyTo(destination, 1);
        destination.Should().Equal(new object[] { null, "1", null, "1" });

        IEnumerator enumerator = collection.GetEnumerator();
        List<object> enumerated = [];
        while (enumerator.MoveNext())
        {
            enumerated.Add(enumerator.Current);
        }

        enumerated.Should().Equal(new object[] { "1", null, "1" });
    }
}
