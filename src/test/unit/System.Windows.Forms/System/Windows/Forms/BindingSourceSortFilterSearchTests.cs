// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Data;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies that <see cref="BindingSource"/> sorting, filtering and searching reflect the capabilities of
///  the underlying list, and that list and item introspection resolves nested lists and currency providers.
/// </summary>
public class BindingSourceSortFilterSearchTests
{
    private static readonly PropertyDescriptor s_nameProperty = TypeDescriptor.GetProperties(typeof(Item))[nameof(Item.Name)]!;
    private static readonly PropertyDescriptor s_valueProperty = TypeDescriptor.GetProperties(typeof(Item))[nameof(Item.Value)]!;

    // Each Supports* flag must mirror exactly what the underlying list reports, never more.
    [WinFormsTheory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    [InlineData(true, true, true, true)]
    public void SupportsFlags_ReflectUnderlyingListCapabilities(bool sorting, bool searching, bool advancedSorting, bool filtering)
    {
        CapabilityList list = new(sorting, searching, advancedSorting, filtering);
        using BindingSource source = new(list, dataMember: string.Empty);

        Assert.Same(list, source.List);
        Assert.Equal(sorting, source.SupportsSorting);
        Assert.Equal(searching, source.SupportsSearching);
        Assert.Equal(advancedSorting, source.SupportsAdvancedSorting);
        Assert.Equal(filtering, source.SupportsFiltering);
        Assert.True(source.SupportsChangeNotification);
    }

    // A real DataView reports full sorting, searching and filtering support through the binding source.
    [WinFormsFact]
    public void SupportsFlags_DataTable_ReportsFullSupport()
    {
        using DataTable table = CreateItemTable();
        using BindingSource source = new(table, dataMember: string.Empty);

        Assert.IsType<DataView>(source.List);
        Assert.True(source.SupportsSorting);
        Assert.True(source.SupportsSearching);
        Assert.True(source.SupportsAdvancedSorting);
        Assert.True(source.SupportsFiltering);
    }

    // A plain IList offers no sorting or searching, so the IBindingList operations must throw rather than emulate support.
    [WinFormsFact]
    public void Operations_PlainList_ThrowNotSupportedException()
    {
        List<Item> list = CreateItems();
        using BindingSource source = new(list, dataMember: string.Empty);
        IBindingList bindingList = source;

        Assert.False(source.SupportsSorting);
        Assert.False(source.SupportsSearching);
        Assert.False(source.SupportsAdvancedSorting);
        Assert.False(source.SupportsFiltering);
        Assert.Throws<NotSupportedException>(() => source.ApplySort(s_nameProperty, ListSortDirection.Ascending));
        Assert.Throws<NotSupportedException>(() => source.ApplySort(new ListSortDescriptionCollection()));
        Assert.Throws<NotSupportedException>(() => source.Find(s_nameProperty, "Beta"));
        Assert.Throws<NotSupportedException>(() => source.Find(nameof(Item.Name), "Beta"));
        Assert.Throws<NotSupportedException>(() => bindingList.AddIndex(s_nameProperty));
        Assert.Throws<NotSupportedException>(() => bindingList.RemoveIndex(s_nameProperty));
        Assert.Equal(["Charlie", "Alpha", "Beta"], list.Select(i => i.Name));
    }

    // On a plain IList, Sort and Filter values are remembered but never applied, and the remove calls simply clear them.
    [WinFormsFact]
    public void SortAndFilter_PlainList_AreStoredButNotApplied()
    {
        List<Item> list = CreateItems();
        using BindingSource source = new(list, dataMember: string.Empty);

        source.Sort = "Name DESC";
        source.Filter = "Name = 'Alpha'";

        Assert.Equal("Name DESC", source.Sort);
        Assert.Equal("Name = 'Alpha'", source.Filter);
        Assert.False(source.IsSorted);
        Assert.Null(source.SortProperty);
        Assert.Empty(source.SortDescriptions);
        Assert.Equal(3, source.Count);
        Assert.Equal(["Charlie", "Alpha", "Beta"], list.Select(i => i.Name));

        source.RemoveSort();
        source.RemoveFilter();

        Assert.Null(source.Sort);
        Assert.Null(source.Filter);
        Assert.Equal(3, source.Count);
    }

    // BindingList<T> is an IBindingList without sorting, searching or IBindingListView, so every request is rejected.
    [WinFormsFact]
    public void Operations_BindingListWithoutSorting_ThrowNotSupportedException()
    {
        BindingList<Item> list = new(CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        Assert.Throws<NotSupportedException>(() => source.ApplySort(s_nameProperty, ListSortDirection.Ascending));
        Assert.Throws<NotSupportedException>(() => source.ApplySort(new ListSortDescriptionCollection()));
        Assert.Throws<NotSupportedException>(() => source.Find(s_nameProperty, "Beta"));
        Assert.Throws<NotSupportedException>(() => source.Find(nameof(Item.Name), "Beta"));
        Assert.Throws<NotSupportedException>(source.RemoveSort);
        Assert.False(source.IsSorted);
        Assert.Equal(["Charlie", "Alpha", "Beta"], list.Select(i => i.Name));
    }

    // Explicit operations are forwarded to a list that declines every capability, and the list's own NotSupportedException surfaces.
    [WinFormsFact]
    public void Operations_UnsupportedCapabilityList_PropagateListRejection()
    {
        CapabilityList list = new(sorting: false, searching: false, advancedSorting: false, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        Assert.Throws<NotSupportedException>(() => source.ApplySort(s_nameProperty, ListSortDirection.Ascending));
        Assert.Throws<NotSupportedException>(() => source.ApplySort(new ListSortDescriptionCollection([new(s_nameProperty, ListSortDirection.Ascending)])));
        Assert.Throws<NotSupportedException>(() => source.Find(s_nameProperty, "Beta"));
        Assert.Throws<NotSupportedException>(source.RemoveSort);
        Assert.Throws<NotSupportedException>(source.RemoveFilter);
        Assert.Equal(1, list.SortCallCount);
        Assert.Equal(1, list.AdvancedSortCallCount);
        Assert.Equal(1, list.FindCallCount);
        Assert.Equal(1, list.RemoveSortCallCount);
        Assert.Equal(1, list.RemoveFilterCallCount);
        Assert.False(source.IsSorted);
        Assert.Equal(["Charlie", "Alpha", "Beta"], list.Select(i => i.Name));
    }

    // Setting Sort or Filter on a list that does not support them must not push the value into the list.
    [WinFormsFact]
    public void SortAndFilter_UnsupportedCapabilityList_AreNotForwarded()
    {
        CapabilityList list = new(sorting: false, searching: false, advancedSorting: false, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        source.Sort = "Name";
        source.Filter = "Name = 'Alpha'";

        Assert.Equal("Name", source.Sort);
        Assert.Equal("Name = 'Alpha'", source.Filter);
        Assert.Null(list.Filter);
        Assert.Equal(0, list.FilterSetCount);
        Assert.Equal(0, list.SortCallCount);
        Assert.False(source.IsSorted);
        Assert.Equal(["Charlie", "Alpha", "Beta"], list.Select(i => i.Name));
    }

    // Simple sorting forwards ApplySort/RemoveSort to the list, IsSorted/SortProperty/SortDirection come from the list,
    // and RemoveSort also clears a remembered Sort string.
    [WinFormsFact]
    public void ApplySortAndRemoveSort_SortableList_DelegatesToList()
    {
        CapabilityList list = new(sorting: true, searching: false, advancedSorting: false, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        source.ApplySort(s_nameProperty, ListSortDirection.Descending);

        Assert.Equal(1, list.SortCallCount);
        Assert.True(source.IsSorted);
        Assert.Same(s_nameProperty, source.SortProperty);
        Assert.Equal(ListSortDirection.Descending, source.SortDirection);
        Assert.Null(source.Sort);
        Assert.Equal(["Charlie", "Beta", "Alpha"], source.Cast<Item>().Select(i => i.Name));

        source.Sort = "Value";

        Assert.Equal(2, list.SortCallCount);
        Assert.Equal("Value", source.Sort);
        Assert.Same(s_valueProperty, source.SortProperty);

        source.RemoveSort();

        Assert.Equal(1, list.RemoveSortCallCount);
        Assert.False(source.IsSorted);
        Assert.Null(source.SortProperty);
        Assert.Null(source.Sort);
        Assert.Equal(["Charlie", "Alpha", "Beta"], source.Cast<Item>().Select(i => i.Name));
    }

    // Without advanced sorting, a single-column Sort string is applied and an empty Sort string removes the sort.
    [WinFormsFact]
    public void Sort_SimpleSortingList_AppliesSingleColumnAndRemovesWhenEmpty()
    {
        CapabilityList list = new(sorting: true, searching: false, advancedSorting: false, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        source.Sort = "Value DESC";

        Assert.Equal(1, list.SortCallCount);
        Assert.Same(s_valueProperty, source.SortProperty);
        Assert.Equal(ListSortDirection.Descending, source.SortDirection);
        Assert.Equal([3, 2, 1], source.Cast<Item>().Select(i => i.Value));

        source.Sort = string.Empty;

        Assert.Equal(1, list.RemoveSortCallCount);
        Assert.False(source.IsSorted);
        Assert.Equal(string.Empty, source.Sort);
        Assert.Equal(["Charlie", "Alpha", "Beta"], source.Cast<Item>().Select(i => i.Name));
    }

    // A multi-column Sort string cannot be honored by a list that only supports simple sorting, so the list keeps its current sort.
    [WinFormsFact]
    public void Sort_MultipleColumnsOnSimpleSortingList_IsNotApplied()
    {
        CapabilityList list = new(sorting: true, searching: false, advancedSorting: false, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);
        source.Sort = "Value DESC";

        source.Sort = "Name DESC, Value";

        Assert.Equal("Name DESC, Value", source.Sort);
        Assert.Equal(1, list.SortCallCount);
        Assert.Equal(0, list.RemoveSortCallCount);
        Assert.Equal(0, list.AdvancedSortCallCount);
        Assert.True(source.IsSorted);
        Assert.Same(s_valueProperty, source.SortProperty);
        Assert.Equal(ListSortDirection.Descending, source.SortDirection);
        Assert.Equal([3, 2, 1], source.Cast<Item>().Select(i => i.Value));
    }

    // ApplySort with a description collection is forwarded to the IBindingListView, which rejects it without advanced sorting.
    [WinFormsFact]
    public void ApplySortDescriptions_ListWithoutAdvancedSorting_ThrowsNotSupportedException()
    {
        CapabilityList list = new(sorting: true, searching: true, advancedSorting: false, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        Assert.Throws<NotSupportedException>(() => source.ApplySort(new ListSortDescriptionCollection([new(s_nameProperty, ListSortDirection.Ascending)])));
        Assert.Equal(1, list.AdvancedSortCallCount);
        Assert.False(source.IsSorted);
        Assert.Empty(source.SortDescriptions);
    }

    // Search delegates to the list for both property descriptor and case-insensitive property-name lookups.
    [WinFormsFact]
    public void Find_SearchableList_DelegatesToList()
    {
        CapabilityList list = new(sorting: false, searching: true, advancedSorting: false, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        Assert.Equal(2, source.Find(s_nameProperty, "Beta"));
        Assert.Equal(1, source.Find("name", "Alpha"));
        Assert.Equal(0, source.Find(nameof(Item.Value), 3));
        Assert.Equal(-1, source.Find(nameof(Item.Name), "Missing"));
        Assert.Equal(4, list.FindCallCount);
    }

    // Find by name fails with ArgumentException for a property the item type does not have, before reaching the list.
    [WinFormsFact]
    public void Find_UnknownPropertyName_ThrowsArgumentException()
    {
        CapabilityList list = new(sorting: false, searching: true, advancedSorting: false, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        Assert.Throws<ArgumentException>(() => source.Find("Missing", "Beta"));
        Assert.Equal(0, list.FindCallCount);
    }

    // With advanced sorting, Sort strings are parsed into sort descriptions, including brackets, case and direction keywords.
    [WinFormsTheory]
    [InlineData("Name", nameof(Item.Name), ListSortDirection.Ascending)]
    [InlineData("name desc", nameof(Item.Name), ListSortDirection.Descending)]
    [InlineData("[Value] DESC", nameof(Item.Value), ListSortDirection.Descending)]
    [InlineData("  Value ASC  ", nameof(Item.Value), ListSortDirection.Ascending)]
    public void Sort_AdvancedSortingList_ParsesSingleColumn(string sort, string expectedProperty, ListSortDirection expectedDirection)
    {
        CapabilityList list = new(sorting: true, searching: false, advancedSorting: true, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        source.Sort = sort;

        Assert.Equal(1, list.AdvancedSortCallCount);
        Assert.Equal(0, list.SortCallCount);
        ListSortDescription description = Assert.Single(source.SortDescriptions.Cast<ListSortDescription>());
        Assert.Equal(expectedProperty, description.PropertyDescriptor!.Name);
        Assert.Equal(expectedDirection, description.SortDirection);
    }

    // With advanced sorting, a multi-column Sort string is applied in order, and clearing Sort removes it.
    [WinFormsFact]
    public void Sort_AdvancedSortingList_AppliesMultipleColumnsAndRemovesWhenNull()
    {
        CapabilityList list = new(sorting: true, searching: false, advancedSorting: true, filtering: false,
        [
            new("Beta", 1),
            new("Alpha", 2),
            new("Beta", 3),
            new("Alpha", 1)
        ]);
        using BindingSource source = new(list, dataMember: string.Empty);

        source.Sort = "Name DESC, Value";

        Assert.Equal(1, list.AdvancedSortCallCount);
        Assert.Equal(2, source.SortDescriptions.Count);
        Assert.Same(s_nameProperty, source.SortDescriptions[0]!.PropertyDescriptor);
        Assert.Equal(ListSortDirection.Descending, source.SortDescriptions[0]!.SortDirection);
        Assert.Same(s_valueProperty, source.SortDescriptions[1]!.PropertyDescriptor);
        Assert.Equal(ListSortDirection.Ascending, source.SortDescriptions[1]!.SortDirection);
        Assert.Equal(["Beta1", "Beta3", "Alpha1", "Alpha2"], source.Cast<Item>().Select(i => $"{i.Name}{i.Value}"));

        source.Sort = null;

        Assert.Equal(1, list.RemoveSortCallCount);
        Assert.Empty(source.SortDescriptions);
        Assert.False(source.IsSorted);
    }

    // ApplySort with a description collection forwards the exact collection to an IBindingListView with advanced sorting.
    [WinFormsFact]
    public void ApplySortDescriptions_AdvancedSortingList_DelegatesToList()
    {
        CapabilityList list = new(sorting: true, searching: false, advancedSorting: true, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);
        ListSortDescriptionCollection sorts = new([new(s_valueProperty, ListSortDirection.Ascending)]);

        source.ApplySort(sorts);

        Assert.Equal(1, list.AdvancedSortCallCount);
        Assert.Same(sorts, source.SortDescriptions);
        Assert.True(source.IsSorted);
        Assert.Equal([1, 2, 3], source.Cast<Item>().Select(i => i.Value));
    }

    // Sort strings naming a missing property or with unbalanced brackets are rejected without touching the list.
    [WinFormsTheory]
    [InlineData("Missing")]
    [InlineData("[Name")]
    [InlineData("Name ASC, Missing DESC")]
    public void Sort_InvalidSortString_ThrowsArgumentException(string sort)
    {
        CapabilityList list = new(sorting: true, searching: false, advancedSorting: true, filtering: false, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        Assert.Throws<ArgumentException>(() => source.Sort = sort);
        Assert.Equal(0, list.AdvancedSortCallCount);
        Assert.Equal(0, list.SortCallCount);
        Assert.False(((IBindingList)list).IsSorted);
    }

    // A filtering list receives the Filter value, and RemoveFilter clears it on both the binding source and the list.
    [WinFormsFact]
    public void FilterAndRemoveFilter_FilteringList_DelegatesToList()
    {
        CapabilityList list = new(sorting: false, searching: false, advancedSorting: false, filtering: true, CreateItems());
        using BindingSource source = new(list, dataMember: string.Empty);

        source.Filter = "Name = 'Alpha'";

        Assert.Equal("Name = 'Alpha'", list.Filter);
        Assert.Equal(1, list.FilterSetCount);

        // Assigning the same value again is not forwarded a second time.
        source.Filter = "Name = 'Alpha'";
        Assert.Equal(1, list.FilterSetCount);

        source.RemoveFilter();

        Assert.Null(source.Filter);
        Assert.Null(list.Filter);
        Assert.Equal(1, list.RemoveFilterCallCount);
    }

    // A real DataView sorts by several columns, filters rows and searches the sorted view, and each can be undone.
    [WinFormsFact]
    public void SortFilterFind_DataTable_OperateOnDataView()
    {
        using DataTable table = CreateItemTable();
        using BindingSource source = new(table, dataMember: string.Empty);
        DataView view = Assert.IsType<DataView>(source.List);

        source.Sort = "Category ASC, Name DESC";

        Assert.True(source.IsSorted);
        Assert.Equal("Category ASC, Name DESC", source.Sort);
        Assert.Equal(2, source.SortDescriptions.Count);
        Assert.Equal(["Charlie", "Alpha", "Delta", "Beta"], GetNames(source));
        Assert.Equal(2, source.Find("Name", "Delta"));
        Assert.Equal(-1, source.Find("Name", "Missing"));

        source.Filter = "Category = 'B'";

        Assert.Equal("Category = 'B'", view.RowFilter);
        Assert.Equal(["Delta", "Beta"], GetNames(source));
        Assert.Equal(0, source.Find("Name", "Delta"));

        source.RemoveFilter();
        source.RemoveSort();

        Assert.Null(source.Filter);
        Assert.Null(source.Sort);
        Assert.Equal(string.Empty, view.RowFilter);
        Assert.False(source.IsSorted);
        Assert.Equal(["Charlie", "Alpha", "Beta", "Delta"], GetNames(source));
    }

    // A Filter chosen while the default list cannot filter is remembered and applied once a filtering list is bound.
    [WinFormsFact]
    public void Filter_SetBeforeDataSource_IsAppliedWhenListIsBound()
    {
        using DataTable table = CreateItemTable();
        using BindingSource source = new()
        {
            Filter = "Category = 'A'"
        };

        Assert.False(source.SupportsFiltering);
        Assert.Equal(4, table.DefaultView.Count);

        source.DataSource = table;

        DataView view = Assert.IsType<DataView>(source.List);
        Assert.Equal("Category = 'A'", view.RowFilter);
        Assert.Equal(["Charlie", "Alpha"], GetNames(source));
    }

    // During initialization the Sort and Filter values are deferred, then applied together when EndInit binds the list.
    [WinFormsFact]
    public void SortAndFilter_SetDuringInitialization_AreAppliedAtEndInit()
    {
        using DataTable table = CreateItemTable();
        using BindingSource source = new();

        ((ISupportInitialize)source).BeginInit();
        source.DataSource = table;
        source.Sort = "Name";
        source.Filter = "Category = 'B'";

        Assert.Equal(string.Empty, table.DefaultView.Sort);
        Assert.Equal(string.Empty, table.DefaultView.RowFilter);

        ((ISupportInitialize)source).EndInit();

        Assert.Equal("Category = 'B'", table.DefaultView.RowFilter);
        Assert.True(source.IsSorted);
        Assert.Equal(["Beta", "Delta"], GetNames(source));
    }

    // When the data source was bound before initialization began and is not reassigned during it, EndInit does not
    // rebind the list. Sort and Filter values set during initialization are remembered by the properties but are not
    // pushed to the list until they are set again. This pins the existing behavior.
    [WinFormsFact]
    public void SortAndFilter_SetDuringInitializationWithExistingDataSource_AreNotAppliedUntilSetAgain()
    {
        using DataTable table = CreateItemTable();
        using BindingSource source = new(table, dataMember: string.Empty);

        ((ISupportInitialize)source).BeginInit();
        source.Sort = "Name";
        source.Filter = "Category = 'B'";
        ((ISupportInitialize)source).EndInit();

        Assert.True(((ISupportInitializeNotification)source).IsInitialized);
        Assert.Same(table.DefaultView, source.List);
        Assert.Equal("Name", source.Sort);
        Assert.Equal("Category = 'B'", source.Filter);
        Assert.Equal(string.Empty, table.DefaultView.Sort);
        Assert.Equal(string.Empty, table.DefaultView.RowFilter);
        Assert.False(source.IsSorted);
        Assert.Equal(["Charlie", "Alpha", "Beta", "Delta"], GetNames(source));

        source.Sort = "Name";

        Assert.True(source.IsSorted);
        Assert.Equal("Name", source.SortProperty?.Name);
        Assert.Equal(ListSortDirection.Ascending, source.SortDirection);

        source.Filter = "Category = 'B'";

        Assert.Equal("Category = 'B'", table.DefaultView.RowFilter);
        Assert.Equal(["Beta", "Delta"], GetNames(source));
    }

    // Replacing the data source reapplies the remembered Sort and Filter to the new list.
    [WinFormsFact]
    public void SortAndFilter_DataSourceReplaced_AreReappliedToNewList()
    {
        using DataTable first = CreateItemTable();
        using DataTable second = CreateItemTable();
        second.Rows.Add("Echo", 5, "A");
        using BindingSource source = new(first, dataMember: string.Empty)
        {
            Sort = "Name DESC",
            Filter = "Category = 'A'"
        };

        source.DataSource = second;

        Assert.Same(second.DefaultView, source.List);
        Assert.Equal("Category = 'A'", second.DefaultView.RowFilter);
        Assert.Equal(["Echo", "Charlie", "Alpha"], GetNames(source));
    }

    // Item properties and list names for a DataSet data member resolve through the typed list, including relation accessors.
    [WinFormsFact]
    public void GetItemPropertiesAndListName_DataSetMember_ResolveNestedRelation()
    {
        using DataSet dataSet = CreateParentChildDataSet();
        using BindingSource source = new(dataSet, "Parents");

        PropertyDescriptorCollection parentProperties = source.GetItemProperties(null);
        PropertyDescriptor relation = parentProperties["ParentChildren"]!;

        Assert.Equal(["Id", "Name", "ParentChildren"], parentProperties.Cast<PropertyDescriptor>().Select(p => p.Name));
        Assert.Equal("Parents", source.GetListName(null));
        Assert.Equal(
            ["ParentId", "Title"],
            source.GetItemProperties([relation]).Cast<PropertyDescriptor>().Select(p => p.Name));
        Assert.Equal("Children", source.GetListName([relation]));
    }

    // Item properties and list names for object graphs resolve through list accessors to the nested item type.
    [WinFormsFact]
    public void GetItemPropertiesAndListName_ObjectList_ResolveNestedListAccessor()
    {
        List<Parent> parents = CreateParents();
        using BindingSource source = new(parents, dataMember: string.Empty);
        PropertyDescriptor children = TypeDescriptor.GetProperties(typeof(Parent))[nameof(Parent.Children)]!;

        Assert.Equal(
            [nameof(Parent.Children), nameof(Parent.Name)],
            source.GetItemProperties(null).Cast<PropertyDescriptor>().Select(p => p.Name).Order());
        Assert.Equal(nameof(Parent), source.GetListName(null));
        Assert.Equal(
            [nameof(Child.Title)],
            source.GetItemProperties([children]).Cast<PropertyDescriptor>().Select(p => p.Name));
        Assert.Equal(nameof(Child), source.GetListName([children]));
    }

    // A binding source over another binding source resolves the data member from the provider's current item and follows it.
    [WinFormsFact]
    public void DataMember_CurrencyManagerProviderDataSource_ResolvesNestedListOfCurrentItem()
    {
        List<Parent> parents = CreateParents();
        using BindingSource parentSource = new(parents, dataMember: string.Empty);
        using BindingSource childSource = new(parentSource, nameof(Parent.Children));

        Assert.Same(parents[0].Children, childSource.List);
        Assert.Equal(["One-A", "One-B"], childSource.Cast<Child>().Select(c => c.Title));
        Assert.Equal(nameof(Child), childSource.GetListName(null));
        Assert.Equal(
            [nameof(Child.Title)],
            childSource.GetItemProperties(null).Cast<PropertyDescriptor>().Select(p => p.Name));

        parentSource.Position = 1;

        Assert.Same(parents[1].Children, childSource.List);
        Assert.Equal(["Two-A"], childSource.Cast<Child>().Select(c => c.Title));
    }

    // The related currency manager is the main manager for no member, null for dotted paths, and a cached per-member manager otherwise.
    [WinFormsFact]
    public void GetRelatedCurrencyManager_DataSetRelation_ResolvesAndCachesRelatedManager()
    {
        using DataSet dataSet = CreateParentChildDataSet();
        using BindingSource source = new(dataSet, "Parents");

        Assert.Same(source.CurrencyManager, source.GetRelatedCurrencyManager(null));
        Assert.Same(source.CurrencyManager, source.GetRelatedCurrencyManager(string.Empty));
        Assert.Null(source.GetRelatedCurrencyManager("ParentChildren.Title"));

        CurrencyManager related = source.GetRelatedCurrencyManager("ParentChildren")!;

        Assert.NotNull(related);
        Assert.NotSame(source.CurrencyManager, related);
        Assert.Same(related, source.GetRelatedCurrencyManager("parentchildren"));
        Assert.Equal(["One-A", "One-B"], related.List.Cast<DataRowView>().Select(r => (string)r["Title"]));

        source.Position = 1;

        Assert.Equal(["Two-A"], related.List.Cast<DataRowView>().Select(r => (string)r["Title"]));
    }

    private static List<Item> CreateItems() =>
    [
        new("Charlie", 3),
        new("Alpha", 1),
        new("Beta", 2)
    ];

    private static List<Parent> CreateParents() =>
    [
        new("One", [new("One-A"), new("One-B")]),
        new("Two", [new("Two-A")])
    ];

    private static DataTable CreateItemTable()
    {
        DataTable table = new("Items");
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("Value", typeof(int));
        table.Columns.Add("Category", typeof(string));
        table.Rows.Add("Charlie", 3, "A");
        table.Rows.Add("Alpha", 1, "A");
        table.Rows.Add("Beta", 2, "B");
        table.Rows.Add("Delta", 4, "B");

        return table;
    }

    private static DataSet CreateParentChildDataSet()
    {
        DataSet dataSet = new();
        DataTable parents = dataSet.Tables.Add("Parents");
        parents.Columns.Add("Id", typeof(int));
        parents.Columns.Add("Name", typeof(string));
        parents.Rows.Add(1, "One");
        parents.Rows.Add(2, "Two");

        DataTable children = dataSet.Tables.Add("Children");
        children.Columns.Add("ParentId", typeof(int));
        children.Columns.Add("Title", typeof(string));
        children.Rows.Add(1, "One-A");
        children.Rows.Add(1, "One-B");
        children.Rows.Add(2, "Two-A");

        dataSet.Relations.Add("ParentChildren", parents.Columns["Id"]!, children.Columns["ParentId"]!);

        return dataSet;
    }

    private static IEnumerable<string> GetNames(BindingSource source)
        => source.Cast<DataRowView>().Select(r => (string)r["Name"]);

    /// <summary>
    ///  Item with a string and an integer property used for sorting and searching.
    /// </summary>
    private sealed class Item(string name, int value)
    {
        public string Name { get; } = name;

        public int Value { get; } = value;
    }

    /// <summary>
    ///  Item that owns a nested list of children.
    /// </summary>
    private sealed class Parent(string name, List<Child> children)
    {
        public string Name { get; } = name;

        public List<Child> Children { get; } = children;
    }

    /// <summary>
    ///  Nested item type exposed through <see cref="Parent.Children"/>.
    /// </summary>
    private sealed class Child(string title)
    {
        public string Title { get; } = title;
    }

    /// <summary>
    ///  Binding list whose sorting, searching, advanced sorting and filtering support is configurable.
    /// </summary>
    /// <remarks>
    ///  <para>
    ///   Every call is counted on entry, so tests can tell whether a request reached the list. Unsupported
    ///   operations then throw <see cref="NotSupportedException"/>, like real lists do, and supported operations
    ///   are performed on the items.
    ///  </para>
    /// </remarks>
    private sealed class CapabilityList : BindingList<Item>, IBindingListView
    {
        private readonly bool _sorting;
        private readonly bool _searching;
        private readonly bool _advancedSorting;
        private readonly bool _filtering;
        private List<Item>? _unsortedItems;
        private PropertyDescriptor? _sortProperty;
        private ListSortDirection _sortDirection;
        private ListSortDescriptionCollection _sortDescriptions = new();
        private string? _filter;

        public CapabilityList(bool sorting, bool searching, bool advancedSorting, bool filtering, List<Item>? items = null)
            : base(items ?? [])
        {
            _sorting = sorting;
            _searching = searching;
            _advancedSorting = advancedSorting;
            _filtering = filtering;
        }

        public int SortCallCount { get; private set; }

        public int AdvancedSortCallCount { get; private set; }

        public int RemoveSortCallCount { get; private set; }

        public int FindCallCount { get; private set; }

        public int FilterSetCount { get; private set; }

        public int RemoveFilterCallCount { get; private set; }

        public bool SupportsAdvancedSorting => _advancedSorting;

        public bool SupportsFiltering => _filtering;

        public ListSortDescriptionCollection SortDescriptions => _sortDescriptions;

        public string? Filter
        {
            get => _filter;
            set
            {
                FilterSetCount++;
                if (!_filtering)
                {
                    throw new NotSupportedException();
                }

                _filter = value;
            }
        }

        protected override bool SupportsSortingCore => _sorting;

        protected override bool SupportsSearchingCore => _searching;

        protected override bool IsSortedCore => _unsortedItems is not null;

        protected override PropertyDescriptor? SortPropertyCore => _sortProperty;

        protected override ListSortDirection SortDirectionCore => _sortDirection;

        protected override void ApplySortCore(PropertyDescriptor prop, ListSortDirection direction)
        {
            SortCallCount++;
            if (!_sorting)
            {
                base.ApplySortCore(prop, direction);
            }

            _sortProperty = prop;
            _sortDirection = direction;
            SortItems(new ListSortDescriptionCollection([new(prop, direction)]));
        }

        public void ApplySort(ListSortDescriptionCollection sorts)
        {
            AdvancedSortCallCount++;
            if (!_advancedSorting)
            {
                throw new NotSupportedException();
            }

            _sortDescriptions = sorts;
            SortItems(sorts);
        }

        protected override void RemoveSortCore()
        {
            RemoveSortCallCount++;
            if (!_sorting)
            {
                base.RemoveSortCore();
            }

            if (_unsortedItems is not null)
            {
                List<Item> items = (List<Item>)Items;
                items.Clear();
                items.AddRange(_unsortedItems);
                _unsortedItems = null;
            }

            _sortProperty = null;
            _sortDirection = ListSortDirection.Ascending;
            _sortDescriptions = new();
            OnListChanged(new ListChangedEventArgs(ListChangedType.Reset, -1));
        }

        protected override int FindCore(PropertyDescriptor prop, object key)
        {
            FindCallCount++;
            if (!_searching)
            {
                return base.FindCore(prop, key);
            }

            for (int i = 0; i < Count; i++)
            {
                if (Equals(prop.GetValue(this[i]), key))
                {
                    return i;
                }
            }

            return -1;
        }

        public void RemoveFilter()
        {
            RemoveFilterCallCount++;
            if (!_filtering)
            {
                throw new NotSupportedException();
            }

            _filter = null;
        }

        private void SortItems(ListSortDescriptionCollection sorts)
        {
            List<Item> items = (List<Item>)Items;
            _unsortedItems ??= [.. items];
            items.Sort((x, y) =>
            {
                foreach (ListSortDescription sort in sorts)
                {
                    int result = Comparer<object>.Default.Compare(
                        sort.PropertyDescriptor!.GetValue(x),
                        sort.PropertyDescriptor.GetValue(y));
                    if (result != 0)
                    {
                        return sort.SortDirection == ListSortDirection.Ascending ? result : -result;
                    }
                }

                return 0;
            });

            OnListChanged(new ListChangedEventArgs(ListChangedType.Reset, -1));
        }
    }
}
