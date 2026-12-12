// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

public class GraphicsWindowLifetimeTests
{
    // A Graphics created for a window only borrows that window. Disposing it, with or without a device
    // context still acquired from it, leaves the owning control's window alive and usable by a new
    // Graphics, and the disposed Graphics then rejects further calls with ArgumentException. Disposing
    // again is a no-op. The control is never shown, so the checks use native GDI+ state rather than drawing.
    [WinFormsTheory]
    [BoolData]
    public void Graphics_FromHwnd_Dispose_KeepsBorrowedWindow(bool acquireHdc)
    {
        using Control control = new() { Size = new Size(20, 20) };
        IntPtr handle = control.Handle;
        int handleDestroyedCount = 0;
        control.HandleDestroyed += (sender, e) => handleDestroyedCount++;

        Graphics graphics = Graphics.FromHwnd(handle);
        try
        {
            AssertTransformUsable(graphics);
            if (acquireHdc)
            {
                IntPtr hdc = graphics.GetHdc();
                Assert.Equal((HWND)handle, PInvokeCore.WindowFromDC((HDC)hdc));
            }

            graphics.Dispose();
            AssertDisposed(graphics);
            AssertWindowAlive(control, handle, handleDestroyedCount);

            graphics.Dispose();
            AssertDisposed(graphics);
            AssertWindowAlive(control, handle, handleDestroyedCount);
        }
        finally
        {
            graphics.Dispose();
        }

        // The window can still be used by a new Graphics and lend out its device context.
        using Graphics again = Graphics.FromHwnd(handle);
        AssertTransformUsable(again);
        IntPtr againHdc = again.GetHdc();
        try
        {
            Assert.Equal((HWND)handle, PInvokeCore.WindowFromDC((HDC)againHdc));
        }
        finally
        {
            again.ReleaseHdc(againHdc);
        }
    }

    private static void AssertTransformUsable(Graphics graphics)
    {
        graphics.TranslateTransform(3, 4);
        using Drawing2D.Matrix transform = graphics.Transform;
        Assert.Equal(3f, transform.OffsetX);
        Assert.Equal(4f, transform.OffsetY);
        graphics.ResetTransform();
    }

    private static void AssertDisposed(Graphics graphics)
    {
        Assert.Throws<ArgumentException>(() => graphics.Clear(Color.Black));
        Assert.Throws<ArgumentException>(() => graphics.GetHdc());
        Assert.Throws<ArgumentException>(graphics.ReleaseHdc);
    }

    private static void AssertWindowAlive(Control control, IntPtr handle, int handleDestroyedCount)
    {
        Assert.Equal(0, handleDestroyedCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(handle, control.Handle);
        Assert.True(PInvoke.IsWindow((HWND)handle));
    }
}
