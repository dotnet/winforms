// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Tests;

public partial class RegionTests
{
    private static void Combine(Region region, CombineMode mode, Rectangle rect)
    {
        Action combine = mode switch
        {
            CombineMode.Intersect => () => region.Intersect(rect),
            CombineMode.Union => () => region.Union(rect),
            CombineMode.Xor => () => region.Xor(rect),
            CombineMode.Exclude => () => region.Exclude(rect),
            CombineMode.Complement => () => region.Complement(rect),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        combine();
    }

    private static void Combine(Region region, CombineMode mode, RectangleF rect)
    {
        Action combine = mode switch
        {
            CombineMode.Intersect => () => region.Intersect(rect),
            CombineMode.Union => () => region.Union(rect),
            CombineMode.Xor => () => region.Xor(rect),
            CombineMode.Exclude => () => region.Exclude(rect),
            CombineMode.Complement => () => region.Complement(rect),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        combine();
    }

    private static void Combine(Region region, CombineMode mode, GraphicsPath path)
    {
        Action combine = mode switch
        {
            CombineMode.Intersect => () => region.Intersect(path),
            CombineMode.Union => () => region.Union(path),
            CombineMode.Xor => () => region.Xor(path),
            CombineMode.Exclude => () => region.Exclude(path),
            CombineMode.Complement => () => region.Complement(path),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        combine();
    }

    private static void Combine(Region region, CombineMode mode, Region other)
    {
        Action combine = mode switch
        {
            CombineMode.Intersect => () => region.Intersect(other),
            CombineMode.Union => () => region.Union(other),
            CombineMode.Xor => () => region.Xor(other),
            CombineMode.Exclude => () => region.Exclude(other),
            CombineMode.Complement => () => region.Complement(other),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        combine();
    }

    private static Region CreateEmptyOrInfiniteRegion(bool infinite)
    {
        Region region = new();
        if (!infinite)
        {
            region.MakeEmpty();
        }

        return region;
    }

    // Combining the rectangle (0, 0, 40, 40) with a circle centered at (40, 20) with radius 20 keeps exactly the
    // areas selected by the combine mode. Corners of the circle's bounding box are outside the circle, so the
    // circle's real outline is used rather than its bounds.
    private static void AssertRectangleAndCircleMembership(Region region, bool receiverOnly, bool both, bool operandOnly)
    {
        // Inside the rectangle only, including a corner of the circle's bounding box.
        Assert.Equal(receiverOnly, region.IsVisible(5, 20));
        Assert.Equal(receiverOnly, region.IsVisible(22, 2));

        // Inside both the rectangle and the circle.
        Assert.Equal(both, region.IsVisible(30, 20));

        // Inside the circle only.
        Assert.Equal(operandOnly, region.IsVisible(50, 20));

        // Outside both shapes, including a corner of the circle's bounding box.
        Assert.False(region.IsVisible(57, 3));
        Assert.False(region.IsVisible(70, 20));
        Assert.False(region.IsVisible(20, 50));
    }

    // A rectangle combined with a circle-shaped path, or with a region built from that path, contains exactly the
    // points that the combine mode selects. Complement keeps the operand's area outside the receiver, the reverse
    // of Exclude.
    [Theory]
    [InlineData(CombineMode.Intersect, false, true, false)]
    [InlineData(CombineMode.Union, true, true, true)]
    [InlineData(CombineMode.Xor, true, false, true)]
    [InlineData(CombineMode.Exclude, true, false, false)]
    [InlineData(CombineMode.Complement, false, false, true)]
    public void Combine_CirclePathOperand_ProducesExpectedMembership(CombineMode mode, bool receiverOnly, bool both, bool operandOnly)
    {
        using GraphicsPath circle = new();
        circle.AddEllipse(20, 0, 40, 40);

        using Region viaPath = new(new Rectangle(0, 0, 40, 40));
        Combine(viaPath, mode, circle);
        AssertRectangleAndCircleMembership(viaPath, receiverOnly, both, operandOnly);

        using Region circleRegion = new(circle);
        using Region viaRegion = new(new Rectangle(0, 0, 40, 40));
        Combine(viaRegion, mode, circleRegion);
        AssertRectangleAndCircleMembership(viaRegion, receiverOnly, both, operandOnly);
    }

    // A circle-shaped region used as the receiver keeps exactly the points that the combine mode selects when it is
    // combined with Rectangle, RectangleF, rectangle path and rectangle region operands.
    [Theory]
    [InlineData(CombineMode.Intersect, false, true, false)]
    [InlineData(CombineMode.Union, true, true, true)]
    [InlineData(CombineMode.Xor, true, false, true)]
    [InlineData(CombineMode.Exclude, true, false, false)]
    [InlineData(CombineMode.Complement, false, false, true)]
    public void Combine_CircleRegionReceiver_ProducesExpectedMembership(CombineMode mode, bool receiverOnly, bool both, bool operandOnly)
    {
        Rectangle rect = new(0, 0, 40, 40);
        using GraphicsPath circle = new();
        circle.AddEllipse(20, 0, 40, 40);
        using GraphicsPath rectPath = new();
        rectPath.AddRectangle(rect);
        using Region rectRegion = new(rect);

        using Region viaRectangle = new(circle);
        Combine(viaRectangle, mode, rect);

        using Region viaRectangleF = new(circle);
        Combine(viaRectangleF, mode, (RectangleF)rect);

        using Region viaPath = new(circle);
        Combine(viaPath, mode, rectPath);

        using Region viaRegion = new(circle);
        Combine(viaRegion, mode, rectRegion);

        // The receiver is the circle and the operand is the rectangle, so the circle-only and rectangle-only
        // expectations swap.
        foreach (Region result in new[] { viaRectangle, viaRectangleF, viaPath, viaRegion })
        {
            AssertRectangleAndCircleMembership(result, receiverOnly: operandOnly, both, operandOnly: receiverOnly);
        }
    }

    public static IEnumerable<TheoryDataRow<CombineMode, RectangleF[]>> Combine_FractionalRectangleF_TestData()
    {
        // Scaled by 4, the receiver (0.5, 0.5, 20, 20) spans 2..82 and the operand (10.25, 10.25, 20, 20) spans
        // 41..121, so every fractional edge lands on a whole pixel.
        yield return new(CombineMode.Intersect, new RectangleF[] { new(41, 41, 41, 41) });
        yield return new(
            CombineMode.Union,
            new RectangleF[] { new(2, 2, 80, 39), new(2, 41, 119, 41), new(41, 82, 80, 39) });
        yield return new(
            CombineMode.Xor,
            new RectangleF[] { new(2, 2, 80, 39), new(2, 41, 39, 41), new(82, 41, 39, 41), new(41, 82, 80, 39) });
        yield return new(CombineMode.Exclude, new RectangleF[] { new(2, 2, 80, 39), new(2, 41, 39, 41) });
        yield return new(CombineMode.Complement, new RectangleF[] { new(82, 41, 39, 41), new(41, 82, 80, 39) });
    }

    // Fractional RectangleF operands keep their fractional edges when combined with a fractional receiver. The
    // result is magnified so that truncating either rectangle to whole numbers would change the scans.
    [Theory]
    [MemberData(nameof(Combine_FractionalRectangleF_TestData))]
    public void Combine_FractionalRectangleF_KeepsFractionalEdges(CombineMode mode, RectangleF[] expectedScaledScans)
    {
        using Region region = new(new RectangleF(0.5f, 0.5f, 20f, 20f));
        Combine(region, mode, new RectangleF(10.25f, 10.25f, 20f, 20f));

        using Matrix scale = new();
        scale.Scale(4, 4);
        Assert.Equal(expectedScaledScans, region.GetRegionScans(scale));
    }

    // A path operand is combined using its fill mode: with Alternate a rectangle nested inside another rectangle
    // forms a hole, while with Winding the nested area stays filled.
    [Theory]
    [InlineData(FillMode.Alternate, false)]
    [InlineData(FillMode.Winding, true)]
    public void Combine_NestedRectanglesPath_UsesPathFillMode(FillMode fillMode, bool innerAreaFilled)
    {
        using GraphicsPath path = new(fillMode);
        path.AddRectangle(new Rectangle(0, 0, 60, 60));
        path.AddRectangle(new Rectangle(20, 20, 20, 20));

        using Region union = new();
        union.MakeEmpty();
        union.Union(path);
        Assert.True(union.IsVisible(10, 10));
        Assert.Equal(innerAreaFilled, union.IsVisible(30, 30));
        Assert.False(union.IsVisible(70, 70));

        using Region intersect = new();
        intersect.Intersect(path);
        Assert.True(intersect.IsVisible(10, 10));
        Assert.Equal(innerAreaFilled, intersect.IsVisible(30, 30));
        Assert.False(intersect.IsVisible(70, 70));

        using Region exclude = new();
        exclude.Exclude(path);
        Assert.False(exclude.IsVisible(10, 10));
        Assert.Equal(!innerAreaFilled, exclude.IsVisible(30, 30));
        Assert.True(exclude.IsVisible(70, 70));

        using Region xor = new(new Rectangle(0, 0, 60, 60));
        xor.Xor(path);
        Assert.False(xor.IsVisible(10, 10));
        Assert.Equal(!innerAreaFilled, xor.IsVisible(30, 30));
        Assert.False(xor.IsVisible(70, 70));

        // The receiver covers the top half of the path, so only the bottom half of the path remains.
        using Region complement = new(new Rectangle(0, 0, 60, 30));
        complement.Complement(path);
        Assert.False(complement.IsVisible(10, 10));
        Assert.True(complement.IsVisible(10, 45));
        Assert.Equal(innerAreaFilled, complement.IsVisible(30, 35));
        Assert.False(complement.IsVisible(70, 45));

        // A region built from the path keeps the path's fill mode when used as an operand.
        using Region pathRegion = new(path);
        using Region viaRegion = new();
        viaRegion.MakeEmpty();
        viaRegion.Union(pathRegion);
        Assert.True(viaRegion.IsVisible(10, 10));
        Assert.Equal(innerAreaFilled, viaRegion.IsVisible(30, 30));
    }

    // Combining empty and infinite regions follows set rules: for example, an infinite region excluding an infinite
    // region is empty, while the complement of an empty region within an infinite operand is infinite.
    [Theory]
    [InlineData(CombineMode.Intersect, false, false, false)]
    [InlineData(CombineMode.Intersect, false, true, false)]
    [InlineData(CombineMode.Intersect, true, false, false)]
    [InlineData(CombineMode.Intersect, true, true, true)]
    [InlineData(CombineMode.Union, false, false, false)]
    [InlineData(CombineMode.Union, false, true, true)]
    [InlineData(CombineMode.Union, true, false, true)]
    [InlineData(CombineMode.Union, true, true, true)]
    [InlineData(CombineMode.Xor, false, false, false)]
    [InlineData(CombineMode.Xor, false, true, true)]
    [InlineData(CombineMode.Xor, true, false, true)]
    [InlineData(CombineMode.Xor, true, true, false)]
    [InlineData(CombineMode.Exclude, false, false, false)]
    [InlineData(CombineMode.Exclude, false, true, false)]
    [InlineData(CombineMode.Exclude, true, false, true)]
    [InlineData(CombineMode.Exclude, true, true, false)]
    [InlineData(CombineMode.Complement, false, false, false)]
    [InlineData(CombineMode.Complement, false, true, true)]
    [InlineData(CombineMode.Complement, true, false, false)]
    [InlineData(CombineMode.Complement, true, true, false)]
    public void Combine_EmptyAndInfiniteRegions_ProducesEmptyOrInfiniteRegion(
        CombineMode mode,
        bool receiverInfinite,
        bool operandInfinite,
        bool expectedInfinite)
    {
        using Region region = CreateEmptyOrInfiniteRegion(receiverInfinite);
        using Region other = CreateEmptyOrInfiniteRegion(operandInfinite);

        Combine(region, mode, other);

        Assert.Equal(expectedInfinite, region.IsInfinite(s_graphic));
        Assert.Equal(!expectedInfinite, region.IsEmpty(s_graphic));
        Assert.Equal(operandInfinite, other.IsInfinite(s_graphic));
        Assert.Equal(!operandInfinite, other.IsEmpty(s_graphic));
    }

    public static IEnumerable<TheoryDataRow<CombineMode, Rectangle, RectangleF[]>> Combine_TouchingRectangles_TestData()
    {
        // The operand shares the receiver's right edge.
        Rectangle right = new(10, 0, 10, 10);
        yield return new(CombineMode.Intersect, right, Array.Empty<RectangleF>());
        yield return new(CombineMode.Union, right, new RectangleF[] { new(0, 0, 20, 10) });
        yield return new(CombineMode.Xor, right, new RectangleF[] { new(0, 0, 20, 10) });
        yield return new(CombineMode.Exclude, right, new RectangleF[] { new(0, 0, 10, 10) });
        yield return new(CombineMode.Complement, right, new RectangleF[] { new(10, 0, 10, 10) });

        // The operand shares the receiver's bottom edge.
        Rectangle below = new(0, 10, 10, 10);
        yield return new(CombineMode.Intersect, below, Array.Empty<RectangleF>());
        yield return new(CombineMode.Union, below, new RectangleF[] { new(0, 0, 10, 20) });
        yield return new(CombineMode.Xor, below, new RectangleF[] { new(0, 0, 10, 20) });
        yield return new(CombineMode.Exclude, below, new RectangleF[] { new(0, 0, 10, 10) });
        yield return new(CombineMode.Complement, below, new RectangleF[] { new(0, 10, 10, 10) });

        // The operand touches only the receiver's bottom-right corner.
        Rectangle corner = new(10, 10, 10, 10);
        yield return new(CombineMode.Intersect, corner, Array.Empty<RectangleF>());
        yield return new(CombineMode.Union, corner, new RectangleF[] { new(0, 0, 10, 10), new(10, 10, 10, 10) });
        yield return new(CombineMode.Xor, corner, new RectangleF[] { new(0, 0, 10, 10), new(10, 10, 10, 10) });
        yield return new(CombineMode.Exclude, corner, new RectangleF[] { new(0, 0, 10, 10) });
        yield return new(CombineMode.Complement, corner, new RectangleF[] { new(10, 10, 10, 10) });
    }

    // Rectangles that only share an edge or a corner do not overlap: their intersection is empty, excluding one
    // from the other changes nothing, and union and Xor join them into the same area through every overload.
    [Theory]
    [MemberData(nameof(Combine_TouchingRectangles_TestData))]
    public void Combine_TouchingRectangles_ReturnsExpectedScans(CombineMode mode, Rectangle operand, RectangleF[] expectedScans)
    {
        Rectangle receiver = new(0, 0, 10, 10);
        using Matrix matrix = new();

        using Region viaRectangle = new(receiver);
        Combine(viaRectangle, mode, operand);
        Assert.Equal(expectedScans, viaRectangle.GetRegionScans(matrix));

        using Region viaRectangleF = new(receiver);
        Combine(viaRectangleF, mode, (RectangleF)operand);
        Assert.Equal(expectedScans, viaRectangleF.GetRegionScans(matrix));

        using GraphicsPath path = new();
        path.AddRectangle(operand);
        using Region viaPath = new(receiver);
        Combine(viaPath, mode, path);
        Assert.Equal(expectedScans, viaPath.GetRegionScans(matrix));

        using Region other = new(operand);
        using Region viaRegion = new(receiver);
        Combine(viaRegion, mode, other);
        Assert.Equal(expectedScans, viaRegion.GetRegionScans(matrix));
    }

    // A rectangle with a negative width, a negative height, or both covers the same area as its normalized form,
    // for every combine mode and for both the Rectangle and RectangleF overloads.
    [Theory]
    [InlineData(CombineMode.Intersect, true, true)]
    [InlineData(CombineMode.Intersect, true, false)]
    [InlineData(CombineMode.Intersect, false, true)]
    [InlineData(CombineMode.Union, true, true)]
    [InlineData(CombineMode.Union, true, false)]
    [InlineData(CombineMode.Union, false, true)]
    [InlineData(CombineMode.Xor, true, true)]
    [InlineData(CombineMode.Xor, true, false)]
    [InlineData(CombineMode.Xor, false, true)]
    [InlineData(CombineMode.Exclude, true, true)]
    [InlineData(CombineMode.Exclude, true, false)]
    [InlineData(CombineMode.Exclude, false, true)]
    [InlineData(CombineMode.Complement, true, true)]
    [InlineData(CombineMode.Complement, true, false)]
    [InlineData(CombineMode.Complement, false, true)]
    public void Combine_NegativeSizeRectangle_MatchesNormalizedRectangle(CombineMode mode, bool negativeWidth, bool negativeHeight)
    {
        Rectangle receiver = new(0, 0, 10, 10);
        Rectangle normalized = new(5, 5, 10, 10);
        Rectangle negative = new(
            negativeWidth ? normalized.Right : normalized.X,
            negativeHeight ? normalized.Bottom : normalized.Y,
            negativeWidth ? -normalized.Width : normalized.Width,
            negativeHeight ? -normalized.Height : normalized.Height);
        using Matrix matrix = new();

        using Region expected = new(receiver);
        Combine(expected, mode, normalized);
        RectangleF[] expectedScans = expected.GetRegionScans(matrix);
        Assert.NotEmpty(expectedScans);

        using Region viaRectangle = new(receiver);
        Combine(viaRectangle, mode, negative);
        Assert.Equal(expectedScans, viaRectangle.GetRegionScans(matrix));

        using Region viaRectangleF = new(receiver);
        Combine(viaRectangleF, mode, (RectangleF)negative);
        Assert.Equal(expectedScans, viaRectangleF.GetRegionScans(matrix));
    }

    // Combining copies the operand's geometry: the operand region and path (points, point types and fill mode) are
    // left unchanged, and the result is unaffected when the operand is later changed or disposed.
    [Theory]
    [InlineData(CombineMode.Intersect)]
    [InlineData(CombineMode.Union)]
    [InlineData(CombineMode.Xor)]
    [InlineData(CombineMode.Exclude)]
    [InlineData(CombineMode.Complement)]
    public void Combine_RegionAndPathOperands_AreNotModifiedOrRetained(CombineMode mode)
    {
        Rectangle receiver = new(0, 0, 10, 10);
        Rectangle operand = new(5, 5, 10, 10);
        using Matrix matrix = new();

        Region otherRegion = new(operand);
        using Region viaRegion = new(receiver);
        Combine(viaRegion, mode, otherRegion);
        Assert.Equal([(RectangleF)operand], otherRegion.GetRegionScans(matrix));
        RectangleF[] expectedScans = viaRegion.GetRegionScans(matrix);
        otherRegion.MakeInfinite();
        Assert.Equal(expectedScans, viaRegion.GetRegionScans(matrix));
        otherRegion.Dispose();
        Assert.Equal(expectedScans, viaRegion.GetRegionScans(matrix));

        GraphicsPath path = new(FillMode.Winding);
        path.AddRectangle(operand);
        PointF[] pathPoints = path.PathPoints;
        byte[] pathTypes = path.PathTypes;
        using Region viaPath = new(receiver);
        Combine(viaPath, mode, path);
        Assert.Equal(pathPoints, path.PathPoints);
        Assert.Equal(pathTypes, path.PathTypes);
        Assert.Equal(FillMode.Winding, path.FillMode);
        Assert.Equal(expectedScans, viaPath.GetRegionScans(matrix));
        // The added rectangle crosses the receiver's top-left corner without touching the original operand, so it
        // would change the result for every combine mode if the result still depended on the path.
        path.AddRectangle(new Rectangle(-5, -5, 8, 8));
        Assert.Equal(expectedScans, viaPath.GetRegionScans(matrix));
        path.Dispose();
        Assert.Equal(expectedScans, viaPath.GetRegionScans(matrix));
    }

    // A disposed path cannot be combined with a region for any combine mode, and the region is left unchanged.
    [Theory]
    [InlineData(CombineMode.Intersect)]
    [InlineData(CombineMode.Union)]
    [InlineData(CombineMode.Xor)]
    [InlineData(CombineMode.Exclude)]
    [InlineData(CombineMode.Complement)]
    public void Combine_DisposedGraphicsPath_ThrowsArgumentException(CombineMode mode)
    {
        using Region region = new(new Rectangle(0, 0, 10, 10));
        GraphicsPath path = new();
        path.AddRectangle(new Rectangle(5, 5, 10, 10));
        path.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => Combine(region, mode, path));

        using Matrix matrix = new();
        Assert.Equal([new RectangleF(0, 0, 10, 10)], region.GetRegionScans(matrix));
    }

    // Complement keeps the parts of the operand outside the receiver, which is the same area as excluding the
    // receiver from the operand. Swapping the circle and the rectangle changes which part remains.
    [Fact]
    public void Complement_MatchesExcludeWithOperandsSwapped()
    {
        Rectangle rect = new(0, 0, 40, 40);
        using GraphicsPath circle = new();
        circle.AddEllipse(20, 0, 40, 40);
        using Region circleRegion = new(circle);
        using Matrix matrix = new();

        // The rectangle is the receiver and the circle is the operand.
        using Region circleExcludingRectangle = new(circle);
        circleExcludingRectangle.Exclude(rect);
        RectangleF[] circleOnlyScans = circleExcludingRectangle.GetRegionScans(matrix);

        using Region viaPath = new(rect);
        viaPath.Complement(circle);
        Assert.Equal(circleOnlyScans, viaPath.GetRegionScans(matrix));

        using Region viaRegion = new(rect);
        viaRegion.Complement(circleRegion);
        Assert.Equal(circleOnlyScans, viaRegion.GetRegionScans(matrix));
        Assert.True(viaRegion.IsVisible(50, 20));
        Assert.False(viaRegion.IsVisible(30, 20));
        Assert.False(viaRegion.IsVisible(5, 20));

        // The circle is the receiver and the rectangle is the operand.
        using Region rectangleExcludingCircle = new(rect);
        rectangleExcludingCircle.Exclude(circle);
        RectangleF[] rectangleOnlyScans = rectangleExcludingCircle.GetRegionScans(matrix);
        Assert.NotEqual(circleOnlyScans, rectangleOnlyScans);

        using Region viaRectangle = new(circle);
        viaRectangle.Complement(rect);
        Assert.Equal(rectangleOnlyScans, viaRectangle.GetRegionScans(matrix));

        using Region viaRectangleF = new(circle);
        viaRectangleF.Complement((RectangleF)rect);
        Assert.Equal(rectangleOnlyScans, viaRectangleF.GetRegionScans(matrix));
        Assert.True(viaRectangleF.IsVisible(5, 20));
        Assert.False(viaRectangleF.IsVisible(30, 20));
        Assert.False(viaRectangleF.IsVisible(50, 20));
    }
}
