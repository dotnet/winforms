// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Windows.Win32.Graphics.Gdi;

namespace System.Drawing.Tests;

public class BufferedGraphicsManagerTests
{
    [Fact]
    public void Current_Get_ReturnsSameInstance()
    {
        Assert.Same(BufferedGraphicsManager.Current, BufferedGraphicsManager.Current);
        Assert.NotNull(BufferedGraphicsManager.Current);
    }

    private static readonly Rectangle s_smallBounds = new(0, 0, 3, 3);

    [Fact]
    public void Current_GetFromAnotherThread_ReturnsSameUsableInstance()
    {
        // The shared context belongs to the process rather than a thread, so a worker thread
        // sees the same instance, can paint through it, and its exit leaves the shared buffer intact.
        BufferedGraphicsContext? workerContext = null;
        Exception? workerException = null;

        Thread thread = new(() =>
        {
            try
            {
                workerContext = BufferedGraphicsManager.Current;
                using Bitmap image = new(3, 3);
                using Graphics graphics = Graphics.FromImage(image);
                using BufferedGraphics buffer = workerContext.Allocate(graphics, s_smallBounds);
                FillAndVerifyRender(buffer, Color.Blue);
            }
            catch (Exception ex)
            {
                workerException = ex;
            }
        });

        thread.Start();
        thread.Join();

        Assert.Null(workerException);
        Assert.Same(BufferedGraphicsManager.Current, workerContext);

        // The worker's painting is still in the shared buffer after the worker thread has exited.
        using Bitmap testImage = new(3, 3);
        using Graphics testGraphics = Graphics.FromImage(testImage);
        using BufferedGraphics testBuffer = BufferedGraphicsManager.Current.Allocate(testGraphics, s_smallBounds);
        VerifyRender(testBuffer, Color.Blue);
    }

    [Fact]
    public void Current_CallerCreatedContext_IsSeparateInstance()
    {
        // A context created by the caller is a new, independent object; changing its settings
        // does not change the shared context.
        BufferedGraphicsContext current = BufferedGraphicsManager.Current;
        Size currentMaximumBuffer = current.MaximumBuffer;

        using BufferedGraphicsContext context = new();
        Assert.NotSame(current, context);

        context.MaximumBuffer = new Size(currentMaximumBuffer.Width + 10, currentMaximumBuffer.Height + 10);
        Assert.Equal(currentMaximumBuffer, current.MaximumBuffer);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Current_DisposeBuffer_KeepsSharedBufferAlive(bool useHdc)
    {
        // Painting through the shared context works for both the Graphics and the HDC overloads, and
        // disposing the resulting buffer only releases it: the next allocation reuses the same retained
        // bitmap, so previous content is still there.
        BufferedGraphicsContext current = BufferedGraphicsManager.Current;
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        IntPtr hdc = useHdc ? graphics.GetHdc() : IntPtr.Zero;

        try
        {
            using (BufferedGraphics buffer = useHdc ? current.Allocate(hdc, s_smallBounds) : current.Allocate(graphics, s_smallBounds))
            {
                FillAndVerifyRender(buffer, Color.Blue);
            }

            using (BufferedGraphics buffer = useHdc ? current.Allocate(hdc, s_smallBounds) : current.Allocate(graphics, s_smallBounds))
            {
                VerifyRender(buffer, Color.Blue);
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

    [Fact]
    public void Current_DisposeOversizedBuffer_DoesNotDisposeSharedContext()
    {
        // A request larger than the maximum buffer is served by a temporary context that is torn
        // down with its buffer; that teardown must leave the shared context's retained buffer intact.
        BufferedGraphicsContext current = BufferedGraphicsManager.Current;
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);

        using (BufferedGraphics buffer = current.Allocate(graphics, s_smallBounds))
        {
            FillAndVerifyRender(buffer, Color.Blue);
        }

        Rectangle oversized = new(0, 0, current.MaximumBuffer.Width + 1, current.MaximumBuffer.Height + 1);
        using (BufferedGraphics buffer = current.Allocate(graphics, oversized))
        {
            FillAndVerifyRender(buffer, Color.Red);
        }

        using (BufferedGraphics buffer = current.Allocate(graphics, s_smallBounds))
        {
            VerifyRender(buffer, Color.Blue);
        }
    }

    [Fact]
    public void Current_AllocateWhileBusy_ReturnsIndependentBuffer()
    {
        // While a buffer from the shared context is outstanding, a second request gets its own
        // temporary buffer. Disposing that one must not disturb the outstanding shared buffer or the
        // shared context.
        BufferedGraphicsContext current = BufferedGraphicsManager.Current;
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);

        using (BufferedGraphics first = current.Allocate(graphics, s_smallBounds))
        {
            Fill(first, Color.Blue);

            using (BufferedGraphics second = current.Allocate(graphics, s_smallBounds))
            {
                Assert.NotSame(first.Graphics, second.Graphics);
                FillAndVerifyRender(second, Color.Red);
            }

            VerifyRender(first, Color.Blue);
        }

        using BufferedGraphics buffer = current.Allocate(graphics, s_smallBounds);
        VerifyRender(buffer, Color.Blue);
    }

    [Fact]
    public void CallerCreatedContext_Dispose_DoesNotAffectCurrent()
    {
        // Buffers from a caller-created context are separate from the shared buffer: painting into
        // them and disposing the context leaves the shared context's content untouched. Only the
        // explicit Dispose of the caller's own context discards its retained buffer.
        BufferedGraphicsContext current = BufferedGraphicsManager.Current;
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);

        using (BufferedGraphics buffer = current.Allocate(graphics, s_smallBounds))
        {
            FillAndVerifyRender(buffer, Color.Blue);
        }

        using BufferedGraphicsContext context = new();
        using (BufferedGraphics buffer = context.Allocate(graphics, s_smallBounds))
        {
            FillAndVerifyRender(buffer, Color.Red);
        }

        // Disposing the buffer does not dispose the caller's context either.
        using (BufferedGraphics buffer = context.Allocate(graphics, s_smallBounds))
        {
            VerifyRender(buffer, Color.Red);
        }

        // After its own Dispose, the caller's context starts over with a fresh (black) buffer.
        context.Dispose();
        using (BufferedGraphics buffer = context.Allocate(graphics, s_smallBounds))
        {
            VerifyRender(buffer, Color.Black);
        }

        using (BufferedGraphics buffer = current.Allocate(graphics, s_smallBounds))
        {
            VerifyRender(buffer, Color.Blue);
        }
    }

    [Fact]
    public void Current_Invalidate_DeletesSharedBitmapAndKeepsSameUsableInstance()
    {
        // Invalidating the idle shared context, as happens at process exit, deletes its retained bitmap,
        // but Current stays the same instance: it hands out a fresh buffer and retains buffers again.
        BufferedGraphicsContext current = BufferedGraphicsManager.Current;
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);

        HGDIOBJ bitmap;
        using (BufferedGraphics buffer = current.Allocate(graphics, s_smallBounds))
        {
            FillAndVerifyRender(buffer, Color.Blue);
            (_, bitmap) = BufferedGraphicsContextInvalidationTests.GetBufferHandles(buffer);
        }

        Assert.True(BufferedGraphicsContextInvalidationTests.IsLiveBitmap(bitmap));

        current.Invalidate();
        Assert.False(BufferedGraphicsContextInvalidationTests.IsLiveBitmap(bitmap));
        Assert.Same(current, BufferedGraphicsManager.Current);

        using (BufferedGraphics buffer = current.Allocate(graphics, s_smallBounds))
        {
            Assert.False(buffer.DisposeContext);
            VerifyRender(buffer, Color.Black);
            FillAndVerifyRender(buffer, Color.Red);
        }

        using (BufferedGraphics buffer = current.Allocate(graphics, s_smallBounds))
        {
            VerifyRender(buffer, Color.Red);
        }
    }

    private static void Fill(BufferedGraphics buffer, Color color)
    {
        using SolidBrush brush = new(color);
        buffer.Graphics.FillRectangle(brush, s_smallBounds);
    }

    private static void FillAndVerifyRender(BufferedGraphics buffer, Color color)
    {
        Fill(buffer, color);
        VerifyRender(buffer, color);
    }

    private static void VerifyRender(BufferedGraphics buffer, Color expected)
    {
        using Bitmap target = new(3, 3);
        using (Graphics targetGraphics = Graphics.FromImage(target))
        {
            buffer.Render(targetGraphics);
        }

        Helpers.VerifyBitmap(target,
        [
            [expected, expected, expected],
            [expected, expected, expected],
            [expected, expected, expected]
        ]);
    }
}
