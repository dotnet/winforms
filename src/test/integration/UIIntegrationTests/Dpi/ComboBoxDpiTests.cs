// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Windows.Win32.UI.HiDpi;

namespace System.Windows.Forms.UITests.Dpi;

public class ComboBoxDpiTests : ControlTestBase
{
    public ComboBoxDpiTests(ITestOutputHelper testOutputHelper)
       : base(testOutputHelper)
    {
    }

    [WinFormsFact]
    public void ComboBox_ReparentWithNativeFontMismatch_RestoresHeight()
    {
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        dynamic scaleHelper = typeof(ScaleHelper).TestAccessor.Dynamic;
        bool originalProcessPerMonitorAware = scaleHelper.s_processPerMonitorAware;
        int originalInitialSystemDpi = ScaleHelper.InitialSystemDpi;
        DPI_AWARENESS_CONTEXT originalAwarenessContext =
            PInvoke.SetThreadDpiAwarenessContextInternal(
                DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

        try
        {
            scaleHelper.InitializeStatics();
            Assert.True(ScaleHelper.IsThreadPerMonitorV2Aware);
            using Font largerFont = new(Control.DefaultFont.FontFamily, Control.DefaultFont.Size * 2);
            using var largerFontHandle = GdiCache.GetHFONTScope(largerFont);
            using Form form = new() { AutoScaleMode = AutoScaleMode.Font };
            using Panel panel = new();
            using ComboBox comboBox = new();
            form.Controls.Add(panel);
            panel.Controls.Add(comboBox);
            comboBox.Items.AddRange(["Test 1", "Test 2"]);
            comboBox.SelectedIndex = 1;
            form.Show();

            Assert.Equal(panel.DeviceDpi, comboBox.DeviceDpi);
            Assert.Equal(panel.DeviceDpi, (int)PInvoke.GetDpiForWindow(comboBox));
            int expectedHeight = comboBox.Height;
            Assert.Equal(comboBox.PreferredHeight, expectedHeight);

            // Create a native height mismatch without changing the managed Font or requiring a second monitor.
            PInvokeCore.SendMessage(comboBox, PInvokeCore.WM_SETFONT, (WPARAM)largerFontHandle.Object);
            Assert.NotEqual(expectedHeight, comboBox.Height);

            nint originalHandle = comboBox.Handle;
            panel.Controls.Remove(comboBox);
            panel.Controls.Add(comboBox);

            Assert.Equal(expectedHeight, comboBox.Height);
            PInvokeCore.GetWindowRect(comboBox, out RECT bounds);
            Assert.Equal(expectedHeight, bounds.Height);
            Assert.Equal(originalHandle, comboBox.Handle);
            Assert.Equal(1, comboBox.SelectedIndex);
        }
        finally
        {
            scaleHelper.s_processPerMonitorAware = originalProcessPerMonitorAware;
            scaleHelper.InitialSystemDpi = originalInitialSystemDpi;
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
        }
    }

    [WinFormsFact]
    public void ComboBox_SimulatedDpiChangeFrom96To144_ReparentingPreservesScaledHeight()
    {
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext =
            PInvoke.SetThreadDpiAwarenessContextInternal(
                DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

        try
        {
            using Form form = new()
            {
                AutoScaleMode = AutoScaleMode.Font
            };

            using Panel panel = new()
            {
                Dock = DockStyle.Fill
            };

            using Button button = new() { Dock = DockStyle.Top };
            using ComboBox comboBox = new();

            comboBox.Items.AddRange(["Test 1", "Test 2"]);
            comboBox.Text = "Test 2";
            int clickCount = 0;
            button.Click += (_, _) =>
            {
                clickCount++;
                panel.Controls.Clear();
                panel.Controls.Add(comboBox);
            };

            form.Controls.Add(panel);
            form.Controls.Add(button);
            form.Show();
            button.PerformClick();
            Assert.Equal(1, clickCount);
            Assert.Same(panel, comboBox.Parent);

            const int initialDpi = ScaleHelper.OneHundredPercentLogicalDpi;
            const int highDpi = 144;

            // Establish the initial state at 96 DPI.
            TriggerDpiTransition(comboBox, panel, button, form, initialDpi);

            Assert.Equal(initialDpi, form.DeviceDpiInternal);
            Assert.Equal(initialDpi, panel.DeviceDpiInternal);
            Assert.Equal(initialDpi, comboBox.DeviceDpiInternal);
            Assert.Equal(comboBox.PreferredHeight, comboBox.Height);

            int heightAt96Dpi = comboBox.Height;
            uint nativeDpi = PInvoke.GetDpiForWindow(comboBox);

            // Simulate moving the form from a 96-DPI monitor to a 144-DPI monitor.
            TriggerDpiTransition(comboBox, panel, button, form, highDpi);

            Assert.Equal(highDpi, form.DeviceDpiInternal);
            Assert.Equal(highDpi, panel.DeviceDpiInternal);
            Assert.Equal(highDpi, comboBox.DeviceDpiInternal);
            Assert.Equal(nativeDpi, PInvoke.GetDpiForWindow(comboBox));

            int expectedHeightAt144Dpi = comboBox.PreferredHeight;

            Assert.True(expectedHeightAt144Dpi > heightAt96Dpi);
            Assert.Equal(expectedHeightAt144Dpi, comboBox.Height);

            button.PerformClick();

            Assert.Equal(2, clickCount);
            Assert.Same(panel, comboBox.Parent);
            Assert.True(comboBox.IsHandleCreated);
            Assert.Equal(panel.HWND, PInvoke.GetParent(comboBox));
            Assert.Equal(highDpi, comboBox.DeviceDpiInternal);
            Assert.Equal(expectedHeightAt144Dpi, comboBox.PreferredHeight);
            Assert.Equal(expectedHeightAt144Dpi, comboBox.Height);

            button.PerformClick();

            Assert.Equal(3, clickCount);
            Assert.Same(panel, comboBox.Parent);
            Assert.Equal(panel.HWND, PInvoke.GetParent(comboBox));
            Assert.Equal(expectedHeightAt144Dpi, comboBox.Height);
        }
        finally
        {
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
        }
    }

    private static void TriggerDpiTransition(
        Control control,
        Control parent,
        Control button,
        Form form,
        int newDpi)
    {
        DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, control, newDpi);
        DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, parent, newDpi);
        DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, button, newDpi);
        DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, newDpi);
        DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, parent, newDpi);
        DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, control, newDpi);
        DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, button, newDpi);
    }

    /// <summary>
    ///  Models a hosted control that scales its own bounds during DPI message processing.
    /// </summary>
    private class SubForm : Form
    {
        public new void RescaleConstantsForDpi(int deviceDpiOld, int deviceDpiNew) => base.RescaleConstantsForDpi(deviceDpiOld, deviceDpiNew);
    }
}
