// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class PathGradientBrushBlendTests
{
    private const int Size = 100;
    private const int ColorTolerance = 3;

    // A 100x100 square whose center is (50, 50). Along the row y = 50 the normalized distance
    // from the boundary (blend position 0) to the center (blend position 1) is (100 - x) / 50 for x >= 50.
    private static readonly PointF[] s_square = [new(0, 0), new(Size, 0), new(Size, Size), new(0, Size)];

    public static TheoryData<float[], float[]> Blend_EndpointNotAtBoundary_TestData() => new()
    {
        { [0f, 1f], [0.5f, 1f] },
        { [0f, 1f], [0f, 0.5f] },
        { [0f, 1f], [-0.1f, 1f] },
        { [0f, 0.5f, 1f], [0.1f, 0.5f, 1f] },
        { [0f, 0.5f, 1f], [0f, 0.5f, 0.9f] },
    };

    [Theory]
    [MemberData(nameof(Blend_EndpointNotAtBoundary_TestData))]
    public void Blend_EndpointNotAtBoundary_ThrowsArgumentException(float[] factors, float[] positions)
    {
        // A multi-stop blend must start at position 0 (the boundary) and end at position 1 (the center).
        using PathGradientBrush brush = new(s_square);
        Assert.Throws<ArgumentException>(() => brush.Blend = new Blend { Factors = factors, Positions = positions });
    }

    public static TheoryData<float[], float[]> Blend_InteriorValuesNotRangeChecked_TestData() => new()
    {
        // Interior positions out of order.
        { [0f, 1f, 0.5f, 1f], [0f, 0.7f, 0.3f, 1f] },
        // Duplicate interior positions.
        { [0f, 1f, 0.5f, 1f], [0f, 0.5f, 0.5f, 1f] },
        // Interior positions outside [0, 1]. Positions above 1 are already covered by the
        // existing round-trip tests.
        { [0f, 0.5f, 1f], [0f, -0.5f, 1f] },
        // Factors outside [0, 1].
        { [-1f, 2f], [0f, 1f] },
    };

    [Theory]
    [MemberData(nameof(Blend_InteriorValuesNotRangeChecked_TestData))]
    public void Blend_InteriorValuesNotRangeChecked_RoundTrips(float[] factors, float[] positions)
    {
        // Only the first and last positions are validated; interior order, position range and factor
        // range are stored exactly as given.
        using PathGradientBrush brush = new(s_square);
        brush.Blend = new Blend { Factors = factors, Positions = positions };

        Blend blend = brush.Blend;
        Assert.Equal(factors, blend.Factors);
        Assert.Equal(positions, blend.Positions);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(5f)]
    public void Blend_SingleFactor_PositionIsNormalizedToZero(float position)
    {
        // A single-factor blend has no endpoint requirement; its position is always reported as 0.
        using PathGradientBrush brush = new(s_square);
        brush.Blend = new Blend { Factors = [0.3f], Positions = [position] };

        Blend blend = brush.Blend;
        Assert.Equal([0.3f], blend.Factors);
        Assert.Equal([0f], blend.Positions);
    }

    public static TheoryData<Color[], float[]> InterpolationColors_InvalidStops_TestData() => new()
    {
        // At least two stops are required.
        { [Color.Red], [0f] },
        { [Color.Red], [0.5f] },
        // The first stop must be at 0 and the last at 1.
        { [Color.Red, Color.Blue], [0.5f, 1f] },
        { [Color.Red, Color.Blue], [0f, 0.5f] },
        { [Color.Red, Color.Blue], [-0.1f, 1f] },
        { [Color.Red, Color.Lime, Color.Blue], [0f, 0.5f, 0.5f] },
    };

    [Theory]
    [MemberData(nameof(InterpolationColors_InvalidStops_TestData))]
    public void InterpolationColors_InvalidStops_ThrowsArgumentException(Color[] colors, float[] positions)
    {
        // Interpolation colors need at least two stops spanning exactly 0 to 1.
        using PathGradientBrush brush = new(s_square);
        Assert.Throws<ArgumentException>(() =>
            brush.InterpolationColors = new ColorBlend { Colors = colors, Positions = positions });
    }

    public static TheoryData<float[]> InterpolationColors_InteriorPositionsNotRangeChecked_TestData() => new()
    {
        new float[] { 0f, 0.7f, 0.3f, 1f },
        new float[] { 0f, -0.5f, 0.6f, 1f },
        new float[] { 0f, 1.5f, 0.6f, 1f },
    };

    [Theory]
    [MemberData(nameof(InterpolationColors_InteriorPositionsNotRangeChecked_TestData))]
    public void InterpolationColors_InteriorPositionsNotRangeChecked_RoundTrips(float[] positions)
    {
        // Interior color stops may be out of order or outside [0, 1]; they are stored exactly as given.
        Color[] colors = [Color.Red, Color.Lime, Color.Yellow, Color.Blue];

        using PathGradientBrush brush = new(s_square);
        brush.InterpolationColors = new ColorBlend { Colors = colors, Positions = positions };

        ColorBlend colorBlend = brush.InterpolationColors;
        Assert.Equal(colors.Select(c => c.ToArgb()), colorBlend.Colors.Select(c => c.ToArgb()));
        Assert.Equal(positions, colorBlend.Positions);
    }

    [Theory]
    [InlineData(nameof(PathGradientBrush.Blend))]
    [InlineData(nameof(PathGradientBrush.SetBlendTriangularShape))]
    [InlineData(nameof(PathGradientBrush.SetSigmaBellShape))]
    public void InterpolationColors_ReplacedByBlend_ResetsToDefault(string operation)
    {
        // Setting a blend (directly or through a shape helper) discards previously set interpolation colors.
        using PathGradientBrush brush = new(s_square);
        brush.InterpolationColors = new ColorBlend { Colors = [Color.Red, Color.Blue], Positions = [0f, 1f] };
        Assert.Equal([Color.Red.ToArgb(), Color.Blue.ToArgb()], brush.InterpolationColors.Colors.Select(c => c.ToArgb()));
        Assert.Equal([0f, 1f], brush.InterpolationColors.Positions);

        switch (operation)
        {
            case nameof(PathGradientBrush.Blend):
                brush.Blend = new Blend { Factors = [0f, 1f], Positions = [0f, 1f] };
                break;
            case nameof(PathGradientBrush.SetBlendTriangularShape):
                brush.SetBlendTriangularShape(0.5f);
                break;
            default:
                brush.SetSigmaBellShape(0.5f);
                break;
        }

        ColorBlend colorBlend = brush.InterpolationColors;
        Assert.Equal([Color.Empty], colorBlend.Colors);
        Assert.Equal([0f], colorBlend.Positions);
    }

    public static TheoryData<float, float, float[], float[]> SetBlendTriangularShape_Scale_TestData() => new()
    {
        { 0.25f, 0.4f, [0f, 0.4f, 0f], [0f, 0.25f, 1f] },
        { 0.25f, 0f, [0f, 0f, 0f], [0f, 0.25f, 1f] },
        { 0.25f, 1f, [0f, 1f, 0f], [0f, 0.25f, 1f] },
        { 0f, 0.4f, [0.4f, 0f], [0f, 1f] },
        { 1f, 0.4f, [0f, 0.4f], [0f, 1f] },
    };

    [Theory]
    [MemberData(nameof(SetBlendTriangularShape_Scale_TestData))]
    public void SetBlendTriangularShape_Scale_SetsPeakFactor(float focus, float scale, float[] expectedFactors, float[] expectedPositions)
    {
        // The triangular blend peaks at the focus position with a factor equal to the scale.
        using PathGradientBrush brush = new(s_square);
        brush.SetBlendTriangularShape(focus, scale);

        Blend blend = brush.Blend;
        Assert.Equal(expectedFactors.Length, blend.Factors.Length);
        for (int i = 0; i < expectedFactors.Length; i++)
        {
            Assert.Equal(expectedFactors[i], blend.Factors[i], 1e-6f);
        }

        Assert.Equal(expectedPositions, blend.Positions);
    }

    [Theory]
    [InlineData(0.25f, 0.4f)]
    [InlineData(0.5f, 0.75f)]
    [InlineData(0.5f, 0f)]
    [InlineData(0f, 0.4f)]
    [InlineData(1f, 0.4f)]
    public void SetSigmaBellShape_Scale_PeaksAtFocus(float focus, float scale)
    {
        // The bell curve spans positions 0 to 1 in order, peaks at the focus with a factor equal to
        // the scale, and never exceeds the scale.
        using PathGradientBrush brush = new(s_square);
        brush.SetSigmaBellShape(focus, scale);

        Blend blend = brush.Blend;
        float[] factors = blend.Factors;
        float[] positions = blend.Positions;

        Assert.Equal(factors.Length, positions.Length);
        Assert.Equal(0f, positions[0]);
        Assert.Equal(1f, positions[^1]);
        for (int i = 1; i < positions.Length; i++)
        {
            Assert.True(positions[i] >= positions[i - 1], $"Positions are not ordered at index {i}.");
        }

        Assert.All(factors, factor => Assert.InRange(factor, 0f, scale + 1e-6f));

        int peak = Array.IndexOf(positions, focus);
        Assert.True(peak >= 0, "The focus is not one of the blend positions.");
        Assert.Equal(scale, factors[peak], 1e-6f);

        if (focus == 0f)
        {
            Assert.Equal(256, factors.Length);
            Assert.Equal(0f, factors[^1], 1e-6f);
        }
        else if (focus == 1f)
        {
            Assert.Equal(256, factors.Length);
            Assert.Equal(0f, factors[0], 1e-6f);
        }
        else
        {
            Assert.Equal(511, factors.Length);
            Assert.Equal(0f, factors[0], 1e-6f);
            Assert.Equal(0f, factors[^1], 1e-6f);
        }
    }

    public static TheoryData<float, float> Shape_OutOfRange_TestData() => new()
    {
        { -0.0001f, 1f },
        { 1.0001f, 1f },
        { float.PositiveInfinity, 1f },
        { float.NegativeInfinity, 1f },
        { 0.5f, -0.0001f },
        { 0.5f, 1.0001f },
        { 0.5f, float.PositiveInfinity },
        { 0.5f, float.NegativeInfinity },
    };

    [Theory]
    [MemberData(nameof(Shape_OutOfRange_TestData))]
    public void SetBlendTriangularShape_OutOfRange_ThrowsArgumentException(float focus, float scale)
    {
        // Focus and scale must both lie within [0, 1], including just past either bound.
        using PathGradientBrush brush = new(s_square);
        Assert.Throws<ArgumentException>(() => brush.SetBlendTriangularShape(focus, scale));
    }

    [Theory]
    [MemberData(nameof(Shape_OutOfRange_TestData))]
    public void SetSigmaBellShape_OutOfRange_ThrowsArgumentException(float focus, float scale)
    {
        // Focus and scale must both lie within [0, 1], including just past either bound.
        using PathGradientBrush brush = new(s_square);
        Assert.Throws<ArgumentException>(() => brush.SetSigmaBellShape(focus, scale));
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(1f, 1f)]
    [InlineData(0.5f, 0f)]
    [InlineData(-1f, -0.5f)]
    [InlineData(5f, 100f)]
    [InlineData(float.PositiveInfinity, float.NegativeInfinity)]
    public void FocusScales_AnyFiniteOrInfiniteValue_RoundTrips(float x, float y)
    {
        // Unlike the blend shape helpers, focus scales are not range checked.
        using PathGradientBrush brush = new(s_square);
        brush.FocusScales = new PointF(x, y);
        Assert.Equal(new PointF(x, y), brush.FocusScales);
    }

    [Fact]
    public void Fill_DefaultBlend_FallsOffLinearlyFromCenter()
    {
        // Without a blend, color moves linearly from the center color to the surround color.
        using Bitmap bitmap = RenderSquare(brush => { });

        AssertPixel(bitmap, 50, 50, 255);
        AssertPixel(bitmap, 75, 50, 127);
        AssertPixel(bitmap, 95, 50, 25);
    }

    [Theory]
    [InlineData(1f, 254, 50)]
    [InlineData(0.5f, 127, 25)]
    public void Fill_TriangularShape_PeaksHalfwayScaledByScale(float scale, int expectedPeak, int expectedNearEdge)
    {
        // A triangular blend focused at 0.5 is the surround color at the center, peaks halfway to the
        // boundary with the scale's share of the center color and falls off again toward the boundary.
        using Bitmap bitmap = RenderSquare(brush => brush.SetBlendTriangularShape(0.5f, scale));

        AssertPixel(bitmap, 50, 50, 0);
        AssertPixel(bitmap, 75, 50, expectedPeak);
        AssertPixel(bitmap, 95, 50, expectedNearEdge);
    }

    [Fact]
    public void Fill_SigmaBellShape_FallsOffFasterThanTriangular()
    {
        // A bell-shaped blend focused at 0.5 matches the triangular peak but falls off along a sigmoid,
        // so samples near the ends are darker than the triangular blend (103 at x = 60, 50 at x = 95).
        using Bitmap bitmap = RenderSquare(brush => brush.SetSigmaBellShape(0.5f));

        AssertPixel(bitmap, 50, 50, 0);
        AssertPixel(bitmap, 60, 50, 87);
        AssertPixel(bitmap, 75, 50, 255);
        AssertPixel(bitmap, 95, 50, 24);
    }

    [Fact]
    public void Fill_StepBlend_SwitchesColorAtStepPosition()
    {
        // Factors 0, 0, 1, 1 at positions 0, 0.5, 0.5, 1 produce a hard step halfway between boundary
        // and center.
        using Bitmap bitmap = RenderSquare(brush =>
            brush.Blend = new Blend { Factors = [0f, 0f, 1f, 1f], Positions = [0f, 0.5f, 0.5f, 1f] });

        AssertPixel(bitmap, 50, 50, 255);
        AssertPixel(bitmap, 60, 50, 255);
        AssertPixel(bitmap, 70, 50, 255);
        AssertPixel(bitmap, 80, 50, 0);
        AssertPixel(bitmap, 95, 50, 0);
    }

    [Fact]
    public void Fill_ConstantBlend_UsesSameFactorEverywhere()
    {
        // A constant factor of 0.5 mixes center and surround colors equally across the whole shape.
        using Bitmap bitmap = RenderSquare(brush =>
            brush.Blend = new Blend { Factors = [0.5f, 0.5f], Positions = [0f, 1f] });

        AssertPixel(bitmap, 50, 50, 128);
        AssertPixel(bitmap, 75, 50, 128);
        AssertPixel(bitmap, 95, 50, 128);
        AssertPixel(bitmap, 25, 25, 128);
    }

    [Fact]
    public void Fill_InterpolationColors_OverrideBlendAndCenterAndSurroundColors()
    {
        // Interpolation colors map position 0 (boundary) through 1 (center) to the color stops and take
        // precedence over a previously set blend and over the center and surround colors.
        using Bitmap bitmap = RenderSquare(brush =>
        {
            brush.Blend = new Blend { Factors = [0f, 0f, 1f, 1f], Positions = [0f, 0.5f, 0.5f, 1f] };
            brush.InterpolationColors = new ColorBlend
            {
                Colors = [Color.Red, Color.Lime, Color.Blue],
                Positions = [0f, 0.5f, 1f]
            };
        });

        AssertPixel(bitmap, 50, 50, Color.FromArgb(0, 0, 255));
        AssertPixel(bitmap, 60, 50, Color.FromArgb(0, 103, 152));
        AssertPixel(bitmap, 75, 50, Color.FromArgb(1, 254, 0));
        AssertPixel(bitmap, 95, 50, Color.FromArgb(205, 50, 0));
    }

    [Fact]
    public void Fill_InterpolationColors_HonorOffCenterStopPosition()
    {
        // A color stop at position 0.25 is reached a quarter of the way from the boundary (x = 87.5), not
        // at the evenly spaced midpoint; the midpoint (x = 75) lies a third of the way from lime to blue.
        using Bitmap bitmap = RenderSquare(brush =>
            brush.InterpolationColors = new ColorBlend
            {
                Colors = [Color.Red, Color.Lime, Color.Blue],
                Positions = [0f, 0.25f, 1f]
            });

        AssertPixel(bitmap, 50, 50, Color.FromArgb(0, 0, 255));
        AssertPixel(bitmap, 75, 50, Color.FromArgb(0, 171, 84));
        AssertPixel(bitmap, 87, 50, Color.FromArgb(0, 251, 4));
        AssertPixel(bitmap, 95, 50, Color.FromArgb(154, 101, 0));
    }

    [Theory]
    [InlineData(0.5f, 0.5f, 255, 255, 132)]
    [InlineData(0.5f, 0f, 255, 153, 132)]
    [InlineData(0f, 0.5f, 153, 255, 67)]
    [InlineData(1f, 1f, 255, 255, 255)]
    public void Fill_FocusScales_ExpandCenterColorRegionPerAxis(
        float scaleX,
        float scaleY,
        int expectedRight,
        int expectedBelow,
        int expectedNearEdge)
    {
        // Focus scales stretch the solid center color region horizontally and vertically by the
        // given fractions of the shape, independently per axis, and compress the falloff outside it.
        using Bitmap bitmap = RenderSquare(brush => brush.FocusScales = new PointF(scaleX, scaleY));

        AssertPixel(bitmap, 50, 50, 255);
        AssertPixel(bitmap, 70, 50, expectedRight);
        AssertPixel(bitmap, 50, 70, expectedBelow);
        AssertPixel(bitmap, 87, 50, expectedNearEdge);
    }

    [Fact]
    public void Fill_FocusScalesWithTriangularShape_AppliesBlendOutsideFocusRegion()
    {
        // With focus scales the blend spans only the band between the focus region and the boundary.
        // A triangular blend focused at 0.5 is therefore the surround color inside the focus region and
        // peaks halfway between the focus region edge (x = 75) and the boundary (x = 100).
        using Bitmap bitmap = RenderSquare(brush =>
        {
            brush.FocusScales = new PointF(0.5f, 0.5f);
            brush.SetBlendTriangularShape(0.5f);
        });

        AssertPixel(bitmap, 50, 50, 0);
        AssertPixel(bitmap, 70, 50, 0);
        AssertPixel(bitmap, 80, 50, 103);
        AssertPixel(bitmap, 87, 50, 245);
        AssertPixel(bitmap, 95, 50, 103);
    }

    [Fact]
    public void Fill_CenterPoint_MovesCenterColorPeak()
    {
        // Moving the center point moves where the center color is sampled; distances are measured
        // from the new center to the boundary in each direction.
        using Bitmap bitmap = RenderSquare(brush => brush.CenterPoint = new PointF(75, 50));

        AssertPixel(bitmap, 75, 50, 255);
        AssertPixel(bitmap, 50, 50, 170);
        AssertPixel(bitmap, 25, 50, 85);
        AssertPixel(bitmap, 87, 50, 132);
    }

    [Fact]
    public void Fill_SurroundColors_InterpolateBetweenVertices()
    {
        // Each surround color belongs to the matching path point; the boundary mixes adjacent vertex
        // colors and the interior blends toward the center color.
        using Bitmap bitmap = RenderSquare(brush =>
            brush.SurroundColors = [Color.Red, Color.Lime, Color.Blue, Color.Yellow]);

        AssertPixel(bitmap, 1, 1, Color.FromArgb(255, 5, 5));
        AssertPixel(bitmap, 98, 1, Color.FromArgb(8, 252, 5));
        AssertPixel(bitmap, 98, 98, Color.FromArgb(10, 10, 255));
        AssertPixel(bitmap, 1, 98, Color.FromArgb(255, 252, 5));
        AssertPixel(bitmap, 50, 1, Color.FromArgb(130, 130, 5));
        AssertPixel(bitmap, 50, 50, Color.White);
    }

    [Fact]
    public void Fill_FewerSurroundColorsThanPoints_RepeatsLastColor()
    {
        // When fewer surround colors than path points are given, the remaining points use the last color.
        using Bitmap bitmap = RenderSquare(brush => brush.SurroundColors = [Color.Red, Color.Blue]);

        AssertPixel(bitmap, 1, 1, Color.FromArgb(255, 5, 5));
        AssertPixel(bitmap, 98, 1, Color.FromArgb(8, 5, 252));
        AssertPixel(bitmap, 98, 98, Color.FromArgb(10, 10, 255));
        AssertPixel(bitmap, 1, 98, Color.FromArgb(8, 5, 252));
    }

    private static Bitmap RenderSquare(Action<PathGradientBrush> configure)
    {
        using PathGradientBrush brush = new(s_square)
        {
            CenterColor = Color.White,
            SurroundColors = [Color.Black]
        };

        configure(brush);

        Bitmap bitmap = new(Size, Size);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.FillRectangle(brush, 0, 0, Size, Size);
        return bitmap;
    }

    private static void AssertPixel(Bitmap bitmap, int x, int y, int expectedGray) =>
        AssertPixel(bitmap, x, y, Color.FromArgb(expectedGray, expectedGray, expectedGray));

    private static void AssertPixel(Bitmap bitmap, int x, int y, Color expected)
    {
        Color actual = bitmap.GetPixel(x, y);
        string message = $"Pixel ({x}, {y}) is {actual}, expected about {expected}.";
        Assert.True(actual.A == 255, message);
        Assert.True(Math.Abs(actual.R - expected.R) <= ColorTolerance, message);
        Assert.True(Math.Abs(actual.G - expected.G) <= ColorTolerance, message);
        Assert.True(Math.Abs(actual.B - expected.B) <= ColorTolerance, message);
    }
}
