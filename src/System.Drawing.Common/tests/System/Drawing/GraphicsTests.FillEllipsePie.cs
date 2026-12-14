// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;

namespace System.Drawing.Tests;

public partial class GraphicsTests
{
    private const int PieSize = 40;
    private const int PieCenter = PieSize / 2;
    private const int QuadrantOffset = 7;

    // A null brush is rejected by every FillEllipse overload before any native call is made.
    [Fact]
    public void FillEllipse_NullBrush_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillEllipse(null, new Rectangle(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillEllipse(null, new RectangleF(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillEllipse(null, 0, 0, 1, 1));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.FillEllipse(null, 0f, 0f, 1f, 1f));
    }

    // A disposed brush has no native handle, so every FillEllipse overload reports an invalid argument.
    [Fact]
    public void FillEllipse_DisposedBrush_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        SolidBrush brush = new(Color.Red);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillEllipse(brush, new Rectangle(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillEllipse(brush, new RectangleF(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillEllipse(brush, 0, 0, 1, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillEllipse(brush, 0f, 0f, 1f, 1f));
    }

    // While the device context is handed out through GetHdc, filling an ellipse is refused as busy.
    [Fact]
    public void FillEllipse_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.FillEllipse(brush, new Rectangle(0, 0, 1, 1)));
            Assert.Throws<InvalidOperationException>(() => graphics.FillEllipse(brush, new RectangleF(0, 0, 1, 1)));
            Assert.Throws<InvalidOperationException>(() => graphics.FillEllipse(brush, 0, 0, 1, 1));
            Assert.Throws<InvalidOperationException>(() => graphics.FillEllipse(brush, 0f, 0f, 1f, 1f));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    // Filling an ellipse on a disposed Graphics reports an invalid argument from every overload.
    [Fact]
    public void FillEllipse_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using SolidBrush brush = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillEllipse(brush, new Rectangle(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillEllipse(brush, new RectangleF(0, 0, 1, 1)));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillEllipse(brush, 0, 0, 1, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillEllipse(brush, 0f, 0f, 1f, 1f));
    }

    // Each overload fills a wide 40x20 ellipse placed at (4, 6): points near the ends of both axes are
    // painted while the corners of the bounding box and points just beyond it stay untouched. A swapped
    // width/height or a dropped offset would move the painted region and fail these checks.
    [Theory]
    [InlineData(nameof(Rectangle))]
    [InlineData(nameof(RectangleF))]
    [InlineData(nameof(Int32))]
    [InlineData(nameof(Single))]
    public void FillEllipse_WideEllipse_FillsInteriorOnly(string overload)
    {
        using Bitmap image = new(48, 32);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);

        FillEllipseWith(graphics, brush, overload, 4, 6, 40, 20);

        // The ellipse is centered at (24, 16) with radii 20 (horizontal) and 10 (vertical).
        AssertFilled(image, 24, 16);
        AssertFilled(image, 6, 16);
        AssertFilled(image, 42, 16);
        AssertFilled(image, 24, 8);
        AssertFilled(image, 24, 24);

        // Corners of the bounding box are outside the ellipse.
        AssertEmpty(image, 5, 7);
        AssertEmpty(image, 42, 7);
        AssertEmpty(image, 5, 25);
        AssertEmpty(image, 42, 25);

        // Points beyond the bounding box are not painted.
        AssertEmpty(image, 1, 16);
        AssertEmpty(image, 46, 16);
        AssertEmpty(image, 24, 3);
        AssertEmpty(image, 24, 29);
    }

    // Unlike FillPie, a zero width or height ellipse is accepted; it encloses no area and paints nothing.
    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(0, 0)]
    public void FillEllipse_ZeroWidthOrHeight_FillsNothing(int width, int height)
    {
        using Bitmap image = new(20, 20);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);

        graphics.FillEllipse(brush, 5, 5, width, height);
        graphics.FillEllipse(brush, new Rectangle(5, 5, width, height));
        graphics.FillEllipse(brush, 5f, 5f, width, height);
        graphics.FillEllipse(brush, new RectangleF(5, 5, width, height));

        VerifyBitmapEmpty(image);
    }

    // Each overload fills a quarter of a wide 40x20 ellipse placed at (4, 6), sweeping clockwise from the
    // positive x-axis, which covers only the lower-right quarter. A swapped width/height or a dropped offset
    // would move the wedge away from the sampled points.
    [Theory]
    [InlineData(nameof(Rectangle))]
    [InlineData(nameof(RectangleF))]
    [InlineData(nameof(Int32))]
    [InlineData(nameof(Single))]
    public void FillPie_QuarterSweep_FillsLowerRightQuarterOnly(string overload)
    {
        using Bitmap image = new(48, 32);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);

        FillPieWith(graphics, brush, overload, 4, 6, 40, 20, 0, 90);

        // The ellipse is centered at (24, 16) with radii 20 (horizontal) and 10 (vertical).
        AssertFilled(image, 34, 20);
        AssertFilled(image, 40, 18);
        AssertFilled(image, 26, 23);

        // The other three quarters are not painted.
        AssertEmpty(image, 14, 20);
        AssertEmpty(image, 14, 12);
        AssertEmpty(image, 34, 12);

        // Inside the lower-right quarter of the bounding box but outside the ellipse.
        AssertEmpty(image, 38, 25);
        AssertEmpty(image, 42, 24);
    }

    // The floating-point overloads keep fractional bounds: under a 10x scale, the ellipse spans device
    // pixels (15, 25)-(140, 90). Truncating the bounds to (1, 2, 12, 6) would instead cover (10, 20)-(130, 80),
    // painting the sampled points near the left and top edges and missing those near the right and bottom.
    [Theory]
    [InlineData(false, nameof(RectangleF))]
    [InlineData(false, nameof(Single))]
    [InlineData(true, nameof(RectangleF))]
    [InlineData(true, nameof(Single))]
    public void FillEllipseAndFillPie_FractionalBounds_AreNotTruncated(bool pie, string overload)
    {
        using Bitmap image = new(160, 100);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.ScaleTransform(10, 10);
        using SolidBrush brush = new(Color.Red);
        RectangleF bounds = new(1.5f, 2.5f, 12.5f, 6.5f);

        switch ((pie, overload))
        {
            case (false, nameof(RectangleF)):
                graphics.FillEllipse(brush, bounds);
                break;
            case (false, nameof(Single)):
                graphics.FillEllipse(brush, bounds.X, bounds.Y, bounds.Width, bounds.Height);
                break;
            case (true, nameof(RectangleF)):
                graphics.FillPie(brush, bounds, 0f, 360f);
                break;
            default:
                graphics.FillPie(brush, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0f, 360f);
                break;
        }

        AssertFilled(image, 77, 57);
        AssertFilled(image, 137, 57);
        AssertFilled(image, 77, 87);
        AssertEmpty(image, 12, 57);
        AssertEmpty(image, 72, 22);
    }

    // Fractional angles are honored: a 1.5 degree wedge from -0.5 to +1.0 degrees around the positive
    // x-axis covers points slightly above and below the axis far from the center. Truncating the start
    // angle to 0 would exclude the point above the axis, and truncating the sweep to 1 degree would exclude
    // the point below it, while a point clearly above the wedge stays empty.
    [Theory]
    [InlineData(nameof(Rectangle))]
    [InlineData(nameof(RectangleF))]
    [InlineData(nameof(Single))]
    public void FillPie_FractionalAngles_AreNotTruncated(string overload)
    {
        using Bitmap image = new(820, 30);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);

        // The ellipse is a circle of radius 800 centered at (10, 10).
        switch (overload)
        {
            case nameof(Rectangle):
                graphics.FillPie(brush, new Rectangle(-790, -790, 1600, 1600), -0.5f, 1.5f);
                break;
            case nameof(RectangleF):
                graphics.FillPie(brush, new RectangleF(-790, -790, 1600, 1600), -0.5f, 1.5f);
                break;
            default:
                graphics.FillPie(brush, -790f, -790f, 1600f, 1600f, -0.5f, 1.5f);
                break;
        }

        // About 0.33 degrees above the axis, roughly two pixels inside the upper edge at -0.5 degrees.
        AssertFilled(image, 710, 6);

        // About 0.74 degrees below the axis, roughly three pixels inside the lower edge at +1.0 degrees
        // and three pixels outside where a truncated one-degree sweep would end.
        AssertFilled(image, 710, 19);

        // About 0.74 degrees above the axis, roughly three pixels outside the wedge.
        AssertEmpty(image, 710, 1);
    }

    // Angles are measured clockwise from the positive x-axis (y grows downward). Negative sweeps run
    // counterclockwise, start angles wrap modulo 360, and sweeps beyond +/-360 degrees fill the full ellipse
    // without painting outside it.
    [Theory]
    [InlineData(0f, 90f, true, false, false, false)]
    [InlineData(90f, 90f, false, true, false, false)]
    [InlineData(180f, 90f, false, false, true, false)]
    [InlineData(270f, 90f, false, false, false, true)]
    [InlineData(0f, -90f, false, false, false, true)]
    [InlineData(90f, -180f, true, false, false, true)]
    [InlineData(-90f, 90f, false, false, false, true)]
    [InlineData(450f, 90f, false, true, false, false)]
    [InlineData(-270f, -90f, true, false, false, false)]
    [InlineData(0f, 270f, true, true, true, false)]
    [InlineData(0f, 360f, true, true, true, true)]
    [InlineData(0f, -360f, true, true, true, true)]
    [InlineData(0f, 450f, true, true, true, true)]
    [InlineData(0f, -450f, true, true, true, true)]
    [InlineData(45f, 720f, true, true, true, true)]
    [InlineData(45f, -720f, true, true, true, true)]
    public void FillPie_Angles_FillExpectedQuadrants(
        float startAngle,
        float sweepAngle,
        bool lowerRight,
        bool lowerLeft,
        bool upperLeft,
        bool upperRight)
    {
        using Bitmap image = new(PieSize, PieSize);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);

        graphics.FillPie(brush, 0f, 0f, PieSize, PieSize, startAngle, sweepAngle);

        AssertQuadrants(image, lowerRight, lowerLeft, upperLeft, upperRight);

        // The corners lie outside the circle and are never painted, even for a full sweep.
        AssertEmpty(image, 1, 1);
        AssertEmpty(image, PieSize - 2, 1);
        AssertEmpty(image, 1, PieSize - 2);
        AssertEmpty(image, PieSize - 2, PieSize - 2);
    }

    // A pie with a zero sweep collapses to a single radius line, encloses no area and paints nothing.
    [Theory]
    [InlineData(0f)]
    [InlineData(30f)]
    [InlineData(-120f)]
    public void FillPie_ZeroSweep_FillsNothing(float startAngle)
    {
        using Bitmap image = new(PieSize, PieSize);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);

        graphics.FillPie(brush, 0f, 0f, PieSize, PieSize, startAngle, 0f);
        graphics.FillPie(brush, new Rectangle(0, 0, PieSize, PieSize), startAngle, 0f);

        VerifyBitmapEmpty(image);
    }

    // A half-transparent red fill over opaque blue blends with SourceOver and replaces the destination
    // with SourceCopy. Pixels outside the shape keep the original blue in both modes.
    [Theory]
    [InlineData(false, CompositingMode.SourceOver)]
    [InlineData(false, CompositingMode.SourceCopy)]
    [InlineData(true, CompositingMode.SourceOver)]
    [InlineData(true, CompositingMode.SourceCopy)]
    public void FillEllipseAndFillPie_TranslucentBrush_CompositesWithBackground(bool pie, CompositingMode mode)
    {
        Color background = Color.FromArgb(255, 0, 0, 255);
        using Bitmap image = new(PieSize, PieSize);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.Clear(background);
        graphics.CompositingMode = mode;
        using SolidBrush brush = new(Color.FromArgb(128, 255, 0, 0));

        if (pie)
        {
            graphics.FillPie(brush, 0, 0, PieSize, PieSize, 0, 90);
        }
        else
        {
            graphics.FillEllipse(brush, 0, 0, PieSize, PieSize);
        }

        Color inside = image.GetPixel(PieCenter + QuadrantOffset, PieCenter + QuadrantOffset);
        if (mode == CompositingMode.SourceOver)
        {
            AssertColorNear(Color.FromArgb(255, 128, 0, 127), inside);
        }
        else
        {
            AssertColorNear(Color.FromArgb(128, 255, 0, 0), inside);
        }

        Assert.Equal(background.ToArgb(), image.GetPixel(1, 1).ToArgb());
        if (pie)
        {
            Assert.Equal(background.ToArgb(), image.GetPixel(PieCenter - QuadrantOffset, PieCenter - QuadrantOffset).ToArgb());
        }
    }

    private static void FillEllipseWith(Graphics graphics, Brush brush, string overload, int x, int y, int width, int height)
    {
        switch (overload)
        {
            case nameof(Rectangle):
                graphics.FillEllipse(brush, new Rectangle(x, y, width, height));
                break;
            case nameof(RectangleF):
                graphics.FillEllipse(brush, new RectangleF(x, y, width, height));
                break;
            case nameof(Int32):
                graphics.FillEllipse(brush, x, y, width, height);
                break;
            case nameof(Single):
                graphics.FillEllipse(brush, (float)x, y, width, height);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(overload));
        }
    }

    private static void FillPieWith(
        Graphics graphics,
        Brush brush,
        string overload,
        int x,
        int y,
        int width,
        int height,
        int startAngle,
        int sweepAngle)
    {
        switch (overload)
        {
            case nameof(Rectangle):
                graphics.FillPie(brush, new Rectangle(x, y, width, height), startAngle, sweepAngle);
                break;
            case nameof(RectangleF):
                graphics.FillPie(brush, new RectangleF(x, y, width, height), startAngle, sweepAngle);
                break;
            case nameof(Int32):
                graphics.FillPie(brush, x, y, width, height, startAngle, sweepAngle);
                break;
            case nameof(Single):
                graphics.FillPie(brush, (float)x, y, width, height, startAngle, sweepAngle);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(overload));
        }
    }

    private static void AssertQuadrants(Bitmap image, bool lowerRight, bool lowerLeft, bool upperLeft, bool upperRight)
    {
        AssertPixel(image, PieCenter + QuadrantOffset, PieCenter + QuadrantOffset, lowerRight);
        AssertPixel(image, PieCenter - QuadrantOffset, PieCenter + QuadrantOffset, lowerLeft);
        AssertPixel(image, PieCenter - QuadrantOffset, PieCenter - QuadrantOffset, upperLeft);
        AssertPixel(image, PieCenter + QuadrantOffset, PieCenter - QuadrantOffset, upperRight);
    }

    private static void AssertPixel(Bitmap image, int x, int y, bool filled)
    {
        if (filled)
        {
            AssertFilled(image, x, y);
        }
        else
        {
            AssertEmpty(image, x, y);
        }
    }

    private static void AssertFilled(Bitmap image, int x, int y) =>
        Assert.Equal((x, y, Color.Red.ToArgb()), (x, y, image.GetPixel(x, y).ToArgb()));

    private static void AssertEmpty(Bitmap image, int x, int y) =>
        Assert.Equal((x, y, 0), (x, y, image.GetPixel(x, y).ToArgb()));

    private static void AssertColorNear(Color expected, Color actual)
    {
        Assert.InRange(actual.A, expected.A - 2, expected.A + 2);
        Assert.InRange(actual.R, expected.R - 2, expected.R + 2);
        Assert.InRange(actual.G, expected.G - 2, expected.G + 2);
        Assert.InRange(actual.B, expected.B - 2, expected.B + 2);
    }
}
