// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;
using System.Drawing.Imaging;
using Moq;

namespace System.Windows.Forms.Tests;

public class DrawToolTipEventArgsTests
{
    public static IEnumerable<TheoryDataRow<IWin32Window, Control, Rectangle, string, Color, Color, Font>> Ctor_Graphics_IWin32Window_Control_Rectangle_String_Color_Color_Font_TestData()
    {
        yield return new(null, null, Rectangle.Empty, null, Color.Empty, Color.Empty, null);
        yield return new(new Mock<IWin32Window>(MockBehavior.Strict).Object, new Button(), new Rectangle(1, 2, 3, 4), "", Color.Red, Color.Blue, SystemFonts.DefaultFont);
        yield return new(new Mock<IWin32Window>(MockBehavior.Strict).Object, new Button(), new Rectangle(-1, -2, -3, -4), "toolTipText", Color.Red, Color.Blue, SystemFonts.DefaultFont);
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_Graphics_IWin32Window_Control_Rectangle_String_Color_Color_Font_TestData))]
    public void Ctor_Graphics_IWin32Window_Control_Rectangle_String_Color_Color_Font(IWin32Window associatedWindow, Control associatedControl, Rectangle bounds, string toolTipText, Color backColor, Color foreColor, Font font)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        DrawToolTipEventArgs e = new(graphics, associatedWindow, associatedControl, bounds, toolTipText, backColor, foreColor, font);
        Assert.Same(graphics, e.Graphics);
        Assert.Same(associatedWindow, e.AssociatedWindow);
        Assert.Same(associatedControl, e.AssociatedControl);
        Assert.Equal(bounds, e.Bounds);
        Assert.Equal(toolTipText, e.ToolTipText);
        Assert.Same(font, e.Font);
    }

    public static IEnumerable<TheoryDataRow<IWin32Window, Control, Rectangle, string, Color, Color, Font>> Draw_TestData()
    {
        yield return new(null, null, new Rectangle(-1, -2, -3, -4), null, Color.Empty, Color.Empty, null);
        yield return new(null, null, new Rectangle(-1, -2, -3, -4), string.Empty, Color.Empty, Color.Empty, null);
        yield return new(null, null, new Rectangle(-1, -2, -3, -4), "tooltipText", Color.Empty, Color.Empty, null);
        yield return new(new SubWin32Window(), new Button(), new Rectangle(1, 2, 3, 4), null, Color.Red, Color.Blue, SystemFonts.DefaultFont);
        yield return new(new SubWin32Window(), new Button(), new Rectangle(1, 2, 3, 4), string.Empty, Color.Red, Color.Blue, SystemFonts.DefaultFont);
        yield return new(new SubWin32Window(), new Button(), new Rectangle(1, 2, 3, 4), "tooltipText", Color.Red, Color.Blue, SystemFonts.DefaultFont);
    }

    [WinFormsTheory]
    [MemberData(nameof(Draw_TestData))]
    public void DrawBackground_Invoke_Success(IWin32Window associatedWindow, Control associatedControl, Rectangle bounds, string toolTipText, Color backColor, Color foreColor, Font font)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        DrawToolTipEventArgs e = new(graphics, associatedWindow, associatedControl, bounds, toolTipText, backColor, foreColor, font);
        e.DrawBackground();
    }

    [WinFormsTheory]
    [MemberData(nameof(Draw_TestData))]
    public void DrawText_Invoke_Success(IWin32Window associatedWindow, Control associatedControl, Rectangle bounds, string toolTipText, Color backColor, Color foreColor, Font font)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        DrawToolTipEventArgs e = new(graphics, associatedWindow, associatedControl, bounds, toolTipText, backColor, foreColor, font);
        e.DrawText();
    }

    [WinFormsTheory]
    [MemberData(nameof(Draw_TestData))]
    public void DrawText_InvokeTextFormatFlags_Success(IWin32Window associatedWindow, Control associatedControl, Rectangle bounds, string toolTipText, Color backColor, Color foreColor, Font font)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        DrawToolTipEventArgs e = new(graphics, associatedWindow, associatedControl, bounds, toolTipText, backColor, foreColor, font);
        e.DrawText(TextFormatFlags.Bottom);
    }

    [WinFormsTheory]
    [MemberData(nameof(Draw_TestData))]
    public void DrawBorder_Invoke_Success(IWin32Window associatedWindow, Control associatedControl, Rectangle bounds, string toolTipText, Color backColor, Color foreColor, Font font)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        DrawToolTipEventArgs e = new(graphics, associatedWindow, associatedControl, bounds, toolTipText, backColor, foreColor, font);
        e.DrawBorder();
    }

    [Fact]
    public void Ctor_NullGraphics_ThrowsArgumentNullException()
    {
        // The event data cannot be created without the surface the handler is supposed to paint on.
        Assert.Throws<ArgumentNullException>(
            "graphics",
            () => new DrawToolTipEventArgs(null, null, null, new Rectangle(1, 2, 3, 4), "text", Color.Red, Color.Blue, null));
    }

    public static IEnumerable<TheoryDataRow<Rectangle, Color>> DrawBackground_Bounds_TestData()
    {
        yield return new(new Rectangle(2, 3, 4, 5), Color.Red);
        yield return new(new Rectangle(-2, -3, 5, 6), Color.Blue);
        yield return new(new Rectangle(7, 6, 10, 10), Color.Lime);
        yield return new(new Rectangle(1, 1, 0, 4), Color.Red);
    }

    [Theory]
    [MemberData(nameof(DrawBackground_Bounds_TestData))]
    public void DrawBackground_Invoke_FillsOnlyBoundsWithBackColor(Rectangle bounds, Color backColor)
    {
        // Painting the background fills exactly the supplied bounds (clipped to the surface) with the
        // supplied back color and leaves the rest of the caller's surface untouched.
        using Bitmap image = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.Clear(Color.White);
        DrawToolTipEventArgs e = new(graphics, null, null, bounds, "text", backColor, Color.Black, null);

        e.DrawBackground();
        graphics.Flush();

        AssertPixels(image, (x, y) => bounds.Contains(x, y) ? backColor : Color.White);
    }

    [Fact]
    public void DrawBackground_TranslatedGraphics_PaintsThroughSuppliedGraphicsState()
    {
        // The helper draws with the caller's Graphics as-is, so a transform the caller applied moves the output.
        using Bitmap image = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.Clear(Color.White);
        graphics.TranslateTransform(3, 2);
        DrawToolTipEventArgs e = new(graphics, null, null, new Rectangle(1, 1, 2, 2), "text", Color.Red, Color.Black, null);

        e.DrawBackground();
        graphics.Flush();

        Rectangle painted = new(4, 3, 2, 2);
        AssertPixels(image, (x, y) => painted.Contains(x, y) ? Color.Red : Color.White);
    }

    public static IEnumerable<TheoryDataRow<string, Color>> DrawText_NothingToDraw_TestData()
    {
        yield return new(null, Color.Red);
        yield return new(string.Empty, Color.Red);
        yield return new("text", Color.Transparent);
    }

    [Theory]
    [MemberData(nameof(DrawText_NothingToDraw_TestData))]
    public void DrawText_NothingToDraw_LeavesSurfaceUnchanged(string toolTipText, Color foreColor)
    {
        // Without text, or with a transparent fore color, both text helpers return without touching the
        // surface. The owner holds the device context during the calls, so any attempt to use the
        // Graphics would fail, and afterwards the Graphics is still free for further drawing.
        using Bitmap image = new(10, 10, PixelFormat.Format24bppRgb);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.Clear(Color.White);
        DrawToolTipEventArgs e = new(graphics, null, null, new Rectangle(0, 0, 10, 10), toolTipText, Color.Blue, foreColor, null);

        IntPtr hdc = graphics.GetHdc();
        try
        {
            e.DrawText();
            e.DrawText(TextFormatFlags.Left);
        }
        finally
        {
            graphics.ReleaseHdc(hdc);
        }

        using (SolidBrush brush = new(Color.Lime))
        {
            graphics.FillRectangle(brush, 0, 0, 1, 1);
        }

        graphics.Flush();
        AssertPixels(image, (x, y) => x == 0 && y == 0 ? Color.Lime : Color.White);
    }

    [Fact]
    public void DrawText_NoPaddingWithoutFont_PaintsForeColorOnlyInsideBounds()
    {
        // With no font the text is drawn with the supplied surface's own current font. The fore color
        // appears inside the bounds and nothing outside the bounds changes.
        using Bitmap image = new(40, 24, PixelFormat.Format24bppRgb);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.Clear(Color.White);
        Rectangle bounds = new(5, 4, 25, 14);
        DrawToolTipEventArgs e = new(graphics, null, null, bounds, "WWWW", Color.Blue, Color.Red, null);

        e.DrawText(TextFormatFlags.NoPadding);
        graphics.Flush();

        bool foundForeColor = false;
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                int argb = image.GetPixel(x, y).ToArgb();
                if (bounds.Contains(x, y))
                {
                    foundForeColor |= argb == Color.Red.ToArgb();
                }
                else
                {
                    Assert.Equal(Color.White.ToArgb(), argb);
                }
            }
        }

        Assert.True(foundForeColor);
    }

    [Fact]
    public void DrawBorder_Invoke_DrawsWindowFrameOnBoundsEdgeOnly()
    {
        // The border is a one pixel WindowFrame outline on the edge of the bounds; the inside and the
        // outside of the bounds keep the caller's content.
        Color frame = Color.FromArgb(255, SystemColors.WindowFrame);
        Color background = Color.FromArgb(255, 255 - frame.R, 255 - frame.G, 255 - frame.B);
        using Bitmap image = new(10, 10, PixelFormat.Format24bppRgb);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.Clear(background);
        Rectangle bounds = new(2, 3, 6, 5);
        DrawToolTipEventArgs e = new(graphics, null, null, bounds, "text", Color.Blue, Color.Red, null);

        e.DrawBorder();
        graphics.Flush();

        AssertPixels(image, (x, y) =>
            bounds.Contains(x, y) && (x == bounds.Left || x == bounds.Right - 1 || y == bounds.Top || y == bounds.Bottom - 1)
                ? frame
                : background);
    }

    [Fact]
    public void DrawHelpers_Invoke_ReturnBorrowedGraphicsToOwner()
    {
        // The drawing helpers only borrow the caller's Graphics: after each one, the owner can keep drawing
        // on the same Graphics and its device context is not left locked.
        using Bitmap image = new(40, 30, PixelFormat.Format24bppRgb);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.Clear(Color.White);
        DrawToolTipEventArgs e = new(graphics, null, null, new Rectangle(1, 1, 38, 28), "W", Color.Blue, Color.Red, null);

        e.DrawBackground();
        e.DrawText(TextFormatFlags.NoPadding);
        e.DrawBorder();

        Assert.Same(graphics, e.Graphics);
        IntPtr hdc = graphics.GetHdc();
        Assert.NotEqual(IntPtr.Zero, hdc);
        graphics.ReleaseHdc(hdc);

        using (SolidBrush brush = new(Color.Lime))
        {
            graphics.FillRectangle(brush, 0, 0, 1, 1);
        }

        graphics.Flush();
        Assert.Equal(Color.Lime.ToArgb(), image.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), image.GetPixel(35, 25).ToArgb());
        Assert.Equal(Color.FromArgb(255, SystemColors.WindowFrame).ToArgb(), image.GetPixel(20, 28).ToArgb());
    }

    [Fact]
    public void DrawBackground_AfterOwnerDisposesGraphics_ThrowsArgumentException()
    {
        // The event data does not own or keep alive the Graphics it exposes. Once the owner disposes it,
        // the same instance is still reported but can no longer be drawn on.
        using Bitmap image = new(10, 10, PixelFormat.Format32bppArgb);
        Graphics graphics = Graphics.FromImage(image);
        DrawToolTipEventArgs e = new(graphics, null, null, new Rectangle(1, 1, 5, 5), "text", Color.Red, Color.Black, null);

        graphics.Dispose();

        Assert.Same(graphics, e.Graphics);
        Assert.Throws<ArgumentException>(e.DrawBackground);
        Assert.Equal(0, image.GetPixel(2, 2).ToArgb());
    }

    private static void AssertPixels(Bitmap image, Func<int, int, Color> expected)
    {
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Assert.Equal(expected(x, y).ToArgb(), image.GetPixel(x, y).ToArgb());
            }
        }
    }

    private class SubWin32Window : IWin32Window
    {
        public IntPtr Handle { get; }
    }
}
