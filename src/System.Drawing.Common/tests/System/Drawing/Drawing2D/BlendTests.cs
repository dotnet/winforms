// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class BlendTests
{
    [Fact]
    public void Ctor_Default()
    {
        // The default blend holds one zero factor at one zero position, in two separate arrays.
        Blend blend = new();
        Assert.Equal(new float[1], blend.Factors);
        Assert.Equal(new float[1], blend.Positions);
        Assert.NotSame(blend.Factors, blend.Positions);
    }

    [Fact]
    public void Ctor_Default_AllocatesNewArraysPerInstance()
    {
        // Each blend gets its own arrays, so changing one blend never changes another.
        Blend first = new();
        Blend second = new();
        Assert.NotSame(first.Factors, second.Factors);
        Assert.NotSame(first.Positions, second.Positions);

        first.Factors[0] = 0.5f;
        first.Positions[0] = 0.25f;
        Assert.Equal(new float[1], second.Factors);
        Assert.Equal(new float[1], second.Positions);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(16)]
    public void Ctor_Count(int count)
    {
        // The count constructor allocates zero-filled arrays of exactly that length; non-empty ones are separate.
        Blend blend = new(count);
        Assert.Equal(new float[count], blend.Factors);
        Assert.Equal(new float[count], blend.Positions);
        if (count > 0)
        {
            Assert.NotSame(blend.Factors, blend.Positions);
        }
    }

    [Fact]
    public void Ctor_Count_AllocatesNewArraysPerInstance()
    {
        // Two blends of the same size must not share arrays.
        Assert.NotSame(new Blend(3).Factors, new Blend(3).Factors);
        Assert.NotSame(new Blend(3).Positions, new Blend(3).Positions);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Ctor_InvalidCount_ThrowsOverflowException(int count)
    {
        // A negative count cannot size an array, so allocation fails before any array is stored.
        Assert.Throws<OverflowException>(() => new Blend(count));
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(PlatformDetection), SkipUnless = nameof(PlatformDetection.IsNotIntMaxValueArrayIndexSupported))]
    public void Ctor_LargeCount_ThrowsOutOfMemoryException()
    {
        Assert.Throws<OutOfMemoryException>(() => new Blend(int.MaxValue));
    }

    [Fact]
    public void Factors_Set_GetReturnsExpected()
    {
        Blend blend = new() { Factors = null };
        Assert.Null(blend.Factors);

        blend.Factors = new float[10];
        Assert.Equal(new float[10], blend.Factors);
    }

    [Fact]
    public void Positions_Set_GetReturnsExpected()
    {
        Blend blend = new() { Positions = null };
        Assert.Null(blend.Positions);

        blend.Positions = new float[10];
        Assert.Equal(new float[10], blend.Positions);
    }

    [Fact]
    public void FactorsAndPositions_Set_StoresSameArrayWithoutCopying()
    {
        // The blend keeps the caller's arrays, so element changes on either side are visible through the blend.
        float[] factors = [0, 0.5f, 1];
        float[] positions = [0, 0.25f, 1];
        Blend blend = new() { Factors = factors, Positions = positions };

        Assert.Same(factors, blend.Factors);
        Assert.Same(positions, blend.Positions);

        factors[1] = 0.75f;
        blend.Positions[1] = 0.5f;
        Assert.Equal([0, 0.75f, 1], blend.Factors);
        Assert.Equal([0, 0.5f, 1], positions);
    }

    [Fact]
    public void FactorsAndPositions_Set_AreIndependent()
    {
        // Replacing or clearing one array leaves the other untouched.
        Blend blend = new(2);
        float[] originalPositions = blend.Positions;

        blend.Factors = [1, 0, 1];
        Assert.Same(originalPositions, blend.Positions);
        Assert.Equal(new float[2], blend.Positions);

        blend.Positions = null;
        Assert.Equal([1, 0, 1], blend.Factors);
    }

    [Theory]
    [InlineData(new float[] { }, new float[] { 0, 1 })]
    [InlineData(new float[] { 0, 1, 0 }, new float[] { 0, 1 })]
    [InlineData(new float[] { -1, float.NaN }, new float[] { float.PositiveInfinity, -5 })]
    public void FactorsAndPositions_Set_DoNotValidateConsistencyOrRange(float[] factors, float[] positions)
    {
        // The blend is a plain data holder: mismatched lengths and out-of-range values are stored as given.
        float[] expectedFactors = (float[])factors.Clone();
        float[] expectedPositions = (float[])positions.Clone();
        Blend blend = new() { Factors = factors, Positions = positions };
        Assert.Equal(expectedFactors, blend.Factors);
        Assert.Equal(expectedPositions, blend.Positions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brush_SetDefaultBlend_ReturnsSingleZeroFactor(bool pathGradient)
    {
        // The default blend (one factor, no endpoint requirement) is accepted as-is by both gradient brushes.
        using Brush brush = CreateBrush(pathGradient);
        SetBlend(brush, new Blend());

        Blend result = GetBlend(brush);
        Assert.Equal(new float[1], result.Factors);
        Assert.Equal(new float[1], result.Positions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brush_SetCountBlendWithoutPositions_ThrowsArgumentException(bool pathGradient)
    {
        // A multi-stop blend from the count constructor leaves its last position at 0, so the brush must reject
        // it until that endpoint is set to 1.
        using Brush brush = CreateBrush(pathGradient);
        Blend blend = new(3);
        AssertExtensions.Throws<ArgumentException>(null, () => SetBlend(brush, blend));

        blend.Factors[1] = 1;
        blend.Positions[1] = 0.5f;
        AssertExtensions.Throws<ArgumentException>(null, () => SetBlend(brush, blend));

        blend.Positions[2] = 1;
        SetBlend(brush, blend);
        Assert.Equal([0, 1, 0], GetBlend(brush).Factors);
        Assert.Equal([0, 0.5f, 1], GetBlend(brush).Positions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brush_SetPositionsLongerThanFactors_ThrowsArgumentException(bool pathGradient)
    {
        // The brush checks that both arrays have the same length, also when positions are the longer array.
        using Brush brush = CreateBrush(pathGradient);
        Blend blend = new() { Factors = [0, 1], Positions = [0, 0.5f, 1] };
        AssertExtensions.Throws<ArgumentException>("value", null, () => SetBlend(brush, blend));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brush_SetBlendSharingOneArray_ReturnsExpected(bool pathGradient)
    {
        // Factors and positions may be the same array instance; the brush reads each independently.
        using Brush brush = CreateBrush(pathGradient);
        float[] values = [0, 0.5f, 1];
        SetBlend(brush, new Blend { Factors = values, Positions = values });

        Blend result = GetBlend(brush);
        Assert.Equal(values, result.Factors);
        Assert.Equal(values, result.Positions);
        Assert.NotSame(result.Factors, result.Positions);
    }

    [Fact]
    public void PathGradientBrush_Blend_CopiesArraysOnSetAndGet()
    {
        // The brush copies the blend when set and returns a fresh blend on every get, so later changes to
        // either object do not reach the brush.
        using PathGradientBrush brush = new([new PointF(1, 2), new PointF(20, 30)]);
        Blend source = new() { Factors = [0, 1, 0], Positions = [0, 0.25f, 1] };
        brush.Blend = source;

        source.Factors[1] = 0.5f;
        source.Positions[1] = 0.75f;

        Blend first = brush.Blend;
        Assert.Equal([0, 1, 0], first.Factors);
        Assert.Equal([0, 0.25f, 1], first.Positions);

        first.Factors[1] = 0.25f;
        first.Positions[1] = 0.5f;

        Blend second = brush.Blend;
        Assert.NotSame(first, second);
        Assert.NotSame(first.Factors, second.Factors);
        Assert.Equal([0, 1, 0], second.Factors);
        Assert.Equal([0, 0.25f, 1], second.Positions);
    }

    private static Brush CreateBrush(bool pathGradient) => pathGradient
        ? new PathGradientBrush([new PointF(1, 2), new PointF(20, 30)])
        : new LinearGradientBrush(new Rectangle(1, 2, 3, 4), Color.Plum, Color.Red, 45, true);

    private static void SetBlend(Brush brush, Blend blend)
    {
        if (brush is PathGradientBrush pathBrush)
        {
            pathBrush.Blend = blend;
        }
        else
        {
            ((LinearGradientBrush)brush).Blend = blend;
        }
    }

    private static Blend GetBlend(Brush brush) => brush is PathGradientBrush pathBrush
        ? pathBrush.Blend
        : ((LinearGradientBrush)brush).Blend!;
}
