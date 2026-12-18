// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

#nullable disable

namespace System.ComponentModel.Design.Tests;

public class DesignerActionListCollectionTests
{
    [Fact]
    public void DesignerActionListCollection_Ctor_Default()
    {
        DesignerActionListCollection collection = new();
        Assert.Empty(collection);
    }

    public static IEnumerable<TheoryDataRow<DesignerActionList[]>> Ctor_DesignerActionListArray_TestData()
    {
        yield return new(Array.Empty<DesignerActionList>());
        yield return new(new DesignerActionList[] { new(null), null });
    }

    [Theory]
    [MemberData(nameof(Ctor_DesignerActionListArray_TestData))]
    public void DesignerActionListCollection_Ctor_DesignerActionListArray(DesignerActionList[] value)
    {
        DesignerActionListCollection collection = new(value);
        Assert.Equal(value, collection.Cast<object>());
    }

    [Fact]
    public void DesignerActionListCollection_Ctor_NullValue_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("value", () => new DesignerActionListCollection(null));
    }

    [Fact]
    public void DesignerActionListCollection_Add_DesignerActionList_Success()
    {
        DesignerActionListCollection collection = new();

        DesignerActionList value1 = new(null);
        collection.Add(value1);
        Assert.Same(value1, Assert.Single(collection));
        Assert.Same(value1, collection[0]);
        Assert.True(collection.Contains(value1));
        Assert.Equal(0, collection.IndexOf(value1));

        DesignerActionList value2 = new(null);
        collection.Add(value2);
        Assert.Equal(new object[] { value1, value2 }, collection.Cast<object>());
        Assert.True(collection.Contains(value2));
        Assert.Equal(1, collection.IndexOf(value2));

        collection.Add(null);
        Assert.Equal(new object[] { value1, value2, null }, collection.Cast<object>());
        Assert.True(collection.Contains(null));
        Assert.Equal(2, collection.IndexOf(null));
    }

    [Theory]
    [MemberData(nameof(Ctor_DesignerActionListArray_TestData))]
    public void DesignerActionListCollection_AddRange_DesignerActionListArray_Success(DesignerActionList[] value)
    {
        DesignerActionListCollection collection = new();
        collection.AddRange(value);
        Assert.Equal(value, collection.Cast<object>());

        // Add again.
        collection.AddRange(value);
        Assert.Equal(value.Concat(value), collection.Cast<object>());
    }

    [Theory]
    [MemberData(nameof(Ctor_DesignerActionListArray_TestData))]
    public void DesignerActionListCollection_AddRange_DesignerActionListCollection_Success(DesignerActionList[] value)
    {
        DesignerActionListCollection collection = new();
        collection.AddRange(new DesignerActionListCollection(value));
        Assert.Equal(value, collection.Cast<object>());

        // Add again.
        collection.AddRange(new DesignerActionListCollection(value));
        Assert.Equal(value.Concat(value), collection.Cast<object>());
    }

    [Fact]
    public void DesignerActionListCollection_AddRange_NullValue_ThrowsArgumentNullException()
    {
        DesignerActionListCollection collection = new();
        Assert.Throws<ArgumentNullException>("value", () => collection.AddRange((DesignerActionList[])null));
        Assert.Throws<ArgumentNullException>("value", () => collection.AddRange((DesignerActionListCollection)null));
    }

    [Fact]
    public void DesignerActionListCollection_Insert_DesignerActionList_Success()
    {
        DesignerActionListCollection collection = new();

        DesignerActionList value1 = new(null);
        collection.Insert(0, value1);
        Assert.Same(value1, Assert.Single(collection));
        Assert.Same(value1, collection[0]);
        Assert.True(collection.Contains(value1));
        Assert.Equal(0, collection.IndexOf(value1));

        DesignerActionList value2 = new(null);
        collection.Insert(0, value2);
        Assert.Equal(new object[] { value2, value1 }, collection.Cast<object>());
        Assert.True(collection.Contains(value2));
        Assert.Equal(0, collection.IndexOf(value2));

        collection.Insert(1, null);
        Assert.Equal(new object[] { value2, null, value1 }, collection.Cast<object>());
        Assert.True(collection.Contains(null));
        Assert.Equal(1, collection.IndexOf(null));
    }

    [Fact]
    public void DesignerActionListCollection_Remove_Invoke_Success()
    {
        DesignerActionListCollection collection = new();
        DesignerActionList value = new(null);
        DesignerActionList remaining = new(null);
        collection.Add(value);
        collection.Add(remaining);

        // Removing one list must preserve the other list's reference and position.
        collection.Remove(value);
        Assert.Same(remaining, Assert.Single(collection));
        Assert.False(collection.Contains(value));
        Assert.Equal(-1, collection.IndexOf(value));

        collection.Add(null);
        collection.Remove(null);
        Assert.Same(remaining, Assert.Single(collection));
        Assert.False(collection.Contains(null));
        Assert.Equal(-1, collection.IndexOf(null));
    }

    [Fact]
    public void DesignerActionListCollection_Item_Set_GetReturnsExpected()
    {
        DesignerActionListCollection collection = new();
        DesignerActionList value1 = new(null);
        DesignerActionList value2 = new(null);
        collection.Add(value1);
        Assert.Same(value1, Assert.Single(collection));

        collection[0] = value2;
        Assert.Same(value2, Assert.Single(collection));
        Assert.Same(value2, collection[0]);
        Assert.False(collection.Contains(value1));
        Assert.Equal(-1, collection.IndexOf(value1));
        Assert.True(collection.Contains(value2));
        Assert.Equal(0, collection.IndexOf(value2));

        collection[0] = null;
        Assert.Null(Assert.Single(collection));
        Assert.Null(collection[0]);
        Assert.False(collection.Contains(value2));
        Assert.Equal(-1, collection.IndexOf(value2));
        Assert.True(collection.Contains(null));
        Assert.Equal(0, collection.IndexOf(null));
    }

    [Fact]
    public void DesignerActionListCollection_CopyTo_Invoke_Success()
    {
        DesignerActionListCollection collection = new();
        DesignerActionList value = new(null);
        DesignerActionList next = new(null);
        collection.Add(value);
        collection.Add(next);

        // Copying into an offset array must retain both list references in order.
        DesignerActionList[] array = new DesignerActionList[4];
        collection.CopyTo(array, 1);
        Assert.Null(array[0]);
        Assert.Same(value, array[1]);
        Assert.Same(next, array[2]);
        Assert.Null(array[3]);
    }

    [Fact]
    public void DesignerActionListCollection_Insert_Middle_PreservesOrderAndIdentity()
    {
        // An insertion between existing lists must retain their references and order.
        DesignerActionListCollection collection = new();
        DesignerActionList first = new(null);
        DesignerActionList middle = new(null);
        DesignerActionList last = new(null);
        Assert.Equal(0, collection.Add(first));
        Assert.Equal(1, collection.Add(last));

        collection.Insert(1, middle);
        collection.Insert(collection.Count, first);

        Assert.Collection(collection.Cast<DesignerActionList>(),
            item => Assert.Same(first, item),
            item => Assert.Same(middle, item),
            item => Assert.Same(last, item),
            item => Assert.Same(first, item));
        Assert.True(collection.Contains(middle));
        Assert.Equal(1, collection.IndexOf(middle));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void DesignerActionListCollection_InvalidIndex_DoesNotChangeItems(int index)
    {
        // Invalid insertion and replacement indices must leave existing lists untouched.
        DesignerActionListCollection collection = new();
        DesignerActionList first = new(null);
        DesignerActionList last = new(null);
        collection.Add(first);
        collection.Add(last);

        Assert.Throws<ArgumentOutOfRangeException>(() => collection.Insert(index, first));
        Assert.Throws<ArgumentOutOfRangeException>(() => collection[index] = first);
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = collection[index]);
        Assert.Throws<ArgumentOutOfRangeException>(() => collection[collection.Count] = first);
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = collection[collection.Count]);
        Assert.Collection(collection.Cast<DesignerActionList>(),
            item => Assert.Same(first, item),
            item => Assert.Same(last, item));
    }

    [Fact]
    public void DesignerActionListCollection_CopyTo_InvalidDestination_DoesNotChangeItems()
    {
        // Invalid destinations cannot modify the source collection or the target array.
        DesignerActionListCollection collection = new();
        DesignerActionList first = new(null);
        DesignerActionList last = new(null);
        collection.Add(first);
        collection.Add(last);
        DesignerActionList[] destination = new DesignerActionList[2];

        Assert.Throws<ArgumentNullException>(() => collection.CopyTo(null, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => collection.CopyTo(destination, -1));
        Assert.Throws<ArgumentException>(() => collection.CopyTo(destination, 1));
        Assert.All(destination, Assert.Null);
        Assert.Collection(collection.Cast<DesignerActionList>(),
            item => Assert.Same(first, item),
            item => Assert.Same(last, item));
    }

    [Fact]
    public void DesignerActionListCollection_IList_WrongType_DoesNotChangeItems()
    {
        // The untyped interface must reject alien lists while still accepting null.
        DesignerActionListCollection collection = new();
        DesignerActionList first = new(null);
        DesignerActionList last = new(null);
        collection.Add(first);
        collection.Add(last);
        IList list = collection;

        Assert.Throws<ArgumentException>(() => list.Add(new object()));
        Assert.Throws<ArgumentException>(() => list.Insert(1, new object()));
        Assert.Throws<ArgumentException>(() => list[0] = new object());
        Assert.Collection(collection.Cast<DesignerActionList>(),
            item => Assert.Same(first, item),
            item => Assert.Same(last, item));
        Assert.False(list.Contains(new object()));
        Assert.Equal(-1, list.IndexOf(new object()));

        Assert.Equal(2, list.Add(null));
        list.Insert(1, null);
        list[0] = null;
        Assert.Collection(collection.Cast<DesignerActionList>(),
            Assert.Null,
            Assert.Null,
            item => Assert.Same(last, item),
            Assert.Null);
        Assert.True(collection.Contains(null));
        Assert.Equal(0, collection.IndexOf(null));
    }

    [Fact]
    public void DesignerActionListCollection_RemoveAt_UncheckedEntry_Succeeds()
    {
        // A derived collection can still remove a legacy entry stored through InnerList.
        UncheckedDesignerActionListCollection collection = new();
        collection.AddUnchecked(new object());
        collection.RemoveAt(0);

        Assert.Empty(collection);
    }

    /// <summary>
    ///  Exposes the inherited storage for testing removal of legacy untyped entries.
    /// </summary>
    private class UncheckedDesignerActionListCollection : DesignerActionListCollection
    {
        public void AddUnchecked(object value) => InnerList.Add(value);
    }

    [Fact]
    public void DesignerActionListCollection_Contains_NoSuchValue_ReturnsFalse()
    {
        DesignerActionListCollection collection = new();
        DesignerActionList value = new(null);
        collection.Add(value);

        Assert.False(collection.Contains(new DesignerActionList(null)));
        Assert.False(collection.Contains(null));
    }

    [Fact]
    public void DesignerActionListCollection_IndexOf_NoSuchValue_ReturnsNegativeOne()
    {
        DesignerActionListCollection collection = new();
        DesignerActionList value = new(null);
        collection.Add(value);

        Assert.Equal(-1, collection.IndexOf(new DesignerActionList(null)));
        Assert.Equal(-1, collection.IndexOf(null));
    }

    [Fact]
    public void DesignerActionListCollection_Clear_Success()
    {
        DesignerActionListCollection collection = new();
        DesignerActionList value = new(null);
        collection.Add(value);

        collection.Clear();
        Assert.Empty(collection);

        // Clear again.
        collection.Clear();
        Assert.Empty(collection);
    }
}
