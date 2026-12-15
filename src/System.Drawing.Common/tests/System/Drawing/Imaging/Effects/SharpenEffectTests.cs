// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

// The images here are opaque gray and every edge or stripe spans the full height of the bitmap, so each row is
// sharpened the same way and the results only depend on the horizontal profile.
public class SharpenEffectTests
{
    private const int Width = 20;
    private const int Height = 6;
    private const int EdgeX = Width / 2;
    private const int Dark = 64;
    private const int Light = 192;

    // The radius and amount passed to the constructor must be reported back bit for bit, across the whole accepted
    // range, including both inclusive ends, negative zero, the smallest positive value and fractional values.
    [Theory]
    [InlineData(0.0f, 0.0f)]
    [InlineData(-0.0f, 0.5f)]
    [InlineData(0.5f, -0.0f)]
    [InlineData(float.Epsilon, float.Epsilon)]
    [InlineData(0.5f, 12.25f)]
    [InlineData(1.0f, 50.0f)]
    [InlineData(127.5f, 99.99999f)]
    [InlineData(255.99998f, 100.0f)]
    [InlineData(256.0f, 0.0f)]
    [InlineData(256.0f, 100.0f)]
    public void SharpenEffect_Ctor_RetainsRadiusAndAmount(float radius, float amount)
    {
        using SharpenEffect effect = new(radius, amount);

        BitConverter.SingleToInt32Bits(effect.Radius).Should().Be(BitConverter.SingleToInt32Bits(radius));
        BitConverter.SingleToInt32Bits(effect.Amount).Should().Be(BitConverter.SingleToInt32Bits(amount));
    }

    // GDI+ rejects a radius just outside 0 through 256, extreme values, NaN and infinities, even with a valid amount.
    [Theory]
    [InlineData(-float.Epsilon)]
    [InlineData(256.00003f)]
    [InlineData(float.MaxValue)]
    [InlineData(float.MinValue)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void SharpenEffect_Ctor_InvalidRadius_ThrowsArgumentException(float radius)
    {
        Action action = () => _ = new SharpenEffect(radius, 50.0f);
        action.Should().Throw<ArgumentException>();
    }

    // GDI+ rejects an amount just outside 0 through 100, extreme values, NaN and infinities, even with a valid radius.
    [Theory]
    [InlineData(-float.Epsilon)]
    [InlineData(100.00001f)]
    [InlineData(float.MaxValue)]
    [InlineData(float.MinValue)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void SharpenEffect_Ctor_InvalidAmount_ThrowsArgumentException(float amount)
    {
        Action action = () => _ = new SharpenEffect(2.0f, amount);
        action.Should().Throw<ArgumentException>();
    }

    // A zero amount, or a radius of half a pixel or less with any amount, applies no sharpening: an edge and a
    // bright stripe, including one in the first column, keep their exact values.
    [Theory]
    [InlineData(0.0f, 0.0f)]
    [InlineData(0.0f, 100.0f)]
    [InlineData(0.5f, 100.0f)]
    [InlineData(1.0f, 0.0f)]
    [InlineData(256.0f, 0.0f)]
    public void SharpenEffect_Apply_NoSharpening_LeavesImageUnchanged(float radius, float amount)
    {
        using Bitmap bitmap = CreateEdge();
        SetColumn(bitmap, 0, 255);
        SetColumn(bitmap, 4, 255);
        int[] expected = ReadGrayRow(bitmap, 0);
        using SharpenEffect effect = new(radius, amount);

        bitmap.ApplyEffect(effect);

        VerifyAllRows(bitmap, expected);
    }

    // Sharpening an edge between two grays darkens the dark side and brightens the light side by the same amount,
    // most strongly next to the edge and fading with distance. Pixels farther from the edge than the radius keep
    // their values, and the image stays opaque gray.
    [Theory]
    [InlineData(1.0f, 50.0f, 1)]
    [InlineData(1.0f, 100.0f, 1)]
    [InlineData(2.0f, 50.0f, 2)]
    [InlineData(3.0f, 50.0f, 3)]
    public void SharpenEffect_Apply_Edge_OvershootsSymmetricallyWithinRadius(float radius, float amount, int reach)
    {
        using Bitmap bitmap = CreateEdge();
        using SharpenEffect effect = new(radius, amount);

        bitmap.ApplyEffect(effect);

        int[] row = ReadGrayRow(bitmap, 0);
        VerifyAllRows(bitmap, row);

        // How far a pixel was pushed away from the other side of the edge.
        int Overshoot(int x) => x < EdgeX ? Dark - row[x] : row[x] - Light;

        for (int x = 0; x < Width; x++)
        {
            int distance = x < EdgeX ? EdgeX - 1 - x : x - EdgeX;
            if (distance >= reach)
            {
                Overshoot(x).Should().Be(0, $"pixel {x} is beyond the sharpening reach of {reach}");
                continue;
            }

            int mirror = 2 * EdgeX - 1 - x;
            Overshoot(x).Should().BeGreaterThan(0, $"pixel {x} is within the sharpening reach of {reach}");
            Overshoot(x).Should().Be(Overshoot(mirror), $"pixel {x} mirrors pixel {mirror}");
            if (distance > 0)
            {
                int nearer = x < EdgeX ? x + 1 : x - 1;
                Overshoot(x).Should().BeLessThanOrEqualTo(Overshoot(nearer), $"pixel {x} is farther from the edge");
            }
        }
    }

    // A larger amount makes the edge stand out more: the pixels on each side of the edge move further apart,
    // starting from no change at all with a zero amount.
    [Fact]
    public void SharpenEffect_Apply_LargerAmount_IncreasesEdgeContrast()
    {
        float[] amounts = [0.0f, 10.0f, 25.0f, 50.0f, 100.0f];
        int previousContrast = -1;

        foreach (float amount in amounts)
        {
            using Bitmap bitmap = CreateEdge();
            using SharpenEffect effect = new(1.0f, amount);

            bitmap.ApplyEffect(effect);

            int contrast = bitmap.GetPixel(EdgeX, 0).R - bitmap.GetPixel(EdgeX - 1, 0).R;
            contrast.Should().BeGreaterThan(previousContrast, $"amount {amount} must sharpen more than the previous one");
            previousContrast = contrast;
        }

        previousContrast.Should().BeGreaterThan(Light - Dark);
    }

    // A larger radius involves more surrounding pixels, so the edge gains more contrast for the same amount.
    [Fact]
    public void SharpenEffect_Apply_LargerRadius_IncreasesEdgeContrast()
    {
        float[] radii = [0.0f, 1.0f, 2.0f, 3.0f];
        int previousContrast = -1;

        foreach (float radius in radii)
        {
            using Bitmap bitmap = CreateEdge();
            using SharpenEffect effect = new(radius, 50.0f);

            bitmap.ApplyEffect(effect);

            int contrast = bitmap.GetPixel(EdgeX, 0).R - bitmap.GetPixel(EdgeX - 1, 0).R;
            contrast.Should().BeGreaterThan(previousContrast, $"radius {radius} must sharpen more than the previous one");
            previousContrast = contrast;
        }
    }

    // A single bright stripe on a gray background gets brighter while the gray pixels right next to it get darker by
    // the same amount on both sides, as far as the radius reaches (a radius of one and a half pixels reaches two
    // pixels). The rest of the background is untouched.
    [Theory]
    [InlineData(1.0f, 1)]
    [InlineData(1.5f, 2)]
    [InlineData(2.0f, 2)]
    [InlineData(3.0f, 3)]
    public void SharpenEffect_Apply_Stripe_BrightensStripeAndDarkensNeighbors(float radius, int reach)
    {
        const int Background = 128;
        const int Stripe = 160;
        const int Center = 10;
        using Bitmap bitmap = CreateFilled(21, Height, Background);
        SetColumn(bitmap, Center, Stripe);
        using SharpenEffect effect = new(radius, 100.0f);

        bitmap.ApplyEffect(effect);

        int[] row = ReadGrayRow(bitmap, 0);
        VerifyAllRows(bitmap, row);
        row[Center].Should().BeGreaterThan(Stripe);
        for (int x = 0; x < row.Length; x++)
        {
            int distance = Math.Abs(x - Center);
            if (distance == 0)
            {
                continue;
            }

            if (distance > reach)
            {
                row[x].Should().Be(Background, $"pixel {x} is beyond the sharpening reach of {reach}");
                continue;
            }

            row[x].Should().BeLessThan(Background, $"pixel {x} is within the sharpening reach of {reach}");
            row[2 * Center - x].Should().Be(row[x], $"pixel {x} mirrors pixel {2 * Center - x}");
        }
    }

    // Sharpening at the largest radius and amount pushes every pixel of a two-gray edge image to the extremes: the
    // dark half becomes black and the light half becomes white.
    [Fact]
    public void SharpenEffect_Apply_MaximumRadiusAndAmount_SaturatesEdgeImage()
    {
        using Bitmap bitmap = CreateEdge();
        using SharpenEffect effect = new(256.0f, 100.0f);

        bitmap.ApplyEffect(effect);

        int[] expected = new int[Width];
        expected.AsSpan(EdgeX).Fill(255);
        VerifyAllRows(bitmap, expected);
    }

    // An image of a single color has no edges, so even the strongest sharpening leaves every pixel exactly as it was.
    [Theory]
    [InlineData(1.0f)]
    [InlineData(5.0f)]
    [InlineData(256.0f)]
    public void SharpenEffect_Apply_UniformImage_IsUnchanged(float radius)
    {
        Color fill = Color.FromArgb(255, 10, 120, 200);
        using Bitmap bitmap = new(10, 10);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, fill);
            }
        }

        using SharpenEffect effect = new(radius, 100.0f);

        bitmap.ApplyEffect(effect);

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.GetPixel(x, y).ToArgb().Should().Be(fill.ToArgb(), $"pixel ({x}, {y})");
            }
        }
    }

    // Each color channel is sharpened on its own: across a red-to-green edge, red overshoots in one direction, green
    // in the other, and a blue value shared by both sides stays the same.
    [Fact]
    public void SharpenEffect_Apply_ColorEdge_SharpensChannelsIndependently()
    {
        Color left = Color.FromArgb(255, 200, 40, 100);
        Color right = Color.FromArgb(255, 60, 180, 100);
        using Bitmap bitmap = new(Width, Height);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                bitmap.SetPixel(x, y, x < EdgeX ? left : right);
            }
        }

        using SharpenEffect effect = new(1.0f, 100.0f);

        bitmap.ApplyEffect(effect);

        Color beforeEdge = bitmap.GetPixel(EdgeX - 1, 0);
        Color afterEdge = bitmap.GetPixel(EdgeX, 0);
        beforeEdge.A.Should().Be(255);
        beforeEdge.R.Should().BeGreaterThan(left.R);
        beforeEdge.G.Should().BeLessThan(left.G);
        beforeEdge.B.Should().Be(left.B);
        afterEdge.A.Should().Be(255);
        afterEdge.R.Should().BeLessThan(right.R);
        afterEdge.G.Should().BeGreaterThan(right.G);
        afterEdge.B.Should().Be(right.B);
        bitmap.GetPixel(0, 0).ToArgb().Should().Be(left.ToArgb());
        bitmap.GetPixel(Width - 1, 0).ToArgb().Should().Be(right.ToArgb());
    }

    // Applying the same effect again sharpens the already sharpened edge further, and applying it does not change
    // the radius and amount it reports.
    [Fact]
    public void SharpenEffect_Apply_Twice_SharpensFurther()
    {
        using Bitmap bitmap = CreateEdge();
        using SharpenEffect effect = new(1.0f, 50.0f);

        bitmap.ApplyEffect(effect);
        int firstContrast = bitmap.GetPixel(EdgeX, 0).R - bitmap.GetPixel(EdgeX - 1, 0).R;
        bitmap.ApplyEffect(effect);
        int secondContrast = bitmap.GetPixel(EdgeX, 0).R - bitmap.GetPixel(EdgeX - 1, 0).R;

        firstContrast.Should().BeGreaterThan(Light - Dark);
        secondContrast.Should().BeGreaterThan(firstContrast);
        effect.Radius.Should().Be(1.0f);
        effect.Amount.Should().Be(50.0f);
    }

    private static Bitmap CreateEdge()
    {
        Bitmap bitmap = CreateFilled(Width, Height, Dark);
        for (int x = EdgeX; x < Width; x++)
        {
            SetColumn(bitmap, x, Light);
        }

        return bitmap;
    }

    private static Bitmap CreateFilled(int width, int height, int gray)
    {
        Bitmap bitmap = new(width, height);
        for (int x = 0; x < width; x++)
        {
            SetColumn(bitmap, x, gray);
        }

        return bitmap;
    }

    private static void SetColumn(Bitmap bitmap, int x, int gray)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            bitmap.SetPixel(x, y, Color.FromArgb(255, gray, gray, gray));
        }
    }

    private static int[] ReadGrayRow(Bitmap bitmap, int y)
    {
        int[] row = new int[bitmap.Width];
        for (int x = 0; x < row.Length; x++)
        {
            row[x] = bitmap.GetPixel(x, y).R;
        }

        return row;
    }

    // Every row must be opaque gray and match the expected horizontal profile.
    private static void VerifyAllRows(Bitmap bitmap, int[] expected)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                int gray = expected[x];
                bitmap.GetPixel(x, y).ToArgb().Should().Be(Color.FromArgb(255, gray, gray, gray).ToArgb(), $"pixel ({x}, {y})");
            }
        }
    }
}
