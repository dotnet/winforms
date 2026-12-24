// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections;
using System.ComponentModel;
using System.Reflection;
using Moq;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class BindingContextTests
{
    [Fact]
    public void BindingContext_Ctor_Default()
    {
        BindingContext context = [];
        Assert.False(context.IsReadOnly);
        Assert.Empty(context);
    }

    [Fact]
    public void BindingContext_ICollection_GetProperties_ReturnsExpected()
    {
        ICollection context = new BindingContext();
        Assert.False(context.IsSynchronized);
        Assert.Same(context, context.SyncRoot);
        Assert.Empty(context);
        Assert.Empty(context);
    }

    [Fact]
    public void BindingContext_Count_GetWithNullWeakReferenceTarget_ScrubsWeakRefs()
    {
        // Counting the cache drops stale managers without dropping the live ones.
        var (context, staleKeys, liveEntries) = CreateCacheWithStaleManagers();

        int count = ((ICollection)context).Count;
        Assert.Equal(liveEntries.Length, count);
        AssertCacheAfterScrubbing(context, staleKeys, liveEntries);
    }

    [Fact]
    public void BindingContext_Add_NullDataSource_ThrowsArgumentNullException()
    {
        SubBindingContext context = new();
        using BindingSource source = [];
        Assert.Throws<ArgumentNullException>("dataSource", () => context.Add(null, source.CurrencyManager));
    }

    [Fact]
    public void BindingContext_Add_Invoke_GetReturnsExpected()
    {
        SubBindingContext context = new();
        using BindingSource source1 = [];
        using BindingSource source2 = [];
        DataSource dataSource = new();
        context.Add(dataSource, source1.CurrencyManager);
        Assert.Single(context);

        Assert.Same(source1.CurrencyManager, context[dataSource]);
        Assert.Same(source1.CurrencyManager, context[dataSource, null]);
        Assert.Same(source1.CurrencyManager, context[dataSource, string.Empty]);

        // Set new value.
        context.Add(dataSource, source2.CurrencyManager);
        Assert.Single(context);
        Assert.Same(source2.CurrencyManager, context[dataSource]);
        Assert.Same(source2.CurrencyManager, context[dataSource, null]);
        Assert.Same(source2.CurrencyManager, context[dataSource, string.Empty]);
    }

    [Fact]
    public void BindingContext_Add_InvokeMultiple_Success()
    {
        SubBindingContext context = new();
        using BindingSource source1 = [];
        using BindingSource source2 = [];
        DataSource dataSource1 = new();
        DataSource dataSource2 = new();
        context.Add(dataSource1, source1.CurrencyManager);
        context.Add(dataSource2, source2.CurrencyManager);
        Assert.Equal(2, ((ICollection)context).Count);

        Assert.Same(source1.CurrencyManager, context[dataSource1]);
        Assert.Same(source2.CurrencyManager, context[dataSource2]);
    }

    [Fact]
    public void BindingContext_Add_NullListManager_ThrowsArgumentNullException()
    {
        SubBindingContext context = new();
        Assert.Throws<ArgumentNullException>("listManager", () => context.Add(1, null));
    }

    [Fact]
    public void BindingContext_AddCore_Invoke_GetReturnsExpected()
    {
        SubBindingContext context = new();
        using BindingSource source1 = [];
        using BindingSource source2 = [];
        DataSource dataSource = new();
        context.AddCore(dataSource, source1.CurrencyManager);
        Assert.Single(context);

        Assert.Same(source1.CurrencyManager, context[dataSource]);
        Assert.Same(source1.CurrencyManager, context[dataSource, null]);
        Assert.Same(source1.CurrencyManager, context[dataSource, string.Empty]);

        // Set new value.
        context.AddCore(dataSource, source2.CurrencyManager);
        Assert.Single(context);
        Assert.Same(source2.CurrencyManager, context[dataSource]);
        Assert.Same(source2.CurrencyManager, context[dataSource, null]);
        Assert.Same(source2.CurrencyManager, context[dataSource, string.Empty]);
    }

    [Fact]
    public void BindingContext_AddCore_InvokeMultiple_Success()
    {
        SubBindingContext context = new();
        using BindingSource source1 = [];
        using BindingSource source2 = [];
        DataSource dataSource1 = new();
        DataSource dataSource2 = new();
        context.AddCore(dataSource1, source1.CurrencyManager);
        context.AddCore(dataSource2, source2.CurrencyManager);
        Assert.Equal(2, ((ICollection)context).Count);

        Assert.Same(source1.CurrencyManager, context[dataSource1]);
        Assert.Same(source2.CurrencyManager, context[dataSource2]);
    }

    [Fact]
    public void BindingContext_AddCore_NullDataSource_ThrowsArgumentNullException()
    {
        SubBindingContext context = new();
        using BindingSource source = [];
        Assert.Throws<ArgumentNullException>("dataSource", () => context.AddCore(null, source.CurrencyManager));
    }

    [Fact]
    public void BindingContext_AddCore_NullListManager_ThrowsArgumentNullException()
    {
        SubBindingContext context = new();
        Assert.Throws<ArgumentNullException>("listManager", () => context.AddCore(1, null));
    }

    [Fact]
    public void BindingContext_CopyTo_Invoke_Success()
    {
        SubBindingContext context = new();
        using BindingSource source = [];
        DataSource dataSource = new();
        context.Add(dataSource, source.CurrencyManager);

        object[] array = [1, 2, 3];
        ((ICollection)context).CopyTo(array, 1);
        Assert.Equal(1, array[0]);
        Assert.NotNull(Assert.IsType<DictionaryEntry>(array[1]).Key);
        Assert.Equal(source.CurrencyManager, Assert.IsType<WeakReference>(Assert.IsType<DictionaryEntry>(array[1]).Value).Target);
        Assert.Equal(3, array[2]);
    }

    [Fact]
    public void BindingContext_CopyTo_WithNullWeakReferenceTarget_ScrubsWeakRefs()
    {
        // CopyTo writes only the live managers at the requested offset.
        var (context, staleKeys, liveEntries) = CreateCacheWithStaleManagers();

        object[] destArray = [1, 2, 3, 4, 5];
        ((ICollection)context).CopyTo(destArray, index: 1);
        Assert.Equal(1, destArray[0]);
        Assert.Equal(5, destArray[^1]);
        AssertLiveManagers(destArray[1..^1], liveEntries);
        AssertCacheAfterScrubbing(context, staleKeys, liveEntries);
    }

    [Fact]
    public void BindingContext_GetEnumerator_WithNullWeakReferenceTarget_ScrubsWeakRefs()
    {
        // Enumeration skips stale managers and returns the original live managers.
        var (context, staleKeys, liveEntries) = CreateCacheWithStaleManagers();

        List<object> entries = [];
        foreach (object entry in (IEnumerable)context)
        {
            entries.Add(entry);
        }

        AssertLiveManagers(entries, liveEntries);
        AssertCacheAfterScrubbing(context, staleKeys, liveEntries);
    }

    [Fact]
    public void BindingContext_Remove_Invoke_Success()
    {
        // Removing the root manager leaves its related manager and other sources cached.
        SubBindingContext context = new();
        ParentDataSource source = new() { ParentProperty = new DataSource() };
        DataSource otherSource = new();
        const string Member = nameof(ParentDataSource.ParentProperty);
        BindingManagerBase rootManager = context[source];
        BindingManagerBase relatedManager = context[source, Member];
        BindingManagerBase otherManager = context[otherSource];
        Assert.True(context.Contains(source));

        context.Remove(source);
        Assert.False(context.Contains(source));

        context.Remove(source);
        Assert.False(context.Contains(source));
        Assert.Equal(2, ((ICollection)context).Count);
        Assert.Same(relatedManager, context[source, Member]);
        Assert.Same(otherManager, context[otherSource]);

        var replacement = Assert.IsType<PropertyManager>(context[source]);
        Assert.NotSame(rootManager, replacement);
        Assert.Same(source, replacement.Current);
        Assert.Same(replacement, context[source]);
        Assert.Same(relatedManager, context[source, Member]);
    }

    [Fact]
    public void BindingContext_Remove_NullDataSource_ThrowsArgumentNullException()
    {
        SubBindingContext context = new();
        Assert.Throws<ArgumentNullException>("dataSource", () => context.Remove(null));
    }

    [Fact]
    public void BindingContext_RemoveCore_Invoke_Success()
    {
        SubBindingContext context = new();
        using BindingSource source1 = [];
        DataSource dataSource1 = new();
        using BindingSource source2 = [];
        DataSource dataSource2 = new();
        context.Add(dataSource1, source1.CurrencyManager);
        context.Add(dataSource2, source2.CurrencyManager);

        context.RemoveCore(dataSource1);
        Assert.Single(context);

        // Remove again.
        context.RemoveCore(dataSource1);
        Assert.Single(context);

        context.RemoveCore(dataSource2);
        Assert.Empty(context);

        // Remove again.
        context.RemoveCore(dataSource2);
        Assert.Empty(context);
    }

    [Fact]
    public void BindingContext_RemoveCore_NullDataSource_ThrowsArgumentNullException()
    {
        SubBindingContext context = new();
        Assert.Throws<ArgumentNullException>("dataSource", () => context.RemoveCore(null));
    }

    [Fact]
    public void BindingContext_Clear_Empty_Success()
    {
        SubBindingContext context = new();
        context.Clear();
        Assert.Empty(context);

        // Clear again.
        context.Clear();
        Assert.Empty(context);
    }

    [Fact]
    public void BindingContext_Clear_NotEmpty_Success()
    {
        // Clearing evicts both root and related managers even while they are still alive.
        SubBindingContext context = new();
        ParentDataSource source = new() { ParentProperty = new DataSource() };
        const string Member = nameof(ParentDataSource.ParentProperty);
        BindingManagerBase rootManager = context[source];
        BindingManagerBase relatedManager = context[source, Member];
        Assert.True(context.Contains(source));
        Assert.True(context.Contains(source, Member));

        context.Clear();
        Assert.False(context.Contains(source));
        Assert.False(context.Contains(source, Member));
        Assert.Empty(context);

        BindingManagerBase newRoot = context[source];
        BindingManagerBase newRelated = context[source, Member];
        Assert.NotSame(rootManager, newRoot);
        Assert.NotSame(relatedManager, newRelated);
        Assert.Same(source, newRoot.Current);
        Assert.Same(source.ParentProperty, newRelated.Current);
    }

    [Fact]
    public void BindingContext_ClearCore_Empty_Success()
    {
        SubBindingContext context = new();
        context.ClearCore();
        Assert.Empty(context);

        // Clear again.
        context.ClearCore();
        Assert.Empty(context);
    }

    [Fact]
    public void BindingContext_ClearCore_NotEmpty_Success()
    {
        SubBindingContext context = new();
        using BindingSource source = [];
        context.Add(new DataSource(), source.CurrencyManager);

        // Clear again.
        context.ClearCore();
        Assert.Empty(context);

        context.ClearCore();
        Assert.Empty(context);
    }

    [Fact]
    public void BindingContext_Contains_DataSource_ReturnsExpected()
    {
        SubBindingContext context = new();
        using BindingSource source = [];
        DataSource dataSource = new();
        context.Add(dataSource, source.CurrencyManager);
        Assert.True(context.Contains(dataSource));
        Assert.True(context.Contains(dataSource, null));
        Assert.True(context.Contains(dataSource, string.Empty));
        Assert.False(context.Contains(1));
        Assert.False(context.Contains(1, null));
        Assert.False(context.Contains(1, string.Empty));
    }

    [Fact]
    public void BindingContext_Contains_DataSourceDataMember_ReturnsExpected()
    {
        SubBindingContext context = new();
        using BindingSource source = [];
        DataSource dataSource1 = new();
        DataSource dataSource2 = new();
        context.Add(dataSource1, source.CurrencyManager);
        Assert.NotNull(context[dataSource2, "Property"]);

        Assert.True(context.Contains(dataSource1, null));
        Assert.True(context.Contains(dataSource1, string.Empty));
        Assert.False(context.Contains(dataSource1, "Property"));
        Assert.True(context.Contains(dataSource2, null));
        Assert.True(context.Contains(dataSource2, string.Empty));
        Assert.True(context.Contains(dataSource2, "Property"));
        Assert.True(context.Contains(dataSource2, "property"));
        Assert.False(context.Contains(dataSource2, "NoSuchProperty"));
        Assert.False(context.Contains(1, "Property"));
    }

    [Fact]
    public void BindingContext_Contains_NullDataSource_ThrowsArgumentNullException()
    {
        BindingContext context = [];
        Assert.Throws<ArgumentNullException>("dataSource", () => context.Contains(null));
        Assert.Throws<ArgumentNullException>("dataSource", () => context.Contains(null, null));
        Assert.Throws<ArgumentNullException>("dataSource", () => context.Contains(null, string.Empty));
    }

    [Fact]
    public void BindingContext_Item_GetNoSuchDataSource_AddsToCollection()
    {
        BindingContext context = [];
        DataSource dataSource = new();
        PropertyManager manager = Assert.IsType<PropertyManager>(context[dataSource]);
        Assert.Same(dataSource, manager.Current);
        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Single(context);
        Assert.Same(manager, context[dataSource]);
    }

    [Fact]
    public void BindingContext_Item_EqualSources_UsesReferenceIdentity()
    {
        // Two separate sources with equal values must not share a manager.
        BindingContext context = [];
        ValueDataSource first = new(Property: 1);
        ValueDataSource second = new(Property: 1);
        Assert.Equal(first, second);

        var firstManager = Assert.IsType<PropertyManager>(context[first]);
        Assert.False(context.Contains(second));
        var secondManager = Assert.IsType<PropertyManager>(context[second]);

        Assert.NotSame(firstManager, secondManager);
        Assert.Same(first, firstManager.Current);
        Assert.Same(second, secondManager.Current);
        Assert.Same(firstManager, context[first]);
        Assert.Same(secondManager, context[second]);
    }

    [Fact]
    public void BindingContext_Item_GetIListDataSource_AddsToCollection()
    {
        BindingContext context = [];
        List<int> dataSource = [1, 2, 3];
        CurrencyManager manager = Assert.IsType<CurrencyManager>(context[dataSource]);
        Assert.Same(dataSource, manager.List);
        Assert.Equal(1, manager.Current);
        Assert.Equal(3, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Single(context);
        Assert.Same(manager, context[dataSource]);
    }

    [Fact]
    public void BindingContext_Item_GetArrayDataSource_AddsToCollection()
    {
        BindingContext context = [];
        int[] dataSource = [1, 2, 3];
        CurrencyManager manager = Assert.IsType<CurrencyManager>(context[dataSource]);
        Assert.Same(dataSource, manager.List);
        Assert.Equal(1, manager.Current);
        Assert.Equal(3, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Single(context);
        Assert.Same(manager, context[dataSource]);
    }

    [Fact]
    public void BindingContext_Item_GetIListSourceDataSource_AddsToCollection()
    {
        BindingContext context = [];
        List<int> dataSource = [1, 2, 3];
        Mock<IListSource> mockIListSource = new(MockBehavior.Strict);
        mockIListSource
            .Setup(s => s.GetList())
            .Returns(dataSource);

        CurrencyManager manager = Assert.IsType<CurrencyManager>(context[mockIListSource.Object]);
        Assert.Same(dataSource, manager.List);
        Assert.Equal(1, manager.Current);
        Assert.Equal(3, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Single(context);
        Assert.Same(manager, context[mockIListSource.Object]);
    }

    [Fact]
    public void BindingContext_Item_GetIListSourceDataSourceReturningNull_ThrowsArgumentNullException()
    {
        BindingContext context = [];
        Mock<IListSource> mockIListSource = new(MockBehavior.Strict);
        mockIListSource
            .Setup(s => s.GetList())
            .Returns((IList)null);

        Assert.Throws<ArgumentNullException>("dataSource", () => context[mockIListSource.Object]);
        Assert.Empty(context);
    }

    [Fact]
    public void BindingContext_Item_GetWithICurrencyManagerProvider_DoesNotAddToCollection()
    {
        BindingContext context = [];
        CurrencyManager manager = new BindingSource().CurrencyManager;
        Mock<ICurrencyManagerProvider> mockCurrencyManagerProvider = new();
        mockCurrencyManagerProvider
            .Setup(p => p.GetRelatedCurrencyManager("dataMember"))
            .Returns(manager);

        Assert.Same(manager, context[mockCurrencyManagerProvider.Object, "dataMember"]);
        Assert.Empty(context);
    }

    [Fact]
    public void BindingContext_Item_GetWithNullICurrencyManagerProvider_AddsToCollection()
    {
        BindingContext context = [];
        Mock<ICurrencyManagerProvider> mockCurrencyManagerProvider = new();
        mockCurrencyManagerProvider
            .Setup(p => p.GetRelatedCurrencyManager("dataMember"))
            .Returns((CurrencyManager)null);

        PropertyManager manager = Assert.IsType<PropertyManager>(context[mockCurrencyManagerProvider.Object]);
        Assert.Single(context);
        Assert.Same(manager, context[mockCurrencyManagerProvider.Object]);
    }

    public static IEnumerable<TheoryDataRow<object, string, object, int>> Item_DataSourceWithDataMember_TestData()
    {
        ParentDataSource dataSource = new()
        {
            ParentProperty = new DataSource
            {
                Property = 1
            }
        };
        yield return new(dataSource, "ParentProperty", dataSource.ParentProperty, 2);
        yield return new(dataSource, "ParentProperty.Property", dataSource.ParentProperty.Property, 3);
        yield return new(dataSource, "parentproperty", dataSource.ParentProperty, 2);
        yield return new(dataSource, "parentproperty.property", dataSource.ParentProperty.Property, 3);
    }

    [Theory]
    [MemberData(nameof(Item_DataSourceWithDataMember_TestData))]
    public void BindingContext_Item_GetNoSuchDataSourceWithDataMember_AddsToCollection(object dataSource, string dataMember, object expectedCurrent, int expectedCount)
    {
        BindingContext context = [];
        PropertyManager manager = Assert.IsAssignableFrom<PropertyManager>(context[dataSource, dataMember]);
        Assert.Equal(expectedCurrent, manager.Current);
        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Equal(expectedCount, ((ICollection)context).Count);
        Assert.Same(manager, context[dataSource, dataMember]);
        Assert.Same(manager, context[dataSource, dataMember.ToLowerInvariant()]);
    }

    [Fact]
    public void BindingContext_Item_GetWithAddedDataSourceWithDataMember_ThrowsArgumentException()
    {
        SubBindingContext context = new();
        using BindingSource source = [];
        DataSource dataSource = new();
        context.Add(dataSource, source.CurrencyManager);
        Assert.Throws<ArgumentException>(() => context[dataSource, "Property"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void BindingContext_Item_GetNoSuchDataSourceNullOrEmptyMember_AddsToCollection(string dataMember)
    {
        SubBindingContext context = new();
        DataSource dataSource = new();
        PropertyManager manager = Assert.IsType<PropertyManager>(context[dataSource, dataMember]);
        Assert.Single(context);
        Assert.Same(manager, context[dataSource]);
        Assert.Same(manager, context[dataSource, string.Empty]);
        Assert.Same(manager, context[dataSource]);
        Assert.Same(manager, context[dataSource, null]);
    }

    [Theory]
    [InlineData("NoSuchProperty", false)]
    [InlineData(".", false)]
    [InlineData("..", false)]
    [InlineData("ParentProperty.", false)]
    [InlineData("ParentProperty.NoSuchProperty", false)]
    [InlineData("MissingParent.RootOnlyProperty", true)]
    [InlineData("ParentProperty.RootOnlyProperty", true)]
    [InlineData("ParentProperty.RootOnlyProperty", false)]
    [InlineData("ParentProperty..Property", true)]
    public void BindingContext_Item_GetNoSuchDataSourceNoSuchDataMember_ThrowsArgumentException(string dataMember, bool hasParentProperty)
    {
        // An invalid path must fail even when a valid property could be mistaken for its leaf.
        BindingContext context = [];
        ParentDataSource dataSource = new()
        {
            ParentProperty = hasParentProperty ? new DataSource { Property = 1 } : null,
            RootOnlyProperty = 2
        };
        const string RootPath = nameof(ParentDataSource.RootOnlyProperty);
        const string NestedPath = $"{nameof(ParentDataSource.ParentProperty)}.{nameof(DataSource.Property)}";

        Assert.Throws<ArgumentException>(() => context[dataSource, dataMember]);
        Assert.False(context.Contains(dataSource, dataMember));
        Assert.False(context.Contains(dataSource, RootPath));
        Assert.False(context.Contains(dataSource, NestedPath));

        BindingManagerBase rootProperty = context[dataSource, RootPath];
        BindingManagerBase nestedProperty = context[dataSource, NestedPath];
        Assert.Equal(2, rootProperty.Current);
        Assert.Equal(dataSource.ParentProperty?.Property, nestedProperty.Current);

        Assert.Throws<ArgumentException>(() => context[dataSource, dataMember]);
        Assert.False(context.Contains(dataSource, dataMember));
        Assert.Same(rootProperty, context[dataSource, RootPath]);
        Assert.Same(nestedProperty, context[dataSource, NestedPath]);
    }

    [Fact]
    public void BindingContext_Item_NestedListsWithSameLeafName_UsesFullPath()
    {
        // Matching leaf names under different parent properties resolve to different lists.
        BindingContext context = [];
        List<int> leftItems = [1];
        List<int> rightItems = [2];
        var source = new { Left = new { Items = leftItems }, Right = new { Items = rightItems } };

        var left = Assert.IsAssignableFrom<CurrencyManager>(context[source, "Left.Items"]);
        var right = Assert.IsAssignableFrom<CurrencyManager>(context[source, "Right.Items"]);

        Assert.NotSame(left, right);
        Assert.Same(leftItems, left.List);
        Assert.Same(rightItems, right.List);
        Assert.Same(left, context[source, "left.items"]);
        Assert.Same(right, context[source, "RIGHT.ITEMS"]);
    }

    [Fact]
    public void BindingContext_Item_GetIListWithDataMemberReturningIList_AddsToCollection()
    {
        BindingContext context = [];
        List<int> list = [1, 2, 3];
        IListDataSource dataSource = new()
        {
            Property = list
        };

        CurrencyManager manager = Assert.IsAssignableFrom<CurrencyManager>(context[dataSource, "Property"]);
        Assert.Same(list, manager.List);
        Assert.Equal(1, manager.Current);
        Assert.Equal(3, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Equal(2, ((ICollection)context).Count);
        Assert.Same(manager, context[dataSource, "Property"]);
    }

    [Fact]
    public void BindingContext_Item_GetIListWithDataMemberReturningNonIList_AddsToCollection()
    {
        BindingContext context = [];
        List<int> list = [1, 2, 3];
        ObjectDataSource dataSource = new()
        {
            Property = list
        };

        PropertyManager manager = Assert.IsAssignableFrom<PropertyManager>(context[dataSource, "Property"]);
        Assert.Same(list, manager.Current);
        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Equal(2, ((ICollection)context).Count);
        Assert.Same(manager, context[dataSource, "Property"]);
    }

    [Fact]
    public void BindingContext_Item_GetArrayWithDataMember_AddsToCollection()
    {
        BindingContext context = [];
        int[] list = [1, 2, 3];
        IListDataSource dataSource = new()
        {
            Property = list
        };

        CurrencyManager manager = Assert.IsAssignableFrom<CurrencyManager>(context[dataSource, "Property"]);
        Assert.Same(list, manager.List);
        Assert.Equal(1, manager.Current);
        Assert.Equal(3, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Equal(2, ((ICollection)context).Count);
        Assert.Same(manager, context[dataSource, "Property"]);
    }

    [Fact]
    public void BindingContext_Item_GetIListSourceDataSourceWithDataMemberReturningIList_AddsToCollection()
    {
        BindingContext context = [];
        List<int> list = [1, 2, 3];
        IListDataSource dataSource = new();
        Mock<IListSource> mockIListSource = new(MockBehavior.Strict);
        mockIListSource
            .Setup(s => s.GetList())
            .Returns(list);
        Mock<IList> mockIList = mockIListSource.As<IList>();
        dataSource.Property = mockIList.Object;

        CurrencyManager manager = Assert.IsAssignableFrom<CurrencyManager>(context[dataSource, "Property"]);
        Assert.Same(list, manager.List);
        Assert.Equal(1, manager.Current);
        Assert.Equal(3, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Equal(2, ((ICollection)context).Count);
        Assert.Same(manager, context[dataSource, "Property"]);
    }

    [Fact]
    public void BindingContext_Item_GetIListSourceDataSourceWithDataMemberReturningNonIList_AddsToCollection()
    {
        BindingContext context = [];
        List<int> list = [1, 2, 3];
        IListSourceDataSource dataSource = new();
        Mock<IListSource> mockIListSource = new(MockBehavior.Strict);
        mockIListSource
            .Setup(s => s.GetList())
            .Returns(list);
        dataSource.Property = mockIListSource.Object;

        PropertyManager manager = Assert.IsAssignableFrom<PropertyManager>(context[dataSource, "Property"]);
        Assert.Same(mockIListSource.Object, manager.Current);
        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Equal(2, ((ICollection)context).Count);
        Assert.Same(manager, context[dataSource, "Property"]);
    }

    [ActiveIssue("https://github.com/dotnet/winforms/issues/11795")]
    [Fact]
    [SkipOnArchitecture(TestArchitectures.X86,
        "Flaky tests, see: https://github.com/dotnet/winforms/issues/11795")]
    public void BindingContext_Item_GetIListSourceDataSourceWithDataMemberReturningIListNull_ThrowsArgumentNullException()
    {
        BindingContext context = [];
        IListDataSource dataSource = new();
        Mock<IListSource> mockIListSource = new(MockBehavior.Strict);
        mockIListSource
            .Setup(s => s.GetList())
            .Returns((IList)null);
        Mock<IList> mockIList = mockIListSource.As<IList>();
        dataSource.Property = mockIList.Object;

        Assert.Throws<ArgumentNullException>("dataSource", () => context[dataSource, "Property"]);

        // Does, however, add the parent.
        PropertyManager parentManager = Assert.IsType<PropertyManager>(Assert.IsType<WeakReference>(Assert.IsType<DictionaryEntry>(Assert.Single(context)).Value).Target);
        Assert.Same(dataSource, parentManager.Current);
    }

    [Fact]
    public void BindingContext_Item_GetIListSourceDataSourceWithDataMemberReturningNonIListNull_AddsToCollection()
    {
        BindingContext context = [];
        IListSourceDataSource dataSource = new();
        Mock<IListSource> mockIListSource = new(MockBehavior.Strict);
        mockIListSource
            .Setup(s => s.GetList())
            .Returns((IList)null);
        dataSource.Property = mockIListSource.Object;

        PropertyManager manager = Assert.IsAssignableFrom<PropertyManager>(context[dataSource, "Property"]);
        Assert.Same(mockIListSource.Object, manager.Current);
        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Equal(2, ((ICollection)context).Count);
        Assert.Same(manager, context[dataSource, "Property"]);
    }

    [Fact]
    public void BindingContext_Item_ParentPositionChangedReentersLookup_ReturnsCachedManager()
    {
        const string ChildrenPath = "Parents.Children";
        const string GrandChildrenPath = "Parents.Children.GrandChildren";
        BindingContext context = [];
        var root = new { Parents = new BindingList<ReentrantParent>() };
        CurrencyManager parents = Assert.IsAssignableFrom<CurrencyManager>(context[root, "Parents"]);
        BindingManagerBase nestedChildren = null;
        BindingManagerBase grandChildren = null;
        bool reentered = false;

        parents.PositionChanged += (_, _) =>
        {
            if (!reentered && parents.Count > 0)
            {
                reentered = true;
                grandChildren = context[root, GrandChildrenPath];
                nestedChildren = context[root, ChildrenPath];
            }
        };

        BindingManagerBase children = context[root, ChildrenPath];

        Assert.NotNull(nestedChildren);
        Assert.Same(nestedChildren, children);
        Assert.Same(children, context[root, ChildrenPath]);
        Assert.NotNull(grandChildren);
        Assert.Same(grandChildren, context[root, GrandChildrenPath]);
        Assert.Empty(root.Parents);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BindingContext_Item_ListGetterReentersLookup_DetachesDuplicate(bool staleCacheEntry)
    {
        BindingContext context = [];
        BindingList<ReentrantParent> parents = [new(), new()];
        CurrencyManager parentManager = Assert.IsType<CurrencyManager>(context[parents]);
        string member = nameof(ReentrantParent.Children);
        if (staleCacheEntry)
        {
            _ = context[parents, member];
            WeakReference reference = Assert.IsType<WeakReference>(context.Cast<DictionaryEntry>()
                .Single(entry => !ReferenceEquals(((WeakReference)entry.Value).Target, parentManager)).Value);
            reference.Target = null;
        }

        BindingManagerBase nested = null;
        parents[0].OnGetChildren = () =>
        {
            parents[0].OnGetChildren = null;
            nested = context[parents, member];
        };

        BindingManagerBase outer = context[parents, member];
        Assert.NotNull(nested);
        Assert.Same(nested, outer);
        Assert.Same(outer, context[parents, member]);

        // The discarded manager must not query the next parent's child list.
        // Clearing the weak reference by hand leaves the original manager subscribed.
        int getterCalls = 0;
        parents[1].OnGetChildren = () => getterCalls++;
        parentManager.Position = 1;
        Assert.Equal(staleCacheEntry ? 2 : 1, getterCalls);
    }

    [Fact]
    public void BindingContext_Item_GetWithNullWeakReferenceTarget_Success()
    {
        BindingContext context = [];
        DataSource dataSource = new();
        PropertyManager manager = Assert.IsType<PropertyManager>(context[dataSource]);
        WeakReference reference = Assert.IsType<WeakReference>(Assert.IsType<DictionaryEntry>(Assert.Single(context)).Value);
        Assert.Same(manager, reference.Target);

        // Simulate a GC by assigning the weak reference to null.
        reference.Target = null;

        // Now get the new manager and verify it.
        PropertyManager newManager = Assert.IsType<PropertyManager>(context[dataSource]);
        Assert.NotSame(manager, newManager);
        Assert.Same(dataSource, newManager.Current);
        Assert.Equal(1, newManager.Count);
        Assert.Equal(0, newManager.Position);
        Assert.Single(context);
        Assert.Same(newManager, context[dataSource]);
    }

    [Fact]
    public void BindingContext_Item_GetNullDataSource_ThrowsArgumentNullException()
    {
        SubBindingContext context = new();
        Assert.Throws<ArgumentNullException>("dataSource", () => context[null]);
        Assert.Throws<ArgumentNullException>("dataSource", () => context[null, null]);
        Assert.Throws<ArgumentNullException>("dataSource", () => context[null, string.Empty]);
    }

    [Fact]
    public void BindingContext_CollectionChanged_Add_ThrowsNotImplementedException()
    {
        BindingContext context = [];
        CollectionChangeEventHandler handler = (sender, e) => { };
        Assert.Throws<NotImplementedException>(() => context.CollectionChanged += handler);
    }

    [Fact]
    public void BindingContext_CollectionChanged_Remove_Nop()
    {
        BindingContext context = [];
        CollectionChangeEventHandler handler = (sender, e) => { };
        context.CollectionChanged -= handler;
    }

    [Fact]
    public void BindingContext_OnCollectionChanged_Invoke_Nop()
    {
        SubBindingContext context = new();
        context.OnCollectionChanged(null);
    }

    [Fact]
    public void BindingContext_KeyEquals_Invoke_ReturnsExpected()
    {
        SubBindingContext context1 = new();
        SubBindingContext context2 = new();
        SubBindingContext context3 = new();
        SubBindingContext context4 = new();
        using BindingSource source1 = [];
        using BindingSource source2 = [];
        DataSource dataSource1 = new();
        DataSource dataSource2 = new();

        context1.Add(dataSource1, source1.CurrencyManager);
        context2.Add(dataSource1, source1.CurrencyManager);
        context3.Add(dataSource2, source1.CurrencyManager);
        context4.Add(dataSource2, source2.CurrencyManager);

        DictionaryEntry entry1 = Assert.IsType<DictionaryEntry>(Assert.Single(context1));
        DictionaryEntry entry2 = Assert.IsType<DictionaryEntry>(Assert.Single(context2));
        DictionaryEntry entry3 = Assert.IsType<DictionaryEntry>(Assert.Single(context3));
        DictionaryEntry entry4 = Assert.IsType<DictionaryEntry>(Assert.Single(context3));

        Assert.True(entry1.Key.Equals(entry1.Key));
        Assert.True(entry1.Key.Equals(entry2.Key));
        Assert.False(entry1.Key.Equals(entry3.Key));
        Assert.False(entry1.Key.Equals(entry4.Key));

        Assert.False(entry1.Key.Equals(new object()));
        Assert.False(entry1.Key.Equals(null));
    }

    [Fact]
    public void BindingContext_UpdateBinding_NewBindingWithoutDataMember_Success()
    {
        BindingContext context = [];
        DataSource dataSource = new();
        Binding binding = new(null, dataSource, "dataMember");

        BindingContext.UpdateBinding(context, binding);
        Assert.Single(context);

        PropertyManager manager = Assert.IsType<PropertyManager>(context[dataSource]);
        Assert.Same(binding, Assert.Single(manager.Bindings));
        Assert.Same(dataSource, manager.Current);
        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Same(manager, binding.BindingManagerBase);
    }

    [Fact]
    public void BindingContext_UpdateBinding_NewListBindingWithoutDataMember_Success()
    {
        BindingContext context = [];
        List<int> dataSource = [1, 2, 3];
        Binding binding = new(null, dataSource, "dataMember");

        BindingContext.UpdateBinding(context, binding);
        Assert.Single(context);

        CurrencyManager manager = Assert.IsType<CurrencyManager>(context[dataSource]);
        Assert.Same(binding, Assert.Single(manager.Bindings));
        Assert.Same(dataSource, manager.List);
        Assert.Equal(1, manager.Current);
        Assert.Equal(3, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Same(manager, binding.BindingManagerBase);
    }

    [Fact]
    public void BindingContext_UpdateBinding_NewBindingWithDataMember_Success()
    {
        BindingContext context = [];
        DataSource dataSource = new() { Property = 1 };
        Binding binding = new(null, dataSource, "Property.ignored");

        BindingContext.UpdateBinding(context, binding);
        Assert.Equal(2, ((ICollection)context).Count);

        PropertyManager manager = Assert.IsAssignableFrom<PropertyManager>(context[dataSource, "Property"]);
        Assert.Same(binding, Assert.Single(manager.Bindings));
        Assert.Equal(1, manager.Current);
        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Same(manager, binding.BindingManagerBase);
    }

    [Fact]
    public void BindingContext_UpdateBinding_NewListBindingWithDataMember_Success()
    {
        BindingContext context = [];
        List<int> list = [1, 2, 3];
        IListDataSource dataSource = new() { Property = list };
        Binding binding = new(null, dataSource, "Property.ignore");

        BindingContext.UpdateBinding(context, binding);
        Assert.Equal(2, ((ICollection)context).Count);

        CurrencyManager manager = Assert.IsAssignableFrom<CurrencyManager>(context[dataSource, "Property"]);
        Assert.Same(binding, Assert.Single(manager.Bindings));
        Assert.Same(list, manager.List);
        Assert.Equal(1, manager.Current);
        Assert.Equal(3, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Same(manager, binding.BindingManagerBase);
    }

    [Fact]
    public void BindingContext_UpdateBinding_UpdateBindingWithoutDataMember_Success()
    {
        BindingContext context1 = [];
        BindingContext context2 = [];
        DataSource dataSource = new();
        Binding binding = new(null, dataSource, "dataMember");

        BindingContext.UpdateBinding(context1, binding);
        Assert.Single(context1);
        Assert.Empty(context2);

        // Update.
        BindingContext.UpdateBinding(context2, binding);
        Assert.Single(context1);
        Assert.Single(context2);

        PropertyManager manager1 = Assert.IsType<PropertyManager>(context1[dataSource]);
        Assert.Empty(manager1.Bindings);
        Assert.Same(dataSource, manager1.Current);
        Assert.Equal(1, manager1.Count);
        Assert.Equal(0, manager1.Position);

        PropertyManager manager2 = Assert.IsType<PropertyManager>(context2[dataSource]);
        Assert.Same(binding, Assert.Single(manager2.Bindings));
        Assert.Same(dataSource, manager2.Current);
        Assert.Equal(1, manager2.Count);
        Assert.Equal(0, manager2.Position);
        Assert.Same(manager2, binding.BindingManagerBase);
    }

    [Fact]
    public void BindingContext_UpdateBinding_UpdateListBindingWithoutDataMember_Success()
    {
        BindingContext context1 = [];
        BindingContext context2 = [];
        List<int> dataSource = [1, 2, 3];
        Binding binding = new(null, dataSource, "dataMember");

        BindingContext.UpdateBinding(context1, binding);
        Assert.Single(context1);
        Assert.Empty(context2);

        // Obtain a reference to the manager1 before updating the binding to context2 to prevent context1 from GC collection.
        // GC is more aggressive on x86 platform.
        CurrencyManager manager1 = Assert.IsType<CurrencyManager>(context1[dataSource]);

        // Update.
        BindingContext.UpdateBinding(context2, binding);
        Assert.Single(context1);
        Assert.Single(context2);

        Assert.Empty(manager1.Bindings);
        Assert.Same(dataSource, manager1.List);
        Assert.Equal(1, manager1.Current);
        Assert.Equal(3, manager1.Count);
        Assert.Equal(0, manager1.Position);

        CurrencyManager manager2 = Assert.IsType<CurrencyManager>(context2[dataSource]);
        Assert.Same(binding, Assert.Single(manager2.Bindings));
        Assert.Same(dataSource, manager2.List);
        Assert.Equal(1, manager2.Current);
        Assert.Equal(3, manager2.Count);
        Assert.Equal(0, manager2.Position);
        Assert.Same(manager2, binding.BindingManagerBase);
    }

    [Fact]
    public void BindingContext_UpdateBinding_NullBindingContext_Success()
    {
        BindingContext context = [];
        DataSource dataSource = new();
        Binding binding = new(null, dataSource, "dataMember");

        // Without binding manager.
        BindingContext.UpdateBinding(null, binding);
        Assert.Null(binding.BindingManagerBase);

        // With binding manager.
        BindingContext.UpdateBinding(context, binding);
        Assert.Single(context);
        Assert.NotNull(binding.BindingManagerBase);

        BindingContext.UpdateBinding(null, binding);
        Assert.Single(context);

        PropertyManager manager = Assert.IsAssignableFrom<PropertyManager>(context[dataSource]);
        Assert.Empty(manager.Bindings);
        Assert.Equal(dataSource, manager.Current);
        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Null(binding.BindingManagerBase);
    }

    [Fact]
    public void BindingContext_InvokeCircularWithoutComponent_ThrowsArgumentException()
    {
        BindingContext context = [];
        DataSource dataSource = new();
        Binding binding = new(null, dataSource, "dataMember");

        BindingContext.UpdateBinding(context, binding);
        BindingManagerBase oldManager = binding.BindingManagerBase;
        int callCount = 0;
        oldManager.Bindings.CollectionChanged += (sender, e) =>
        {
            if (e.Action == CollectionChangeAction.Remove)
            {
                Assert.Null(binding.BindingManagerBase);
                MethodInfo m = oldManager.Bindings.GetType().GetMethod("Add", BindingFlags.NonPublic | BindingFlags.Instance);
                m.Invoke(oldManager.Bindings, [binding]);
                Assert.NotNull(binding.BindingManagerBase);
                callCount++;
            }
        };
        Assert.Throws<ArgumentException>("dataBinding", () => BindingContext.UpdateBinding(context, binding));
        Assert.Equal(1, callCount);
    }

    [Fact]
    public void BindingContext_InvokeCircularWithComponent_ThrowsArgumentException()
    {
        BindingContext context = [];
        DataSource dataSource = new();
        Binding binding = new(null, dataSource, "dataMember");
        Control control = new();
        control.DataBindings.Add(binding);
        Assert.NotNull(binding.BindableComponent);

        BindingContext.UpdateBinding(context, binding);
        BindingManagerBase oldManager = binding.BindingManagerBase;
        int callCount = 0;
        oldManager.Bindings.CollectionChanged += (sender, e) =>
        {
            if (e.Action == CollectionChangeAction.Remove)
            {
                Assert.Null(binding.BindingManagerBase);
                MethodInfo m = oldManager.Bindings.GetType().GetMethod("Add", BindingFlags.NonPublic | BindingFlags.Instance);
                m.Invoke(oldManager.Bindings, [binding]);
                Assert.NotNull(binding.BindingManagerBase);
                callCount++;
            }
        };
        Assert.Throws<ArgumentException>("dataBinding", () => BindingContext.UpdateBinding(context, binding));
        Assert.Equal(1, callCount);
    }

    [Fact]
    public void BindingContext_UpdateBinding_NullBinding_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("binding", () => BindingContext.UpdateBinding([], null));
    }

    private static (
        BindingContext Context,
        (object Source, string Member)[] StaleKeys,
        (object Source, string Member, BindingManagerBase Manager)[] LiveEntries) CreateCacheWithStaleManagers()
    {
        BindingContext context = [];
        DataSource staleRoot = new();
        var first = new { Property = 1, OtherProperty = 2 };
        DataSource second = new();
        (object Source, string Member, BindingManagerBase Manager)[] liveEntries =
        [
            (first, null, context[first]),
            (second, null, context[second]),
            (first, nameof(first.OtherProperty), context[first, nameof(first.OtherProperty)])
        ];
        (object Source, string Member)[] staleKeys =
        [
            (staleRoot, null),
            (first, nameof(first.Property)),
            (second, nameof(DataSource.Property))
        ];
        BindingManagerBase[] staleManagers = [.. staleKeys.Select(key => context[key.Source, key.Member])];
        WeakReference[] references = [.. context.Cast<DictionaryEntry>().Select(entry => Assert.IsType<WeakReference>(entry.Value))];

        // Simulate collection after enumeration, which would otherwise scrub stale entries.
        foreach (BindingManagerBase manager in staleManagers)
        {
            Assert.Single(references, reference => ReferenceEquals(reference.Target, manager)).Target = null;
        }

        return (context, staleKeys, liveEntries);
    }

    private static void AssertCacheAfterScrubbing(
        BindingContext context,
        (object Source, string Member)[] staleKeys,
        (object Source, string Member, BindingManagerBase Manager)[] liveEntries)
    {
        Assert.All(staleKeys, key => Assert.False(context.Contains(key.Source, key.Member)));
        Assert.All(liveEntries, entry => Assert.Same(entry.Manager, context[entry.Source, entry.Member]));
    }

    private static void AssertLiveManagers(
        IReadOnlyList<object> entries,
        (object Source, string Member, BindingManagerBase Manager)[] liveEntries)
    {
        Assert.Equal(liveEntries.Length, entries.Count);
        Assert.All(liveEntries, live => Assert.Contains(entries, item =>
        {
            var entry = Assert.IsType<DictionaryEntry>(item);
            return ReferenceEquals(Assert.IsType<WeakReference>(entry.Value).Target, live.Manager);
        }));
    }

    private class ParentDataSource
    {
        public DataSource ParentProperty { get; set; }

        public int RootOnlyProperty { get; set; }
    }

    /// <summary>
    ///  A data source with value equality.
    /// </summary>
    private sealed record ValueDataSource(int Property);

    private class DataSource
    {
        public int Property { get; set; }
    }

    private class IListDataSource
    {
        public IList Property { get; set; }
    }

    private class IListSourceDataSource
    {
        public IListSource Property { get; set; }
    }

    private class ObjectDataSource
    {
        public object Property { get; set; }
    }

    /// <summary>
    ///  A parent whose child-list getter can re-enter binding.
    /// </summary>
    private class ReentrantParent
    {
        private readonly BindingList<ReentrantChild> _children = [];

        public Action OnGetChildren { get; set; }

        public BindingList<ReentrantChild> Children
        {
            get
            {
                OnGetChildren?.Invoke();
                return _children;
            }
        }
    }

    /// <summary>
    ///  A child with a list that can be bound through its parent.
    /// </summary>
    private class ReentrantChild
    {
        public BindingList<string> GrandChildren { get; } = [];
    }

    private class SubBindingContext : BindingContext
    {
        public new void Add(object dataSource, BindingManagerBase listManager) => base.Add(dataSource, listManager);

        public new void AddCore(object dataSource, BindingManagerBase listManager) => base.AddCore(dataSource, listManager);

        public new void Remove(object dataSource) => base.Remove(dataSource);

        public new void RemoveCore(object dataSource) => base.RemoveCore(dataSource);

        public new void Clear() => base.Clear();

        public new void ClearCore() => base.ClearCore();

        public new void OnCollectionChanged(CollectionChangeEventArgs ccevent) => base.OnCollectionChanged(ccevent);
    }
}
