// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Point = System.Drawing.Point;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests how a virtual <see cref="ListView"/> requests, caches and searches items supplied by its owner.
/// </summary>
public class ListViewVirtualModeTests
{
    // Negative sizes are rejected and the previous size, and therefore the virtual item count, is preserved.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void ListView_VirtualListSize_SetNegative_ThrowsArgumentException(int value)
    {
        using VirtualItemListView listView = new(size: 3);

        ArgumentException exception = Assert.Throws<ArgumentException>(() => listView.VirtualListSize = value);

        Assert.Equal(string.Format(SR.ListViewVirtualListSizeInvalidArgument, "value", value), exception.Message);
        Assert.Equal(3, listView.VirtualListSize);
        Assert.Equal(3, listView.Items.Count);
        Assert.False(listView.IsHandleCreated);
    }

    // The virtual size is remembered outside virtual mode but only becomes the item count while virtual mode is on.
    [WinFormsFact]
    public void ListView_VirtualListSize_Set_DrivesItemCountOnlyInVirtualMode()
    {
        using ListView listView = new() { VirtualListSize = 4 };
        Assert.Equal(4, listView.VirtualListSize);
        listView.Items.Count.Should().Be(0);

        listView.VirtualMode = true;
        Assert.Equal(4, listView.Items.Count);

        // Enumeration is not allowed in virtual mode, so compare the count with the virtual size instead.
        listView.VirtualListSize = 0;
        Assert.Equal(0, listView.VirtualListSize);
        Assert.Equal(listView.VirtualListSize, listView.Items.Count);

        listView.VirtualListSize = 2;
        Assert.Equal(2, listView.Items.Count);

        listView.VirtualMode = false;
        Assert.Equal(2, listView.VirtualListSize);
        listView.Items.Count.Should().Be(0);
        Assert.False(listView.IsHandleCreated);
    }

    // Once the native control exists, every size change is pushed to it as the native item count.
    [WinFormsTheory]
    [InlineData(View.LargeIcon)]
    [InlineData(View.Details)]
    public void ListView_VirtualListSize_SetWithHandle_UpdatesNativeItemCount(View view)
    {
        using VirtualItemListView listView = new(size: 3) { View = view };
        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        Assert.Equal(3, GetNativeItemCount(listView));

        listView.VirtualListSize = 10;
        Assert.Equal(10, GetNativeItemCount(listView));

        listView.VirtualListSize = 1;
        Assert.Equal(1, GetNativeItemCount(listView));

        listView.VirtualListSize = 0;
        Assert.Equal(0, GetNativeItemCount(listView));
    }

    // Virtual mode cannot be enabled while ordinary items exist, but can be once they are cleared.
    [WinFormsFact]
    public void ListView_VirtualMode_SetTrueWithItems_ThrowsInvalidOperationException()
    {
        using ListView listView = new();
        listView.Items.Add("Ordinary");

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => listView.VirtualMode = true);

        Assert.Equal(SR.ListViewVirtualListViewRequiresNoItems, exception.Message);
        Assert.False(listView.VirtualMode);
        Assert.Single(listView.Items);

        listView.Items.Clear();
        listView.VirtualMode = true;
        Assert.True(listView.VirtualMode);
    }

    // Tile view and virtual mode are mutually exclusive in either order, and the rejected change is not applied.
    [WinFormsFact]
    public void ListView_VirtualMode_TileViewCombination_ThrowsNotSupportedException()
    {
        using ListView tileListView = new() { View = View.Tile };
        NotSupportedException enableException = Assert.Throws<NotSupportedException>(() => tileListView.VirtualMode = true);
        Assert.Equal(SR.ListViewCantSetVirtualModeWhenInTileView, enableException.Message);
        Assert.False(tileListView.VirtualMode);

        using ListView virtualListView = new() { VirtualMode = true };
        NotSupportedException viewException = Assert.Throws<NotSupportedException>(() => virtualListView.View = View.Tile);
        Assert.Equal(SR.ListViewCantSetViewToTileViewInVirtualMode, viewException.Message);
        Assert.Equal(View.LargeIcon, virtualListView.View);
    }

    // Reading Items[i] asks the owner for exactly that index and binds the supplied item to the list and index.
    [WinFormsFact]
    public void ListView_VirtualMode_ItemsIndexer_RetrievesSuppliedItemByIndex()
    {
        using VirtualItemListView listView = new(size: 3);

        for (int i = 0; i < 3; i++)
        {
            ListViewItem item = listView.Items[i];

            Assert.Same(listView.ItemFor(i), item);
            Assert.Same(listView, item.ListView);
            Assert.Equal(i, item.Index);
        }

        Assert.Equal(new int[] { 0, 1, 2 }, listView.RequestedIndices);
        Assert.False(listView.IsHandleCreated);
    }

    // Indexes outside the virtual size are rejected before the owner is asked for an item.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(3)]
    public void ListView_VirtualMode_ItemsIndexer_OutOfRange_ThrowsWithoutRetrieving(int index)
    {
        using VirtualItemListView listView = new(size: 3);

        Assert.Throws<ArgumentOutOfRangeException>("index", () => listView.Items[index]);
        Assert.Empty(listView.RequestedIndices);
    }

    // Without a RetrieveVirtualItem handler there is no item to return, so both the indexer and TopItem fail.
    [WinFormsFact]
    public void ListView_VirtualMode_NoRetrieveVirtualItemHandler_ThrowsInvalidOperationException()
    {
        using ListView listView = new()
        {
            View = View.Details,
            VirtualMode = true,
            VirtualListSize = 1
        };

        InvalidOperationException indexerException = Assert.Throws<InvalidOperationException>(() => listView.Items[0]);
        Assert.Equal(SR.ListViewVirtualItemRequired, indexerException.Message);

        InvalidOperationException topItemException = Assert.Throws<InvalidOperationException>(() => listView.TopItem);
        Assert.Equal(SR.ListViewVirtualItemRequired, topItemException.Message);
    }

    // Before a handle exists, TopItem in details view is the supplied first item, or null for an empty virtual list.
    [WinFormsFact]
    public void ListView_VirtualMode_TopItem_DetailsWithoutHandle_ReturnsRetrievedFirstItem()
    {
        using VirtualItemListView listView = new(size: 3) { View = View.Details };

        Assert.Same(listView.ItemFor(0), listView.TopItem);
        Assert.Equal(0, Assert.Single(listView.RequestedIndices));

        listView.VirtualListSize = 0;
        listView.RequestedIndices.Clear();
        Assert.Null(listView.TopItem);
        Assert.Empty(listView.RequestedIndices);
        Assert.False(listView.IsHandleCreated);
    }

    // Without a native handle there is no focused item, even when the owner can supply virtual items.
    [WinFormsFact]
    public void ListView_VirtualMode_FocusedItem_WithoutHandle_DoesNotRetrieveItem()
    {
        using VirtualItemListView listView = new(size: 3) { View = View.Details };

        Assert.Null(listView.FocusedItem);
        Assert.Empty(listView.RequestedIndices);
        Assert.False(listView.IsHandleCreated);
    }

    // A native cache hint is forwarded unchanged as the CacheVirtualItems range without retrieving any item.
    [WinFormsTheory]
    [InlineData(0, 0)]
    [InlineData(10, 24)]
    [InlineData(0, 99)]
    public unsafe void ListView_VirtualMode_CacheHintNotification_RaisesCacheVirtualItemsWithRange(int from, int to)
    {
        using VirtualItemListView listView = new(size: 100);
        List<(int Start, int End)> ranges = [];
        listView.CacheVirtualItems += (sender, e) =>
        {
            Assert.Same(listView, sender);
            ranges.Add((e.StartIndex, e.EndIndex));
        };

        NMLVCACHEHINT hint = new()
        {
            hdr = new NMHDR { code = PInvoke.LVN_ODCACHEHINT },
            iFrom = from,
            iTo = to
        };

        listView.SendReflectNotify((nint)(&hint));

        Assert.Equal((from, to), Assert.Single(ranges));
        Assert.Empty(listView.RequestedIndices);
        Assert.False(listView.IsHandleCreated);
    }

    // Native display requests read item or subitem text from the item supplied for the requested index.
    [WinFormsTheory]
    [InlineData(0, "Item 2")]
    [InlineData(1, "Sub 2")]
    public unsafe void ListView_VirtualMode_GetDispInfoNotification_SuppliesRequestedText(int subItem, string expected)
    {
        using VirtualItemListView listView = new(size: 3);
        char* buffer = stackalloc char[TextBufferLength];
        Span<char> text = new(buffer, TextBufferLength);
        text.Fill('x');
        NMLVDISPINFOW info = CreateTextDispInfo(itemIndex: 2, subItem, buffer);

        listView.SendReflectNotify((nint)(&info));

        Assert.Equal(expected, text[..expected.Length].ToString());
        Assert.Equal('\0', text[expected.Length]);
        Assert.Equal(2, Assert.Single(listView.RequestedIndices));
        Assert.Equal(2, listView.ItemFor(2).Index);
        Assert.False(listView.IsHandleCreated);
    }

    // A native display request fails when the owner supplies no item for the requested index.
    [WinFormsFact]
    public unsafe void ListView_VirtualMode_GetDispInfoNotification_MissingItem_ThrowsInvalidOperationException()
    {
        using VirtualItemListView listView = new(size: 3) { SupplyItems = false };
        char* buffer = stackalloc char[TextBufferLength];
        NMLVDISPINFOW info = CreateTextDispInfo(itemIndex: 1, subItem: 0, buffer);
        nint lParam = (nint)(&info);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => listView.SendReflectNotify(lParam));

        Assert.Equal(SR.ListViewVirtualItemRequired, exception.Message);
        Assert.Equal(1, Assert.Single(listView.RequestedIndices));
    }

    // A native display request for a subitem the supplied item does not have fails instead of returning text.
    [WinFormsFact]
    public unsafe void ListView_VirtualMode_GetDispInfoNotification_MissingSubItem_ThrowsInvalidOperationException()
    {
        using VirtualItemListView listView = new(size: 3);
        char* buffer = stackalloc char[TextBufferLength];
        NMLVDISPINFOW info = CreateTextDispInfo(itemIndex: 0, subItem: 2, buffer);
        nint lParam = (nint)(&info);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => listView.SendReflectNotify(lParam));

        Assert.Equal(SR.ListViewVirtualModeCantAccessSubItem, exception.Message);
    }

    // A native text find request is translated into SearchForVirtualItem and the owner's index is returned.
    [WinFormsTheory]
    [InlineData((int)LVFINDINFOW_FLAGS.LVFI_STRING, false)]
    [InlineData((int)LVFINDINFOW_FLAGS.LVFI_PARTIAL, true)]
    [InlineData((int)(LVFINDINFOW_FLAGS.LVFI_STRING | LVFINDINFOW_FLAGS.LVFI_PARTIAL), true)]
    public unsafe void ListView_VirtualMode_FindItemNotification_TextSearch_ReturnsOwnerIndex(int flags, bool expectedPrefix)
    {
        using VirtualItemListView listView = new(size: 10);
        List<SearchForVirtualItemEventArgs> searches = [];
        listView.SearchForVirtualItem += (sender, e) =>
        {
            searches.Add(e);
            e.Index = 7;
        };

        nint result;
        fixed (char* text = "Item 7")
        {
            NMLVFINDITEMW find = new()
            {
                hdr = new NMHDR { code = PInvoke.LVN_ODFINDITEMW },
                iStart = 1,
                lvfi = new LVFINDINFOW { flags = (LVFINDINFOW_FLAGS)flags, psz = text }
            };

            result = listView.SendReflectNotify((nint)(&find));
        }

        Assert.Equal(7, (int)result);
        SearchForVirtualItemEventArgs search = Assert.Single(searches);
        Assert.True(search.IsTextSearch);
        Assert.Equal(expectedPrefix, search.IsPrefixSearch);
        Assert.False(search.IncludeSubItemsInSearch);
        Assert.Equal("Item 7", search.Text);
        Assert.Equal(1, search.StartIndex);
        Assert.Equal(Point.Empty, search.StartingPoint);
        Assert.Equal(SearchDirectionHint.Down, search.Direction);
        Assert.Empty(listView.RequestedIndices);
    }

    // A native nearest-point find request passes its point and direction, and reports not found when unhandled.
    [WinFormsFact]
    public unsafe void ListView_VirtualMode_FindItemNotification_NearestPointNotFound_ReturnsMinusOne()
    {
        using VirtualItemListView listView = new(size: 10);
        List<SearchForVirtualItemEventArgs> searches = [];
        listView.SearchForVirtualItem += (sender, e) => searches.Add(e);

        NMLVFINDITEMW find = new()
        {
            hdr = new NMHDR { code = PInvoke.LVN_ODFINDITEMW },
            iStart = 0,
            lvfi = new LVFINDINFOW
            {
                flags = LVFINDINFOW_FLAGS.LVFI_NEARESTXY,
                pt = new Point(15, 25),
                vkDirection = (uint)SearchDirectionHint.Left
            }
        };

        nint result = listView.SendReflectNotify((nint)(&find));

        Assert.Equal(-1, (int)result);
        SearchForVirtualItemEventArgs search = Assert.Single(searches);
        Assert.False(search.IsTextSearch);
        Assert.Equal(string.Empty, search.Text);
        Assert.Equal(new Point(15, 25), search.StartingPoint);
        Assert.Equal(SearchDirectionHint.Left, search.Direction);
    }

    // Item-data find requests are not supported for virtual items and are answered as not found without searching.
    [WinFormsFact]
    public unsafe void ListView_VirtualMode_FindItemNotification_ParamSearch_ReturnsMinusOneWithoutSearching()
    {
        using VirtualItemListView listView = new(size: 10);
        int searchCount = 0;
        listView.SearchForVirtualItem += (sender, e) =>
        {
            searchCount++;
            e.Index = 3;
        };

        NMLVFINDITEMW find = new()
        {
            hdr = new NMHDR { code = PInvoke.LVN_ODFINDITEMW },
            lvfi = new LVFINDINFOW { flags = LVFINDINFOW_FLAGS.LVFI_PARAM }
        };

        nint result = listView.SendReflectNotify((nint)(&find));

        Assert.Equal(-1, (int)result);
        Assert.Equal(0, searchCount);
    }

    // Outside virtual mode, owner-data notifications do not raise the virtual retrieval or search events.
    [WinFormsFact]
    public unsafe void ListView_VirtualModeDisabled_OwnerDataNotifications_DoNotRaiseVirtualEvents()
    {
        using VirtualItemListView listView = new(size: 3);
        listView.VirtualMode = false;
        int searchCount = 0;
        listView.SearchForVirtualItem += (sender, e) => searchCount++;

        char* buffer = stackalloc char[TextBufferLength];
        Span<char> text = new(buffer, TextBufferLength);
        text.Fill('x');
        NMLVDISPINFOW info = CreateTextDispInfo(itemIndex: 0, subItem: 0, buffer);
        listView.SendReflectNotify((nint)(&info));

        NMLVFINDITEMW find = new()
        {
            hdr = new NMHDR { code = PInvoke.LVN_ODFINDITEMW },
            lvfi = new LVFINDINFOW { flags = LVFINDINFOW_FLAGS.LVFI_PARTIAL }
        };

        nint result = listView.SendReflectNotify((nint)(&find));

        Assert.Equal(0, (int)result);
        Assert.Equal(0, searchCount);
        Assert.Empty(listView.RequestedIndices);
        Assert.True(text.IndexOfAnyExcept('x') < 0);
    }

    // FindItemWithText delegates to SearchForVirtualItem and returns the owner's item for the found index.
    [WinFormsFact]
    public void ListView_VirtualMode_FindItemWithText_ReturnsItemForSearchedIndex()
    {
        using VirtualItemListView listView = new(size: 5);
        List<SearchForVirtualItemEventArgs> searches = [];
        listView.SearchForVirtualItem += (sender, e) =>
        {
            Assert.Same(listView, sender);
            searches.Add(e);
            e.Index = 3;
        };

        Assert.Same(listView.ItemFor(3), listView.FindItemWithText("Item", includeSubItemsInSearch: false, startIndex: 2, isPrefixSearch: false));
        Assert.Contains(3, listView.RequestedIndices);

        SearchForVirtualItemEventArgs exactSearch = Assert.Single(searches);
        Assert.True(exactSearch.IsTextSearch);
        Assert.False(exactSearch.IsPrefixSearch);
        Assert.False(exactSearch.IncludeSubItemsInSearch);
        Assert.Equal("Item", exactSearch.Text);
        Assert.Equal(2, exactSearch.StartIndex);
        Assert.Equal(SearchDirectionHint.Down, exactSearch.Direction);

        Assert.Same(listView.ItemFor(3), listView.FindItemWithText("It"));
        Assert.Equal(2, searches.Count);
        SearchForVirtualItemEventArgs defaultSearch = searches[1];
        Assert.True(defaultSearch.IsTextSearch);
        Assert.True(defaultSearch.IsPrefixSearch);
        Assert.True(defaultSearch.IncludeSubItemsInSearch);
        Assert.Equal("It", defaultSearch.Text);
        Assert.Equal(0, defaultSearch.StartIndex);
    }

    // When the owner reports no match, FindItemWithText returns null.
    [WinFormsFact]
    public void ListView_VirtualMode_FindItemWithText_NotFound_ReturnsNull()
    {
        using VirtualItemListView listView = new(size: 5);
        int searchCount = 0;
        listView.SearchForVirtualItem += (sender, e) => searchCount++;

        Assert.Null(listView.FindItemWithText("Missing"));
        Assert.Equal(1, searchCount);
    }

    // An empty virtual list short-circuits the search, and start indexes outside the virtual size are rejected.
    [WinFormsFact]
    public void ListView_VirtualMode_FindItemWithText_EmptyListOrInvalidStart_DoesNotSearch()
    {
        using VirtualItemListView listView = new(size: 0);
        int searchCount = 0;
        listView.SearchForVirtualItem += (sender, e) => searchCount++;

        Assert.Null(listView.FindItemWithText("Item"));
        Assert.Throws<ArgumentOutOfRangeException>("startIndex", () => listView.FindItemWithText("Item", includeSubItemsInSearch: false, startIndex: 0));
        Assert.False(listView.IsHandleCreated);

        listView.VirtualListSize = 3;
        Assert.Throws<ArgumentOutOfRangeException>("startIndex", () => listView.FindItemWithText("Item", includeSubItemsInSearch: false, startIndex: 3));
        Assert.Throws<ArgumentOutOfRangeException>("startIndex", () => listView.FindItemWithText("Item", includeSubItemsInSearch: false, startIndex: -1));
        Assert.Equal(0, searchCount);
    }

    // FindNearestItem in an icon view delegates a point search to SearchForVirtualItem and returns the owner's item.
    [WinFormsTheory]
    [InlineData(SearchDirectionHint.Left)]
    [InlineData(SearchDirectionHint.Up)]
    [InlineData(SearchDirectionHint.Right)]
    [InlineData(SearchDirectionHint.Down)]
    public void ListView_VirtualMode_FindNearestItem_ReturnsItemForSearchedIndex(SearchDirectionHint direction)
    {
        using VirtualItemListView listView = new(size: 3) { View = View.LargeIcon };
        List<SearchForVirtualItemEventArgs> searches = [];
        listView.SearchForVirtualItem += (sender, e) =>
        {
            searches.Add(e);
            e.Index = 1;
        };

        // A point far outside the items keeps the requested point unadjusted by hit-testing.
        Point farPoint = new(10000, 10000);

        Assert.Same(listView.ItemFor(1), listView.FindNearestItem(direction, farPoint));

        SearchForVirtualItemEventArgs search = Assert.Single(searches);
        Assert.False(search.IsTextSearch);
        Assert.False(search.IsPrefixSearch);
        Assert.False(search.IncludeSubItemsInSearch);
        Assert.Equal(string.Empty, search.Text);
        Assert.Equal(farPoint, search.StartingPoint);
        Assert.Equal(direction, search.Direction);
        Assert.Equal(0, search.StartIndex);
    }

    // FindNearestItem rejects non-icon views and unknown directions before searching virtual items or creating a handle.
    [WinFormsFact]
    public void ListView_VirtualMode_FindNearestItem_InvalidRequest_ThrowsWithoutSearching()
    {
        using VirtualItemListView listView = new(size: 3) { View = View.Details };
        int searchCount = 0;
        listView.SearchForVirtualItem += (sender, e) => searchCount++;

        InvalidOperationException viewException = Assert.Throws<InvalidOperationException>(
            () => listView.FindNearestItem(SearchDirectionHint.Down, 0, 0));
        Assert.Equal(SR.ListViewFindNearestItemWorksOnlyInIconView, viewException.Message);

        listView.View = View.LargeIcon;
        Assert.Throws<ArgumentOutOfRangeException>(
            "searchDirection",
            () => listView.FindNearestItem((SearchDirectionHint)0, 0, 0));

        Assert.Equal(0, searchCount);
        Assert.Empty(listView.RequestedIndices);
        Assert.False(listView.IsHandleCreated);
    }

    // Ordinary item collection mutations are rejected in virtual mode and leave the virtual list unchanged.
    [WinFormsTheory]
    [InlineData("Add")]
    [InlineData("AddText")]
    [InlineData("AddRange")]
    [InlineData("AddRangeCollection")]
    [InlineData("Insert")]
    [InlineData("SetIndexer")]
    [InlineData("Remove")]
    [InlineData("RemoveAt")]
    public void ListView_VirtualMode_ItemsMutation_ThrowsInvalidOperationException(string operation)
    {
        using VirtualItemListView listView = new(size: 3);
        using ListView source = new();
        source.Items.Add("Source");
        ListView.ListViewItemCollection items = listView.Items;

        Action action = operation switch
        {
            "Add" => () => items.Add(new ListViewItem("New")),
            "AddText" => () => items.Add("New"),
            "AddRange" => () => items.AddRange(new ListViewItem[] { new("New") }),
            "AddRangeCollection" => () => items.AddRange(source.Items),
            "Insert" => () => items.Insert(3, new ListViewItem("New")),
            "SetIndexer" => () => items[0] = new ListViewItem("New"),
            "Remove" => () => items.Remove(new ListViewItem("New")),
            "RemoveAt" => () => items.RemoveAt(0),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        string expectedMessage = operation switch
        {
            "SetIndexer" => SR.ListViewCantModifyTheItemCollInAVirtualListView,
            "Remove" or "RemoveAt" => SR.ListViewCantRemoveItemsFromAVirtualListView,
            _ => SR.ListViewCantAddItemsToAVirtualListView
        };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(action);

        Assert.Equal(expectedMessage, exception.Message);
        Assert.Equal(3, listView.VirtualListSize);
        Assert.Equal(3, items.Count);
        Assert.Empty(listView.RequestedIndices);
    }

    // Insert validates the position against the virtual size before rejecting the insertion itself.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(4)]
    public void ListView_VirtualMode_ItemsInsert_OutOfRange_ThrowsArgumentOutOfRangeException(int index)
    {
        using VirtualItemListView listView = new(size: 3);

        Assert.Throws<ArgumentOutOfRangeException>("index", () => listView.Items.Insert(index, new ListViewItem("New")));
        Assert.Equal(3, listView.Items.Count);
    }

    // Collection-wide reads do not consult virtual retrieval: clearing is a no-op, lookups miss supplied items and enumeration is rejected.
    [WinFormsFact]
    public void ListView_VirtualMode_ItemsCollectionReads_DoNotUseVirtualRetrieval()
    {
        using VirtualItemListView listView = new(size: 3);
        ListViewItem supplied = listView.Items[0];
        listView.RequestedIndices.Clear();

        listView.Items.Clear();
        Assert.Equal(3, listView.VirtualListSize);
        Assert.Equal(3, listView.Items.Count);

        Assert.False(listView.Items.Contains(supplied));

        ListViewItem sentinel = new("Sentinel");
        ListViewItem?[] copy = [sentinel, sentinel, sentinel];
        listView.Items.CopyTo(copy, 0);
        Assert.All(copy, item => Assert.Same(sentinel, item));

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => listView.Items.GetEnumerator());
        Assert.Equal(SR.ListViewCantGetEnumeratorInVirtualMode, exception.Message);

        Assert.Empty(listView.RequestedIndices);
        Assert.False(listView.IsHandleCreated);
    }

    // The selected item collection cannot be used in virtual mode, while selected indices remain available.
    [WinFormsTheory]
    [InlineData("Count")]
    [InlineData("Indexer")]
    [InlineData("KeyIndexer")]
    [InlineData("Contains")]
    [InlineData("ContainsKey")]
    [InlineData("IndexOf")]
    [InlineData("IndexOfKey")]
    [InlineData("CopyTo")]
    [InlineData("GetEnumerator")]
    [InlineData("Clear")]
    public void ListView_VirtualMode_SelectedItemsAccess_ThrowsInvalidOperationException(string operation)
    {
        using VirtualItemListView listView = new(size: 3);
        ListView.SelectedListViewItemCollection selectedItems = listView.SelectedItems;
        ListViewItem item = new("Item");

        Action action = operation switch
        {
            "Count" => () => _ = selectedItems.Count,
            "Indexer" => () => _ = selectedItems[0],
            "KeyIndexer" => () => _ = selectedItems["Item"],
            "Contains" => () => selectedItems.Contains(item),
            "ContainsKey" => () => selectedItems.ContainsKey("Item"),
            "IndexOf" => () => selectedItems.IndexOf(item),
            "IndexOfKey" => () => selectedItems.IndexOfKey("Item"),
            "CopyTo" => () => selectedItems.CopyTo(new ListViewItem[3], 0),
            "GetEnumerator" => () => selectedItems.GetEnumerator(),
            "Clear" => selectedItems.Clear,
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(action);

        Assert.Equal(SR.ListViewCantAccessSelectedItemsCollectionWhenInVirtualMode, exception.Message);
        Assert.Empty(listView.SelectedIndices);
        Assert.Empty(listView.RequestedIndices);
    }

    private const int TextBufferLength = 64;

    private static int GetNativeItemCount(ListView listView)
        => (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETITEMCOUNT);

    private static unsafe NMLVDISPINFOW CreateTextDispInfo(int itemIndex, int subItem, char* buffer) => new()
    {
        hdr = new NMHDR { code = PInvoke.LVN_GETDISPINFOW },
        item = new LVITEMW
        {
            mask = LIST_VIEW_ITEM_FLAGS.LVIF_TEXT,
            iItem = itemIndex,
            iSubItem = subItem,
            pszText = buffer,
            cchTextMax = TextBufferLength
        }
    };

    /// <summary>
    ///  Virtual list view that supplies one stable item per index and records every retrieval request.
    /// </summary>
    private sealed class VirtualItemListView : ListView
    {
        private readonly Dictionary<int, ListViewItem> _items = [];

        public VirtualItemListView(int size)
        {
            Visible = false;
            VirtualMode = true;
            VirtualListSize = size;
            RetrieveVirtualItem += (sender, e) =>
            {
                RequestedIndices.Add(e.ItemIndex);
                e.Item = SupplyItems ? ItemFor(e.ItemIndex) : null;
            };
        }

        public List<int> RequestedIndices { get; } = [];

        public bool SupplyItems { get; set; } = true;

        public ListViewItem ItemFor(int index)
        {
            if (!_items.TryGetValue(index, out ListViewItem? item))
            {
                item = new ListViewItem(new string[] { $"Item {index}", $"Sub {index}" });
                _items[index] = item;
            }

            return item;
        }

        public nint SendReflectNotify(nint notification)
        {
            Message message = Message.Create(IntPtr.Zero, (int)MessageId.WM_REFLECT_NOTIFY, IntPtr.Zero, notification);
            WndProc(ref message);

            return message.Result;
        }
    }
}
