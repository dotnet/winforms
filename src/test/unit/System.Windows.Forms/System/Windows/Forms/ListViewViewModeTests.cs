// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Drawing.Imaging;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies the geometry and offscreen rendering of native ListView modes.
/// </summary>
public class ListViewViewModeTests
{
    [WinFormsTheory]
    [InlineData(View.LargeIcon, true)]
    [InlineData(View.SmallIcon, true)]
    [InlineData(View.List, true)]
    [InlineData(View.Details, true)]
    [InlineData(View.Tile, true)]
    [InlineData(View.Tile, false)]
    public unsafe void ListView_View_RendersImagesAtItemBounds(View view, bool switchWithHandle)
    {
        // Each mode, whether reached by switching a live handle or set before the handle exists, uses the
        // right image list, lays out its items without overlap, and keeps both image indices paired with their items.
        using ImageList largeImages = new() { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(20, 20) };
        using ImageList smallImages = new() { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(16, 16) };
        AddImage(largeImages, Color.Red);
        AddImage(largeImages, Color.Blue);
        AddImage(smallImages, Color.Green);
        AddImage(smallImages, Color.Purple);
        Size tileSize = new(180, 80);
        View initialView = !switchWithHandle ? view : view == View.LargeIcon ? View.Details : View.LargeIcon;
        using ListView listView = new()
        {
            BorderStyle = BorderStyle.None,
            ClientSize = new Size(420, 320),
            LargeImageList = largeImages,
            SmallImageList = smallImages,
            TileSize = tileSize,
            View = initialView
        };
        listView.Columns.Add("Name", 120);
        listView.Columns.Add("Value", 100);
        ListViewItem first = listView.Items.Add(new ListViewItem(["First", "One"], imageIndex: 1));
        ListViewItem second = listView.Items.Add(new ListViewItem(["Second", "Two"], imageIndex: 0));
        nint handle = listView.Handle;

        listView.View = view;

        Assert.Equal(handle, listView.Handle);
        AssertNativeView(listView, view);
        HWND header = (HWND)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETHEADER);
        bool headerVisible = !header.IsNull
            && ((WINDOW_STYLE)PInvokeCore.GetWindowLong(header, WINDOW_LONG_PTR_INDEX.GWL_STYLE)
                & WINDOW_STYLE.WS_VISIBLE) != 0;
        Assert.Equal(view == View.Details, headerVisible);
        Assert.False(
            first.Bounds.IntersectsWith(second.Bounds),
            $"Item bounds overlap: {first.Bounds} and {second.Bounds}.");

        using Bitmap bitmap = Render(listView);
        bool usesLargeImages = view is View.LargeIcon or View.Tile;
        Size expectedImageSize = (usesLargeImages ? largeImages : smallImages).ImageSize;
        Point firstIcon = AssertRenderedImage(first, usesLargeImages ? Color.Blue : Color.Purple);
        Point secondIcon = AssertRenderedImage(second, usesLargeImages ? Color.Red : Color.Green);
        Assert.NotEqual(firstIcon, secondIcon);

        if (view == View.Tile && Application.ComCtlSupportsVisualStyles)
        {
            LVTILEVIEWINFO tileInfo = new()
            {
                cbSize = (uint)sizeof(LVTILEVIEWINFO),
                dwMask = LVTILEVIEWINFO_MASK.LVTVIM_TILESIZE | LVTILEVIEWINFO_MASK.LVTVIM_COLUMNS
            };
            PInvokeCore.SendMessage(listView, PInvoke.LVM_GETTILEVIEWINFO, (WPARAM)0, ref tileInfo);
            Assert.Equal(tileSize, (Size)tileInfo.sizeTile);
            Assert.Equal(listView.Columns.Count, tileInfo.cLines);

            first.SubItems[1].Text = "Updated tile text";
            using Bitmap updatedTile = Render(listView);
            Assert.True(PixelsDiffer(bitmap, updatedTile, first.Bounds));
        }

        if (view == View.List)
        {
            AssertImageHit(listView, firstIcon, first);
            AssertImageHit(listView, secondIcon, second);
        }

        Point AssertRenderedImage(ListViewItem item, Color expectedColor)
        {
            Rectangle icon = listView.GetItemRect(item.Index, ItemBoundsPortion.Icon);
            Assert.True(listView.ClientRectangle.Contains(icon), $"Icon {icon} is outside client {listView.ClientRectangle}.");
            Rectangle paintedImage = FindColorBounds(bitmap, expectedColor);
            string geometry = $"icon {icon}, item {item.Bounds}, painted {paintedImage}";
            Assert.True(icon.Contains(paintedImage), geometry);
            Assert.True(item.Bounds.Contains(paintedImage), geometry);
            Assert.Equal(expectedImageSize, paintedImage.Size);
            Assert.True(paintedImage.Contains(Center(icon)), geometry);

            LVITEMW nativeItem = new() { mask = LIST_VIEW_ITEM_FLAGS.LVIF_IMAGE, iItem = item.Index };
            Assert.NotEqual(0, PInvokeCore.SendMessage(listView, PInvoke.LVM_GETITEMW, (WPARAM)0, ref nativeItem));
            Assert.Equal(item.ImageIndex, nativeItem.iImage);

            return Center(paintedImage);
        }
    }

    [WinFormsFact]
    public void ListView_View_TileSwitchWithDefaultTileSize_KeepsNativeLayout()
    {
        // Switching a live list to Tile without a configured tile size still lets the native control pick a usable
        // tile size and place the existing items without stacking them.
        using ListView listView = new() { ClientSize = new Size(420, 320), View = View.LargeIcon };
        listView.Columns.Add("Name", 120);
        listView.Columns.Add("Value", 100);
        ListViewItem first = listView.Items.Add(new ListViewItem(["First", "One"]));
        ListViewItem second = listView.Items.Add(new ListViewItem(["Second", "Two"]));
        nint handle = listView.Handle;

        listView.View = View.Tile;

        Assert.Equal(handle, listView.Handle);
        AssertNativeView(listView, View.Tile);
        if (Application.ComCtlSupportsVisualStyles)
        {
            Size tileSize = listView.TileSize;
            Assert.True(tileSize.Width > 0 && tileSize.Height > 0, $"Tile size {tileSize} is empty.");
        }

        Assert.False(
            first.Bounds.IntersectsWith(second.Bounds),
            $"Item bounds overlap: {first.Bounds} and {second.Bounds}.");
    }

    [WinFormsTheory]
    [InlineData(View.LargeIcon)]
    [InlineData(View.SmallIcon)]
    [InlineData(View.List)]
    [InlineData(View.Details)]
    [InlineData(View.Tile)]
    public void ListView_View_GridAndSelectionStyles_RespectNativeMode(View view)
    {
        // Details paints grid lines and extends selection into the second column; Tile delegates its highlight to native code.
        using ListView listView = new()
        {
            BorderStyle = BorderStyle.None,
            ClientSize = new Size(340, 140),
            BackColor = Color.White,
            ForeColor = Color.Black,
            HideSelection = true,
            View = view
        };
        listView.Columns.Add("Name", 120);
        listView.Columns.Add("Value", 100);
        ListViewItem first = listView.Items.Add(new ListViewItem(["First", ""], imageIndex: -1));
        listView.Items.Add("Second");

        using Bitmap plain = Render(listView);
        listView.GridLines = true;
        using Bitmap grid = Render(listView);
        bool isDetails = view == View.Details;
        if (isDetails)
        {
            Rectangle cell = first.SubItems[1].Bounds;
            Point center = Center(cell);
            Assert.True(PixelsDiffer(plain, grid, new Rectangle(cell.Left - 1, center.Y, 3, 1)));
            Assert.True(PixelsDiffer(plain, grid, new Rectangle(center.X, cell.Bottom - 1, 1, 3)));
        }
        else
        {
            Assert.False(PixelsDiffer(plain, grid, listView.ClientRectangle));
        }

        listView.GridLines = false;
        first.Selected = true;
        Assert.False(listView.Focused);
        using Bitmap hiddenSelection = Render(listView);
        Assert.False(PixelsDiffer(plain, hiddenSelection, first.Bounds));

        listView.HideSelection = false;
        using Bitmap selection = Render(listView);
        Assert.True(PixelsDiffer(hiddenSelection, selection, first.Bounds));
        Assert.True(first.Selected);

        listView.FullRowSelect = true;
        using Bitmap fullRow = Render(listView);
        if (isDetails)
        {
            Rectangle cell = first.SubItems[1].Bounds;
            Point center = Center(cell);
            Assert.NotEqual(selection.GetPixel(center.X, center.Y).ToArgb(), fullRow.GetPixel(center.X, center.Y).ToArgb());
        }
        else if (view == View.Tile && Application.ComCtlSupportsVisualStyles)
        {
            // Some versions of common controls honor the native style in Tile even without a report row.
            Assert.NotEqual(
                0u,
                (uint)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETEXTENDEDLISTVIEWSTYLE) & PInvoke.LVS_EX_FULLROWSELECT);
            listView.FullRowSelect = false;
            Assert.Equal(
                0u,
                (uint)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETEXTENDEDLISTVIEWSTYLE) & PInvoke.LVS_EX_FULLROWSELECT);
            PInvokeCore.SendMessage(
                listView,
                PInvoke.LVM_SETEXTENDEDLISTVIEWSTYLE,
                (WPARAM)PInvoke.LVS_EX_FULLROWSELECT,
                (LPARAM)PInvoke.LVS_EX_FULLROWSELECT);
            using Bitmap nativeFullRow = Render(listView);
            Assert.False(PixelsDiffer(nativeFullRow, fullRow, listView.ClientRectangle));
        }
        else
        {
            Assert.False(PixelsDiffer(selection, fullRow, listView.ClientRectangle));
        }
    }

    [WinFormsTheory]
    [InlineData(View.LargeIcon)]
    [InlineData(View.SmallIcon)]
    [InlineData(View.List)]
    [InlineData(View.Details)]
    [InlineData(View.Tile)]
    public void ListView_View_HotTracking_UpdatesNativeInteractionStyles(View view)
    {
        // Every mode passes hover selection, one-click activation, and hot underlining to native code.
        using ListView listView = new() { View = view };
        AssertNativeView(listView, view);
        const uint HotStyles = PInvoke.LVS_EX_TRACKSELECT | PInvoke.LVS_EX_ONECLICKACTIVATE | PInvoke.LVS_EX_UNDERLINEHOT;
        Assert.Equal(0u, GetHotStyles());

        listView.HotTracking = true;
        Assert.Equal(HotStyles, GetHotStyles());

        listView.HotTracking = false;
        Assert.Equal(HotStyles & ~PInvoke.LVS_EX_UNDERLINEHOT, GetHotStyles());

        uint GetHotStyles() => (uint)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETEXTENDEDLISTVIEWSTYLE) & HotStyles;
    }

    [WinFormsFact]
    public void ListView_View_Details_BoundsFollowColumns()
    {
        // A Details item has no row geometry until columns exist, and its bounds follow their widths.
        using ListView listView = new()
        {
            ClientSize = new Size(340, 140),
            View = View.Details
        };
        ListViewItem item = listView.Items.Add("Item");
        Assert.NotEqual(0, listView.Handle);
        Assert.Equal(Rectangle.Empty, listView.GetItemRect(item.Index));

        ColumnHeader first = listView.Columns.Add("Name", 120);
        ColumnHeader second = listView.Columns.Add("Value", 100);
        Rectangle row = listView.GetItemRect(item.Index);
        Assert.True(row.Height > 0);
        Assert.Equal(first.Width + second.Width, row.Width);

        second.Width = 140;
        Assert.Equal(first.Width + second.Width, item.Bounds.Width);
        listView.Columns.Clear();
        Assert.Equal(Rectangle.Empty, item.Bounds);
    }

    private static void AssertNativeView(ListView listView, View view)
    {
        if (Application.ComCtlSupportsVisualStyles)
        {
            Assert.Equal((int)view, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETVIEW));
        }
        else
        {
            View classicView = view == View.Tile ? View.LargeIcon : view;
            uint style = (uint)PInvokeCore.GetWindowLong(listView, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
            Assert.Equal((uint)classicView, style & PInvoke.LVS_TYPEMASK);
        }
    }

    private static void AssertImageHit(ListView listView, Point point, ListViewItem item)
    {
        ListViewHitTestInfo hit = listView.HitTest(point);
        Assert.Same(item, hit.Item);
        Assert.Null(hit.SubItem);
        Assert.Equal(ListViewHitTestLocations.Image, hit.Location);
    }

    private static void AddImage(ImageList images, Color color)
    {
        using Bitmap bitmap = new(images.ImageSize.Width, images.ImageSize.Height);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(color);
        }

        // Adding to a realized list copies the bitmap before it is disposed.
        _ = images.Handle;
        images.Images.Add(bitmap);
    }

    private static Bitmap Render(ListView listView)
    {
        Bitmap bitmap = new(listView.ClientSize.Width, listView.ClientSize.Height, PixelFormat.Format24bppRgb);
        try
        {
            listView.DrawToBitmap(bitmap, listView.ClientRectangle);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static bool PixelsDiffer(Bitmap first, Bitmap second, Rectangle area)
    {
        Assert.True(area.Width > 0 && area.Height > 0);
        Assert.True(new Rectangle(Point.Empty, first.Size).Contains(area));
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                if (first.GetPixel(x, y).ToArgb() != second.GetPixel(x, y).ToArgb())
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static Rectangle FindColorBounds(Bitmap bitmap, Color color)
    {
        int argb = color.ToArgb();
        int left = bitmap.Width;
        int top = bitmap.Height;
        int right = 0;
        int bottom = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() == argb)
                {
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x + 1);
                    bottom = Math.Max(bottom, y + 1);
                }
            }
        }

        return Rectangle.FromLTRB(left, top, right, bottom);
    }

    private static Point Center(Rectangle bounds)
        => new(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
}
