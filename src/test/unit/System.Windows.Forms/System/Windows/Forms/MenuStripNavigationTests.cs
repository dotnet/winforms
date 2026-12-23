// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Covers menu command routing and keyboard navigation without sending input to the desktop.
/// </summary>
public class MenuStripNavigationTests
{
    // Scenario: The form's designated main menu takes precedence over the first menu in its controls.
    [WinFormsFact]
    public void GetMainMenuStrip_PrefersDesignatedMenuAndFallsBackWhenCleared()
    {
        using Form form = new();
        using MenuStrip first = new();
        using MenuStrip designated = new();
        form.Controls.Add(first);
        form.Controls.Add(designated);
        form.MainMenuStrip = designated;

        Assert.Same(designated, ToolStripManager.GetMainMenuStrip(form));

        form.MainMenuStrip = null;
        Assert.Same(first, ToolStripManager.GetMainMenuStrip(form));
    }

    // Scenario: Only the enabled nested leaf's actual shortcut invokes it and changes its check state.
    [WinFormsTheory]
    [InlineData(Keys.Control | Keys.K, true, true)]
    [InlineData(Keys.Control | Keys.J, true, false)]
    [InlineData(Keys.Control | Keys.K, false, false)]
    [InlineData(Keys.Control | Keys.L, true, false)]
    public void ProcessShortcut_InvokesOnlyEnabledLeafBinding(Keys key, bool enabled, bool handled)
    {
        using Form form = new();
        using MenuStrip menu = new();
        using ToolStripMenuItem view = new("&View");
        using ToolStripMenuItem options = new("&Options") { ShortcutKeys = Keys.Control | Keys.L };
        using ToolStripMenuItem details = new("&Details")
        {
            CheckOnClick = true,
            Enabled = enabled,
            ShortcutKeys = Keys.Control | Keys.K,
            ShortcutKeyDisplayString = "Ctrl+J"
        };

        options.DropDownItems.Add(details);
        view.DropDownItems.Add(options);
        menu.Items.Add(view);
        form.Controls.Add(menu);
        form.MainMenuStrip = menu;
        List<ToolStripMenuItem> clicks = [];
        options.Click += (_, _) => clicks.Add(options);
        details.Click += (_, _) => clicks.Add(details);
        Message message = Message.Create(form.Handle, (int)PInvokeCore.WM_KEYDOWN, (nint)(key & Keys.KeyCode), 0);

        Assert.Equal("Ctrl+J", details.GetShortcutText());
        Assert.Equal(handled, ToolStripManager.ProcessShortcut(ref message, key));
        Assert.Equal(handled, details.Checked);
        if (handled)
        {
            Assert.Same(details, Assert.Single(clicks));
        }
        else
        {
            Assert.Empty(clicks);
        }
    }

    // Scenario: Managed menu activation enables mnemonic navigation into a submenu, where Enter invokes the selected leaf.
    [WinFormsFact]
    public void OnMenuKey_MnemonicAndEnterNavigateNestedMenu()
    {
        using NonActivatingForm form = new() { ShowInTaskbar = false, ClientSize = new(240, 40) };
        using MenuStrip menu = new();
        using ToolStripMenuItem file = new("&File");
        using ToolStripMenuItem view = new("&View");
        using ToolStripMenuItem blocked = new("&Blocked") { Enabled = false };
        using ToolStripMenuItem options = new("&Options");
        using ToolStripMenuItem details = new("&Details");
        using DialogKeyDropDown viewDropDown = new();
        using DialogKeyDropDown optionsDropDown = new();
        view.DropDown = viewDropDown;
        options.DropDown = optionsDropDown;
        optionsDropDown.Items.Add(details);
        viewDropDown.Items.Add(options);
        menu.Items.Add(file);
        menu.Items.Add(view);
        menu.Items.Add(blocked);
        form.Controls.Add(menu);
        form.MainMenuStrip = menu;
        List<(string Event, bool KeyboardActive)> events = [];
        List<ToolStripMenuItem> clicks = [];
        menu.MenuActivate += (_, _) => events.Add((nameof(MenuStrip.MenuActivate), menu.KeyboardActive));
        menu.MenuDeactivate += (_, _) => events.Add((nameof(MenuStrip.MenuDeactivate), menu.KeyboardActive));
        file.Click += (_, _) => clicks.Add(file);
        blocked.Click += (_, _) => clicks.Add(blocked);
        details.Click += (_, _) => clicks.Add(details);

        try
        {
            form.Show();
            Assert.True(menu.OnMenuKey());
            Assert.Equal((nameof(MenuStrip.MenuActivate), true), Assert.Single(events));
            Assert.Same(file, menu.GetSelectedItem());
            Assert.False(menu.ProcessMnemonic('b'));
            Assert.Same(file, menu.GetSelectedItem());
            Assert.Empty(clicks);

            Assert.True(menu.ProcessMnemonic('v'));
            Assert.True(viewDropDown.Visible);
            Assert.Same(view, menu.GetSelectedItem());
            Assert.Same(options, viewDropDown.GetSelectedItem());
            Assert.True(viewDropDown.ProcessDialogKey(Keys.Enter));
            Assert.True(optionsDropDown.Visible);
            Assert.Same(details, optionsDropDown.GetSelectedItem());
            Assert.True(optionsDropDown.ProcessDialogKey(Keys.Enter));

            Assert.Same(details, Assert.Single(clicks));
            Assert.False(optionsDropDown.Visible);
            Assert.False(viewDropDown.Visible);
            Assert.False(ToolStripManager.ModalMenuFilter.InMenuMode);
            Assert.False(menu.KeyboardActive);
            Assert.Equal([(nameof(MenuStrip.MenuActivate), true), (nameof(MenuStrip.MenuDeactivate), false)], events);
        }
        finally
        {
            options.HideDropDown();
            view.HideDropDown();
            menu.RestoreFocusInternal();
        }
    }

    /// <summary>
    ///  Exposes managed dialog-key processing without reading physical modifier state.
    /// </summary>
    private sealed class DialogKeyDropDown : ToolStripDropDownMenu
    {
        public new bool ProcessDialogKey(Keys keyData) => base.ProcessDialogKey(keyData);
    }

    /// <summary>
    ///  Makes the menu available for layout without activating its form.
    /// </summary>
    private sealed class NonActivatingForm : Form
    {
        /// <inheritdoc/>
        protected override bool ShowWithoutActivation => true;
    }
}
