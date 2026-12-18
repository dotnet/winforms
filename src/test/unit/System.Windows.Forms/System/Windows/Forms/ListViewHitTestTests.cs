// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the client-coordinate hit results returned by <see cref="ListView.HitTest(Point)"/>.
/// </summary>
public class ListViewHitTestTests
{
    [WinFormsFact]
    public void ListView_HitTest_Details_DistinguishesItemAreas()
    {
        // A checkbox, an icon, a label, and a secondary column report distinct hits on the same row.
        using Bitmap icon = new(16, 16);
        using ImageList images = new();
        images.Images.Add(icon);
        using ListView listView = new()
        {
            ClientSize = new Size(420, 160),
            View = View.Details,
            CheckBoxes = true,
            SmallImageList = images
        };
        listView.Columns.Add("Name", 120);
        listView.Columns.Add("Value", 120);
        ListViewItem item = new(["First item", "Second column"], imageIndex: 0);
        listView.Items.Add(item);

        Rectangle iconBounds = listView.GetItemRect(0, ItemBoundsPortion.Icon);
        Rectangle rowBounds = listView.GetItemRect(0);
        AssertHit(listView, StateImageCenter(rowBounds, iconBounds), item, item.SubItems[0], ListViewHitTestLocations.StateImage);
        AssertHit(listView, Center(iconBounds), item, item.SubItems[0], ListViewHitTestLocations.Image);
        AssertHit(listView, Center(listView.GetItemRect(0, ItemBoundsPortion.Label)), item, item.SubItems[0], ListViewHitTestLocations.Label);

        AssertHit(listView, Center(item.SubItems[1].Bounds), item, item.SubItems[1], ListViewHitTestLocations.Label);
        Point belowRow = new(Center(rowBounds).X, rowBounds.Bottom + rowBounds.Height);
        AssertHit(listView, belowRow, null, null, ListViewHitTestLocations.None);
    }

    [WinFormsFact]
    public void ListView_HitTest_LargeIcon_ReturnsItemWithoutSubItem()
    {
        // In LargeIcon, the icon and text hit the item but not its stored subitems.
        using Bitmap icon = new(32, 32);
        using ImageList images = new() { ImageSize = icon.Size };
        images.Images.Add(icon);
        using ListView listView = new()
        {
            ClientSize = new Size(320, 160),
            LargeImageList = images
        };
        ListViewItem item = new(["First item", "Not displayed"], imageIndex: 0);
        listView.Items.Add(item);

        Rectangle iconBounds = listView.GetItemRect(0, ItemBoundsPortion.Icon);
        AssertHit(listView, Center(iconBounds), item, null, ListViewHitTestLocations.Image);
        AssertHit(listView, Center(listView.GetItemRect(0, ItemBoundsPortion.Label)), item, null, ListViewHitTestLocations.Label);
    }

    [WinFormsFact]
    public void ListView_HitTest_SmallIcon_ReturnsStateImageWithoutSubItem()
    {
        // SmallIcon reports a native checkbox hit for the item, without a subitem.
        using Bitmap icon = new(16, 16);
        using ImageList images = new();
        images.Images.Add(icon);
        using ListView listView = new()
        {
            ClientSize = new Size(320, 160),
            View = View.SmallIcon,
            SmallImageList = images,
            CheckBoxes = true
        };
        ListViewItem item = new(["First item", "Not displayed"], imageIndex: 0);
        listView.Items.Add(item);

        // Locate the checkbox with raw native hit testing, independently of the API under test.
        // Scan from the client edge over the row height because the checkbox may lie outside the item bounds.
        Rectangle rowBounds = listView.GetItemRect(0);
        Point? stateImage = null;
        for (int y = rowBounds.Top; y < rowBounds.Bottom && stateImage is null; y++)
        {
            for (int x = listView.ClientRectangle.Left; x < rowBounds.Right && stateImage is null; x++)
            {
                LVHITTESTINFO native = new() { pt = new Point(x, y) };
                int index = (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_HITTEST, 0, ref native);
                if (index == 0 && native.flags.HasFlag(LVHITTESTINFO_FLAGS.LVHT_ONITEMSTATEICON))
                {
                    stateImage = new Point(x, y);
                }
            }
        }

        Assert.NotNull(stateImage);
        AssertHit(listView, stateImage.Value, item, null, ListViewHitTestLocations.StateImage);
    }

    [WinFormsFact]
    public void ListView_HitTest_OutsideClient_SkipsNativeHitTest()
    {
        // Outside points do not create a handle or hit test; the adjacent in-client points reach native code.
        using HitTestListView listView = new();
        Rectangle bounds = listView.ClientRectangle;
        Point center = Center(bounds);
        Assert.False(listView.IsHandleCreated);
        AssertOutsidePoints();
        Assert.False(listView.IsHandleCreated);

        AssertHit(listView, center, null, null, ListViewHitTestLocations.None);
        Assert.True(listView.IsHandleCreated);
        bounds = listView.ClientRectangle;
        center = Center(bounds);
        AssertHit(listView, new Point(bounds.Left, center.Y), null, null, ListViewHitTestLocations.None);
        AssertHit(listView, new Point(bounds.Right - 1, center.Y), null, null, ListViewHitTestLocations.None);
        AssertHit(listView, new Point(center.X, bounds.Top), null, null, ListViewHitTestLocations.None);
        AssertHit(listView, new Point(center.X, bounds.Bottom - 1), null, null, ListViewHitTestLocations.None);
        Assert.Equal(10, listView.HitTestCount);

        AssertOutsidePoints();
        Assert.Equal(10, listView.HitTestCount);

        void AssertOutsidePoints()
        {
            AssertMiss(new Point(bounds.Left - 1, center.Y));
            AssertMiss(new Point(bounds.Right, center.Y));
            AssertMiss(new Point(center.X, bounds.Top - 1));
            AssertMiss(new Point(center.X, bounds.Bottom));
        }

        void AssertMiss(Point point) =>
            AssertHit(listView, point, null, null, ListViewHitTestLocations.None, inside: false);
    }

    [WinFormsTheory]
    [InlineData(true, 0, ListViewHitTestLocations.StateImage)]
    [InlineData(true, 1, ListViewHitTestLocations.StateImage)]
    [InlineData(false, 0, ListViewHitTestLocations.AboveClientArea)]
    public void ListView_HitTest_SharedNativeFlag_UsesItemPresence(
        bool hasItem,
        int subItemIndex,
        ListViewHitTestLocations expectedLocation)
    {
        // The shared bit is interpreted by item presence, even if the native column has no stored subitem.
        using HitTestListView listView = new()
        {
            View = View.Details,
            NativeHit = (hasItem ? 0 : -1, subItemIndex, LVHITTESTINFO_FLAGS.LVHT_ONITEMSTATEICON)
        };
        listView.Columns.Add("Name", 120);
        listView.Columns.Add("Value", 120);
        var item = listView.Items.Add("First item");

        AssertHit(
            listView,
            Center(listView.ClientRectangle),
            hasItem ? item : null,
            hasItem && subItemIndex == 0 ? item.SubItems[0] : null,
            expectedLocation);
        Assert.Equal(2, listView.HitTestCount);
    }

    [WinFormsFact]
    public void ListView_HitTest_Tile_UsesSubItemHitTestWhenSupported()
    {
        // A tile exposes a secondary label only when the native control supports Tile view.
        using HitTestListView listView = new()
        {
            View = View.Tile,
            NativeHit = (0, 1, LVHITTESTINFO_FLAGS.LVHT_ONITEMLABEL)
        };
        listView.Columns.Add("Name", 120);
        listView.Columns.Add("Value", 120);
        ListViewItem item = new(["First item", "Second column"]);
        listView.Items.Add(item);

        bool supportsTile = Application.ComCtlSupportsVisualStyles;
        AssertHit(listView, Center(listView.ClientRectangle), item, supportsTile ? item.SubItems[1] : null, ListViewHitTestLocations.Label);
        Assert.Equal(2, listView.HitTestCount);
        Assert.Equal(supportsTile ? (int)PInvoke.LVM_SUBITEMHITTEST : (int)PInvoke.LVM_HITTEST, listView.LastHitTestMessage);
    }

    [WinFormsFact]
    public void ListView_HitTest_MirroredDetailsAfterRecreation_ReturnsCurrentSubItem()
    {
        // Recreating the handle with mirrored layout preserves the identity of the hit subitem.
        using ListView listView = new()
        {
            ClientSize = new Size(400, 160),
            View = View.Details,
            RightToLeft = RightToLeft.Yes
        };
        listView.Columns.Add("Name", 120);
        listView.Columns.Add("Value", 120);
        ListViewItem item = new(["First item", "Second column"]);
        listView.Items.Add(item);

        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        AssertHit(listView, SecondColumnCenter(), item, item.SubItems[1], ListViewHitTestLocations.Label);
        int recreated = 0;
        listView.HandleCreated += (_, _) => recreated++;
        listView.RightToLeftLayout = true;

        Assert.Equal(1, recreated);
        WINDOW_EX_STYLE style = (WINDOW_EX_STYLE)PInvokeCore.GetWindowLong(listView, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        Assert.True(style.HasFlag(WINDOW_EX_STYLE.WS_EX_LAYOUTRTL));
        AssertHit(listView, SecondColumnCenter(), item, item.SubItems[1], ListViewHitTestLocations.Label);

        Point SecondColumnCenter()
        {
            Rectangle bounds = item.SubItems[1].Bounds;
            Assert.False(bounds.IsEmpty);

            return Center(bounds);
        }
    }

    [WinFormsFact]
    public void ListView_HitTest_AfterScrolling_ReturnsItemNowAtClientPoint()
    {
        // The same client point identifies a different row after the list scrolls.
        using Bitmap icon = new(16, 16);
        using ImageList images = new();
        images.Images.Add(icon);
        using ListView listView = new()
        {
            ClientSize = new Size(240, 120),
            View = View.Details,
            SmallImageList = images
        };
        listView.Columns.Add("Name", 120);
        for (int i = 0; i < 50; i++)
        {
            listView.Items.Add("List item", imageIndex: 0);
        }

        ListViewItem first = listView.Items[0];
        ListViewItem target = listView.Items[listView.Items.Count / 2];
        Point point = Center(listView.GetItemRect(first.Index, ItemBoundsPortion.Icon));
        AssertHit(listView, point, first, first.SubItems[0], ListViewHitTestLocations.Image);

        listView.TopItem = target;

        Assert.Same(target, listView.TopItem);
        AssertHit(listView, point, target, target.SubItems[0], ListViewHitTestLocations.Image);
    }

    private static Point Center(Rectangle bounds)
        => new(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);

    private static Point StateImageCenter(Rectangle rowBounds, Rectangle iconBounds)
    {
        Assert.True(iconBounds.Left > rowBounds.Left);

        return new Point(rowBounds.Left + (iconBounds.Left - rowBounds.Left) / 2, Center(iconBounds).Y);
    }

    private static void AssertHit(
        ListView listView,
        Point point,
        ListViewItem? item,
        ListViewItem.ListViewSubItem? subItem,
        ListViewHitTestLocations location,
        bool inside = true)
    {
        Assert.Equal(inside, listView.ClientRectangle.Contains(point));
        AssertResult(listView.HitTest(point));
        AssertResult(listView.HitTest(point.X, point.Y));

        void AssertResult(ListViewHitTestInfo result)
        {
            Assert.Same(item, result.Item);
            Assert.Same(subItem, result.SubItem);
            Assert.Equal(location, result.Location);
        }
    }

    /// <summary>
    ///  Observes native hit tests and can supply a controlled result.
    /// </summary>
    private sealed class HitTestListView : ListView
    {
        public int HitTestCount { get; private set; }

        public int LastHitTestMessage { get; private set; }

        public (int ItemIndex, int SubItemIndex, LVHITTESTINFO_FLAGS Flags)? NativeHit { get; init; }

        protected override unsafe void WndProc(ref Message m)
        {
            if (m.Msg is (int)PInvoke.LVM_HITTEST or (int)PInvoke.LVM_SUBITEMHITTEST)
            {
                HitTestCount++;
                LastHitTestMessage = m.Msg;
                if (NativeHit is { } result)
                {
                    LVHITTESTINFO* hit = (LVHITTESTINFO*)m.LParam;
                    hit->flags = result.Flags;
                    hit->iItem = result.ItemIndex;
                    hit->iSubItem = result.SubItemIndex;
                    m.Result = result.ItemIndex;
                    return;
                }
            }

            base.WndProc(ref m);
        }
    }
}
