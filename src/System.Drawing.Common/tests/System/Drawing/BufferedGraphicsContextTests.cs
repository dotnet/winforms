// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;

namespace System.Drawing.Tests;

public class BufferedGraphicsContextTests
{
    [Fact]
    public void Ctor_Default()
    {
        using BufferedGraphicsContext context = new();
        Assert.Equal(new Size(225, 96), context.MaximumBuffer);
    }

    [Fact]
    public void Allocate_ValidTargetGraphics_Success()
    {
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using BufferedGraphics bufferedGraphics = context.Allocate(graphics, Rectangle.Empty);
        Assert.NotNull(bufferedGraphics.Graphics);

        context.Invalidate();
    }

    [Fact]
    public void Allocate_SmallRectWithTargetGraphics_Success()
    {
        // A request that fits in the maximum buffer gets a drawing surface of exactly the requested size.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Rectangle bounds = new(0, 0, context.MaximumBuffer.Width - 1, context.MaximumBuffer.Height - 1);
        using BufferedGraphics bufferedGraphics = context.Allocate(graphics, bounds);
        Assert.NotNull(bufferedGraphics.Graphics);
        Assert.Equal(bounds, Rectangle.Round(bufferedGraphics.Graphics.VisibleClipBounds));

        context.Invalidate();
    }

    [Fact]
    public void Allocate_LargeRectWithTargetGraphics_Success()
    {
        // A request larger than the maximum buffer still gets a drawing surface of exactly the requested size.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Rectangle bounds = new(0, 0, context.MaximumBuffer.Width + 1, context.MaximumBuffer.Height + 1);
        using BufferedGraphics bufferedGraphics = context.Allocate(graphics, bounds);
        Assert.NotNull(bufferedGraphics.Graphics);
        Assert.Equal(bounds, Rectangle.Round(bufferedGraphics.Graphics.VisibleClipBounds));

        context.Invalidate();
    }

    [Fact]
    public void Allocate_ValidTargetHdc_Success()
    {
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        try
        {
            IntPtr hdc = graphics.GetHdc();
            using (BufferedGraphics bufferedGraphics = context.Allocate(hdc, Rectangle.Empty))
            {
                Assert.NotNull(bufferedGraphics.Graphics);
            }

            context.Invalidate();
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void Allocate_SmallRectWithTargetHdc_Success()
    {
        // A request that fits in the maximum buffer gets a drawing surface of exactly the requested size.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        try
        {
            IntPtr hdc = graphics.GetHdc();
            Rectangle bounds = new(0, 0, context.MaximumBuffer.Width - 1, context.MaximumBuffer.Height - 1);
            using (BufferedGraphics bufferedGraphics = context.Allocate(hdc, bounds))
            {
                Assert.NotNull(bufferedGraphics.Graphics);
                Assert.Equal(bounds, Rectangle.Round(bufferedGraphics.Graphics.VisibleClipBounds));
            }

            context.Invalidate();
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void Allocate_LargeRectWithTargetHdc_Success()
    {
        // A request larger than the maximum buffer still gets a drawing surface of exactly the requested size.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        try
        {
            IntPtr hdc = graphics.GetHdc();
            Rectangle bounds = new(0, 0, context.MaximumBuffer.Width + 1, context.MaximumBuffer.Height + 1);
            using (BufferedGraphics bufferedGraphics = context.Allocate(hdc, bounds))
            {
                Assert.NotNull(bufferedGraphics.Graphics);
                Assert.Equal(bounds, Rectangle.Round(bufferedGraphics.Graphics.VisibleClipBounds));
            }

            context.Invalidate();
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void Allocate_InvalidHdc_ThrowsArgumentException()
    {
        using BufferedGraphicsContext context = new();
        AssertExtensions.Throws<ArgumentException>(null, () => context.Allocate(-1, new Rectangle(0, 0, 10, 10)));
    }

    [Fact]
    public void Allocate_NullGraphicsZeroSize_Success()
    {
        using BufferedGraphicsContext context = new();
        using BufferedGraphics graphics = context.Allocate(null, Rectangle.Empty);
        Assert.NotNull(graphics.Graphics);
    }

    [Fact]
    public void Allocate_NullGraphicsNonZeroSize_ThrowsArgumentNullException()
    {
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        Assert.Throws<ArgumentNullException>("hdc", () => context.Allocate(null, new Rectangle(0, 0, 10, 10)));
    }

    [Fact]
    public void Allocate_DisposedGraphics_ThrowsArgumentException()
    {
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        Rectangle largeRectangle = new(0, 0, context.MaximumBuffer.Width + 1, context.MaximumBuffer.Height + 1);
        AssertExtensions.Throws<ArgumentException>(null, () => context.Allocate(graphics, largeRectangle));
        AssertExtensions.Throws<ArgumentException>(null, () => context.Allocate(graphics, Rectangle.Empty));
    }

    [Fact]
    public void Allocate_BusyGraphics_ThrowsInvalidOperationException()
    {
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        try
        {
            graphics.GetHdc();

            Rectangle largeRectangle = new(0, 0, context.MaximumBuffer.Width + 1, context.MaximumBuffer.Height + 1);
            Assert.Throws<InvalidOperationException>(() => context.Allocate(graphics, largeRectangle));
            Assert.Throws<InvalidOperationException>(() => context.Allocate(graphics, Rectangle.Empty));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Theory]
    [InlineData(false, 0, 0, 10, 10)]
    [InlineData(true, 0, 0, 10, 10)]
    [InlineData(false, 2, 3, 4, 5)]
    [InlineData(true, 2, 3, 4, 5)]
    [InlineData(false, -2, -3, 4, 5)]
    [InlineData(true, -2, -3, 4, 5)]
    public void Allocate_TargetRectangle_BufferCoversRequestedBoundsAtOrigin(bool useHdc, int x, int y, int width, int height)
    {
        // The buffer is drawn in target coordinates: its surface starts at the requested origin and has the
        // requested size, so painting far outside the bounds only lands inside them. Rendering copies exactly
        // that area to the same place in another target, and to the original Graphics or HDC the buffer was
        // allocated for.
        Rectangle bounds = new(x, y, width, height);
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.Clear(Color.White);
        IntPtr hdc = useHdc ? graphics.GetHdc() : IntPtr.Zero;

        try
        {
            using BufferedGraphics buffer = Allocate(context, graphics, hdc, bounds);
            Assert.Equal(bounds, Rectangle.Round(buffer.Graphics.VisibleClipBounds));
            using (Matrix transform = buffer.Graphics.Transform)
            {
                Assert.Equal(-x, transform.OffsetX);
                Assert.Equal(-y, transform.OffsetY);
            }

            using SolidBrush brush = new(Color.Red);
            buffer.Graphics.FillRectangle(brush, -20, -20, 50, 50);
            VerifyRender(buffer, new Size(10, 10), bounds, Color.Red);

            buffer.Render();
        }
        finally
        {
            if (useHdc)
            {
                graphics.ReleaseHdc();
            }
        }

        VerifyArea(image, bounds, Color.Red);
    }

    [Fact]
    public void Allocate_SmallerThanRetainedBuffer_RendersOnlyRequestedArea()
    {
        // After a larger allocation, a smaller one reuses the retained bitmap: its earlier content shows
        // through at the new origin, but only the requested area is rendered back to the target.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(6, 6);
        using Graphics graphics = Graphics.FromImage(image);
        using (BufferedGraphics buffer = context.Allocate(graphics, new Rectangle(0, 0, 6, 6)))
        {
            buffer.Graphics.Clear(Color.Red);
        }

        Rectangle bounds = new(1, 2, 3, 2);
        using (BufferedGraphics buffer = context.Allocate(graphics, bounds))
        {
            VerifyRender(buffer, new Size(6, 6), bounds, Color.Red);

            buffer.Graphics.Clear(Color.Blue);
            VerifyRender(buffer, new Size(6, 6), bounds, Color.Blue);
        }
    }

    [Theory]
    [InlineData(10, 10, false, true)]
    [InlineData(100, 1, true, true)]
    [InlineData(1, 100, false, true)]
    [InlineData(50, 1, false, true)]
    [InlineData(1, 50, true, true)]
    [InlineData(11, 10, true, false)]
    [InlineData(101, 1, false, false)]
    [InlineData(10, 11, true, false)]
    public void Allocate_AreaComparedWithMaximumBuffer_ChoosesRetainedOrTemporaryBuffer(int width, int height, bool useHdc, bool expectRetained)
    {
        // Whether the context keeps the buffer depends only on area: requests up to MaximumBuffer's
        // width * height use the retained buffer, even when one side is longer than the maximum's, while
        // anything larger gets a temporary buffer that is discarded on release. Either way the caller
        // gets a surface of the requested size.
        using BufferedGraphicsContext context = new() { MaximumBuffer = new Size(10, 10) };
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        IntPtr hdc = useHdc ? graphics.GetHdc() : IntPtr.Zero;
        Rectangle bounds = new(0, 0, width, height);
        Rectangle pixel = new(0, 0, 1, 1);

        try
        {
            using (BufferedGraphics buffer = Allocate(context, graphics, hdc, bounds))
            {
                Assert.Equal(bounds, Rectangle.Round(buffer.Graphics.VisibleClipBounds));
                buffer.Graphics.Clear(Color.Blue);
                VerifyRender(buffer, new Size(1, 1), pixel, Color.Blue);
            }

            using (BufferedGraphics buffer = Allocate(context, graphics, hdc, pixel))
            {
                VerifyRender(buffer, new Size(1, 1), pixel, expectRetained ? Color.Blue : Color.Black);
            }
        }
        finally
        {
            if (useHdc)
            {
                graphics.ReleaseHdc();
            }
        }
    }

    [Theory]
    [InlineData(false, 0, 10)]
    [InlineData(true, 0, 10)]
    [InlineData(false, 10, 0)]
    [InlineData(true, 10, 0)]
    [InlineData(false, -1, 10)]
    [InlineData(true, 10, -1)]
    public void Allocate_EmptyOrNegativeSideOnNewContext_ThrowsWin32ExceptionAndContextStaysUsable(bool useHdc, int width, int height)
    {
        // A new context cannot create a bitmap with one empty or negative side. The failure must leave the
        // context free, so later allocations still use and keep its retained buffer.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        IntPtr hdc = useHdc ? graphics.GetHdc() : IntPtr.Zero;
        Rectangle bounds = new(0, 0, 3, 3);

        try
        {
            Assert.Throws<Win32Exception>(() =>
            {
                using BufferedGraphics unexpected = Allocate(context, graphics, hdc, new Rectangle(0, 0, width, height));
            });

            using (BufferedGraphics buffer = Allocate(context, graphics, hdc, bounds))
            {
                buffer.Graphics.Clear(Color.Blue);
            }

            using (BufferedGraphics buffer = Allocate(context, graphics, hdc, bounds))
            {
                VerifyRender(buffer, new Size(3, 3), bounds, Color.Blue);
            }
        }
        finally
        {
            if (useHdc)
            {
                graphics.ReleaseHdc();
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Allocate_WhileBufferOutstanding_ReturnsIndependentBufferOfRequestedSize(bool useHdc)
    {
        // A second request while the retained buffer is in use gets a separate buffer with its own bounds.
        // The context stays busy until the first buffer is released, and painting the second buffer does
        // not change the first buffer or the retained content.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        IntPtr hdc = useHdc ? graphics.GetHdc() : IntPtr.Zero;
        Rectangle bounds = new(0, 0, 3, 3);

        try
        {
            BufferedGraphics first = Allocate(context, graphics, hdc, bounds);
            try
            {
                first.Graphics.Clear(Color.Blue);

                Rectangle secondBounds = new(1, 1, 5, 4);
                using (BufferedGraphics second = Allocate(context, graphics, hdc, secondBounds))
                {
                    Assert.NotSame(first.Graphics, second.Graphics);
                    Assert.Equal(secondBounds, Rectangle.Round(second.Graphics.VisibleClipBounds));
                    second.Graphics.Clear(Color.Red);
                    VerifyRender(second, new Size(6, 5), secondBounds, Color.Red);
                }

                Assert.Throws<InvalidOperationException>(context.Dispose);
                VerifyRender(first, new Size(3, 3), bounds, Color.Blue);
            }
            finally
            {
                first.Dispose();
            }

            using BufferedGraphics third = Allocate(context, graphics, hdc, bounds);
            VerifyRender(third, new Size(3, 3), bounds, Color.Blue);
        }
        finally
        {
            if (useHdc)
            {
                graphics.ReleaseHdc();
            }
        }
    }

    [Fact]
    public void Invalidate_CallMultipleTimes_Success()
    {
        using BufferedGraphicsContext context = new();
        context.Invalidate();
        context.Invalidate();
    }

    [Fact]
    public void MaximumBuffer_SetValid_ReturnsExpected()
    {
        using BufferedGraphicsContext context = new();
        context.MaximumBuffer = new Size(10, 10);
        Assert.Equal(new Size(10, 10), context.MaximumBuffer);

        context.MaximumBuffer = new Size(255, 255);
        Assert.Equal(new Size(255, 255), context.MaximumBuffer);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void MaximumBuffer_SetInvalidWidth_ThrowsArgumentException(int width)
    {
        using BufferedGraphicsContext context = new();
        AssertExtensions.Throws<ArgumentException>("value", null, () => context.MaximumBuffer = new Size(width, 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void MaximumBuffer_SetInvalidHeight_ThrowsArgumentException(int height)
    {
        using BufferedGraphicsContext context = new();
        AssertExtensions.Throws<ArgumentException>("value", null, () => context.MaximumBuffer = new Size(1, height));
    }

    [Theory]
    [InlineData(300, 300, true)]
    [InlineData(96, 225, true)]
    [InlineData(300, 60, false)]
    [InlineData(10, 10, false)]
    public void MaximumBuffer_Set_DiscardsRetainedBufferOnlyWhenAreaShrinks(int width, int height, bool expectRetained)
    {
        // Growing MaximumBuffer, or reshaping it with the same area, keeps the retained buffer and its
        // content. Shrinking the area discards it, even when one side grows, so the next allocation starts
        // from a fresh bitmap.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        Rectangle bounds = new(0, 0, 3, 3);

        using (BufferedGraphics buffer = context.Allocate(graphics, bounds))
        {
            buffer.Graphics.Clear(Color.Blue);
        }

        context.MaximumBuffer = new Size(width, height);
        Assert.Equal(new Size(width, height), context.MaximumBuffer);

        using BufferedGraphics next = context.Allocate(graphics, bounds);
        VerifyRender(next, new Size(3, 3), bounds, expectRetained ? Color.Blue : Color.Black);
    }

    [Fact]
    public void MaximumBuffer_ShrinkWhileBufferOutstanding_DiscardsRetainedBufferAfterRelease()
    {
        // Shrinking MaximumBuffer while a buffer is in use does not disturb that buffer; the retained bitmap
        // is only discarded once the buffer is released.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        Rectangle bounds = new(0, 0, 3, 3);

        using (BufferedGraphics buffer = context.Allocate(graphics, bounds))
        {
            buffer.Graphics.Clear(Color.Blue);

            context.MaximumBuffer = new Size(10, 10);
            Assert.Equal(new Size(10, 10), context.MaximumBuffer);
            VerifyRender(buffer, new Size(3, 3), bounds, Color.Blue);
        }

        using BufferedGraphics next = context.Allocate(graphics, bounds);
        VerifyRender(next, new Size(3, 3), bounds, Color.Black);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AllocateBufferedGraphicsContext() => new BufferedGraphicsContext();

    [Fact]
    public void Finalize_Invoke_Success()
    {
        // This makes sure than finalization doesn't cause any errors or debug assertions.
        AllocateBufferedGraphicsContext();

        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    [Fact]
    public void Dispose_BusyAndValidated_ThrowsInvalidOperationException()
    {
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using (context.Allocate(graphics, Rectangle.Empty))
        {
            Assert.Throws<InvalidOperationException>(context.Dispose);
        }
    }

    [Fact]
    public void Dispose_BusyAndInvalidated_ThrowsInvalidOperationException()
    {
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using (context.Allocate(graphics, Rectangle.Empty))
        {
            context.Invalidate();
            Assert.Throws<InvalidOperationException>(context.Dispose);
        }
    }

    private static BufferedGraphics Allocate(BufferedGraphicsContext context, Graphics graphics, IntPtr hdc, Rectangle bounds) =>
        hdc == IntPtr.Zero ? context.Allocate(graphics, bounds) : context.Allocate(hdc, bounds);

    private static void VerifyRender(BufferedGraphics buffer, Size targetSize, Rectangle expectedArea, Color expected)
    {
        using Bitmap target = new(targetSize.Width, targetSize.Height);
        using (Graphics targetGraphics = Graphics.FromImage(target))
        {
            targetGraphics.Clear(Color.White);
            buffer.Render(targetGraphics);
        }

        VerifyArea(target, expectedArea, expected);
    }

    private static void VerifyArea(Bitmap bitmap, Rectangle expectedArea, Color expected)
    {
        Color[][] expectedColors = new Color[bitmap.Height][];
        for (int y = 0; y < bitmap.Height; y++)
        {
            expectedColors[y] = new Color[bitmap.Width];
            for (int x = 0; x < bitmap.Width; x++)
            {
                expectedColors[y][x] = expectedArea.Contains(x, y) ? expected : Color.White;
            }
        }

        Helpers.VerifyBitmap(bitmap, expectedColors);
    }
}
