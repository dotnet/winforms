// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing.Design;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the tray icon and print dialog on a hosted component design surface.
/// </summary>
public sealed class TrayAndPrintDialogDesignerTests
{
    [WinFormsFact]
    public void NotifyIcon_ToolboxCreationKeepsDesignTimeVisibilityWithoutCreatingTrayWindow()
    {
        // Adding a notification icon defaults it to visible in the designer without starting its runtime tray window.
        using DesignSurface surface = new(typeof(DesignRoot));
        Assert.True(surface.IsLoaded);
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        ToolboxItem toolboxItem = new(typeof(NotifyIcon));

        var icon = Assert.IsType<NotifyIcon>(Assert.Single(toolboxItem.CreateComponents(host)!));
        var site = Assert.IsAssignableFrom<ISite>(icon.Site);
        Assert.True(site.DesignMode);

        PropertyDescriptor? visible = TypeDescriptor.GetProperties(icon)[nameof(NotifyIcon.Visible)];
        Assert.NotNull(visible);
        Assert.True(Assert.IsType<bool>(visible.GetValue(icon)));
        Assert.False(visible.DesignTimeOnly);
        Assert.Equal(DesignerSerializationVisibility.Visible, visible.SerializationVisibility);
        Assert.True(visible.ShouldSerializeValue(icon));

        // Keep Icon unset so even a regression in the design-mode guard cannot publish a real tray icon.
        Assert.Null(icon.Icon);
        NativeWindow window = icon.TestAccessor.Dynamic._window;
        Assert.Equal(IntPtr.Zero, window.Handle);

        visible.SetValue(icon, false);
        Assert.False(icon.Visible);
        Assert.False(visible.ShouldSerializeValue(icon));
        visible.SetValue(icon, true);
        Assert.True(icon.Visible);
        Assert.Equal(IntPtr.Zero, window.Handle);
    }

    [WinFormsFact]
    public void NotifyIcon_HostExposesChooseIconActionAndEditableDefaultTextProperty()
    {
        // The designer offers an icon chooser and a tooltip text property without launching the chooser.
        using DesignSurface surface = new(typeof(DesignRoot));
        Assert.True(surface.IsLoaded);
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        using DesignerActionService actionService = new(host);
        var icon = Assert.IsType<NotifyIcon>(host.CreateComponent(typeof(NotifyIcon)));

        var list = Assert.IsAssignableFrom<DesignerActionList>(Assert.Single(actionService.GetComponentActions(icon)));
        Assert.Same(icon, list.Component);
        var item = Assert.IsType<DesignerActionMethodItem>(Assert.Single(list.GetSortedActionItems()));
        Assert.Equal(nameof(NotifyIconActionList.ChooseIcon), item.MemberName);
        Assert.True(item.IncludeAsDesignerVerb);

        PropertyDescriptor? text = TypeDescriptor.GetDefaultProperty(icon);
        Assert.NotNull(text);
        Assert.Equal(nameof(NotifyIcon.Text), text.Name);
        Assert.True(text.IsBrowsable);
        text.SetValue(icon, "Tray tooltip");
        Assert.Equal("Tray tooltip", icon.Text);
    }

    [WinFormsFact]
    public void PrintDialog_ToolboxCreationSetsSerializableExtendedDialogDefault()
    {
        // Only toolbox initialization changes the extended-dialog default; no dialog or printer is needed.
        using DesignSurface surface = new(typeof(DesignRoot));
        Assert.True(surface.IsLoaded);
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        var existing = Assert.IsType<PrintDialog>(host.CreateComponent(typeof(PrintDialog)));
        ToolboxItem toolboxItem = new(typeof(PrintDialog));
        var added = Assert.IsType<PrintDialog>(Assert.Single(toolboxItem.CreateComponents(host)!));

        Assert.False(existing.UseEXDialog);
        PropertyDescriptor? useExtendedDialog = TypeDescriptor.GetProperties(added)[nameof(PrintDialog.UseEXDialog)];
        Assert.NotNull(useExtendedDialog);
        Assert.True(Assert.IsType<bool>(useExtendedDialog.GetValue(added)));
        Assert.False(useExtendedDialog.DesignTimeOnly);
        Assert.Equal(DesignerSerializationVisibility.Visible, useExtendedDialog.SerializationVisibility);
        Assert.True(useExtendedDialog.ShouldSerializeValue(added));
        Assert.Null(added.Document);

        useExtendedDialog.SetValue(added, false);
        Assert.False(useExtendedDialog.ShouldSerializeValue(added));
    }

    /// <summary>
    ///  Hosts nonvisual components without loading a form designer.
    /// </summary>
    [Designer(typeof(DesignRootDesigner), typeof(IRootDesigner))]
    private sealed class DesignRoot : Component
    {
    }

    /// <summary>
    ///  Provides the root designer required by the surface without creating a view.
    /// </summary>
    private sealed class DesignRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
