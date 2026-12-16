// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Drawing.Imaging;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests how <see cref="Control.DrawToBitmap(Bitmap, Rectangle)"/> validates its arguments and renders a
///  control and its child controls into a caller-supplied bitmap.
/// </summary>
public class ControlDrawToBitmapTests
{
    private static readonly Color s_marker = Color.Lime;
    private static readonly Color s_parentColor = Color.Blue;
    private static readonly Color s_childColor = Color.Red;
    private static readonly Color s_otherColor = Color.Yellow;

    [WinFormsTheory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppPArgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    public void DrawToBitmap_RendersControlAtTargetLocation(PixelFormat pixelFormat)
    {
        // Scenario: the control is copied into the destination bitmap with its top-left corner at the
        // target location, and every destination pixel outside the control's area is left untouched.
        using Panel control = new() { BackColor = s_parentColor, Size = new Size(20, 10) };
        using Bitmap bitmap = CreateMarkedBitmap(40, 30, pixelFormat);

        control.DrawToBitmap(bitmap, new Rectangle(5, 7, 20, 10));

        AssertPixel(bitmap, 5, 7, s_parentColor);
        AssertPixel(bitmap, 24, 16, s_parentColor);
        AssertPixel(bitmap, 4, 7, s_marker);
        AssertPixel(bitmap, 5, 6, s_marker);
        AssertPixel(bitmap, 25, 16, s_marker);
        AssertPixel(bitmap, 24, 17, s_marker);
        Assert.True(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void DrawToBitmap_TargetSmallerThanControl_ClipsToTargetSize()
    {
        // Scenario: a target rectangle smaller than the control receives only the control's top-left
        // portion, so a child that crosses the edge of that portion is drawn only up to that edge.
        using Panel control = new() { BackColor = s_parentColor, Size = new Size(30, 20) };
        using Panel child = new() { BackColor = s_childColor, Bounds = new Rectangle(6, 2, 10, 10) };
        control.Controls.Add(child);
        control.CreateControl();
        Assert.True(child.IsHandleCreated);
        using Bitmap bitmap = CreateMarkedBitmap(40, 40);

        control.DrawToBitmap(bitmap, new Rectangle(2, 3, 10, 5));

        AssertPixel(bitmap, 2, 3, s_parentColor);
        AssertPixel(bitmap, 7, 7, s_parentColor);
        AssertPixel(bitmap, 8, 5, s_childColor);
        AssertPixel(bitmap, 11, 7, s_childColor);
        AssertPixel(bitmap, 12, 7, s_marker);
        AssertPixel(bitmap, 11, 8, s_marker);
        Assert.Equal(4 * 3, CountPixels(bitmap, s_childColor));
        Assert.Equal(10 * 5, CountPixels(bitmap, s_parentColor) + CountPixels(bitmap, s_childColor));
    }

    [WinFormsFact]
    public void DrawToBitmap_TargetLargerThanControl_CopiesOnlyControlArea()
    {
        // Scenario: a target rectangle larger than the control receives only the control's own size;
        // the rest of the target rectangle keeps its previous contents.
        using Panel control = new() { BackColor = s_parentColor, Size = new Size(10, 8) };
        using Bitmap bitmap = CreateMarkedBitmap(30, 30);

        control.DrawToBitmap(bitmap, new Rectangle(0, 0, 30, 30));

        AssertPixel(bitmap, 0, 0, s_parentColor);
        AssertPixel(bitmap, 9, 7, s_parentColor);
        AssertPixel(bitmap, 10, 0, s_marker);
        AssertPixel(bitmap, 0, 8, s_marker);
        Assert.Equal(10 * 8, CountPixels(bitmap, s_parentColor));
    }

    [WinFormsFact]
    public void DrawToBitmap_TargetPartlyOutsideBitmap_DrawsVisiblePart()
    {
        // Scenario: a target rectangle that runs past the bitmap edges is accepted; the part that
        // overlaps the bitmap is drawn and the rest is silently clipped.
        using Panel control = new() { BackColor = s_parentColor, Size = new Size(20, 20) };
        using Bitmap bitmap = CreateMarkedBitmap(10, 10);

        control.DrawToBitmap(bitmap, new Rectangle(5, 5, 20, 20));

        AssertPixel(bitmap, 5, 5, s_parentColor);
        AssertPixel(bitmap, 9, 9, s_parentColor);
        AssertPixel(bitmap, 4, 4, s_marker);
        Assert.Equal(5 * 5, CountPixels(bitmap, s_parentColor));
    }

    [WinFormsFact]
    public void DrawToBitmap_TargetOutsideBitmap_LeavesBitmapUnchanged()
    {
        // Scenario: a valid target rectangle that lies entirely beyond the bitmap does not throw and
        // does not change any bitmap pixel, although the control still gets a window handle.
        using Panel control = new() { BackColor = s_parentColor, Size = new Size(10, 10) };
        using Bitmap bitmap = CreateMarkedBitmap(10, 10);

        control.DrawToBitmap(bitmap, new Rectangle(10, 10, 10, 10));

        Assert.Equal(10 * 10, CountPixels(bitmap, s_marker));
        Assert.True(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void DrawToBitmap_RendersVisibleChildrenAndSkipsHiddenChildren()
    {
        // Scenario: visible child controls are rendered at their own locations over the parent, while
        // a child whose window exists but has been hidden is not rendered and stays hidden.
        using Panel parent = new() { BackColor = s_parentColor, Size = new Size(40, 30) };
        using Panel visibleChild = new() { BackColor = s_childColor, Bounds = new Rectangle(5, 5, 10, 10) };
        using Panel hiddenChild = new() { BackColor = s_otherColor, Bounds = new Rectangle(20, 5, 10, 10) };
        parent.Controls.Add(visibleChild);
        parent.Controls.Add(hiddenChild);
        parent.CreateControl();
        hiddenChild.Visible = false;
        Assert.True(visibleChild.IsHandleCreated);
        Assert.True(hiddenChild.IsHandleCreated);
        using Bitmap bitmap = CreateMarkedBitmap(40, 30);

        parent.DrawToBitmap(bitmap, new Rectangle(Point.Empty, parent.Size));

        AssertPixel(bitmap, 2, 2, s_parentColor);
        AssertPixel(bitmap, 5, 5, s_childColor);
        AssertPixel(bitmap, 14, 14, s_childColor);
        AssertPixel(bitmap, 15, 15, s_parentColor);
        AssertPixel(bitmap, 25, 10, s_parentColor);
        Assert.Equal(10 * 10, CountPixels(bitmap, s_childColor));
        Assert.Equal(0, CountPixels(bitmap, s_otherColor));
        Assert.False(hiddenChild.Visible);
    }

    [WinFormsFact]
    public void DrawToBitmap_RendersNestedDescendantsAtAccumulatedOffsets()
    {
        // Scenario: a grandchild is rendered at its position relative to its own parent, and drawing
        // the intermediate child renders only that child's subtree, not its parent.
        using Panel parent = new() { BackColor = s_parentColor, Size = new Size(50, 40) };
        using Panel child = new() { BackColor = s_childColor, Bounds = new Rectangle(10, 10, 30, 20) };
        using Panel grandchild = new() { BackColor = s_otherColor, Bounds = new Rectangle(5, 5, 10, 5) };
        child.Controls.Add(grandchild);
        parent.Controls.Add(child);
        parent.CreateControl();
        Assert.True(grandchild.IsHandleCreated);
        using Bitmap parentBitmap = CreateMarkedBitmap(50, 40);
        using Bitmap childBitmap = CreateMarkedBitmap(30, 20);

        parent.DrawToBitmap(parentBitmap, new Rectangle(Point.Empty, parent.Size));
        child.DrawToBitmap(childBitmap, new Rectangle(Point.Empty, child.Size));

        AssertPixel(parentBitmap, 5, 5, s_parentColor);
        AssertPixel(parentBitmap, 12, 12, s_childColor);
        AssertPixel(parentBitmap, 15, 15, s_otherColor);
        AssertPixel(parentBitmap, 24, 19, s_otherColor);
        AssertPixel(parentBitmap, 25, 19, s_childColor);
        Assert.Equal(10 * 5, CountPixels(parentBitmap, s_otherColor));

        AssertPixel(childBitmap, 0, 0, s_childColor);
        AssertPixel(childBitmap, 5, 5, s_otherColor);
        AssertPixel(childBitmap, 14, 9, s_otherColor);
        Assert.Equal(0, CountPixels(childBitmap, s_parentColor));
        Assert.Equal(0, CountPixels(childBitmap, s_marker));
    }

    [WinFormsFact]
    public void DrawToBitmap_ChildAtNegativeLocation_IsClippedAtParentEdges()
    {
        // Scenario: a child that starts above and to the left of its parent is rendered at its real
        // offset, so only its part inside the parent appears, anchored at the parent's top-left corner.
        using Panel parent = new() { BackColor = s_parentColor, Size = new Size(20, 20) };
        using Panel child = new() { BackColor = s_childColor, Bounds = new Rectangle(-5, -3, 15, 10) };
        parent.Controls.Add(child);
        parent.CreateControl();
        Assert.True(child.IsHandleCreated);
        using Bitmap bitmap = CreateMarkedBitmap(20, 20);

        parent.DrawToBitmap(bitmap, new Rectangle(Point.Empty, parent.Size));

        AssertPixel(bitmap, 0, 0, s_childColor);
        AssertPixel(bitmap, 9, 6, s_childColor);
        AssertPixel(bitmap, 10, 0, s_parentColor);
        AssertPixel(bitmap, 0, 7, s_parentColor);
        Assert.Equal(10 * 7, CountPixels(bitmap, s_childColor));
        Assert.Equal((20 * 20) - (10 * 7), CountPixels(bitmap, s_parentColor));
    }

    [WinFormsFact]
    public void DrawToBitmap_OverlappingChildren_RenderInReverseZOrder()
    {
        // Scenario: overlapping children are rendered in reverse z-order, a documented limitation of
        // DrawToBitmap, so the overlap shows the child that is further back. Changing the z-order
        // changes which child is visible in the overlap.
        using Panel parent = new() { BackColor = s_parentColor, Size = new Size(40, 20) };
        using Panel first = new() { BackColor = s_childColor, Bounds = new Rectangle(5, 5, 15, 10) };
        using Panel second = new() { BackColor = s_otherColor, Bounds = new Rectangle(12, 5, 15, 10) };
        parent.Controls.Add(first);
        parent.Controls.Add(second);
        parent.CreateControl();
        Assert.Equal(0, parent.Controls.GetChildIndex(first));
        using Bitmap firstInFront = CreateMarkedBitmap(40, 20);
        using Bitmap secondInFront = CreateMarkedBitmap(40, 20);

        parent.DrawToBitmap(firstInFront, new Rectangle(Point.Empty, parent.Size));
        second.BringToFront();
        Assert.Equal(0, parent.Controls.GetChildIndex(second));
        parent.DrawToBitmap(secondInFront, new Rectangle(Point.Empty, parent.Size));

        AssertPixel(firstInFront, 7, 8, s_childColor);
        AssertPixel(firstInFront, 24, 8, s_otherColor);
        AssertPixel(firstInFront, 15, 8, s_otherColor);
        AssertPixel(secondInFront, 7, 8, s_childColor);
        AssertPixel(secondInFront, 24, 8, s_otherColor);
        AssertPixel(secondInFront, 15, 8, s_childColor);
    }

    [WinFormsFact]
    public void DrawToBitmap_BorderedControl_PrintsWholeWindowWithClientAreaInsideBorder()
    {
        // Scenario: a bordered control is sent a single print request that asks for its non-client
        // area, children, client area and background; the whole window area, border inset included,
        // is copied over the destination, and the client background lands exactly inside the inset.
        // The print surface is pre-filled with an opaque color so copied border pixels never match the
        // destination's original pixels, whether or not the system paints the frame.
        using PrintRecordingPanel control = new()
        {
            BackColor = s_parentColor,
            BorderStyle = BorderStyle.FixedSingle,
            Size = new Size(20, 20),
            SeedColor = s_otherColor
        };
        control.CreateControl();
        int border = (control.Width - control.ClientSize.Width) / 2;
        Assert.True(border > 0);
        using Bitmap bitmap = CreateMarkedBitmap(20, 20);

        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));

        uint expectedFlags = PInvoke.PRF_NONCLIENT
            | PInvoke.PRF_CHILDREN
            | PInvoke.PRF_CLIENT
            | PInvoke.PRF_ERASEBKGND;
        Assert.Equal(1, control.PrintCount);
        Assert.Equal(expectedFlags, control.PrintFlags);

        int last = control.Width - border - 1;
        AssertPixel(bitmap, border, border, s_parentColor);
        AssertPixel(bitmap, last, last, s_parentColor);
        Assert.NotEqual(s_parentColor.ToArgb(), bitmap.GetPixel(border - 1, border).ToArgb());
        Assert.NotEqual(s_parentColor.ToArgb(), bitmap.GetPixel(last + 1, last).ToArgb());
        Assert.Equal(
            control.ClientSize.Width * control.ClientSize.Height,
            CountPixels(bitmap, s_parentColor));
        Assert.Equal(0, CountPixels(bitmap, s_marker));
    }

    [WinFormsFact]
    public void DrawToBitmap_DisposedControl_ThrowsObjectDisposedException()
    {
        // Scenario: a disposed control cannot create the window it needs to render, so valid arguments
        // still fail and the bitmap is left untouched.
        Panel control = new() { BackColor = s_parentColor, Size = new Size(10, 10) };
        control.Dispose();
        using Bitmap bitmap = CreateMarkedBitmap(10, 10);

        Assert.Throws<ObjectDisposedException>(() => control.DrawToBitmap(bitmap, new Rectangle(0, 0, 10, 10)));

        Assert.False(control.IsHandleCreated);
        Assert.Equal(10 * 10, CountPixels(bitmap, s_marker));
    }

    [WinFormsTheory]
    [InlineData(-1, 0, 1, 1)]
    [InlineData(0, -1, 1, 1)]
    [InlineData(0, 0, 0, 1)]
    [InlineData(0, 0, 1, 0)]
    public void DrawToBitmap_InvalidTargetBounds_ThrowsBeforeCreatingHandle(int x, int y, int width, int height)
    {
        // Scenario: an invalid target rectangle is reported against the targetBounds parameter before
        // the control creates a window handle or touches the bitmap.
        using Panel control = new() { BackColor = s_parentColor, Size = new Size(10, 10) };
        using Bitmap bitmap = CreateMarkedBitmap(10, 10);

        Assert.Throws<ArgumentException>(
            "targetBounds",
            () => control.DrawToBitmap(bitmap, new Rectangle(x, y, width, height)));

        Assert.False(control.IsHandleCreated);
        Assert.Equal(10 * 10, CountPixels(bitmap, s_marker));
    }

    [WinFormsFact]
    public void DrawToBitmap_NullBitmapWithInvalidBounds_ReportsBitmapFirst()
    {
        // Scenario: a missing bitmap is reported before the target rectangle is validated, and no
        // window handle is created.
        using Panel control = new() { Size = new Size(10, 10) };

        Assert.Throws<ArgumentNullException>(
            "bitmap",
            () => control.DrawToBitmap(null!, new Rectangle(-1, -1, 0, 0)));

        Assert.False(control.IsHandleCreated);
    }

    private static Bitmap CreateMarkedBitmap(int width, int height, PixelFormat pixelFormat = PixelFormat.Format32bppArgb)
    {
        Bitmap bitmap = new(width, height, pixelFormat);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(s_marker);

        return bitmap;
    }

    private static void AssertPixel(Bitmap bitmap, int x, int y, Color expected)
        => Assert.Equal(expected.ToArgb(), bitmap.GetPixel(x, y).ToArgb());

    private static int CountPixels(Bitmap bitmap, Color color)
    {
        int argb = color.ToArgb();
        int count = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() == argb)
                {
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>
    ///  A panel that records the <c>WM_PRINT</c> requests it receives and can fill the print surface with
    ///  an opaque seed color before printing, so every copied pixel differs from the destination's.
    /// </summary>
    private sealed class PrintRecordingPanel : Panel
    {
        public Color? SeedColor { get; init; }

        public int PrintCount { get; private set; }

        public uint PrintFlags { get; private set; }

        protected override void WndProc(ref Message m)
        {
            if (m.MsgInternal == PInvokeCore.WM_PRINT)
            {
                PrintCount++;
                PrintFlags = (uint)(nint)m.LParamInternal;
                if (SeedColor is { } seedColor)
                {
                    using Graphics graphics = Graphics.FromHdc((nint)m.WParamInternal);
                    graphics.Clear(seedColor);
                }
            }

            base.WndProc(ref m);
        }
    }
}
