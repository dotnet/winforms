// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

#nullable disable

namespace System.ComponentModel.Design.Tests;

public class DesignerActionItemCollectionTests
{
    [Fact]
    public void DesignerActionItemCollection_Ctor_Default()
    {
        DesignerActionItemCollection collection = [];
        Assert.Empty(collection);
    }

    [Fact]
    public void DesignerActionItemCollection_Add_DesignerActionItem_Success()
    {
        DesignerActionItemCollection collection = [];

        SubDesignerActionItem value1 = new("displayName", "category", "description");
        collection.Add(value1);
        Assert.Same(value1, Assert.Single(collection));
        Assert.Same(value1, collection[0]);
        Assert.True(collection.Contains(value1));
        Assert.Equal(0, collection.IndexOf(value1));

        SubDesignerActionItem value2 = new("displayName", "category", "description");
        collection.Add(value2);
        Assert.Equal(new object[] { value1, value2 }, collection.Cast<object>());
        Assert.True(collection.Contains(value2));
        Assert.Equal(1, collection.IndexOf(value2));
    }

    [Fact]
    public void DesignerActionItemCollection_Add_NullValue_ThrowsArgumentNullException()
    {
        DesignerActionItemCollection collection = [];
        Assert.Throws<ArgumentNullException>("value", () => collection.Add(null));
    }

    [Fact]
    public void DesignerActionItemCollection_Insert_DesignerActionItem_Success()
    {
        DesignerActionItemCollection collection = [];

        SubDesignerActionItem value1 = new("displayName", "category", "description");
        collection.Insert(0, value1);
        Assert.Same(value1, Assert.Single(collection));
        Assert.Same(value1, collection[0]);
        Assert.True(collection.Contains(value1));
        Assert.Equal(0, collection.IndexOf(value1));

        SubDesignerActionItem value2 = new("displayName", "category", "description");
        collection.Insert(0, value2);
        Assert.Equal(new object[] { value2, value1 }, collection.Cast<object>());
        Assert.True(collection.Contains(value2));
        Assert.Equal(0, collection.IndexOf(value2));
    }

    [Fact]
    public void DesignerActionItemCollection_Insert_NullValue_ThrowsArgumentNullException()
    {
        DesignerActionItemCollection collection = [];
        Assert.Throws<ArgumentNullException>("value", () => collection.Insert(0, null));
    }

    [Fact]
    public void DesignerActionItemCollection_Remove_Invoke_Success()
    {
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem value = new("displayName", "category", "description");
        SubDesignerActionItem remaining = new("displayName", "category", "description");
        collection.Add(value);
        collection.Add(remaining);

        // Removing one item must preserve the identity and position of the other.
        collection.Remove(value);
        Assert.Same(remaining, Assert.Single(collection));
        Assert.False(collection.Contains(value));
        Assert.Equal(-1, collection.IndexOf(value));
        Assert.Same(remaining, collection[0]);
    }

    [Fact]
    public void DesignerActionItemCollection_Remove_NullValue_ThrowsArgumentNullException()
    {
        DesignerActionItemCollection collection = [];
        Assert.Throws<ArgumentNullException>("value", () => collection.Remove(null));
    }

    [Fact]
    public void DesignerActionItemCollection_Item_Set_GetReturnsExpected()
    {
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem value1 = new("displayName", "category", "description");
        SubDesignerActionItem value2 = new("displayName", "category", "description");
        collection.Add(value1);
        Assert.Same(value1, Assert.Single(collection));

        collection[0] = value2;
        Assert.Same(value2, Assert.Single(collection));
        Assert.Same(value2, collection[0]);
        Assert.False(collection.Contains(value1));
        Assert.Equal(-1, collection.IndexOf(value1));
        Assert.True(collection.Contains(value2));
        Assert.Equal(0, collection.IndexOf(value2));
    }

    [Fact]
    public void DesignerActionItemCollection_Item_SetNull_ThrowsArgumentNullException()
    {
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem value = new("displayName", "category", "description");
        collection.Add(value);
        Assert.Throws<ArgumentNullException>("value", () => collection[0] = null);
    }

    [Fact]
    public void DesignerActionItemCollection_CopyTo_Invoke_Success()
    {
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem value = new("displayName", "category", "description");
        SubDesignerActionItem next = new("displayName", "category", "description");
        collection.Add(value);
        collection.Add(next);

        // Copying into an offset array must retain both item references in order.
        DesignerActionItem[] array = new DesignerActionItem[4];
        collection.CopyTo(array, 1);
        Assert.Null(array[0]);
        Assert.Same(value, array[1]);
        Assert.Same(next, array[2]);
        Assert.Null(array[3]);
    }

    [Fact]
    public void DesignerActionItemCollection_Insert_Middle_PreservesOrderAndIdentity()
    {
        // An insertion between existing items must shift only the following item.
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem first = new("first", "category", "description");
        SubDesignerActionItem middle = new("middle", "category", "description");
        SubDesignerActionItem last = new("last", "category", "description");
        Assert.Equal(0, collection.Add(first));
        Assert.Equal(1, collection.Add(last));

        collection.Insert(1, middle);
        collection.Insert(collection.Count, first);

        Assert.Collection(collection.Cast<DesignerActionItem>(),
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
    public void DesignerActionItemCollection_InvalidIndex_DoesNotChangeItems(int index)
    {
        // Invalid insertion and replacement indices must leave existing items untouched.
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem first = new("first", "category", "description");
        SubDesignerActionItem last = new("last", "category", "description");
        collection.Add(first);
        collection.Add(last);

        Assert.Throws<ArgumentOutOfRangeException>(() => collection.Insert(index, first));
        Assert.Throws<ArgumentOutOfRangeException>(() => collection[index] = first);
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = collection[index]);
        Assert.Throws<ArgumentOutOfRangeException>(() => collection[collection.Count] = first);
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = collection[collection.Count]);
        Assert.Collection(collection.Cast<DesignerActionItem>(),
            item => Assert.Same(first, item),
            item => Assert.Same(last, item));
    }

    [Fact]
    public void DesignerActionItemCollection_CopyTo_InvalidDestination_DoesNotChangeItems()
    {
        // Invalid destinations cannot modify the source collection or the target array.
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem first = new("first", "category", "description");
        SubDesignerActionItem last = new("last", "category", "description");
        collection.Add(first);
        collection.Add(last);
        DesignerActionItem[] destination = new DesignerActionItem[2];

        Assert.Throws<ArgumentNullException>(() => collection.CopyTo(null, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => collection.CopyTo(destination, -1));
        Assert.Throws<ArgumentException>(() => collection.CopyTo(destination, 1));
        Assert.All(destination, Assert.Null);
        Assert.Collection(collection.Cast<DesignerActionItem>(),
            item => Assert.Same(first, item),
            item => Assert.Same(last, item));
    }

    [Fact]
    public void DesignerActionItemCollection_IList_WrongType_DoesNotChangeItems()
    {
        // The untyped interface must reject alien items without corrupting typed access.
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem first = new("first", "category", "description");
        SubDesignerActionItem last = new("last", "category", "description");
        collection.Add(first);
        collection.Add(last);
        IList list = collection;

        Assert.Throws<ArgumentException>(() => list.Add(new object()));
        Assert.Throws<ArgumentException>(() => list.Insert(1, new object()));
        Assert.Throws<ArgumentException>(() => list[0] = new object());
        Assert.Collection(collection.Cast<DesignerActionItem>(),
            item => Assert.Same(first, item),
            item => Assert.Same(last, item));
        Assert.False(list.Contains(new object()));
        Assert.Equal(-1, list.IndexOf(new object()));

        Assert.Throws<ArgumentNullException>(() => list.Add(null));
        Assert.Throws<ArgumentNullException>(() => list.Insert(1, null));
        Assert.Throws<ArgumentNullException>(() => list[0] = null);
        Assert.Collection(collection.Cast<DesignerActionItem>(),
            item => Assert.Same(first, item),
            item => Assert.Same(last, item));
    }

    [Fact]
    public void DesignerActionItemCollection_RemoveAt_UncheckedEntry_Succeeds()
    {
        // A derived collection can still remove a legacy entry stored through InnerList.
        UncheckedDesignerActionItemCollection collection = new();
        collection.AddUnchecked(new object());
        collection.RemoveAt(0);

        Assert.Empty(collection);
    }

    /// <summary>
    ///  Exposes the inherited storage for testing removal of legacy untyped entries.
    /// </summary>
    private class UncheckedDesignerActionItemCollection : DesignerActionItemCollection
    {
        public void AddUnchecked(object value) => InnerList.Add(value);
    }

    [Fact]
    public void DesignerActionItemCollection_Contains_NoSuchValue_ReturnsFalse()
    {
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem value = new("displayName", "category", "description");
        collection.Add(value);

        Assert.False(collection.Contains(new SubDesignerActionItem("displayName", "category", "description")));
        Assert.False(collection.Contains(null));
    }

    [Fact]
    public void DesignerActionItemCollection_IndexOf_NoSuchValue_ReturnsNegativeOne()
    {
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem value = new("displayName", "category", "description");
        collection.Add(value);

        Assert.Equal(-1, collection.IndexOf(new SubDesignerActionItem("displayName", "category", "description")));
        Assert.Equal(-1, collection.IndexOf(null));
    }

    [Fact]
    public void DesignerActionItemCollection_Clear_Success()
    {
        DesignerActionItemCollection collection = [];
        SubDesignerActionItem value = new("displayName", "category", "description");
        collection.Add(value);

        collection.Clear();
        Assert.Empty(collection);

        // Clear again.
        collection.Clear();
        Assert.Empty(collection);
    }

    private class SubDesignerActionItem : DesignerActionItem
    {
        public SubDesignerActionItem(string displayName, string category, string description) : base(displayName, category, description)
        {
        }
    }
}
