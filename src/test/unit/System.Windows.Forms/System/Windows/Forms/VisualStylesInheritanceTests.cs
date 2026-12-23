// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests effective visual-styles inheritance in control hierarchies.
/// </summary>
// The tests temporarily change process-wide visual settings and an AppContext switch.
[Collection(nameof(VisualStylesInheritanceTests))]
[CollectionDefinition(nameof(VisualStylesInheritanceTests), DisableParallelization = true)]
public class VisualStylesInheritanceTests
{
    // Scenario: hosted panels and user controls inherit rendering changes without disturbing explicit colors or child layout.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Control_VisualStylesMode_HostedPanelAndUserControlFollowParent(bool createHandles)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using AppContextSwitchScope renderingScope = new(
            WinFormsAppContextSwitchNames.DataGridViewModernRendering,
            enable: false);
        using Bitmap background = new(1, 1);
        background.SetPixel(0, 0, Color.Gold);
        using ProbeControl root = new()
        {
            BackColor = Color.Beige,
            Size = new Size(400, 300),
            VisualStylesMode = VisualStylesMode.Classic
        };
        using ProbeTabControl tabs = new() { Dock = DockStyle.Fill };
        using ProbeTabPage page = new() { BackColor = Color.Beige, ForeColor = Color.DarkGreen };
        using ProbeGroupBox group = new() { Dock = DockStyle.Fill, Text = "Host" };
        using ProbeUserControl host = new() { Dock = DockStyle.Fill, ForeColor = Color.Navy };
        using ProbePanel panel = new() { Dock = DockStyle.Fill, BackgroundImage = background };
        using ProbeGrid grid = new() { Dock = DockStyle.Fill };
        root.Controls.Add(tabs);
        tabs.TabPages.Add(page);
        page.Controls.Add(group);
        group.Controls.Add(host);
        host.Controls.Add(panel);
        panel.Controls.Add(grid);

        if (createHandles)
        {
            root.CreateControl(ignoreVisible: true);
        }

        root.PerformLayout();
        group.PerformLayout();
        host.PerformLayout();
        panel.PerformLayout();
        Assert.Equal(VisualStylesMode.Classic, host.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, panel.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.Equal(Color.Beige, panel.BackColor);
        Assert.Equal(Color.Navy, panel.ForeColor);
        AssertHostedLayout(group, host, panel, grid);
        Assert.Equal(createHandles, host.IsHandleCreated);
        Assert.Equal(createHandles, panel.IsHandleCreated);
        AssertControlBackground(panel, DisplayInformation.HighContrast ? panel.BackColor : Color.Gold);
        int hostChanges = 0;
        int panelChanges = 0;
        int gridChanges = 0;
        host.VisualStylesModeChanged += (sender, e) => hostChanges++;
        panel.VisualStylesModeChanged += (sender, e) => panelChanges++;
        grid.VisualStylesModeChanged += (sender, e) => gridChanges++;

        root.VisualStylesMode = VisualStylesMode.Net11;
        Assert.Equal(VisualStylesMode.Net11, host.EffectiveMode);
        Assert.Equal(VisualStylesMode.Net11, panel.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.Equal(1, hostChanges);
        Assert.Equal(1, panelChanges);
        Assert.Equal(0, gridChanges);
        AssertHostedLayout(group, host, panel, grid);
        AssertControlBackground(panel, DisplayInformation.HighContrast ? panel.BackColor : Color.Gold);

        page.BackColor = Color.MistyRose;
        page.ForeColor = Color.DarkRed;
        Assert.Equal(Color.DarkRed, group.ForeColor);
        Assert.Equal(Color.MistyRose, panel.BackColor);
        Assert.Equal(Color.Navy, panel.ForeColor);

        if (createHandles)
        {
            host.RecreateTestHandle();
            Assert.Equal(group.Handle, (IntPtr)PInvoke.GetParent(host));
            Assert.Equal(host.Handle, (IntPtr)PInvoke.GetParent(panel));
            Assert.Equal(VisualStylesMode.Net11, host.EffectiveMode);
            Assert.Equal(VisualStylesMode.Net11, panel.EffectiveMode);
            Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
            AssertHostedLayout(group, host, panel, grid);
            AssertControlBackground(panel, DisplayInformation.HighContrast ? panel.BackColor : Color.Gold);
        }

        SystemVisualSettings normal = Application.SystemVisualSettings;
        SystemVisualSettings highContrast = WithHighContrast(normal, enabled: true);
        SetHighContrast(root, normal, highContrast);
        Assert.Equal(VisualStylesMode.Classic, host.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, panel.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.Equal(2, hostChanges);
        Assert.Equal(2, panelChanges);
        Assert.Equal(0, gridChanges);
        AssertHostedLayout(group, host, panel, grid);
        AssertControlBackground(panel, DisplayInformation.HighContrast ? panel.BackColor : Color.Gold);
        Assert.Equal(createHandles, host.IsHandleCreated);
        Assert.Equal(createHandles, panel.IsHandleCreated);
    }

    private static void AssertHostedLayout(ProbeGroupBox group, ProbeUserControl host, ProbePanel panel, ProbeGrid grid)
    {
        Assert.True(group.DisplayRectangle.Width > 0);
        Assert.True(group.DisplayRectangle.Height > 0);
        Assert.Equal(group.DisplayRectangle, host.Bounds);
        Assert.Equal(host.ClientRectangle, panel.Bounds);
        Assert.Equal(panel.ClientRectangle, grid.Bounds);
    }

    // Scenario: nested controls follow effective rendering changes while a composite and an explicit branch remain independent.
    [WinFormsTheory]
    [InlineData(false, true, 96)]
    [InlineData(false, true, 144)]
    [InlineData(false, true, 480)]
    [InlineData(false, false, 96)]
    [InlineData(true, true, 96)]
    [InlineData(true, true, 144)]
    [InlineData(true, true, 480)]
    [InlineData(true, false, 96)]
    [InlineData(true, false, 144)]
    public void Control_VisualStylesMode_NestedTreeTracksEffectiveChanges(
        bool createHandles,
        bool visible,
        int deviceDpi)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using AppContextSwitchScope renderingScope = new(
            WinFormsAppContextSwitchNames.DataGridViewModernRendering,
            enable: false);
        using Font font = new(Control.DefaultFont.FontFamily, 10f);
        using Bitmap background = CreateBackground();
        using ProbeControl root = new()
        {
            Font = font,
            Size = new Size(420, 300),
            Visible = visible,
            VisualStylesMode = VisualStylesMode.Classic
        };
        using ProbeTabControl tabs = new() { Size = new Size(400, 280) };
        using ProbeTabPage page = new()
        {
            BackColor = Color.Beige,
            ForeColor = Color.DarkGreen
        };
        using ProbeGroupBox group = new()
        {
            BackgroundImage = background,
            BackgroundImageLayout = ImageLayout.Stretch,
            FlatStyle = FlatStyle.Standard,
            Padding = Padding.Empty,
            Size = new Size(260, 160),
            Text = "Inherited caption"
        };
        using ProbeGrid grid = new() { Dock = DockStyle.Fill };
        using ProbeControl gridChild = new() { Size = new Size(20, 20) };
        using ProbeControl explicitBranch = new()
        {
            BackColor = Color.CornflowerBlue,
            Size = new Size(20, 20),
            VisualStylesMode = VisualStylesMode.Disabled
        };
        using ProbeControl explicitChild = new();
        root.Controls.Add(tabs);
        tabs.TabPages.Add(page);
        page.Controls.Add(group);
        page.Controls.Add(explicitBranch);
        group.Controls.Add(grid);
        grid.Controls.Add(gridChild);
        explicitBranch.Controls.Add(explicitChild);
        Assert.Equal(visible, root.Visible);
        Assert.Equal(visible, tabs.Visible);

        if (createHandles)
        {
            root.CreateControl();
            Assert.Equal(visible, root.IsHandleCreated);
            Assert.Equal(visible, tabs.IsHandleCreated);
            root.CreateControl(ignoreVisible: true);
            Assert.True(root.IsHandleCreated);
            Assert.True(tabs.IsHandleCreated);
            Assert.True(page.IsHandleCreated);
            Assert.True(group.IsHandleCreated);
            Assert.True(grid.IsHandleCreated);
            Assert.Equal(visible, group.Visible);
            Assert.False(PInvoke.IsWindowVisible(root));
            Assert.False(PInvoke.IsWindowVisible(group));
        }

        group.SetTestDeviceDpi(deviceDpi);
        group.PerformLayout();
        Assert.Equal(VisualStylesMode.Inherit, group.VisualStylesMode);
        Assert.Equal(VisualStylesMode.Classic, group.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, gridChild.EffectiveMode);
        Assert.Equal(VisualStylesMode.Disabled, explicitBranch.EffectiveMode);
        Assert.Equal(VisualStylesMode.Disabled, explicitChild.EffectiveMode);

        int groupChanges = 0;
        int gridChanges = 0;
        int gridChildChanges = 0;
        int explicitChanges = 0;
        int groupLayouts = 0;
        group.VisualStylesModeChanged += (sender, e) => groupChanges++;
        grid.VisualStylesModeChanged += (sender, e) => gridChanges++;
        gridChild.VisualStylesModeChanged += (sender, e) => gridChildChanges++;
        explicitBranch.VisualStylesModeChanged += (sender, e) => explicitChanges++;
        explicitChild.VisualStylesModeChanged += (sender, e) => explicitChanges++;
        group.Layout += (sender, e) => groupLayouts++;

        root.VisualStylesMode = VisualStylesMode.Net11;

        Assert.Equal(VisualStylesMode.Net11, tabs.EffectiveMode);
        Assert.Equal(VisualStylesMode.Net11, page.EffectiveMode);
        Assert.Equal(VisualStylesMode.Net11, group.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, gridChild.EffectiveMode);
        Assert.Equal(VisualStylesMode.Inherit, grid.VisualStylesMode);
        Assert.Equal(1, groupChanges);
        Assert.Equal(0, gridChanges);
        Assert.Equal(0, gridChildChanges);
        Assert.Equal(0, explicitChanges);
        Assert.True(groupLayouts > 0);
        AssertModernLayout(group, grid, font, deviceDpi);
        AssertModernImage(group);

        int layoutsAfterModern = groupLayouts;
        root.VisualStylesMode = VisualStylesMode.Latest;
        Assert.Equal(VisualStylesMode.Latest, group.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.Equal(2, groupChanges);
        Assert.Equal(0, gridChanges);
        Assert.Equal(0, gridChildChanges);
        Assert.Equal(layoutsAfterModern, groupLayouts);
        AssertModernLayout(group, grid, font, deviceDpi);

        root.VisualStylesMode = VisualStylesMode.Disabled;
        Assert.Equal(VisualStylesMode.Disabled, group.EffectiveMode);
        Assert.Equal(VisualStylesMode.Disabled, grid.EffectiveMode);
        Assert.Equal(VisualStylesMode.Disabled, gridChild.EffectiveMode);
        Assert.Equal(3, groupChanges);
        Assert.Equal(1, gridChanges);
        Assert.Equal(1, gridChildChanges);
        Assert.Equal(0, explicitChanges);
        Assert.True(groupLayouts > layoutsAfterModern);
        AssertClassicLayout(group, grid);
        AssertClassicImage(group);

        root.VisualStylesMode = VisualStylesMode.Classic;
        Assert.Equal(VisualStylesMode.Classic, group.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, gridChild.EffectiveMode);
        Assert.Equal(4, groupChanges);
        Assert.Equal(2, gridChanges);
        Assert.Equal(2, gridChildChanges);
        AssertClassicLayout(group, grid);
        AssertClassicImage(group);

        root.VisualStylesMode = VisualStylesMode.Net11;
        Assert.Equal(5, groupChanges);
        Assert.Equal(2, gridChanges);
        Assert.Equal(2, gridChildChanges);
        Assert.Equal(0, explicitChanges);
        AssertModernLayout(group, grid, font, deviceDpi);

        int currentDpi = deviceDpi;
        if (createHandles)
        {
            int tabsCreated = 0;
            int tabsDestroyed = 0;
            tabs.HandleCreated += (sender, e) => tabsCreated++;
            tabs.HandleDestroyed += (sender, e) => tabsDestroyed++;
            tabs.RecreateTestHandle();

            Assert.Equal(1, tabsCreated);
            Assert.Equal(1, tabsDestroyed);
            Assert.True(root.IsHandleCreated);
            Assert.True(tabs.IsHandleCreated);
            Assert.True(page.IsHandleCreated);
            Assert.Equal(root.Handle, (IntPtr)PInvoke.GetParent(tabs));
            Assert.Equal(tabs.Handle, (IntPtr)PInvoke.GetParent(page));

            int gridCreated = 0;
            int gridDestroyed = 0;
            grid.HandleCreated += (sender, e) => gridCreated++;
            grid.HandleDestroyed += (sender, e) => gridDestroyed++;
            grid.RecreateTestHandle();

            Assert.Equal(1, gridCreated);
            Assert.Equal(1, gridDestroyed);
            Assert.True(group.IsHandleCreated);
            Assert.True(grid.IsHandleCreated);
            Assert.Equal(group.Handle, (IntPtr)PInvoke.GetParent(grid));

            int created = 0;
            int destroyed = 0;
            group.HandleCreated += (sender, e) => created++;
            group.HandleDestroyed += (sender, e) => destroyed++;
            group.RecreateTestHandle();

            Assert.Equal(1, created);
            Assert.Equal(1, destroyed);
            Assert.True(page.IsHandleCreated);
            Assert.True(group.IsHandleCreated);
            Assert.True(grid.IsHandleCreated);
            Assert.Equal(page.Handle, (IntPtr)PInvoke.GetParent(group));
            Assert.Equal(group.Handle, (IntPtr)PInvoke.GetParent(grid));
            Assert.Equal(VisualStylesMode.Net11, group.EffectiveMode);
            Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
            Assert.Equal(0, explicitChanges);

            currentDpi = group.DeviceDpiInternal;
            group.PerformLayout();
            AssertModernLayout(group, grid, font, currentDpi);
            AssertModernImage(group);
        }

        group.BackgroundImage = null;
        Assert.Equal(Color.Beige, group.BackColor);
        Assert.Equal(Color.DarkGreen, group.ForeColor);
        AssertModernSurface(group, Color.FromArgb(236, 236, 212));

        page.BackColor = Color.MistyRose;
        Assert.Equal(Color.MistyRose, group.BackColor);
        Assert.Equal(Color.CornflowerBlue, explicitBranch.BackColor);
        AssertModernSurface(group, Color.FromArgb(246, 220, 217));
        AssertControlBackground(explicitBranch, Color.CornflowerBlue);
        using Bitmap firstCaption = PaintGroup(group);

        page.ForeColor = Color.DarkRed;
        Assert.Equal(Color.DarkRed, group.ForeColor);
        using Bitmap inheritedCaption = PaintGroup(group);
        Assert.True(CountDifferentCaptionPixels(firstCaption, inheritedCaption, group.ModernCaptionFont.Height) > 0);

        group.ForeColor = Color.DarkRed;
        using Bitmap matchingExplicitCaption = PaintGroup(group);
        Assert.Equal(0, CountDifferentCaptionPixels(inheritedCaption, matchingExplicitCaption, group.ModernCaptionFont.Height));

        group.ForeColor = Color.Navy;
        using Bitmap explicitCaption = PaintGroup(group);
        page.ForeColor = Color.DarkOrange;
        Assert.Equal(Color.Navy, group.ForeColor);
        using Bitmap unchangedCaption = PaintGroup(group);
        Assert.Equal(0, CountDifferentCaptionPixels(explicitCaption, unchangedCaption, group.ModernCaptionFont.Height));

        group.BackgroundImage = background;
        SystemVisualSettings normal = Application.SystemVisualSettings;
        SystemVisualSettings highContrast = WithHighContrast(normal, enabled: true);
        int beforeContrastLayouts = groupLayouts;
        SetHighContrast(root, normal, highContrast);
        Assert.Equal(VisualStylesMode.Classic, group.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.Equal(6, groupChanges);
        Assert.Equal(2, gridChanges);
        Assert.Equal(2, gridChildChanges);
        Assert.Equal(0, explicitChanges);
        Assert.True(groupLayouts > beforeContrastLayouts);
        AssertClassicLayout(group, grid);
        AssertClassicImage(group);

        SetHighContrast(root, highContrast, normal);
        Assert.Equal(VisualStylesMode.Net11, group.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.Equal(7, groupChanges);
        Assert.Equal(2, gridChanges);
        Assert.Equal(2, gridChildChanges);
        Assert.Equal(0, explicitChanges);
        AssertModernLayout(group, grid, font, currentDpi);
        AssertModernImage(group);

        // An oversized caption leaves no content area in either renderer.
        group.Height = 1;
        AssertModernLayout(group, grid, font, currentDpi);
        root.VisualStylesMode = VisualStylesMode.Classic;
        Assert.Equal(VisualStylesMode.Classic, group.EffectiveMode);
        Assert.Equal(8, groupChanges);
        Assert.Equal(2, gridChanges);
        AssertClassicLayout(group, grid);
        Assert.Equal(createHandles, group.IsHandleCreated);
    }

    // Scenario: live inherited rendering and layout follow DPI messages and a recreated handle's native DPI.
    [WinFormsFact]
    public void Control_VisualStylesMode_NestedTreeTracksDpiMessagesAndHandleRecreation()
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using AppContextSwitchScope renderingScope = new(
            WinFormsAppContextSwitchNames.DataGridViewModernRendering,
            enable: false);
        using IDisposable dpiScope = ScaleHelper.EnterDpiAwarenessScope(
            DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        Assert.True(
            PInvoke.GetThreadDpiAwarenessContext().IsEquivalent(
                DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2),
            "The DPI transition requires a per-monitor V2 thread context.");
        using Font font = new(Control.DefaultFont.FontFamily, 10f);
        using ProbeControl root = new()
        {
            Font = font,
            Size = new Size(420, 300),
            Visible = false,
            VisualStylesMode = VisualStylesMode.Net11
        };
        using ProbeTabControl tabs = new() { Size = new Size(400, 280) };
        using ProbeTabPage page = new();
        using ProbeGroupBox group = new()
        {
            FlatStyle = FlatStyle.Standard,
            Padding = Padding.Empty,
            Size = new Size(260, 160),
            Text = "Inherited caption"
        };
        using ProbeGrid grid = new() { Dock = DockStyle.Fill };
        using ProbeControl leaf = new();
        int setupDpi = root.DeviceDpiInternal;
        root.Controls.Add(tabs);
        tabs.TabPages.Add(page);
        page.Controls.Add(group);
        group.Controls.Add(grid);
        grid.Controls.Add(leaf);
        root.CreateControl(ignoreVisible: true);

        Control[] controls = [root, tabs, page, group, grid, leaf];
        Assert.All(controls, control => Assert.True(control.IsHandleCreated));
        Assert.False(root.Visible);
        Assert.False(group.Visible);
        Assert.False(PInvoke.IsWindowVisible(root));
        Assert.NotEqual(IntPtr.Zero, (IntPtr)PInvoke.GetParent(root));
        WINDOW_STYLE rootStyle = (WINDOW_STYLE)PInvokeCore.GetWindowLong(root, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        Assert.True((rootStyle & WINDOW_STYLE.WS_CHILD) != 0);
        int initialDpi = group.DeviceDpiInternal;
        int targetDpi = initialDpi * 3 / 2;
        float initialFontSize = font.Size * initialDpi / setupDpi;
        using Font initialFont = new(font.FontFamily, initialFontSize);
        Assert.All(controls, control => Assert.Equal(initialDpi, control.DeviceDpiInternal));
        Assert.Equal(initialFontSize, group.Font.Size, precision: 3);
        group.PerformLayout();
        AssertModernLayout(group, grid, initialFont, initialDpi);
        Font initialCaptionFont = group.ModernCaptionFont;
        int initialRescaleCount = group.RescaleCount;
        int beforeParentEvents = 0;
        int afterParentEvents = 0;
        int layouts = 0;
        int created = 0;
        int destroyed = 0;
        group.DpiChangedBeforeParent += (sender, e) => beforeParentEvents++;
        group.DpiChangedAfterParent += (sender, e) => afterParentEvents++;
        group.Layout += (sender, e) => layouts++;
        group.HandleCreated += (sender, e) => created++;
        group.HandleDestroyed += (sender, e) => destroyed++;

        // The root is a parked child HWND; these messages simulate a parent DPI change.
        SendDpiMessages(controls, targetDpi);

        Assert.All(controls, control => Assert.Equal(targetDpi, control.DeviceDpiInternal));
        Assert.Equal(initialDpi, group.OriginalDeviceDpiInternal);
        Assert.Equal(initialRescaleCount + 1, group.RescaleCount);
        Assert.Equal(initialDpi, group.LastRescaleOldDpi);
        Assert.Equal(targetDpi, group.LastRescaleNewDpi);
        Assert.Equal(1, beforeParentEvents);
        Assert.Equal(1, afterParentEvents);
        Assert.True(layouts > 0);
        Assert.Equal(0, created);
        Assert.Equal(0, destroyed);
        Assert.Equal(VisualStylesMode.Inherit, group.VisualStylesMode);
        Assert.Equal(VisualStylesMode.Net11, group.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, leaf.EffectiveMode);
        Assert.NotSame(initialCaptionFont, group.ModernCaptionFont);
        float targetFontSize = initialFontSize * targetDpi / initialDpi;
        Assert.Equal(targetFontSize, root.Font.Size, precision: 3);
        Assert.Equal(targetFontSize, group.Font.Size, precision: 3);
        using Font targetFont = new(font.FontFamily, targetFontSize);
        AssertModernLayout(group, grid, targetFont, targetDpi);

        group.RecreateTestHandle();

        Assert.Equal(1, created);
        Assert.Equal(1, destroyed);
        int nativeDpi = (int)PInvoke.GetDpiForWindow(group);
        Assert.Equal(initialDpi, nativeDpi);
        Assert.Equal(nativeDpi, group.DeviceDpiInternal);
        Assert.Equal(initialFontSize, group.Font.Size, precision: 3);
        Assert.Equal(VisualStylesMode.Net11, group.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
        Assert.True(group.IsHandleCreated);
        Assert.True(grid.IsHandleCreated);
        Assert.Equal(group.Handle, (IntPtr)PInvoke.GetParent(grid));

        // Restore the synthetic DPI change before checking layout across another recreation.
        SendDpiMessages(controls, nativeDpi);
        Assert.All(controls, control => Assert.Equal(nativeDpi, control.DeviceDpiInternal));
        Assert.Equal(initialFontSize, root.Font.Size, precision: 3);
        Assert.Equal(initialFontSize, group.Font.Size, precision: 3);
        AssertModernLayout(group, grid, initialFont, nativeDpi);

        group.RecreateTestHandle();

        Assert.Equal(2, created);
        Assert.Equal(2, destroyed);
        Assert.Equal(nativeDpi, group.DeviceDpiInternal);
        Assert.True(group.IsHandleCreated);
        Assert.True(grid.IsHandleCreated);
        Assert.Equal(group.Handle, (IntPtr)PInvoke.GetParent(grid));
        AssertModernLayout(group, grid, initialFont, nativeDpi);
    }

    // Scenario: an explicitly modern descendant stays independent when a grid coerces a different requested mode.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Control_VisualStylesMode_ExplicitChildUnderCoercedGridRemainsIndependent(bool createHandles)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using AppContextSwitchScope renderingScope = new(
            WinFormsAppContextSwitchNames.DataGridViewModernRendering,
            enable: false);
        using ProbeControl root = new() { VisualStylesMode = VisualStylesMode.Classic };
        using ProbeGrid grid = new();
        using ProbeControl child = new() { VisualStylesMode = VisualStylesMode.Net11 };
        using ProbeControl grandchild = new();
        root.Controls.Add(grid);
        grid.Controls.Add(child);
        child.Controls.Add(grandchild);
        if (createHandles)
        {
            root.CreateControl(ignoreVisible: true);
            Assert.True(child.IsHandleCreated);
            Assert.False(PInvoke.IsWindowVisible(root));
        }

        int childChanges = 0;
        int grandchildChanges = 0;
        child.VisualStylesModeChanged += (sender, e) => childChanges++;
        grandchild.VisualStylesModeChanged += (sender, e) => grandchildChanges++;

        foreach (VisualStylesMode mode in new[] { VisualStylesMode.Latest, VisualStylesMode.Disabled, VisualStylesMode.Latest })
        {
            root.VisualStylesMode = mode;

            Assert.Equal(
                mode == VisualStylesMode.Disabled ? VisualStylesMode.Disabled : VisualStylesMode.Classic,
                grid.EffectiveMode);
            Assert.Equal(VisualStylesMode.Net11, child.VisualStylesMode);
            Assert.Equal(VisualStylesMode.Net11, child.EffectiveMode);
            Assert.Equal(VisualStylesMode.Inherit, grandchild.VisualStylesMode);
            Assert.Equal(VisualStylesMode.Net11, grandchild.EffectiveMode);
            Assert.Equal(0, childChanges);
            Assert.Equal(0, grandchildChanges);
        }

        Assert.Equal(createHandles, child.IsHandleCreated);
    }

    // Scenario: reparented tabs update selected and unselected inherited pages without changing an explicit descendant.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Control_VisualStylesMode_ReparentedTabsUpdateSelectedAndUnselectedPages(
        bool createHandles,
        bool lazyUnselectedPage)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Font font = new(Control.DefaultFont.FontFamily, 10f);
        using ProbeControl firstParent = new()
        {
            Font = font,
            VisualStylesMode = VisualStylesMode.Classic
        };
        using ProbeControl secondParent = new()
        {
            Font = font,
            VisualStylesMode = VisualStylesMode.Net11
        };
        using ProbeTabControl tabs = new();
        using ProbeTabPage selectedPage = new();
        using ProbeTabPage unselectedPage = new();
        using ProbeGroupBox selectedGroup = new() { Size = new Size(200, 100) };
        using ProbeGroupBox unselectedGroup = new() { Size = new Size(200, 100) };
        using ProbeControl explicitChild = new() { VisualStylesMode = VisualStylesMode.Disabled };
        tabs.TabPages.Add(selectedPage);
        tabs.TabPages.Add(unselectedPage);
        selectedPage.Controls.Add(selectedGroup);
        unselectedPage.Controls.Add(unselectedGroup);
        unselectedGroup.Controls.Add(explicitChild);
        firstParent.Controls.Add(tabs);

        if (createHandles)
        {
            firstParent.CreateControl();
            secondParent.CreateControl();
            if (!lazyUnselectedPage)
            {
                unselectedPage.CreateControl(ignoreVisible: true);
            }

            Assert.True(selectedPage.IsHandleCreated);
            Assert.Equal(!lazyUnselectedPage, unselectedPage.IsHandleCreated);
            Assert.False(PInvoke.IsWindowVisible(firstParent));
            Assert.False(PInvoke.IsWindowVisible(secondParent));
        }

        int selectedChanges = 0;
        int unselectedChanges = 0;
        int explicitChanges = 0;
        selectedGroup.VisualStylesModeChanged += (sender, e) => selectedChanges++;
        unselectedGroup.VisualStylesModeChanged += (sender, e) => unselectedChanges++;
        explicitChild.VisualStylesModeChanged += (sender, e) => explicitChanges++;

        secondParent.Controls.Add(tabs);

        Assert.Same(secondParent, tabs.Parent);
        Assert.Equal(VisualStylesMode.Inherit, selectedPage.VisualStylesMode);
        Assert.Equal(VisualStylesMode.Inherit, unselectedPage.VisualStylesMode);
        Assert.Equal(VisualStylesMode.Net11, selectedPage.EffectiveMode);
        Assert.Equal(VisualStylesMode.Net11, unselectedPage.EffectiveMode);
        Assert.Equal(VisualStylesMode.Net11, selectedGroup.EffectiveMode);
        Assert.Equal(VisualStylesMode.Net11, unselectedGroup.EffectiveMode);
        Assert.Equal(VisualStylesMode.Disabled, explicitChild.VisualStylesMode);
        Assert.Equal(VisualStylesMode.Disabled, explicitChild.EffectiveMode);
        Assert.Equal(1, selectedChanges);
        Assert.Equal(1, unselectedChanges);
        Assert.Equal(0, explicitChanges);

        if (createHandles)
        {
            Assert.Same(selectedPage, tabs.SelectedTab);
            Assert.True(selectedPage.Visible);
            Assert.True(selectedGroup.Visible);
            Assert.False(unselectedPage.Visible);
            Assert.False(unselectedGroup.Visible);
            if (lazyUnselectedPage)
            {
                Assert.False(unselectedPage.IsHandleCreated);
            }

            tabs.SelectedTab = unselectedPage;
            Assert.True(unselectedPage.Visible);
            Assert.True(unselectedGroup.Visible);
            Assert.False(selectedPage.Visible);
            Assert.False(selectedGroup.Visible);
            Assert.True(secondParent.IsHandleCreated);
            Assert.True(tabs.IsHandleCreated);
            Assert.True(unselectedPage.IsHandleCreated);
            Assert.True(unselectedGroup.IsHandleCreated);
            Assert.Equal(secondParent.Handle, (IntPtr)PInvoke.GetParent(tabs));
            Assert.Equal(tabs.Handle, (IntPtr)PInvoke.GetParent(unselectedPage));
            Assert.Equal(unselectedPage.Handle, (IntPtr)PInvoke.GetParent(unselectedGroup));
            Assert.Equal(VisualStylesMode.Net11, unselectedGroup.EffectiveMode);
        }
        else
        {
            Assert.False(tabs.IsHandleCreated);
            Assert.False(selectedPage.IsHandleCreated);
            Assert.False(unselectedPage.IsHandleCreated);
        }
    }

    // Scenario: high-contrast transitions reach explicitly modern descendants beneath unchanged classic and disabled branches.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Control_VisualStylesMode_HighContrastTransitionsReachExplicitDescendants(bool createHandles)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using ProbeControl root = new() { VisualStylesMode = VisualStylesMode.Classic };
        using ProbeControl classicBranch = new();
        using ProbeControl disabledBranch = new() { VisualStylesMode = VisualStylesMode.Disabled };
        using ProbeControl modernUnderClassic = new() { VisualStylesMode = VisualStylesMode.Net11 };
        using ProbeControl modernUnderDisabled = new() { VisualStylesMode = VisualStylesMode.Latest };
        using ProbeControl modernUnderClassicChild = new();
        using ProbeControl modernUnderDisabledChild = new();
        root.Controls.Add(classicBranch);
        root.Controls.Add(disabledBranch);
        classicBranch.Controls.Add(modernUnderClassic);
        disabledBranch.Controls.Add(modernUnderDisabled);
        modernUnderClassic.Controls.Add(modernUnderClassicChild);
        modernUnderDisabled.Controls.Add(modernUnderDisabledChild);
        if (createHandles)
        {
            root.CreateControl(ignoreVisible: true);
            Assert.True(modernUnderClassic.IsHandleCreated);
            Assert.True(modernUnderDisabled.IsHandleCreated);
            Assert.False(PInvoke.IsWindowVisible(root));
        }

        Control[] controls =
        [
            root, classicBranch, disabledBranch, modernUnderClassic, modernUnderClassicChild,
            modernUnderDisabled, modernUnderDisabledChild
        ];
        int[] changes = new int[controls.Length];
        for (int i = 0; i < controls.Length; i++)
        {
            int index = i;
            controls[i].VisualStylesModeChanged += (sender, e) => changes[index]++;
        }

        SystemVisualSettings normal = Application.SystemVisualSettings;
        SystemVisualSettings highContrast = WithHighContrast(normal, enabled: true);
        SetHighContrast(root, normal, highContrast);

        Assert.Equal(VisualStylesMode.Classic, root.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, classicBranch.EffectiveMode);
        Assert.Equal(VisualStylesMode.Disabled, disabledBranch.EffectiveMode);
        Assert.Equal(VisualStylesMode.Net11, modernUnderClassic.VisualStylesMode);
        Assert.Equal(VisualStylesMode.Latest, modernUnderDisabled.VisualStylesMode);
        Assert.Equal(VisualStylesMode.Classic, modernUnderClassic.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, modernUnderClassicChild.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, modernUnderDisabled.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, modernUnderDisabledChild.EffectiveMode);
        Assert.Equal(new[] { 0, 0, 0, 1, 1, 1, 1 }, changes);

        SetHighContrast(root, highContrast, normal);

        Assert.Equal(VisualStylesMode.Classic, root.EffectiveMode);
        Assert.Equal(VisualStylesMode.Disabled, disabledBranch.EffectiveMode);
        Assert.Equal(VisualStylesMode.Net11, modernUnderClassic.EffectiveMode);
        Assert.Equal(VisualStylesMode.Net11, modernUnderClassicChild.EffectiveMode);
        Assert.Equal(VisualStylesMode.Latest, modernUnderDisabled.EffectiveMode);
        Assert.Equal(VisualStylesMode.Latest, modernUnderDisabledChild.EffectiveMode);
        Assert.Equal(new[] { 0, 0, 0, 2, 2, 2, 2 }, changes);
        Assert.Equal(createHandles, modernUnderClassic.IsHandleCreated);
        Assert.Equal(createHandles, modernUnderDisabled.IsHandleCreated);
    }

    private static void AssertModernLayout(ProbeGroupBox group, ProbeGrid grid, Font font, int deviceDpi)
    {
        using Font expectedCaptionFont = new(
            group.ModernCaptionFont.FontFamily,
            font.Size * ModernControlVisualStyles.GroupBoxCaptionFontScale,
            group.ModernCaptionFont.Style,
            font.Unit,
            font.GdiCharSet,
            font.GdiVerticalFont);
        Assert.Equal(expectedCaptionFont.Size, group.ModernCaptionFont.Size, 3);
        Assert.Equal(expectedCaptionFont.Height, group.ModernCaptionFont.Height);
        int top = expectedCaptionFont.Height
            + ScaleHelper.ScaleToDpi(ModernControlVisualStyles.GroupBoxCaptionGap, deviceDpi);
        Rectangle expected = new(0, top, group.ClientSize.Width, Math.Max(group.ClientSize.Height - top, 0));
        Assert.Equal(expected, group.DisplayRectangle);
        Assert.Equal(expected, grid.Bounds);
    }

    private static void AssertClassicLayout(ProbeGroupBox group, ProbeGrid grid)
    {
        int top = group.Font.Height;
        Rectangle expected = new(0, top, group.ClientSize.Width, Math.Max(group.ClientSize.Height - top, 0));
        Assert.Equal(expected, group.DisplayRectangle);
        Assert.Equal(expected, grid.Bounds);
    }

    private static void SendDpiMessages(Control[] controls, int deviceDpi)
    {
        WPARAM dpiParameter = WPARAM.MAKEWPARAM(deviceDpi, deviceDpi);
        for (int i = controls.Length - 1; i >= 0; i--)
        {
            PInvokeCore.SendMessage(controls[i], PInvokeCore.WM_DPICHANGED_BEFOREPARENT, dpiParameter);
        }

        foreach (Control control in controls)
        {
            PInvokeCore.SendMessage(control, PInvokeCore.WM_DPICHANGED_AFTERPARENT);
        }
    }

    private static void AssertModernImage(ProbeGroupBox group)
    {
        using Bitmap actual = PaintGroup(group);
        Color expected = Color.FromArgb(223, 188, 0);
        Color pixel = actual.GetPixel(actual.Width * 3 / 4, actual.Height * 3 / 4);
        Assert.Equal(expected.A, pixel.A);
        Assert.InRange((int)pixel.R, expected.R - 1, expected.R + 1);
        Assert.InRange((int)pixel.G, expected.G - 1, expected.G + 1);
        Assert.InRange((int)pixel.B, expected.B, expected.B + 1);
    }

    private static void AssertClassicImage(ProbeGroupBox group)
    {
        using Bitmap actual = PaintGroup(group);
        Color expected = DisplayInformation.HighContrast ? group.BackColor : Color.Gold;
        Assert.Equal(expected.ToArgb(), actual.GetPixel(actual.Width * 3 / 4, actual.Height * 3 / 4).ToArgb());
    }

    private static void AssertModernSurface(ProbeGroupBox group, Color expected)
    {
        using Bitmap actual = PaintGroup(group);
        Assert.Equal(expected.ToArgb(), actual.GetPixel(actual.Width * 3 / 4, actual.Height * 3 / 4).ToArgb());
    }

    private static void AssertControlBackground(Control control, Color expected)
    {
        using Bitmap bitmap = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using PaintEventArgs e = new(graphics, control.ClientRectangle);
        control.PaintBackground(e, control.ClientRectangle);
        Assert.Equal(expected.ToArgb(), bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2).ToArgb());
    }

    private static Bitmap PaintGroup(ProbeGroupBox group)
    {
        Bitmap bitmap = new(group.Width, group.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using PaintEventArgs e = new(graphics, group.ClientRectangle);
        group.PaintBackground(e, group.ClientRectangle);
        group.PaintForTest(e);
        return bitmap;
    }

    private static Bitmap CreateBackground()
    {
        Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.FillRectangle(Brushes.Red, 0, 0, 10, 10);
        graphics.FillRectangle(Brushes.Blue, 10, 0, 10, 10);
        graphics.FillRectangle(Brushes.Green, 0, 10, 10, 10);
        graphics.FillRectangle(Brushes.Gold, 10, 10, 10, 10);
        return bitmap;
    }

    private static int CountDifferentCaptionPixels(Bitmap first, Bitmap second, int captionHeight)
    {
        int count = 0;
        for (int y = 0; y < Math.Min(captionHeight, first.Height); y++)
        {
            for (int x = 0; x < first.Width; x++)
            {
                if (first.GetPixel(x, y).ToArgb() != second.GetPixel(x, y).ToArgb())
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static SystemVisualSettings WithHighContrast(SystemVisualSettings settings, bool enabled)
        => new(
            settings.AccentColor,
            settings.TextScaleFactor,
            enabled,
            settings.ClientAreaAnimationEnabled,
            settings.KeyboardCuesVisible,
            settings.FocusBorderMetrics);

    private static void SetHighContrast(ProbeControl root, SystemVisualSettings oldSettings, SystemVisualSettings newSettings)
    {
        SystemVisualSettingsTracker.ResetForTesting(newSettings);
        root.RaiseSystemVisualSettingsChanged(
            new SystemVisualSettingsChangedEventArgs(
                oldSettings,
                newSettings,
                SystemVisualSettingsCategories.HighContrast));
    }

    /// <summary>
    ///  Exposes effective mode and system-setting notifications for a control tree.
    /// </summary>
    private sealed class ProbeControl : Control
    {
        public VisualStylesMode EffectiveMode => EffectiveVisualStylesMode;

        public void RaiseSystemVisualSettingsChanged(SystemVisualSettingsChangedEventArgs e)
            => OnSystemVisualSettingsChanged(e);
    }

    /// <summary>
    ///  Exposes the effective mode of a tab control.
    /// </summary>
    private sealed class ProbeTabControl : TabControl
    {
        public VisualStylesMode EffectiveMode => EffectiveVisualStylesMode;

        public void RecreateTestHandle() => RecreateHandle();
    }

    /// <summary>
    ///  Exposes the effective mode of a tab page.
    /// </summary>
    private sealed class ProbeTabPage : TabPage
    {
        public VisualStylesMode EffectiveMode => EffectiveVisualStylesMode;
    }

    /// <summary>
    ///  Exposes the effective mode and handle recreation of a hosted user control.
    /// </summary>
    private sealed class ProbeUserControl : UserControl
    {
        public VisualStylesMode EffectiveMode => EffectiveVisualStylesMode;

        public void RecreateTestHandle() => RecreateHandle();
    }

    /// <summary>
    ///  Exposes the effective mode of a hosted panel.
    /// </summary>
    private sealed class ProbePanel : Panel
    {
        public VisualStylesMode EffectiveMode => EffectiveVisualStylesMode;
    }

    /// <summary>
    ///  Exposes rendering and handle operations for a group box.
    /// </summary>
    private sealed class ProbeGroupBox : GroupBox
    {
        public VisualStylesMode EffectiveMode => EffectiveVisualStylesMode;

        public Font ModernCaptionFont => (Font)this.TestAccessor.Dynamic.ModernCaptionFont;

        public int RescaleCount { get; private set; }

        public int LastRescaleOldDpi { get; private set; }

        public int LastRescaleNewDpi { get; private set; }

        public void SetTestDeviceDpi(int deviceDpi) => DeviceDpiInternal = deviceDpi;

        public void RecreateTestHandle() => RecreateHandle();

        public void PaintForTest(PaintEventArgs e) => OnPaint(e);

        protected override void RescaleConstantsForDpi(int deviceDpiOld, int deviceDpiNew)
        {
            RescaleCount++;
            LastRescaleOldDpi = deviceDpiOld;
            LastRescaleNewDpi = deviceDpiNew;
            base.RescaleConstantsForDpi(deviceDpiOld, deviceDpiNew);
        }
    }

    /// <summary>
    ///  Exposes the effective mode of a data grid.
    /// </summary>
    private sealed class ProbeGrid : DataGridView
    {
        public VisualStylesMode EffectiveMode => EffectiveVisualStylesMode;

        public void RecreateTestHandle() => RecreateHandle();
    }
}
