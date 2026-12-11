// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Tests;

public class Graphics_PathRegionTests
{
    private static readonly int s_red = Color.Red.ToArgb();
    private const int Transparent = 0;

    // FillPath rejects null operands with the matching parameter name before touching native state.
    [Fact]
    public void FillPath_NullOperand_ThrowsArgumentNullException()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush brush = new(Color.Red);
        using GraphicsPath path = new();

        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillPath(null!, path));
        AssertExtensions.Throws<ArgumentNullException>("path", () => graphics.FillPath(brush, null!));
    }

    // A disposed brush has no native handle, which GDI+ reports as an invalid parameter.
    [Fact]
    public void FillPath_DisposedBrush_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using GraphicsPath path = new();
        path.AddRectangle(new Rectangle(2, 2, 10, 10));
        SolidBrush brush = new(Color.Red);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPath(brush, path));
        VerifyEmpty(bitmap);
    }

    // A disposed path has no native handle, which GDI+ reports as an invalid parameter.
    [Fact]
    public void FillPath_DisposedPath_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush brush = new(Color.Red);
        GraphicsPath path = new();
        path.AddRectangle(new Rectangle(2, 2, 10, 10));
        path.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPath(brush, path));
        VerifyEmpty(bitmap);
    }

    // While the device context is checked out, GDI+ reports the graphics as busy.
    [Fact]
    public void FillPath_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush brush = new(Color.Red);
        using GraphicsPath path = new();
        path.AddRectangle(new Rectangle(2, 2, 10, 10));
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.FillPath(brush, path));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    // A disposed graphics has no native handle, which GDI+ reports as an invalid parameter.
    [Fact]
    public void FillPath_DisposedGraphics_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(20, 20);
        using SolidBrush brush = new(Color.Red);
        using GraphicsPath path = new();
        path.AddRectangle(new Rectangle(2, 2, 10, 10));
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillPath(brush, path));
    }

    // FillRegion rejects null operands with the matching parameter name before touching native state.
    [Fact]
    public void FillRegion_NullOperand_ThrowsArgumentNullException()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush brush = new(Color.Red);
        using Region region = new(new Rectangle(2, 2, 10, 10));

        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillRegion(null!, region));
        AssertExtensions.Throws<ArgumentNullException>("region", () => graphics.FillRegion(brush, null!));
    }

    // A disposed brush has no native handle, which GDI+ reports as an invalid parameter.
    [Fact]
    public void FillRegion_DisposedBrush_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Region region = new(new Rectangle(2, 2, 10, 10));
        SolidBrush brush = new(Color.Red);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillRegion(brush, region));
        VerifyEmpty(bitmap);
    }

    // A disposed region has no native handle, which GDI+ reports as an invalid parameter.
    [Fact]
    public void FillRegion_DisposedRegion_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush brush = new(Color.Red);
        Region region = new(new Rectangle(2, 2, 10, 10));
        region.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillRegion(brush, region));
        VerifyEmpty(bitmap);
    }

    // While the device context is checked out, GDI+ reports the graphics as busy.
    [Fact]
    public void FillRegion_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using SolidBrush brush = new(Color.Red);
        using Region region = new(new Rectangle(2, 2, 10, 10));
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.FillRegion(brush, region));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    // A disposed graphics has no native handle, which GDI+ reports as an invalid parameter.
    [Fact]
    public void FillRegion_DisposedGraphics_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(20, 20);
        using SolidBrush brush = new(Color.Red);
        using Region region = new(new Rectangle(2, 2, 10, 10));
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillRegion(brush, region));
    }

    // Two nested rectangles with the same orientation leave a hole under the alternate rule
    // but are filled solid under the winding rule. The path's own fill mode is not changed.
    [Theory]
    [InlineData(FillMode.Alternate, false)]
    [InlineData(FillMode.Winding, true)]
    public void FillPath_NestedFigures_HonorsPathFillMode(FillMode fillMode, bool centerFilled)
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using SolidBrush brush = new(Color.Red);
        using GraphicsPath path = new(fillMode);
        path.AddRectangle(new Rectangle(2, 2, 16, 16));
        path.AddRectangle(new Rectangle(7, 7, 6, 6));

        graphics.FillPath(brush, path);

        Assert.Equal(s_red, PixelAt(bitmap, 4, 4));
        Assert.Equal(s_red, PixelAt(bitmap, 15, 15));
        Assert.Equal(centerFilled ? s_red : Transparent, PixelAt(bitmap, 10, 10));
        Assert.Equal(Transparent, PixelAt(bitmap, 0, 0));
        Assert.Equal(Transparent, PixelAt(bitmap, 19, 19));
        Assert.Equal(fillMode, path.FillMode);
    }

    // An open figure is implicitly closed for filling, but the caller's path keeps its open figure.
    [Fact]
    public void FillPath_OpenFigure_FillsImplicitlyClosedShapeWithoutClosingPath()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using SolidBrush brush = new(Color.Red);
        using GraphicsPath path = new();
        path.AddLines(new Point[] { new(2, 2), new(18, 2), new(2, 18) });
        byte[] typesBefore = path.PathTypes;

        graphics.FillPath(brush, path);

        Assert.Equal(s_red, PixelAt(bitmap, 5, 5));
        Assert.Equal(Transparent, PixelAt(bitmap, 15, 15));
        Assert.Equal(typesBefore, path.PathTypes);
        Assert.Equal(0, path.PathTypes[^1] & (byte)PathPointType.CloseSubpath);
    }

    // Unlike filling, stroking an open figure draws only its explicit segments, without a closing edge,
    // and leaves the caller's path figure and fill mode unchanged.
    [Fact]
    public void DrawPath_OpenFigure_DoesNotStrokeClosingEdge()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using Pen pen = new(Color.Red, 3);
        using GraphicsPath path = new(FillMode.Winding);
        path.AddLines(new Point[] { new(2, 2), new(18, 2), new(2, 18) });
        byte[] typesBefore = path.PathTypes;

        graphics.DrawPath(pen, path);

        Assert.Equal(s_red, PixelAt(bitmap, 10, 2));
        Assert.Equal(s_red, PixelAt(bitmap, 10, 10));
        Assert.Equal(Transparent, PixelAt(bitmap, 2, 10));
        Assert.Equal(Transparent, PixelAt(bitmap, 5, 5));
        Assert.Equal(typesBefore, path.PathTypes);
        Assert.Equal(FillMode.Winding, path.FillMode);
    }

    // DrawPath strokes only the outline of a closed figure and leaves its interior untouched.
    [Fact]
    public void DrawPath_ClosedFigure_DrawsOutlineOnly()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using Pen pen = new(Color.Red, 3);
        using GraphicsPath path = new();
        path.AddRectangle(new Rectangle(4, 4, 12, 12));

        graphics.DrawPath(pen, path);

        Assert.Equal(s_red, PixelAt(bitmap, 4, 10));
        Assert.Equal(s_red, PixelAt(bitmap, 16, 10));
        Assert.Equal(s_red, PixelAt(bitmap, 10, 4));
        Assert.Equal(s_red, PixelAt(bitmap, 10, 16));
        Assert.Equal(Transparent, PixelAt(bitmap, 10, 10));
        Assert.Equal(Transparent, PixelAt(bitmap, 0, 0));
    }

    // Drawing and filling an empty path is a no-op rather than an error.
    [Fact]
    public void DrawPathAndFillPath_EmptyPath_DrawsNothing()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using Pen pen = new(Color.Red, 3);
        using SolidBrush brush = new(Color.Red);
        using GraphicsPath path = new();

        graphics.DrawPath(pen, path);
        graphics.FillPath(brush, path);

        VerifyEmpty(bitmap);
        Assert.Equal(0, path.PointCount);
    }

    // FillRegion fills exactly the region's area, including holes made by combining regions,
    // and leaves the caller's region, hole included, unchanged.
    [Fact]
    public void FillRegion_RegionWithHole_FillsOnlyRegionArea()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using SolidBrush brush = new(Color.Red);
        using Region region = new(new Rectangle(2, 2, 16, 16));
        using Matrix identity = new();
        region.Exclude(new Rectangle(7, 7, 6, 6));
        RectangleF[] scansBefore = region.GetRegionScans(identity);

        graphics.FillRegion(brush, region);

        Assert.Equal(s_red, PixelAt(bitmap, 2, 2));
        Assert.Equal(s_red, PixelAt(bitmap, 17, 17));
        Assert.Equal(s_red, PixelAt(bitmap, 6, 10));
        Assert.Equal(Transparent, PixelAt(bitmap, 7, 7));
        Assert.Equal(Transparent, PixelAt(bitmap, 12, 12));
        Assert.Equal(Transparent, PixelAt(bitmap, 1, 1));
        Assert.Equal(Transparent, PixelAt(bitmap, 18, 18));
        Assert.Equal(scansBefore, region.GetRegionScans(identity));
        region.IsVisible(10, 10).Should().BeFalse();
    }

    // An infinite region covers the whole surface, while an empty region draws nothing.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FillRegion_InfiniteOrEmptyRegion_FillsWholeSurfaceOrNothing(bool infinite)
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using SolidBrush brush = new(Color.Red);
        using Region region = new();
        if (!infinite)
        {
            region.MakeEmpty();
        }

        graphics.FillRegion(brush, region);

        int expected = infinite ? s_red : Transparent;
        Assert.Equal(expected, PixelAt(bitmap, 0, 0));
        Assert.Equal(expected, PixelAt(bitmap, 19, 19));
        Assert.Equal(expected, PixelAt(bitmap, 10, 10));
        Assert.Equal(infinite, region.IsInfinite(graphics));
        Assert.Equal(!infinite, region.IsEmpty(graphics));
    }

    // The graphics world transform moves the rendered path, but the caller's path points stay unchanged.
    [Fact]
    public void FillPath_WorldTransform_TransformsOutputWithoutChangingPath()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using SolidBrush brush = new(Color.Red);
        using GraphicsPath path = new();
        path.AddRectangle(new Rectangle(1, 1, 6, 6));
        PointF[] pointsBefore = path.PathPoints;
        graphics.TranslateTransform(10, 0);

        graphics.FillPath(brush, path);

        Assert.Equal(s_red, PixelAt(bitmap, 14, 4));
        Assert.Equal(Transparent, PixelAt(bitmap, 4, 4));
        Assert.Equal(pointsBefore, path.PathPoints);
    }

    // The graphics world transform moves the stroked path, but the caller's path points stay unchanged.
    [Fact]
    public void DrawPath_WorldTransform_TransformsOutputWithoutChangingPath()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using Pen pen = new(Color.Red, 3);
        using GraphicsPath path = new();
        path.AddRectangle(new Rectangle(2, 2, 6, 6));
        PointF[] pointsBefore = path.PathPoints;
        graphics.TranslateTransform(10, 0);

        graphics.DrawPath(pen, path);

        Assert.Equal(s_red, PixelAt(bitmap, 12, 5));
        Assert.Equal(Transparent, PixelAt(bitmap, 2, 5));
        Assert.Equal(Transparent, PixelAt(bitmap, 15, 5));
        Assert.Equal(pointsBefore, path.PathPoints);
    }

    // The graphics world transform scales the filled region, but the caller's region is unchanged.
    [Fact]
    public void FillRegion_WorldTransform_TransformsOutputWithoutChangingRegion()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using SolidBrush brush = new(Color.Red);
        using Region region = new(new Rectangle(1, 1, 4, 4));
        using Matrix identity = new();
        graphics.ScaleTransform(3, 3);

        graphics.FillRegion(brush, region);

        Assert.Equal(s_red, PixelAt(bitmap, 4, 4));
        Assert.Equal(s_red, PixelAt(bitmap, 13, 13));
        Assert.Equal(Transparent, PixelAt(bitmap, 1, 1));
        Assert.Equal(Transparent, PixelAt(bitmap, 16, 16));
        Assert.Equal([new RectangleF(1, 1, 4, 4)], region.GetRegionScans(identity));
    }

    // The graphics clip, including a hole excluded from it, limits filled path output and is not changed by the fill.
    [Fact]
    public void FillPath_Clip_LimitsOutputToClip()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using SolidBrush brush = new(Color.Red);
        using GraphicsPath path = new();
        path.AddRectangle(new Rectangle(2, 2, 16, 16));
        graphics.SetClip(new Rectangle(0, 0, 10, 20));
        graphics.ExcludeClip(new Rectangle(4, 12, 4, 4));

        graphics.FillPath(brush, path);

        Assert.Equal(s_red, PixelAt(bitmap, 5, 10));
        Assert.Equal(s_red, PixelAt(bitmap, 9, 10));
        Assert.Equal(s_red, PixelAt(bitmap, 3, 13));
        Assert.Equal(Transparent, PixelAt(bitmap, 5, 13));
        Assert.Equal(Transparent, PixelAt(bitmap, 10, 10));
        Assert.Equal(Transparent, PixelAt(bitmap, 15, 10));
        Assert.Equal(new RectangleF(0, 0, 10, 20), graphics.ClipBounds);
        graphics.IsVisible(5, 13).Should().BeFalse();
        graphics.IsVisible(3, 13).Should().BeTrue();
    }

    // The graphics clip, including a band excluded from it, limits stroked path output and is not changed by the draw.
    [Fact]
    public void DrawPath_Clip_LimitsOutputToClip()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using Pen pen = new(Color.Red, 3);
        using GraphicsPath path = new();
        path.AddRectangle(new Rectangle(3, 3, 14, 14));
        graphics.SetClip(new Rectangle(0, 0, 10, 20));
        graphics.ExcludeClip(new Rectangle(0, 12, 10, 4));

        graphics.DrawPath(pen, path);

        Assert.Equal(s_red, PixelAt(bitmap, 3, 10));
        Assert.Equal(s_red, PixelAt(bitmap, 3, 16));
        Assert.Equal(Transparent, PixelAt(bitmap, 3, 13));
        Assert.Equal(s_red, PixelAt(bitmap, 6, 3));
        Assert.Equal(Transparent, PixelAt(bitmap, 17, 10));
        Assert.Equal(Transparent, PixelAt(bitmap, 14, 3));
        Assert.Equal(new RectangleF(0, 0, 10, 20), graphics.ClipBounds);
        graphics.IsVisible(3, 13).Should().BeFalse();
        graphics.IsVisible(3, 16).Should().BeTrue();
    }

    // The graphics clip, including a hole excluded from it, intersects the filled region,
    // and neither the clip nor the region is changed.
    [Fact]
    public void FillRegion_Clip_FillsIntersectionOfRegionAndClip()
    {
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = CreateGraphics(bitmap);
        using SolidBrush brush = new(Color.Red);
        using Region region = new(new Rectangle(2, 2, 16, 16));
        using Matrix identity = new();
        graphics.SetClip(new Rectangle(0, 0, 10, 20));
        graphics.ExcludeClip(new Rectangle(4, 12, 4, 4));

        graphics.FillRegion(brush, region);

        Assert.Equal(s_red, PixelAt(bitmap, 5, 10));
        Assert.Equal(s_red, PixelAt(bitmap, 9, 10));
        Assert.Equal(s_red, PixelAt(bitmap, 3, 13));
        Assert.Equal(Transparent, PixelAt(bitmap, 5, 13));
        Assert.Equal(Transparent, PixelAt(bitmap, 10, 10));
        Assert.Equal(Transparent, PixelAt(bitmap, 1, 10));
        Assert.Equal(new RectangleF(0, 0, 10, 20), graphics.ClipBounds);
        graphics.IsVisible(5, 13).Should().BeFalse();
        graphics.IsVisible(3, 13).Should().BeTrue();
        Assert.Equal([new RectangleF(2, 2, 16, 16)], region.GetRegionScans(identity));
    }

    // The caller keeps ownership of the path whether it is stroked or filled: it survives disposal
    // of the graphics that used it, can be reused on another graphics, and disposing it while that
    // graphics is still alive neither affects drawn pixels nor prevents the graphics from drawing again.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawPathOrFillPath_PathOwnership_IsIndependentOfGraphics(bool fill)
    {
        using Bitmap first = new(20, 20);
        using Bitmap second = new(20, 20);
        using Pen pen = new(Color.Red, 3);
        using SolidBrush brush = new(Color.Red);
        using GraphicsPath path = new();
        path.AddRectangle(new Rectangle(4, 4, 12, 12));
        PointF[] pointsBefore = path.PathPoints;

        using (Graphics graphics = CreateGraphics(first))
        {
            Render(graphics);
        }

        Assert.Equal(pointsBefore, path.PathPoints);

        using (Graphics graphics = CreateGraphics(second))
        {
            Render(graphics);
            Assert.Equal(pointsBefore, path.PathPoints);
            path.Dispose();

            graphics.FillRectangle(brush, new Rectangle(0, 18, 2, 2));
        }

        int expectedInterior = fill ? s_red : Transparent;
        foreach (Bitmap bitmap in new[] { first, second })
        {
            Assert.Equal(s_red, PixelAt(bitmap, 5, 10));
            Assert.Equal(expectedInterior, PixelAt(bitmap, 10, 10));
            Assert.Equal(Transparent, PixelAt(bitmap, 1, 1));
        }

        Assert.Equal(s_red, PixelAt(second, 1, 19));

        void Render(Graphics graphics)
        {
            if (fill)
            {
                graphics.FillPath(brush, path);
            }
            else
            {
                graphics.DrawPath(pen, path);
            }
        }
    }

    // The caller keeps ownership of the region: it survives disposal of the graphics that used it,
    // can be reused on another graphics, and disposing it while that graphics is still alive
    // neither affects filled pixels nor prevents the graphics from drawing again.
    [Fact]
    public void FillRegion_RegionOwnership_IsIndependentOfGraphics()
    {
        using Bitmap first = new(20, 20);
        using Bitmap second = new(20, 20);
        using SolidBrush brush = new(Color.Red);
        using Matrix identity = new();
        using Region region = new(new Rectangle(4, 4, 12, 12));

        using (Graphics graphics = CreateGraphics(first))
        {
            graphics.FillRegion(brush, region);
        }

        Assert.Equal([new RectangleF(4, 4, 12, 12)], region.GetRegionScans(identity));

        using (Graphics graphics = CreateGraphics(second))
        {
            graphics.FillRegion(brush, region);
            Assert.Equal([new RectangleF(4, 4, 12, 12)], region.GetRegionScans(identity));
            region.Dispose();

            graphics.FillRectangle(brush, new Rectangle(0, 18, 2, 2));
        }

        Assert.Equal(s_red, PixelAt(first, 10, 10));
        Assert.Equal(s_red, PixelAt(second, 10, 10));
        Assert.Equal(s_red, PixelAt(second, 1, 19));
        Assert.Equal(Transparent, PixelAt(second, 2, 2));
    }

    private static Graphics CreateGraphics(Bitmap bitmap)
    {
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.SmoothingMode = SmoothingMode.None;
        return graphics;
    }

    private static int PixelAt(Bitmap bitmap, int x, int y) => bitmap.GetPixel(x, y).ToArgb();

    private static void VerifyEmpty(Bitmap bitmap)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Assert.Equal(Transparent, PixelAt(bitmap, x, y));
            }
        }
    }
}
