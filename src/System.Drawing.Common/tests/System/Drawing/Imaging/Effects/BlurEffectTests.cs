// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

// GDI+ applies the blur in place and does not spread pixels vertically in a consistent way (some rows above the
// source pick up a little energy, rows below do not), so these tests verify the horizontal profile, which is
// symmetric and stable, and never pin the vertical spread.
public class BlurEffectTests
{
    private static readonly Color s_fill = Color.FromArgb(255, 10, 120, 200);

    // The radius and expand-edge flag passed to the constructor must be reported back unchanged, across the whole
    // accepted range including both inclusive ends and fractional values.
    [Theory]
    [InlineData(0.0f, false)]
    [InlineData(-0.0f, true)]
    [InlineData(float.Epsilon, true)]
    [InlineData(0.5f, false)]
    [InlineData(1.0f, true)]
    [InlineData(2.75f, false)]
    [InlineData(127.5f, true)]
    [InlineData(255.0f, false)]
    [InlineData(255.99998f, true)]
    [InlineData(256.0f, false)]
    [InlineData(256.0f, true)]
    public void BlurEffect_Ctor_RetainsRadiusAndExpandEdge(float radius, bool expandEdge)
    {
        using BlurEffect effect = new(radius, expandEdge);

        effect.Radius.Should().Be(radius);
        effect.ExpandEdge.Should().Be(expandEdge);
    }

    // Radii just outside 0 through 256, NaN and infinities are rejected by GDI+ whatever the expand-edge flag is.
    [Theory]
    [InlineData(-float.Epsilon)]
    [InlineData(-1.0f)]
    [InlineData(256.00003f)]
    [InlineData(1000.0f)]
    [InlineData(float.MaxValue)]
    [InlineData(float.MinValue)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void BlurEffect_Ctor_InvalidRadius_ThrowsArgumentException(float radius)
    {
        Action withoutExpand = () => _ = new BlurEffect(radius, expandEdge: false);
        Action withExpand = () => _ = new BlurEffect(radius, expandEdge: true);

        withoutExpand.Should().Throw<ArgumentException>();
        withExpand.Should().Throw<ArgumentException>();
    }

    // A zero radius is a no-op: a single bright pixel, including one in a corner, stays exactly as it was.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlurEffect_Apply_ZeroRadius_LeavesImageUnchanged(bool expandEdge)
    {
        using Bitmap bitmap = CreateFilled(15, 15, Color.Black);
        bitmap.SetPixel(7, 7, Color.White);
        bitmap.SetPixel(0, 0, Color.White);
        using BlurEffect effect = new(0.0f, expandEdge);

        bitmap.ApplyEffect(effect);

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color expected = (x, y) is (7, 7) or (0, 0) ? Color.White : Color.Black;
                bitmap.GetPixel(x, y).ToArgb().Should().Be(expected.ToArgb(), $"pixel ({x}, {y})");
            }
        }
    }

    // Blurring a full-height white stripe on black spreads it sideways into a symmetric gray bell that reaches exactly
    // as many pixels to each side as the radius (rounded up), keeps its total brightness and leaves the rest of the
    // row black. A stripe that fills the column has nothing to blur vertically, so the row does not depend on how
    // GDI+ handles the vertical direction.
    [Theory]
    [InlineData(1.0f, 1)]
    [InlineData(1.5f, 2)]
    [InlineData(2.0f, 2)]
    [InlineData(3.0f, 3)]
    [InlineData(5.0f, 5)]
    public void BlurEffect_Apply_Stripe_SpreadsSymmetricallyWithinRadius(float radius, int reach)
    {
        const int Center = 10;
        using Bitmap bitmap = CreateFilled(21, 21, Color.Black);
        for (int y = 0; y < bitmap.Height; y++)
        {
            bitmap.SetPixel(Center, y, Color.White);
        }

        using BlurEffect effect = new(radius, expandEdge: false);

        bitmap.ApplyEffect(effect);

        bitmap.Size.Should().Be(new Size(21, 21));
        int[] row = ReadGrayRow(bitmap, Center);
        int total = 0;
        for (int x = 0; x < row.Length; x++)
        {
            int distance = Math.Abs(x - Center);
            if (distance > reach)
            {
                row[x].Should().Be(0, $"pixel {x} is beyond the blur reach of {reach}");
                continue;
            }

            row[x].Should().BeGreaterThan(0, $"pixel {x} is within the blur reach of {reach}");
            row[2 * Center - x].Should().Be(row[x], $"pixel {x} mirrors pixel {2 * Center - x}");
            if (distance > 0)
            {
                row[x].Should().BeLessThanOrEqualTo(row[x + Math.Sign(Center - x)], $"pixel {x} is farther from the center");
            }

            total += row[x];
        }

        row[Center].Should().BeLessThan(255);
        total.Should().BeInRange(250, 260, "the blur redistributes the pixel's brightness without adding or removing it");
    }

    // The larger the radius, the more the single bright pixel is spread out, so its own brightness keeps dropping.
    [Fact]
    public void BlurEffect_Apply_LargerRadius_LowersImpulsePeak()
    {
        float[] radii = [0.0f, 1.0f, 2.0f, 3.0f, 5.0f, 10.0f, 256.0f];
        int previousPeak = int.MaxValue;

        foreach (float radius in radii)
        {
            using Bitmap bitmap = CreateImpulse(21, 21, 10);
            using BlurEffect effect = new(radius, expandEdge: false);

            bitmap.ApplyEffect(effect);

            int peak = bitmap.GetPixel(10, 10).R;
            peak.Should().BeLessThan(previousPeak, $"radius {radius} must spread the pixel more than the previous radius");
            previousPeak = peak;
        }

        previousPeak.Should().BeLessThan(16);
    }

    // Away from the bitmap edges, expanding the edges must not change how a pixel is blurred. Only the pixels
    // within the radius of the left and right edges, which fade when the edges are expanded, may differ.
    [Theory]
    [InlineData(1.0f, 1)]
    [InlineData(2.0f, 2)]
    [InlineData(3.0f, 3)]
    public void BlurEffect_Apply_InteriorImpulse_ExpandEdgeDoesNotChangeBlur(float radius, int reach)
    {
        using Bitmap clipped = CreateImpulse(21, 21, 10);
        using Bitmap expanded = CreateImpulse(21, 21, 10);
        using BlurEffect clipEffect = new(radius, expandEdge: false);
        using BlurEffect expandEffect = new(radius, expandEdge: true);

        clipped.ApplyEffect(clipEffect);
        expanded.ApplyEffect(expandEffect);

        expanded.GetPixel(10, 10).R.Should().BeLessThan(255);
        for (int x = reach; x < 21 - reach; x++)
        {
            expanded.GetPixel(x, 10).ToArgb().Should().Be(clipped.GetPixel(x, 10).ToArgb(), $"pixel ({x}, 10)");
        }
    }

    // Without expanded edges a solid opaque image has nothing to blur: every pixel, including those on the edges,
    // keeps its exact color and stays fully opaque, and the bitmap keeps its size.
    [Theory]
    [InlineData(1.0f)]
    [InlineData(2.0f)]
    [InlineData(5.0f)]
    public void BlurEffect_Apply_UniformImageWithoutExpandEdge_IsUnchanged(float radius)
    {
        using Bitmap bitmap = CreateFilled(12, 12, s_fill);
        using BlurEffect effect = new(radius, expandEdge: false);

        bitmap.ApplyEffect(effect);

        bitmap.Size.Should().Be(new Size(12, 12));
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.GetPixel(x, y).ToArgb().Should().Be(s_fill.ToArgb(), $"pixel ({x}, {y})");
            }
        }
    }

    // Expanding the edges blurs the image against transparent surroundings without resizing the bitmap: the pixels
    // within the radius of the left and right edges become partially transparent, fading out toward the edge, while
    // pixels farther in keep their exact color.
    [Theory]
    [InlineData(1.0f, 1)]
    [InlineData(2.0f, 2)]
    [InlineData(3.0f, 3)]
    public void BlurEffect_Apply_ExpandEdge_SoftensLeftAndRightEdges(float radius, int reach)
    {
        const int Length = 16;
        const int Row = Length / 2;
        using Bitmap bitmap = CreateFilled(Length, Length, s_fill);
        using BlurEffect effect = new(radius, expandEdge: true);

        bitmap.ApplyEffect(effect);

        bitmap.Size.Should().Be(new Size(Length, Length));
        for (int x = 0; x < Length; x++)
        {
            Color pixel = bitmap.GetPixel(x, Row);
            int distanceFromEdge = Math.Min(x, Length - 1 - x);
            if (distanceFromEdge >= reach)
            {
                pixel.ToArgb().Should().Be(s_fill.ToArgb(), $"pixel {x} is farther than {reach} from an edge");
                continue;
            }

            pixel.A.Should().BeInRange(1, 254, $"pixel {x} is within {reach} of an edge and is softened, not erased");
            pixel.A.Should().Be(bitmap.GetPixel(Length - 1 - x, Row).A, $"pixel {x} mirrors pixel {Length - 1 - x}");
            if (distanceFromEdge > 0)
            {
                int outer = x < Row ? x - 1 : x + 1;
                pixel.A.Should().BeGreaterThan(bitmap.GetPixel(outer, Row).A, $"pixel {x} is farther from the edge than {outer}");
            }
        }
    }

    // Blurring only an area must neither read nor write outside it: bright pixels just outside the area stay
    // untouched and do not bleed in, the impulse inside the area is spread only up to the area's sides, and with
    // expanded edges the area's own left and right sides fade while everything outside stays opaque.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlurEffect_Apply_Area_BlursOnlyInsideArea(bool expandEdge)
    {
        using Bitmap bitmap = CreateFilled(13, 5, Color.Black);
        bitmap.SetPixel(6, 2, Color.White);
        bitmap.SetPixel(3, 2, Color.White);
        bitmap.SetPixel(9, 2, Color.White);
        Rectangle area = new(4, 1, 5, 3);
        using BlurEffect effect = new(2.0f, expandEdge);

        bitmap.ApplyEffect(effect, area);

        // The same blur on a bitmap without the bright outside pixels must produce identical pixels inside the area.
        using Bitmap control = CreateFilled(13, 5, Color.Black);
        control.SetPixel(6, 2, Color.White);
        control.ApplyEffect(effect, area);

        bitmap.Size.Should().Be(new Size(13, 5));
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (area.Contains(x, y))
                {
                    bitmap.GetPixel(x, y).ToArgb().Should().Be(control.GetPixel(x, y).ToArgb(), $"pixel ({x}, {y}) must not depend on pixels outside {area}");
                    continue;
                }

                Color expected = (x, y) is (3, 2) or (9, 2) ? Color.White : Color.Black;
                bitmap.GetPixel(x, y).ToArgb().Should().Be(expected.ToArgb(), $"pixel ({x}, {y}) is outside {area}");
            }
        }

        for (int x = area.Left; x < area.Right; x++)
        {
            Color pixel = bitmap.GetPixel(x, 2);
            pixel.R.Should().BeGreaterThan(0, $"pixel {x} is within the blur reach of the impulse");
            pixel.R.Should().BeLessThan(255, $"pixel {x} is part of the spread impulse");
            pixel.R.Should().Be(bitmap.GetPixel(2 * 6 - x, 2).R, $"pixel {x} mirrors pixel {2 * 6 - x}");
        }

        Color leftSide = bitmap.GetPixel(area.Left, 2);
        Color rightSide = bitmap.GetPixel(area.Right - 1, 2);
        if (expandEdge)
        {
            leftSide.A.Should().BeInRange(1, 254);
            rightSide.A.Should().Be(leftSide.A);
        }
        else
        {
            leftSide.A.Should().Be(255);
            rightSide.A.Should().Be(255);
        }

        bitmap.GetPixel(6, 2).A.Should().Be(255);
    }

    private static Bitmap CreateFilled(int width, int height, Color color)
    {
        Bitmap bitmap = new(width, height, PixelFormat.Format32bppArgb);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bitmap.SetPixel(x, y, color);
            }
        }

        return bitmap;
    }

    private static Bitmap CreateImpulse(int width, int height, int center)
    {
        Bitmap bitmap = CreateFilled(width, height, Color.Black);
        bitmap.SetPixel(center, center, Color.White);
        return bitmap;
    }

    private static int[] ReadGrayRow(Bitmap bitmap, int y)
    {
        int[] row = new int[bitmap.Width];
        for (int x = 0; x < bitmap.Width; x++)
        {
            Color pixel = bitmap.GetPixel(x, y);
            pixel.A.Should().Be(255, $"pixel ({x}, {y}) stays opaque");
            pixel.G.Should().Be(pixel.R, $"pixel ({x}, {y}) stays gray");
            pixel.B.Should().Be(pixel.R, $"pixel ({x}, {y}) stays gray");
            row[x] = pixel.R;
        }

        return row;
    }
}
