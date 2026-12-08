// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms.Primitives;
using System.Windows.Forms.Rendering.Button;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the opt-in rendering switches for composite controls.
/// </summary>
[Collection("Sequential")]
public class CompositeRenderingSwitchTests
{
    // Scenario: Each switch defaults to off and caches its own first value for the process.
    [Theory]
    [InlineData("unset", "unset")]
    [InlineData("unset", "false")]
    [InlineData("unset", "true")]
    [InlineData("false", "unset")]
    [InlineData("false", "false")]
    [InlineData("false", "true")]
    [InlineData("true", "unset")]
    [InlineData("true", "false")]
    [InlineData("true", "true")]
    public void CompositeRenderingSwitches_CacheIndependentValues(
        string toolStripSetting,
        string gridSetting)
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke((toolStripValue, gridValue) =>
        {
            string toolStripSwitch = WinFormsAppContextSwitchNames.ToolStripModernRendering;
            string gridSwitch = WinFormsAppContextSwitchNames.DataGridViewModernRendering;
            Assert.False(AppContext.TryGetSwitch(toolStripSwitch, out _));
            Assert.False(AppContext.TryGetSwitch(gridSwitch, out _));

            // The test host normally disables caching; restore normal application behavior in this child only.
            AppContext.SetSwitch(AppContextSwitchNames.LocalAppContext_DisableCaching, false);
            if (toolStripValue is not "unset")
            {
                AppContext.SetSwitch(toolStripSwitch, bool.Parse(toolStripValue));
            }

            if (gridValue is not "unset")
            {
                AppContext.SetSwitch(gridSwitch, bool.Parse(gridValue));
            }

            bool expectedToolStrip = toolStripValue is "true";
            bool expectedGrid = gridValue is "true";
            Assert.Equal(expectedToolStrip, LocalAppContextSwitches.ToolStripModernRendering);
            Assert.Equal(expectedGrid, LocalAppContextSwitches.DataGridViewModernRendering);
            AssertHandlelessCompositeModes(expectedToolStrip, expectedGrid);

            AppContext.SetSwitch(toolStripSwitch, !expectedToolStrip);
            AppContext.SetSwitch(gridSwitch, !expectedGrid);
            Assert.True(AppContext.TryGetSwitch(toolStripSwitch, out bool changedToolStrip));
            Assert.True(AppContext.TryGetSwitch(gridSwitch, out bool changedGrid));
            Assert.Equal(!expectedToolStrip, changedToolStrip);
            Assert.Equal(!expectedGrid, changedGrid);
            Assert.Equal(expectedToolStrip, LocalAppContextSwitches.ToolStripModernRendering);
            Assert.Equal(expectedGrid, LocalAppContextSwitches.DataGridViewModernRendering);
            AssertHandlelessCompositeModes(expectedToolStrip, expectedGrid);
        }, toolStripSetting, gridSetting);

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    // Scenario: Each composite inherits modern styles only when its own switch is enabled, before and after handle creation.
    [WinFormsTheory]
    [InlineData(VisualStylesMode.Net11, false, false)]
    [InlineData(VisualStylesMode.Net11, false, true)]
    [InlineData(VisualStylesMode.Net11, true, false)]
    [InlineData(VisualStylesMode.Net11, true, true)]
    [InlineData(VisualStylesMode.Latest, false, false)]
    [InlineData(VisualStylesMode.Latest, false, true)]
    [InlineData(VisualStylesMode.Latest, true, false)]
    [InlineData(VisualStylesMode.Latest, true, true)]
    public void CompositeControls_InheritModesAccordingToIndependentSwitches(
        VisualStylesMode modernMode,
        bool toolStripEnabled,
        bool gridEnabled)
    {
        using AppContextSwitchScope toolStripSwitch = new(
            WinFormsAppContextSwitchNames.ToolStripModernRendering,
            toolStripEnabled);
        using AppContextSwitchScope gridSwitch = new(
            WinFormsAppContextSwitchNames.DataGridViewModernRendering,
            gridEnabled);
        using SystemVisualSettingsTestScope settings = new(clientAreaAnimationEnabled: false);
        using Control parent = new() { VisualStylesMode = VisualStylesMode.Classic };
        using SubToolStrip toolStrip = new();
        using SubMenuStrip menuStrip = new();
        using SubDataGridView grid = new();
        parent.Controls.AddRange([toolStrip, menuStrip, grid]);

        int toolStripChanges = 0;
        int menuStripChanges = 0;
        int gridChanges = 0;
        toolStrip.VisualStylesModeChanged += (_, _) => toolStripChanges++;
        menuStrip.VisualStylesModeChanged += (_, _) => menuStripChanges++;
        grid.VisualStylesModeChanged += (_, _) => gridChanges++;

        parent.VisualStylesMode = modernMode;

        VisualStylesMode expectedStrip = toolStripEnabled ? modernMode : VisualStylesMode.Classic;
        VisualStylesMode expectedGrid = gridEnabled ? modernMode : VisualStylesMode.Classic;
        Assert.Equal(VisualStylesMode.Inherit, toolStrip.VisualStylesMode);
        Assert.Equal(VisualStylesMode.Inherit, menuStrip.VisualStylesMode);
        Assert.Equal(VisualStylesMode.Inherit, grid.VisualStylesMode);
        Assert.Equal(expectedStrip, toolStrip.EffectiveMode);
        Assert.Equal(expectedStrip, menuStrip.EffectiveMode);
        Assert.Equal(expectedGrid, grid.EffectiveMode);
        Assert.Equal(toolStripEnabled ? 1 : 0, toolStripChanges);
        Assert.Equal(toolStripEnabled ? 1 : 0, menuStripChanges);
        Assert.Equal(gridEnabled ? 1 : 0, gridChanges);
        Assert.False(parent.IsHandleCreated);
        Assert.False(toolStrip.IsHandleCreated);
        Assert.False(menuStrip.IsHandleCreated);
        Assert.False(grid.IsHandleCreated);

        _ = parent.Handle;
        _ = toolStrip.Handle;
        _ = menuStrip.Handle;
        _ = grid.Handle;

        parent.VisualStylesMode = VisualStylesMode.Disabled;
        // Repeating the same mode must not raise another change event.
        parent.VisualStylesMode = VisualStylesMode.Disabled;
        Assert.Equal(VisualStylesMode.Disabled, toolStrip.EffectiveMode);
        Assert.Equal(VisualStylesMode.Disabled, menuStrip.EffectiveMode);
        Assert.Equal(VisualStylesMode.Disabled, grid.EffectiveMode);
        Assert.Equal(toolStripEnabled ? 2 : 1, toolStripChanges);
        Assert.Equal(toolStripEnabled ? 2 : 1, menuStripChanges);
        Assert.Equal(gridEnabled ? 2 : 1, gridChanges);

        parent.VisualStylesMode = modernMode;
        Assert.Equal(expectedStrip, toolStrip.EffectiveMode);
        Assert.Equal(expectedStrip, menuStrip.EffectiveMode);
        Assert.Equal(expectedGrid, grid.EffectiveMode);
        Assert.Equal(toolStripEnabled ? 3 : 2, toolStripChanges);
        Assert.Equal(toolStripEnabled ? 3 : 2, menuStripChanges);
        Assert.Equal(gridEnabled ? 3 : 2, gridChanges);
        Assert.True(toolStrip.IsHandleCreated);
        Assert.True(menuStrip.IsHandleCreated);
        Assert.True(grid.IsHandleCreated);

        toolStrip.VisualStylesMode = VisualStylesMode.Disabled;
        menuStrip.VisualStylesMode = VisualStylesMode.Classic;
        grid.VisualStylesMode = VisualStylesMode.Disabled;
        parent.VisualStylesMode = VisualStylesMode.Classic;
        parent.VisualStylesMode = modernMode;
        Assert.Equal(VisualStylesMode.Disabled, toolStrip.EffectiveMode);
        Assert.Equal(VisualStylesMode.Classic, menuStrip.EffectiveMode);
        Assert.Equal(VisualStylesMode.Disabled, grid.EffectiveMode);

        toolStrip.VisualStylesMode = VisualStylesMode.Inherit;
        menuStrip.VisualStylesMode = VisualStylesMode.Inherit;
        grid.VisualStylesMode = VisualStylesMode.Inherit;
        Assert.Equal(expectedStrip, toolStrip.EffectiveMode);
        Assert.Equal(expectedStrip, menuStrip.EffectiveMode);
        Assert.Equal(expectedGrid, grid.EffectiveMode);
    }

    // Scenario: Hosted and grid editing ComboBoxes inherit the renderer allowed by their composite, unless explicitly overridden.
    [WinFormsTheory]
    [InlineData(VisualStylesMode.Net11, false, false)]
    [InlineData(VisualStylesMode.Net11, false, true)]
    [InlineData(VisualStylesMode.Net11, true, false)]
    [InlineData(VisualStylesMode.Net11, true, true)]
    [InlineData(VisualStylesMode.Latest, false, false)]
    [InlineData(VisualStylesMode.Latest, false, true)]
    [InlineData(VisualStylesMode.Latest, true, false)]
    [InlineData(VisualStylesMode.Latest, true, true)]
    public void CompositeControls_HostedComboBoxesUseAllowedRenderer(
        VisualStylesMode modernMode,
        bool toolStripEnabled,
        bool gridEnabled)
    {
        using AppContextSwitchScope toolStripSwitch = new(
            WinFormsAppContextSwitchNames.ToolStripModernRendering,
            toolStripEnabled);
        using AppContextSwitchScope gridSwitch = new(
            WinFormsAppContextSwitchNames.DataGridViewModernRendering,
            gridEnabled);
        using SystemVisualSettingsTestScope settings = new(clientAreaAnimationEnabled: false);
        using Panel parent = new() { VisualStylesMode = modernMode, Size = new Size(400, 300) };
        using ToolStrip toolStrip = new()
        {
            AutoSize = false,
            Dock = DockStyle.None,
            RenderMode = ToolStripRenderMode.Professional,
            Size = new Size(200, 30)
        };
        using MenuStrip menuStrip = new()
        {
            AutoSize = false,
            Dock = DockStyle.None,
            RenderMode = ToolStripRenderMode.Professional,
            Size = new Size(200, 30)
        };
        using DataGridView grid = new() { Dock = DockStyle.None, Size = new Size(200, 150) };
        using ToolStripComboBox toolStripItem = new() { AutoSize = false, Size = new Size(120, 25) };
        using ToolStripComboBox menuStripItem = new() { AutoSize = false, Size = new Size(120, 25) };
        parent.Controls.AddRange([toolStrip, menuStrip, grid]);
        toolStrip.Items.Add(toolStripItem);
        menuStrip.Items.Add(menuStripItem);
        toolStrip.PerformLayout();
        menuStrip.PerformLayout();
        Assert.Same(toolStrip, toolStripItem.ComboBox.Parent);
        Assert.Same(menuStrip, menuStripItem.ComboBox.Parent);

        grid.Columns.Add(new DataGridViewComboBoxColumn { AutoComplete = false, FlatStyle = FlatStyle.Popup });
        grid.Rows.Add();
        _ = parent.Handle;
        _ = toolStrip.Handle;
        _ = menuStrip.Handle;
        _ = grid.Handle;
        _ = toolStripItem.ComboBox.Handle;
        _ = menuStripItem.ComboBox.Handle;
        grid.CurrentCell = grid.Rows[0].Cells[0];
        Assert.True(grid.BeginEdit(selectAll: false));
        Control? editingControl = grid.EditingControl;
        bool editEnded;
        try
        {
            DataGridViewComboBoxEditingControl editor =
                Assert.IsType<DataGridViewComboBoxEditingControl>(editingControl);
            Assert.Same(grid.EditingPanel, editor.Parent);
            Assert.Same(grid, grid.EditingPanel.Parent);
            Assert.True(editor.IsHandleCreated);

            VisualStylesMode expectedStrip = toolStripEnabled ? modernMode : VisualStylesMode.Classic;
            VisualStylesMode expectedGrid = gridEnabled ? modernMode : VisualStylesMode.Classic;
            AssertComboRenderer(toolStripItem.ComboBox, expectedStrip);
            AssertComboRenderer(menuStripItem.ComboBox, expectedStrip);
            AssertComboRenderer(editor, expectedGrid);

            toolStrip.VisualStylesMode = VisualStylesMode.Disabled;
            menuStrip.VisualStylesMode = VisualStylesMode.Disabled;
            grid.VisualStylesMode = VisualStylesMode.Disabled;
            AssertComboRenderer(toolStripItem.ComboBox, VisualStylesMode.Disabled);
            AssertComboRenderer(menuStripItem.ComboBox, VisualStylesMode.Disabled);
            AssertComboRenderer(editor, VisualStylesMode.Disabled);

            toolStrip.VisualStylesMode = VisualStylesMode.Inherit;
            menuStrip.VisualStylesMode = VisualStylesMode.Inherit;
            grid.VisualStylesMode = VisualStylesMode.Inherit;
            AssertComboRenderer(toolStripItem.ComboBox, expectedStrip);
            AssertComboRenderer(menuStripItem.ComboBox, expectedStrip);
            AssertComboRenderer(editor, expectedGrid);

            toolStripItem.ComboBox.VisualStylesMode = modernMode;
            menuStripItem.ComboBox.VisualStylesMode = modernMode;
            editor.VisualStylesMode = modernMode;
            AssertComboRenderer(toolStripItem.ComboBox, modernMode);
            AssertComboRenderer(menuStripItem.ComboBox, modernMode);
            AssertComboRenderer(editor, modernMode);

            parent.VisualStylesMode = VisualStylesMode.Classic;
            Assert.Equal(modernMode, toolStripItem.ComboBox.VisualStylesMode);
            Assert.Equal(modernMode, menuStripItem.ComboBox.VisualStylesMode);
            Assert.Equal(modernMode, editor.VisualStylesMode);
            AssertComboRenderer(toolStripItem.ComboBox, modernMode);
            AssertComboRenderer(menuStripItem.ComboBox, modernMode);
            AssertComboRenderer(editor, modernMode);

            parent.VisualStylesMode = modernMode;
            // A matching local mode returns to inheritance when its parent is coerced.
            Assert.Equal(toolStripEnabled ? modernMode : VisualStylesMode.Inherit, toolStripItem.ComboBox.VisualStylesMode);
            Assert.Equal(toolStripEnabled ? modernMode : VisualStylesMode.Inherit, menuStripItem.ComboBox.VisualStylesMode);
            Assert.Equal(gridEnabled ? modernMode : VisualStylesMode.Inherit, editor.VisualStylesMode);
            AssertComboRenderer(toolStripItem.ComboBox, expectedStrip);
            AssertComboRenderer(menuStripItem.ComboBox, expectedStrip);
            AssertComboRenderer(editor, expectedGrid);

            toolStripItem.ComboBox.VisualStylesMode = VisualStylesMode.Inherit;
            menuStripItem.ComboBox.VisualStylesMode = VisualStylesMode.Inherit;
            editor.VisualStylesMode = VisualStylesMode.Inherit;
            AssertComboRenderer(toolStripItem.ComboBox, expectedStrip);
            AssertComboRenderer(menuStripItem.ComboBox, expectedStrip);
            AssertComboRenderer(editor, expectedGrid);

            toolStripItem.ComboBox.FlatStyle = FlatStyle.System;
            menuStripItem.ComboBox.FlatStyle = FlatStyle.System;
            editor.FlatStyle = FlatStyle.System;
            Assert.False((bool)toolStripItem.ComboBox.TestAccessor.Dynamic.UsesComboAdapter);
            Assert.False((bool)menuStripItem.ComboBox.TestAccessor.Dynamic.UsesComboAdapter);
            Assert.False((bool)editor.TestAccessor.Dynamic.UsesComboAdapter);
        }
        finally
        {
            editEnded = grid.EndEdit();
        }

        Assert.True(editEnded);
    }

    // Scenario: High-contrast changes clamp each composite and its hosted ComboBox to Classic and restore only opted-in styles.
    [WinFormsTheory]
    [InlineData(VisualStylesMode.Net11, false, false)]
    [InlineData(VisualStylesMode.Net11, false, true)]
    [InlineData(VisualStylesMode.Net11, true, false)]
    [InlineData(VisualStylesMode.Net11, true, true)]
    [InlineData(VisualStylesMode.Latest, false, false)]
    [InlineData(VisualStylesMode.Latest, false, true)]
    [InlineData(VisualStylesMode.Latest, true, false)]
    [InlineData(VisualStylesMode.Latest, true, true)]
    public void CompositeControls_IndependentSwitchesRespectHighContrast(
        VisualStylesMode modernMode,
        bool toolStripEnabled,
        bool gridEnabled)
    {
        using AppContextSwitchScope toolStripSwitch = new(
            WinFormsAppContextSwitchNames.ToolStripModernRendering,
            toolStripEnabled);
        using AppContextSwitchScope gridSwitch = new(
            WinFormsAppContextSwitchNames.DataGridViewModernRendering,
            gridEnabled);
        using SystemVisualSettingsTestScope settings = new(clientAreaAnimationEnabled: false);
        using SubControl parent = new() { VisualStylesMode = modernMode, Size = new Size(400, 300) };
        using SubToolStrip toolStrip = new()
        {
            AutoSize = false,
            Dock = DockStyle.None,
            RenderMode = ToolStripRenderMode.Professional,
            Size = new Size(200, 30)
        };
        using SubMenuStrip menuStrip = new()
        {
            AutoSize = false,
            Dock = DockStyle.None,
            RenderMode = ToolStripRenderMode.Professional,
            Size = new Size(200, 30)
        };
        using SubDataGridView grid = new() { Dock = DockStyle.None, Size = new Size(200, 150) };
        using ToolStripComboBox toolStripItem = new() { AutoSize = false, Size = new Size(120, 25) };
        using ToolStripComboBox menuStripItem = new() { AutoSize = false, Size = new Size(120, 25) };
        parent.Controls.AddRange([toolStrip, menuStrip, grid]);
        toolStrip.Items.Add(toolStripItem);
        menuStrip.Items.Add(menuStripItem);
        toolStrip.PerformLayout();
        menuStrip.PerformLayout();
        Assert.Same(toolStrip, toolStripItem.ComboBox.Parent);
        Assert.Same(menuStrip, menuStripItem.ComboBox.Parent);
        grid.Columns.Add(new DataGridViewComboBoxColumn { AutoComplete = false, FlatStyle = FlatStyle.Popup });
        grid.Rows.Add();
        _ = parent.Handle;
        _ = toolStrip.Handle;
        _ = menuStrip.Handle;
        _ = grid.Handle;
        _ = toolStripItem.ComboBox.Handle;
        _ = menuStripItem.ComboBox.Handle;
        grid.CurrentCell = grid.Rows[0].Cells[0];
        Assert.True(grid.BeginEdit(selectAll: false));
        Control? editingControl = grid.EditingControl;
        bool editEnded;
        try
        {
            DataGridViewComboBoxEditingControl editor =
                Assert.IsType<DataGridViewComboBoxEditingControl>(editingControl);
            Assert.Same(grid.EditingPanel, editor.Parent);
            Assert.Same(grid, grid.EditingPanel.Parent);
            Assert.True(editor.IsHandleCreated);

            int toolStripChanges = 0;
            int menuStripChanges = 0;
            int gridChanges = 0;
            int toolStripComboChanges = 0;
            int menuStripComboChanges = 0;
            int editorChanges = 0;
            toolStrip.VisualStylesModeChanged += (_, _) => toolStripChanges++;
            menuStrip.VisualStylesModeChanged += (_, _) => menuStripChanges++;
            grid.VisualStylesModeChanged += (_, _) => gridChanges++;
            toolStripItem.ComboBox.VisualStylesModeChanged += (_, _) => toolStripComboChanges++;
            menuStripItem.ComboBox.VisualStylesModeChanged += (_, _) => menuStripComboChanges++;
            editor.VisualStylesModeChanged += (_, _) => editorChanges++;
            VisualStylesMode expectedStrip = toolStripEnabled ? modernMode : VisualStylesMode.Classic;
            VisualStylesMode expectedGrid = gridEnabled ? modernMode : VisualStylesMode.Classic;
            Assert.Equal(expectedStrip, toolStrip.EffectiveMode);
            Assert.Equal(expectedStrip, menuStrip.EffectiveMode);
            Assert.Equal(expectedGrid, grid.EffectiveMode);
            AssertComboMode(toolStripItem.ComboBox, expectedStrip);
            AssertComboMode(menuStripItem.ComboBox, expectedStrip);
            AssertComboMode(editor, expectedGrid);

            SystemVisualSettings initial = Application.SystemVisualSettings;
            SystemVisualSettings highContrast = new(
                initial.AccentColor,
                initial.TextScaleFactor,
                highContrastEnabled: true,
                initial.ClientAreaAnimationEnabled,
                initial.KeyboardCuesVisible,
                initial.FocusBorderMetrics);
            // Change the managed snapshot without changing the OS high-contrast setting.
            SystemVisualSettingsTracker.ResetForTesting(highContrast);
            parent.RaiseSystemVisualSettingsChanged(
                new SystemVisualSettingsChangedEventArgs(initial, highContrast, SystemVisualSettingsCategories.HighContrast));

            Assert.Equal(VisualStylesMode.Classic, toolStrip.EffectiveMode);
            Assert.Equal(VisualStylesMode.Classic, menuStrip.EffectiveMode);
            Assert.Equal(VisualStylesMode.Classic, grid.EffectiveMode);
            AssertComboMode(toolStripItem.ComboBox, VisualStylesMode.Classic);
            AssertComboMode(menuStripItem.ComboBox, VisualStylesMode.Classic);
            AssertComboMode(editor, VisualStylesMode.Classic);
            Assert.Equal(toolStripEnabled ? 1 : 0, toolStripChanges);
            Assert.Equal(toolStripEnabled ? 1 : 0, menuStripChanges);
            Assert.Equal(gridEnabled ? 1 : 0, gridChanges);
            Assert.Equal(toolStripEnabled ? 1 : 0, toolStripComboChanges);
            Assert.Equal(toolStripEnabled ? 1 : 0, menuStripComboChanges);
            Assert.Equal(gridEnabled ? 1 : 0, editorChanges);
            Assert.True(toolStripItem.ComboBox.IsHandleCreated);
            Assert.True(menuStripItem.ComboBox.IsHandleCreated);
            Assert.True(editor.IsHandleCreated);
            Assert.Same(editor, grid.EditingControl);
            AssertComboRenderer(toolStripItem.ComboBox, VisualStylesMode.Classic);
            AssertComboRenderer(menuStripItem.ComboBox, VisualStylesMode.Classic);
            AssertComboRenderer(editor, VisualStylesMode.Classic);

            foreach (ComboBox comboBox in new[] { toolStripItem.ComboBox, menuStripItem.ComboBox, editor })
            {
                comboBox.VisualStylesMode = modernMode;
                Assert.Equal(modernMode, comboBox.VisualStylesMode);
                AssertComboMode(comboBox, VisualStylesMode.Classic);
                comboBox.VisualStylesMode = VisualStylesMode.Inherit;
                AssertComboMode(comboBox, VisualStylesMode.Classic);
            }

            SystemVisualSettingsTracker.ResetForTesting(initial);
            parent.RaiseSystemVisualSettingsChanged(
                new SystemVisualSettingsChangedEventArgs(highContrast, initial, SystemVisualSettingsCategories.HighContrast));
            Assert.Equal(expectedStrip, toolStrip.EffectiveMode);
            Assert.Equal(expectedStrip, menuStrip.EffectiveMode);
            Assert.Equal(expectedGrid, grid.EffectiveMode);
            AssertComboMode(toolStripItem.ComboBox, expectedStrip);
            AssertComboMode(menuStripItem.ComboBox, expectedStrip);
            AssertComboMode(editor, expectedGrid);
            Assert.Equal(toolStripEnabled ? 2 : 0, toolStripChanges);
            Assert.Equal(toolStripEnabled ? 2 : 0, menuStripChanges);
            Assert.Equal(gridEnabled ? 2 : 0, gridChanges);
            Assert.Equal(toolStripEnabled ? 2 : 0, toolStripComboChanges);
            Assert.Equal(toolStripEnabled ? 2 : 0, menuStripComboChanges);
            Assert.Equal(gridEnabled ? 2 : 0, editorChanges);
            Assert.True(toolStripItem.ComboBox.IsHandleCreated);
            Assert.True(menuStripItem.ComboBox.IsHandleCreated);
            Assert.True(editor.IsHandleCreated);
            Assert.Same(editor, grid.EditingControl);
            AssertComboRenderer(toolStripItem.ComboBox, expectedStrip);
            AssertComboRenderer(menuStripItem.ComboBox, expectedStrip);
            AssertComboRenderer(editor, expectedGrid);

            parent.VisualStylesMode = VisualStylesMode.Disabled;
            SystemVisualSettingsTracker.ResetForTesting(highContrast);
            parent.RaiseSystemVisualSettingsChanged(
                new SystemVisualSettingsChangedEventArgs(initial, highContrast, SystemVisualSettingsCategories.HighContrast));
            Assert.Equal(VisualStylesMode.Disabled, toolStrip.EffectiveMode);
            Assert.Equal(VisualStylesMode.Disabled, menuStrip.EffectiveMode);
            Assert.Equal(VisualStylesMode.Disabled, grid.EffectiveMode);
            AssertComboMode(toolStripItem.ComboBox, VisualStylesMode.Disabled);
            AssertComboMode(menuStripItem.ComboBox, VisualStylesMode.Disabled);
            AssertComboMode(editor, VisualStylesMode.Disabled);
            Assert.Equal(toolStripEnabled ? 3 : 1, toolStripChanges);
            Assert.Equal(toolStripEnabled ? 3 : 1, menuStripChanges);
            Assert.Equal(gridEnabled ? 3 : 1, gridChanges);
            Assert.Equal(toolStripEnabled ? 3 : 1, toolStripComboChanges);
            Assert.Equal(toolStripEnabled ? 3 : 1, menuStripComboChanges);
            Assert.Equal(gridEnabled ? 3 : 1, editorChanges);
            Assert.True(toolStripItem.ComboBox.IsHandleCreated);
            Assert.True(menuStripItem.ComboBox.IsHandleCreated);
            Assert.True(editor.IsHandleCreated);
            Assert.Same(editor, grid.EditingControl);
            AssertComboRenderer(toolStripItem.ComboBox, VisualStylesMode.Disabled);
            AssertComboRenderer(menuStripItem.ComboBox, VisualStylesMode.Disabled);
            AssertComboRenderer(editor, VisualStylesMode.Disabled);

            SystemVisualSettingsTracker.ResetForTesting(initial);
            parent.RaiseSystemVisualSettingsChanged(
                new SystemVisualSettingsChangedEventArgs(highContrast, initial, SystemVisualSettingsCategories.HighContrast));
            parent.VisualStylesMode = modernMode;
            ComboBox[] explicitOverrides = [toolStripItem.ComboBox, menuStripItem.ComboBox, editor];
            foreach (ComboBox comboBox in explicitOverrides)
            {
                comboBox.VisualStylesMode = modernMode;
                Assert.Equal(modernMode, comboBox.VisualStylesMode);
                AssertComboMode(comboBox, modernMode);
            }

            int toolStripComboChangesBeforeContrast = toolStripComboChanges;
            int menuStripComboChangesBeforeContrast = menuStripComboChanges;
            int editorChangesBeforeContrast = editorChanges;
            SystemVisualSettingsTracker.ResetForTesting(highContrast);
            parent.RaiseSystemVisualSettingsChanged(
                new SystemVisualSettingsChangedEventArgs(initial, highContrast, SystemVisualSettingsCategories.HighContrast));
            foreach (ComboBox comboBox in explicitOverrides)
            {
                Assert.Equal(modernMode, comboBox.VisualStylesMode);
                AssertComboMode(comboBox, VisualStylesMode.Classic);
                AssertComboRenderer(comboBox, VisualStylesMode.Classic);
            }

            Assert.Equal(toolStripComboChangesBeforeContrast + 1, toolStripComboChanges);
            Assert.Equal(menuStripComboChangesBeforeContrast + 1, menuStripComboChanges);
            Assert.Equal(editorChangesBeforeContrast + 1, editorChanges);
            Assert.Same(editor, grid.EditingControl);
            SystemVisualSettingsTracker.ResetForTesting(initial);
            parent.RaiseSystemVisualSettingsChanged(
                new SystemVisualSettingsChangedEventArgs(highContrast, initial, SystemVisualSettingsCategories.HighContrast));
            foreach (ComboBox comboBox in explicitOverrides)
            {
                Assert.Equal(modernMode, comboBox.VisualStylesMode);
                AssertComboMode(comboBox, modernMode);
                AssertComboRenderer(comboBox, modernMode);
            }

            Assert.Equal(toolStripComboChangesBeforeContrast + 2, toolStripComboChanges);
            Assert.Equal(menuStripComboChangesBeforeContrast + 2, menuStripComboChanges);
            Assert.Equal(editorChangesBeforeContrast + 2, editorChanges);
            Assert.Same(editor, grid.EditingControl);
        }
        finally
        {
            editEnded = grid.EndEdit();
        }

        Assert.True(editEnded);
    }

    private static void AssertHandlelessCompositeModes(bool toolStripEnabled, bool gridEnabled)
    {
        using SystemVisualSettingsTestScope settings = new(clientAreaAnimationEnabled: false);
        using SubToolStrip toolStrip = new() { VisualStylesMode = VisualStylesMode.Net11 };
        using SubMenuStrip menuStrip = new() { VisualStylesMode = VisualStylesMode.Net11 };
        using SubDataGridView grid = new() { VisualStylesMode = VisualStylesMode.Net11 };
        VisualStylesMode expectedStrip = toolStripEnabled ? VisualStylesMode.Net11 : VisualStylesMode.Classic;
        VisualStylesMode expectedGrid = gridEnabled ? VisualStylesMode.Net11 : VisualStylesMode.Classic;

        Assert.Equal(expectedStrip, toolStrip.EffectiveMode);
        Assert.Equal(expectedStrip, menuStrip.EffectiveMode);
        Assert.Equal(expectedGrid, grid.EffectiveMode);
        Assert.False(toolStrip.IsHandleCreated);
        Assert.False(menuStrip.IsHandleCreated);
        Assert.False(grid.IsHandleCreated);
    }

    private static void AssertComboMode(ComboBox comboBox, VisualStylesMode expectedMode)
    {
        bool modern = expectedMode >= VisualStylesMode.Net11;
        Assert.Equal(expectedMode, (VisualStylesMode)comboBox.TestAccessor.Dynamic.EffectiveVisualStylesMode);
        Assert.Equal(modern, comboBox.UsesModernComboAdapter);
    }

    private static void AssertComboRenderer(ComboBox comboBox, VisualStylesMode expectedMode)
    {
        AssertComboMode(comboBox, expectedMode);
        Assert.Equal(RightToLeft.No, comboBox.RightToLeft);
        Assert.True((bool)comboBox.TestAccessor.Dynamic.UsesComboAdapter);
        bool modern = expectedMode >= VisualStylesMode.Net11;

        bool wasEnabled = comboBox.Enabled;
        Color backColor = comboBox.BackColor;
        // A non-system background keeps the flat adapter active even in native high contrast.
        comboBox.BackColor = Color.CornflowerBlue;

        try
        {
            foreach (bool enabled in new[] { true, false })
            {
                comboBox.Enabled = enabled;
                Assert.True(comboBox.ClientSize.Width > 40);
                Assert.True(comboBox.ClientSize.Height > 4);
                var adapter = (ComboBox.FlatComboAdapter)comboBox.TestAccessor.Dynamic.FlatComboBoxAdapter;

                if (modern)
                {
                    Assert.IsType<ComboBox.ModernComboAdapter>(adapter);
                }
                else if (comboBox is ToolStripComboBox.ToolStripComboBoxControl)
                {
                    Assert.IsType<ToolStripComboBox.ToolStripComboBoxControl.ToolStripComboBoxFlatComboAdapter>(adapter);
                }
                else
                {
                    Assert.IsType<ComboBox.FlatComboAdapter>(adapter);
                }

                Rectangle button = adapter._dropDownRect;
                Assert.True(button.Width > 8);
                Rectangle client = comboBox.ClientRectangle;
                int arrowWidth = SystemInformation.GetHorizontalScrollBarArrowWidthForDpi(comboBox.DeviceDpiInternal);
                if (modern)
                {
                    int buttonWidth = Math.Min(
                        client.Width,
                        arrowWidth + ScaleHelper.ScaleToDpi(
                            ModernControlVisualStyles.ComboBoxButtonExtraWidth,
                            comboBox.DeviceDpiInternal));
                    Assert.Equal(
                        new Rectangle(client.Right - buttonWidth, client.Top, buttonWidth, client.Height),
                        button);
                }
                else
                {
                    const int ToolStripButtonInset = 5;
                    int inset = comboBox is ToolStripComboBox.ToolStripComboBoxControl ? ToolStripButtonInset : 0;
                    Assert.Equal(
                        new Rectangle(client.Right - arrowWidth - 1 + inset, client.Top + 1, arrowWidth - inset, client.Height - 2),
                        button);
                }

                int adapterKey = comboBox.TestAccessor.Dynamic.s_propFlatComboAdapter;
                RecordingComboAdapter recordingAdapter = new(
                    comboBox,
                    adapter,
                    markButton: !modern);
                comboBox.Properties.AddValue<ComboBox.FlatComboAdapter>(adapterKey, recordingAdapter);
                try
                {
                    // DrawToBitmap sends WM_PRINTCLIENT; WM_PAINT below uses a synthetic offscreen HDC.
                    using Bitmap bitmap = new(comboBox.ClientSize.Width, comboBox.ClientSize.Height);
                    comboBox.DrawToBitmap(bitmap, new Rectangle(Point.Empty, comboBox.ClientSize));
                    Assert.Equal(1, recordingAdapter.PaintCalls);
                    Assert.Same(recordingAdapter, (object)comboBox.TestAccessor.Dynamic.FlatComboBoxAdapter);

                    int middleY = button.Top + (button.Height / 2);
                    Color buttonColor = bitmap.GetPixel(button.Left + 2, middleY);
                    Color? modernButtonColor = null;
                    if (modern)
                    {
                        Color baseColor = Application.IsDarkModeEnabled && comboBox.DarkModeRequestState is true
                            ? SystemColors.ControlDark
                            : SystemColors.Window;
                        Color expectedColor = !enabled
                            ? ModernControlColorMath.GetDisabledSurfaceColor()
                            : (bool)comboBox.TestAccessor.Dynamic._mousePressed
                                ? PopupButtonColorMath.Blend(baseColor, Application.SystemVisualSettings.AccentColor, 0.24f)
                                : comboBox.MouseIsOver || comboBox.ContainsFocus
                                    ? PopupButtonColorMath.Blend(baseColor, Application.SystemVisualSettings.AccentColor, 0.12f)
                                    : PopupButtonColorMath.TowardsContrast(baseColor, 0.035f);
                        Assert.Equal(expectedColor.ToArgb(), buttonColor.ToArgb());
                        modernButtonColor = expectedColor;
                    }
                    else if (!enabled || comboBox is DataGridViewComboBoxEditingControl)
                    {
                        Assert.Equal(SystemColors.Control.ToArgb(), buttonColor.ToArgb());
                    }

                    Color glyphColor = modern
                        ? enabled
                            ? PopupButtonColorMath.GetReadableForeColor(buttonColor)
                            : ModernControlColorMath.GetDisabledForeColor(buttonColor)
                        : enabled
                            ? comboBox is ToolStripComboBox.ToolStripComboBoxControl
                                && SystemInformation.HighContrast
                                && (comboBox.ContainsFocus || comboBox.MouseIsOver)
                                && ToolStripManager.VisualStylesEnabled
                                    ? SystemColors.HighlightText
                                    : SystemColors.ControlText
                            : comboBox is ToolStripComboBox.ToolStripComboBoxControl
                                ? SystemColors.GrayText
                                : SystemColors.ControlDark;
                    int backgroundDistance = ColorDistance(buttonColor, glyphColor);
                    Assert.True(backgroundDistance > 0);
                    if (modern)
                    {
                        AssertModernGlyph(bitmap, button, buttonColor, glyphColor, comboBox.DeviceDpiInternal);
                    }
                    else
                    {
                        AssertClassicGlyph(bitmap, button, glyphColor, comboBox.DeviceDpi);

                        // Different underlying pixels must produce the same adapter-drawn button.
                        recordingAdapter.UseAlternateMarker = true;
                        using Bitmap alternateBitmap = new(comboBox.ClientSize.Width, comboBox.ClientSize.Height);
                        comboBox.DrawToBitmap(alternateBitmap, new Rectangle(Point.Empty, comboBox.ClientSize));
                        Assert.Equal(2, recordingAdapter.PaintCalls);
                        for (int y = button.Top; y < button.Bottom; y++)
                        {
                            for (int x = button.Left; x < button.Right; x++)
                            {
                                Assert.Equal(bitmap.GetPixel(x, y).ToArgb(), alternateBitmap.GetPixel(x, y).ToArgb());
                            }
                        }

                        recordingAdapter.UseAlternateMarker = false;
                    }

                    // This dispatch does not exercise on-screen clipping or the native BeginPaint path.
                    // It verifies the resulting pixels, not whether a separate buffer is used.
                    using Bitmap paintBitmap = new(comboBox.ClientSize.Width, comboBox.ClientSize.Height);
                    using Bitmap paintSnapshot = new(comboBox.ClientSize.Width, comboBox.ClientSize.Height);
                    using Graphics graphics = Graphics.FromImage(paintBitmap);
                    if (modernButtonColor is Color expectedPaintColor)
                    {
                        // Keep the first target distinct from both the surface and glyph.
                        Color marker = Color.FromArgb(
                            expectedPaintColor.R < 128 ? 255 : 0,
                            expectedPaintColor.G < 128 ? 255 : 0,
                            expectedPaintColor.B < 128 ? 255 : 0);
                        if (ColorDistance(marker, glyphColor) <= 3)
                        {
                            marker = Color.FromArgb(255 - marker.R, marker.G, marker.B);
                        }

                        graphics.Clear(marker);
                        recordingAdapter.SnapshotTarget = paintSnapshot;
                    }

                    IntPtr hdc = graphics.GetHdc();
                    try
                    {
                        PInvokeCore.SendMessage(comboBox, PInvokeCore.WM_PAINT, (WPARAM)(nuint)hdc);
                    }
                    finally
                    {
                        graphics.ReleaseHdc(hdc);
                        recordingAdapter.SnapshotTarget = null;
                    }

                    Assert.Equal(modern ? 2 : 3, recordingAdapter.PaintCalls);
                    Assert.Same(recordingAdapter, (object)comboBox.TestAccessor.Dynamic.FlatComboBoxAdapter);
                    Assert.Equal(paintBitmap.Size, comboBox.ClientSize);
                    if (modernButtonColor is Color expectedPaintColorAfterBlit)
                    {
                        Assert.Equal(1, recordingAdapter.SnapshotCount);
                        AssertPaintMatchesSnapshot(paintSnapshot, paintBitmap, comboBox.ClientRectangle);
                        Color actualPaintColor = paintBitmap.GetPixel(button.Left + 2, middleY);
                        Assert.Equal(expectedPaintColorAfterBlit.R, actualPaintColor.R);
                        Assert.Equal(expectedPaintColorAfterBlit.G, actualPaintColor.G);
                        Assert.Equal(expectedPaintColorAfterBlit.B, actualPaintColor.B);
                        AssertModernGlyph(
                            paintBitmap,
                            button,
                            expectedPaintColorAfterBlit,
                            glyphColor,
                            comboBox.DeviceDpiInternal);

                        using Bitmap alternatePaintBitmap = new(comboBox.ClientSize.Width, comboBox.ClientSize.Height);
                        using Bitmap alternateSnapshot = new(comboBox.ClientSize.Width, comboBox.ClientSize.Height);
                        using Graphics alternateGraphics = Graphics.FromImage(alternatePaintBitmap);
                        alternateGraphics.Clear(expectedPaintColorAfterBlit);
                        recordingAdapter.SnapshotTarget = alternateSnapshot;
                        IntPtr alternateHdc = alternateGraphics.GetHdc();
                        try
                        {
                            PInvokeCore.SendMessage(comboBox, PInvokeCore.WM_PAINT, (WPARAM)(nuint)alternateHdc);
                        }
                        finally
                        {
                            alternateGraphics.ReleaseHdc(alternateHdc);
                            recordingAdapter.SnapshotTarget = null;
                        }

                        Assert.Equal(3, recordingAdapter.PaintCalls);
                        Assert.Same(recordingAdapter, (object)comboBox.TestAccessor.Dynamic.FlatComboBoxAdapter);
                        Assert.Equal(alternatePaintBitmap.Size, comboBox.ClientSize);
                        Assert.Equal(2, recordingAdapter.SnapshotCount);
                        AssertPaintMatchesSnapshot(alternateSnapshot, alternatePaintBitmap, comboBox.ClientRectangle);
                    }
                }
                finally
                {
                    comboBox.Properties.AddValue(adapterKey, adapter);
                }
            }
        }
        finally
        {
            comboBox.Enabled = wasEnabled;
            comboBox.BackColor = backColor;
        }
    }

    private static int ColorDistance(Color first, Color second)
        => Math.Abs(first.R - second.R) + Math.Abs(first.G - second.G) + Math.Abs(first.B - second.B);

    private static void AssertPaintMatchesSnapshot(Bitmap snapshot, Bitmap painted, Rectangle bounds)
    {
        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            for (int x = bounds.Left; x < bounds.Right; x++)
            {
                Color expected = snapshot.GetPixel(x, y);
                Color actual = painted.GetPixel(x, y);
                Assert.True(
                    ColorDistance(expected, actual) == 0,
                    $"Expected {expected} but found {actual} at ({x}, {y}) in {bounds}.");
            }
        }
    }

    private static Rectangle GetFrameSafeButtonBounds(Rectangle button, int deviceDpi)
    {
        int stroke = Math.Max(1, ScaleHelper.ScaleToDpi(ModernControlVisualStyles.BorderThickness, deviceDpi));
        int cornerExtent = GetFrameCornerExtent(button, deviceDpi);
        // The left corner is relative to the control, not to the button.
        return Rectangle.FromLTRB(
            Math.Max(button.Left + 1, cornerExtent),
            button.Top + stroke + 1,
            button.Right - cornerExtent,
            button.Bottom - stroke - 1);
    }

    private static int GetFrameCornerExtent(Rectangle button, int deviceDpi)
    {
        int stroke = Math.Max(1, ScaleHelper.ScaleToDpi(ModernControlVisualStyles.BorderThickness, deviceDpi));
        // The rounded path uses the field radius as the arc diameter.
        int diameter = Math.Min(
            ScaleHelper.ScaleToDpi(ModernControlVisualStyles.FieldCornerRadius, deviceDpi),
            button.Height - 1);
        return ((diameter + 1) / 2) + stroke + 1;
    }

    private static void AssertClassicGlyph(Bitmap bitmap, Rectangle button, Color glyph, int deviceDpi)
    {
        int centerX = button.Left + (button.Width / 2) + (button.Width % 2);
        int centerY = button.Top + (button.Height / 2);
        int offset = ScaleHelper.ScaleToDpi(2, deviceDpi);
        int left = button.Right;
        int right = button.Left;
        int rows = 0;
        int previousWidth = int.MaxValue;
        for (int y = centerY - 1; y < centerY + offset; y++)
        {
            int rowLeft = button.Right;
            int rowRight = button.Left;
            for (int x = button.Left + 2; x < button.Right - 2; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() == glyph.ToArgb())
                {
                    rowLeft = Math.Min(rowLeft, x);
                    rowRight = Math.Max(rowRight, x);
                }
            }

            if (rowLeft <= rowRight)
            {
                int rowWidth = rowRight - rowLeft + 1;
                Assert.True(
                    rowWidth < previousWidth,
                    $"Glyph row {y} has width {rowWidth}; the previous width was {previousWidth}.");
                previousWidth = rowWidth;
                left = Math.Min(left, rowLeft);
                right = Math.Max(right, rowRight);
                rows++;
            }
        }

        Assert.True(rows >= 2);
        Assert.Equal(centerX - offset, left);
        Assert.InRange(right, centerX + offset - 1, centerX + offset);
    }

    private static void AssertModernGlyph(Bitmap bitmap, Rectangle button, Color surface, Color glyph, int deviceDpi)
    {
        // The reference excludes the antialiased frame; the snapshot check only verifies its transfer.
        int halfWidth = Math.Max(2, ScaleHelper.ScaleToDpi(3, deviceDpi));
        int halfHeight = Math.Max(1, ScaleHelper.ScaleToDpi(2, deviceDpi));
        int stroke = Math.Max(1, ScaleHelper.ScaleToDpi(ModernControlVisualStyles.BorderThickness, deviceDpi));
        Point center = new(button.Width / 2, button.Height / 2);
        using Bitmap expected = new(button.Width, button.Height);
        using (Graphics graphics = Graphics.FromImage(expected))
        {
            graphics.Clear(surface);
            using GraphicsStateScope state = new(graphics);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            // A separate pen keeps the reference independent of the adapter's cached pen.
            using Pen pen = new(glyph, stroke);
            graphics.DrawLines(
                pen,
                [
                    new(center.X - halfWidth, center.Y - halfHeight),
                    new(center.X, center.Y + halfHeight),
                    new(center.X + halfWidth, center.Y - halfHeight)
                ]);
        }

        int margin = Math.Max(2, stroke + 1);
        Rectangle frameSafe = GetFrameSafeButtonBounds(button, deviceDpi);
        int cornerExtent = GetFrameCornerExtent(button, deviceDpi);
        // Keep central rows when scaled corners nearly fill the button height.
        int centerBandInset = Math.Min(cornerExtent, (button.Height - 3) / 2);
        Rectangle middleBand = Rectangle.FromLTRB(
            Math.Max(button.Left + 1, stroke + 1),
            button.Top + centerBandInset,
            button.Right - stroke - 1,
            button.Bottom - centerBandInset);
        Assert.True(middleBand.Height >= 3);
        bool foundGlyph = false;
        bool foundBackground = false;
        for (int y = 0; y < button.Height; y++)
        {
            for (int x = 0; x < button.Width; x++)
            {
                Color expectedPixel = expected.GetPixel(x, y);
                bool isGlyph = ColorDistance(expectedPixel, surface) > 0;
                if (isGlyph
                    && x >= margin && x < button.Width - margin
                    && y >= margin && y < button.Height - margin)
                {
                    foundGlyph = true;
                }
                else if (!isGlyph
                    && (frameSafe.Contains(button.Left + x, button.Top + y)
                        || middleBand.Contains(button.Left + x, button.Top + y)))
                {
                    foundBackground = true;
                }
                else
                {
                    continue;
                }

                Color actualPixel = bitmap.GetPixel(button.Left + x, button.Top + y);
                Assert.True(
                    ColorDistance(expectedPixel, actualPixel) <= 3,
                    $"Expected {expectedPixel} but found {actualPixel} at button ({x}, {y}) in {button}.");
            }
        }

        Assert.True(foundGlyph);
        Assert.True(foundBackground);
    }

    /// <summary>
    ///  Records paint dispatch while forwarding to the control's selected adapter.
    /// </summary>
    private sealed class RecordingComboAdapter : ComboBox.FlatComboAdapter
    {
        private readonly ComboBox.FlatComboAdapter _adapter;
        private readonly bool _markButton;

        public RecordingComboAdapter(ComboBox comboBox, ComboBox.FlatComboAdapter adapter, bool markButton)
            : base(comboBox, smallButton: false)
        {
            _adapter = adapter;
            _markButton = markButton;
            _dropDownRect = adapter._dropDownRect;
        }

        public int PaintCalls { get; private set; }

        public int SnapshotCount { get; private set; }

        public Bitmap? SnapshotTarget { get; set; }

        public bool UseAlternateMarker { get; set; }

        public override bool IsValid(ComboBox combo) => _adapter.IsValid(combo);

        public override void DrawFlatCombo(ComboBox combo, Graphics graphics)
        {
            PaintCalls++;
            if (_markButton)
            {
                // Remove native pixels so they cannot satisfy the classic adapter assertions.
                Color background = SystemColors.Control;
                Color marker = UseAlternateMarker
                    ? background
                    : Color.FromArgb(255 - background.R, 255 - background.G, 255 - background.B);
                using var markerBrush = marker.GetCachedSolidBrushScope();
                graphics.FillRectangle(markerBrush, _dropDownRect);
            }

            _adapter.DrawFlatCombo(combo, graphics);

            if (SnapshotTarget is Bitmap snapshot)
            {
                // Capture the drawing surface after adapter painting.
                using Graphics snapshotGraphics = Graphics.FromImage(snapshot);
                using DeviceContextHdcScope destination = new(snapshotGraphics, applyGraphicsState: false);
                using DeviceContextHdcScope source = new(graphics, applyGraphicsState: false);
                if (PInvokeCore.BitBlt(
                    destination,
                    0,
                    0,
                    snapshot.Width,
                    snapshot.Height,
                    source,
                    0,
                    0,
                    ROP_CODE.SRCCOPY))
                {
                    SnapshotCount++;
                }
            }
        }
    }

    /// <summary>
    ///  Exposes system visual settings transitions for a parent control.
    /// </summary>
    private sealed class SubControl : Control
    {
        public void RaiseSystemVisualSettingsChanged(SystemVisualSettingsChangedEventArgs e)
            => OnSystemVisualSettingsChanged(e);
    }

    /// <summary>
    ///  Exposes the effective style for a ToolStrip.
    /// </summary>
    private sealed class SubToolStrip : ToolStrip
    {
        public VisualStylesMode EffectiveMode => EffectiveVisualStylesMode;
    }

    /// <summary>
    ///  Exposes the effective style for a MenuStrip.
    /// </summary>
    private sealed class SubMenuStrip : MenuStrip
    {
        public VisualStylesMode EffectiveMode => EffectiveVisualStylesMode;
    }

    /// <summary>
    ///  Exposes the effective style for a DataGridView.
    /// </summary>
    private sealed class SubDataGridView : DataGridView
    {
        public VisualStylesMode EffectiveMode => EffectiveVisualStylesMode;
    }
}
