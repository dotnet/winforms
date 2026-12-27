// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Internal;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.Win32;
using Windows.Win32;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using Status = Windows.Win32.Graphics.GdiPlus.Status;

namespace System.Drawing.Tests;

public class SystemPensTests
{
    public static IEnumerable<TheoryDataRow<Func<Pen>, Color>> SystemPens_TestData()
    {
        yield return Pen(() => SystemPens.ActiveBorder, SystemColors.ActiveBorder);
        yield return Pen(() => SystemPens.ActiveCaption, SystemColors.ActiveCaption);
        yield return Pen(() => SystemPens.ActiveCaptionText, SystemColors.ActiveCaptionText);
        yield return Pen(() => SystemPens.AppWorkspace, SystemColors.AppWorkspace);
        yield return Pen(() => SystemPens.ButtonFace, SystemColors.ButtonFace);
        yield return Pen(() => SystemPens.ButtonHighlight, SystemColors.ButtonHighlight);
        yield return Pen(() => SystemPens.ButtonShadow, SystemColors.ButtonShadow);
        yield return Pen(() => SystemPens.Control, SystemColors.Control);
        yield return Pen(() => SystemPens.ControlDark, SystemColors.ControlDark);
        yield return Pen(() => SystemPens.ControlDarkDark, SystemColors.ControlDarkDark);
        yield return Pen(() => SystemPens.ControlLight, SystemColors.ControlLight);
        yield return Pen(() => SystemPens.ControlLightLight, SystemColors.ControlLightLight);
        yield return Pen(() => SystemPens.ControlText, SystemColors.ControlText);
        yield return Pen(() => SystemPens.Desktop, SystemColors.Desktop);
        yield return Pen(() => SystemPens.GradientActiveCaption, SystemColors.GradientActiveCaption);
        yield return Pen(() => SystemPens.GradientInactiveCaption, SystemColors.GradientInactiveCaption);
        yield return Pen(() => SystemPens.GrayText, SystemColors.GrayText);
        yield return Pen(() => SystemPens.Highlight, SystemColors.Highlight);
        yield return Pen(() => SystemPens.HighlightText, SystemColors.HighlightText);
        yield return Pen(() => SystemPens.HotTrack, SystemColors.HotTrack);
        yield return Pen(() => SystemPens.InactiveBorder, SystemColors.InactiveBorder);
        yield return Pen(() => SystemPens.InactiveCaption, SystemColors.InactiveCaption);
        yield return Pen(() => SystemPens.InactiveCaptionText, SystemColors.InactiveCaptionText);
        yield return Pen(() => SystemPens.Info, SystemColors.Info);
        yield return Pen(() => SystemPens.InfoText, SystemColors.InfoText);
        yield return Pen(() => SystemPens.Menu, SystemColors.Menu);
        yield return Pen(() => SystemPens.MenuBar, SystemColors.MenuBar);
        yield return Pen(() => SystemPens.MenuHighlight, SystemColors.MenuHighlight);
        yield return Pen(() => SystemPens.MenuText, SystemColors.MenuText);
        yield return Pen(() => SystemPens.ScrollBar, SystemColors.ScrollBar);
        yield return Pen(() => SystemPens.Window, SystemColors.Window);
        yield return Pen(() => SystemPens.WindowFrame, SystemColors.WindowFrame);
        yield return Pen(() => SystemPens.WindowText, SystemColors.WindowText);
    }

    public static TheoryDataRow<Func<Pen>, Color> Pen(Func<Pen> getPen, Color expectedColor) => new(getPen, expectedColor);

    public static IEnumerable<TheoryDataRow<KnownColor>> SystemKnownColors_TestData()
    {
        foreach (KnownColor knownColor in Enum.GetValues<KnownColor>())
        {
            if (Color.FromKnownColor(knownColor).IsSystemColor)
            {
                yield return knownColor;
            }
        }
    }

    // Each SystemPens property returns a cached, immutable one-pixel solid pen for the matching system color.
    // The shared pen is the same object FromSystemColor returns, rejects every mutation and disposal, and
    // still has its original width and color and draws the system color after those rejected changes.
    [Theory]
    [MemberData(nameof(SystemPens_TestData))]
    public void SystemPens_Get_ReturnsExpected(Func<Pen> getPen, Color expectedColor)
    {
        Pen pen = getPen();
        Assert.Equal(expectedColor, pen.Color);
        Assert.Equal(PenType.SolidColor, pen.PenType);
        Assert.Equal(1.0f, pen.Width);
        Assert.Same(pen, getPen());
        Assert.Same(pen, SystemPens.FromSystemColor(expectedColor));

        AssertExtensions.Throws<ArgumentException>(null, pen.Dispose);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.SetLineCap(LineCap.ArrowAnchor, LineCap.Custom, DashCap.Round));

        AssertExtensions.Throws<ArgumentException>(null, () => pen.Alignment = PenAlignment.Center);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.Brush = null);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.Color = Color.AliceBlue);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.CompoundArray = null);
        using (AdjustableArrowCap cap = new(1, 1))
        {
            AssertExtensions.Throws<ArgumentException>(null, () => pen.CustomEndCap = cap);
            AssertExtensions.Throws<ArgumentException>(null, () => pen.CustomStartCap = cap);
        }

        AssertExtensions.Throws<ArgumentException>(null, () => pen.DashCap = DashCap.Flat);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.DashStyle = DashStyle.Custom);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.DashOffset = 10);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.DashPattern = [2.0f, 1.0f]);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.EndCap = LineCap.RoundAnchor);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.LineJoin = LineJoin.MiterClipped);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.MiterLimit = 10);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.StartCap = LineCap.RoundAnchor);
        using (Matrix matrix = new())
        {
            AssertExtensions.Throws<ArgumentException>(null, () => pen.Transform = matrix);
        }

        AssertExtensions.Throws<ArgumentException>(null, () => pen.Width = 10);

        Assert.Same(pen, getPen());
        Assert.Equal(expectedColor, pen.Color);
        Assert.Equal(1.0f, pen.Width);
        Assert.Equal(PenType.SolidColor, pen.PenType);
        Assert.Equal(DashStyle.Solid, pen.DashStyle);
        Assert.Equal(LineCap.Flat, pen.StartCap);
        Assert.Equal(LineCap.Flat, pen.EndCap);
        Assert.Equal(expectedColor.ToArgb(), DrawPixel(pen));
    }

    // Every system KnownColor, including the ones that come after the named web colors, maps to its own
    // cached one-pixel pen whose color is that system color.
    [Theory]
    [MemberData(nameof(SystemKnownColors_TestData))]
    public void FromSystemColor_SystemKnownColor_ReturnsCachedPenForColor(KnownColor knownColor)
    {
        Color color = Color.FromKnownColor(knownColor);

        Pen pen = SystemPens.FromSystemColor(color);
        Assert.Equal(color, pen.Color);
        Assert.Equal(knownColor, pen.Color.ToKnownColor());
        Assert.True(pen.Color.IsSystemColor);
        Assert.Equal(1.0f, pen.Width);
        Assert.Equal(PenType.SolidColor, pen.PenType);
        Assert.Same(pen, SystemPens.FromSystemColor(color));
    }

    // All system colors share one per-thread cache, so each color must land in a distinct slot.
    [Fact]
    public void FromSystemColor_AllSystemColors_ReturnDistinctPens()
    {
        HashSet<Pen> pens = new(ReferenceEqualityComparer.Instance);

        foreach (KnownColor knownColor in SystemKnownColors_TestData().Select(row => row.Data))
        {
            Assert.True(pens.Add(SystemPens.FromSystemColor(Color.FromKnownColor(knownColor))), knownColor.ToString());
        }

        Assert.Equal(33, pens.Count);
    }

    public static IEnumerable<TheoryDataRow<Color>> NotSystemColor_TestData()
    {
        yield return Color.Blue;
        yield return Color.Empty;
        yield return Color.Transparent;
        yield return Color.FromKnownColor(KnownColor.YellowGreen);
        yield return Color.FromKnownColor(KnownColor.RebeccaPurple);
        yield return Color.FromName("NotAColor");
        yield return Color.FromArgb(SystemColors.Control.ToArgb());
        yield return Color.FromArgb(SystemColors.WindowText.ToArgb());
    }

    // Only system colors are accepted; named, empty, unknown, and ARGB colors that merely match a system
    // color's current value are rejected with a message naming the color.
    [Theory]
    [MemberData(nameof(NotSystemColor_TestData))]
    public void FromSystemColor_NotSystemColor_ThrowsArgumentException(Color color)
    {
        ArgumentException exception = AssertExtensions.Throws<ArgumentException>(null, () => SystemPens.FromSystemColor(color));
        Assert.Contains(color.ToString(), exception.Message);
    }

    // Cloning a shared system pen gives the caller an independent pen that it owns: the clone can be
    // recolored, widened, and disposed without affecting the shared pen.
    [Fact]
    public void FromSystemColor_Clone_ReturnsIndependentMutablePen()
    {
        Pen pen = SystemPens.FromSystemColor(SystemColors.Highlight);

        object cloneObject = pen.Clone();
        Assert.NotSame(pen, cloneObject);
        using Pen clone = Assert.IsType<Pen>(cloneObject);
        Assert.Equal(SystemColors.Highlight.ToArgb(), clone.Color.ToArgb());
        Assert.Equal(1.0f, clone.Width);

        clone.Color = Color.Red;
        clone.Width = 3.0f;
        Assert.Equal(Color.Red, clone.Color);
        Assert.Equal(3.0f, clone.Width);
        Assert.Equal(Color.Red.ToArgb(), DrawPixel(clone));
        clone.Dispose();
        AssertExtensions.Throws<ArgumentException>(null, clone.Clone);

        Assert.Same(pen, SystemPens.FromSystemColor(SystemColors.Highlight));
        Assert.Equal(SystemColors.Highlight, pen.Color);
        Assert.Equal(1.0f, pen.Width);
        Assert.Equal(SystemColors.Highlight.ToArgb(), DrawPixel(pen));
    }

    public static IEnumerable<TheoryDataRow<Action<Pen>, float[]>> TransformMethods_TestData()
    {
        yield return new(pen => pen.TranslateTransform(1, 2), [1, 0, 0, 1, 1, 2]);
        yield return new(pen => pen.TranslateTransform(1, 2, MatrixOrder.Append), [1, 0, 0, 1, 1, 2]);
        yield return new(pen => pen.ScaleTransform(2, 3), [2, 0, 0, 3, 0, 0]);
        yield return new(pen => pen.ScaleTransform(2, 3, MatrixOrder.Append), [2, 0, 0, 3, 0, 0]);
        yield return new(pen => pen.RotateTransform(90), [0, 1, -1, 0, 0, 0]);
        yield return new(pen => pen.RotateTransform(90, MatrixOrder.Append), [0, 1, -1, 0, 0, 0]);
        yield return new(pen =>
        {
            using Matrix matrix = new(1, 0, 0, 1, 3, 4);
            pen.MultiplyTransform(matrix);
        }, [1, 0, 0, 1, 3, 4]);
        yield return new(pen =>
        {
            using Matrix matrix = new(1, 0, 0, 1, 3, 4);
            pen.MultiplyTransform(matrix, MatrixOrder.Append);
        }, [1, 0, 0, 1, 3, 4]);
    }

    // The Transform setter is read-only on a shared system pen, but the transform methods have never checked
    // the read-only flag, so they change the one shared pen that every caller on this thread gets back. This
    // pins that long-standing behavior so that any change to it is deliberate. Resetting the copy returned by
    // the Transform getter doesn't undo the change; ResetTransform restores the identity transform, after which
    // the shared pen again draws its system color. Cleanup sets the identity transform directly through GDI+
    // so a failure in ResetTransform can't leave the shared pen transformed for later tests on this thread.
    [Theory]
    [MemberData(nameof(TransformMethods_TestData))]
    public unsafe void SystemPens_TransformMethods_ChangeSharedPenUntilReset(Action<Pen> transform, float[] expectedElements)
    {
        Pen pen = SystemPens.Highlight;
        AssertTransform(pen, [1, 0, 0, 1, 0, 0]);

        try
        {
            transform(pen);

            Pen sharedPen = SystemPens.FromSystemColor(SystemColors.Highlight);
            Assert.Same(pen, sharedPen);
            AssertTransform(sharedPen, expectedElements);

            using (Matrix copy = sharedPen.Transform)
            {
                copy.Reset();
            }

            AssertTransform(sharedPen, expectedElements);
            AssertExtensions.Throws<ArgumentException>(null, () => sharedPen.Transform = null);
            AssertTransform(sharedPen, expectedElements);

            pen.ResetTransform();
            AssertTransform(pen, [1, 0, 0, 1, 0, 0]);
            Assert.Equal(SystemColors.Highlight.ToArgb(), DrawPixel(pen));
        }
        finally
        {
            using Matrix identity = new();
            Assert.Equal(Status.Ok, PInvokeGdiPlus.GdipSetPenTransform(pen.NativePen, identity.NativeMatrix));
        }

        static void AssertTransform(Pen pen, float[] expected)
        {
            using Matrix matrix = pen.Transform;
            float[] elements = matrix.Elements;
            Assert.Equal(expected.Length, elements.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i], elements[i], 0.0001f);
            }
        }
    }

    [Fact]
    public void FromSystemColor_AlternativeColorSetChange_RebuildsPerThreadCache()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
#pragma warning disable SYSLIB5002 // SystemColors.UseAlternativeColorSet is experimental.
            bool original = SystemColors.UseAlternativeColorSet;
            using ManualResetEventSlim workerCacheInitialized = new();
            using ManualResetEventSlim resumeWorker = new();
            Pen? workerPenBefore = null;
            Pen? workerPenAfter = null;
            Pen? workerPenRepeated = null;
            int workerPixel = 0;
            Exception? workerException = null;
            Thread? worker = null;
            bool workerStarted = false;

            try
            {
                SystemColors.UseAlternativeColorSet = false;
                Pen currentThreadPenBefore = SystemPens.Control;

                worker = new Thread(() =>
                {
                    try
                    {
                        workerPenBefore = SystemPens.Control;
                    }
                    catch (Exception exception)
                    {
                        workerException = exception;
                    }
                    finally
                    {
                        workerCacheInitialized.Set();
                    }

                    if (workerException is null)
                    {
                        resumeWorker.Wait();

                        try
                        {
                            workerPenAfter = SystemPens.Control;
                            workerPenRepeated = SystemPens.Control;
                            workerPixel = DrawPixel(workerPenAfter);
                        }
                        catch (Exception exception)
                        {
                            workerException = exception;
                        }
                    }
                });
                worker.Start();
                workerStarted = true;
                workerCacheInitialized.Wait();

                SystemColors.UseAlternativeColorSet = true;
                Pen currentThreadPenAfter = SystemPens.Control;
                resumeWorker.Set();
                worker.Join();

                Assert.Null(workerException);
                Assert.NotNull(workerPenBefore);
                Assert.NotNull(workerPenAfter);
                Assert.Equal(SystemColors.Control.ToArgb(), DrawPixel(currentThreadPenAfter));
                Assert.Equal(SystemColors.Control.ToArgb(), workerPixel);
                Assert.NotSame(currentThreadPenBefore, currentThreadPenAfter);
                Assert.NotSame(workerPenBefore, workerPenAfter);
                Assert.Same(currentThreadPenAfter, SystemPens.Control);
                Assert.Same(workerPenAfter, workerPenRepeated);
            }
            finally
            {
                resumeWorker.Set();
                if (workerStarted)
                {
                    worker!.Join();
                }

                SystemColors.UseAlternativeColorSet = original;
            }
#pragma warning restore SYSLIB5002
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    // The shared pens are cached per thread so that threads never use the same GDI+ pen at once.
    [Fact]
    public void FromSystemColor_DifferentThread_ReturnsDifferentPen()
    {
        Pen pen = SystemPens.FromSystemColor(SystemColors.Window);
        Pen otherThreadPen = null;
        Pen otherThreadSecondPen = null;
        Exception workerException = null;

        Thread thread = new(() =>
        {
            try
            {
                otherThreadPen = SystemPens.Window;
                otherThreadSecondPen = SystemPens.FromSystemColor(SystemColors.Window);
            }
            catch (Exception ex)
            {
                workerException = ex;
            }
        });
        thread.Start();
        thread.Join();

        Assert.Null(workerException);
        Assert.NotNull(otherThreadPen);
        Assert.NotSame(pen, otherThreadPen);
        Assert.Same(otherThreadPen, otherThreadSecondPen);
        Assert.Equal(SystemColors.Window, otherThreadPen.Color);
        Assert.Equal(1.0f, otherThreadPen.Width);
        Assert.Same(pen, SystemPens.Window);
    }

    // When Windows reports a color preference change, the shared pen reapplies the current system color to
    // its existing native GDI+ pen rather than allocating a replacement. The native color is made stale first
    // so the refresh is observable without changing any operating system setting; other preference
    // categories leave the pen untouched. Cleanup writes the current system color back to the native pen.
    [Fact]
    public unsafe void FromSystemColor_ColorPreferenceChanged_RefreshesNativeColor()
    {
        Pen pen = SystemPens.FromSystemColor(SystemColors.Highlight);
        nint nativePen = (nint)pen.NativePen;
        uint expected = (uint)SystemColors.Highlight.ToArgb();
        uint stale = expected ^ 0x00FFFFFF;
        dynamic tracker = typeof(SystemColorTracker).TestAccessor.Dynamic;

        try
        {
            SetNativeColor(pen, stale);
            Assert.Equal(stale, GetNativeColor(pen));

            tracker.OnUserPreferenceChanged(null, new UserPreferenceChangedEventArgs(UserPreferenceCategory.General));
            Assert.Equal(stale, GetNativeColor(pen));

            tracker.OnUserPreferenceChanged(null, new UserPreferenceChangedEventArgs(UserPreferenceCategory.Color));
            Assert.Equal(expected, GetNativeColor(pen));
            Assert.Equal(nativePen, (nint)pen.NativePen);
            Assert.Same(pen, SystemPens.FromSystemColor(SystemColors.Highlight));
            Assert.Same(pen, SystemPens.Highlight);
            Assert.Equal(SystemColors.Highlight, pen.Color);
            Assert.Equal(1.0f, pen.Width);
            Assert.Equal((int)expected, DrawPixel(pen));
        }
        finally
        {
            SetNativeColor(pen, (uint)SystemColors.Highlight.ToArgb());
        }

        static void SetNativeColor(Pen pen, uint color) =>
            Assert.Equal(Status.Ok, PInvokeGdiPlus.GdipSetPenColor(pen.NativePen, color));

        static uint GetNativeColor(Pen pen)
        {
            uint color;
            Assert.Equal(Status.Ok, PInvokeGdiPlus.GdipGetPenColor(pen.NativePen, &color));
            return color;
        }
    }

    private static int DrawPixel(Pen pen)
    {
        using Bitmap bitmap = new(5, 5, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.DrawLine(pen, 0, 2, 5, 2);
        }

        return bitmap.GetPixel(2, 2).ToArgb();
    }
}
