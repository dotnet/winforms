// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using Windows.Win32.System.Threading;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests how control styles select the custom painting pipeline and how derived paint overrides interact with it.
/// </summary>
[Collection(nameof(ControlCustomPaintingTests))]
[CollectionDefinition(nameof(ControlCustomPaintingTests), DisableParallelization = true)]
public class ControlCustomPaintingTests
{
    private const int ClientExtent = 20;
    private const string Background = "Background";
    private const string Foreground = "Foreground";

    private static readonly Color s_unpaintedColor = Color.Lime;
    private static readonly Color s_backColor = Color.Blue;
    private static readonly Color s_foregroundColor = Color.Red;
    private static readonly Rectangle s_clientRectangle = new(0, 0, ClientExtent, ClientExtent);
    private static readonly Rectangle s_foregroundBounds = new(5, 5, 10, 10);

    [DllImport("gdi32.dll")]
    private static extern int GdiFlush();

    public enum CornerExpectation
    {
        Unpainted,
        BackColor,
        Unspecified
    }

    // Scenario: GetStyle with a combined mask reports true only when every flag in the mask is set, and
    // SetStyle with a combined mask sets or clears all of its flags without creating a handle or raising StyleChanged.
    [WinFormsFact]
    public void Control_SetStyle_CombinedFlags_GetStyleRequiresEveryFlag()
    {
        const ControlStyles PaintingPolicy = ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer;

        using PaintRecordingControl control = new();
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;

        control.SetStyle(PaintingPolicy, false);
        Assert.False(control.GetStyle(ControlStyles.UserPaint));
        Assert.False(control.GetStyle(ControlStyles.AllPaintingInWmPaint));
        Assert.False(control.GetStyle(ControlStyles.OptimizedDoubleBuffer));
        Assert.False(control.GetStyle(PaintingPolicy));

        control.SetStyle(PaintingPolicy, true);
        Assert.True(control.GetStyle(ControlStyles.UserPaint));
        Assert.True(control.GetStyle(ControlStyles.AllPaintingInWmPaint));
        Assert.True(control.GetStyle(ControlStyles.OptimizedDoubleBuffer));
        Assert.True(control.GetStyle(PaintingPolicy));
        Assert.True(control.DoubleBuffered);

        // Clearing one flag makes the combined query false while the remaining flags stay set.
        control.SetStyle(ControlStyles.AllPaintingInWmPaint, false);
        Assert.False(control.GetStyle(PaintingPolicy));
        Assert.True(control.GetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer));
        Assert.True(control.DoubleBuffered);

        control.SetStyle(PaintingPolicy, false);
        Assert.False(control.GetStyle(ControlStyles.UserPaint));
        Assert.False(control.GetStyle(ControlStyles.OptimizedDoubleBuffer));
        Assert.False(control.DoubleBuffered);
        Assert.Equal(0, styleChangedCallCount);
        Assert.False(control.IsHandleCreated);
    }

    // Scenario: enabling DoubleBuffered also turns on AllPaintingInWmPaint, disabling it leaves that policy in place,
    // and the legacy DoubleBuffer style alone does not make DoubleBuffered report true.
    [WinFormsFact]
    public void Control_DoubleBuffered_Set_UpdatesAllPaintingInWmPaintPolicy()
    {
        using PaintRecordingControl control = new();
        control.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, false);

        control.SetStyle(ControlStyles.DoubleBuffer, true);
        Assert.False(control.DoubleBuffered);
        Assert.False(control.GetStyle(ControlStyles.AllPaintingInWmPaint));

        control.DoubleBuffered = true;
        Assert.True(control.DoubleBuffered);
        Assert.True(control.GetStyle(ControlStyles.OptimizedDoubleBuffer));
        Assert.True(control.GetStyle(ControlStyles.AllPaintingInWmPaint));

        control.DoubleBuffered = false;
        Assert.False(control.DoubleBuffered);
        Assert.False(control.GetStyle(ControlStyles.OptimizedDoubleBuffer));
        Assert.True(control.GetStyle(ControlStyles.AllPaintingInWmPaint));
        Assert.True(control.GetStyle(ControlStyles.DoubleBuffer));

        // Setting the current value is a no-op, so it does not restore a policy cleared separately.
        control.DoubleBuffered = true;
        control.SetStyle(ControlStyles.AllPaintingInWmPaint, false);
        control.DoubleBuffered = true;
        Assert.True(control.GetStyle(ControlStyles.OptimizedDoubleBuffer));
        Assert.False(control.GetStyle(ControlStyles.AllPaintingInWmPaint));
        Assert.False(control.IsHandleCreated);
    }

    // Scenario: styles changed on a live handle immediately select how WM_PAINT with a caller-supplied DC is
    // dispatched. Only double buffering paints the background, Opaque suppresses it, UserPaint off bypasses
    // both overrides, and the Graphics passed to OnPaint is disposed once the message returns.
    [WinFormsTheory]
    [InlineData(true, true, false, false, false, false, true, CornerExpectation.Unpainted)]
    [InlineData(true, true, true, false, false, true, true, CornerExpectation.BackColor)]
    [InlineData(true, false, true, false, false, true, true, CornerExpectation.BackColor)]
    [InlineData(true, true, false, true, false, true, true, CornerExpectation.BackColor)]
    [InlineData(true, false, false, true, false, false, true, CornerExpectation.Unpainted)]
    [InlineData(true, true, true, false, true, false, true, CornerExpectation.Unspecified)]
    [InlineData(false, true, false, false, false, false, false, CornerExpectation.Unpainted)]
    [InlineData(false, true, true, false, false, false, false, CornerExpectation.Unpainted)]
    public void Control_WndProc_PaintWithDeviceContext_StylesSelectPaintLayers(
        bool userPaint,
        bool allPaintingInWmPaint,
        bool optimizedDoubleBuffer,
        bool doubleBuffer,
        bool opaque,
        bool expectBackground,
        bool expectForeground,
        CornerExpectation expectedCorner)
    {
        using PaintRecordingControl control = CreateControlWithHandle();
        IntPtr handle = control.Handle;
        control.SetStyle(ControlStyles.UserPaint, userPaint);
        control.SetStyle(ControlStyles.AllPaintingInWmPaint, allPaintingInWmPaint);
        control.SetStyle(ControlStyles.OptimizedDoubleBuffer, optimizedDoubleBuffer);
        control.SetStyle(ControlStyles.DoubleBuffer, doubleBuffer);
        control.SetStyle(ControlStyles.Opaque, opaque);
        int defWndProcPaintCount = control.DefWndProcPaintCount;

        using Bitmap bitmap = CreateUnpaintedBitmap(ClientExtent);
        DispatchToBitmap(control, (int)PInvokeCore.WM_PAINT, bitmap);

        // Without UserPaint the message goes to the native window procedure instead of the paint overrides.
        Assert.Equal(defWndProcPaintCount + (userPaint ? 0 : 1), control.DefWndProcPaintCount);

        List<string> expectedCalls = [];
        if (expectBackground)
        {
            expectedCalls.Add(Background);
        }

        if (expectForeground)
        {
            expectedCalls.Add(Foreground);
        }

        Assert.Equal(expectedCalls, control.Calls);
        Assert.Equal(handle, control.Handle);

        if (expectBackground)
        {
            Assert.Equal(s_clientRectangle, control.BackgroundClipRectangle);
        }

        if (expectForeground)
        {
            Assert.Equal(s_clientRectangle, control.PaintClipRectangle);
            Assert.NotNull(control.PaintGraphics);
            Graphics paintGraphics = control.PaintGraphics;
            Assert.Throws<ArgumentException>(() => paintGraphics.IsClipEmpty);
        }

        AssertRgb(expectForeground ? s_foregroundColor : s_unpaintedColor, bitmap.GetPixel(10, 10));
        if (expectedCorner != CornerExpectation.Unspecified)
        {
            AssertRgb(expectedCorner == CornerExpectation.BackColor ? s_backColor : s_unpaintedColor, bitmap.GetPixel(1, 1));
        }
    }

    // Scenario: WM_ERASEBKGND with a caller-supplied DC raises OnPaintBackground only when AllPaintingInWmPaint and
    // Opaque are off, reports the message as handled, and an override that skips the base call leaves the surface
    // untouched while one that calls it fills the client area with BackColor. Graphics obtained by the override is
    // disposed once the message returns.
    [WinFormsTheory]
    [InlineData(false, false, true, true, CornerExpectation.BackColor)]
    [InlineData(false, false, false, true, CornerExpectation.Unpainted)]
    [InlineData(false, true, true, false, CornerExpectation.Unpainted)]
    [InlineData(true, false, true, false, CornerExpectation.Unpainted)]
    public void Control_WndProc_EraseBackgroundWithDeviceContext_HonorsBackgroundPolicy(
        bool allPaintingInWmPaint,
        bool opaque,
        bool callBase,
        bool expectBackground,
        CornerExpectation expectedCorner)
    {
        using PaintRecordingControl control = CreateControlWithHandle();
        control.SetStyle(ControlStyles.UserPaint, true);
        control.SetStyle(ControlStyles.AllPaintingInWmPaint, allPaintingInWmPaint);
        control.SetStyle(ControlStyles.Opaque, opaque);
        control.CallBaseOnPaintBackground = callBase;
        control.CaptureBackgroundGraphics = true;

        using Bitmap bitmap = CreateUnpaintedBitmap(ClientExtent);
        IntPtr result = DispatchToBitmap(control, (int)PInvokeCore.WM_ERASEBKGND, bitmap);

        string[] expectedCalls = expectBackground ? [Background] : [];
        Assert.Equal((IntPtr)1, result);
        Assert.Equal(expectedCalls, control.Calls);
        if (expectBackground)
        {
            Assert.Equal(s_clientRectangle, control.BackgroundClipRectangle);
            Assert.NotNull(control.BackgroundGraphics);
            Graphics backgroundGraphics = control.BackgroundGraphics;
            Assert.Throws<ArgumentException>(() => backgroundGraphics.IsClipEmpty);
        }

        Color expectedColor = expectedCorner == CornerExpectation.BackColor ? s_backColor : s_unpaintedColor;
        AssertRgb(expectedColor, bitmap.GetPixel(1, 1));
        AssertRgb(expectedColor, bitmap.GetPixel(10, 10));
        AssertRgb(expectedColor, bitmap.GetPixel(ClientExtent - 1, ClientExtent - 1));
    }

    // Scenario: when double buffering paints both layers, transform and clip changes made by OnPaintBackground are
    // reset before OnPaint, so the foreground sees a clean Graphics and can paint the whole client area.
    [WinFormsFact]
    public unsafe void Control_WndProc_PaintDoubleBuffered_ResetsBackgroundGraphicsStateBeforeOnPaint()
    {
        using PaintRecordingControl control = CreateControlWithHandle();
        control.DoubleBuffered = true;
        control.AlterBackgroundGraphicsState = true;
        control.ForegroundBounds = s_clientRectangle;

        // Select a 32-bit DIB into the owned DC so buffer allocation can query its bitmap format.
        using CreateDcScope target = new(HDC.Null);
        Assert.False(target.IsNull);
        BITMAPINFO bitmapInfo = new()
        {
            bmiHeader = new()
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = ClientExtent,
                biHeight = -ClientExtent,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = (uint)BI_COMPRESSION.BI_RGB
            }
        };

        void* bits;
        HBITMAP bitmap = PInvokeCore.CreateDIBSection(
            target, &bitmapInfo, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        Assert.False(bitmap.IsNull);
        try
        {
            using SelectObjectScope selection = new(target, bitmap);
            const uint RgbMask = 0x00FF_FFFF;
            Span<uint> pixels = new(bits, ClientExtent * ClientExtent);
            pixels.Fill((uint)(s_unpaintedColor.ToArgb() & RgbMask));

            Message message = Message.Create(control.Handle, (int)PInvokeCore.WM_PAINT, target, IntPtr.Zero);
            control.WndProc(ref message);

            string[] expectedCalls = [Background, Foreground];
            Assert.Equal(expectedCalls, control.Calls);
            Assert.True(control.BackgroundUsesBuffer, "WM_PAINT fell back to the supplied DC instead of using a buffer.");
            Assert.NotEqual(control.InitialBackgroundState.Transform, control.ChangedBackgroundState.Transform);
            Assert.NotEqual(control.InitialBackgroundState.Clip, control.ChangedBackgroundState.Clip);
            Assert.Equal(control.InitialBackgroundState, control.ForegroundState);

            Assert.NotEqual(0, GdiFlush());
            uint expectedRgb = (uint)(s_foregroundColor.ToArgb() & RgbMask);
            Assert.Equal(expectedRgb, pixels[0] & RgbMask);
            Assert.Equal(expectedRgb, pixels[10 * ClientExtent + 10] & RgbMask);
            Assert.Equal(expectedRgb, pixels[^1] & RgbMask);
        }
        finally
        {
            PInvokeCore.DeleteObject(bitmap);
        }
    }

    // Scenario: with an empty client area, a double-buffered control skips both paint layers, while a control that
    // paints directly still raises OnPaint with an empty clip rectangle.
    [WinFormsTheory]
    [BoolData]
    public void Control_WndProc_PaintWithEmptyClientArea_SkipsLayersOnlyWhenDoubleBuffered(bool doubleBuffered)
    {
        using PaintRecordingControl control = new() { Size = Size.Empty };
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        Assert.Equal(Rectangle.Empty, control.ClientRectangle);
        control.DoubleBuffered = doubleBuffered;

        using Bitmap bitmap = CreateUnpaintedBitmap(1);
        DispatchToBitmap(control, (int)PInvokeCore.WM_PAINT, bitmap);

        if (doubleBuffered)
        {
            Assert.Empty(control.Calls);
        }
        else
        {
            string[] expectedCalls = [Foreground];
            Assert.Equal(expectedCalls, control.Calls);
            Assert.Equal(Rectangle.Empty, control.PaintClipRectangle);
        }
    }

    // Scenario: for a normal WM_PAINT without a supplied DC, AllPaintingInWmPaint alone decides whether an unbuffered
    // control paints its background from WM_PAINT before the foreground. The update region is validated first so
    // BeginPaint does not send a separate WM_ERASEBKGND.
    [WinFormsTheory]
    [BoolData]
    public unsafe void Control_WndProc_PaintWithoutDeviceContext_AllPaintingInWmPaintSelectsBackgroundLayer(bool allPaintingInWmPaint)
    {
        using PaintRecordingControl control = CreateControlWithHandle();
        control.SetStyle(ControlStyles.UserPaint, true);
        control.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.DoubleBuffer | ControlStyles.Opaque, false);
        control.SetStyle(ControlStyles.AllPaintingInWmPaint, allPaintingInWmPaint);
        Assert.True(PInvoke.ValidateRect(control, lpRect: (RECT*)null));
        Assert.False(PInvoke.GetUpdateRect((HWND)control.Handle, (RECT*)null, false));

        Message m = new()
        {
            HWnd = control.Handle,
            Msg = (int)PInvokeCore.WM_PAINT,
            Result = 250
        };
        control.WndProc(ref m);

        string[] expectedCalls = allPaintingInWmPaint ? [Background, Foreground] : [Foreground];
        Assert.Equal(expectedCalls, control.Calls);
        Assert.Equal(0, control.DefWndProcPaintCount);
        Assert.NotNull(control.PaintGraphics);
        Graphics paintGraphics = control.PaintGraphics;
        Assert.Throws<ArgumentException>(() => paintGraphics.IsClipEmpty);
    }

    // Scenario: an exception thrown by a derived OnPaint propagates once and invalidates the control; later paints
    // never call the overrides again and instead draw the framework's error placeholder. The throwing paint is
    // deliberately unbuffered so the failure cannot leave the process-wide buffered graphics context in use.
    [WinFormsFact]
    public void Control_WndProc_PaintAfterOnPaintThrows_StopsCallingOverrides()
    {
        using PaintRecordingControl control = CreateControlWithHandle();
        control.ThrowOnPaint = true;
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;

        using Bitmap failedBitmap = CreateUnpaintedBitmap(ClientExtent);
        string[] expectedCalls = [Foreground];
        Assert.Throws<InvalidOperationException>(() => DispatchToBitmap(control, (int)PInvokeCore.WM_PAINT, failedBitmap));
        Assert.Equal(expectedCalls, control.Calls);
        Assert.Equal(1, invalidatedCallCount);

        control.ThrowOnPaint = false;
        control.DoubleBuffered = true;
        using Bitmap bitmap = CreateUnpaintedBitmap(ClientExtent);
        DispatchToBitmap(control, (int)PInvokeCore.WM_PAINT, bitmap);

        Assert.Equal(expectedCalls, control.Calls);
        Assert.Equal(1, invalidatedCallCount);

        // The placeholder fills its interior with white, which neither override nor BackColor would produce.
        AssertRgb(Color.White, bitmap.GetPixel(10, 3));
    }

    // Scenario: repeatedly painting a control whose overrides use the supplied Graphics and call the base
    // implementations does not show sustained growth in this process's GDI object count, with or without double
    // buffering. This is a growth check over many paints; per-paint Graphics disposal is asserted separately.
    [WinFormsTheory]
    [BoolData]
    public void Control_WndProc_RepeatedPaint_DoesNotLeakGdiObjects(bool doubleBuffered)
    {
        const int WarmUpIterations = 2;
        const int MeasuredIterations = 32;
        const uint ResourceTolerance = 4;

        using PaintRecordingControl control = CreateControlWithHandle();
        control.DoubleBuffered = doubleBuffered;
        if (!doubleBuffered)
        {
            // Let WM_ERASEBKGND paint the background so both overrides run in each iteration.
            control.SetStyle(ControlStyles.AllPaintingInWmPaint, false);
        }

        using Process process = Process.GetCurrentProcess();
        HANDLE processHandle = (HANDLE)process.Handle;
        using Bitmap bitmap = CreateUnpaintedBitmap(ClientExtent);
        using Graphics graphics = Graphics.FromImage(bitmap);
        IntPtr hdc = graphics.GetHdc();
        uint baseline;
        uint after;
        try
        {
            PaintRepeatedly(WarmUpIterations);
            Assert.NotEqual(0, GdiFlush());

            // Other tests may leave finalizable GDI objects in this process.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            GC.WaitForPendingFinalizers();

            baseline = PInvokeCore.GetGuiResources(processHandle, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS);
            Assert.NotEqual(0u, baseline);

            PaintRepeatedly(MeasuredIterations);
            Assert.NotEqual(0, GdiFlush());
            after = PInvokeCore.GetGuiResources(processHandle, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS);
        }
        finally
        {
            graphics.ReleaseHdc(hdc);
        }

        Assert.Equal(2 * (WarmUpIterations + MeasuredIterations), control.Calls.Count);
        Assert.Equal(WarmUpIterations + MeasuredIterations, control.Calls.Count(call => call == Background));
        Assert.NotEqual(0u, after);
        Assert.True(after <= baseline + ResourceTolerance, $"Baseline: {baseline}; after painting: {after}");

        void PaintRepeatedly(int iterations)
        {
            for (int i = 0; i < iterations; i++)
            {
                Message erase = new() { HWnd = control.Handle, Msg = (int)PInvokeCore.WM_ERASEBKGND, WParam = hdc };
                control.WndProc(ref erase);
                Message paint = new() { HWnd = control.Handle, Msg = (int)PInvokeCore.WM_PAINT, WParam = hdc };
                control.WndProc(ref paint);
            }
        }
    }

    // Scenario: UpdateStyles reapplies CreateParams to the existing window, so a derived control can switch the
    // native composited painting style on and off without recreating its handle.
    [WinFormsFact]
    public void Control_UpdateStyles_InvokeWithHandle_AppliesCreateParamsExtendedStyle()
    {
        using PaintRecordingControl control = CreateControlWithHandle();
        IntPtr handle = control.Handle;
        Assert.False(GetExtendedStyle(control).HasFlag(WINDOW_EX_STYLE.WS_EX_COMPOSITED));
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;

        control.Composited = true;
        Assert.False(GetExtendedStyle(control).HasFlag(WINDOW_EX_STYLE.WS_EX_COMPOSITED));
        control.UpdateStyles();
        Assert.True(GetExtendedStyle(control).HasFlag(WINDOW_EX_STYLE.WS_EX_COMPOSITED));
        Assert.Equal(handle, control.Handle);
        Assert.Equal(1, styleChangedCallCount);
        Assert.Equal(1, invalidatedCallCount);

        control.Composited = false;
        control.UpdateStyles();
        Assert.False(GetExtendedStyle(control).HasFlag(WINDOW_EX_STYLE.WS_EX_COMPOSITED));
        Assert.Equal(handle, control.Handle);
        Assert.Equal(2, styleChangedCallCount);
        Assert.Equal(2, invalidatedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    private static PaintRecordingControl CreateControlWithHandle()
    {
        PaintRecordingControl control = new()
        {
            Size = new Size(ClientExtent, ClientExtent),
            BackColor = s_backColor
        };

        Assert.NotEqual(IntPtr.Zero, control.Handle);
        Assert.Equal(s_clientRectangle, control.ClientRectangle);
        return control;
    }

    private static Bitmap CreateUnpaintedBitmap(int extent)
    {
        Bitmap bitmap = new(extent, extent);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(s_unpaintedColor);
        return bitmap;
    }

    private static IntPtr DispatchToBitmap(PaintRecordingControl control, int msg, Bitmap bitmap)
    {
        using Graphics graphics = Graphics.FromImage(bitmap);
        IntPtr hdc = graphics.GetHdc();
        try
        {
            Message m = new()
            {
                HWnd = control.Handle,
                Msg = msg,
                WParam = hdc,
                Result = 250
            };

            control.WndProc(ref m);
            return m.Result;
        }
        finally
        {
            graphics.ReleaseHdc(hdc);
        }
    }

    private static WINDOW_EX_STYLE GetExtendedStyle(Control control)
        => unchecked((WINDOW_EX_STYLE)(long)PInvokeCore.GetWindowLong(control, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE));

    private static void AssertRgb(Color expected, Color actual)
        => Assert.Equal((expected.R, expected.G, expected.B), (actual.R, actual.G, actual.B));

    private sealed class PaintRecordingControl : Control
    {
        public List<string> Calls { get; } = [];

        public bool CallBaseOnPaintBackground { get; set; } = true;

        public bool CaptureBackgroundGraphics { get; set; }

        public Graphics? BackgroundGraphics { get; private set; }

        public bool AlterBackgroundGraphicsState { get; set; }

        public bool ThrowOnPaint { get; set; }

        public bool Composited { get; set; }

        public Rectangle ForegroundBounds { get; set; } = s_foregroundBounds;

        public Rectangle BackgroundClipRectangle { get; private set; }

        public Rectangle PaintClipRectangle { get; private set; }

        public Graphics? PaintGraphics { get; private set; }

        public bool BackgroundUsesBuffer { get; private set; }

        public (Matrix3x2 Transform, RectangleF Clip) InitialBackgroundState { get; private set; }

        public (Matrix3x2 Transform, RectangleF Clip) ChangedBackgroundState { get; private set; }

        public (Matrix3x2 Transform, RectangleF Clip) ForegroundState { get; private set; }

        public int DefWndProcPaintCount { get; private set; }

        protected override void DefWndProc(ref Message m)
        {
            if (m.Msg == (int)PInvokeCore.WM_PAINT)
            {
                DefWndProcPaintCount++;
            }

            base.DefWndProc(ref m);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                if (Composited)
                {
                    cp.ExStyle |= (int)WINDOW_EX_STYLE.WS_EX_COMPOSITED;
                }

                return cp;
            }
        }

        public new bool DoubleBuffered
        {
            get => base.DoubleBuffered;
            set => base.DoubleBuffered = value;
        }

        public new void SetStyle(ControlStyles flag, bool value) => base.SetStyle(flag, value);

        public new bool GetStyle(ControlStyles flag) => base.GetStyle(flag);

        public new void UpdateStyles() => base.UpdateStyles();

        public new void WndProc(ref Message m) => base.WndProc(ref m);

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            Calls.Add(Background);
            BackgroundClipRectangle = pevent.ClipRectangle;
            if (CallBaseOnPaintBackground)
            {
                base.OnPaintBackground(pevent);
            }

            if (CaptureBackgroundGraphics)
            {
                BackgroundGraphics = pevent.Graphics;
            }

            if (AlterBackgroundGraphicsState && ((IGraphicsHdcProvider)pevent).GetHdc().IsNull)
            {
                BackgroundUsesBuffer = true;
                Graphics graphics = pevent.Graphics;
                InitialBackgroundState = (graphics.TransformElements, graphics.ClipBounds);
                graphics.TranslateTransform(7, 7);
                graphics.SetClip(new Rectangle(0, 0, 1, 1));
                ChangedBackgroundState = (graphics.TransformElements, graphics.ClipBounds);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Calls.Add(Foreground);
            if (ThrowOnPaint)
            {
                throw new InvalidOperationException();
            }

            PaintClipRectangle = e.ClipRectangle;
            Graphics graphics = e.Graphics;
            PaintGraphics = graphics;
            if (AlterBackgroundGraphicsState)
            {
                ForegroundState = (graphics.TransformElements, graphics.ClipBounds);
            }

            using SolidBrush brush = new(s_foregroundColor);
            graphics.FillRectangle(brush, ForegroundBounds);
            base.OnPaint(e);
        }
    }
}
