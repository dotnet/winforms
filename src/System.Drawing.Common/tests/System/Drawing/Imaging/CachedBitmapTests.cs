// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;

namespace System.Drawing.Imaging.Tests;

#if NET8_0_OR_GREATER
public class CachedBitmapTests
{
    [Fact]
    public void Ctor_Throws_ArgumentNullException()
    {
        // A missing source bitmap or formatting graphics is rejected with the offending parameter name,
        // and the bitmap is validated first when both are missing.
        using Bitmap bitmap = new(10, 10);
        using var graphics = Graphics.FromImage(bitmap);

        Assert.Equal("graphics", Assert.Throws<ArgumentNullException>(() => new CachedBitmap(bitmap, null!)).ParamName);
        Assert.Equal("bitmap", Assert.Throws<ArgumentNullException>(() => new CachedBitmap(null!, graphics)).ParamName);
        Assert.Equal("bitmap", Assert.Throws<ArgumentNullException>(() => new CachedBitmap(null!, null!)).ParamName);
    }

    [Fact]
    public void Ctor_ValidArguments_AllocatesDistinctNativeHandles()
    {
        // Each cached copy owns its own native GDI+ allocation, even when built from the same bitmap and graphics.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using CachedBitmap first = new(bitmap, graphics);
        using CachedBitmap second = new(bitmap, graphics);

        Assert.NotEqual(0, first.Handle);
        Assert.NotEqual(0, second.Handle);
        Assert.NotEqual(first.Handle, second.Handle);
    }

    [Fact]
    public void Ctor_SourceChangedAndDisposed_CachedCopyKeepsOriginalPixels()
    {
        // The cached copy is a snapshot: later changes to the source bitmap and disposing the source bitmap
        // and the formatting graphics do not affect what the cached copy draws.
        CachedBitmap cachedBitmap;
        using (Bitmap source = new(4, 4, PixelFormat.Format32bppArgb))
        using (Bitmap device = new(1, 1, PixelFormat.Format32bppArgb))
        using (Graphics deviceGraphics = Graphics.FromImage(device))
        {
            using (Graphics sourceGraphics = Graphics.FromImage(source))
            {
                sourceGraphics.Clear(Color.Red);
            }

            cachedBitmap = new(source, deviceGraphics);

            using (Graphics sourceGraphics = Graphics.FromImage(source))
            {
                sourceGraphics.Clear(Color.Blue);
            }
        }

        using (cachedBitmap)
        {
            using Bitmap target = new(8, 8, PixelFormat.Format32bppArgb);
            using (Graphics targetGraphics = Graphics.FromImage(target))
            {
                targetGraphics.DrawCachedBitmap(cachedBitmap, 2, 2);
            }

            for (int y = 0; y < target.Height; y++)
            {
                for (int x = 0; x < target.Width; x++)
                {
                    bool inside = x is >= 2 and < 6 && y is >= 2 and < 6;
                    Assert.Equal(inside ? Color.Red.ToArgb() : Color.Empty.ToArgb(), target.GetPixel(x, y).ToArgb());
                }
            }
        }
    }

    [Fact]
    public void Dispose_ClearsHandle_RepeatedDisposeDoesNotReleaseAgain()
    {
        // Disposing clears the native handle. Further Dispose calls must not reach GDI+ again; a second native
        // release of the cleared handle would be reported as an invalid parameter.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        CachedBitmap cachedBitmap = new(bitmap, graphics);
        Assert.NotEqual(0, cachedBitmap.Handle);

        cachedBitmap.Dispose();
        Assert.Equal(0, cachedBitmap.Handle);

        cachedBitmap.Dispose();
        cachedBitmap.Dispose();
        Assert.Equal(0, cachedBitmap.Handle);
    }

    [Fact]
    public void Undisposed_IsCollectedWithoutAffectingSource()
    {
        // A cached copy that is never disposed becomes unreachable and is collected, including any finalization,
        // and the bitmap and graphics it was created from stay usable afterwards.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);

        WeakReference abandoned = CreateAbandonedCachedBitmap(bitmap, graphics);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(abandoned.IsAlive);

        using CachedBitmap replacement = new(bitmap, graphics);
        Assert.NotEqual(0, replacement.Handle);
        graphics.DrawCachedBitmap(replacement, 0, 0);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAbandonedCachedBitmap(Bitmap bitmap, Graphics graphics)
    {
        CachedBitmap cachedBitmap = new(bitmap, graphics);
        Assert.NotEqual(0, cachedBitmap.Handle);
        return new WeakReference(cachedBitmap, trackResurrection: true);
    }
}
#endif
