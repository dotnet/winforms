// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using Windows.Win32;
using Windows.Win32.Graphics.GdiPlus;

namespace System.Drawing.Tests;

public unsafe class BrushTests
{
    [Fact]
    public void SetNativeBrush_Brush_Success()
    {
        // SetNativeBrush stores the exact handle supplied by a derived brush, including clearing it with zero.
        using SubBrush brush = new();
        brush.PublicSetNativeBrush(10);
        ((nint)brush.NativeBrush).Should().Be(10);
        brush.PublicSetNativeBrush(IntPtr.Zero);
        ((nint)brush.NativeBrush).Should().Be(0);

        brush.PublicSetNativeBrush(10);
        ((nint)brush.NativeBrush).Should().Be(10);
        brush.PublicSetNativeBrush(IntPtr.Zero);
        ((nint)brush.NativeBrush).Should().Be(0);
    }

    [Fact]
    public void Dispose_NoSuchEntryPoint_SilentyCatchesException()
    {
        SubBrush brush = new();
        brush.PublicSetNativeBrush(10);
        brush.Dispose();
    }

    [Fact]
    public void Clone_DerivedBrush_CreatesIndependentNativeBrush()
    {
        // A derived brush clone owns its own native brush, so it keeps painting after the source brush is disposed.
        Color color = Color.FromArgb(255, 10, 120, 230);
        DisposeRecorder recorder = new();
        NativeSolidBrush original = new(color, recorder);
        nint originalHandle = (nint)original.NativeBrush;

        using NativeSolidBrush clone = (NativeSolidBrush)original.Clone();

        clone.Should().NotBeSameAs(original);
        ((nint)clone.NativeBrush).Should().NotBe(0).And.NotBe(originalHandle);
        clone.GetNativeColor().Should().Be(color.ToArgb());

        original.Dispose();
        ((nint)original.NativeBrush).Should().Be(0);
        ((nint)clone.NativeBrush).Should().NotBe(0);
        clone.GetNativeColor().Should().Be(color.ToArgb());

        using Bitmap bitmap = new(4, 4);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.FillRectangle(clone, 0, 0, 4, 4);
        }

        bitmap.GetPixel(2, 2).ToArgb().Should().Be(color.ToArgb());
    }

    [Fact]
    public void Dispose_DerivedBrush_CallsProtectedDisposeAndReleasesNativeBrush()
    {
        // Public Dispose routes through the protected override with disposing set and clears the native handle.
        DisposeRecorder recorder = new();
        NativeSolidBrush brush = new(Color.Red, recorder);
        ((nint)brush.NativeBrush).Should().NotBe(0);

        brush.Dispose();

        recorder.Calls.Should().Equal(new DisposeCall(Disposing: true, HandleAfterBaseDispose: 0));
        ((nint)brush.NativeBrush).Should().Be(0);

        using Bitmap bitmap = new(2, 2);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Action fill = () => graphics.FillRectangle(brush, 0, 0, 2, 2);
        fill.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Dispose_CalledRepeatedly_IsNoOpAfterFirstRelease()
    {
        // Disposing a brush more than once is safe; later calls find no native brush left to release.
        DisposeRecorder recorder = new();
        NativeSolidBrush brush = new(Color.Blue, recorder);

        brush.Dispose();
        brush.Dispose();
        brush.Dispose();

        recorder.Calls.Should().HaveCount(3).And.OnlyContain(call => call.Disposing && call.HandleAfterBaseDispose == 0);
        ((nint)brush.NativeBrush).Should().Be(0);
    }

    [Fact]
    public void SetNativeBrush_ReplacingOrClearingHandle_DoesNotTakeOwnershipOfPreviousHandle()
    {
        // SetNativeBrush only stores the pointer: replacing or clearing it never deletes the earlier native brush,
        // so a derived brush can hand a handle back without the base class releasing it a second time.
        GpSolidFill* detached = null;
        GpSolidFill* replaced = null;
        DisposeRecorder recorder = new();
        NativeSolidBrush brush = new(IntPtr.Zero, recorder);
        try
        {
            detached = CreateNativeSolidFill(Color.Green);
            replaced = CreateNativeSolidFill(Color.Yellow);

            brush.PublicSetNativeBrush((nint)replaced);
            ((nint)brush.NativeBrush).Should().Be((nint)replaced);

            brush.PublicSetNativeBrush((nint)detached);
            ((nint)brush.NativeBrush).Should().Be((nint)detached);

            brush.PublicSetNativeBrush(IntPtr.Zero);
            ((nint)brush.NativeBrush).Should().Be(0);

            brush.Dispose();

            recorder.Calls.Should().Equal(new DisposeCall(Disposing: true, HandleAfterBaseDispose: 0));
            GetNativeColor((GpBrush*)detached).Should().Be(Color.Green.ToArgb());
            GetNativeColor((GpBrush*)replaced).Should().Be(Color.Yellow.ToArgb());
        }
        finally
        {
            // The test is the only owner of both native brushes, even when an assertion fails while one is attached.
            // If the handle can't be cleared, skip both disposal and finalization so the brush can't free test-owned handles.
            brush.PublicSetNativeBrush(IntPtr.Zero);
            if (brush.NativeBrush is null)
            {
                brush.Dispose();
            }
            else
            {
                GC.SuppressFinalize(brush);
            }

            Status detachedStatus = detached is null ? Status.Ok : PInvokeGdiPlus.GdipDeleteBrush((GpBrush*)detached);
            Status replacedStatus = replaced is null ? Status.Ok : PInvokeGdiPlus.GdipDeleteBrush((GpBrush*)replaced);
            detachedStatus.Should().Be(Status.Ok);
            replacedStatus.Should().Be(Status.Ok);
        }
    }

    [Fact]
    public void Finalizer_UndisposedDerivedBrush_CallsProtectedDisposeWithoutDisposing()
    {
        // An abandoned derived brush is finalized safely: the finalizer calls Dispose(false) and releases the handle.
        DisposeRecorder recorder = new();

        CreateAbandonedBrush(recorder);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        recorder.Calls.Should().Equal(new DisposeCall(Disposing: false, HandleAfterBaseDispose: 0));
    }

    [Fact]
    public void Dispose_DerivedBrush_SuppressesFinalization()
    {
        // Public Dispose suppresses finalization, so the finalizer never runs a second Dispose(false) pass.
        DisposeRecorder recorder = new();

        CreateAndDisposeBrush(recorder);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        recorder.Calls.Should().Equal(new DisposeCall(Disposing: true, HandleAfterBaseDispose: 0));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CreateAbandonedBrush(DisposeRecorder recorder) => _ = new NativeSolidBrush(Color.Red, recorder);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CreateAndDisposeBrush(DisposeRecorder recorder) => new NativeSolidBrush(Color.Red, recorder).Dispose();

    private static GpSolidFill* CreateNativeSolidFill(Color color)
    {
        GpSolidFill* nativeBrush;
        PInvokeGdiPlus.GdipCreateSolidFill((uint)color.ToArgb(), &nativeBrush).Should().Be(Status.Ok);
        return nativeBrush;
    }

    private static int GetNativeColor(GpBrush* nativeBrush)
    {
        uint argb;
        PInvokeGdiPlus.GdipGetSolidFillColor((GpSolidFill*)nativeBrush, &argb).Should().Be(Status.Ok);
        return (int)argb;
    }

    private sealed class DisposeRecorder
    {
        private readonly List<DisposeCall> _calls = [];

        public IReadOnlyList<DisposeCall> Calls
        {
            get
            {
                lock (_calls)
                {
                    return [.. _calls];
                }
            }
        }

        public void Add(DisposeCall call)
        {
            lock (_calls)
            {
                _calls.Add(call);
            }
        }
    }

    private readonly record struct DisposeCall(bool Disposing, nint HandleAfterBaseDispose);

    private sealed class NativeSolidBrush : Brush
    {
        private readonly DisposeRecorder _recorder;

        public NativeSolidBrush(Color color, DisposeRecorder recorder)
            : this((nint)CreateNativeSolidFill(color), recorder)
        {
        }

        public NativeSolidBrush(nint nativeBrush, DisposeRecorder recorder)
        {
            _recorder = recorder;
            SetNativeBrush(nativeBrush);
        }

        public override object Clone()
        {
            GpBrush* clonedBrush;
            PInvokeGdiPlus.GdipCloneBrush(NativeBrush, &clonedBrush).Should().Be(Status.Ok);
            return new NativeSolidBrush((nint)clonedBrush, new DisposeRecorder());
        }

        public int GetNativeColor() => BrushTests.GetNativeColor(NativeBrush);

        public void PublicSetNativeBrush(nint nativeBrush) => SetNativeBrush(nativeBrush);

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            // A constructor that failed before assigning the recorder can still be finalized.
            _recorder?.Add(new DisposeCall(disposing, (nint)NativeBrush));
        }
    }

    private class SubBrush : Brush
    {
        public override object Clone() => this;
        public void PublicSetNativeBrush(nint brush) => SetNativeBrush(brush);

        protected override void Dispose(bool disposing)
        {
            // The pointers we're creating here are invalid and dangerous to dereference.
        }
    }
}
