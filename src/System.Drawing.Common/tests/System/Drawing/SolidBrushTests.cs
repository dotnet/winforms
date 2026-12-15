// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace System.Drawing.Tests;

public class SolidBrushTests
{
    public static IEnumerable<TheoryDataRow<Color, Color>> Colors_TestData()
    {
        yield return new(default, Color.FromArgb(0));
        yield return new(Color.PapayaWhip, Color.PapayaWhip);
        yield return new(Color.FromArgb(128, 10, 20, 30), Color.FromArgb(128, 10, 20, 30));
        yield return new(Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
        yield return new(Color.Transparent, Color.Transparent);
        yield return new(SystemColors.Window, SystemColors.Window);
    }

    // The constructor keeps the exact color it was given, including partial or zero alpha,
    // known colors and system colors, and the native brush fills with that color.
    [Theory]
    [MemberData(nameof(Colors_TestData))]
    public void Ctor_Color(Color color, Color expectedColor)
    {
        using SolidBrush brush = new(color);
        Assert.Equal(expectedColor, brush.Color);
        AssertFillsWith(brush, expectedColor);
    }

    [Fact]
    public void Clone_Color_ReturnsClone()
    {
        SolidBrush brush = new(Color.PeachPuff);
        SolidBrush clone = Assert.IsType<SolidBrush>(brush.Clone());

        Assert.NotSame(clone, brush);
        Assert.Equal(brush.Color.ToArgb(), clone.Color.ToArgb());

        // Known colors are not preserved across clones.
        Assert.NotEqual(Color.PeachPuff, clone.Color);

        // Modifying the original brush should not modify the clone.
        brush.Color = Color.PapayaWhip;
        Assert.NotEqual(Color.PapayaWhip, clone.Color);
    }

    [Fact]
    public void Clone_ImmutableColor_ReturnsMutableClone()
    {
        SolidBrush brush = Assert.IsType<SolidBrush>(Brushes.Bisque);
        SolidBrush clone = Assert.IsType<SolidBrush>(brush.Clone());

        clone.Color = SystemColors.AppWorkspace;
        Assert.Equal(SystemColors.AppWorkspace, clone.Color);
        Assert.Equal(Color.Bisque, brush.Color);
    }

    // A clone of a translucent brush keeps the alpha channel and fills exactly like the original.
    [Fact]
    public void Clone_AlphaColor_PreservesArgbAndFill()
    {
        Color color = Color.FromArgb(77, 200, 100, 50);
        using SolidBrush brush = new(color);
        using SolidBrush clone = Assert.IsType<SolidBrush>(brush.Clone());

        Assert.Equal(color.ToArgb(), clone.Color.ToArgb());
        AssertFillsWith(clone, color);
    }

    // Changing the color of a clone changes only the clone; the original keeps its color and fill.
    [Fact]
    public void Clone_ModifyClone_DoesNotAffectOriginal()
    {
        Color originalColor = Color.FromArgb(200, 1, 2, 3);
        Color newColor = Color.FromArgb(60, 250, 128, 0);
        using SolidBrush brush = new(originalColor);
        using SolidBrush clone = Assert.IsType<SolidBrush>(brush.Clone());

        clone.Color = newColor;

        Assert.Equal(newColor, clone.Color);
        AssertFillsWith(clone, newColor);
        Assert.Equal(originalColor, brush.Color);
        AssertFillsWith(brush, originalColor);
    }

    // Disposing a clone leaves the original usable, and disposing the original leaves a clone usable.
    [Fact]
    public void Clone_Dispose_OtherBrushRemainsUsable()
    {
        using SolidBrush brush = new(Color.Coral);
        SolidBrush disposedClone = Assert.IsType<SolidBrush>(brush.Clone());
        disposedClone.Dispose();

        brush.Color = Color.SeaGreen;
        AssertFillsWith(brush, Color.SeaGreen);

        using SolidBrush clone = Assert.IsType<SolidBrush>(brush.Clone());
        brush.Dispose();

        clone.Color = Color.SlateBlue;
        Assert.Equal(Color.SlateBlue, clone.Color);
        AssertFillsWith(clone, Color.SlateBlue);
    }

    // A clone reads its color lazily from the native brush, so disposing it before the first
    // read leaves no cached color and the getter fails.
    [Fact]
    public void Clone_DisposedBeforeColorRead_GetThrowsArgumentException()
    {
        using SolidBrush brush = new(Color.Tomato);
        SolidBrush clone = Assert.IsType<SolidBrush>(brush.Clone());
        clone.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => clone.Color);
    }

    // A clone whose color was read before disposal keeps returning that cached color afterward.
    [Fact]
    public void Clone_ColorReadBeforeDispose_GetReturnsCachedColor()
    {
        Color color = Color.FromArgb(150, 40, 80, 120);
        using SolidBrush brush = new(color);
        SolidBrush clone = Assert.IsType<SolidBrush>(brush.Clone());
        Assert.Equal(color.ToArgb(), clone.Color.ToArgb());
        clone.Dispose();

        Assert.Equal(color.ToArgb(), clone.Color.ToArgb());
    }

    [Fact]
    public void Clone_Disposed_ThrowsArgumentException()
    {
        SolidBrush brush = new(Color.LavenderBlush);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, brush.Clone);
    }

    [Fact]
    public void Color_EmptyAndGetDisposed_ThrowsArgumentException()
    {
        SolidBrush brush = new(default(Color));
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Color);
    }

    [Fact]
    public void Color_NonEmptyAndGetDisposed_ReturnsExpected()
    {
        SolidBrush brush = new(Color.Aquamarine);
        brush.Dispose();

        Assert.Equal(Color.Aquamarine, brush.Color);
    }

    public static IEnumerable<TheoryDataRow<Color>> Color_Set_TestData()
    {
        yield return new(Color.GhostWhite);
        yield return new(Color.FromArgb(128, 10, 20, 30));
        yield return new(Color.FromArgb(1, 255, 0, 0));
        yield return new(Color.FromArgb(0, 0, 0, 255));
        yield return new(Color.FromArgb(255, 0, 0, 0));
        yield return new(Color.Transparent);
        yield return new(SystemColors.ControlText);
    }

    // Setting the color round-trips the exact value, including alpha and system colors,
    // and later fills use the new ARGB value.
    [Theory]
    [MemberData(nameof(Color_Set_TestData))]
    public void Color_SetValid_GetReturnsExpected(Color value)
    {
        using SolidBrush brush = new(Color.Goldenrod) { Color = value };
        Assert.Equal(value, brush.Color);
        AssertFillsWith(brush, value);
    }

    // Setting the color several times keeps only the latest value for both the getter and fills.
    [Fact]
    public void Color_SetMultipleTimes_UsesLatestValue()
    {
        Color latestColor = Color.FromArgb(200, 150, 100, 50);
        using SolidBrush brush = new(Color.FromArgb(10, 20, 30, 40));
        brush.Color = Color.FromArgb(90, 80, 70, 60);
        brush.Color = latestColor;

        Assert.Equal(latestColor, brush.Color);
        AssertFillsWith(brush, latestColor);
    }

    [Fact]
    public void Color_SetDisposed_ThrowsArgumentException()
    {
        SolidBrush brush = new(default(Color));
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Color = Color.WhiteSmoke);
    }

    // Setting a different color on a disposed brush fails and keeps the cached color.
    [Fact]
    public void Color_SetDifferentNonEmptyDisposed_ThrowsArgumentException()
    {
        SolidBrush brush = new(Color.Aquamarine);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.Color = Color.FromArgb(128, Color.Aquamarine));
        Assert.Equal(Color.Aquamarine, brush.Color);
    }

    // Setting the cached color again on a disposed brush does nothing because the value is unchanged.
    [Fact]
    public void Color_SetSameNonEmptyDisposed_DoesNotThrow()
    {
        SolidBrush brush = new(Color.Aquamarine);
        brush.Dispose();

        brush.Color = Color.Aquamarine;
        Assert.Equal(Color.Aquamarine, brush.Color);
    }

    [Fact]
    public void Color_SetImmutable_ThrowsArgumentException()
    {
        SolidBrush brush = Assert.IsType<SolidBrush>(SystemBrushes.ActiveBorder);
        AssertExtensions.Throws<ArgumentException>(null, () => brush.Color = Color.AntiqueWhite);
    }

    [Fact]
    public void Dispose_MultipleTimes_Success()
    {
        SolidBrush brush = new(Color.Plum);
        brush.Dispose();
        brush.Dispose();
    }

    [Fact]
    public void Dispose_SetImmutable_ThrowsArgumentException()
    {
        SolidBrush brush = Assert.IsType<SolidBrush>(SystemBrushes.ActiveBorder);
        AssertExtensions.Throws<ArgumentException>(null, brush.Dispose);
    }

    private static void AssertFillsWith(SolidBrush brush, Color expected)
    {
        // A clone has no cached color and reads it from the native brush, which verifies the exact
        // ARGB value GDI+ holds even where pixel storage loses precision or drops the color channels.
        using (SolidBrush nativeColorReader = Assert.IsType<SolidBrush>(brush.Clone()))
        {
            Assert.Equal(expected.ToArgb(), nativeColorReader.Color.ToArgb());
        }

        using Bitmap filled = new(3, 3, PixelFormat.Format32bppArgb);
        using Bitmap reference = new(3, 3, PixelFormat.Format32bppArgb);

        using (Graphics graphics = Graphics.FromImage(filled))
        {
            // Start from an opaque color so a transparent fill is distinguishable from no fill.
            graphics.Clear(Color.FromArgb(255, 17, 34, 51));

            // Copy the brush color into the bitmap without blending so the alpha channel is kept.
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.FillRectangle(brush, 0, 0, 3, 3);
        }

        using (Graphics graphics = Graphics.FromImage(reference))
        {
            graphics.Clear(expected);
        }

        // GDI+ stores translucent pixels with premultiplied precision, so compare the color
        // channels with a clear of the expected color instead of the raw Color value.
        Color actualPixel = filled.GetPixel(1, 1);
        Assert.Equal(expected.A, actualPixel.A);
        Assert.Equal(reference.GetPixel(1, 1).ToArgb(), actualPixel.ToArgb());
    }
}
