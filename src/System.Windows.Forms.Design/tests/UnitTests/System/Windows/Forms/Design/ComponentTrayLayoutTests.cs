// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Windows.Forms.Design.Behavior;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises the component tray in a hosted designer without activating document clipboard commands.
/// </summary>
public sealed class ComponentTrayLayoutTests
{
    [WinFormsFact]
    public void AddComponent_EligibleComponentsHaveOneIconAndHiddenComponentHasNone()
    {
        // Each eligible nonvisual component gets its own icon; a design-time-hidden component gets none.
        using DesignSurface surface = new(typeof(TrayRoot));
        using var tray = CreateTray(surface);
        var host = surface.GetRequiredService<IDesignerHost>();
        IComponent first = host.CreateComponent(typeof(Component), "First");
        IComponent second = host.CreateComponent(typeof(Component), "Second");
        IComponent hidden = host.CreateComponent(typeof(HiddenComponent), "Hidden");

        tray.AddComponent(first);
        tray.AddComponent(second);
        tray.AddComponent(hidden);
        Assert.Equal(2, tray.ComponentCount);
        Assert.Collection(
            tray.Controls.Cast<ComponentTray.TrayControl>(),
            icon => Assert.Same(first, icon.Component),
            icon => Assert.Same(second, icon.Component));
        Assert.True(tray.IsTrayComponent(first));
        Assert.True(tray.IsTrayComponent(second));
        Assert.False(tray.IsTrayComponent(hidden));
        Assert.Null(TypeDescriptor.GetProperties(hidden)["TrayLocation"]);

        tray.RemoveComponent(hidden);
        Assert.Equal(2, tray.ComponentCount);
    }

    [WinFormsFact]
    public void TrayLocation_HostExtenderRoundTripsIndependentIconPositions()
    {
        // A position set through designer metadata moves only that component's icon, even at the origin.
        using DesignSurface surface = new(typeof(TrayRoot));
        using var tray = CreateTray(surface);
        var host = surface.GetRequiredService<IDesignerHost>();
        IComponent first = host.CreateComponent(typeof(Component), "First");
        IComponent second = host.CreateComponent(typeof(Component), "Second");
        tray.AddComponent(first);
        tray.AddComponent(second);

        PropertyDescriptor location = GetTrayLocationDescriptor(first);
        var extender = Assert.IsType<ExtenderProvidedPropertyAttribute>(
            location.Attributes[typeof(ExtenderProvidedPropertyAttribute)]);
        Assert.Same(tray, extender.Provider);
        Assert.Equal(typeof(IComponent), extender.ReceiverType);
        Assert.True(location.DesignTimeOnly);
        Assert.False(location.IsBrowsable);
        Assert.Equal(DesignerSerializationVisibility.Visible, location.SerializationVisibility);
        Point secondPosition = tray.GetTrayLocation(second);

        Point firstPosition = new(80, 60);
        location.SetValue(first, firstPosition);
        Assert.Equal(firstPosition, tray.GetTrayLocation(first));
        Assert.Equal(secondPosition, tray.GetTrayLocation(second));

        tray.SetTrayLocation(first, Point.Empty);
        Assert.Equal(Point.Empty, Assert.IsType<Point>(location.GetValue(first)));
        Assert.Equal(Point.Empty, GetIcon(first).Location);
        Assert.Equal(secondPosition, tray.GetTrayLocation(second));

        var icon = GetIcon(first);
        tray.RemoveComponent(first);
        Assert.True(icon.IsDisposed);
        Assert.Null(ComponentTray.GetTrayControlFromComponent(first));
        Assert.Same(first, host.Container.Components["First"]);
        Assert.Same(second, Assert.Single(tray.Controls.Cast<ComponentTray.TrayControl>()).Component);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArrangeIcons_LinesUpIconsInVisualOrder(bool autoArrange)
    {
        // One-time line-up preserves manual positioning; auto-arrange also reflows after subsequent layout.
        using DesignSurface surface = new(typeof(TrayRoot));
        using var tray = CreateTray(surface);
        var host = surface.GetRequiredService<IDesignerHost>();
        IComponent first = host.CreateComponent(typeof(Component), "First");
        IComponent second = host.CreateComponent(typeof(Component), "Second");
        tray.AddComponent(first);
        tray.AddComponent(second);
        var firstIcon = GetIcon(first);
        var secondIcon = GetIcon(second);
        Point manualPosition = new(100, 90);
        tray.SetTrayLocation(first, manualPosition);
        tray.SetTrayLocation(second, Point.Empty);

        if (autoArrange)
        {
            tray.AutoArrange = true;
        }
        else
        {
            Assert.True(host.GetRequiredService<IMenuCommandService>().GlobalInvoke(StandardCommands.LineupIcons));
        }

        Assert.Equal(autoArrange, tray.AutoArrange);
        Assert.NotEqual(manualPosition, tray.GetTrayLocation(first));
        Assert.Equal(secondIcon.Top, firstIcon.Top);
        Assert.True(firstIcon.Left > secondIcon.Right);

        Point arrangedPosition = tray.GetTrayLocation(first);
        tray.SuspendLayout();
        try
        {
            tray.SetTrayLocation(first, manualPosition);
            Assert.Equal(manualPosition, tray.GetTrayLocation(first));
        }
        finally
        {
            tray.ResumeLayout(performLayout: false);
        }

        tray.PerformLayout();
        Assert.Equal(autoArrange ? arrangedPosition : manualPosition, tray.GetTrayLocation(first));
    }

    [WinFormsFact]
    public void ShowLargeIcons_ReflowsAutomaticLayoutAndRestoresSmallLayout()
    {
        // Large icons require more vertical space; switching back restores the original icon layout.
        using DesignSurface surface = new(typeof(TrayRoot));
        using var tray = CreateTray(surface);
        var host = surface.GetRequiredService<IDesignerHost>();
        IComponent first = host.CreateComponent(typeof(Component), "First");
        IComponent second = host.CreateComponent(typeof(Component), "Second");
        tray.AddComponent(first);
        tray.AddComponent(second);
        var firstIcon = GetIcon(first);
        var secondIcon = GetIcon(second);
        tray.AutoArrange = true;
        tray.ClientSize = new(firstIcon.Right, tray.ClientSize.Height);
        Rectangle firstSmall = firstIcon.Bounds;
        Rectangle secondSmall = secondIcon.Bounds;
        Assert.True(secondSmall.Top > firstSmall.Bottom);

        tray.ShowLargeIcons = true;
        PaintIcon(firstIcon);
        PaintIcon(secondIcon);
        tray.PerformLayout();
        Assert.True(firstIcon.Height > firstSmall.Height);
        Assert.True(secondIcon.Top > secondSmall.Top);
        Assert.True(secondIcon.Top > firstIcon.Bottom);

        tray.ShowLargeIcons = false;
        PaintIcon(firstIcon);
        PaintIcon(secondIcon);
        tray.PerformLayout();
        Assert.Equal(firstSmall, firstIcon.Bounds);
        Assert.Equal(secondSmall, secondIcon.Bounds);
    }

    [WinFormsFact]
    public void RemoveAndDispose_ReleaseIconsAndSelectionGlyphsButNotUnrelatedComponents()
    {
        // Removing a selected component clears its icon and glyph; disposing the tray clears the remaining glyph.
        using DesignSurface surface = new(typeof(TrayRoot));
        var host = surface.GetRequiredService<IDesignerHost>();
        ISite site = Assert.IsAssignableFrom<ISite>(host.RootComponent.Site);
        using DesignerFrame frame = new(site);
        using BehaviorService behavior = new(site, frame);
        host.AddService(behavior);
        using var tray = CreateTray(surface);
        host.AddService(tray);
        using DesignerActionService actions = new(site);
        using DesignerActionUI actionUI = new(site, new Adorner());
        behavior.DesignerActionUI = actionUI;
        IComponent removed = host.CreateComponent(typeof(Component), "Removed");
        IComponent remaining = host.CreateComponent(typeof(Component), "Remaining");
        IComponent unrelated = host.CreateComponent(typeof(HiddenComponent), "Unrelated");
        bool unrelatedDisposed = false;
        unrelated.Disposed += (_, _) => unrelatedDisposed = true;
        tray.AddComponent(removed);
        tray.AddComponent(remaining);
        var removedIcon = GetIcon(removed);
        var remainingIcon = GetIcon(remaining);
        actions.Add(removed, new TrayActionList(removed));
        actions.Add(remaining, new TrayActionList(remaining));
        var selection = host.GetRequiredService<ISelectionService>();
        Assert.False(removedIcon.AccessibilityObject.State.HasFlag(AccessibleStates.Selected));
        selection.SetSelectedComponents(new[] { removed, remaining }, SelectionTypes.Replace);
        Assert.True(removedIcon.AccessibilityObject.State.HasFlag(AccessibleStates.Selected));

        GlyphCollection glyphs = tray.SelectionGlyphs;
        Assert.Equal(2, glyphs.Count);
        var removedGlyph = Assert.IsType<DesignerActionGlyph>(actionUI.GetDesignerActionGlyph(removed));
        var remainingGlyph = Assert.IsType<DesignerActionGlyph>(actionUI.GetDesignerActionGlyph(remaining));
        Assert.Contains(removedGlyph, glyphs.Cast<Glyph>());
        Assert.Contains(remainingGlyph, glyphs.Cast<Glyph>());

        host.DestroyComponent(removed);

        Assert.True(removedIcon.IsDisposed);
        Assert.False(tray.IsTrayComponent(removed));
        Assert.Same(remainingIcon, Assert.Single(tray.Controls.Cast<Control>()));
        Assert.Same(remainingGlyph, Assert.Single(glyphs.Cast<Glyph>()));

        tray.Dispose();
        TypeDescriptor.Refresh(remaining);

        Assert.True(remainingIcon.IsDisposed);
        Assert.Empty(glyphs);
        Assert.Null(ComponentTray.GetTrayControlFromComponent(remaining));
        Assert.Null(TypeDescriptor.GetProperties(remaining)["TrayLocation"]);
        Assert.Same(remaining, host.Container.Components["Remaining"]);
        Assert.Same(unrelated, host.Container.Components["Unrelated"]);
        Assert.False(unrelatedDisposed);
    }

    private static ComponentTray CreateTray(DesignSurface surface)
    {
        var host = surface.GetRequiredService<IDesignerHost>();
        if (host.GetService<IMenuCommandService>() is null)
        {
            host.AddService<IMenuCommandService>(new MenuCommandService(host));
        }

        var designer = Assert.IsAssignableFrom<IRootDesigner>(host.GetDesigner(host.RootComponent));
        return new ComponentTray(designer, host) { Size = new Size(500, 250) };
    }

    private static PropertyDescriptor GetTrayLocationDescriptor(IComponent component)
        => Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetProperties(component)["TrayLocation"]);

    private static ComponentTray.TrayControl GetIcon(IComponent component)
        => Assert.IsType<ComponentTray.TrayControl>(ComponentTray.GetTrayControlFromComponent(component));

    private static void PaintIcon(Control icon)
    {
        using Bitmap bitmap = new(icon.Width, icon.Height);
        icon.DrawToBitmap(bitmap, icon.ClientRectangle);
    }

    /// <summary>
    ///  Supplies a hosted designer root that does not install document clipboard commands.
    /// </summary>
    [Designer(typeof(TrayRootDesigner), typeof(IRootDesigner))]
    private sealed class TrayRoot : Component;

    /// <summary>
    ///  Supplies the root designer contract without a document designer's editing services.
    /// </summary>
    private sealed class TrayRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Represents a component that opts out of design-time display.
    /// </summary>
    [DesignTimeVisible(false)]
    private sealed class HiddenComponent : Component;

    /// <summary>
    ///  Supplies one smart-tag item so selection creates a real designer-action glyph.
    /// </summary>
    private sealed class TrayActionList(IComponent component) : DesignerActionList(component)
    {
        public override DesignerActionItemCollection GetSortedActionItems()
            => new() { new DesignerActionTextItem("Tray action", "Test") };
    }
}
