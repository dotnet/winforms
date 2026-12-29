// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Tests;

public class Graphics_ClipVisibilityTests
{
    private static readonly RectangleF s_infiniteClipBounds = new(-4194304, -4194304, 8388608, 8388608);

    // With no clip set, a point is visible only when it lands on one of the bitmap's pixels.
    // Fractional coordinates are rounded to the nearest pixel before the device test.
    [Theory]
    [InlineData(0f, 0f, true)]
    [InlineData(99f, 99f, true)]
    [InlineData(99f, 0f, true)]
    [InlineData(100f, 99f, false)]
    [InlineData(99f, 100f, false)]
    [InlineData(-1f, 0f, false)]
    [InlineData(0f, -1f, false)]
    [InlineData(99.4f, 99.4f, true)]
    [InlineData(99.6f, 99.6f, false)]
    [InlineData(-0.4f, -0.4f, true)]
    [InlineData(-0.6f, -0.6f, false)]
    [InlineData(500f, 500f, false)]
    [InlineData(float.NaN, 5f, false)]
    public void IsVisible_PointWithoutClip_ReturnsWhetherPointIsOnDevice(float x, float y, bool expected)
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);

        AssertPointVisibility(graphics, x, y, expected);
    }

    // With no clip set, a rectangle is visible when any part of its interior overlaps the bitmap.
    // Touching an edge, empty or negative sizes and rectangles that round off the device are not visible.
    // Rectangle edges round up rather than to the nearest pixel, so a left edge at 99.4 starts off the device
    // even though the point (99.4, 0) is visible, and a right edge at 0.4 still reaches the first pixel column.
    [Theory]
    [InlineData(0f, 0f, 100f, 100f, true)]
    [InlineData(-50f, -50f, 500f, 500f, true)]
    [InlineData(-10f, -10f, 10f, 10f, false)]
    [InlineData(-10f, -10f, 11f, 11f, true)]
    [InlineData(100f, 0f, 10f, 10f, false)]
    [InlineData(0f, 100f, 10f, 10f, false)]
    [InlineData(99f, 99f, 10f, 10f, true)]
    [InlineData(200f, 200f, 10f, 10f, false)]
    [InlineData(10f, 10f, 0f, 0f, false)]
    [InlineData(10f, 10f, -5f, -5f, false)]
    [InlineData(0f, 0f, 0.5f, 0.5f, true)]
    [InlineData(99.6f, 0f, 5f, 5f, false)]
    [InlineData(99.4f, 0f, 5f, 5f, false)]
    [InlineData(-5f, 10f, 5.4f, 2f, true)]
    [InlineData(-5f, 10f, 6f, 2f, true)]
    [InlineData(-5f, 10f, 2f, 6f, false)]
    [InlineData(float.NaN, 5f, 5f, 5f, false)]
    public void IsVisible_RectangleWithoutClip_ReturnsWhetherRectangleOverlapsDevice(float x, float y, float width, float height, bool expected)
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);

        AssertRectangleVisibility(graphics, x, y, width, height, expected);
    }

    // A rectangular clip includes its top-left edge and excludes its bottom-right edge for points.
    [Theory]
    [InlineData(9f, 9f, false)]
    [InlineData(10f, 10f, true)]
    [InlineData(29f, 29f, true)]
    [InlineData(30f, 30f, false)]
    [InlineData(29f, 30f, false)]
    [InlineData(50f, 50f, false)]
    public void IsVisible_PointWithRectangularClip_ReturnsWhetherPointIsInsideClip(float x, float y, bool expected)
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(new Rectangle(10, 10, 20, 20));

        AssertPointVisibility(graphics, x, y, expected);
    }

    // A rectangle is visible through a rectangular clip only when it overlaps the clip interior,
    // including when it fully contains the clip.
    [Theory]
    [InlineData(0f, 0f, 10f, 10f, false)]
    [InlineData(0f, 0f, 11f, 11f, true)]
    [InlineData(29f, 10f, 5f, 5f, true)]
    [InlineData(30f, 10f, 5f, 5f, false)]
    [InlineData(15f, 15f, 5f, 5f, true)]
    [InlineData(0f, 0f, 100f, 100f, true)]
    [InlineData(50f, 50f, 10f, 10f, false)]
    public void IsVisible_RectangleWithRectangularClip_ReturnsWhetherRectangleOverlapsClip(float x, float y, float width, float height, bool expected)
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(new Rectangle(10, 10, 20, 20));

        AssertRectangleVisibility(graphics, x, y, width, height, expected);
    }

    // A non-rectangular clip is tested against its actual shape, not its bounding box: a point or
    // rectangle inside the clip bounds but outside the triangle is not visible.
    [Fact]
    public void IsVisible_TriangularClip_UsesClipShapeNotBounds()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using GraphicsPath triangle = new();
        triangle.AddPolygon([new Point(0, 0), new Point(50, 0), new Point(0, 50)]);
        graphics.SetClip(triangle);

        graphics.IsClipEmpty.Should().BeFalse();
        graphics.IsVisibleClipEmpty.Should().BeFalse();
        graphics.VisibleClipBounds.Contains(40, 40).Should().BeTrue();
        AssertPointVisibility(graphics, 40, 40, expected: false);
        AssertPointVisibility(graphics, 5, 5, expected: true);
        AssertRectangleVisibility(graphics, 35, 35, 5, 5, expected: false);
        AssertRectangleVisibility(graphics, 2, 2, 5, 5, expected: true);
    }

    // The device-visible clip is the clip shape intersected with the device, not its bounding box: this
    // triangle's bounds overlap the bitmap, but the triangle itself lies entirely off the device.
    [Fact]
    public void ClipQueries_TriangularClipOffDevice_VisibleClipUsesShapeNotBounds()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using GraphicsPath triangle = new();
        triangle.AddPolygon([new Point(80, 130), new Point(130, 80), new Point(130, 130)]);
        graphics.SetClip(triangle);

        graphics.IsClipEmpty.Should().BeFalse();
        graphics.ClipBounds.IntersectsWith(new RectangleF(0, 0, 100, 100)).Should().BeTrue();
        graphics.IsVisibleClipEmpty.Should().BeTrue();
        Assert.Equal(RectangleF.Empty, graphics.VisibleClipBounds);
        AssertPointVisibility(graphics, 99, 99, expected: false);
        AssertRectangleVisibility(graphics, 80, 80, 20, 20, expected: false);
    }

    // When only part of the triangle is on the bitmap, the visible bounds enclose that part,
    // not the full overlap of the triangle's bounds and the bitmap.
    [Fact]
    public void ClipQueries_TriangularClipPartiallyOnDevice_VisibleBoundsEncloseVisibleShape()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using GraphicsPath triangle = new();
        triangle.AddPolygon([new Point(80, 110), new Point(110, 80), new Point(110, 110)]);
        graphics.SetClip(triangle);

        RectangleF overlappingBounds = RectangleF.Intersect(graphics.ClipBounds, new RectangleF(0, 0, 100, 100));
        Assert.Equal(new RectangleF(81, 81, 19, 19), overlappingBounds);
        graphics.IsVisibleClipEmpty.Should().BeFalse();
        Assert.Equal(new RectangleF(91, 91, 9, 9), graphics.VisibleClipBounds);
    }

    // The default clip is geometrically infinite, but only the device surface is visible:
    // a far point is inside the clip bounds yet not visible on the graphics.
    [Fact]
    public void ClipQueries_DefaultClip_IsInfiniteButVisibleClipIsDeviceBounds()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);

        Assert.Equal(s_infiniteClipBounds, graphics.ClipBounds);
        graphics.ClipBounds.Contains(1000000, 1000000).Should().BeTrue();
        graphics.IsVisible(1000000, 1000000).Should().BeFalse();
        Assert.Equal(new RectangleF(0, 0, 100, 100), graphics.VisibleClipBounds);
        graphics.IsClipEmpty.Should().BeFalse();
        graphics.IsVisibleClipEmpty.Should().BeFalse();
    }

    // An empty clip is reported as empty both geometrically and on the device, and nothing is visible.
    [Fact]
    public void ClipQueries_EmptyClip_ReportsEmptyAndNothingIsVisible()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(Rectangle.Empty);

        graphics.IsClipEmpty.Should().BeTrue();
        graphics.IsVisibleClipEmpty.Should().BeTrue();
        Assert.Equal(RectangleF.Empty, graphics.ClipBounds);
        Assert.Equal(RectangleF.Empty, graphics.VisibleClipBounds);
        AssertPointVisibility(graphics, 0, 0, expected: false);
        AssertRectangleVisibility(graphics, 0, 0, 100, 100, expected: false);
    }

    // A clip entirely outside the bitmap is not geometrically empty, but its device-visible part is.
    [Fact]
    public void ClipQueries_ClipOutsideDevice_IsNotEmptyButVisibleClipIsEmpty()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(new Rectangle(200, 200, 50, 50));

        graphics.IsClipEmpty.Should().BeFalse();
        graphics.IsVisibleClipEmpty.Should().BeTrue();
        Assert.Equal(new RectangleF(200, 200, 50, 50), graphics.ClipBounds);
        Assert.Equal(RectangleF.Empty, graphics.VisibleClipBounds);
        graphics.ClipBounds.Contains(210, 210).Should().BeTrue();
        AssertPointVisibility(graphics, 210, 210, expected: false);
        AssertPointVisibility(graphics, 10, 10, expected: false);
        AssertRectangleVisibility(graphics, 200, 200, 50, 50, expected: false);
    }

    // A clip partially outside the bitmap keeps its full geometric bounds, while the visible clip
    // is limited to the part that overlaps the device.
    [Fact]
    public void ClipQueries_ClipPartiallyOutsideDevice_VisibleClipIsLimitedToDevice()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(new Rectangle(50, 50, 100, 100));

        graphics.IsClipEmpty.Should().BeFalse();
        graphics.IsVisibleClipEmpty.Should().BeFalse();
        Assert.Equal(new RectangleF(50, 50, 100, 100), graphics.ClipBounds);
        Assert.Equal(new RectangleF(50, 50, 50, 50), graphics.VisibleClipBounds);
        graphics.ClipBounds.Contains(120, 120).Should().BeTrue();
        AssertPointVisibility(graphics, 120, 120, expected: false);
        AssertPointVisibility(graphics, 49, 49, expected: false);
        AssertPointVisibility(graphics, 50, 50, expected: true);
        AssertPointVisibility(graphics, 99, 99, expected: true);
        AssertRectangleVisibility(graphics, 40, 40, 10, 10, expected: false);
        AssertRectangleVisibility(graphics, 40, 40, 11, 11, expected: true);
        AssertRectangleVisibility(graphics, 100, 100, 10, 10, expected: false);
    }

    // A translation moves the device surface in world coordinates; the queries report world coordinates.
    [Fact]
    public void ClipQueries_TranslateTransform_ReportsWorldCoordinates()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.TranslateTransform(10, 20);

        Assert.Equal(new RectangleF(-4194314, -4194324, 8388608, 8388608), graphics.ClipBounds);
        Assert.Equal(new RectangleF(-10, -20, 100, 100), graphics.VisibleClipBounds);
        graphics.IsClipEmpty.Should().BeFalse();
        graphics.IsVisibleClipEmpty.Should().BeFalse();
        AssertPointVisibility(graphics, -10, -20, expected: true);
        AssertPointVisibility(graphics, -11, -20, expected: false);
        AssertPointVisibility(graphics, 89, 79, expected: true);
        AssertPointVisibility(graphics, 90, 79, expected: false);
        AssertPointVisibility(graphics, 89, 80, expected: false);
        AssertRectangleVisibility(graphics, -20, -30, 10, 10, expected: false);
        AssertRectangleVisibility(graphics, -20, -30, 11, 11, expected: true);
    }

    // A clip set under a transform is fixed on the device, so its world-coordinate bounds and
    // visible points follow later transform changes.
    [Fact]
    public void ClipQueries_ClipSetUnderTransform_FollowsTransformChanges()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.TranslateTransform(10, 20);
        graphics.SetClip(new Rectangle(0, 0, 10, 10));

        Assert.Equal(new RectangleF(0, 0, 10, 10), graphics.ClipBounds);
        Assert.Equal(new RectangleF(0, 0, 10, 10), graphics.VisibleClipBounds);
        AssertPointVisibility(graphics, 0, 0, expected: true);
        AssertPointVisibility(graphics, 9, 9, expected: true);
        AssertPointVisibility(graphics, 10, 10, expected: false);
        AssertPointVisibility(graphics, -1, -1, expected: false);

        graphics.ResetTransform();

        Assert.Equal(new RectangleF(10, 20, 10, 10), graphics.ClipBounds);
        Assert.Equal(new RectangleF(10, 20, 10, 10), graphics.VisibleClipBounds);
        AssertPointVisibility(graphics, 10, 20, expected: true);
        AssertPointVisibility(graphics, 0, 0, expected: false);
    }

    // A clip set under a transform that extends past the transformed device keeps its full geometric
    // bounds, while the visible clip and visibility queries are limited to the transformed device surface.
    [Fact]
    public void ClipQueries_ClipPartiallyOffTransformedDevice_VisibleClipIsLimitedToDevice()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.TranslateTransform(10, 20);
        graphics.SetClip(new Rectangle(85, 75, 10, 10));

        graphics.IsClipEmpty.Should().BeFalse();
        graphics.IsVisibleClipEmpty.Should().BeFalse();
        Assert.Equal(new RectangleF(85, 75, 10, 10), graphics.ClipBounds);
        Assert.Equal(new RectangleF(85, 75, 5, 5), graphics.VisibleClipBounds);
        graphics.ClipBounds.Contains(92, 82).Should().BeTrue();
        AssertPointVisibility(graphics, 92, 82, expected: false);
        AssertPointVisibility(graphics, 85, 75, expected: true);
        AssertPointVisibility(graphics, 89, 79, expected: true);
        AssertPointVisibility(graphics, 90, 79, expected: false);
        AssertRectangleVisibility(graphics, 89, 79, 5, 5, expected: true);
        AssertRectangleVisibility(graphics, 90, 80, 5, 5, expected: false);
    }

    // A scale shrinks the device surface in world coordinates; fractional world points map to device pixels.
    [Fact]
    public void ClipQueries_ScaleTransform_ReportsScaledWorldCoordinates()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.ScaleTransform(2, 4);

        Assert.Equal(new RectangleF(-2097152, -1048576, 4194304, 2097152), graphics.ClipBounds);
        Assert.Equal(new RectangleF(0, 0, 50, 25), graphics.VisibleClipBounds);
        AssertPointVisibility(graphics, 49, 24, expected: true);
        AssertPointVisibility(graphics, 49.6f, 24, expected: true);
        AssertPointVisibility(graphics, 50, 24, expected: false);
        AssertPointVisibility(graphics, 49, 25, expected: false);
        AssertRectangleVisibility(graphics, 50, 0, 10, 10, expected: false);
        AssertRectangleVisibility(graphics, 49, 0, 10, 10, expected: true);
    }

    // When the transform moves the world origin off the device, the visible clip is still not empty
    // and only world points that map onto the device are visible.
    [Fact]
    public void ClipQueries_TransformMovesOriginOffDevice_VisibleClipFollowsDevice()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.TranslateTransform(500, 500);

        graphics.IsClipEmpty.Should().BeFalse();
        graphics.IsVisibleClipEmpty.Should().BeFalse();
        Assert.Equal(new RectangleF(-500, -500, 100, 100), graphics.VisibleClipBounds);
        AssertPointVisibility(graphics, 0, 0, expected: false);
        AssertPointVisibility(graphics, -500, -500, expected: true);
        AssertRectangleVisibility(graphics, 0, 0, 10, 10, expected: false);
    }

    // A 90 degree rotation maps the device into negative world y, so visibility follows the rotated surface.
    [Fact]
    public void IsVisible_RotateTransform_UsesRotatedDeviceSurface()
    {
        using Bitmap bitmap = new(100, 100);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.RotateTransform(90);

        AssertPointVisibility(graphics, 10, -10, expected: true);
        AssertPointVisibility(graphics, 10, 10, expected: false);
        AssertRectangleVisibility(graphics, 10, -20, 5, 5, expected: true);
        AssertRectangleVisibility(graphics, 10, 10, 5, 5, expected: false);
    }

    // While the device context is in use, every clip bounds, emptiness and visibility query is rejected.
    [Fact]
    public void ClipQueries_WhenBusy_ThrowInvalidOperationException()
    {
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.ClipBounds);
            Assert.Throws<InvalidOperationException>(() => graphics.VisibleClipBounds);
            Assert.Throws<InvalidOperationException>(() => graphics.IsClipEmpty);
            Assert.Throws<InvalidOperationException>(() => graphics.IsVisibleClipEmpty);
            Assert.Throws<InvalidOperationException>(() => graphics.IsVisible(1f, 1f));
            Assert.Throws<InvalidOperationException>(() => graphics.IsVisible(1f, 1f, 1f, 1f));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    // After disposal, every clip bounds, emptiness and visibility query is rejected.
    [Fact]
    public void ClipQueries_WhenDisposed_ThrowArgumentException()
    {
        using Bitmap bitmap = new(10, 10);
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ClipBounds);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.VisibleClipBounds);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.IsClipEmpty);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.IsVisibleClipEmpty);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.IsVisible(1f, 1f));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.IsVisible(1f, 1f, 1f, 1f));
    }

    private static void AssertPointVisibility(Graphics graphics, float x, float y, bool expected)
    {
        graphics.IsVisible(x, y).Should().Be(expected);
        graphics.IsVisible(new PointF(x, y)).Should().Be(expected);

        if (IsIntegral(x) && IsIntegral(y))
        {
            graphics.IsVisible((int)x, (int)y).Should().Be(expected);
            graphics.IsVisible(new Point((int)x, (int)y)).Should().Be(expected);
        }
    }

    private static void AssertRectangleVisibility(Graphics graphics, float x, float y, float width, float height, bool expected)
    {
        graphics.IsVisible(x, y, width, height).Should().Be(expected);
        graphics.IsVisible(new RectangleF(x, y, width, height)).Should().Be(expected);

        if (IsIntegral(x) && IsIntegral(y) && IsIntegral(width) && IsIntegral(height))
        {
            graphics.IsVisible((int)x, (int)y, (int)width, (int)height).Should().Be(expected);
            graphics.IsVisible(new Rectangle((int)x, (int)y, (int)width, (int)height)).Should().Be(expected);
        }
    }

    private static bool IsIntegral(float value) => float.IsFinite(value) && value == MathF.Truncate(value);
}
