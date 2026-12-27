// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Internal;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Graphics.GdiPlus;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace System.Drawing.Tests;

public class SystemBrushesTests
{
    public static IEnumerable<TheoryDataRow<Func<Brush>, Color>> SystemBrushes_TestData()
    {
        yield return Brush(() => SystemBrushes.ActiveBorder, SystemColors.ActiveBorder);
        yield return Brush(() => SystemBrushes.ActiveCaption, SystemColors.ActiveCaption);
        yield return Brush(() => SystemBrushes.ActiveCaptionText, SystemColors.ActiveCaptionText);
        yield return Brush(() => SystemBrushes.AppWorkspace, SystemColors.AppWorkspace);
        yield return Brush(() => SystemBrushes.ButtonFace, SystemColors.ButtonFace);
        yield return Brush(() => SystemBrushes.ButtonHighlight, SystemColors.ButtonHighlight);
        yield return Brush(() => SystemBrushes.ButtonShadow, SystemColors.ButtonShadow);
        yield return Brush(() => SystemBrushes.Control, SystemColors.Control);
        yield return Brush(() => SystemBrushes.ControlDark, SystemColors.ControlDark);
        yield return Brush(() => SystemBrushes.ControlDarkDark, SystemColors.ControlDarkDark);
        yield return Brush(() => SystemBrushes.ControlLight, SystemColors.ControlLight);
        yield return Brush(() => SystemBrushes.ControlLightLight, SystemColors.ControlLightLight);
        yield return Brush(() => SystemBrushes.ControlText, SystemColors.ControlText);
        yield return Brush(() => SystemBrushes.Desktop, SystemColors.Desktop);
        yield return Brush(() => SystemBrushes.GradientActiveCaption, SystemColors.GradientActiveCaption);
        yield return Brush(() => SystemBrushes.GradientInactiveCaption, SystemColors.GradientInactiveCaption);
        yield return Brush(() => SystemBrushes.GrayText, SystemColors.GrayText);
        yield return Brush(() => SystemBrushes.Highlight, SystemColors.Highlight);
        yield return Brush(() => SystemBrushes.HighlightText, SystemColors.HighlightText);
        yield return Brush(() => SystemBrushes.HotTrack, SystemColors.HotTrack);
        yield return Brush(() => SystemBrushes.InactiveBorder, SystemColors.InactiveBorder);
        yield return Brush(() => SystemBrushes.InactiveCaption, SystemColors.InactiveCaption);
        yield return Brush(() => SystemBrushes.InactiveCaptionText, SystemColors.InactiveCaptionText);
        yield return Brush(() => SystemBrushes.Info, SystemColors.Info);
        yield return Brush(() => SystemBrushes.InfoText, SystemColors.InfoText);
        yield return Brush(() => SystemBrushes.Menu, SystemColors.Menu);
        yield return Brush(() => SystemBrushes.MenuBar, SystemColors.MenuBar);
        yield return Brush(() => SystemBrushes.MenuHighlight, SystemColors.MenuHighlight);
        yield return Brush(() => SystemBrushes.MenuText, SystemColors.MenuText);
        yield return Brush(() => SystemBrushes.ScrollBar, SystemColors.ScrollBar);
        yield return Brush(() => SystemBrushes.Window, SystemColors.Window);
        yield return Brush(() => SystemBrushes.WindowFrame, SystemColors.WindowFrame);
        yield return Brush(() => SystemBrushes.WindowText, SystemColors.WindowText);
    }

    public static TheoryDataRow<Func<Brush>, Color> Brush(Func<Brush> getBrush, Color expectedColor) => new(getBrush, expectedColor);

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

    // Each SystemBrushes property returns a cached, immutable solid brush for the matching system color.
    // The shared brush is the same object FromSystemColor returns, rejects color changes and disposal,
    // and still paints the current system color after a rejected disposal.
    [Theory]
    [MemberData(nameof(SystemBrushes_TestData))]
    public void SystemBrushes_Get_ReturnsExpected(Func<Brush> getBrush, Color expectedColor)
    {
        SolidBrush brush = Assert.IsType<SolidBrush>(getBrush());
        Assert.Equal(expectedColor, brush.Color);
        AssertExtensions.Throws<ArgumentException>(null, () => brush.Color = Color.Red);

        Assert.Same(brush, getBrush());
        Assert.Same(brush, SystemBrushes.FromSystemColor(expectedColor));

        AssertExtensions.Throws<ArgumentException>(null, brush.Dispose);
        Assert.Same(brush, getBrush());
        Assert.Equal(expectedColor, brush.Color);
        Assert.Equal(expectedColor.ToArgb(), FillPixel(brush));
    }

    // Every system KnownColor, including the ones that come after the named web colors, maps to its own
    // cached brush whose color is that system color.
    [Theory]
    [MemberData(nameof(SystemKnownColors_TestData))]
    public void FromSystemColor_SystemKnownColor_ReturnsCachedBrushForColor(KnownColor knownColor)
    {
        Color color = Color.FromKnownColor(knownColor);

        SolidBrush brush = Assert.IsType<SolidBrush>(SystemBrushes.FromSystemColor(color));
        Assert.Equal(color, brush.Color);
        Assert.Equal(knownColor, brush.Color.ToKnownColor());
        Assert.True(brush.Color.IsSystemColor);
        Assert.Same(brush, SystemBrushes.FromSystemColor(color));
    }

    // All system colors share one per-thread cache, so each color must land in a distinct slot.
    [Fact]
    public void FromSystemColor_AllSystemColors_ReturnDistinctBrushes()
    {
        List<KnownColor> knownColors = [.. SystemKnownColors_TestData().Select(row => row.Data)];
        HashSet<Brush> brushes = new(ReferenceEqualityComparer.Instance);

        foreach (KnownColor knownColor in knownColors)
        {
            Assert.True(brushes.Add(SystemBrushes.FromSystemColor(Color.FromKnownColor(knownColor))), knownColor.ToString());
        }

        Assert.Equal(33, brushes.Count);
    }

    public static IEnumerable<TheoryDataRow<Color>> NotSystemColor_TestData()
    {
        yield return Color.Blue;
        yield return Color.Empty;
        yield return Color.Transparent;
        yield return Color.FromKnownColor(KnownColor.Red);
        yield return Color.FromName("NotAColor");
        yield return Color.FromArgb(SystemColors.Control.ToArgb());
        yield return Color.FromArgb(SystemColors.WindowText.ToArgb());
    }

    // Only system colors are accepted; named, empty, unknown, and ARGB colors that merely match a system
    // color's current value are rejected.
    [Theory]
    [MemberData(nameof(NotSystemColor_TestData))]
    public void FromSystemColor_NotSystemColor_ThrowsArgumentException(Color color)
    {
        AssertExtensions.Throws<ArgumentException>(null, () => SystemBrushes.FromSystemColor(color));
    }

    // Cloning a shared system brush gives the caller an independent brush that it owns: the clone can be
    // recolored and disposed without affecting the shared brush.
    [Fact]
    public void FromSystemColor_Clone_ReturnsIndependentMutableBrush()
    {
        SolidBrush brush = Assert.IsType<SolidBrush>(SystemBrushes.FromSystemColor(SystemColors.Highlight));

        SolidBrush clone = Assert.IsType<SolidBrush>(brush.Clone());
        Assert.NotSame(brush, clone);
        Assert.Equal(SystemColors.Highlight.ToArgb(), clone.Color.ToArgb());

        clone.Color = Color.Red;
        Assert.Equal(Color.Red, clone.Color);
        Assert.Equal(Color.Red.ToArgb(), FillPixel(clone));
        clone.Dispose();
        AssertExtensions.Throws<ArgumentException>(null, clone.Clone);

        Assert.Same(brush, SystemBrushes.FromSystemColor(SystemColors.Highlight));
        Assert.Equal(SystemColors.Highlight, brush.Color);
        Assert.Equal(SystemColors.Highlight.ToArgb(), FillPixel(brush));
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
            SolidBrush? workerBrushBefore = null;
            SolidBrush? workerBrushAfter = null;
            SolidBrush? workerBrushRepeated = null;
            int workerPixel = 0;
            Exception? workerException = null;
            Thread? worker = null;
            bool workerStarted = false;

            try
            {
                SystemColors.UseAlternativeColorSet = false;
                SolidBrush currentThreadBrushBefore = Assert.IsType<SolidBrush>(SystemBrushes.Control);

                worker = new Thread(() =>
                {
                    try
                    {
                        workerBrushBefore = Assert.IsType<SolidBrush>(SystemBrushes.Control);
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
                            workerBrushAfter = Assert.IsType<SolidBrush>(SystemBrushes.Control);
                            workerBrushRepeated = Assert.IsType<SolidBrush>(SystemBrushes.Control);
                            workerPixel = FillPixel(workerBrushAfter);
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
                SolidBrush currentThreadBrushAfter = Assert.IsType<SolidBrush>(SystemBrushes.Control);
                resumeWorker.Set();
                worker.Join();

                Assert.Null(workerException);
                Assert.NotNull(workerBrushBefore);
                Assert.NotNull(workerBrushAfter);
                Assert.Equal(SystemColors.Control.ToArgb(), FillPixel(currentThreadBrushAfter));
                Assert.Equal(SystemColors.Control.ToArgb(), workerPixel);
                Assert.NotSame(currentThreadBrushBefore, currentThreadBrushAfter);
                Assert.NotSame(workerBrushBefore, workerBrushAfter);
                Assert.Same(currentThreadBrushAfter, SystemBrushes.Control);
                Assert.Same(workerBrushAfter, workerBrushRepeated);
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

    // The shared brushes are cached per thread so that threads never use the same GDI+ brush at once.
    [Fact]
    public void FromSystemColor_DifferentThread_ReturnsDifferentBrush()
    {
        Brush brush = SystemBrushes.FromSystemColor(SystemColors.Window);
        Brush otherThreadBrush = null;
        Brush otherThreadSecondBrush = null;
        Exception workerException = null;

        Thread thread = new(() =>
        {
            try
            {
                otherThreadBrush = SystemBrushes.Window;
                otherThreadSecondBrush = SystemBrushes.FromSystemColor(SystemColors.Window);
            }
            catch (Exception ex)
            {
                workerException = ex;
            }
        });
        thread.Start();
        thread.Join();

        Assert.Null(workerException);
        Assert.NotNull(otherThreadBrush);
        Assert.NotSame(brush, otherThreadBrush);
        Assert.Same(otherThreadBrush, otherThreadSecondBrush);
        Assert.Equal(SystemColors.Window, Assert.IsType<SolidBrush>(otherThreadBrush).Color);
        Assert.Same(brush, SystemBrushes.Window);
    }

    // When Windows reports a color preference change, the shared brush reapplies the current system color
    // to its native GDI+ brush. The native color is made stale first so the refresh is observable without
    // changing any operating system setting; other preference categories leave the brush untouched.
    [Fact]
    public unsafe void FromSystemColor_ColorPreferenceChanged_RefreshesNativeColor()
    {
        SolidBrush brush = Assert.IsType<SolidBrush>(SystemBrushes.FromSystemColor(SystemColors.Highlight));
        uint expected = (uint)SystemColors.Highlight.ToArgb();
        uint stale = expected ^ 0x00FFFFFF;
        dynamic tracker = typeof(SystemColorTracker).TestAccessor.Dynamic;
        uint original = GetNativeColor(brush);

        try
        {
            SetNativeColor(brush, stale);
            Assert.Equal(stale, GetNativeColor(brush));

            tracker.OnUserPreferenceChanged(null, new UserPreferenceChangedEventArgs(UserPreferenceCategory.General));
            Assert.Equal(stale, GetNativeColor(brush));

            tracker.OnUserPreferenceChanged(null, new UserPreferenceChangedEventArgs(UserPreferenceCategory.Color));
            Assert.Equal(expected, GetNativeColor(brush));
            Assert.Equal(SystemColors.Highlight, brush.Color);
            Assert.Equal((int)expected, FillPixel(brush));
        }
        finally
        {
            SetNativeColor(brush, original);
        }

        static void SetNativeColor(SolidBrush brush, uint color) =>
            PInvokeGdiPlus.GdipSetSolidFillColor((GpSolidFill*)brush.NativeBrush, color).ThrowIfFailed();

        static uint GetNativeColor(SolidBrush brush)
        {
            uint color;
            PInvokeGdiPlus.GdipGetSolidFillColor((GpSolidFill*)brush.NativeBrush, &color).ThrowIfFailed();
            return color;
        }
    }

    private static int FillPixel(Brush brush)
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.FillRectangle(brush, 0, 0, 1, 1);
        }

        return bitmap.GetPixel(0, 0).ToArgb();
    }
}
