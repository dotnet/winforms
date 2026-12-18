// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class ColorBlendTests
{
    [Fact]
    public void Ctor_Default()
    {
        ColorBlend blend = new();
        Assert.Equal(new Color[1], blend.Colors);
        Assert.Equal(new float[1], blend.Positions);
    }

    [Fact]
    public void Ctor_Default_CreatesSeparateArraysForEachInstance()
    {
        // Each default blend gets its own single-stop arrays, so editing one blend never changes another.
        ColorBlend first = new();
        ColorBlend second = new();

        Assert.NotSame(first.Colors, second.Colors);
        Assert.NotSame(first.Positions, second.Positions);

        first.Colors[0] = Color.Red;
        first.Positions[0] = 0.5f;

        Assert.True(second.Colors[0].IsEmpty);
        Assert.Equal(0f, second.Positions[0]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(16)]
    public void Ctor_Count(int count)
    {
        // A count-constructed blend has count empty colors and count zero positions, ready to be filled in place.
        ColorBlend blend = new(count);
        Assert.Equal(new Color[count], blend.Colors);
        Assert.Equal(new float[count], blend.Positions);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Ctor_Count_CreatesSeparateArraysForEachInstance(int count)
    {
        // Each count-constructed blend gets its own arrays, so filling one blend never changes another of the same size.
        ColorBlend first = new(count);
        ColorBlend second = new(count);

        Assert.NotSame(first.Colors, second.Colors);
        Assert.NotSame(first.Positions, second.Positions);

        first.Colors[count - 1] = Color.Red;
        first.Positions[count - 1] = 1f;

        Assert.Equal(new Color[count], second.Colors);
        Assert.Equal(new float[count], second.Positions);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Ctor_InvalidCount_ThrowsOverflowException(int count)
    {
        // A negative count cannot size the color and position arrays.
        Assert.Throws<OverflowException>(() => new ColorBlend(count));
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(PlatformDetection), SkipUnless = nameof(PlatformDetection.IsNotIntMaxValueArrayIndexSupported))]
    public void Ctor_LargeCount_ThrowsOutOfMemoryException()
    {
        Assert.Throws<OutOfMemoryException>(() => new ColorBlend(int.MaxValue));
    }

    [Fact]
    public void Colors_Set_GetReturnsExpected()
    {
        ColorBlend blend = new() { Colors = null };
        Assert.Null(blend.Colors);

        blend.Colors = new Color[10];
        Assert.Equal(new Color[10], blend.Colors);
    }

    [Fact]
    public void Positions_Set_GetReturnsExpected()
    {
        ColorBlend blend = new() { Positions = null };
        Assert.Null(blend.Positions);

        blend.Positions = new float[10];
        Assert.Equal(new float[10], blend.Positions);
    }

    [Fact]
    public void Colors_Set_SharesCallerArray()
    {
        // The blend keeps the caller's array, so edits made through either reference are visible through the other.
        Color[] colors = [Color.Red, Color.FromArgb(0x80, 1, 2, 3), Color.Empty];
        ColorBlend blend = new() { Colors = colors };

        Assert.Same(colors, blend.Colors);
        Assert.Same(blend.Colors, blend.Colors);

        colors[1] = Color.Blue;
        Assert.Equal(Color.Blue, blend.Colors[1]);

        blend.Colors[2] = Color.Lime;
        Assert.Equal(Color.Lime, colors[2]);
    }

    [Fact]
    public void Positions_Set_SharesCallerArray()
    {
        // The blend keeps the caller's array, so edits made through either reference are visible through the other.
        float[] positions = [0f, 0.25f, 1f];
        ColorBlend blend = new() { Positions = positions };

        Assert.Same(positions, blend.Positions);
        Assert.Same(blend.Positions, blend.Positions);

        positions[1] = 0.75f;
        Assert.Equal(0.75f, blend.Positions[1]);

        blend.Positions[2] = 0.5f;
        Assert.Equal(0.5f, positions[2]);
    }

    [Fact]
    public void ColorsAndPositions_Set_AreIndependentAndNotValidated()
    {
        // The blend itself is a plain container: it neither resizes one array to match the other nor
        // range-checks positions. Validation is left to the brush that consumes the blend.
        ColorBlend blend = new(2);
        float[] originalPositions = blend.Positions;

        Color[] colors = [Color.Red, Color.Green, Color.Blue];
        blend.Colors = colors;
        Assert.Same(originalPositions, blend.Positions);
        Assert.Equal(2, blend.Positions.Length);

        float[] positions = [float.NaN, -1f, 2f, float.PositiveInfinity, float.NegativeInfinity];
        blend.Positions = positions;
        Assert.Same(colors, blend.Colors);
        Assert.Equal([float.NaN, -1f, 2f, float.PositiveInfinity, float.NegativeInfinity], blend.Positions);

        blend.Colors = [];
        Assert.Empty(blend.Colors);
        Assert.Same(positions, blend.Positions);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    [InlineData(true, 3)]
    public void InterpolationColors_SetCountConstructedBlend_RequiresFilledPositions(bool pathGradient, int count)
    {
        // A count-constructed blend has every position at zero, which no gradient brush accepts. Filling the
        // existing arrays in place turns the same blend into valid color stops.
        using Brush brush = CreateGradientBrush(pathGradient);
        ColorBlend blend = new(count);

        Assert.Throws<ArgumentException>(() => SetInterpolationColors(brush, blend));

        Color[] expectedColors = [Color.Red, Color.Lime, Color.Blue];
        float[] expectedPositions = count == 2 ? [0f, 1f] : [0f, 0.5f, 1f];
        for (int i = 0; i < count; i++)
        {
            blend.Colors[i] = expectedColors[i];
            blend.Positions[i] = expectedPositions[i];
        }

        SetInterpolationColors(brush, blend);

        ColorBlend result = GetInterpolationColors(brush);
        Assert.Equal(expectedColors.Take(count).Select(c => c.ToArgb()), result.Colors.Select(c => c.ToArgb()));
        Assert.Equal(expectedPositions, result.Positions);
        Assert.Equal(expectedPositions, blend.Positions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InterpolationColors_SetThenMutateBlend_BrushKeepsAssignedStops(bool pathGradient)
    {
        // A brush copies the blend's stops when they are assigned. Later edits to the same blend do not change
        // the brush until the blend is assigned again.
        using Brush brush = CreateGradientBrush(pathGradient);
        ColorBlend blend = new()
        {
            Colors = [Color.Red, Color.Lime, Color.Blue],
            Positions = [0f, 0.5f, 1f]
        };

        SetInterpolationColors(brush, blend);
        blend.Colors[1] = Color.Yellow;
        blend.Positions[1] = 0.25f;

        ColorBlend result = GetInterpolationColors(brush);
        Assert.Equal([Color.Red.ToArgb(), Color.Lime.ToArgb(), Color.Blue.ToArgb()], result.Colors.Select(c => c.ToArgb()));
        Assert.Equal([0f, 0.5f, 1f], result.Positions);

        SetInterpolationColors(brush, blend);

        result = GetInterpolationColors(brush);
        Assert.Equal([Color.Red.ToArgb(), Color.Yellow.ToArgb(), Color.Blue.ToArgb()], result.Colors.Select(c => c.ToArgb()));
        Assert.Equal([0f, 0.25f, 1f], result.Positions);
    }

    private static Brush CreateGradientBrush(bool pathGradient) => pathGradient
        ? new PathGradientBrush([new Point(0, 0), new Point(10, 0), new Point(10, 10), new Point(0, 10)])
        : new LinearGradientBrush(new Rectangle(0, 0, 10, 10), Color.Black, Color.White, 0f);

    private static void SetInterpolationColors(Brush brush, ColorBlend blend)
    {
        if (brush is PathGradientBrush pathBrush)
        {
            pathBrush.InterpolationColors = blend;
        }
        else
        {
            ((LinearGradientBrush)brush).InterpolationColors = blend;
        }
    }

    private static ColorBlend GetInterpolationColors(Brush brush) => brush is PathGradientBrush pathBrush
        ? pathBrush.InterpolationColors
        : ((LinearGradientBrush)brush).InterpolationColors;
}
