// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using Moq;
using PublicDescriptor = System.ComponentModel.Design.DataSourceDescriptor;
using PublicDescriptors = System.ComponentModel.Design.DataSourceDescriptorCollection;
using PublicGroup = System.ComponentModel.Design.DataSourceGroup;
using PublicGroups = System.ComponentModel.Design.DataSourceGroupCollection;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the typed collection APIs shared by the public and in-box data-source collections.
/// </summary>
public abstract class DataSourceCollectionContractTests<TCollection, TItem>
    where TCollection : CollectionBase
    where TItem : class
{
    protected abstract TCollection CreateCollection();
    protected abstract TItem CreateItem();
    protected abstract Array CreateArray(int length);
    protected abstract int Add(TCollection collection, TItem item);
    protected abstract void Insert(TCollection collection, int index, TItem item);
    protected abstract bool Contains(TCollection collection, TItem item);
    protected abstract int IndexOf(TCollection collection, TItem item);
    protected abstract void CopyTo(TCollection collection, Array array, int index);
    protected abstract void Remove(TCollection collection, TItem item);
    protected abstract TItem? GetItem(TCollection collection, int index);
    protected abstract void SetItem(TCollection collection, int index, TItem item);
    protected abstract bool IncompatibleItemReturnsNull { get; }

    [StaFact]
    public void Add_ReturnsSuccessiveIndicesAndRetainsDuplicateInstances()
    {
        // Adding a repeated instance must append it without deduplicating or reordering.
        TCollection collection = CreateCollection();
        TItem first = CreateItem();
        TItem second = CreateItem();

        Assert.Equal(0, Add(collection, first));
        Assert.Equal(1, Add(collection, second));
        Assert.Equal(2, Add(collection, first));

        AssertOrder(collection, first, second, first);
    }

    [StaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Insert_ShiftsItemsAndAllowsAppending(int index)
    {
        // Inserting before, between or after existing items preserves every stored reference.
        TCollection collection = CreateCollection();
        TItem first = CreateItem();
        TItem second = CreateItem();
        TItem inserted = CreateItem();
        Add(collection, first);
        Add(collection, second);

        Insert(collection, index, inserted);

        TItem[] expected = index switch
        {
            0 => [inserted, first, second],
            1 => [first, inserted, second],
            _ => [first, second, inserted]
        };
        AssertOrder(collection, expected);
    }

    [StaFact]
    public void Lookup_DistinguishesInstancesAndReturnsFirstDuplicateIndex()
    {
        // Identical descriptor/group metadata does not make distinct instances interchangeable.
        TCollection collection = CreateCollection();
        TItem first = CreateItem();
        TItem second = CreateItem();
        TItem absent = CreateItem();
        Add(collection, first);
        Add(collection, second);
        Add(collection, first);

        Assert.True(Contains(collection, first));
        Assert.True(Contains(collection, second));
        Assert.Equal(0, IndexOf(collection, first));
        Assert.Equal(1, IndexOf(collection, second));
        Assert.False(Contains(collection, absent));
        Assert.Equal(-1, IndexOf(collection, absent));
        AssertOrder(collection, first, second, first);
    }

    [StaFact]
    public void CopyTo_PreservesOrderAndDestinationOutsideCopiedRange()
    {
        // An offset copy preserves identity and leaves both surrounding destination slots untouched.
        TCollection collection = CreateCollection();
        TItem first = CreateItem();
        TItem second = CreateItem();
        TItem sentinel = CreateItem();
        Add(collection, first);
        Add(collection, second);
        Add(collection, first);
        Array destination = CreateArray(5);
        for (int i = 0; i < destination.Length; i++)
        {
            destination.SetValue(sentinel, i);
        }

        CopyTo(collection, destination, 1);

        Assert.Same(sentinel, destination.GetValue(0));
        Assert.Same(first, destination.GetValue(1));
        Assert.Same(second, destination.GetValue(2));
        Assert.Same(first, destination.GetValue(3));
        Assert.Same(sentinel, destination.GetValue(4));
        AssertOrder(collection, first, second, first);
    }

    [StaFact]
    public void Remove_RemovesFirstOccurrenceAndPreservesSurvivors()
    {
        // Removing a duplicate changes the first matching slot, then eventually removes its identity.
        TCollection collection = CreateCollection();
        TItem first = CreateItem();
        TItem second = CreateItem();
        Add(collection, first);
        Add(collection, second);
        Add(collection, first);

        Remove(collection, first);

        AssertOrder(collection, second, first);
        Assert.Equal(1, IndexOf(collection, first));
        Remove(collection, first);
        AssertOrder(collection, second);
        Assert.False(Contains(collection, first));
        Assert.Equal(-1, IndexOf(collection, first));
        Assert.Throws<ArgumentException>(() => Remove(collection, first));
        AssertOrder(collection, second);
        Remove(collection, second);
        AssertOrder(collection);
        Assert.False(Contains(collection, second));
        Assert.Equal(-1, IndexOf(collection, second));
    }

    [StaFact]
    public void Indexer_ReplacesOnlySelectedInstance()
    {
        // Replacement retains the count and neighboring identity and updates lookup results.
        TCollection collection = CreateCollection();
        TItem first = CreateItem();
        TItem second = CreateItem();
        TItem replacement = CreateItem();
        Add(collection, first);
        Add(collection, second);

        SetItem(collection, 0, replacement);

        AssertOrder(collection, replacement, second);
        Assert.False(Contains(collection, first));
        Assert.Equal(-1, IndexOf(collection, first));
        Assert.Equal(0, IndexOf(collection, replacement));
    }

    [StaTheory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void Indexer_InvalidIndexThrowsWithoutChangingCollection(int index)
    {
        // Reads and writes outside the existing range must fail without replacing an item.
        TCollection collection = CreateCollection();
        TItem item = CreateItem();
        TItem replacement = CreateItem();
        Add(collection, item);

        Assert.Throws<ArgumentOutOfRangeException>(() => GetItem(collection, index));
        Assert.Throws<ArgumentOutOfRangeException>(() => SetItem(collection, index, replacement));

        AssertOrder(collection, item);
    }

    [StaTheory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void Insert_InvalidIndexThrowsWithoutChangingCollection(int index)
    {
        // Insert accepts Count but not negative indices or positions beyond Count.
        TCollection collection = CreateCollection();
        TItem item = CreateItem();
        Add(collection, item);

        Assert.Throws<ArgumentOutOfRangeException>(() => Insert(collection, index, CreateItem()));

        AssertOrder(collection, item);
    }

    [StaFact]
    public void CopyTo_InvalidDestinationThrowsWithoutChangingCollection()
    {
        // Null arrays, negative offsets and insufficient capacity cannot consume collection items.
        TCollection collection = CreateCollection();
        TItem item = CreateItem();
        Add(collection, item);

        Assert.Throws<ArgumentNullException>(() => CopyTo(collection, null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => CopyTo(collection, CreateArray(1), -1));
        Assert.Throws<ArgumentException>(() => CopyTo(collection, CreateArray(1), 1));
        Assert.Throws<ArgumentException>(() => CopyTo(collection, CreateArray(0), 0));

        AssertOrder(collection, item);
    }

    [StaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void IList_IncompatibleObjectCannotBeReadOrCopiedAsTypedItem(int operation)
    {
        // CollectionBase permits wrong-type values; typed access must not return them as valid items.
        TCollection collection = CreateCollection();
        TItem item = CreateItem();
        Add(collection, item);
        IList list = collection;
        object incompatible = new();

        switch (operation)
        {
            case 0:
                Assert.Equal(1, list.Add(incompatible));
                break;
            case 1:
                list.Insert(1, incompatible);
                break;
            default:
                Add(collection, CreateItem());
                list[1] = incompatible;
                break;
        }

        Assert.Equal(2, collection.Count);
        Assert.Same(item, GetItem(collection, 0));
        Assert.True(Contains(collection, item));
        Assert.Equal(0, IndexOf(collection, item));
        Assert.Same(incompatible, list[1]);
        if (IncompatibleItemReturnsNull)
        {
            Assert.Null(GetItem(collection, 1));
        }
        else
        {
            Assert.Throws<InvalidCastException>(() => GetItem(collection, 1));
        }

        Assert.Throws<InvalidCastException>(() => CopyTo(collection, CreateArray(2), 0));
        list.Remove(incompatible);
        AssertOrder(collection, item);
    }

    private void AssertOrder(TCollection collection, params TItem[] expected)
    {
        Assert.Equal(expected.Length, collection.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Same(expected[i], GetItem(collection, i));
        }
    }
}

/// <summary>
///  Applies the collection contract to public descriptors.
/// </summary>
public sealed class PublicDataSourceDescriptorCollectionContractTests
    : DataSourceCollectionContractTests<PublicDescriptors, PublicDescriptor>
{
    protected override PublicDescriptors CreateCollection() => new();
    protected override PublicDescriptor CreateItem() => Mock.Of<PublicDescriptor>();
    protected override Array CreateArray(int length) => new PublicDescriptor[length];
    protected override int Add(PublicDescriptors collection, PublicDescriptor item) => collection.Add(item);
    protected override void Insert(PublicDescriptors collection, int index, PublicDescriptor item) => collection.Insert(index, item);
    protected override bool Contains(PublicDescriptors collection, PublicDescriptor item) => collection.Contains(item);
    protected override int IndexOf(PublicDescriptors collection, PublicDescriptor item) => collection.IndexOf(item);
    protected override void CopyTo(PublicDescriptors collection, Array array, int index) => collection.CopyTo((PublicDescriptor[])array, index);
    protected override void Remove(PublicDescriptors collection, PublicDescriptor item) => collection.Remove(item);
    protected override PublicDescriptor? GetItem(PublicDescriptors collection, int index) => collection[index];
    protected override void SetItem(PublicDescriptors collection, int index, PublicDescriptor item) => collection[index] = item;
    protected override bool IncompatibleItemReturnsNull => true;
}

/// <summary>
///  Applies the collection contract to public groups.
/// </summary>
public sealed class PublicDataSourceGroupCollectionContractTests
    : DataSourceCollectionContractTests<PublicGroups, PublicGroup>
{
    protected override PublicGroups CreateCollection() => new();
    protected override PublicGroup CreateItem() => Mock.Of<PublicGroup>();
    protected override Array CreateArray(int length) => new PublicGroup[length];
    protected override int Add(PublicGroups collection, PublicGroup item) => collection.Add(item);
    protected override void Insert(PublicGroups collection, int index, PublicGroup item) => collection.Insert(index, item);
    protected override bool Contains(PublicGroups collection, PublicGroup item) => collection.Contains(item);
    protected override int IndexOf(PublicGroups collection, PublicGroup item) => collection.IndexOf(item);
    protected override void CopyTo(PublicGroups collection, Array array, int index) => collection.CopyTo((PublicGroup[])array, index);
    protected override void Remove(PublicGroups collection, PublicGroup item) => collection.Remove(item);
    protected override PublicGroup? GetItem(PublicGroups collection, int index) => collection[index];
    protected override void SetItem(PublicGroups collection, int index, PublicGroup item) => collection[index] = item;
    protected override bool IncompatibleItemReturnsNull => true;
}

/// <summary>
///  Applies the collection contract to in-box descriptors.
/// </summary>
public sealed class InBoxDataSourceDescriptorCollectionContractTests
    : DataSourceCollectionContractTests<CollectionBase, object>
{
    protected override CollectionBase CreateCollection() => new DataSourceDescriptorCollection();
    protected override object CreateItem() => Mock.Of<DataSourceDescriptor>();
    protected override Array CreateArray(int length) => new DataSourceDescriptor[length];
    protected override int Add(CollectionBase collection, object item) => ((DataSourceDescriptorCollection)collection).Add((DataSourceDescriptor)item);
    protected override void Insert(CollectionBase collection, int index, object item) => ((DataSourceDescriptorCollection)collection).Insert(index, (DataSourceDescriptor)item);
    protected override bool Contains(CollectionBase collection, object item) => ((DataSourceDescriptorCollection)collection).Contains((DataSourceDescriptor)item);
    protected override int IndexOf(CollectionBase collection, object item) => ((DataSourceDescriptorCollection)collection).IndexOf((DataSourceDescriptor)item);
    protected override void CopyTo(CollectionBase collection, Array array, int index) => ((DataSourceDescriptorCollection)collection).CopyTo((DataSourceDescriptor[])array, index);
    protected override void Remove(CollectionBase collection, object item) => ((DataSourceDescriptorCollection)collection).Remove((DataSourceDescriptor)item);
    protected override object GetItem(CollectionBase collection, int index) => ((DataSourceDescriptorCollection)collection)[index];
    protected override void SetItem(CollectionBase collection, int index, object item) => ((DataSourceDescriptorCollection)collection)[index] = (DataSourceDescriptor)item;
    protected override bool IncompatibleItemReturnsNull => false;
}

/// <summary>
///  Applies the collection contract to in-box groups.
/// </summary>
public sealed class InBoxDataSourceGroupCollectionContractTests
    : DataSourceCollectionContractTests<CollectionBase, object>
{
    protected override CollectionBase CreateCollection() => new DataSourceGroupCollection();
    protected override object CreateItem() => Mock.Of<DataSourceGroup>();
    protected override Array CreateArray(int length) => new DataSourceGroup[length];
    protected override int Add(CollectionBase collection, object item) => ((DataSourceGroupCollection)collection).Add((DataSourceGroup)item);
    protected override void Insert(CollectionBase collection, int index, object item) => ((DataSourceGroupCollection)collection).Insert(index, (DataSourceGroup)item);
    protected override bool Contains(CollectionBase collection, object item) => ((DataSourceGroupCollection)collection).Contains((DataSourceGroup)item);
    protected override int IndexOf(CollectionBase collection, object item) => ((DataSourceGroupCollection)collection).IndexOf((DataSourceGroup)item);
    protected override void CopyTo(CollectionBase collection, Array array, int index) => ((DataSourceGroupCollection)collection).CopyTo((DataSourceGroup[])array, index);
    protected override void Remove(CollectionBase collection, object item) => ((DataSourceGroupCollection)collection).Remove((DataSourceGroup)item);
    protected override object GetItem(CollectionBase collection, int index) => ((DataSourceGroupCollection)collection)[index];
    protected override void SetItem(CollectionBase collection, int index, object item) => ((DataSourceGroupCollection)collection)[index] = (DataSourceGroup)item;
    protected override bool IncompatibleItemReturnsNull => false;
}
