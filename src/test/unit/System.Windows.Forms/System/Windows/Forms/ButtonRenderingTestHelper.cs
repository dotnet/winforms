// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms.VisualStyles;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Pixel helpers for the button, check box and radio button renderer tests.
/// </summary>
internal static class ButtonRenderingTestHelper
{
    /// <summary>
    ///  Background color that no renderer part or system color is expected to produce.
    /// </summary>
    public static Color Sentinel { get; } = Color.FromArgb(255, 255, 0, 255);

    public static Size ClassicGlyphSize { get; } = new(13, 13);

    public static Bitmap CreateSentinelBitmap(int width, int height)
    {
        Bitmap bitmap = new(width, height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Sentinel);
        return bitmap;
    }

    public static Bitmap CreateSolidImage(int width, int height, Color color)
    {
        Bitmap image = new(width, height);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.Clear(color);
        return image;
    }

    /// <summary>
    ///  Draws onto a new sentinel-filled bitmap and returns it.
    /// </summary>
    public static Bitmap Render(int width, int height, Action<Graphics> draw)
    {
        Bitmap bitmap = CreateSentinelBitmap(width, height);
        try
        {
            using Graphics graphics = Graphics.FromImage(bitmap);
            draw(graphics);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    public static List<Point> GetChangedPixels(Bitmap bitmap)
    {
        List<Point> changed = [];
        int sentinel = Sentinel.ToArgb();
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() != sentinel)
                {
                    changed.Add(new(x, y));
                }
            }
        }

        return changed;
    }

    public static List<Point> GetDifferentPixels(Bitmap first, Bitmap second)
    {
        first.Size.Should().Be(second.Size);

        List<Point> different = [];
        for (int y = 0; y < first.Height; y++)
        {
            for (int x = 0; x < first.Width; x++)
            {
                if (first.GetPixel(x, y).ToArgb() != second.GetPixel(x, y).ToArgb())
                {
                    different.Add(new(x, y));
                }
            }
        }

        return different;
    }

    public static bool IsOnPerimeter(Point point, Rectangle rectangle) =>
        rectangle.Contains(point)
            && (point.X == rectangle.Left
                || point.X == rectangle.Right - 1
                || point.Y == rectangle.Top
                || point.Y == rectangle.Bottom - 1);

    /// <summary>
    ///  Asserts that drawing changed at least one pixel inside <paramref name="bounds"/> and none outside it.
    /// </summary>
    public static void AssertPaintedOnlyWithin(Bitmap bitmap, Rectangle bounds)
    {
        List<Point> changed = GetChangedPixels(bitmap);
        changed.Should().NotBeEmpty();
        changed.Should().OnlyContain(point => bounds.Contains(point));
    }

    /// <summary>
    ///  Colors of the four quadrants of <see cref="CreateQuadrantImage(int)"/>: top left, top right,
    ///  bottom left and bottom right.
    /// </summary>
    public static Color[] QuadrantColors { get; } =
    [
        Color.FromArgb(255, 200, 0, 0),
        Color.FromArgb(255, 0, 160, 0),
        Color.FromArgb(255, 0, 0, 200),
        Color.FromArgb(255, 200, 200, 0)
    ];

    /// <summary>
    ///  Creates a square image whose four quadrants have the distinct <see cref="QuadrantColors"/>, so a scaled
    ///  draw can be told apart from a cropped one.
    /// </summary>
    public static Bitmap CreateQuadrantImage(int size)
    {
        Bitmap image = new(size, size);
        using Graphics graphics = Graphics.FromImage(image);
        int half = size / 2;
        for (int i = 0; i < 4; i++)
        {
            using SolidBrush brush = new(QuadrantColors[i]);
            graphics.FillRectangle(brush, (i % 2) * half, (i / 2) * half, half, half);
        }

        return image;
    }

    /// <summary>
    ///  Asserts that a <see cref="CreateQuadrantImage(int)"/> image was scaled into <paramref name="imageBounds"/>
    ///  (the center of each destination quadrant has that quadrant's color), and that compared with
    ///  <paramref name="baseline"/> (the same call with a fully transparent image) no pixel outside
    ///  <paramref name="imageBounds"/> changed. <paramref name="baseline"/> must also match
    ///  <paramref name="withoutImage"/>, drawn independently by the overload that takes no image, so the image
    ///  overload still draws the background or glyph exactly where that overload does.
    /// </summary>
    public static void AssertImageDrawn(Bitmap bitmap, Bitmap baseline, Bitmap withoutImage, Rectangle imageBounds)
    {
        GetDifferentPixels(withoutImage, baseline).Should().BeEmpty();
        GetChangedPixels(withoutImage).Should().NotBeEmpty();

        int quarterWidth = imageBounds.Width / 4;
        int quarterHeight = imageBounds.Height / 4;
        for (int i = 0; i < 4; i++)
        {
            int x = imageBounds.Left + quarterWidth * (1 + (i % 2) * 2);
            int y = imageBounds.Top + quarterHeight * (1 + (i / 2) * 2);
            bitmap.GetPixel(x, y).ToArgb().Should().Be(QuadrantColors[i].ToArgb(), $"pixel ({x}, {y}) is in image quadrant {i}");
        }

        List<Point> different = GetDifferentPixels(baseline, bitmap);
        different.Should().NotBeEmpty();
        different.Should().OnlyContain(point => imageBounds.Contains(point));
    }

    /// <summary>
    ///  Asserts that the pixels a focus rectangle changed lie only on the perimeter of
    ///  <paramref name="rectangle"/> and reach each of its four edges away from the corners.
    /// </summary>
    public static void AssertFocusRectangle(List<Point> different, Rectangle rectangle)
    {
        int left = rectangle.Left;
        int right = rectangle.Right - 1;
        int top = rectangle.Top;
        int bottom = rectangle.Bottom - 1;

        different.Should().OnlyContain(point => IsOnPerimeter(point, rectangle));
        different.Should().Contain(point => point.X == left && point.Y > top && point.Y < bottom, "the left edge is drawn");
        different.Should().Contain(point => point.X == right && point.Y > top && point.Y < bottom, "the right edge is drawn");
        different.Should().Contain(point => point.Y == top && point.X > left && point.X < right, "the top edge is drawn");
        different.Should().Contain(point => point.Y == bottom && point.X > left && point.X < right, "the bottom edge is drawn");
    }

    /// <summary>
    ///  Returns the glyph size the renderer is expected to report for <paramref name="element"/>, or
    ///  <see langword="null"/> when the renderer is forced to use visual styles that are not available.
    /// </summary>
    public static Size? GetExpectedGlyphSize(Graphics graphics, VisualStyleElement element, bool renderMatchingApplicationState)
    {
        bool useVisualStyles = !renderMatchingApplicationState || Application.RenderWithVisualStyles;
        if (!useVisualStyles)
        {
            return ClassicGlyphSize;
        }

        if (!VisualStyleRenderer.IsSupported)
        {
            return null;
        }

        return new VisualStyleRenderer(element).GetPartSize(graphics, ThemeSizeType.Draw);
    }

    /// <summary>
    ///  Asserts that a renderer call left the caller's <see cref="Graphics"/>, <see cref="Font"/> and
    ///  <see cref="Image"/> usable and the graphics state unchanged.
    /// </summary>
    public static void AssertResourcesNotOwned(Action<Graphics, Font, Image> draw)
    {
        using Bitmap bitmap = CreateSentinelBitmap(120, 60);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Font font = new("Arial", 9);
        using Bitmap image = CreateSolidImage(8, 8, Color.Blue);

        // A clip with a hole would be lost if a renderer replaced the clip with its bounding rectangle.
        graphics.TranslateTransform(2, 3);
        graphics.SetClip(new Rectangle(0, 0, 100, 50));
        graphics.ExcludeClip(new Rectangle(50, 20, 10, 10));
        using Matrix transformBefore = graphics.Transform;
        float[] expectedTransform = transformBefore.Elements;
        using Region clipBefore = graphics.Clip;
        int expectedFontHeight = font.Height;

        draw(graphics, font, image);

        using Matrix transformAfter = graphics.Transform;
        transformAfter.Elements.Should().Equal(expectedTransform);
        using Region clipAfter = graphics.Clip;
        clipAfter.Equals(clipBefore, graphics).Should().BeTrue();

        // The renderer must have released any device context it acquired from the caller's Graphics.
        IntPtr hdc = graphics.GetHdc();
        graphics.ReleaseHdc(hdc);
        graphics.FillRectangle(Brushes.Black, 0, 0, 1, 1);

        font.Height.Should().Be(expectedFontHeight);
        font.Name.Should().Be("Arial");
        image.Size.Should().Be(new Size(8, 8));
        image.GetPixel(4, 4).ToArgb().Should().Be(Color.Blue.ToArgb());
    }
}
