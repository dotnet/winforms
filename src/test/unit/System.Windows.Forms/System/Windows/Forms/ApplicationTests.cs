// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms.VisualStyles;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.Win32;

namespace System.Windows.Forms.Tests;

public partial class ApplicationTests
{
    [WinFormsFact]
    public void Application_CurrentCulture_Get_ReturnsExpected()
    {
        Assert.Same(Thread.CurrentThread.CurrentCulture, Application.CurrentCulture);
    }

    public static IEnumerable<object[]> CurrentCulture_Set_TestData()
    {
        yield return new object[] { CultureInfo.InvariantCulture, 0x7Fu };
        yield return new object[] { new CultureInfo("en"), 0x9u };
        yield return new object[] { new CultureInfo("fr-FR"), 0x40Cu };
        yield return new object[] { new CultureInfo("en-DK"), 0xC00u };
        yield return new object[] { new CultureInfo("haw"), 0x00000075u };
        yield return new object[] { new CultureInfo("en-US"), 0x00000409u };
        yield return new object[] { new CultureInfo("de-DE_phoneb"), 0x00010407u };
        yield return new object[] { new CustomLCIDCultureInfo(10), 0x409u };
        yield return new object[] { new CustomLCIDCultureInfo(0), 0x409u };
        yield return new object[] { new CustomLCIDCultureInfo(-1), 0x409u };
    }

    [WinFormsFact(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    public void Application_CurrentCulture_Set_GetReturnsExpected()
    {
        RemoteExecutor.Invoke(() =>
        {
            foreach (object[] testData in CurrentCulture_Set_TestData())
            {
                CultureInfo value = (CultureInfo)testData[0];
                uint expectedLcid = (uint)testData[1];

                CultureInfo oldValue = Application.CurrentCulture;
                try
                {
                    Application.CurrentCulture = value;
                    Assert.Same(value, Application.CurrentCulture);
                    Assert.Same(value, Thread.CurrentThread.CurrentCulture);
                    Assert.Same(value, CultureInfo.CurrentCulture);
                    Assert.Equal(expectedLcid, PInvokeCore.GetThreadLocale());

                    // Set same.
                    Application.CurrentCulture = value;
                    Assert.Same(value, Application.CurrentCulture);
                    Assert.Same(value, Thread.CurrentThread.CurrentCulture);
                    Assert.Same(value, CultureInfo.CurrentCulture);
                    Assert.Equal(expectedLcid, PInvokeCore.GetThreadLocale());
                }
                finally
                {
                    Application.CurrentCulture = oldValue;
                }
            }
        }).Dispose();
    }

    [WinFormsFact]
    public void Application_CurrentCulture_SetNull_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("value", () => Application.CurrentCulture = null);
    }

    [WinFormsFact(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    public void Application_EnableVisualStyles_InvokeBeforeGettingRenderWithVisualStyles_Success()
    {
        RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();
            Assert.True(Application.UseVisualStyles);
            Assert.True(Application.RenderWithVisualStyles);
        }).Dispose();
    }

    [WinFormsFact(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    public void Application_EnableVisualStyles_InvokeAfterGettingRenderWithVisualStyles_Success()
    {
        // This is not a recommended scenario per
        // https://docs.microsoft.com/dotnet/api/system.windows.forms.application.enablevisualstyles
        // EnableVisualStyles should be executed before any control-related code is.
        RemoteExecutor.Invoke(() =>
        {
            Assert.False(Application.UseVisualStyles);
            Assert.False(Application.RenderWithVisualStyles);

            Application.EnableVisualStyles();
            Assert.True(Application.UseVisualStyles, "New Visual Styles will not be applied on WinForms app. This is a high priority bug and must be looked into");
            Assert.True(Application.RenderWithVisualStyles);
        }).Dispose();
    }

    [WinFormsFact]
    public void Application_OpenForms_Get_ReturnsExpected()
    {
        FormCollection forms = Application.OpenForms;
        Assert.Same(forms, Application.OpenForms);
    }

    [WinFormsFact]
    public void Application_VisualStyleState_Get_ReturnsExpected()
    {
        VisualStyleState state = Application.VisualStyleState;
        Assert.True(Enum.IsDefined(state));
        Assert.Equal(state, Application.VisualStyleState);
    }

    [WinFormsTheory(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    [EnumData<VisualStyleState>]
    [InvalidEnumData<VisualStyleState>]
    public void Application_VisualStyleState_Set_ReturnsExpected(VisualStyleState valueParam)
    {
        // This needs to be in RemoteExecutor.Invoke because changing Application.VisualStyleState
        // sends WM_THEMECHANGED to all controls, which can cause a deadlock if another test fails.
        RemoteExecutor.Invoke((valueString) =>
        {
            VisualStyleState value = Enum.Parse<VisualStyleState>(valueString);
            VisualStyleState state = Application.VisualStyleState;
            try
            {
                Application.VisualStyleState = value;
                Assert.Equal(value, Application.VisualStyleState);
            }
            finally
            {
                Application.VisualStyleState = state;
            }
        }, valueParam.ToString());
    }

    [Fact]
    public void Application_EnableVisualStyles_ManifestResourceExists()
    {
        // Check to make sure the manifest we use for single file publishing is present
        using Stream stream = typeof(Application).Module.Assembly.GetManifestResourceStream(
            "System.Windows.Forms.XPThemes.manifest");
        Assert.NotNull(stream);
    }

#pragma warning disable SYSLIB5002 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

    [Fact]
    public void Application_SetColorMode_PlausibilityTests()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            if (SystemInformation.HighContrast)
            {
                // We don't run this test in HighContrast mode.
                return;
            }

            SystemColorMode systemColorMode = Application.SystemColorMode;

            Application.SetColorMode(SystemColorMode.Classic);
            Assert.False(Application.IsDarkModeEnabled);
            Assert.Equal(SystemColorMode.Classic, Application.ColorMode);
            Assert.False(SystemColors.UseAlternativeColorSet);

            Application.SetColorMode(SystemColorMode.Dark);
            Assert.True(Application.IsDarkModeEnabled);
            Assert.Equal(SystemColorMode.Dark, Application.ColorMode);
            Assert.True(SystemColors.UseAlternativeColorSet);

            Application.SetColorMode(SystemColorMode.System);
            Assert.False(Application.IsDarkModeEnabled ^ systemColorMode == SystemColorMode.Dark);
            Assert.Equal(SystemColorMode.System, Application.ColorMode);
            Assert.False(SystemColors.UseAlternativeColorSet ^ systemColorMode == SystemColorMode.Dark);
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    [Fact]
    public void Application_SetColorMode_RebuildsSystemBrushAndPenCaches()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            if (SystemInformation.HighContrast)
            {
                return;
            }

            Application.SetColorMode(SystemColorMode.Classic);
            Brush classicBrush = SystemBrushes.Control;
            Pen classicPen = SystemPens.Control;

            Application.SetColorMode(SystemColorMode.Dark);
            Brush darkBrush = SystemBrushes.Control;
            Pen darkPen = SystemPens.Control;

            AssertRenderedColor(darkBrush, darkPen);
            Assert.NotSame(classicBrush, darkBrush);
            Assert.NotSame(classicPen, darkPen);

            Application.SetColorMode(SystemColorMode.Dark);
            Assert.Same(darkBrush, SystemBrushes.Control);
            Assert.Same(darkPen, SystemPens.Control);

            Application.SetColorMode(SystemColorMode.Classic);
            Brush restoredBrush = SystemBrushes.Control;
            Pen restoredPen = SystemPens.Control;
            AssertRenderedColor(restoredBrush, restoredPen);
            Assert.NotSame(darkBrush, restoredBrush);
            Assert.NotSame(darkPen, restoredPen);

            static void AssertRenderedColor(Brush brush, Pen pen)
            {
                using Bitmap bitmap = new(5, 5);
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.FillRectangle(brush, 0, 0, 1, 1);
                    graphics.DrawLine(pen, 0, 2, 4, 2);
                }

                int expected = SystemColors.Control.ToArgb();
                Assert.Equal(expected, bitmap.GetPixel(0, 0).ToArgb());
                Assert.Equal(expected, bitmap.GetPixel(2, 2).ToArgb());
            }
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    [WinFormsFact]
    public void Application_SetColorMode_FromUserPreferenceChanged_ReopenedToolStripMatchesFreshDarkRendering()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            if (SystemInformation.HighContrast)
            {
                return;
            }

            Application.SetColorMode(SystemColorMode.Classic);
            _ = CaptureToolStrip();

            UserPreferenceChangedEventHandler onUserPreferenceChanged = (_, e) =>
            {
                if (e.Category == UserPreferenceCategory.Color)
                {
                    Application.SetColorMode(SystemColorMode.Dark);
                }
            };

            SystemEvents.UserPreferenceChanged += onUserPreferenceChanged;
            try
            {
                using ManualResetEventSlim preferenceChangeCompleted = new();
                Exception preferenceChangeException = null;
                Thread preferenceChangeThread = new(() =>
                {
                    try
                    {
                        SystemEventsHelper.SendMessageOnUserPreferenceChanged(UserPreferenceCategory.Color);
                    }
                    catch (Exception exception)
                    {
                        preferenceChangeException = exception;
                    }
                    finally
                    {
                        preferenceChangeCompleted.Set();
                    }
                });

                preferenceChangeThread.Start();
                // SetColorMode sends a synchronous color-change notification back to this UI thread.
                while (!preferenceChangeCompleted.IsSet)
                {
                    Application.DoEvents();
                    Thread.Yield();
                }

                preferenceChangeThread.Join();
                Assert.Null(preferenceChangeException);
            }
            finally
            {
                SystemEvents.UserPreferenceChanged -= onUserPreferenceChanged;
            }

            Assert.Equal(SystemColorMode.Dark, Application.ColorMode);
            (Size Size, Rectangle SeparatorBounds, Rectangle ArrowBounds, int[] Pixels) reopened = CaptureToolStrip();

            (Size Size, Rectangle SeparatorBounds, Rectangle ArrowBounds, int[] Pixels) freshDark = default;
            Exception renderException = null;
            // A new STA thread starts with cold per-thread caches, like a fresh dark-mode launch.
            Thread freshDarkThread = new(() =>
            {
                try
                {
                    freshDark = CaptureToolStrip();
                }
                catch (Exception exception)
                {
                    renderException = exception;
                }
            });
            freshDarkThread.SetApartmentState(ApartmentState.STA);
            freshDarkThread.Start();
            freshDarkThread.Join();

            Assert.Null(renderException);
            Assert.Equal(freshDark.Size, reopened.Size);
            Assert.False(reopened.SeparatorBounds.IsEmpty);
            Assert.False(reopened.ArrowBounds.IsEmpty);
            Assert.Equal(freshDark.SeparatorBounds, reopened.SeparatorBounds);
            Assert.Equal(freshDark.ArrowBounds, reopened.ArrowBounds);
            AssertPixelsMatch(freshDark, reopened, reopened.SeparatorBounds, "ToolStripSeparator");
            AssertPixelsMatch(freshDark, reopened, reopened.ArrowBounds, "ToolStripSplitButton arrow");

            static (Size Size, Rectangle SeparatorBounds, Rectangle ArrowBounds, int[] Pixels) CaptureToolStrip()
            {
                using Form form = new()
                {
                    ClientSize = new Size(320, 70),
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual
                };

                ToolStrip toolStrip = new()
                {
                    AutoSize = false,
                    GripStyle = ToolStripGripStyle.Hidden,
                    Size = new Size(320, 35)
                };
                ToolStripSplitButton splitButton = new("A");
                ToolStripSeparator separator = new();
                toolStrip.Items.AddRange([splitButton, separator, new ToolStripSplitButton("B")]);
                form.Controls.Add(toolStrip);
                form.Show();
                Application.DoEvents();

                Rectangle arrowBounds = splitButton.DropDownButtonBounds;
                arrowBounds.Offset(splitButton.Bounds.Location);

                using Bitmap bitmap = new(toolStrip.Size.Width, toolStrip.Size.Height);
                toolStrip.DrawToBitmap(bitmap, new Rectangle(Point.Empty, toolStrip.Size));

                int[] pixels = new int[bitmap.Width * bitmap.Height];
                for (int y = 0; y < bitmap.Height; y++)
                {
                    for (int x = 0; x < bitmap.Width; x++)
                    {
                        pixels[y * bitmap.Width + x] = bitmap.GetPixel(x, y).ToArgb();
                    }
                }

                (Size Size, Rectangle SeparatorBounds, Rectangle ArrowBounds, int[] Pixels) snapshot =
                    (bitmap.Size, separator.Bounds, arrowBounds, pixels);
                form.Close();
                return snapshot;
            }

            static void AssertPixelsMatch(
                (Size Size, Rectangle SeparatorBounds, Rectangle ArrowBounds, int[] Pixels) expected,
                (Size Size, Rectangle SeparatorBounds, Rectangle ArrowBounds, int[] Pixels) actual,
                Rectangle bounds,
                string itemName)
            {
                for (int y = bounds.Top; y < bounds.Bottom; y++)
                {
                    for (int x = bounds.Left; x < bounds.Right; x++)
                    {
                        int index = y * expected.Size.Width + x;
                        Assert.True(
                            expected.Pixels[index] == actual.Pixels[index],
                            $"{itemName} differs at ({x}, {y}): expected 0x{expected.Pixels[index]:X8}, got 0x{actual.Pixels[index]:X8}.");
                    }
                }
            }
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    [Theory]
    [InlineData(VisualStylesMode.Classic)]
    [InlineData(VisualStylesMode.Disabled)]
    [InlineData(VisualStylesMode.Net11)]
    [InlineData(VisualStylesMode.Latest)]
    public void Application_SetDefaultVisualStylesMode_IsWriteOnce(VisualStylesMode styleSetting)
    {
        // With visual styles enabled, an application starts in Classic and can pin its renderer only once.
        RemoteExecutor.Invoke(static modeString =>
        {
            VisualStylesMode mode = Enum.Parse<VisualStylesMode>(modeString);
            VisualStylesMode differentMode = mode == VisualStylesMode.Latest ? VisualStylesMode.Net11 : VisualStylesMode.Latest;

            Assert.True(Application.UseVisualStyles);
            Assert.Equal(VisualStylesMode.Classic, Application.DefaultVisualStylesMode);

            Application.SetDefaultVisualStylesMode(mode);
            Assert.Equal(mode, Application.DefaultVisualStylesMode);

            Application.SetDefaultVisualStylesMode(mode);
            Assert.Equal(mode, Application.DefaultVisualStylesMode);

            Assert.Throws<InvalidOperationException>(
                () => Application.SetDefaultVisualStylesMode(differentMode));
            Assert.Equal(mode, Application.DefaultVisualStylesMode);
        }, styleSetting.ToString()).Dispose();
    }

    [Fact]
    public void Application_DefaultVisualStylesMode_WithoutVisualStyles_ReturnsDisabled()
    {
        // An application without visual styles reports Disabled even after pinning a renderer for later use.
        RemoteInvokeOptions options = new();
        options.StartInfo.Environment[ModuleInitializer.DisableVisualStylesEnvironmentVariable] = "1";

        RemoteExecutor.Invoke(static () =>
        {
            Assert.False(Application.UseVisualStyles);
            Assert.Equal(VisualStylesMode.Disabled, Application.DefaultVisualStylesMode);

            Application.SetDefaultVisualStylesMode(VisualStylesMode.Net11);
            Assert.Equal(VisualStylesMode.Disabled, Application.DefaultVisualStylesMode);

            Application.EnableVisualStyles();
            Assert.True(Application.UseVisualStyles);
            Assert.Equal(VisualStylesMode.Net11, Application.DefaultVisualStylesMode);
        }, options).Dispose();
    }

    [Fact]
    public void Application_SetDefaultVisualStylesMode_Inherit_ThrowsArgumentException()
    {
        // The application has no parent to inherit from, and rejecting Inherit must not consume its first choice.
        RemoteExecutor.Invoke(static () =>
        {
            Assert.Throws<ArgumentException>(
                "styleSetting", () => Application.SetDefaultVisualStylesMode(VisualStylesMode.Inherit));

            Application.SetDefaultVisualStylesMode(VisualStylesMode.Net11);
            Assert.Throws<ArgumentException>(
                "styleSetting", () => Application.SetDefaultVisualStylesMode(VisualStylesMode.Inherit));
            Assert.Equal(VisualStylesMode.Net11, Application.DefaultVisualStylesMode);
        }).Dispose();
    }

    [Theory]
    [InlineData((VisualStylesMode)short.MinValue)]
    [InlineData((VisualStylesMode)3)]
    [InlineData((VisualStylesMode)(short.MaxValue - 1))]
    public void Application_SetDefaultVisualStylesMode_Undefined_ThrowsInvalidEnumArgumentException(VisualStylesMode styleSetting)
    {
        // Undefined values are rejected both before and after the application pins a valid renderer.
        RemoteExecutor.Invoke(static modeString =>
        {
            VisualStylesMode mode = Enum.Parse<VisualStylesMode>(modeString);
            Assert.Throws<InvalidEnumArgumentException>(
                "styleSetting", () => Application.SetDefaultVisualStylesMode(mode));

            Application.SetDefaultVisualStylesMode(VisualStylesMode.Net11);
            Assert.Throws<InvalidEnumArgumentException>(
                "styleSetting", () => Application.SetDefaultVisualStylesMode(mode));
            Assert.Equal(VisualStylesMode.Net11, Application.DefaultVisualStylesMode);
        }, styleSetting.ToString()).Dispose();
    }

#pragma warning restore SYSLIB5002

#if NET11_0_OR_GREATER
    // The form reveal default is process-wide state. Every test that reads its initial value or changes it
    // runs in an isolated child process, so it neither observes nor leaks a mode set by another test in this
    // shared test process. Color mode changes in these tests are application-level only and never change the
    // operating system color setting.

    [WinFormsFact]
    public void Application_DefaultFormRevealMode_Default_ReturnsInherit()
    {
        // A fresh process that never configured a reveal mode reports the unresolved Inherit sentinel. With the
        // default Classic color mode, it resolves to the non-deferred reveal; opting into dark mode alone, still
        // without configuring a reveal mode, switches it to deferred reveal (unless high contrast disables dark mode).
        RemoteExecutor.Invoke(() =>
        {
            Assert.Equal(FormRevealMode.Inherit, Application.DefaultFormRevealMode);
            Assert.Equal(SystemColorMode.Classic, Application.ColorMode);
            Assert.False(Application.IsDarkModeEnabled);
            Assert.False(Application.IsFormRevealDeferred);

            Application.SetColorMode(SystemColorMode.Dark);
            bool darkModeEnabled = !SystemInformation.HighContrast;
            Assert.Equal(darkModeEnabled, Application.IsDarkModeEnabled);
            Assert.Equal(FormRevealMode.Inherit, Application.DefaultFormRevealMode);
            Assert.Equal(darkModeEnabled, Application.IsFormRevealDeferred);
        }).Dispose();
    }

    [WinFormsTheory]
    [InlineData(FormRevealMode.Classic)]
    [InlineData(FormRevealMode.Deferred)]
    [InlineData(FormRevealMode.Inherit)]
    public void Application_SetDefaultFormRevealMode_GetReturnsExpected(FormRevealMode modeParam)
    {
        // Each defined mode, including the Inherit sentinel, is stored and returned unresolved by the getter.
        // Setting the same value again is allowed and keeps it.
        RemoteExecutor.Invoke(static (modeString) =>
        {
            FormRevealMode mode = Enum.Parse<FormRevealMode>(modeString);

            Application.SetDefaultFormRevealMode(mode);
            Assert.Equal(mode, Application.DefaultFormRevealMode);

            Application.SetDefaultFormRevealMode(mode);
            Assert.Equal(mode, Application.DefaultFormRevealMode);
        }, modeParam.ToString()).Dispose();
    }

    [WinFormsFact]
    public void Application_SetDefaultFormRevealMode_Reassign_ResetToInheritRestoresAmbientResolution()
    {
        // The default is not write-once: an application can switch between explicit modes in any order and
        // later reset to Inherit, after which the resolved answer follows dark mode again. Dark color mode is
        // used so Inherit is distinguishable from Classic when dark mode is available.
        RemoteExecutor.Invoke(() =>
        {
            Application.SetColorMode(SystemColorMode.Dark);
            bool darkModeEnabled = !SystemInformation.HighContrast;
            Assert.Equal(darkModeEnabled, Application.IsDarkModeEnabled);

            Application.SetDefaultFormRevealMode(FormRevealMode.Classic);
            Assert.Equal(FormRevealMode.Classic, Application.DefaultFormRevealMode);
            Assert.False(Application.IsFormRevealDeferred);

            Application.SetDefaultFormRevealMode(FormRevealMode.Deferred);
            Assert.Equal(FormRevealMode.Deferred, Application.DefaultFormRevealMode);
            Assert.True(Application.IsFormRevealDeferred);

            Application.SetDefaultFormRevealMode(FormRevealMode.Classic);
            Assert.Equal(FormRevealMode.Classic, Application.DefaultFormRevealMode);
            Assert.False(Application.IsFormRevealDeferred);

            Application.SetDefaultFormRevealMode(FormRevealMode.Inherit);
            Assert.Equal(FormRevealMode.Inherit, Application.DefaultFormRevealMode);
            Assert.Equal(darkModeEnabled, Application.IsFormRevealDeferred);

            Application.SetDefaultFormRevealMode(FormRevealMode.Deferred);
            Assert.Equal(FormRevealMode.Deferred, Application.DefaultFormRevealMode);
            Assert.True(Application.IsFormRevealDeferred);

            Application.SetDefaultFormRevealMode(FormRevealMode.Inherit);
            Assert.Equal(FormRevealMode.Inherit, Application.DefaultFormRevealMode);
            Assert.Equal(darkModeEnabled, Application.IsFormRevealDeferred);
        }).Dispose();
    }

    [WinFormsTheory]
    [InlineData(int.MinValue)]
    [InlineData(-2)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void Application_SetDefaultFormRevealMode_Invalid_ThrowsAndKeepsPreviousValue(int valueParam)
    {
        // Values outside the defined range, including the nearest neighbors of Inherit (-1) and Deferred (1),
        // are rejected with the parameter name, and a rejected call leaves the previously configured default
        // in place. This is checked both before and after an explicit mode has been configured.
        RemoteExecutor.Invoke(static (valueString) =>
        {
            FormRevealMode invalid = (FormRevealMode)int.Parse(valueString, CultureInfo.InvariantCulture);

            Assert.Throws<InvalidEnumArgumentException>(
                "mode",
                () => Application.SetDefaultFormRevealMode(invalid));
            Assert.Equal(FormRevealMode.Inherit, Application.DefaultFormRevealMode);

            Application.SetDefaultFormRevealMode(FormRevealMode.Deferred);

            Assert.Throws<InvalidEnumArgumentException>(
                "mode",
                () => Application.SetDefaultFormRevealMode(invalid));
            Assert.Equal(FormRevealMode.Deferred, Application.DefaultFormRevealMode);
            Assert.True(Application.IsFormRevealDeferred);
        }, valueParam.ToString(CultureInfo.InvariantCulture)).Dispose();
    }

    [WinFormsFact]
    public void Application_IsFormRevealDeferred_Classic_ReturnsFalseRegardlessOfColorMode()
    {
        // An explicit Classic default keeps the non-deferred reveal even when the application uses dark mode,
        // which would otherwise opt it into deferred reveal.
        RemoteExecutor.Invoke(() =>
        {
            Application.SetDefaultFormRevealMode(FormRevealMode.Classic);
            Assert.False(Application.IsFormRevealDeferred);

            Application.SetColorMode(SystemColorMode.Dark);
            Assert.Equal(!SystemInformation.HighContrast, Application.IsDarkModeEnabled);
            Assert.False(Application.IsFormRevealDeferred);
            Assert.Equal(FormRevealMode.Classic, Application.DefaultFormRevealMode);
        }).Dispose();
    }

    [WinFormsFact]
    public void Application_IsFormRevealDeferred_Deferred_ReturnsTrueRegardlessOfColorMode()
    {
        // An explicit Deferred default uses deferred reveal even when the application uses the classic
        // (non-dark) color mode.
        RemoteExecutor.Invoke(() =>
        {
            Application.SetColorMode(SystemColorMode.Classic);
            Assert.False(Application.IsDarkModeEnabled);

            Application.SetDefaultFormRevealMode(FormRevealMode.Deferred);
            Assert.True(Application.IsFormRevealDeferred);
            Assert.Equal(FormRevealMode.Deferred, Application.DefaultFormRevealMode);
        }).Dispose();
    }

    [WinFormsFact]
    public void Application_IsFormRevealDeferred_Inherit_FollowsIsDarkModeEnabled()
    {
        // With the Inherit default, the resolved answer is recomputed from the current dark-mode state on
        // every read, so a later color mode change is reflected rather than a stale value. Under high
        // contrast, dark mode is never enabled, so Inherit resolves to the non-deferred reveal throughout.
        RemoteExecutor.Invoke(() =>
        {
            bool darkModeAvailable = !SystemInformation.HighContrast;
            Application.SetDefaultFormRevealMode(FormRevealMode.Inherit);

            Application.SetColorMode(SystemColorMode.Classic);
            Assert.False(Application.IsDarkModeEnabled);
            Assert.False(Application.IsFormRevealDeferred);

            Application.SetColorMode(SystemColorMode.Dark);
            Assert.Equal(darkModeAvailable, Application.IsDarkModeEnabled);
            Assert.Equal(darkModeAvailable, Application.IsFormRevealDeferred);

            Application.SetColorMode(SystemColorMode.System);
            Assert.Equal(Application.IsDarkModeEnabled, Application.IsFormRevealDeferred);

            Application.SetColorMode(SystemColorMode.Classic);
            Assert.False(Application.IsFormRevealDeferred);
            Assert.Equal(FormRevealMode.Inherit, Application.DefaultFormRevealMode);
        }).Dispose();
    }
#endif

    [WinFormsFact]
    public void Application_DefaultFont_ReturnsNull_IfNoFontSet()
    {
        var applicationTestAccessor = typeof(Application).TestAccessor.Dynamic;
        Assert.Null(applicationTestAccessor.s_defaultFont);
        Assert.Null(applicationTestAccessor.s_defaultFontScaled);
        Assert.Null(Application.DefaultFont);
    }

    [WinFormsFact]
    public void Application_DefaultFont_Returns_DefaultFont_IfNotScaled()
    {
        var applicationTestAccessor = typeof(Application).TestAccessor.Dynamic;
        Assert.Null(applicationTestAccessor.s_defaultFont);
        Assert.Null(applicationTestAccessor.s_defaultFontScaled);

        Font customFont = (Font)SystemFonts.CaptionFont.Clone();
        try
        {
            applicationTestAccessor.s_defaultFont = customFont;

            AreFontEqual(customFont, Application.DefaultFont);
        }
        finally
        {
            customFont.Dispose();
            applicationTestAccessor.s_defaultFont = null;
            applicationTestAccessor.s_defaultFontScaled?.Dispose();
            applicationTestAccessor.s_defaultFontScaled = null;
        }
    }

    [WinFormsFact]
    public void Application_DefaultFont_Returns_ScaledDefaultFont_IfScaled()
    {
        var applicationTestAccessor = typeof(Application).TestAccessor.Dynamic;
        Assert.Null(applicationTestAccessor.s_defaultFont);
        Assert.Null(applicationTestAccessor.s_defaultFontScaled);

        Font font = new(new FontFamily("Arial"), 12f);
        Font scaled = new(new FontFamily("Arial"), 16f);
        try
        {
            applicationTestAccessor.s_defaultFont = font;
            applicationTestAccessor.s_defaultFontScaled = scaled;

            AreFontEqual(scaled, Application.DefaultFont);
        }
        finally
        {
            applicationTestAccessor.s_defaultFont = null;
            applicationTestAccessor.s_defaultFontScaled = null;
            font.Dispose();
            scaled.Dispose();
        }
    }

    [WinFormsFact]
    public void Application_SetDefaultFont_SetNull_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("font", () => Application.SetDefaultFont(null));
    }

    [WinFormsFact]
    public void Application_SetDefaultFont_AfterHandleCreated_InvalidOperationException()
    {
        using Control control = new();
        NativeWindow window = new();
        window.AssignHandle(control.Handle);

        Assert.Throws<InvalidOperationException>(() => Application.SetDefaultFont(SystemFonts.CaptionFont));
    }

    [WinFormsFact]
    public void Application_SetDefaultFont_SystemFont()
    {
        var applicationTestAccessor = typeof(Application).TestAccessor.Dynamic;
        Font font = applicationTestAccessor.s_defaultFont;
        font.Should().BeNull();
        font = applicationTestAccessor.s_defaultFontScaled;
        font.Should().BeNull();

        // This a unholy, but generally at this stage NativeWindow.AnyHandleCreated=true,
        // And we won't be able to set the font, unless we flip the bit
        var nativeWindowTestAccessor = typeof(NativeWindow).TestAccessor.Dynamic;
        bool currentAnyHandleCreated = nativeWindowTestAccessor.t_anyHandleCreated;
        try
        {
            nativeWindowTestAccessor.t_anyHandleCreated = false;
            using Font sysFont = SystemFonts.CaptionFont;
            sysFont.IsSystemFont.Should().BeTrue();
            Application.SetDefaultFont(sysFont);
            font = applicationTestAccessor.s_defaultFontScaled;
            font.Should().BeNull();
            // Because we set default font to system font, then in this test it must not be changed,
            // unless, of course, after calling SystemFonts.CaptionFont and this check
            // HKCU\Software\Microsoft\Accessibility\TextScaleFactor is not changed
            Application.DefaultFont.Should().BeSameAs(sysFont);

            // create fake system font
            using Font fakeSysFont = sysFont.WithSize(sysFont.Size * 1.25f);
            // set IsSystemFont flag
            fakeSysFont.TestAccessor.Dynamic.SetSystemFontName(sysFont.SystemFontName);
            fakeSysFont.IsSystemFont.Should().BeTrue();
            Application.SetDefaultFont(fakeSysFont);
            font = applicationTestAccessor.s_defaultFontScaled;
            font.Should().BeNull();
            Application.DefaultFont.Should().NotBe(fakeSysFont, "Because we got a new real system font.");
            Application.DefaultFont.Should().NotBeSameAs(sysFont, "Because we got a new system font.");
            Application.DefaultFont.Should().Be(sysFont, "Because the new system font is the same as our original system font.");
        }
        finally
        {
            // Flip the bit back
            nativeWindowTestAccessor.t_anyHandleCreated = currentAnyHandleCreated;
            applicationTestAccessor.s_defaultFont?.Dispose();
            applicationTestAccessor.s_defaultFont = null;
        }
    }

    [WinFormsFact]
    public void Application_SetDefaultFont_NonSystemFont()
    {
        var applicationTestAccessor = typeof(Application).TestAccessor.Dynamic;
        Font font = applicationTestAccessor.s_defaultFont;
        font.Should().BeNull();
        font = applicationTestAccessor.s_defaultFontScaled;
        font.Should().BeNull();

        using Font customFont = new(new FontFamily("Arial"), 12f);
        customFont.IsSystemFont.Should().BeFalse();

        // This a unholy, but generally at this stage NativeWindow.AnyHandleCreated=true,
        // And we won't be able to set the font, unless we flip the bit
        var nativeWindowTestAccessor = typeof(NativeWindow).TestAccessor.Dynamic;
        bool currentAnyHandleCreated = nativeWindowTestAccessor.t_anyHandleCreated;
        try
        {
            nativeWindowTestAccessor.t_anyHandleCreated = false;
            Application.SetDefaultFont(customFont);
            font = applicationTestAccessor.s_defaultFontScaled;
            if (!OsVersion.IsWindows10_1507OrGreater())
            {
                font.Should().BeNull();
                Application.DefaultFont.Should().BeSameAs(customFont);
                return;
            }

            // Retrieve the text scale factor, which is set via Settings > Display > Make Text Bigger.
            using RegistryKey key = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Accessibility");
            int textScale = (int)(key?.GetValue("TextScaleFactor", 100) ?? 100);
            if (textScale == 100) // Application.DefaultFont must be the same
            {
                font.Should().BeNull("Because TextScaleFactor == 100.");
                Application.DefaultFont.Should().BeSameAs(customFont, "Because TextScaleFactor == 100.");
            }
            else // Application.DefaultFont must be a new scaled font
            {
                font.Should().NotBeNull("Because TextScaleFactor != 100.");
                Application.DefaultFont.Should().NotBe(customFont, "Because textScaleFactor != 100 and we got a new scaled font.");
            }
        }
        finally
        {
            // Flip the bit back
            nativeWindowTestAccessor.t_anyHandleCreated = currentAnyHandleCreated;
            applicationTestAccessor.s_defaultFont?.Dispose();
            applicationTestAccessor.s_defaultFont = null;
            applicationTestAccessor.s_defaultFontScaled?.Dispose();
            applicationTestAccessor.s_defaultFontScaled = null;
        }
    }

    [WinFormsTheory]
    [InvalidEnumData<HighDpiMode>]
    public void Application_SetHighDpiMode_SetInvalidValue_ThrowsInvalidEnumArgumentException(HighDpiMode value)
    {
        Assert.Throws<InvalidEnumArgumentException>("highDpiMode", () => Application.SetHighDpiMode(value));
    }

    /// <summary>
    ///  Test <see cref="Application.Exit()"/> fire Closing events in correct order for MDI windows.
    /// </summary>
    /// <param name="mainMDIFormCountParam">Count of MdiContainers. If == 1 then main form is MdiContainer.</param>
    /// <param name="childFormCountParam">Count of MDI child.</param>
    [WinFormsTheory]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    [InlineData(1, 3)]
    [InlineData(2, 0)]
    [InlineData(2, 1)]
    [InlineData(2, 3)]
    [InlineData(3, 0)]
    [InlineData(3, 1)]
    [InlineData(3, 3)]
    public void Application_Exit_MDIFormClosing_Order(int mainMDIFormCountParam, int childFormCountParam)
    {
        Assert.True(mainMDIFormCountParam > 0);
        Assert.True(childFormCountParam > -1);
        Assert.True(mainMDIFormCountParam < 10);  // to not flood
        Assert.True(childFormCountParam < 10); // to not flood

        RemoteExecutor.Invoke((mainMDIFormCountString, childFormCountString) =>
        {
            int mainMDIFormCount = int.Parse(mainMDIFormCountString);
            int childFormCount = int.Parse(childFormCountString);

            Application.EnableVisualStyles();
            using Form mainForm = new Form();
            Assert.Empty(Application.OpenForms);
            Dictionary<object, int> formClosingProcessed = new(mainMDIFormCount);
            Dictionary<object, int> formClosedProcessed = new(mainMDIFormCount);
            bool exitCalled = false;

            if (mainMDIFormCount == 1) // main form is MdiContainer
            {
                AddMDI(mainForm);
            }
            else
            {
                mainForm.Show();
                for (int i = 0; i < mainMDIFormCount; i++)
                {
                    AddMDI(new Form());
                }
            }

            try
            {
                Application.Exit();
            }
            finally
            {
                exitCalled = true;
            }

            Assert.Equal(mainMDIFormCount + mainMDIFormCount * childFormCount, formClosingProcessed.Values.Sum());
            Assert.Equal(mainMDIFormCount + mainMDIFormCount * childFormCount, formClosedProcessed.Values.Sum());

            void AddMDI(Form mdiParent)
            {
                formClosingProcessed[mdiParent] = 0;
                formClosedProcessed[mdiParent] = 0;
                mdiParent.IsMdiContainer = true;
                mdiParent.FormClosing += (object sender, FormClosingEventArgs e) =>
                {
                    if (exitCalled)
                        return;

                    Assert.Equal(childFormCount, formClosingProcessed[sender]++);
                };

                mdiParent.FormClosed += (object sender, FormClosedEventArgs e) =>
                {
                    if (exitCalled)
                        return;

                    Assert.Equal(childFormCount, formClosedProcessed[sender]++);
                };

                mdiParent.Show();
                for (int i = 0; i < childFormCount; i++)
                {
                    var child = new Form
                    {
                        MdiParent = mdiParent
                    };

                    child.FormClosing += (object sender, FormClosingEventArgs e) =>
                    {
                        if (exitCalled)
                            return;

                        formClosingProcessed[(sender as Form).MdiParent]++;
                    };

                    child.FormClosed += (object sender, FormClosedEventArgs e) =>
                    {
                        if (exitCalled)
                            return;

                        formClosedProcessed[(sender as Form).MdiParent]++;
                    };

                    child.Show();
                }
            }
        }, mainMDIFormCountParam.ToString(), childFormCountParam.ToString()).Dispose();
    }

    /// <summary>
    ///  Test <see cref="Application.Exit()"/> fire Closing events in which we close existing and open new forms.
    /// </summary>
    /// <param name="childFormCountParam">Count of child forms.</param>
    /// <param name="removedFormCountParam">
    ///  Count of forms that we will remove during last form <see cref="Form.OnFormClosing(FormClosingEventArgs)"/>.
    /// </param>
    /// <param name="addFormCountParam">
    ///  Count of forms that we will add during last form <see cref="Form.OnFormClosing(FormClosingEventArgs)"/>.
    /// </param>
    /// <param name="cancelParam">If set to <see langword="true" /> we will cancel application exit process.</param>
    [WinFormsTheory]
    [InlineData(0, 0, 0, false)]
    [InlineData(0, 0, 1, false)]
    [InlineData(1, 1, 0, false)]
    [InlineData(1, 1, 1, false)]
    [InlineData(1, 1, 2, false)]
    [InlineData(2, 0, 0, false)]
    [InlineData(2, 0, 1, false)]
    [InlineData(2, 1, 1, false)]
    [InlineData(2, 2, 2, false)]
    [InlineData(2, 1, 4, false)]
    [InlineData(5, 4, 3, false)]
    [InlineData(5, 4, 5, false)]
    [InlineData(5, 5, 5, false)]
    [InlineData(0, 0, 0, true)]
    [InlineData(0, 0, 1, true)]
    [InlineData(1, 1, 0, true)]
    [InlineData(1, 1, 1, true)]
    [InlineData(1, 1, 2, true)]
    [InlineData(2, 0, 0, true)]
    [InlineData(2, 0, 1, true)]
    [InlineData(2, 1, 1, true)]
    [InlineData(2, 2, 2, true)]
    [InlineData(2, 1, 4, true)]
    [InlineData(5, 4, 3, true)]
    [InlineData(5, 4, 5, true)]
    [InlineData(5, 5, 5, true)]
    public void Application_Exit_OpenForms_Show_Close(int childFormCountParam, int removedFormCountParam, int addFormCountParam, bool cancelParam)
    {
        Assert.True(childFormCountParam > -1);
        Assert.True(removedFormCountParam > -1);
        Assert.True(addFormCountParam > -1);
        Assert.True(childFormCountParam < 10); // to not flood
        Assert.True(addFormCountParam < 10);  // to not flood
        Assert.True(removedFormCountParam <= childFormCountParam);
        Assert.True(childFormCountParam > 0 || removedFormCountParam == 0);

        RemoteExecutor.Invoke((childFormCountString, removedFormCountString, addFormCountString, cancelString) =>
        {
            int childFormCount = int.Parse(childFormCountString);
            int removedFormCount = int.Parse(removedFormCountString);
            int addFormCount = int.Parse(addFormCountString);
            bool cancel = bool.Parse(cancelString);

            Application.EnableVisualStyles();
            using Form mainForm = new Form();
            Assert.Empty(Application.OpenForms);
            int formClosingProcessed = 0;
            Form lastChild = null;
            bool exitCalled = false;
            bool lastChildProcessed = false;

            mainForm.FormClosing += (object sender, FormClosingEventArgs e) =>
            {
                if (exitCalled)
                    return;

                Assert.Equal(childFormCount + (childFormCount > 0 ? addFormCount : 0), formClosingProcessed);
                formClosingProcessed++;
                if (childFormCount == 0) // no child forms
                {
                    for (int j = 0; j < addFormCount; j++)
                    {
                        AddForm();
                    }

                    if (cancel)
                    {
                        e.Cancel = cancel;
                        formClosingProcessed--; // not count on e.Cancel == true
                    }
                }
            };

            mainForm.Show();
            for (int i = 0; i < childFormCount; i++)
            {
                Form other = new Form() { Text = "Child" };
                other.Show(mainForm);
                if (i == childFormCount - 1)
                    lastChild = other;

                other.FormClosing += (object sender, FormClosingEventArgs e) =>
                {
                    if (exitCalled)
                        return;

                    formClosingProcessed++;
                    if (sender == lastChild)
                    {
                        if (!lastChildProcessed)
                        {
                            lastChildProcessed = true;
                            if (removedFormCount > 0)
                            {
                                Random rnd = new Random();
                                for (int j = 0; j < removedFormCount; j++)
                                {
                                    Application.OpenForms[rnd.Next(1, Application.OpenForms.Count - 1)].Close();
                                }
                            }

                            for (int j = 0; j < addFormCount; j++)
                            {
                                AddForm();
                            }

                            if (cancel)
                            {
                                e.Cancel = cancel;
                                formClosingProcessed--; // not count on e.Cancel == true
                            }
                        }
                        else if (!cancel)
                        {
                            formClosingProcessed--; // need to compensate 2-d call on last child form
                        }
                    }
                };
            }

            try
            {
                Application.Exit();
            }
            finally
            {
                exitCalled = true;
            }

            if (!cancel)
            {
                Assert.Empty(Application.OpenForms);
                Assert.Equal(1 + childFormCount + addFormCount, formClosingProcessed);
            }
            else
            {
                Assert.Equal(1 + childFormCount + addFormCount - removedFormCount, Application.OpenForms.Count);
                Assert.Equal(removedFormCount, formClosingProcessed);
            }

            void AddForm()
            {
                Form add = new Form() { Text = "Add" };
                add.FormClosing += (object sender, FormClosingEventArgs e) =>
                {
                    if (exitCalled)
                        return;

                    formClosingProcessed++;
                };

                add.Show(mainForm);
            }
        }, childFormCountParam.ToString(), removedFormCountParam.ToString(), addFormCountParam.ToString(), cancelParam.ToString()).Dispose();
    }

    [WinFormsFact]
    public void Application_Run_Form_ShowsFormAndDispatchesPostedWorkUntilMainFormCloses()
    {
        // Running a message loop for a main form shows that form, dispatches work posted to the thread in order,
        // keeps running when a secondary form closes, and ends only when the main form itself closes.
        RemoteExecutor.Invoke(() =>
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using Form mainForm = new();
            using Form secondaryForm = new();

            // Work posted after a close goes through a different control, so it is queued behind any quit request
            // that closing the form might wrongly post instead of being drained in the same callback batch.
            using Control continuationMarshaler = new();
            _ = continuationMarshaler.Handle;
            List<string> dispatched = [];
            bool visibleInLoop = false;
            bool loopRunningInLoop = false;
            bool openFormsContainedMainForm = false;
            bool loopRunningAfterSecondaryClosed = false;

            mainForm.Shown += (sender, e) =>
            {
                dispatched.Add("Shown");
                visibleInLoop = mainForm.Visible;
                loopRunningInLoop = Application.MessageLoop;
                openFormsContainedMainForm = Application.OpenForms.Cast<Form>().Contains(mainForm);

                mainForm.BeginInvoke(() =>
                {
                    dispatched.Add("First");
                    secondaryForm.Show();
                    mainForm.BeginInvoke(() =>
                    {
                        dispatched.Add("Second");
                        secondaryForm.Close();
                        continuationMarshaler.BeginInvoke(() =>
                        {
                            dispatched.Add("AfterSecondaryClosed");
                            loopRunningAfterSecondaryClosed = Application.MessageLoop;
                            mainForm.Close();
                        });
                    });
                });
            };

            Application.Run(mainForm);

            Assert.Equal(["Shown", "First", "Second", "AfterSecondaryClosed"], dispatched);
            Assert.True(visibleInLoop);
            Assert.True(loopRunningInLoop);
            Assert.True(openFormsContainedMainForm);
            Assert.True(loopRunningAfterSecondaryClosed);
            Assert.True(secondaryForm.IsDisposed);
            Assert.True(mainForm.IsDisposed);
            Assert.False(Application.MessageLoop);
            Assert.Empty(Application.OpenForms);
        }).Dispose();
    }

    [WinFormsFact]
    public void Application_Run_NoForm_KeepsRunningAfterFormsCloseUntilExitThread()
    {
        // A message loop started without a main form is not tied to any form: closing a form leaves the loop
        // dispatching posted work, and only Application.ExitThread ends it.
        RemoteExecutor.Invoke(() =>
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using Control marshaler = new();
            _ = marshaler.Handle;

            // Work posted after the close goes through a different control, so it is queued behind any quit request
            // that closing the form might wrongly post instead of being drained in the same callback batch.
            using Control continuationMarshaler = new();
            _ = continuationMarshaler.Handle;
            using Form form = new();
            form.Show();
            List<string> dispatched = [];
            bool loopRunningInLoop = false;
            bool formDisposedInLoop = false;
            bool loopRunningAfterFormClosed = false;

            marshaler.BeginInvoke(() =>
            {
                dispatched.Add("First");
                loopRunningInLoop = Application.MessageLoop;
                form.Close();
                continuationMarshaler.BeginInvoke(() =>
                {
                    dispatched.Add("AfterFormClosed");
                    formDisposedInLoop = form.IsDisposed;
                    loopRunningAfterFormClosed = Application.MessageLoop;
                    Application.ExitThread();
                });
            });

            Application.Run();

            Assert.Equal(["First", "AfterFormClosed"], dispatched);
            Assert.True(loopRunningInLoop);
            Assert.True(formDisposedInLoop);
            Assert.True(loopRunningAfterFormClosed);
            Assert.False(Application.MessageLoop);
        }).Dispose();
    }

    [WinFormsTheory]
    [BoolData]
    public void Application_Run_ApplicationContext_ShowsMainFormAndRunsUntilContextExits(bool exitThroughApplication)
    {
        // A message loop driven by a caller-supplied context shows the context's main form and ends when that
        // context exits, even though the main form was never closed. Afterwards the loop disposes the context,
        // which in turn disposes its main form.
        RemoteExecutor.Invoke((exitThroughApplicationString) =>
        {
            bool exitThroughApplication = bool.Parse(exitThroughApplicationString);

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using Form mainForm = new();
            using TrackingApplicationContext context = new(mainForm);
            List<object> threadExitSenders = [];
            context.ThreadExit += (sender, e) => threadExitSenders.Add(sender);
            bool visibleInLoop = false;
            bool loopRunningInLoop = false;
            int disposeCountInLoop = -1;
            int threadExitCountAfterExit = -1;

            mainForm.Shown += (sender, e) =>
            {
                visibleInLoop = mainForm.Visible;
                loopRunningInLoop = Application.MessageLoop;
                mainForm.BeginInvoke(() =>
                {
                    disposeCountInLoop = context.DisposingCount;
                    if (exitThroughApplication)
                    {
                        Application.ExitThread();
                    }
                    else
                    {
                        context.ExitThread();
                    }

                    threadExitCountAfterExit = threadExitSenders.Count;
                });
            };

            Application.Run(context);

            Assert.True(visibleInLoop);
            Assert.True(loopRunningInLoop);
            Assert.Equal(0, disposeCountInLoop);
            Assert.Equal(1, threadExitCountAfterExit);
            Assert.All(threadExitSenders, sender => Assert.Same(context, sender));
            Assert.Equal(1, context.DisposingCount);
            Assert.Null(context.MainForm);
            Assert.True(mainForm.IsDisposed);
            Assert.False(Application.MessageLoop);
        }, exitThroughApplication.ToString()).Dispose();
    }

    [WinFormsTheory]
    [InlineData("Run")]
    [InlineData("RunForm")]
    [InlineData("RunContext")]
    public void Application_Run_NestedMainLoop_ThrowsInvalidOperationExceptionAndLeavesThreadUsable(string nestedOverload)
    {
        // Starting a second main message loop on a thread that is already running one is rejected without showing
        // the nested form; the original loop keeps dispatching work and ends normally, and the thread can run a
        // new main loop afterwards.
        RemoteExecutor.Invoke((nestedOverload) =>
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using Form mainForm = new();
            using Form nestedForm = new();
            using ApplicationContext nestedContext = new();
            using Control failSafeMarshaler = new();
            _ = failSafeMarshaler.Handle;
            Exception nestedException = null;
            bool dispatchedAfterRejection = false;
            bool allowQuitAfterRejection = false;
            bool nestedFormEverVisible = false;
            bool nestedCallActive = false;
            bool nestedLoopDispatched = false;
            nestedForm.VisibleChanged += (sender, e) => nestedFormEverVisible |= nestedForm.Visible;

            mainForm.Shown += (sender, e) =>
            {
                Action nestedRun = nestedOverload switch
                {
                    "Run" => Application.Run,
                    "RunForm" => () => Application.Run(nestedForm),
                    _ => () => Application.Run(nestedContext)
                };

                // If the nested loop were wrongly accepted, this work would be dispatched while the nested call is
                // still active; end the thread's loops so the test fails on its assertions instead of hanging.
                failSafeMarshaler.BeginInvoke(() =>
                {
                    if (nestedCallActive)
                    {
                        nestedLoopDispatched = true;
                        Application.ExitThread();
                    }
                });

                nestedCallActive = true;
                nestedException = Record.Exception(nestedRun);
                nestedCallActive = false;
                if (nestedLoopDispatched)
                {
                    return;
                }

                mainForm.BeginInvoke(() =>
                {
                    dispatchedAfterRejection = Application.MessageLoop;
                    allowQuitAfterRejection = Application.AllowQuit;
                    mainForm.Close();
                });
            };

            Application.Run(mainForm);

            Assert.False(nestedLoopDispatched);
            Assert.IsType<InvalidOperationException>(nestedException);
            Assert.False(nestedFormEverVisible);
            Assert.True(dispatchedAfterRejection);
            Assert.True(allowQuitAfterRejection);
            Assert.True(mainForm.IsDisposed);
            Assert.False(Application.MessageLoop);
            Assert.False(Application.AllowQuit);

            AssertCanRunMainLoop();
        }, nestedOverload).Dispose();
    }

    [WinFormsFact]
    public void Application_Run_InsideModalDialog_ThrowsInvalidOperationExceptionAndLeavesThreadUsable()
    {
        // A modal dialog shown before any main message loop already owns the thread's message loop, so starting a
        // main loop from inside it is rejected; the dialog still closes normally and the thread can run a main
        // loop afterwards.
        RemoteExecutor.Invoke(() =>
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using Form dialog = new();
            using Control failSafeMarshaler = new();
            _ = failSafeMarshaler.Handle;
            Exception nestedException = null;
            bool loopRunningAfterRejection = false;
            bool nestedCallActive = false;
            bool nestedLoopDispatched = false;

            dialog.Shown += (sender, e) =>
            {
                // If the nested main loop were wrongly accepted, this work would be dispatched while the nested call
                // is still active; end the thread's loops so the test fails on its assertions instead of hanging.
                failSafeMarshaler.BeginInvoke(() =>
                {
                    if (nestedCallActive)
                    {
                        nestedLoopDispatched = true;
                        Application.ExitThread();
                    }
                });

                nestedCallActive = true;
                nestedException = Record.Exception(Application.Run);
                nestedCallActive = false;
                if (nestedLoopDispatched)
                {
                    return;
                }

                dialog.BeginInvoke(() =>
                {
                    loopRunningAfterRejection = Application.MessageLoop;
                    dialog.DialogResult = DialogResult.OK;
                });
            };

            DialogResult result = dialog.ShowDialog();

            Assert.False(nestedLoopDispatched);
            Assert.Equal(DialogResult.OK, result);
            Assert.IsType<InvalidOperationException>(nestedException);
            Assert.True(loopRunningAfterRejection);
            Assert.False(Application.MessageLoop);
            Assert.False(Application.AllowQuit);

            AssertCanRunMainLoop();
        }).Dispose();
    }

    private static void AssertCanRunMainLoop()
    {
        using Form form = new();
        bool shown = false;
        form.Shown += (sender, e) =>
        {
            shown = true;
            form.BeginInvoke(form.Close);
        };

        Application.Run(form);

        Assert.True(shown);
        Assert.True(form.IsDisposed);
        Assert.False(Application.MessageLoop);
        Assert.False(Application.AllowQuit);
    }

    private class TrackingApplicationContext : ApplicationContext
    {
        public TrackingApplicationContext(Form mainForm) : base(mainForm)
        {
        }

        public int DisposingCount { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposingCount++;
            }

            base.Dispose(disposing);
        }
    }

    private static void AreFontEqual(Font expected, Font actual)
    {
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.SizeInPoints, actual.SizeInPoints);
        Assert.Equal(expected.GdiCharSet, actual.GdiCharSet);
        Assert.Equal(expected.Style, actual.Style);
    }

    private class CustomLCIDCultureInfo : CultureInfo
    {
        private readonly int _lcid;

        public CustomLCIDCultureInfo(int lcid) : base("en-US")
        {
            _lcid = lcid;
        }

        public override int LCID => _lcid;
    }
}
