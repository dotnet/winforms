// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.Data;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the runtime list and currency behavior of <see cref="BindingSource"/>.
/// </summary>
public class BindingSourceListLifecycleTests
{
    [StaFact]
    public void DataMember_SwitchesListAndDetachesOldNotifications()
    {
        // Switching to an empty member still exposes its item type and stops forwarding changes from the previous list.
        MemberLists data = new();
        data.Rows.Add(new Row());
        using BindingSource source = new(data, nameof(MemberLists.Rows));
        ITypedList metadata = source;
        List<(ListChangedType Type, int Index)> changes = TrackChanges(source);

        Assert.Same(data.Rows, source.List);
        Assert.Equal(nameof(Row.Name), Assert.Single(metadata.GetItemProperties(null).Cast<PropertyDescriptor>()).Name);

        source.DataMember = nameof(MemberLists.Labels);

        Assert.Same(data.Labels, source.List);
        Assert.Equal(nameof(LabelRow.Caption), Assert.Single(metadata.GetItemProperties(null).Cast<PropertyDescriptor>()).Name);
        Assert.Equal(-1, source.Position);
        Assert.Null(source.Current);
        Assert.Equal([(ListChangedType.PropertyDescriptorChanged, 0), (ListChangedType.Reset, -1)], changes);

        changes.Clear();
        data.Rows.Add(new Row());
        Assert.Empty(changes);

        LabelRow label = new();
        data.Labels.Add(label);
        Assert.Equal((ListChangedType.ItemAdded, 0), Assert.Single(changes));
        Assert.Equal(0, source.Position);
        Assert.Same(label, source.Current);
    }

    [StaFact]
    public void DataSource_ReplacementClearsIncompatibleMember()
    {
        // Replacing a member-bound source with a standalone list clears the old member and refreshes the current item.
        MemberLists data = new();
        data.Rows.Add(new Row());
        using BindingSource source = new(data, nameof(MemberLists.Rows));
        List<string> replacement = ["replacement"];
        List<string> propertyChanges = [];
        source.DataMemberChanged += (_, _) => propertyChanges.Add(nameof(BindingSource.DataMember));
        source.DataSourceChanged += (_, _) => propertyChanges.Add(nameof(BindingSource.DataSource));
        List<(ListChangedType Type, int Index)> listChanges = TrackChanges(source);

        source.DataSource = replacement;

        Assert.Empty(source.DataMember);
        Assert.Same(replacement, source.DataSource);
        Assert.Same(replacement, source.List);
        Assert.Equal(0, source.Position);
        Assert.Equal(replacement[0], source.Current);
        Assert.Equal([nameof(BindingSource.DataMember), nameof(BindingSource.DataSource)], propertyChanges);
        Assert.Equal([(ListChangedType.PropertyDescriptorChanged, 0), (ListChangedType.Reset, -1)], listChanges);

        listChanges.Clear();
        data.Rows.Clear();
        Assert.Empty(listChanges);
    }

    [StaFact]
    public void DataMember_InvalidNameThrowsAndValidNameRestoresBinding()
    {
        // An unknown runtime member fails without replacing the existing list; a subsequent valid member can be bound.
        MemberLists data = new();
        using BindingSource source = new(data, nameof(MemberLists.Rows));
        List<(ListChangedType Type, int Index)> changes = TrackChanges(source);

        Assert.Throws<ArgumentException>(() => source.DataMember = "Missing");
        Assert.Same(data.Rows, source.List);
        Assert.Empty(changes);

        source.DataMember = nameof(MemberLists.Labels);
        Assert.Same(data.Labels, source.List);
    }

    [StaFact]
    public void DataMember_FollowsParentCurrencyToAnotherChildList()
    {
        // Moving the parent selects the new child list and starts at its first row, even when the old position is valid.
        MemberLists first = new();
        first.Rows.Add(new Row());
        first.Rows.Add(new Row());
        MemberLists second = new();
        Row expectedCurrent = new();
        second.Rows.Add(expectedCurrent);
        second.Rows.Add(new Row());
        using BindingSource parent = new(new List<MemberLists> { first, second }, string.Empty);
        using BindingSource child = new(parent, nameof(MemberLists.Rows)) { Position = 1 };
        Assert.Same(first.Rows, child.List);
        Assert.Same(first.Rows[1], child.Current);
        List<(ListChangedType Type, int Index)> changes = TrackChanges(child);

        parent.Position = 1;

        Assert.Same(second.Rows, child.List);
        Assert.Equal(0, child.Position);
        Assert.Same(expectedCurrent, child.Current);
        Assert.Equal((ListChangedType.Reset, -1), Assert.Single(changes));

        changes.Clear();
        first.Rows.Add(new Row());
        Assert.Empty(changes);
        second.Rows.Add(new Row());
        Assert.Equal((ListChangedType.ItemAdded, 2), Assert.Single(changes));
    }

    [StaFact]
    public void ITypedList_WithDataMember_ExposesSelectedTableNameAndColumns()
    {
        // A table selected from an empty DataSet exposes table metadata without requiring a current row.
        using DataSet data = new();
        using DataTable other = new("Other");
        other.Columns.Add("Unrelated", typeof(bool));
        data.Tables.Add(other);
        using DataTable selected = new("Selected");
        selected.Columns.Add("Amount", typeof(decimal));
        data.Tables.Add(selected);
        using BindingSource source = new(data, selected.TableName);
        ITypedList metadata = source;

        Assert.Empty(source);
        Assert.Equal(selected.TableName, metadata.GetListName(null));
        PropertyDescriptor column = Assert.Single(metadata.GetItemProperties(null).Cast<PropertyDescriptor>());
        Assert.Equal("Amount", column.Name);
        Assert.Equal(typeof(decimal), column.PropertyType);
    }

    [StaFact]
    public void ITypedList_WithAccessors_PrependsDataMemberForSourceMetadata()
    {
        // A typed source can expose metadata different from the resolved child list and receives the full accessor chain.
        MemberLists item = new();
        TypedMemberList data = [item];
        using BindingSource source = new(data, nameof(MemberLists.Rows));
        ITypedList metadata = source;
        PropertyDescriptor accessor = TypeDescriptor.GetProperties(typeof(Row))[nameof(Row.Name)]!;

        PropertyDescriptor property = Assert.Single(metadata.GetItemProperties([accessor]).Cast<PropertyDescriptor>());

        Assert.Same(item.Rows, source.List);
        Assert.Collection(
            data.LastAccessors,
            member => Assert.Equal(nameof(MemberLists.Rows), member.Name),
            supplied => Assert.Same(accessor, supplied));
        Assert.Equal(nameof(LabelRow.Caption), property.Name);
    }

    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void IList_MutationsChangeBackingListAndNotifyOnce(bool useBindingList)
    {
        // An ordinary list needs synthesized notifications, while a binding list already raises them.
        IList backing = useBindingList ? new BindingList<Row>() : new List<Row>();
        Row original = new();
        Row added = new();
        Row replacement = new();
        backing.Add(original);
        using BindingSource source = new(backing, string.Empty);
        IList list = source;
        IBindingList binding = source;
        List<(ListChangedType Type, int Index)> changes = TrackChanges(source);

        Assert.False(list.IsReadOnly);
        Assert.False(list.IsFixedSize);
        Assert.True(binding.AllowEdit);
        Assert.True(binding.AllowNew);
        Assert.True(binding.AllowRemove);
        Assert.True(binding.SupportsChangeNotification);

        Assert.Equal(1, list.Add(added));
        Assert.Same(added, backing[1]);
        list.Insert(1, replacement);
        Assert.Equal(2, list.IndexOf(added));
        list[1] = original;
        Assert.Same(original, backing[1]);
        list.Remove(replacement);
        list.Remove(added);
        Assert.Equal([original, original], backing.Cast<Row>());
        list.RemoveAt(1);
        Assert.Same(original, Assert.Single(backing.Cast<Row>()));
        list.Clear();

        Assert.Equal(
            [
                (ListChangedType.ItemAdded, 1),
                (ListChangedType.ItemAdded, 1),
                (ListChangedType.ItemChanged, 1),
                (ListChangedType.ItemDeleted, 2),
                (ListChangedType.ItemDeleted, 1),
                (ListChangedType.Reset, -1)
            ],
            changes);
        Assert.Empty(backing);
        Assert.Equal(-1, source.Position);
        Assert.Null(source.Current);
    }

    [StaFact]
    public void IList_AddRejectsWrongTypeAndNullForValueType()
    {
        // Typed insertion rejects incompatible items without changing the wrapped list or notifying its clients.
        List<int> values = [42];
        using BindingSource source = new(values, string.Empty);
        IList list = source;
        List<(ListChangedType Type, int Index)> changes = TrackChanges(source);

        Assert.Throws<InvalidOperationException>(() => list.Add("wrong type"));
        Assert.Throws<InvalidOperationException>(() => list.Add(null));
        Assert.Equal(42, Assert.Single(values));
        Assert.Empty(changes);
        Assert.Equal(0, source.Position);
        Assert.Equal(42, source.Current);
    }

    [StaFact]
    public void IBindingList_FixedSizeListRejectsAddition()
    {
        // A fixed-size list still allows editing but cannot add or remove items.
        Row[] rows = [new()];
        using BindingSource source = new(rows, string.Empty);
        IBindingList binding = source;
        List<(ListChangedType Type, int Index)> changes = TrackChanges(source);

        Assert.True(binding.IsFixedSize);
        Assert.False(binding.IsReadOnly);
        Assert.True(binding.AllowEdit);
        Assert.False(binding.AllowNew);
        Assert.False(binding.AllowRemove);
        Assert.Throws<InvalidOperationException>(() => binding.AddNew());
        Assert.Throws<NotSupportedException>(() => binding.RemoveAt(0));
        Assert.Empty(changes);
        Assert.Same(rows[0], source.Current);
    }

    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddNew_CancelNewAndEndNew_UpdateListAndCurrency(bool useBindingList)
    {
        // Cancel removes only the pending row; committing a pending row makes later cancellation a no-op.
        IList backing = useBindingList ? new BindingList<Row>() : new List<Row>();
        Row original = new();
        backing.Add(original);
        using BindingSource source = new(backing, string.Empty);
        IBindingList binding = source;
        ICancelAddNew pending = source;
        List<(ListChangedType Type, int Index)> changes = TrackChanges(source);

        Row canceled = Assert.IsType<Row>(binding.AddNew());
        Assert.Same(canceled, backing[1]);
        Assert.Equal(1, source.Position);
        Assert.Same(canceled, source.Current);

        pending.CancelNew(0);
        Assert.Same(canceled, backing[1]);
        pending.EndNew(0);
        pending.CancelNew(1);
        Assert.Same(original, Assert.Single(backing.Cast<Row>()));
        Assert.Equal(0, source.Position);
        Assert.Same(original, source.Current);

        Row committed = Assert.IsType<Row>(binding.AddNew());
        pending.EndNew(1);
        pending.CancelNew(1);

        Assert.Equal(new[] { original, committed }, backing.Cast<Row>());
        Assert.Equal(1, source.Position);
        Assert.Same(committed, source.Current);
        Assert.Equal([(ListChangedType.ItemAdded, 1), (ListChangedType.ItemDeleted, 1), (ListChangedType.ItemAdded, 1)], changes);
    }

    [StaFact]
    public void AddNew_WithSuppliedItem_CommitsPreviousPendingItem()
    {
        // A custom factory supplies two items; beginning the second addition commits the first.
        Row original = new();
        List<Row> rows = [original];
        using BindingSource source = new(rows, string.Empty);
        Row first = new();
        Row second = new();
        Queue<Row> newRows = new([first, second]);
        source.AddingNew += (_, e) => e.NewObject = newRows.Dequeue();
        ICancelAddNew pending = source;
        List<(ListChangedType Type, int Index)> changes = TrackChanges(source);

        Assert.Same(first, source.AddNew());
        Assert.Same(second, source.AddNew());
        Assert.Same(second, source.Current);
        Assert.Equal(2, source.Position);

        pending.CancelNew(1);
        Assert.Equal([original, first, second], rows);
        pending.CancelNew(2);

        Assert.Equal(2, rows.Count);
        Assert.Equal(1, source.Position);
        Assert.Same(first, source.Current);
        Assert.Equal(
            [
                (ListChangedType.ItemAdded, 1),
                (ListChangedType.ItemAdded, 1),
                (ListChangedType.ItemAdded, 2),
                (ListChangedType.ItemDeleted, 2)
            ],
            changes);
    }

    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResetItemAndResetBindings_NotifyTargetAndClampCurrency(bool metadataChanged)
    {
        // Refresh a non-current row, then reset after a silent removal so the current position returns to the list.
        List<Row> rows = [new(), new()];
        using BindingSource source = new(rows, string.Empty) { Position = 1 };
        List<(ListChangedType Type, int Index)> changes = TrackChanges(source);

        rows[0].Name = "updated";
        source.ResetItem(0);

        Assert.Equal((ListChangedType.ItemChanged, 0), Assert.Single(changes));
        Assert.Equal(1, source.Position);
        Assert.Same(rows[1], source.Current);

        changes.Clear();
        rows.RemoveAt(1);
        source.ResetBindings(metadataChanged);

        if (metadataChanged)
        {
            Assert.Equal([(ListChangedType.PropertyDescriptorChanged, 0), (ListChangedType.Reset, -1)], changes);
        }
        else
        {
            Assert.Equal((ListChangedType.Reset, -1), Assert.Single(changes));
        }

        Assert.Equal(0, source.Position);
        Assert.Same(rows[0], source.Current);
    }

    private static List<(ListChangedType Type, int Index)> TrackChanges(BindingSource source)
    {
        List<(ListChangedType, int)> changes = [];
        source.ListChanged += (_, e) => changes.Add((e.ListChangedType, e.NewIndex));

        return changes;
    }

    /// <summary>
    ///  Provides two independent list-valued data members.
    /// </summary>
    private sealed class MemberLists
    {
        public BindingList<Row> Rows { get; } = [];

        public BindingList<LabelRow> Labels { get; } = [];
    }

    /// <summary>
    ///  Exposes projected metadata for child accessors and records the accessor chain.
    /// </summary>
    private sealed class TypedMemberList : BindingList<MemberLists>, ITypedList
    {
        public PropertyDescriptor[] LastAccessors { get; private set; } = [];

        public PropertyDescriptorCollection GetItemProperties(PropertyDescriptor[]? listAccessors)
        {
            LastAccessors = listAccessors ?? [];
            return TypeDescriptor.GetProperties(LastAccessors.Length == 0 ? typeof(MemberLists) : typeof(LabelRow));
        }

        public string GetListName(PropertyDescriptor[]? listAccessors) => nameof(MemberLists);
    }

    /// <summary>
    ///  Provides a constructible list item with one bindable property.
    /// </summary>
    private sealed class Row
    {
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>
    ///  Provides a different bindable shape for the second member.
    /// </summary>
    private sealed class LabelRow
    {
        public string Caption { get; set; } = string.Empty;
    }
}
