// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Tests;

public partial class RegionTests
{
    private const float InfiniteRegionOrigin = -4194304;
    private const float InfiniteRegionSize = 8388608;

    private static Graphics CreateWorldTransformedGraphics(Bitmap image)
    {
        Graphics graphics = Graphics.FromImage(image);
        graphics.TranslateTransform(100, 50);
        graphics.ScaleTransform(2, 3);
        graphics.RotateTransform(30);
        return graphics;
    }

    private static Region CreateEmptyRegion()
    {
        Region region = new();
        region.MakeEmpty();
        return region;
    }

    public enum RegionShape
    {
        Infinite,
        TranslatedInfinite,
        Empty,
        ZeroSizeRectangle,
        Rectangle,
        IntegerRectangle,
        TallerRectangle,
        SubPixelShiftedRectangle,
        FractionalRectangle,
        RectanglePath,
        EllipseInRectangleBounds,
        Ellipse,
        SubPixelShiftedEllipse,
        Triangle,
    }

    private static Region CreateRegion(RegionShape shape)
    {
        switch (shape)
        {
            case RegionShape.Infinite:
                return new Region();
            case RegionShape.TranslatedInfinite:
                Region translated = new();
                translated.Translate(1000, 1000);
                return translated;
            case RegionShape.Empty:
                return CreateEmptyRegion();
            case RegionShape.ZeroSizeRectangle:
                return new Region(new RectangleF(0, 0, 0, 0));
            case RegionShape.Rectangle:
                return new Region(new RectangleF(1, 2, 3, 4));
            case RegionShape.IntegerRectangle:
                return new Region(new Rectangle(1, 2, 3, 4));
            case RegionShape.TallerRectangle:
                return new Region(new Rectangle(1, 2, 3, 5));
            case RegionShape.SubPixelShiftedRectangle:
                return new Region(new RectangleF(1.2f, 2.2f, 3, 4));
            case RegionShape.FractionalRectangle:
                return new Region(new RectangleF(1.5f, 2.25f, 3, 4));
        }

        using GraphicsPath path = new();
        switch (shape)
        {
            case RegionShape.RectanglePath:
                path.AddRectangle(new RectangleF(1, 2, 3, 4));
                break;
            case RegionShape.EllipseInRectangleBounds:
                path.AddEllipse(new RectangleF(1, 2, 3, 4));
                break;
            case RegionShape.Ellipse:
                path.AddEllipse(0, 0, 10, 10);
                break;
            case RegionShape.SubPixelShiftedEllipse:
                path.AddEllipse(0.01f, 0, 10, 10);
                break;
            case RegionShape.Triangle:
                path.AddPolygon([new PointF(-2, -3), new PointF(8, -3), new PointF(3, 12)]);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(shape));
        }

        return new Region(path);
    }

    [Fact]
    public void Translate_FractionalFloat_MovesBoundsExactly()
    {
        // Sub-pixel float offsets must be kept in the region's geometry instead of being rounded to whole pixels.
        using Region region = new(new RectangleF(1, 2, 3, 4));
        using Region expected = new(new RectangleF(1.5f, 3.25f, 3, 4));

        region.Translate(0.5f, 1.25f);

        Assert.Equal(new RectangleF(1.5f, 3.25f, 3, 4), region.GetBounds(s_graphic));
        Assert.True(region.Equals(expected, s_graphic));
    }

    [Fact]
    public void Translate_LargeInt_MovesRegion()
    {
        // Integer offsets far from the origin, but within the GDI+ coordinate range, must still move the region exactly.
        using Region region = new(new Rectangle(1, 2, 3, 4));
        using Region expected = new(new Rectangle(-999999, 1000002, 3, 4));

        region.Translate(-1000000, 1000000);

        Assert.False(region.IsEmpty(s_graphic));
        Assert.Equal(new RectangleF(-999999, 1000002, 3, 4), region.GetBounds(s_graphic));
        Assert.True(region.Equals(expected, s_graphic));
        Assert.True(region.IsVisible(-999998, 1000003));
        Assert.False(region.IsVisible(2, 3));
    }

    [Theory]
    [InlineData(int.MaxValue, 0)]
    [InlineData(int.MinValue, 0)]
    [InlineData(0, int.MaxValue)]
    public void Translate_IntOutOfRange_HasNoVisibleArea(int dx, int dy)
    {
        // Integer offsets beyond the GDI+ coordinate range don't throw. The region keeps its geometry at the translated
        // position (the offset is converted to float), but GDI+ reports it as having no visible area there.
        using Region region = new(new Rectangle(1, 2, 3, 4));
        using Region empty = CreateEmptyRegion();

        region.Translate(dx, dy);

        Assert.Equal(new RectangleF((float)dx + 1, (float)dy + 2, 3, 4), region.GetBounds(s_graphic));
        Assert.True(region.IsEmpty(s_graphic));
        Assert.False(region.IsInfinite(s_graphic));
        Assert.True(region.Equals(empty, s_graphic));
        Assert.False(region.IsVisible(2, 3));
    }

    [Fact]
    public void Translate_EmptyRegion_RemainsEmpty()
    {
        // Moving an empty region by either overload must not give it any area.
        using Region region = CreateEmptyRegion();

        region.Translate(5, 6);
        region.Translate(7.5f, -8.5f);

        Assert.True(region.IsEmpty(s_graphic));
        Assert.False(region.IsInfinite(s_graphic));
        Assert.Equal(RectangleF.Empty, region.GetBounds(s_graphic));
    }

    [Fact]
    public void Translate_PathRegion_MovesBoundsAndHitTesting()
    {
        // A non-rectangular region must keep its shape when translated, so bounds and hit-testing move together.
        using GraphicsPath path = new();
        path.AddEllipse(0, 0, 10, 10);
        using Region region = new(path);

        region.Translate(2.5f, -1.5f);

        Assert.Equal(new RectangleF(2.5f, -1.5f, 10, 10), region.GetBounds(s_graphic));
        Assert.True(region.IsVisible(new Point(7, 3)));
        Assert.False(region.IsVisible(new Point(2, 3)));
        Assert.False(region.IsVisible(new Point(3, -1)));
    }

    [Fact]
    public void Translate_RoundTrip_EqualsOriginal()
    {
        // Translating by an offset and then by its negation must restore a region equal to the original.
        using Region original = new(new RectangleF(1, 2, 3, 4));
        using Region region = new(new RectangleF(1, 2, 3, 4));

        region.Translate(5, 6);
        Assert.False(region.Equals(original, s_graphic));

        region.Translate(-5f, -6f);
        Assert.True(region.Equals(original, s_graphic));
    }

    [Fact]
    public void Translate_MatchesTranslationMatrixTransform()
    {
        // Translate and Transform with a pure translation matrix are two ways to request the same movement.
        using Region translated = new(new RectangleF(1, 2, 3, 4));
        using Region transformed = new(new RectangleF(1, 2, 3, 4));
        using Region expected = new(new RectangleF(6, 8, 3, 4));
        using Matrix matrix = new(1, 0, 0, 1, 5, 6);

        translated.Translate(5, 6);
        transformed.Transform(matrix);

        Assert.True(translated.Equals(transformed, s_graphic));
        Assert.True(transformed.Equals(expected, s_graphic));
    }

    [Theory]
    [InlineData(90, 1, 1, -6, 1, 4, 3)]
    [InlineData(180, 1, 1, -4, -6, 3, 4)]
    [InlineData(270, 1, 1, 2, -4, 4, 3)]
    [InlineData(0, -1, 1, -4, 2, 3, 4)]
    [InlineData(0, 1, -1, 1, -6, 3, 4)]
    public void Transform_RotationOrMirror_MapsRectangle(float angle, float scaleX, float scaleY, int x, int y, int width, int height)
    {
        // Right-angle rotations and mirroring must map an axis-aligned rectangle to the expected axis-aligned rectangle.
        // Rotation uses floating-point trigonometry, so bounds are compared with a small tolerance.
        using Region region = new(new RectangleF(1, 2, 3, 4));
        using Region expected = new(new RectangleF(x, y, width, height));
        using Matrix matrix = new();
        matrix.Rotate(angle);
        matrix.Scale(scaleX, scaleY);

        region.Transform(matrix);

        Assert.False(region.IsEmpty(s_graphic));
        RectangleF bounds = region.GetBounds(s_graphic);
        Assert.Equal(x, bounds.X, 0.001f);
        Assert.Equal(y, bounds.Y, 0.001f);
        Assert.Equal(width, bounds.Width, 0.001f);
        Assert.Equal(height, bounds.Height, 0.001f);
        Assert.True(region.Equals(expected, s_graphic));
    }

    [Fact]
    public void Transform_Shear_ProducesParallelogram()
    {
        // A horizontal shear turns a square into a parallelogram whose rows shift right as y increases.
        using Region region = new(new RectangleF(0, 0, 10, 10));
        using Matrix shear = new(1, 0, 1, 1, 0, 0);

        region.Transform(shear);

        Assert.Equal(new RectangleF(0, 0, 20, 10), region.GetBounds(s_graphic));
        Assert.True(region.IsVisible(0, 0));
        Assert.False(region.IsVisible(10, 0));
        Assert.True(region.IsVisible(9, 9));
        Assert.True(region.IsVisible(18, 9));
        Assert.False(region.IsVisible(8, 9));
        Assert.False(region.IsVisible(19, 9));
    }

    [Fact]
    public void Transform_Rotate45_ProducesDiamond()
    {
        // A 45 degree rotation turns a square into a diamond, so points near the old corners fall outside the region.
        using Region region = new(new RectangleF(0, 0, 10, 10));
        using Matrix matrix = new();
        matrix.Rotate(45);

        region.Transform(matrix);

        Assert.True(region.IsVisible(0, 7));
        Assert.True(region.IsVisible(0, 13));
        Assert.False(region.IsVisible(5, 1));
        Assert.False(region.IsVisible(-5, 1));
    }

    [Theory]
    [InlineData(0, 0, 0, 0, 0, 0, 0, 0)]
    [InlineData(1, 0, 0, 0, 0, 0, 2, 0)]
    [InlineData(0, 0, 0, 1, 5, 5, 5, 8)]
    [InlineData(1, 2, 2, 4, 5, 6, 13, 22)]
    public void Transform_SingularMatrix_EmptiesFiniteRegion(
        float m11, float m12, float m21, float m22, float dx, float dy, int mappedX, int mappedY)
    {
        // A non-invertible matrix collapses a finite region to zero area, which leaves an empty (not infinite) region.
        // Neither an original interior point nor that point's image on the collapsed point or line is hit.
        using Region region = new(new RectangleF(1, 2, 3, 4));
        using Region empty = CreateEmptyRegion();
        using Matrix matrix = new(m11, m12, m21, m22, dx, dy);

        region.Transform(matrix);

        Assert.True(region.IsEmpty(s_graphic));
        Assert.False(region.IsInfinite(s_graphic));
        Assert.True(region.Equals(empty, s_graphic));
        Assert.False(region.IsVisible(2, 3));
        Assert.False(region.IsVisible(mappedX, mappedY));
    }

    [Fact]
    public void Transform_SingularMatrix_EmptiesPathRegion()
    {
        // Collapsing a curved path region with a zero matrix must also leave an empty region.
        using GraphicsPath path = new();
        path.AddEllipse(0, 0, 10, 10);
        using Region region = new(path);
        using Matrix matrix = new(0, 0, 0, 0, 0, 0);

        region.Transform(matrix);

        Assert.True(region.IsEmpty(s_graphic));
        Assert.False(region.IsInfinite(s_graphic));
    }

    [Fact]
    public void Transform_EmptyRegion_RemainsEmpty()
    {
        // Scaling and moving an empty region must not give it any area.
        using Region region = CreateEmptyRegion();
        using Matrix matrix = new(2, 0, 0, 2, 5, 5);

        region.Transform(matrix);

        Assert.True(region.IsEmpty(s_graphic));
        Assert.False(region.IsInfinite(s_graphic));
    }

    [Fact]
    public void Transform_DisposedMatrix_ThrowsArgumentException()
    {
        // A disposed matrix no longer has a native handle, so GDI+ rejects it as an invalid parameter.
        using Region region = new(new RectangleF(1, 2, 3, 4));
        Matrix matrix = new();
        matrix.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => region.Transform(matrix));
    }

    [Theory]
    [InlineData(RegionShape.Infinite, InfiniteRegionOrigin, InfiniteRegionOrigin, InfiniteRegionSize, InfiniteRegionSize, false, true)]
    [InlineData(RegionShape.Empty, 0, 0, 0, 0, true, false)]
    [InlineData(RegionShape.FractionalRectangle, 1.5f, 2.25f, 3, 4, false, false)]
    [InlineData(RegionShape.Ellipse, 0, 0, 10, 10, false, false)]
    [InlineData(RegionShape.Triangle, -2, -3, 10, 15, false, false)]
    public void GetBounds_IsEmpty_IsInfinite_IgnoreGraphicsWorldTransform(
        RegionShape shape,
        float x,
        float y,
        float width,
        float height,
        bool expectedEmpty,
        bool expectedInfinite)
    {
        // Bounds, emptiness and infiniteness are reported in the region's own coordinates,
        // so a translated, scaled and rotated Graphics must not change them.
        using Region region = CreateRegion(shape);
        using Bitmap image = new(10, 10);
        using Graphics transformed = CreateWorldTransformedGraphics(image);
        RectangleF expectedBounds = new(x, y, width, height);

        Assert.Equal(expectedBounds, region.GetBounds(s_graphic));
        Assert.Equal(expectedBounds, region.GetBounds(transformed));
        Assert.Equal(expectedEmpty, region.IsEmpty(s_graphic));
        Assert.Equal(expectedEmpty, region.IsEmpty(transformed));
        Assert.Equal(expectedInfinite, region.IsInfinite(s_graphic));
        Assert.Equal(expectedInfinite, region.IsInfinite(transformed));
    }

    [Fact]
    public void IsEmpty_DisposedGraphics_ThrowsArgumentException()
    {
        // A disposed Graphics can no longer be passed to GDI+, so the emptiness check must reject it.
        using Region region = new();
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => region.IsEmpty(graphics));
    }

    [Theory]
    [InlineData(RegionShape.Infinite, RegionShape.Infinite, true)]
    [InlineData(RegionShape.Empty, RegionShape.Empty, true)]
    [InlineData(RegionShape.Empty, RegionShape.ZeroSizeRectangle, true)]
    [InlineData(RegionShape.Infinite, RegionShape.Empty, false)]
    [InlineData(RegionShape.Rectangle, RegionShape.IntegerRectangle, true)]
    [InlineData(RegionShape.Rectangle, RegionShape.TallerRectangle, false)]
    [InlineData(RegionShape.Rectangle, RegionShape.SubPixelShiftedRectangle, false)]
    [InlineData(RegionShape.Rectangle, RegionShape.RectanglePath, true)]
    [InlineData(RegionShape.Rectangle, RegionShape.EllipseInRectangleBounds, false)]
    [InlineData(RegionShape.Ellipse, RegionShape.SubPixelShiftedEllipse, false)]
    [InlineData(RegionShape.Infinite, RegionShape.TranslatedInfinite, true)]
    public void Equals_TransformedGraphics_ReturnsExpected(RegionShape shape, RegionShape otherShape, bool expected)
    {
        // Region equality compares the regions themselves (not just their bounds), so it must be symmetric
        // and give the same answer for an identity Graphics and a translated, scaled and rotated Graphics.
        using Region region = CreateRegion(shape);
        using Region other = CreateRegion(otherShape);
        using Bitmap image = new(10, 10);
        using Graphics transformed = CreateWorldTransformedGraphics(image);

        Assert.Equal(expected, region.Equals(other, s_graphic));
        Assert.Equal(expected, other.Equals(region, s_graphic));
        Assert.Equal(expected, region.Equals(other, transformed));
        Assert.Equal(expected, other.Equals(region, transformed));
    }

    [Fact]
    public void IsVisible_FractionalPoint_SnapsToNearestPixel()
    {
        // Without a Graphics, fractional hit-test points are snapped to the nearest whole pixel before testing.
        using Region region = new(new Rectangle(1, 1, 2, 1));

        Assert.True(region.IsVisible(2.4f, 1.4f));
        Assert.True(region.IsVisible(new PointF(0.6f, 0.6f)));
        Assert.True(region.IsVisible(new PointF(0.6f, 0.6f), null));
        Assert.False(region.IsVisible(2.6f, 1.4f));
        Assert.False(region.IsVisible(new PointF(0.4f, 1.4f)));
        Assert.False(region.IsVisible(new PointF(2.4f, 1.6f), null));
    }

    [Fact]
    public void IsVisible_PointWithWorldTransformedGraphics_TestsInDeviceSpace()
    {
        // When a Graphics is supplied, both the point and the region are mapped through its world transform
        // before pixel snapping, so the answer can differ from the untransformed test.
        using Region region = new(new RectangleF(1, 2, 3, 4));
        using Bitmap image = new(10, 10);
        using Graphics scaled = Graphics.FromImage(image);
        scaled.ScaleTransform(2, 2);

        Assert.False(region.IsVisible(3.7f, 5.7f));
        Assert.False(region.IsVisible(3.7f, 5.7f, s_graphic));
        Assert.True(region.IsVisible(3.7f, 5.7f, scaled));
        Assert.True(region.IsVisible(new PointF(3.7f, 5.7f), scaled));

        Assert.True(region.IsVisible(0.7f, 1.7f));
        Assert.True(region.IsVisible(0.7f, 1.7f, s_graphic));
        Assert.False(region.IsVisible(0.7f, 1.7f, scaled));
        Assert.False(region.IsVisible(new PointF(0.7f, 1.7f), scaled));
    }

    [Fact]
    public void IsVisible_RectangleWithWorldTransformedGraphics_TestsInDeviceSpace()
    {
        // Sub-pixel rectangles near the region's edges are snapped to the pixel grid. With a scaled Graphics
        // the snapping happens in device space, so the rectangle overloads must pass the Graphics through.
        using Region region = new(new RectangleF(1, 2, 3, 4));
        using Bitmap image = new(10, 10);
        using Graphics scaled = Graphics.FromImage(image);
        scaled.ScaleTransform(2, 2);

        RectangleF nearLeftEdge = new(0.3f, 3, 0.2f, 1);
        Assert.True(region.IsVisible(nearLeftEdge));
        Assert.True(region.IsVisible(nearLeftEdge, s_graphic));
        Assert.False(region.IsVisible(nearLeftEdge, scaled));
        Assert.False(region.IsVisible(0.3f, 3f, 0.2f, 1f, scaled));

        RectangleF insideRightEdge = new(3.3f, 3, 0.2f, 1);
        Assert.False(region.IsVisible(insideRightEdge));
        Assert.False(region.IsVisible(insideRightEdge, s_graphic));
        Assert.True(region.IsVisible(insideRightEdge, scaled));
        Assert.True(region.IsVisible(3.3f, 3f, 0.2f, 1f, scaled));
    }

    [Fact]
    public void IsVisible_IntegerOverloadsWithWorldTransformedGraphics_TestInDeviceSpace()
    {
        // The integer point and rectangle overloads must also pass the Graphics through, so a scaling world transform
        // changes whether a whole-pixel point or rectangle hits the region.
        using Region region = new(new RectangleF(1, 2, 3, 4));
        using Region offsetRegion = new(new RectangleF(1.375f, 2, 3, 4));
        using Bitmap image = new(10, 10);
        using Graphics halfScaled = Graphics.FromImage(image);
        using Graphics doubleScaled = Graphics.FromImage(image);
        halfScaled.ScaleTransform(0.5f, 0.5f);
        doubleScaled.ScaleTransform(2, 2);

        Assert.True(region.IsVisible(new Point(3, 3), s_graphic));
        Assert.True(region.IsVisible(3, 3, s_graphic));
        Assert.False(region.IsVisible(new Point(3, 3), halfScaled));
        Assert.False(region.IsVisible(3, 3, halfScaled));

        Assert.False(offsetRegion.IsVisible(new Rectangle(1, 3, 1, 1), s_graphic));
        Assert.False(offsetRegion.IsVisible(1, 3, 1, 1, s_graphic));
        Assert.True(offsetRegion.IsVisible(new Rectangle(1, 3, 1, 1), doubleScaled));
        Assert.True(offsetRegion.IsVisible(1, 3, 1, 1, doubleScaled));
    }

    [Fact]
    public void IsVisible_InfiniteRegion_LimitedToGdiPlusCoordinateRange()
    {
        // An "infinite" region only spans the GDI+ coordinate range, so points beyond that range are not inside it.
        using Region region = new();

        Assert.True(region.IsVisible(4000000f, -4000000f));
        Assert.True(region.IsVisible(new RectangleF(1000000, 1000000, 5, 5)));
        Assert.False(region.IsVisible(5000000f, 0f));
        Assert.False(region.IsVisible(new PointF(0, -5000000), s_graphic));
    }

    [Fact]
    public void IsVisible_EmptyRegion_NoPointIsInside()
    {
        // An empty region contains no points, with or without a Graphics.
        using Region region = CreateEmptyRegion();

        Assert.False(region.IsVisible(0, 0));
        Assert.False(region.IsVisible(new PointF(0.4f, 0.4f)));
        Assert.False(region.IsVisible(new Point(0, 0), s_graphic));
        Assert.False(region.IsVisible(new RectangleF(1, 1, 2, 2)));
        Assert.False(region.IsVisible(new Rectangle(1, 1, 2, 2), s_graphic));
    }

    [Fact]
    public void IsVisible_AfterTranslate_FollowsRegion()
    {
        // Hit-testing must use the translated position, not the original one.
        using Region region = new(new Rectangle(0, 0, 4, 4));

        region.Translate(10, 20);

        Assert.False(region.IsVisible(new Point(1, 1)));
        Assert.True(region.IsVisible(new Point(11, 21)));
        Assert.True(region.IsVisible(new Rectangle(13, 23, 5, 5)));
        Assert.False(region.IsVisible(new Rectangle(14, 24, 5, 5)));
        Assert.True(region.IsVisible(new RectangleF(13, 23, 5, 5), s_graphic));
        Assert.False(region.IsVisible(new RectangleF(0, 0, 4, 4), s_graphic));
    }
}
