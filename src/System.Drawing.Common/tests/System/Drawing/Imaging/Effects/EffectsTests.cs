// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class EffectsTests
{
    // Applying sepia to the whole bitmap clamps white and gives each input channel a distinct output.
    [Fact]
    public void SepiaEffect_Apply_TransformsEachColorChannel()
    {
        using Bitmap bitmap = new(4, 1, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(0, 0, Color.White);
        bitmap.SetPixel(1, 0, Color.FromArgb(207, 0, 0));
        bitmap.SetPixel(2, 0, Color.FromArgb(0, 229, 0));
        bitmap.SetPixel(3, 0, Color.FromArgb(0, 0, 245));
        using SepiaEffect effect = new();

        bitmap.ApplyEffect(effect);

        // The expected bytes come from the sepia matrix columns for the three input channels.
        bitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(255, 255, 255, 239));
        bitmap.GetPixel(1, 0).Should().Be(Color.FromArgb(81, 72, 56));
        bitmap.GetPixel(2, 0).Should().Be(Color.FromArgb(176, 157, 122));
        bitmap.GetPixel(3, 0).Should().Be(Color.FromArgb(46, 41, 32));
    }

    // Applying sepia to an offset region changes its colors without changing alpha or touching neighboring pixels.
    [Fact]
    public void SepiaEffect_Apply_ChangesOnlyRegionAndPreservesAlpha()
    {
        using Bitmap bitmap = new(4, 4, PixelFormat.Format32bppArgb);
        FillOpaque(bitmap, Color.Green);
        bitmap.SetPixel(1, 1, Color.FromArgb(128, 207, 0, 0));
        bitmap.SetPixel(2, 1, Color.FromArgb(0, 0, 0, 0));
        bitmap.SetPixel(1, 2, Color.FromArgb(0, 229, 0));
        bitmap.SetPixel(2, 2, Color.FromArgb(0, 0, 245));
        using SepiaEffect effect = new();
        Rectangle area = new(1, 1, 2, 2);

        bitmap.ApplyEffect(effect, area);

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color expected = (x, y) switch
                {
                    (1, 1) => Color.FromArgb(128, 81, 72, 56),
                    (2, 1) => Color.FromArgb(0, 0, 0, 0),
                    (1, 2) => Color.FromArgb(176, 157, 122),
                    (2, 2) => Color.FromArgb(46, 41, 32),
                    _ => Color.Green
                };
                bitmap.GetPixel(x, y).ToArgb().Should().Be(expected.ToArgb(), $"pixel ({x}, {y})");
            }
        }
    }

    // Drawing with sepia affects the destination without modifying the source, whether drawing all or part of it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SepiaEffect_DrawImage_TransformsOnlyDrawnPixels(bool crop)
    {
        using Bitmap source = new(2, 1, PixelFormat.Format32bppArgb);
        Color blue = Color.FromArgb(0, 0, 245);
        source.SetPixel(0, 0, Color.White);
        source.SetPixel(1, 0, blue);
        using Bitmap destination = new(2, 1, PixelFormat.Format32bppArgb);
        FillOpaque(destination, Color.Magenta);
        using SepiaEffect effect = new();
        using (Graphics graphics = Graphics.FromImage(destination))
        {
            if (crop)
            {
                graphics.DrawImage(source, effect, new RectangleF(0, 0, 1, 1));
            }
            else
            {
                graphics.DrawImage(source, effect);
            }
        }

        destination.GetPixel(0, 0).Should().Be(Color.FromArgb(255, 255, 255, 239));
        Color expectedSecondPixel = crop ? Color.Magenta : Color.FromArgb(46, 41, 32);
        destination.GetPixel(1, 0).ToArgb().Should().Be(expectedSecondPixel.ToArgb());
        source.GetPixel(0, 0).ToArgb().Should().Be(Color.White.ToArgb());
        source.GetPixel(1, 0).Should().Be(blue);
    }

    // Applying an effect without an area, or with Rectangle.Empty, must change every pixel of the bitmap.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyEffect_EmptyArea_AppliesToWholeBitmap(bool passEmptyExplicitly)
    {
        using Bitmap bitmap = new(8, 9);
        FillOpaque(bitmap, Color.Red);
        using InvertEffect effect = new();

        if (passEmptyExplicitly)
        {
            bitmap.ApplyEffect(effect, Rectangle.Empty);
        }
        else
        {
            bitmap.ApplyEffect(effect);
        }

        VerifyRegion(bitmap, new Rectangle(0, 0, 8, 9), inside: Color.Cyan, outside: Color.Red);
    }

    // A non-empty area must change only the pixels inside that rectangle. Asymmetric regions, single pixels and
    // regions touching each edge prove that X, Y, width and height are each mapped to the right bitmap pixels.
    [Theory]
    [InlineData(1, 2, 3, 4)]
    [InlineData(0, 0, 1, 1)]
    [InlineData(7, 8, 1, 1)]
    [InlineData(5, 6, 3, 3)]
    [InlineData(0, 8, 8, 1)]
    [InlineData(7, 0, 1, 9)]
    [InlineData(0, 0, 8, 9)]
    public void ApplyEffect_Area_AppliesOnlyInsideArea(int x, int y, int width, int height)
    {
        using Bitmap bitmap = new(8, 9);
        FillOpaque(bitmap, Color.Red);
        using InvertEffect effect = new();

        Rectangle area = new(x, y, width, height);
        bitmap.ApplyEffect(effect, area);

        VerifyRegion(bitmap, area, inside: Color.Cyan, outside: Color.Red);
    }

    // The same effect instance can be applied repeatedly: inverting a region twice restores it, and the effect can
    // then be applied to a different bitmap.
    [Fact]
    public void ApplyEffect_ReusedEffect_AppliesEachTime()
    {
        using Bitmap first = new(8, 9);
        using Bitmap second = new(8, 9);
        FillOpaque(first, Color.Red);
        FillOpaque(second, Color.Red);
        using InvertEffect effect = new();
        Rectangle area = new(2, 1, 4, 5);

        first.ApplyEffect(effect, area);
        VerifyRegion(first, area, inside: Color.Cyan, outside: Color.Red);

        first.ApplyEffect(effect, area);
        VerifyRegion(first, area, inside: Color.Red, outside: Color.Red);

        second.ApplyEffect(effect);
        VerifyRegion(second, new Rectangle(0, 0, 8, 9), inside: Color.Cyan, outside: Color.Red);
    }

    // A null or disposed effect has no native handle. GDI+ would dereference it and crash, so it must be rejected
    // with a catchable exception before reaching GDI+, leaving the bitmap untouched.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ApplyEffect_NullOrDisposedEffect_ThrowsAndLeavesBitmapUnchanged(bool useDisposedEffect, bool useArea)
    {
        using Bitmap bitmap = new(8, 9);
        FillOpaque(bitmap, Color.Red);
        InvertEffect? effect = null;
        if (useDisposedEffect)
        {
            effect = new();
            effect.Dispose();
        }

        Rectangle area = useArea ? new(1, 2, 3, 4) : Rectangle.Empty;
        Action action = () => bitmap.ApplyEffect(effect!, area);

        if (useDisposedEffect)
        {
            action.Should().Throw<ObjectDisposedException>();
        }
        else
        {
            action.Should().Throw<ArgumentNullException>().WithParameterName("effect");
        }

        VerifyRegion(bitmap, new Rectangle(0, 0, 8, 9), inside: Color.Red, outside: Color.Red);
    }

    // Applying an effect to a disposed bitmap must be rejected without invalidating the effect, which must still
    // work on a live bitmap afterwards.
    [Fact]
    public void ApplyEffect_DisposedBitmap_ThrowsAndEffectRemainsUsable()
    {
        Bitmap disposed = new(8, 9);
        disposed.Dispose();
        using InvertEffect effect = new();

        Action wholeBitmap = () => disposed.ApplyEffect(effect);
        Action region = () => disposed.ApplyEffect(effect, new Rectangle(1, 2, 3, 4));

        wholeBitmap.Should().Throw<ArgumentException>();
        region.Should().Throw<ArgumentException>();

        using Bitmap bitmap = new(8, 9);
        FillOpaque(bitmap, Color.Red);
        bitmap.ApplyEffect(effect, new Rectangle(1, 2, 3, 4));
        VerifyRegion(bitmap, new Rectangle(1, 2, 3, 4), inside: Color.Cyan, outside: Color.Red);
    }

    private static void FillOpaque(Bitmap bitmap, Color color)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, color);
            }
        }
    }

    private static void VerifyRegion(Bitmap bitmap, Rectangle area, Color inside, Color outside)
    {
        bitmap.Size.Should().Be(new Size(8, 9));

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color expected = area.Contains(x, y) ? inside : outside;
                bitmap.GetPixel(x, y).ToArgb().Should().Be(expected.ToArgb(), $"pixel ({x}, {y}) for area {area}");
            }
        }
    }

    [Theory]
    [InlineData(CurveChannel.All, 0)]
    [InlineData(CurveChannel.Red, 0)]
    [InlineData(CurveChannel.Green, 0)]
    [InlineData(CurveChannel.Blue, 0)]
    [InlineData(CurveChannel.All, 254)]
    [InlineData(CurveChannel.Red, 254)]
    [InlineData(CurveChannel.Green, 254)]
    [InlineData(CurveChannel.Blue, 254)]
    public void BlackSaturationEffect_Apply(CurveChannel channel, int blackPoint)
    {
        using Bitmap bitmap = new(10, 10);
        using BlackSaturationCurveEffect effect = new(channel, blackPoint);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(255)]
    public void BlackSaturationEffect_Apply_Invalid(int blackPoint)
    {
        Action action = () => _ = new BlackSaturationCurveEffect(CurveChannel.All, blackPoint);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(CurveChannel.All, 1)]
    [InlineData(CurveChannel.Red, 1)]
    [InlineData(CurveChannel.Green, 1)]
    [InlineData(CurveChannel.Blue, 1)]
    [InlineData(CurveChannel.All, 255)]
    [InlineData(CurveChannel.Red, 255)]
    [InlineData(CurveChannel.Green, 255)]
    [InlineData(CurveChannel.Blue, 255)]
    public void WhiteSaturationEffect_Apply(CurveChannel channel, int whitePoint)
    {
        using Bitmap bitmap = new(10, 10);
        using WhiteSaturationCurveEffect effect = new(channel, whitePoint);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(256)]
    public void WhiteSaturationEffect_Apply_Invalid(int whitePoint)
    {
        Action action = () => _ = new WhiteSaturationCurveEffect(CurveChannel.All, whitePoint);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0.0f, true)]
    [InlineData(0.0f, false)]
    [InlineData(256.0f, true)]
    [InlineData(256.0f, false)]
    public void BlurEffect_Apply(float radius, bool expandEdge)
    {
        using Bitmap bitmap = new(10, 10);
        using BlurEffect effect = new(radius, expandEdge);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-0.1f, true)]
    [InlineData(-0.1f, false)]
    [InlineData(257.0f, true)]
    [InlineData(257.0f, false)]
    public void BlurEffect_Apply_Invalid(float radius, bool expandEdge)
    {
        Action action = () => _ = new BlurEffect(radius, expandEdge);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-255, 0)]
    [InlineData(255, 0)]
    [InlineData(0, -100)]
    [InlineData(0, 100)]
    [InlineData(255, 100)]
    [InlineData(-255, -100)]
    public void BrightnessContrastEffect_Apply(int brightnessLevel, int contrastLevel)
    {
        using Bitmap bitmap = new(10, 10);
        using BrightnessContrastEffect effect = new(brightnessLevel, contrastLevel);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-256, 0)]
    [InlineData(256, 0)]
    [InlineData(0, -101)]
    [InlineData(0, 101)]
    public void BrightnessContrastEffect_Apply_Invalid(int brightnessLevel, int contrastLevel)
    {
        Action action = () => _ = new BrightnessContrastEffect(brightnessLevel, contrastLevel);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(-100, 0, 0)]
    [InlineData(100, 0, 0)]
    [InlineData(0, -100, 0)]
    [InlineData(0, 100, 0)]
    [InlineData(0, 0, -100)]
    [InlineData(0, 0, 100)]
    public void ColorBalanceEffect_Apply(int cyanRed, int magentaGreen, int yellowBlue)
    {
        using Bitmap bitmap = new(10, 10);
        using ColorBalanceEffect effect = new(cyanRed, magentaGreen, yellowBlue);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-101, 0, 0)]
    [InlineData(101, 0, 0)]
    [InlineData(0, -101, 0)]
    [InlineData(0, 101, 0)]
    [InlineData(0, 0, -101)]
    [InlineData(0, 0, 101)]
    public void ColorBalanceEffect_Apply_Invalid(int cyanRed, int magentaGreen, int yellowBlue)
    {
        Action action = () => _ = new ColorBalanceEffect(cyanRed, magentaGreen, yellowBlue);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(100, 0, 0)]
    [InlineData(0, -100, 0)]
    [InlineData(0, 100, 0)]
    [InlineData(0, 0, 100)]
    public void LevelsEffect_Apply(int highlight, int midtone, int shadow)
    {
        using Bitmap bitmap = new(10, 10);
        using LevelsEffect effect = new(highlight, midtone, shadow);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-1, 0, 0)]
    [InlineData(101, 0, 0)]
    [InlineData(0, -101, 0)]
    [InlineData(0, 101, 0)]
    [InlineData(0, 0, -1)]
    [InlineData(0, 0, 101)]
    public void LevelsEffect_Apply_Invalid(int highlight, int midtone, int shadow)
    {
        Action action = () => _ = new LevelsEffect(highlight, midtone, shadow);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(255)]
    public void ColorLookupTableEffect_Apply(byte tableValue)
    {
        using Bitmap bitmap = new(10, 10);

        Span<byte> buffer = stackalloc byte[256];
        buffer.Fill(tableValue);
        using ColorLookupTableEffect effect = new(buffer, buffer, buffer, buffer);

        effect.AlphaLookupTable.Length.Should().Be(256);
        effect.AlphaLookupTable.Span[0].Should().Be(tableValue);
        effect.AlphaLookupTable.Span[255].Should().Be(tableValue);
        effect.BlueLookupTable.Length.Should().Be(256);
        effect.BlueLookupTable.Span[0].Should().Be(tableValue);
        effect.BlueLookupTable.Span[255].Should().Be(tableValue);
        effect.GreenLookupTable.Length.Should().Be(256);
        effect.GreenLookupTable.Span[0].Should().Be(tableValue);
        effect.GreenLookupTable.Span[255].Should().Be(tableValue);
        effect.RedLookupTable.Length.Should().Be(256);
        effect.RedLookupTable.Span[0].Should().Be(tableValue);
        effect.RedLookupTable.Span[255].Should().Be(tableValue);

        bitmap.ApplyEffect(effect);

        // The final values will be padded with zeros
        using ColorLookupTableEffect effect2 = new(buffer[..100], buffer[..1], buffer, buffer);
        bitmap.ApplyEffect(effect);

        effect2.RedLookupTable.Length.Should().Be(256);
        effect2.RedLookupTable.Span[0].Should().Be(tableValue);
        effect2.RedLookupTable.Span[255].Should().Be(0);
        effect2.GreenLookupTable.Length.Should().Be(256);
        effect2.GreenLookupTable.Span[0].Should().Be(tableValue);
        effect2.GreenLookupTable.Span[255].Should().Be(0);
        effect2.BlueLookupTable.Length.Should().Be(256);
        effect2.BlueLookupTable.Span[0].Should().Be(tableValue);
        effect2.BlueLookupTable.Span[255].Should().Be(tableValue);
        effect2.AlphaLookupTable.Length.Should().Be(256);
        effect2.AlphaLookupTable.Span[0].Should().Be(tableValue);
        effect2.AlphaLookupTable.Span[255].Should().Be(tableValue);
    }

    [Fact]
    public void ColorLookupTableEffect_Apply_Invalid()
    {
        Action action = () =>
        {
            Span<byte> buffer = stackalloc byte[257];
            _ = new ColorLookupTableEffect(buffer, buffer, buffer, buffer);
        };

        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(1.0f)]
    [InlineData(2.0f)]
    [InlineData(260.0f)]
    [InlineData(float.NaN)]
    public void ColorMatrixEffect_Apply(float value)
    {
        using Bitmap bitmap = new(10, 10);
        Span<float> buffer = stackalloc float[25];
        buffer.Fill(value);
        using ColorMatrixEffect effect = new(new ColorMatrix(buffer));
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    [InlineData(100)]
    public void ContrastEffect_Apply(int contrast)
    {
        using Bitmap bitmap = new(10, 10);
        using ContrastCurveEffect effect = new(CurveChannel.All, contrast);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-101)]
    [InlineData(101)]
    public void ContrastEffect_Apply_Invalid(int contrast)
    {
        Action action = () => _ = new ContrastCurveEffect(CurveChannel.All, contrast);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-255)]
    [InlineData(255)]
    public void DensityEffect_Apply(int density)
    {
        using Bitmap bitmap = new(10, 10);
        using DensityCurveEffect effect = new(CurveChannel.All, density);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-257)]
    [InlineData(257)]
    public void DensityEffect_Apply_Invalid(int density)
    {
        Action action = () => _ = new DensityCurveEffect(CurveChannel.All, density);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-255)]
    [InlineData(255)]
    public void ExposureEffect_Apply(int exposure)
    {
        using Bitmap bitmap = new(10, 10);
        using ExposureCurveEffect effect = new(CurveChannel.All, exposure);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-257)]
    [InlineData(257)]
    public void ExposureEffect_Apply_Invalid(int exposure)
    {
        Action action = () => _ = new ExposureCurveEffect(CurveChannel.All, exposure);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    [InlineData(100)]
    public void HighlightEffect_Apply(int highlight)
    {
        using Bitmap bitmap = new(10, 10);
        using HighlightCurveEffect effect = new(CurveChannel.All, highlight);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-101)]
    [InlineData(101)]
    public void HighlightEffect_Apply_Invalid(int highlight)
    {
        Action action = () => _ = new HighlightCurveEffect(CurveChannel.All, highlight);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    [InlineData(100)]
    public void MidtoneEffect_Apply(int midtone)
    {
        using Bitmap bitmap = new(10, 10);
        using MidtoneCurveEffect effect = new(CurveChannel.All, midtone);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-101)]
    [InlineData(101)]
    public void MidtoneEffect_Apply_Invalid(int midtone)
    {
        Action action = () => _ = new MidtoneCurveEffect(CurveChannel.All, midtone);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    [InlineData(100)]
    public void ShadowEffect_Apply(int shadow)
    {
        using Bitmap bitmap = new(10, 10);
        using ShadowCurveEffect effect = new(CurveChannel.All, shadow);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-101)]
    [InlineData(101)]
    public void ShadowEffect_Apply_Invalid(int shadow)
    {
        Action action = () => _ = new ShadowCurveEffect(CurveChannel.All, shadow);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0.0f, 0.0f)]
    [InlineData(256.0f, 100.0f)]
    public void SharpenEffect_Apply(float radius, float amount)
    {
        using Bitmap bitmap = new(10, 10);
        using SharpenEffect effect = new(radius, amount);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-0.1f, 0.0f)]
    [InlineData(257.0f, 0.0f)]
    [InlineData(0.0f, -0.1f)]
    [InlineData(0.0f, 101.0f)]
    public void SharpenEffect_Apply_Invalid(float radius, float amount)
    {
        Action action = () => _ = new SharpenEffect(radius, amount);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(360, -100)]
    [InlineData(360, 100)]
    public void TintEffect_Hue_Apply(int hue, int amount)
    {
        using Bitmap bitmap = new(10, 10);
        using TintEffect effect = new(hue, amount);
        bitmap.ApplyEffect(effect);
    }

    [Theory]
    [InlineData(-361, 0)]
    [InlineData(361, 0)]
    [InlineData(0, -101)]
    [InlineData(0, 101)]
    public void TintEffect_Hue_Apply_Invalid(int hue, int amount)
    {
        Action action = () => _ = new TintEffect(hue, amount);
        action.Should().Throw<ArgumentException>();
    }
}
