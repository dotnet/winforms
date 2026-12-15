// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Threading;

namespace System.Drawing.Tests;

public partial class BufferedGraphicsContextInvalidationTests
{
    private static readonly Rectangle s_bounds = new(0, 0, 3, 3);

    public enum ReleaseRoute
    {
        InvalidateAfterRelease,
        InvalidateWhileOutstanding,
        TemporaryBuffer
    }

    [Fact]
    public void Invalidate_WhileFree_DeletesRetainedBitmapAndKeepsContextUsable()
    {
        // Releasing a buffer keeps the context's bitmap for reuse; invalidating the idle context deletes it,
        // so the next allocation starts from a fresh bitmap, and the context retains buffers again afterwards.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);

        HGDIOBJ bitmap;
        using (BufferedGraphics buffer = context.Allocate(graphics, s_bounds))
        {
            Fill(buffer, Color.Blue);
            (_, bitmap) = GetBufferHandles(buffer);
        }

        Assert.True(IsLiveBitmap(bitmap));

        context.Invalidate();
        Assert.False(IsLiveBitmap(bitmap));

        using (BufferedGraphics buffer = context.Allocate(graphics, s_bounds))
        {
            Assert.False(buffer.DisposeContext);
            VerifyRender(buffer, Color.Black);
            Fill(buffer, Color.Red);
        }

        using (BufferedGraphics buffer = context.Allocate(graphics, s_bounds))
        {
            VerifyRender(buffer, Color.Red);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Invalidate_WhileBufferOutstanding_KeepsBufferUsableAndDiscardsItOnRelease(bool useHdc)
    {
        // Invalidating a context whose buffer is in use cannot tear the buffer down: the caller keeps
        // drawing and rendering through the same surface. The DC and bitmap are deleted only once the
        // buffer is released, so the next allocation starts from a fresh bitmap.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        IntPtr hdc = useHdc ? graphics.GetHdc() : IntPtr.Zero;

        try
        {
            IntPtr compatibleDC;
            HGDIOBJ bitmap;
            using (BufferedGraphics buffer = Allocate(context, graphics, hdc))
            {
                Graphics surface = buffer.Graphics;
                Fill(buffer, Color.Blue);
                (compatibleDC, bitmap) = GetBufferHandles(buffer);

                context.Invalidate();
                context.Invalidate();

                Assert.Same(surface, buffer.Graphics);
                Assert.True(IsLiveDC(compatibleDC));
                Assert.True(IsLiveBitmap(bitmap));
                VerifyRender(buffer, Color.Blue);

                Fill(buffer, Color.Red);
                VerifyRender(buffer, Color.Red);
            }

            Assert.False(IsLiveDC(compatibleDC));
            Assert.False(IsLiveBitmap(bitmap));

            using BufferedGraphics next = Allocate(context, graphics, hdc);

            // The released context serves the allocation itself rather than falling back to a temporary one.
            Assert.False(next.DisposeContext);
            VerifyRender(next, Color.Black);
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
    public void Dispose_WhileBufferOutstanding_ThrowsAndLeavesBufferAndRetainedBitmapIntact()
    {
        // Disposing a context whose buffer is in use is rejected without releasing anything: the buffer
        // keeps working, and after it is released the context still retains its bitmap and contents.
        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);

        IntPtr compatibleDC;
        HGDIOBJ bitmap;
        using (BufferedGraphics buffer = context.Allocate(graphics, s_bounds))
        {
            Fill(buffer, Color.Blue);
            (compatibleDC, bitmap) = GetBufferHandles(buffer);

            Assert.Throws<InvalidOperationException>(context.Dispose);

            Assert.True(IsLiveDC(compatibleDC));
            Assert.True(IsLiveBitmap(bitmap));
            VerifyRender(buffer, Color.Blue);
        }

        Assert.False(IsLiveDC(compatibleDC));
        Assert.True(IsLiveBitmap(bitmap));

        using (BufferedGraphics buffer = context.Allocate(graphics, s_bounds))
        {
            VerifyRender(buffer, Color.Blue);
        }

        context.Dispose();
        Assert.False(IsLiveBitmap(bitmap));
    }

    [Theory]
    [InlineData(ReleaseRoute.InvalidateAfterRelease)]
    [InlineData(ReleaseRoute.InvalidateWhileOutstanding)]
    [InlineData(ReleaseRoute.TemporaryBuffer)]
    public void AllocateRenderRelease_Repeated_DeletesBufferHandlesAndReturnsGdiObjectsToBaseline(ReleaseRoute route)
    {
        // Every allocate/paint/render cycle that ends with the buffer discarded (by invalidating after or
        // during use, or by exceeding MaximumBuffer) deletes that cycle's DC and bitmap, so repeating the
        // cycle does not accumulate GDI objects in the process.
        const int Iterations = 100;
        const int Tolerance = 20;

        using BufferedGraphicsContext context = new();
        using Bitmap image = new(3, 3);
        using Graphics graphics = Graphics.FromImage(image);
        using Bitmap target = new(3, 3);
        using Graphics targetGraphics = Graphics.FromImage(target);
        Rectangle bounds = route == ReleaseRoute.TemporaryBuffer
            ? new(0, 0, context.MaximumBuffer.Width + 1, context.MaximumBuffer.Height + 1)
            : s_bounds;

        // Warm up once so lazily created process-wide GDI objects are not counted as growth.
        RunCycle();
        uint baseline = GetGdiObjectCount();

        for (int i = 0; i < Iterations; i++)
        {
            RunCycle();
        }

        Assert.InRange(GetGdiObjectCount(), 0u, baseline + Tolerance);

        void RunCycle()
        {
            IntPtr compatibleDC;
            HGDIOBJ bitmap;
            using (BufferedGraphics buffer = context.Allocate(graphics, bounds))
            {
                Assert.Equal(route == ReleaseRoute.TemporaryBuffer, buffer.DisposeContext);
                Fill(buffer, Color.Blue);
                buffer.Render(targetGraphics);
                (compatibleDC, bitmap) = GetBufferHandles(buffer);

                if (route == ReleaseRoute.InvalidateWhileOutstanding)
                {
                    context.Invalidate();
                }
            }

            if (route == ReleaseRoute.InvalidateAfterRelease)
            {
                Assert.True(IsLiveBitmap(bitmap));
                context.Invalidate();
            }

            Assert.False(IsLiveDC(compatibleDC));
            Assert.False(IsLiveBitmap(bitmap));
            Assert.Equal(Color.Blue.ToArgb(), target.GetPixel(0, 0).ToArgb());
            targetGraphics.Clear(Color.White);
        }
    }

    internal static void Fill(BufferedGraphics buffer, Color color)
    {
        using SolidBrush brush = new(color);
        buffer.Graphics.FillRectangle(brush, s_bounds);
    }

    internal static void VerifyRender(BufferedGraphics buffer, Color expected)
    {
        using Bitmap target = new(3, 3);
        using (Graphics targetGraphics = Graphics.FromImage(target))
        {
            targetGraphics.Clear(Color.White);
            buffer.Render(targetGraphics);
        }

        Helpers.VerifyBitmap(target,
        [
            [expected, expected, expected],
            [expected, expected, expected],
            [expected, expected, expected]
        ]);
    }

    // Returns the buffer's memory DC and the bitmap currently selected into it.
    internal static (IntPtr CompatibleDC, HGDIOBJ Bitmap) GetBufferHandles(BufferedGraphics buffer)
    {
        IntPtr hdc = buffer.Graphics.GetHdc();
        try
        {
            Assert.Equal(OBJ_TYPE.OBJ_MEMDC, (OBJ_TYPE)PInvokeCore.GetObjectType((HDC)hdc));
            HGDIOBJ bitmap = (HGDIOBJ)GetCurrentObject(hdc, (uint)OBJ_TYPE.OBJ_BITMAP);
            Assert.True(IsLiveBitmap(bitmap));
            return (hdc, bitmap);
        }
        finally
        {
            buffer.Graphics.ReleaseHdc();
        }
    }

    // GetObjectType keeps reporting a DC type for deleted DCs, but GetMapMode fails for them. Check this
    // before creating another DC, because GDI can hand out the same handle value again.
    internal static bool IsLiveDC(IntPtr hdc) => GetMapMode(hdc) != 0;

    // GetObjectType keeps reporting OBJ_BITMAP for deleted handles, but GetObject fails for them.
    internal static unsafe bool IsLiveBitmap(HGDIOBJ bitmap)
    {
        BITMAP info;
        return PInvokeCore.GetObject(bitmap, sizeof(BITMAP), &info) != 0;
    }

    private static uint GetGdiObjectCount()
    {
        using Process process = Process.GetCurrentProcess();
        Marshal.SetLastPInvokeError(0);
        uint count = PInvokeCore.GetGuiResources(new HANDLE(process.Handle), GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS);

        // Zero is a valid count; it means failure only when the call also reports an error.
        if (count == 0)
        {
            Assert.Equal(0, Marshal.GetLastPInvokeError());
        }

        return count;
    }

    private static BufferedGraphics Allocate(BufferedGraphicsContext context, Graphics graphics, IntPtr hdc) =>
        hdc == IntPtr.Zero ? context.Allocate(graphics, s_bounds) : context.Allocate(hdc, s_bounds);

    [LibraryImport("gdi32.dll")]
    private static partial nint GetCurrentObject(nint hdc, uint type);

    [LibraryImport("gdi32.dll")]
    private static partial int GetMapMode(nint hdc);
}
