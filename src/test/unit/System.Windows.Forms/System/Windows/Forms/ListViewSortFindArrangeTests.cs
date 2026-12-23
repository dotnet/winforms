// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies that <see cref="ListView"/> sorting, text and geometric searching, icon arrangement and
///  scrolling keep the logical item order separate from the on-screen item positions.
/// </summary>
public class ListViewSortFindArrangeTests
{
    // Assigning a comparer to a live list view reorders the display immediately; reassigning the same
    // comparer instance is a no-op and does not run another sort.
    [WinFormsFact]
    public void ListViewItemSorter_SetWithHandle_ReordersItemsAndIgnoresSameInstance()
    {
        using ListView listView = CreateDetailsListView("cherry", "apple", "banana");
        listView.CreateControl();
        TextComparer comparer = new();

        listView.ListViewItemSorter = comparer;

        Assert.Same(comparer, listView.ListViewItemSorter);
        AssertItemOrder(listView, "apple", "banana", "cherry");
        Assert.Equal(new[] { 0, 1, 2 }, listView.Items.Cast<ListViewItem>().Select(item => item.Index));
        int compareCount = comparer.CompareCount;
        Assert.True(compareCount > 0);

        listView.ListViewItemSorter = comparer;

        Assert.Equal(compareCount, comparer.CompareCount);
    }

    // Without a native handle there is nothing to sort; the comparer is applied when the handle is created.
    [WinFormsFact]
    public void ListViewItemSorter_SetWithoutHandle_SortsWhenHandleIsCreated()
    {
        using ListView listView = CreateDetailsListView("cherry", "apple", "banana");
        TextComparer comparer = new();

        listView.ListViewItemSorter = comparer;

        Assert.False(listView.IsHandleCreated);
        Assert.Equal(0, comparer.CompareCount);
        AssertItemOrder(listView, "cherry", "apple", "banana");

        listView.CreateControl();

        Assert.True(comparer.CompareCount > 0);
        AssertItemOrder(listView, "apple", "banana", "cherry");
    }

    // Changing the comparer's ordering does not reorder items until Sort is called explicitly.
    [WinFormsFact]
    public void Sort_AfterComparerChanges_ReordersItemsOnlyWhenInvoked()
    {
        using ListView listView = CreateDetailsListView("cherry", "apple", "banana");
        listView.CreateControl();
        TextComparer comparer = new();
        listView.ListViewItemSorter = comparer;

        comparer.Descending = true;

        AssertItemOrder(listView, "apple", "banana", "cherry");

        listView.Sort();

        AssertItemOrder(listView, "cherry", "banana", "apple");
    }

    // Items added to a live list view with a comparer are placed at their sorted position.
    [WinFormsFact]
    public void Items_AddWithSorter_InsertsAtSortedPosition()
    {
        using ListView listView = CreateDetailsListView("cherry", "apple");
        listView.CreateControl();
        listView.ListViewItemSorter = new TextComparer();

        ListViewItem banana = listView.Items.Add("banana");

        AssertItemOrder(listView, "apple", "banana", "cherry");
        Assert.Equal(1, banana.Index);
    }

    // Sort and comparer assignment have different contracts in virtual mode: Sort is rejected, while
    // assigning a comparer is stored without attempting to sort.
    [WinFormsFact]
    public void Sort_VirtualMode_ThrowsButSorterIsStored()
    {
        using ListView listView = new() { VirtualMode = true, VirtualListSize = 2 };
        listView.RetrieveVirtualItem += (sender, e) => e.Item = new ListViewItem($"v{e.ItemIndex}");
        TextComparer comparer = new();

        listView.ListViewItemSorter = comparer;

        Assert.Same(comparer, listView.ListViewItemSorter);
        Assert.Equal(0, comparer.CompareCount);
        Assert.Throws<InvalidOperationException>(listView.Sort);
    }

    // In report view, Sorting uses the native text sort; turning sorting off keeps the current order and
    // later items are appended rather than sorted.
    [WinFormsFact]
    public void Sorting_DetailsView_SortsNativelyAndNoneKeepsCurrentOrder()
    {
        using ListView listView = CreateDetailsListView("banana", "cherry", "apple");
        listView.CreateControl();

        listView.Sorting = SortOrder.Ascending;

        Assert.Null(listView.ListViewItemSorter);
        AssertItemOrder(listView, "apple", "banana", "cherry");

        listView.Items.Add("blueberry");

        AssertItemOrder(listView, "apple", "banana", "blueberry", "cherry");

        listView.Sorting = SortOrder.Descending;

        AssertItemOrder(listView, "cherry", "blueberry", "banana", "apple");

        listView.Sorting = SortOrder.None;
        listView.Items.Add("zucchini");

        AssertItemOrder(listView, "cherry", "blueberry", "banana", "apple", "zucchini");
    }

    // In report view, turning sorting off discards a custom comparer; in icon views a custom comparer is
    // preserved and an icon comparer is created only when none was supplied.
    [WinFormsFact]
    public void Sorting_Set_ManagesComparerByView()
    {
        using ListView details = new() { View = View.Details };
        TextComparer detailsComparer = new();
        details.ListViewItemSorter = detailsComparer;
        details.Sorting = SortOrder.Ascending;
        Assert.Same(detailsComparer, details.ListViewItemSorter);
        details.Sorting = SortOrder.None;
        Assert.Null(details.ListViewItemSorter);

        using ListView largeIcon = new() { View = View.LargeIcon };
        largeIcon.Sorting = SortOrder.Descending;
        Assert.IsType<ListView.IconComparer>(largeIcon.ListViewItemSorter);

        using ListView smallIcon = new() { View = View.SmallIcon };
        TextComparer iconComparer = new();
        smallIcon.ListViewItemSorter = iconComparer;
        smallIcon.Sorting = SortOrder.Ascending;
        Assert.Same(iconComparer, smallIcon.ListViewItemSorter);
    }

    // Sorting only accepts the defined SortOrder values.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(3)]
    public void Sorting_SetInvalidValue_ThrowsInvalidEnumArgumentException(int value)
    {
        using ListView listView = new();

        Assert.Throws<InvalidEnumArgumentException>("value", () => listView.Sorting = (SortOrder)value);
        Assert.Equal(SortOrder.None, listView.Sorting);
    }

    // The single-argument overload treats an empty list as "not found", while the overloads taking a start
    // index validate it against the (empty) item range.
    [WinFormsFact]
    public void FindItemWithText_EmptyList_ReturnsNullOrThrowsForStartIndex()
    {
        using ListView listView = new();

        Assert.Null(listView.FindItemWithText("a"));
        Assert.Throws<ArgumentOutOfRangeException>(() => listView.FindItemWithText("a", includeSubItemsInSearch: true, startIndex: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => listView.FindItemWithText("a", includeSubItemsInSearch: true, startIndex: 0, isPrefixSearch: false));
    }

    // The start index must address an existing item.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(3)]
    public void FindItemWithText_InvalidStartIndex_ThrowsArgumentOutOfRangeException(int startIndex)
    {
        using ListView listView = CreateDetailsListView("apple", "banana", "cherry");

        Assert.Throws<ArgumentOutOfRangeException>("startIndex", () => listView.FindItemWithText("apple", includeSubItemsInSearch: false, startIndex));
    }

    // Item text searches are case-insensitive, prefix by default, and exact when prefix search is disabled.
    // Searching creates the native handle on demand.
    [WinFormsTheory]
    [InlineData("ban", true, "banana")]
    [InlineData("BAN", true, "banana")]
    [InlineData("BANANA", true, "banana")]
    [InlineData("ban", false, null)]
    [InlineData("BANANA", false, "banana")]
    [InlineData("kiwi", true, null)]
    public void FindItemWithText_ItemText_MatchesCaseInsensitively(string text, bool isPrefixSearch, string? expected)
    {
        using ListView listView = CreateDetailsListView("apple", "banana", "cherry");

        ListViewItem? result = listView.FindItemWithText(text, includeSubItemsInSearch: false, startIndex: 0, isPrefixSearch);

        Assert.Equal(expected, result?.Text);
        Assert.True(listView.IsHandleCreated);
    }

    // The search scans forward from the start index without wrapping back to earlier items.
    [WinFormsTheory]
    [InlineData("alpha", 0, 0)]
    [InlineData("alpha", 1, 2)]
    [InlineData("alpha", 2, 2)]
    [InlineData("beta", 2, null)]
    public void FindItemWithText_StartIndex_SearchesForwardWithoutWrapping(string text, int startIndex, int? expectedIndex)
    {
        using ListView listView = CreateDetailsListView("alpha", "beta", "alpha two");

        ListViewItem? result = listView.FindItemWithText(text, includeSubItemsInSearch: false, startIndex);

        Assert.Equal(expectedIndex, result?.Index);
    }

    // Subitem text is only searched when requested, honors prefix versus exact matching case-insensitively,
    // and starts from the requested index.
    [WinFormsTheory]
    [InlineData("sub", true, 0, true, 1)]
    [InlineData("SUB ONE", true, 0, false, 1)]
    [InlineData("sub", true, 0, false, null)]
    [InlineData("sub", false, 0, true, null)]
    [InlineData("target", true, 0, true, 0)]
    [InlineData("target", true, 1, true, null)]
    public void FindItemWithText_SubItems_RespectsScope(string text, bool includeSubItems, int startIndex, bool isPrefixSearch, int? expectedIndex)
    {
        using ListView listView = new() { View = View.Details };
        listView.Columns.Add("Name");
        listView.Columns.Add("Detail");
        listView.Items.Add(new ListViewItem(["first", "target"]));
        listView.Items.Add(new ListViewItem(["second", "sub one"]));

        ListViewItem? result = listView.FindItemWithText(text, includeSubItems, startIndex, isPrefixSearch);

        Assert.Equal(expectedIndex, result?.Index);
    }

    // The single-argument overload is a prefix search that includes subitems.
    [WinFormsFact]
    public void FindItemWithText_TextOnly_IncludesSubItemsAsPrefix()
    {
        using ListView listView = new() { View = View.Details };
        listView.Columns.Add("Name");
        listView.Columns.Add("Detail");
        listView.Items.Add("plain");
        listView.Items.Add(new ListViewItem(["other", "zeta"]));

        Assert.Same(listView.Items[1], listView.FindItemWithText("ZE"));
    }

    // Item labels are searched across all items before subitems are considered, so a later item whose
    // label matches wins over an earlier item that only matches in a subitem.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void FindItemWithText_LabelMatch_TakesPrecedenceOverEarlierSubItemMatch(bool isPrefixSearch)
    {
        using ListView listView = new() { View = View.Details };
        listView.Columns.Add("Name");
        listView.Columns.Add("Detail");
        listView.Items.Add(new ListViewItem(["first", "match"]));
        listView.Items.Add(new ListViewItem(["match", "other"]));

        ListViewItem? result = listView.FindItemWithText("match", includeSubItemsInSearch: true, startIndex: 0, isPrefixSearch);

        Assert.Same(listView.Items[1], result);
    }

    // In virtual mode the search is delegated to SearchForVirtualItem with the caller's parameters, and the
    // returned index is resolved through RetrieveVirtualItem.
    [WinFormsFact]
    public void FindItemWithText_VirtualMode_RaisesSearchForVirtualItem()
    {
        using ListView listView = new() { VirtualMode = true, VirtualListSize = 3 };
        listView.RetrieveVirtualItem += (sender, e) => e.Item = new ListViewItem($"v{e.ItemIndex}");
        List<SearchForVirtualItemEventArgs> searches = [];
        int resultIndex = 2;
        listView.SearchForVirtualItem += (sender, e) =>
        {
            searches.Add(e);
            e.Index = resultIndex;
        };

        ListViewItem? result = listView.FindItemWithText("v", includeSubItemsInSearch: false, startIndex: 1, isPrefixSearch: false);

        Assert.Equal("v2", result?.Text);
        SearchForVirtualItemEventArgs args = Assert.Single(searches);
        Assert.True(args.IsTextSearch);
        Assert.False(args.IsPrefixSearch);
        Assert.False(args.IncludeSubItemsInSearch);
        Assert.Equal("v", args.Text);
        Assert.Equal(1, args.StartIndex);
        Assert.Equal(SearchDirectionHint.Down, args.Direction);

        resultIndex = -1;

        Assert.Null(listView.FindItemWithText("missing"));
        Assert.Equal(2, searches.Count);
        Assert.True(searches[1].IsPrefixSearch);
        Assert.True(searches[1].IncludeSubItemsInSearch);
        Assert.Equal(0, searches[1].StartIndex);
    }

    // In virtual mode a geometric search is delegated to SearchForVirtualItem with the point and direction.
    [WinFormsFact]
    public void FindNearestItem_VirtualMode_RaisesSearchForVirtualItem()
    {
        using ListView listView = new() { VirtualMode = true, VirtualListSize = 2, View = View.LargeIcon };
        listView.RetrieveVirtualItem += (sender, e) => e.Item = new ListViewItem($"v{e.ItemIndex}");
        SearchForVirtualItemEventArgs? args = null;
        listView.SearchForVirtualItem += (sender, e) =>
        {
            args = e;
            e.Index = 1;
        };

        ListViewItem? result = listView.FindNearestItem(SearchDirectionHint.Right, new Point(-50, -60));

        Assert.Equal("v1", result?.Text);
        Assert.NotNull(args);
        Assert.False(args.IsTextSearch);
        Assert.Equal(new Point(-50, -60), args.StartingPoint);
        Assert.Equal(SearchDirectionHint.Right, args.Direction);
    }

    // Geometric searches are only supported in the large and small icon views.
    [WinFormsTheory]
    [InlineData(View.Details)]
    [InlineData(View.List)]
    [InlineData(View.Tile)]
    public void FindNearestItem_NonIconView_ThrowsInvalidOperationException(View view)
    {
        using ListView listView = new() { View = view };
        listView.Items.Add("a");

        Assert.Throws<InvalidOperationException>(() => listView.FindNearestItem(SearchDirectionHint.Down, Point.Empty));
        Assert.Throws<InvalidOperationException>(() => listView.FindNearestItem(SearchDirectionHint.Down, 0, 0));
    }

    // Only the four arrow-key directions are accepted.
    [WinFormsTheory]
    [InlineData(SearchDirectionHint.Left - 1)]
    [InlineData(SearchDirectionHint.Down + 1)]
    public void FindNearestItem_InvalidDirection_ThrowsArgumentOutOfRangeException(SearchDirectionHint direction)
    {
        using ListView listView = new() { View = View.SmallIcon };
        listView.Items.Add("a");

        Assert.Throws<ArgumentOutOfRangeException>("searchDirection", () => listView.FindNearestItem(direction, 0, 0));
    }

    // A geometric search in an empty icon view finds nothing.
    [WinFormsFact]
    public void FindNearestItem_EmptyIconView_ReturnsNull()
    {
        using ListView listView = new() { View = View.LargeIcon };

        Assert.Null(listView.FindNearestItem(SearchDirectionHint.Right, 0, 0));
    }

    // After items are moved on screen, the nearest-item search follows their positions rather than their
    // logical indices, while the indices themselves are unchanged.
    [WinFormsFact]
    public void FindNearestItem_AfterRepositioning_UsesScreenPositionNotIndex()
    {
        using ListView listView = CreateIconListView(View.SmallIcon, autoArrange: false, "Item 0", "Item 1", "Item 2");
        listView.CreateControl();
        Application.DoEvents();
        ListViewItem item0 = listView.Items[0];
        ListViewItem item1 = listView.Items[1];
        ListViewItem item2 = listView.Items[2];

        // Reverse the visual order: item 2 on the left, item 0 on the right.
        item2.Position = new Point(4, 4);
        item1.Position = new Point(124, 4);
        item0.Position = new Point(244, 4);

        Assert.Equal(new Point(4, 4), item2.Position);
        Assert.Equal(new Point(244, 4), item0.Position);
        Assert.Equal(new[] { 0, 1, 2 }, new[] { item0.Index, item1.Index, item2.Index });
        Assert.Same(item0, item1.FindNearestItem(SearchDirectionHint.Right));
        Assert.Same(item2, item1.FindNearestItem(SearchDirectionHint.Left));
        Assert.Null(item0.FindNearestItem(SearchDirectionHint.Right));
        Assert.Null(item2.FindNearestItem(SearchDirectionHint.Left));
    }

    // Arranging small icons moves a manually displaced item back onto the arranged grid without changing
    // the logical item order.
    [WinFormsFact]
    public void ArrangeIcons_SmallIcon_MovesDisplacedItemBackOntoGrid()
    {
        using ListView listView = CreateIconListView(View.SmallIcon, autoArrange: false, "Item 0", "Item 1", "Item 2");
        listView.CreateControl();
        Application.DoEvents();
        Point[] arranged = [.. listView.Items.Cast<ListViewItem>().Select(item => item.Position)];
        Assert.Equal(3, arranged.Distinct().Count());

        Point displaced = new(300, 200);
        Assert.DoesNotContain(displaced, arranged);
        listView.Items[0].Position = displaced;
        Assert.Equal(displaced, listView.Items[0].Position);

        listView.ArrangeIcons();
        Application.DoEvents();

        Point[] rearranged = [.. listView.Items.Cast<ListViewItem>().Select(item => item.Position)];
        Assert.DoesNotContain(displaced, rearranged);
        Assert.Equal(arranged.OrderBy(p => p.Y).ThenBy(p => p.X), rearranged.OrderBy(p => p.Y).ThenBy(p => p.X));
        AssertItemOrder(listView, "Item 0", "Item 1", "Item 2");
    }

    // With AutoArrange, removing an item makes the following item fill the vacated slot; without it the
    // remaining items keep their screen positions even though their logical indices shift down.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void AutoArrange_RemoveItem_ReflowsOnlyWhenEnabled(bool autoArrange)
    {
        using ListView listView = CreateIconListView(View.LargeIcon, autoArrange, "Item 0", "Item 1", "Item 2");
        listView.CreateControl();
        Application.DoEvents();
        ListViewItem item2 = listView.Items[2];
        Point slot1 = listView.Items[1].Position;
        Point slot2 = item2.Position;
        Assert.NotEqual(slot1, slot2);

        listView.Items.RemoveAt(1);
        Application.DoEvents();

        Assert.Equal(1, item2.Index);
        Assert.Equal(autoArrange ? slot1 : slot2, item2.Position);
    }

    // Arranging is only performed in small icon view, so in large icon view manual positions are preserved.
    [WinFormsFact]
    public void ArrangeIcons_LargeIcon_LeavesPositionsUnchanged()
    {
        using ListView listView = CreateIconListView(View.LargeIcon, autoArrange: false, "Item 0", "Item 1");
        listView.CreateControl();
        Application.DoEvents();
        Point moved = new(200, 100);
        listView.Items[0].Position = moved;

        listView.ArrangeIcons();
        listView.ArrangeIcons(ListViewAlignment.SnapToGrid);
        Application.DoEvents();

        Assert.Equal(moved, listView.Items[0].Position);
    }

    // Only the defined alignment values are accepted, and only small icon view validates the value.
    [WinFormsTheory]
    [InlineData(View.SmallIcon, ListViewAlignment.Default, false)]
    [InlineData(View.SmallIcon, ListViewAlignment.Left, false)]
    [InlineData(View.SmallIcon, ListViewAlignment.Top, false)]
    [InlineData(View.SmallIcon, ListViewAlignment.SnapToGrid, false)]
    [InlineData(View.SmallIcon, (ListViewAlignment)3, true)]
    [InlineData(View.SmallIcon, (ListViewAlignment)(-1), true)]
    [InlineData(View.LargeIcon, (ListViewAlignment)3, false)]
    [InlineData(View.Details, (ListViewAlignment)(-1), false)]
    public void ArrangeIcons_Alignment_ValidatesOnlyInSmallIconView(View view, ListViewAlignment value, bool throws)
    {
        using ListView listView = new() { View = view };

        if (throws)
        {
            Assert.Throws<ArgumentException>("value", () => listView.ArrangeIcons(value));
        }
        else
        {
            listView.ArrangeIcons(value);
        }

        Assert.False(listView.IsHandleCreated);
    }

    // Arranging small icons re-applies the comparer when Sorting is enabled, but not when only a comparer
    // is set.
    [WinFormsTheory]
    [InlineData(SortOrder.Ascending, true)]
    [InlineData(SortOrder.None, false)]
    public void ArrangeIcons_SmallIcon_ResortsOnlyWhenSortingEnabled(SortOrder sorting, bool expectResort)
    {
        using ListView listView = CreateIconListView(View.SmallIcon, autoArrange: true, "b", "c", "a");
        TextComparer comparer = new();
        listView.ListViewItemSorter = comparer;
        listView.Sorting = sorting;
        listView.CreateControl();
        AssertItemOrder(listView, "a", "b", "c");

        comparer.Descending = true;
        listView.ArrangeIcons();

        if (expectResort)
        {
            AssertItemOrder(listView, "c", "b", "a");
        }
        else
        {
            AssertItemOrder(listView, "a", "b", "c");
        }
    }

    // The index must address an existing item, whether or not the handle exists.
    [WinFormsTheory]
    [InlineData(false, -1)]
    [InlineData(false, 3)]
    [InlineData(true, -1)]
    [InlineData(true, 3)]
    public void EnsureVisible_InvalidIndex_ThrowsArgumentOutOfRangeException(bool createHandle, int index)
    {
        using ListView listView = CreateDetailsListView("a", "b", "c");
        if (createHandle)
        {
            listView.CreateControl();
        }

        Assert.Throws<ArgumentOutOfRangeException>("index", () => listView.EnsureVisible(index));
    }

    // Without a handle EnsureVisible is a no-op that does not create one.
    [WinFormsFact]
    public void EnsureVisible_WithoutHandle_DoesNotCreateHandle()
    {
        using ListView listView = CreateDetailsListView("a", "b", "c");

        listView.EnsureVisible(2);

        Assert.False(listView.IsHandleCreated);
    }

    // EnsureVisible scrolls report view so the requested display index is fully visible, and scrolls back
    // to the top for the first item.
    [WinFormsFact]
    public void EnsureVisible_DetailsView_ScrollsItemIntoView()
    {
        using ListView listView = CreateScrollingDetailsListView();
        listView.CreateControl();
        Assert.Same(listView.Items[0], listView.TopItem);

        listView.EnsureVisible(40);

        Assert.True(listView.TopItem!.Index > 0);
        AssertFullyVisible(listView, listView.Items[40]);

        listView.EnsureVisible(0);

        Assert.Same(listView.Items[0], listView.TopItem);
    }

    // After sorting reverses the display order, scrolling to an item uses its new display index, so the
    // item that was originally first is brought into view at the bottom of the list.
    [WinFormsFact]
    public void EnsureVisible_AfterSort_UsesDisplayIndex()
    {
        using ListView listView = CreateScrollingDetailsListView();
        listView.CreateControl();
        ListViewItem originalFirst = listView.Items[0];
        listView.ListViewItemSorter = new TextComparer { Descending = true };
        listView.EnsureVisible(0);

        Assert.Equal(49, originalFirst.Index);
        Assert.Same(originalFirst, listView.Items[49]);

        originalFirst.EnsureVisible();

        Assert.True(listView.TopItem!.Index > 0);
        AssertFullyVisible(listView, originalFirst);
    }

    // With visual styles, an insertion-mark hit test over an arranged item reports that item's index.
    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void InsertionMark_NearestIndex_OverItem_ReturnsItemIndex(int index)
    {
        Assert.True(Application.ComCtlSupportsVisualStyles);
        using ListView listView = CreateIconListView(View.LargeIcon, autoArrange: true, "Item 0", "Item 1", "Item 2");
        listView.CreateControl();
        Rectangle bounds = listView.Items[index].Bounds;
        Point center = new(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);

        Assert.Equal(index, listView.InsertionMark.NearestIndex(center));
    }

    private static ListView CreateDetailsListView(params string[] texts)
    {
        ListView listView = new() { View = View.Details, Size = new Size(200, 200) };
        listView.Columns.Add("Name", 150);
        foreach (string text in texts)
        {
            listView.Items.Add(text);
        }

        return listView;
    }

    private static ListView CreateScrollingDetailsListView()
    {
        ListView listView = new() { View = View.Details, Size = new Size(200, 100) };
        listView.Columns.Add("Name", 150);
        for (int i = 0; i < 50; i++)
        {
            listView.Items.Add($"Item {i:D2}");
        }

        return listView;
    }

    private static ListView CreateIconListView(View view, bool autoArrange, params string[] texts)
    {
        ListView listView = new() { View = view, AutoArrange = autoArrange, Size = new Size(400, 300) };
        foreach (string text in texts)
        {
            listView.Items.Add(text);
        }

        return listView;
    }

    private static void AssertItemOrder(ListView listView, params string[] expected) =>
        Assert.Equal(expected, listView.Items.Cast<ListViewItem>().Select(item => item.Text));

    private static void AssertFullyVisible(ListView listView, ListViewItem item)
    {
        Rectangle bounds = item.Bounds;
        Assert.True(bounds.Top >= 0, $"Item top {bounds.Top} is above the client area.");
        Assert.True(bounds.Bottom <= listView.ClientSize.Height, $"Item bottom {bounds.Bottom} is below the client height {listView.ClientSize.Height}.");
    }

    private sealed class TextComparer : IComparer
    {
        public bool Descending { get; set; }

        public int CompareCount { get; private set; }

        public int Compare(object? x, object? y)
        {
            CompareCount++;
            int result = string.CompareOrdinal(((ListViewItem)x!).Text, ((ListViewItem)y!).Text);
            return Descending ? -result : result;
        }
    }
}
