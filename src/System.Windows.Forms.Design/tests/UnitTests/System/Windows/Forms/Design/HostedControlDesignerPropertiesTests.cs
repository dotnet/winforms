// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Windows.Forms.Design.Behavior;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises property filtering and component association through a real designer host.
/// </summary>
public class HostedControlDesignerPropertiesTests
{
    // Scenario: The host binds the control and preserves its property values separately from the live design surface.
    [WinFormsTheory]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    public void Initialize_HostedControl_BindsAndShadowsProperties(bool visible, bool enabled, bool allowDrop)
    {
        using Control control = new() { Visible = visible, Enabled = enabled, AllowDrop = allowDrop };
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        host.Container.Add(control, "editedControl");

        var designer = Assert.IsType<ControlDesigner>(host.GetDesigner(control));
        Assert.Same(control, designer.Control);
        Assert.Same(control, designer.Component);
        Assert.True(control.Visible);
        Assert.True(control.Enabled);
        Assert.Equal(allowDrop, control.AllowDrop);
        Assert.False(control.IsHandleCreated);

        var properties = TypeDescriptor.GetProperties(control);
        PropertyDescriptor visibleProperty = properties[nameof(Control.Visible)]!;
        PropertyDescriptor enabledProperty = properties[nameof(Control.Enabled)]!;
        PropertyDescriptor allowDropProperty = properties[nameof(Control.AllowDrop)]!;
        Assert.Equal(visible, visibleProperty.GetValue(control));
        Assert.Equal(enabled, enabledProperty.GetValue(control));
        Assert.Equal(allowDrop, allowDropProperty.GetValue(control));

        control.AllowDrop = !allowDrop;
        Assert.Equal(allowDrop, allowDropProperty.GetValue(control));
        control.AllowDrop = allowDrop;

        visibleProperty.SetValue(control, !visible);
        enabledProperty.SetValue(control, !enabled);
        allowDropProperty.SetValue(control, !allowDrop);

        Assert.Equal(!visible, visibleProperty.GetValue(control));
        Assert.Equal(!enabled, enabledProperty.GetValue(control));
        Assert.Equal(!allowDrop, allowDropProperty.GetValue(control));
        Assert.True(control.Visible);
        Assert.True(control.Enabled);
        Assert.Equal(allowDrop, control.AllowDrop);
        Assert.False(control.IsHandleCreated);
    }

    // Scenario: A hidden and disabled parent does not overwrite the child's own default design values.
    [WinFormsFact]
    public void Initialize_HostedChild_IgnoresInheritedVisibilityAndEnabledState()
    {
        using Control parent = new() { Visible = false, Enabled = false };
        using Control child = new();
        parent.Controls.Add(child);
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        host.Container.Add(child, "child");

        Assert.False(child.Visible);
        Assert.False(child.Enabled);
        var properties = TypeDescriptor.GetProperties(child);
        Assert.Equal(true, properties[nameof(Control.Visible)]!.GetValue(child));
        Assert.Equal(true, properties[nameof(Control.Enabled)]!.GetValue(child));
    }

    // Scenario: A new control takes its site name as text and is placed only by a parent designer.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void InitializeNewComponent_HostedControl_SetsTextAndHonorsCompatibleParent(bool compatibleParent)
    {
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        const string ControlName = "newControl";
        var control = (Control)host.CreateComponent(typeof(Control), ControlName);
        var designer = Assert.IsType<ControlDesigner>(host.GetDesigner(control));
        IComponent parent = host.CreateComponent(compatibleParent ? typeof(Panel) : typeof(Control), "container");
        Size initialSize = control.Size;
        Size requestedSize = new(80, 48);
        Hashtable defaults = new() { ["Parent"] = parent, ["Size"] = requestedSize };

        Assert.Empty(control.Text);
        Assert.Null(control.Parent);
        designer.InitializeNewComponent(defaults);

        Assert.Equal(ControlName, control.Text);
        Assert.Same(compatibleParent ? parent : null, control.Parent);
        Assert.Equal(compatibleParent ? requestedSize : initialSize, control.Size);
    }

    // Scenario: The location shown by the designer is relative to the scrollable content, not the viewport.
    [WinFormsTheory]
    [InlineData(false, 37, 59, 19, 17)]
    [InlineData(true, 60, 100, -4, -24)]
    public void Location_HostedControl_TranslatesBetweenDesignAndLiveCoordinates(
        bool isScrolled,
        int designX,
        int designY,
        int liveX,
        int liveY)
    {
        using Control parent = isScrolled ? new ScrollableParent() : new Control();
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        var control = (Control)host.CreateComponent(typeof(Control));
        parent.Controls.Add(control);
        if (parent is ScrollableParent scrollableParent)
        {
            Point offset = new(-23, -41);
            scrollableParent.ScrollTo(offset);
            Assert.Equal(offset, scrollableParent.AutoScrollPosition);
        }

        control.Location = new Point(37, 59);
        PropertyDescriptor location = TypeDescriptor.GetProperties(control)[nameof(Control.Location)]!;
        Assert.Equal(new Point(designX, designY), location.GetValue(control));

        Point requestedLocation = new(19, 17);
        location.SetValue(control, requestedLocation);

        Assert.Equal(new Point(liveX, liveY), control.Location);
        Assert.Equal(requestedLocation, location.GetValue(control));
    }

    // Scenario: The designer exposes an editable lock that is not part of the runtime control's properties.
    [WinFormsFact]
    public void Locked_HostedControl_IsBrowsableAndDesignOnly()
    {
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        var control = (Control)host.CreateComponent(typeof(Control));
        const string Locked = "Locked";
        PropertyDescriptor locked = TypeDescriptor.GetProperties(control)[Locked]!;

        Assert.True(locked.IsBrowsable);
        Assert.True(locked.DesignTimeOnly);
        Assert.Equal(false, locked.GetValue(control));
        locked.SetValue(control, true);
        Assert.Equal(true, locked.GetValue(control));
        locked.ResetValue(control);
        Assert.Equal(false, locked.GetValue(control));
        Assert.Null(TypeDescriptor.GetProperties(typeof(Control))[Locked]);
    }

    // Scenario: A context menu assigned through the property grid remains the control's actual context menu.
    [WinFormsFact]
    public void ContextMenuStrip_HostedControl_UsesRuntimeProperty()
    {
        using ContextMenuStrip menu = new();
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        var control = (Control)host.CreateComponent(typeof(Control));
        PropertyDescriptor contextMenu = TypeDescriptor.GetProperties(control)[nameof(Control.ContextMenuStrip)]!;

        contextMenu.SetValue(control, menu);
        Assert.Same(menu, contextMenu.GetValue(control));
        Assert.Same(menu, control.ContextMenuStrip);

        contextMenu.ResetValue(control);
        Assert.Null(contextMenu.GetValue(control));
        Assert.Null(control.ContextMenuStrip);
    }

    // Scenario: The base designer supplies alignment guides for all four edges and all four margins.
    [WinFormsFact]
    public void SnapLines_HostedControl_ReturnsDefaultEdgeAndMarginSet()
    {
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        var control = (Control)host.CreateComponent(typeof(Control));
        control.Size = new Size(80, 48);
        control.Margin = new Padding(left: 3, top: 5, right: 7, bottom: 9);
        var designer = Assert.IsType<ControlDesigner>(host.GetDesigner(control));

        (SnapLineType, string?, int, SnapLinePriority)[] expected =
        [
            (SnapLineType.Top, null, 0, SnapLinePriority.Low),
            (SnapLineType.Bottom, null, 47, SnapLinePriority.Low),
            (SnapLineType.Left, null, 0, SnapLinePriority.Low),
            (SnapLineType.Right, null, 79, SnapLinePriority.Low),
            (SnapLineType.Horizontal, SnapLine.MarginTop, -5, SnapLinePriority.Always),
            (SnapLineType.Horizontal, SnapLine.MarginBottom, 57, SnapLinePriority.Always),
            (SnapLineType.Vertical, SnapLine.MarginLeft, -3, SnapLinePriority.Always),
            (SnapLineType.Vertical, SnapLine.MarginRight, 87, SnapLinePriority.Always)
        ];

        var actual = designer.SnapLines.Cast<SnapLine>()
            .Select(line => (line.SnapLineType, line.Filter, line.Offset, line.Priority));
        Assert.Equal(expected.Order(), actual.Order());
    }

    // Scenario: Only children that remain both sited and parented are associated with the control.
    [WinFormsFact]
    public void AssociatedComponents_HostedControl_ReturnsOnlySitedChildren()
    {
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        var parent = (Control)host.CreateComponent(typeof(Control));
        var firstChild = (Control)host.CreateComponent(typeof(Control));
        using Control secondChild = new();
        host.Container.Add(secondChild, "secondChild");
        host.CreateComponent(typeof(Control)); // Sited in the same host, but not a child.
        using Control unsitedChild = new();
        var designer = Assert.IsType<ControlDesigner>(host.GetDesigner(parent));
        parent.Controls.AddRange([firstChild, unsitedChild, secondChild]);

        var associated = designer.AssociatedComponents.Cast<IComponent>().ToArray();
        Assert.Equal(2, associated.Length);
        Assert.Contains(firstChild, associated);
        Assert.Contains(secondChild, associated);

        parent.Controls.Remove(firstChild);
        Assert.Same(secondChild, Assert.Single(designer.AssociatedComponents));
        host.Container.Remove(secondChild);
        Assert.Null(secondChild.Site);
        Assert.Same(parent, secondChild.Parent);
        Assert.Empty(designer.AssociatedComponents);
    }

    private static IDesignerHost GetHost(DesignSurface surface)
    {
        Assert.Empty(surface.LoadErrors);
        return Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
    }

    /// <summary>
    ///  Provides a design root without installing the form designer's clipboard commands.
    /// </summary>
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component;

    /// <summary>
    ///  Loads the test component without creating a design view.
    /// </summary>
    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Sets up scroll offsets without creating a window handle.
    /// </summary>
    private sealed class ScrollableParent : ScrollableControl
    {
        public ScrollableParent()
        {
            Size = new Size(100, 100);
            AutoScrollMinSize = new Size(400, 400);
        }

        public void ScrollTo(Point offset) => SetDisplayRectLocation(offset.X, offset.Y);
    }
}
