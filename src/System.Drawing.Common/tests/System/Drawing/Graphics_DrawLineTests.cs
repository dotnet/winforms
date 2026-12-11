// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

public class Graphics_DrawLineTests : DrawingTest
{
    private const int LineBitmapSize = 10;

    [Fact]
    public void DrawLines_Points()
    {
        Point[] points = [new(1, 1), new(1, 10), new(20, 5), new(25, 30)];

        // The integer array overload and, where public, the integer span overload render the same polyline.
        using (Bitmap bitmap = new(100, 100))
        using (Pen pen = new(Color.White))
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.DrawLines(pen, points);
            ValidatePolylineContent(bitmap);
        }

#if NET9_0_OR_GREATER
        using (Bitmap bitmap = new(100, 100))
        using (Pen pen = new(Color.White))
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.DrawLines(pen, (ReadOnlySpan<Point>)points);
            ValidatePolylineContent(bitmap);
        }
#endif
    }

    [Fact]
    public void DrawLines_PointFs()
    {
        PointF[] points = [new(1.0f, 1.0f), new(1.0f, 10.0f), new(20.0f, 5.0f), new(25.0f, 30.0f)];

        // The float array overload and, where public, the float span overload match the integer polyline pixels.
        using (Bitmap bitmap = new(100, 100))
        using (Pen pen = new(Color.White))
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.DrawLines(pen, points);
            ValidatePolylineContent(bitmap);
        }

#if NET9_0_OR_GREATER
        using (Bitmap bitmap = new(100, 100))
        using (Pen pen = new(Color.White))
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.DrawLines(pen, (ReadOnlySpan<PointF>)points);
            ValidatePolylineContent(bitmap);
        }
#endif
    }

    private static void ValidatePolylineContent(Bitmap bitmap) =>
        ValidateBitmapContent(
            bitmap,
            0x6F, 0x79, 0x24, 0xAE, 0xDA, 0xB5, 0xF3, 0x5A, 0x76, 0xA1, 0xC1, 0x9F, 0x90, 0xB1, 0x60, 0x14,
            0x6E, 0x12, 0x2C, 0x9E, 0xD3, 0x1A, 0xCF, 0xAC, 0x97, 0x62, 0x26, 0x7A, 0x23, 0x94, 0x5E, 0x78);

    [Theory]
    [InlineData(1, 5, 8, 5)]
    [InlineData(4, 1, 4, 8)]
    [InlineData(1, 1, 8, 8)]
    [InlineData(8, 2, 2, 8)]
    public void DrawLine_AllOverloads_MatchTwoPointPolylinePixels(int x1, int y1, int x2, int y2)
    {
        // Every scalar and point line overload, and every two-point polyline overload (the minimum valid length),
        // must render exactly the same pixels for the same integral endpoints.
        int[] expected = RenderLine(graphics => graphics.DrawLine(Pens.Red, x1, y1, x2, y2));

        Assert.Equal(Color.Red.ToArgb(), expected[(y1 * LineBitmapSize) + x1]);
        Assert.Equal(Color.Red.ToArgb(), expected[(((y1 + y2) / 2) * LineBitmapSize) + ((x1 + x2) / 2)]);
        Assert.Equal(0, expected[LineBitmapSize - 1]);
        Assert.Equal(0, expected[(LineBitmapSize - 1) * LineBitmapSize]);

        Point[] points = [new(x1, y1), new(x2, y2)];
        PointF[] pointFs = [new(x1, y1), new(x2, y2)];

        Assert.Equal(expected, RenderLine(graphics => graphics.DrawLine(Pens.Red, (float)x1, y1, x2, y2)));
        Assert.Equal(expected, RenderLine(graphics => graphics.DrawLine(Pens.Red, points[0], points[1])));
        Assert.Equal(expected, RenderLine(graphics => graphics.DrawLine(Pens.Red, pointFs[0], pointFs[1])));
        Assert.Equal(expected, RenderLine(graphics => graphics.DrawLines(Pens.Red, points)));
        Assert.Equal(expected, RenderLine(graphics => graphics.DrawLines(Pens.Red, pointFs)));
#if NET9_0_OR_GREATER
        Assert.Equal(expected, RenderLine(graphics => graphics.DrawLines(Pens.Red, (ReadOnlySpan<Point>)points)));
        Assert.Equal(expected, RenderLine(graphics => graphics.DrawLines(Pens.Red, (ReadOnlySpan<PointF>)pointFs)));
#endif
    }

    [Theory]
    [InlineData(1.25f, 5.75f, 8.75f, 5.75f)]
    [InlineData(4.75f, 1.25f, 4.75f, 8.25f)]
    public void DrawLine_FloatOverloads_PreserveFractionalCoordinates(float x1, float y1, float x2, float y2)
    {
        // Float scalar, PointF and PointF polyline overloads must forward fractional endpoints unchanged,
        // so their pixels match each other and differ from a line drawn at the truncated integer endpoints.
        int[] expected = RenderLine(graphics => graphics.DrawLine(Pens.Red, x1, y1, x2, y2));
        int[] truncated = RenderLine(graphics => graphics.DrawLine(Pens.Red, (int)x1, (int)y1, (int)x2, (int)y2));

        Assert.NotEqual(truncated, expected);
        int midX = (int)MathF.Round((x1 + x2) / 2);
        int midY = (int)MathF.Round((y1 + y2) / 2);
        Assert.Equal(Color.Red.ToArgb(), expected[(midY * LineBitmapSize) + midX]);
        Assert.Equal(0, truncated[(midY * LineBitmapSize) + midX]);

        PointF[] pointFs = [new(x1, y1), new(x2, y2)];

        Assert.Equal(expected, RenderLine(graphics => graphics.DrawLine(Pens.Red, pointFs[0], pointFs[1])));
        Assert.Equal(expected, RenderLine(graphics => graphics.DrawLines(Pens.Red, pointFs)));
#if NET9_0_OR_GREATER
        Assert.Equal(expected, RenderLine(graphics => graphics.DrawLines(Pens.Red, (ReadOnlySpan<PointF>)pointFs)));
#endif
    }

    private static int[] RenderLine(Action<Graphics> draw)
    {
        using Bitmap bitmap = new(LineBitmapSize, LineBitmapSize);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            draw(graphics);
        }

        int[] pixels = new int[LineBitmapSize * LineBitmapSize];
        for (int y = 0; y < LineBitmapSize; y++)
        {
            for (int x = 0; x < LineBitmapSize; x++)
            {
                pixels[(y * LineBitmapSize) + x] = bitmap.GetPixel(x, y).ToArgb();
            }
        }

        return pixels;
    }

    [Fact]
    public void DrawLine_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawLine(null, Point.Empty, Point.Empty));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawLine(null, 0, 0, 0, 0));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawLine(null, PointF.Empty, PointF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawLine(null, 0f, 0f, 0f, 0f));
    }

    [Fact]
    public void DrawLine_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLine(pen, Point.Empty, Point.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLine(pen, 0, 0, 0, 0));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLine(pen, PointF.Empty, PointF.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLine(pen, 0f, 0f, 0f, 0f));
    }

    [Fact]
    public void DrawLine_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        // Each overload must reject drawing while busy and render independently after release.
        graphics.Clear(Color.White);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawLine(pen, new Point(1, 2), new Point(8, 2)));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawLine(pen, 1, 4, 8, 4));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawLine(pen, new PointF(1, 6), new PointF(8, 6)));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawLine(pen, 1f, 8f, 8f, 8f));
        }
        finally
        {
            graphics.ReleaseHdc();
        }

        AssertAllPixels(image, Color.White);

        graphics.DrawLine(pen, new Point(1, 2), new Point(8, 2));
        graphics.DrawLine(pen, 1, 4, 8, 4);
        graphics.DrawLine(pen, new PointF(1, 6), new PointF(8, 6));
        graphics.DrawLine(pen, 1f, 8f, 8f, 8f);

        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(4, 2).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(4, 4).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(4, 6).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(4, 8).ToArgb());
        Assert.Equal(Color.White.ToArgb(), image.GetPixel(0, 0).ToArgb());
    }

    [Fact]
    public void DrawLine_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLine(pen, Point.Empty, Point.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLine(pen, 0, 0, 0, 0));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLine(pen, PointF.Empty, PointF.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLine(pen, 0f, 0f, 0f, 0f));
    }

    [Fact]
    public void DrawLines_NullPen_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawLines(null, new Point[2]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawLines(null, new PointF[2]));
#if NET9_0_OR_GREATER
        // The span overloads validate the pen before the points, even when the span is empty.
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawLines(null, (ReadOnlySpan<Point>)new Point[2]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawLines(null, (ReadOnlySpan<PointF>)new PointF[2]));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawLines(null, ReadOnlySpan<Point>.Empty));
        AssertExtensions.Throws<ArgumentNullException>("pen", () => graphics.DrawLines(null, ReadOnlySpan<PointF>.Empty));
#endif
    }

    [Fact]
    public void DrawLines_DisposedPen_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Pen pen = new(Color.Red);
        pen.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, new Point[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, new PointF[2]));
#if NET9_0_OR_GREATER
        // A disposed pen is rejected by the span overloads with the same exception as the array overloads.
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, (ReadOnlySpan<Point>)new Point[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, (ReadOnlySpan<PointF>)new PointF[2]));
#endif
    }

    [Fact]
    public void DrawLines_NullPoints_ThrowsArgumentNullException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawLines(pen, (Point[])null));
        AssertExtensions.Throws<ArgumentNullException>("points", () => graphics.DrawLines(pen, (PointF[])null));
#if NET9_0_OR_GREATER
        // A null array converted to a span is empty, so the span overloads report an invalid length, not a null argument.
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, ((Point[])null).AsSpan()));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, ((PointF[])null).AsSpan()));
#endif
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DrawLines_InvalidPointsLength_ThrowsArgumentException(int length)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, new Point[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, new PointF[length]));
#if NET9_0_OR_GREATER
        // Empty and one-point spans are rejected like the equivalent arrays.
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, (ReadOnlySpan<Point>)new Point[length]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, (ReadOnlySpan<PointF>)new PointF[length]));
#endif
    }

    [Fact]
    public void DrawLines_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Pen pen = new(Color.Red);
        Point[] points = [new(1, 2), new(4, 2), new(8, 2)];
        PointF[] pointFs = [new(1, 4), new(4, 4), new(8, 4)];
#if NET9_0_OR_GREATER
        Point[] spanPoints = [new(1, 6), new(4, 6), new(8, 6)];
        PointF[] spanPointFs = [new(1, 8), new(4, 8), new(8, 8)];
#endif

        // Array and span overloads must reject drawing while busy and recover on the same Graphics.
        graphics.Clear(Color.White);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawLines(pen, points));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawLines(pen, pointFs));
#if NET9_0_OR_GREATER
            Assert.Throws<InvalidOperationException>(() => graphics.DrawLines(pen, spanPoints.AsSpan()));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawLines(pen, spanPointFs.AsSpan()));
#endif
        }
        finally
        {
            graphics.ReleaseHdc();
        }

        AssertAllPixels(image, Color.White);

        graphics.DrawLines(pen, points);
        graphics.DrawLines(pen, pointFs);
#if NET9_0_OR_GREATER
        graphics.DrawLines(pen, spanPoints.AsSpan());
        graphics.DrawLines(pen, spanPointFs.AsSpan());
#endif

        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(3, 2).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(6, 2).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(3, 4).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(6, 4).ToArgb());
#if NET9_0_OR_GREATER
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(3, 6).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(6, 6).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(3, 8).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(6, 8).ToArgb());
#endif
        Assert.Equal(Color.White.ToArgb(), image.GetPixel(0, 0).ToArgb());
    }

    [Fact]
    public void DrawLines_Disposed_ThrowsArgumentException()
    {
        using Bitmap image = new(10, 10);
        using Pen pen = new(Color.Red);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

#if NET9_0_OR_GREATER
        // Span overloads on a disposed Graphics fail the same way as the array overloads.
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, (ReadOnlySpan<Point>)new Point[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, (ReadOnlySpan<PointF>)new PointF[2]));
#endif
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, new Point[2]));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawLines(pen, new PointF[2]));
    }

    private static void AssertAllPixels(Bitmap image, Color expected)
    {
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Assert.Equal(expected.ToArgb(), image.GetPixel(x, y).ToArgb());
            }
        }
    }
}
