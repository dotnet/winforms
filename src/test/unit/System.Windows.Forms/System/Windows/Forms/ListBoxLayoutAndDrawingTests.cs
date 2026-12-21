// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Drawing.Imaging;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the native layout and drawing behavior of a list box.
/// </summary>
public class ListBoxLayoutAndDrawingTests
{
    [WinFormsFact]
    public void ListBox_MultiColumn_WrapsRowsAndUsesUpdatedColumnWidth()
    {
        // The third item starts the second column, whose position follows a live column-width change.
        const int ItemHeight = 24;
        const int InitialColumnWidth = 80;
        const int UpdatedColumnWidth = 104;
        using ListBox control = new()
        {
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            IntegralHeight = false,
            MultiColumn = true,
            ItemHeight = ItemHeight,
            ColumnWidth = InitialColumnWidth,
            Size = new Size(500, 2 * ItemHeight)
        };
        control.Items.AddRange(["First", "Second", "Third", "Fourth"]);

        Assert.Equal(new Rectangle(0, 0, InitialColumnWidth, ItemHeight), control.GetItemRectangle(0));
        Assert.Equal(new Rectangle(0, ItemHeight, InitialColumnWidth, ItemHeight), control.GetItemRectangle(1));
        Assert.Equal(new Rectangle(InitialColumnWidth, 0, InitialColumnWidth, ItemHeight), control.GetItemRectangle(2));

        control.ColumnWidth = UpdatedColumnWidth;

        Assert.Equal(new Rectangle(0, ItemHeight, UpdatedColumnWidth, ItemHeight), control.GetItemRectangle(1));
        Assert.Equal(new Rectangle(UpdatedColumnWidth, 0, UpdatedColumnWidth, ItemHeight), control.GetItemRectangle(2));
    }

    [WinFormsFact]
    public void ListBox_HorizontalExtent_TracksLongestItemUnlessOverridden()
    {
        // The native scrollable width grows and shrinks with the longest item unless an explicit extent is set.
        using ListBox control = new() { HorizontalScrollbar = true, Width = 120 };
        control.Items.Add("X");
        int shortExtent = (int)PInvokeCore.SendMessage(control, PInvoke.LB_GETHORIZONTALEXTENT);
        Assert.InRange(shortExtent, 1, control.ClientSize.Width - 1);

        string longItem = new('W', 80);
        control.Items.Add(longItem);
        int longExtent = (int)PInvokeCore.SendMessage(control, PInvoke.LB_GETHORIZONTALEXTENT);
        Assert.True(longExtent > control.ClientSize.Width, $"Expected an overflowing item, got extent {longExtent}.");

        control.Items.Add("X");
        Assert.Equal(longExtent, (int)PInvokeCore.SendMessage(control, PInvoke.LB_GETHORIZONTALEXTENT));

        int explicitExtent = longExtent * 2;
        control.HorizontalExtent = explicitExtent;
        control.Items.RemoveAt(1);
        Assert.Equal(explicitExtent, (int)PInvokeCore.SendMessage(control, PInvoke.LB_GETHORIZONTALEXTENT));

        control.HorizontalExtent = 0;
        Assert.Equal(shortExtent, (int)PInvokeCore.SendMessage(control, PInvoke.LB_GETHORIZONTALEXTENT));

        control.Items.Add(longItem);
        Assert.Equal(longExtent, (int)PInvokeCore.SendMessage(control, PInvoke.LB_GETHORIZONTALEXTENT));
        control.Items.RemoveAt(2);
        Assert.Equal(shortExtent, (int)PInvokeCore.SendMessage(control, PInvoke.LB_GETHORIZONTALEXTENT));
    }

    [WinFormsFact]
    public void ListBox_CustomTabOffsets_MoveRenderedText()
    {
        // Each leading tab uses its own stop, so changing one stop moves only the corresponding glyph.
        using Font font = new(FontFamily.GenericMonospace, 16, FontStyle.Bold, GraphicsUnit.Pixel);
        using ListBox control = new()
        {
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            ForeColor = Color.Black,
            Font = font,
            SelectionMode = SelectionMode.None,
            Width = 600
        };
        control.Items.AddRange(["\tX", "\t\tX"]);
        control.CustomTabOffsets.AddRange(64, 112);

        int defaultFirstStop = GetFirstInkColumn(control, itemIndex: 0);
        int defaultSecondStop = GetFirstInkColumn(control, itemIndex: 1);
        Assert.True(defaultFirstStop < defaultSecondStop);

        control.UseCustomTabOffsets = true;
        int firstStop = GetFirstInkColumn(control, itemIndex: 0);
        int secondStop = GetFirstInkColumn(control, itemIndex: 1);
        Assert.InRange(firstStop, defaultFirstStop + 1, secondStop - 1);
        Assert.True(secondStop > defaultSecondStop);

        control.CustomTabOffsets[0] = 88;
        int updatedFirstStop = GetFirstInkColumn(control, itemIndex: 0);
        Assert.InRange(updatedFirstStop, firstStop + 1, secondStop - 1);
        Assert.Equal(secondStop, GetFirstInkColumn(control, itemIndex: 1));

        control.CustomTabOffsets[1] = 160;
        Assert.Equal(updatedFirstStop, GetFirstInkColumn(control, itemIndex: 0));
        int updatedSecondStop = GetFirstInkColumn(control, itemIndex: 1);
        Assert.True(updatedSecondStop > secondStop, $"Expected the second stop to move right from {secondStop}; got {updatedSecondStop}.");

        control.UseCustomTabOffsets = false;
        Assert.Equal(defaultFirstStop, GetFirstInkColumn(control, itemIndex: 0));
        Assert.Equal(defaultSecondStop, GetFirstInkColumn(control, itemIndex: 1));
    }

    [WinFormsFact]
    public void ListBox_IntegralHeight_TogglesPartialRowClipping()
    {
        // Whole-row layout removes the partial third row; turning it off restores the requested height.
        const int ItemHeight = 20;
        const int RequestedHeight = 2 * ItemHeight + 8;
        using ListBox control = new()
        {
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            IntegralHeight = false,
            ItemHeight = ItemHeight,
            Height = RequestedHeight
        };
        control.Items.AddRange(["First", "Second", "Third", "Fourth"]);
        Rectangle third = control.GetItemRectangle(2);
        Assert.Equal(RequestedHeight, control.ClientSize.Height);
        Assert.InRange(control.ClientSize.Height, third.Top + 1, third.Bottom - 1);

        control.IntegralHeight = true;
        Assert.Equal(2 * ItemHeight, control.ClientSize.Height);
        Assert.Equal(control.ClientSize.Height, control.GetItemRectangle(1).Bottom);

        control.IntegralHeight = false;
        Assert.Equal(RequestedHeight, control.ClientSize.Height);
    }

    [WinFormsTheory]
    [InlineData(DrawMode.OwnerDrawFixed)]
    [InlineData(DrawMode.OwnerDrawVariable)]
    public void ListBox_OwnerDraw_UsesFixedOrMeasuredRowHeights(DrawMode drawMode)
    {
        // Native item insertion measures variable rows individually, but doesn't measure each fixed row.
        const int DefaultHeight = 24;
        const int FirstMeasuredHeight = 18;
        const int SecondMeasuredHeight = 33;
        using Panel parent = new() { Visible = false };
        Assert.NotEqual(IntPtr.Zero, parent.Handle);
        using ListBox control = new()
        {
            Parent = parent,
            BorderStyle = BorderStyle.None,
            DrawMode = drawMode,
            IntegralHeight = false,
            ItemHeight = DefaultHeight
        };
        Assert.NotEqual(IntPtr.Zero, control.Handle);

        List<(int Index, int InitialHeight)> measurements = [];
        control.MeasureItem += (_, e) =>
        {
            measurements.Add((e.Index, e.ItemHeight));
            e.ItemHeight = e.Index == 0 ? FirstMeasuredHeight : SecondMeasuredHeight;
        };
        control.Items.Add("First");
        control.Items.Add("Second");

        bool variable = drawMode == DrawMode.OwnerDrawVariable;
        if (variable)
        {
            Assert.Equal([(0, DefaultHeight), (1, DefaultHeight)], measurements);
        }
        else
        {
            Assert.Empty(measurements);
        }

        int firstHeight = variable ? FirstMeasuredHeight : DefaultHeight;
        int secondHeight = variable ? SecondMeasuredHeight : DefaultHeight;
        Assert.Equal(DefaultHeight, control.ItemHeight);
        Assert.Equal(firstHeight, control.GetItemHeight(0));
        Assert.Equal(secondHeight, control.GetItemHeight(1));
        Assert.Equal(new Rectangle(0, 0, control.ClientSize.Width, firstHeight), control.GetItemRectangle(0));
        Assert.Equal(new Rectangle(0, firstHeight, control.ClientSize.Width, secondHeight), control.GetItemRectangle(1));
    }

    [WinFormsTheory]
    [InlineData(false, false, 0, 42, 20)]
    [InlineData(false, true, 0, 42, 42)]
    [InlineData(false, true, 0, 12, 20)]
    [InlineData(false, true, -1, 0, 20)]
    [InlineData(true, true, -1, 42, 42)]
    [InlineData(true, true, 0, 0, 20)]
    [InlineData(true, false, 0, 42, 20)]
    public void ListBox_ReflectDrawItem_PaintsExpectedBounds(
        bool multiColumn,
        bool horizontalScrollbar,
        int index,
        int scrollWidth,
        int expectedWidth)
    {
        // The reflected draw message preserves the no-item index and never narrows the native drawing bounds.
        const int NativeWidth = 20;
        Rectangle nativeBounds = new(3, 5, NativeWidth, 12);
        using ListBox control = new()
        {
            DrawMode = DrawMode.OwnerDrawFixed,
            MultiColumn = multiColumn,
            HorizontalScrollbar = horizontalScrollbar,
            ColumnWidth = multiColumn ? scrollWidth : 0,
            HorizontalExtent = multiColumn ? scrollWidth * 2 : scrollWidth,
            BackColor = Color.CornflowerBlue
        };
        if (index >= 0)
        {
            control.Items.Add("Item");
        }

        Assert.NotEqual(IntPtr.Zero, control.Handle);
        List<(int Index, DrawItemState State, Rectangle Bounds)> draws = [];
        control.DrawItem += (_, e) =>
        {
            draws.Add((e.Index, e.State, e.Bounds));
            e.DrawBackground();
        };

        using Bitmap bitmap = new(64, 24, PixelFormat.Format24bppRgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
            using DeviceContextHdcScope hdc = new(graphics, applyGraphicsState: false);
            DRAWITEMSTRUCT draw = new()
            {
                itemID = unchecked((uint)index),
                itemState = (ODS_FLAGS)DrawItemState.Focus,
                hDC = hdc,
                rcItem = new RECT(nativeBounds.Left, nativeBounds.Top, nativeBounds.Right, nativeBounds.Bottom)
            };
            Assert.Equal(1, (int)PInvokeCore.SendMessage(control, MessageId.WM_REFLECT_DRAWITEM, 0, ref draw));
        }

        Rectangle expectedBounds = new(nativeBounds.Location, new Size(expectedWidth, nativeBounds.Height));
        Assert.Equal((index, DrawItemState.Focus, expectedBounds), Assert.Single(draws));
        Assert.Equal(Color.CornflowerBlue.ToArgb(), bitmap.GetPixel(expectedBounds.Right - 1, expectedBounds.Top + 1).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bitmap.GetPixel(expectedBounds.Right, expectedBounds.Top + 1).ToArgb());
    }

    private static int GetFirstInkColumn(ListBox control, int itemIndex)
    {
        Rectangle itemBounds = control.GetItemRectangle(itemIndex);
        using Bitmap bitmap = new(control.Width, control.Height, PixelFormat.Format24bppRgb);
        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));

        for (int x = itemBounds.Left; x < itemBounds.Right; x++)
        {
            for (int y = itemBounds.Top; y < itemBounds.Bottom; y++)
            {
                if (bitmap.GetPixel(x, y) is { R: < 128, G: < 128, B: < 128 })
                {
                    return x;
                }
            }
        }

        throw new InvalidOperationException($"Tabbed item {itemIndex} did not render any text.");
    }
}
