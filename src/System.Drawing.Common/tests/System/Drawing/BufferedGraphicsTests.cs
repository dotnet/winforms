// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;

namespace System.Drawing.Tests;

public partial class BufferedGraphicsTests
{
    private static readonly Color s_background = Color.FromArgb(255, 255, 0, 0);
    private static readonly Color s_fill = Color.FromArgb(255, 0, 0, 255);
    private static readonly Color s_corner = Color.FromArgb(255, 0, 255, 0);

    public enum RenderRoute
    {
        DefaultToTargetGraphics,
        DefaultToTargetHdc,
        ExplicitGraphics,
        ExplicitHdc
    }

    [Fact]
    public void Dispose_RetainedBufferMultipleTimes_ReleasesDCAndKeepsBitmapUntilContextDisposed()
    {
        // A buffer that fits within MaximumBuffer is retained by its context: disposing it releases the
        // compatible DC and the buffer Graphics, but the context keeps the bitmap for the next allocation.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics targetGraphics = Graphics.FromImage(image);
        using BufferedGraphics graphics = context.Allocate(targetGraphics, new Rectangle(0, 0, 1, 1));
        Graphics bufferGraphics = graphics.Graphics;
        Assert.NotNull(bufferGraphics);
        (IntPtr compatibleDC, HGDIOBJ bitmap) = GetBufferHandles(bufferGraphics);
        Assert.True(IsLiveDC(compatibleDC));
        Assert.True(IsSelectedIntoDC(bitmap));

        graphics.Dispose();
        Assert.False(IsLiveDC(compatibleDC));
        Assert.Null(graphics.Graphics);
        Assert.Throws<ArgumentException>(() => bufferGraphics.GetHdc());
        Assert.True(IsLiveBitmap(bitmap));
        Assert.False(IsSelectedIntoDC(bitmap));

        graphics.Dispose();
        Assert.Null(graphics.Graphics);
        Assert.True(IsLiveBitmap(bitmap));
        Assert.False(IsSelectedIntoDC(bitmap));

        // The released context is free again, and disposing it finally releases the retained bitmap.
        using (BufferedGraphics next = context.Allocate(targetGraphics, new Rectangle(0, 0, 1, 1)))
        {
            next.Graphics.Clear(Color.White);
        }

        context.Dispose();
        Assert.False(IsLiveBitmap(bitmap));
    }

    [Fact]
    public void Dispose_TemporaryBufferMultipleTimes_ReleasesDCAndBitmap()
    {
        // A buffer larger than MaximumBuffer lives in a temporary context: disposing it releases both
        // the compatible DC and its bitmap, and further Dispose calls are harmless.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics targetGraphics = Graphics.FromImage(image);
        using BufferedGraphics graphics = context.Allocate(targetGraphics, new Rectangle(0, 0, context.MaximumBuffer.Width + 1, context.MaximumBuffer.Height + 1));
        Graphics bufferGraphics = graphics.Graphics;
        Assert.NotNull(bufferGraphics);
        (IntPtr compatibleDC, HGDIOBJ bitmap) = GetBufferHandles(bufferGraphics);
        Assert.True(IsLiveDC(compatibleDC));
        Assert.True(IsSelectedIntoDC(bitmap));

        graphics.Dispose();
        Assert.False(IsLiveDC(compatibleDC));
        Assert.Null(graphics.Graphics);
        Assert.Throws<ArgumentException>(() => bufferGraphics.GetHdc());
        Assert.False(IsLiveBitmap(bitmap));

        graphics.Dispose();
        Assert.Null(graphics.Graphics);
    }

    [Fact]
    public void Render_ParameterlessWithTargetGraphics_Success()
    {
        Color color = Color.FromArgb(255, 0, 0, 0);

        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);
        graphics.FillRectangle(brush, new Rectangle(0, 0, 3, 3));

        using BufferedGraphics bufferedGraphics = context.Allocate(graphics, new Rectangle(0, 0, 3, 3));
        bufferedGraphics.Render();

        Helpers.VerifyBitmap(image,
        [
                    [color, color, color],
                    [color, color, color],
                    [color, color, color]
        ]);
    }

    [Fact]
    public void Render_ParameterlessWithNullTargetGraphics_Success()
    {
        // A buffer allocated for an HDC renders its (initially black) contents back to that HDC.
        Color color = Color.FromArgb(255, 0, 0, 0);

        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        using SolidBrush brush = new(Color.Red);
        graphics.FillRectangle(brush, new Rectangle(0, 0, 3, 3));
        try
        {
            IntPtr hdc = graphics.GetHdc();

            using BufferedGraphics bufferedGraphics = context.Allocate(hdc, new Rectangle(0, 0, 3, 3));
            bufferedGraphics.Render();
        }
        finally
        {
            graphics.ReleaseHdc();
        }

        Helpers.VerifyBitmap(image,
        [
                    [color, color, color],
                    [color, color, color],
                    [color, color, color]
        ]);
    }

    [Fact]
    public void Render_TargetGraphics_Success()
    {
        Color color = Color.FromArgb(255, 0, 0, 0);

        using BufferedGraphicsContext context = new();
        using Bitmap originalImage = new(3, 3);
        using Bitmap targetImage = new(3, 3);
        using Graphics originalGraphics = Graphics.FromImage(originalImage);
        using Graphics targetGraphics = Graphics.FromImage(targetImage);
        using SolidBrush brush = new(Color.Red);
        originalGraphics.FillRectangle(brush, new Rectangle(0, 0, 3, 3));

        using BufferedGraphics graphics = context.Allocate(originalGraphics, new Rectangle(0, 0, 3, 3));
        graphics.Render(targetGraphics);

        Helpers.VerifyBitmap(targetImage,
        [
                    [color, color, color],
                    [color, color, color],
                    [color, color, color]
        ]);
    }

    public static TheoryData<RenderRoute, bool> Render_OffsetBounds_TestData()
    {
        TheoryData<RenderRoute, bool> data = [];
        foreach (RenderRoute route in Enum.GetValues<RenderRoute>())
        {
            data.Add(route, false);
            data.Add(route, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Render_OffsetBounds_TestData))]
    public void Render_OffsetBounds_CopiesBufferOnlyToAllocatedRectangle(RenderRoute route, bool reuseLargerBuffer)
    {
        // Drawing through the buffer Graphics uses target coordinates, and every render route copies
        // exactly the allocated rectangle to its location, leaving the rest of the destination untouched.
        // When the context reuses a larger bitmap from an earlier allocation, its leftover contents
        // outside the requested rectangle must not be copied either.
        Rectangle bounds = new(2, 1, 3, 2);

        using BufferedGraphicsContext context = new();
        using Bitmap source = CreateFilledBitmap(6, 5, s_background);
        using Bitmap destination = CreateFilledBitmap(6, 5, s_background);
        using Graphics sourceGraphics = Graphics.FromImage(source);
        using Graphics destinationGraphics = Graphics.FromImage(destination);

        if (reuseLargerBuffer)
        {
            using BufferedGraphics larger = context.Allocate(sourceGraphics, new Rectangle(0, 0, 6, 5));
            larger.Graphics.Clear(s_corner);
        }

        bool allocateOnHdc = route == RenderRoute.DefaultToTargetHdc;
        IntPtr sourceHdc = allocateOnHdc ? sourceGraphics.GetHdc() : IntPtr.Zero;
        try
        {
            using BufferedGraphics buffer = allocateOnHdc
                ? context.Allocate(sourceHdc, bounds)
                : context.Allocate(sourceGraphics, bounds);
            DrawPattern(buffer.Graphics, bounds);

            switch (route)
            {
                case RenderRoute.DefaultToTargetGraphics:
                case RenderRoute.DefaultToTargetHdc:
                    buffer.Render();
                    break;
                case RenderRoute.ExplicitGraphics:
                    buffer.Render(destinationGraphics);
                    break;
                case RenderRoute.ExplicitHdc:
                    IntPtr destinationHdc = destinationGraphics.GetHdc();
                    try
                    {
                        buffer.Render(destinationHdc);
                    }
                    finally
                    {
                        destinationGraphics.ReleaseHdc(destinationHdc);
                    }

                    break;
            }
        }
        finally
        {
            if (allocateOnHdc)
            {
                sourceGraphics.ReleaseHdc(sourceHdc);
            }
        }

        bool rendersToSource = route is RenderRoute.DefaultToTargetGraphics or RenderRoute.DefaultToTargetHdc;
        VerifyPattern(rendersToSource ? source : destination, bounds);
        VerifyArea(rendersToSource ? destination : source, Rectangle.Empty);
    }

    [Fact]
    public void Graphics_RepeatedRenders_RemainsOwnedByBufferAndCopiesLatestContents()
    {
        // The buffer keeps returning the same Graphics, rendering neither disposes it nor the explicit
        // target, and each render copies the buffer's current contents.
        Rectangle bounds = new(1, 1, 2, 2);

        using BufferedGraphicsContext context = new();
        using Bitmap source = CreateFilledBitmap(4, 4, s_background);
        using Bitmap destination = CreateFilledBitmap(4, 4, s_background);
        using Graphics sourceGraphics = Graphics.FromImage(source);
        using Graphics destinationGraphics = Graphics.FromImage(destination);
        using BufferedGraphics buffer = context.Allocate(sourceGraphics, bounds);

        Graphics bufferGraphics = buffer.Graphics;
        Assert.Same(bufferGraphics, buffer.Graphics);

        bufferGraphics.Clear(s_corner);
        buffer.Render(destinationGraphics);
        VerifyArea(destination, bounds, s_corner);

        Assert.Same(bufferGraphics, buffer.Graphics);
        DrawPattern(bufferGraphics, bounds);
        buffer.Render(destinationGraphics);
        VerifyPattern(destination, bounds);

        // The explicit target is still usable after rendering.
        destinationGraphics.Clear(s_background);
        VerifyArea(destination, Rectangle.Empty);
        VerifyArea(source, Rectangle.Empty);
    }

    [Fact]
    public void Render_NullGraphics_Nop()
    {
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        using BufferedGraphics bufferedGraphics = context.Allocate(graphics, new Rectangle(0, 0, 1, 1));
        bufferedGraphics.Render(null);
    }

    [Fact]
    public void Render_InvalidTargetDC_Nop()
    {
        using BufferedGraphicsContext context = new();
        using BufferedGraphics graphics = context.Allocate(null, Rectangle.Empty);
        graphics.Render(IntPtr.Zero);
        graphics.Render(-1);
    }

    private static Bitmap CreateFilledBitmap(int width, int height, Color color)
    {
        Bitmap bitmap = new(width, height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(color);
        return bitmap;
    }

    // Fills the bounds with the fill color and marks the top-left pixel so orientation is verified.
    private static void DrawPattern(Graphics graphics, Rectangle bounds)
    {
        using SolidBrush fill = new(s_fill);
        using SolidBrush corner = new(s_corner);
        graphics.FillRectangle(fill, bounds);
        graphics.FillRectangle(corner, new Rectangle(bounds.Location, new Size(1, 1)));
    }

    private static void VerifyPattern(Bitmap bitmap, Rectangle bounds)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color expected = !bounds.Contains(x, y) ? s_background
                    : x == bounds.X && y == bounds.Y ? s_corner
                    : s_fill;
                Assert.True(expected.ToArgb() == bitmap.GetPixel(x, y).ToArgb(), $"Unexpected color {bitmap.GetPixel(x, y)} at ({x}, {y}); expected {expected}.");
            }
        }
    }

    private static void VerifyArea(Bitmap bitmap, Rectangle bounds, Color inside = default)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color expected = bounds.Contains(x, y) ? inside : s_background;
                Assert.True(expected.ToArgb() == bitmap.GetPixel(x, y).ToArgb(), $"Unexpected color {bitmap.GetPixel(x, y)} at ({x}, {y}); expected {expected}.");
            }
        }
    }

    private static (IntPtr CompatibleDC, HGDIOBJ Bitmap) GetBufferHandles(Graphics bufferGraphics)
    {
        HDC hdc = (HDC)bufferGraphics.GetHdc();
        try
        {
            Assert.Equal(OBJ_TYPE.OBJ_MEMDC, (OBJ_TYPE)PInvokeCore.GetObjectType(hdc));
            HGDIOBJ bitmap = (HGDIOBJ)GetCurrentObject(hdc, (uint)OBJ_TYPE.OBJ_BITMAP);
            Assert.True(IsLiveBitmap(bitmap));
            return (hdc, bitmap);
        }
        finally
        {
            bufferGraphics.ReleaseHdc();
        }
    }

    // GetObjectType keeps reporting a DC type for deleted DCs, but GetMapMode fails for them. Check this
    // before creating another DC, because GDI can hand out the same cached handle again.
    private static bool IsLiveDC(IntPtr hdc) => GetMapMode(hdc) != 0;

    // GetObjectType keeps reporting OBJ_BITMAP for deleted handles, but GetObject fails for them.
    private static unsafe bool IsLiveBitmap(HGDIOBJ bitmap)
    {
        BITMAP info;
        return PInvokeCore.GetObject(bitmap, sizeof(BITMAP), &info) != 0;
    }

    // A bitmap can be selected into only one DC at a time, so failing to select it into a new memory DC
    // means the buffer's compatible DC still holds it.
    private static bool IsSelectedIntoDC(HGDIOBJ bitmap)
    {
        HDC dc = PInvokeCore.CreateCompatibleDC(HDC.Null);
        try
        {
            HGDIOBJ previous = PInvokeCore.SelectObject(dc, bitmap);
            if (previous.IsNull)
            {
                return true;
            }

            PInvokeCore.SelectObject(dc, previous);
            return false;
        }
        finally
        {
            PInvokeCore.DeleteDC(dc);
        }
    }

    [LibraryImport("gdi32.dll")]
    private static partial nint GetCurrentObject(nint hdc, uint type);

    [LibraryImport("gdi32.dll")]
    private static partial int GetMapMode(nint hdc);
}
