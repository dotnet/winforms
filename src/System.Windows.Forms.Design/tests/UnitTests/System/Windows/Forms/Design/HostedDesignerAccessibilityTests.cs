// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the accessible objects of controls sited in a design surface.
/// </summary>
public class HostedDesignerAccessibilityTests
{
    [WinFormsFact]
    public void AccessibilityObject_NavigatesToFirstAndLastChildDesigners()
    {
        // A hosted panel exposes its children's designer objects in control order.
        using DesignSurface surface = new(typeof(AccessibilityRootComponent));
        var host = GetHost(surface);
        var panel = Assert.IsType<Panel>(host.CreateComponent(typeof(Panel)));
        var first = AddButton(host, panel, "firstButton");
        var last = AddButton(host, panel, "lastButton");
        panel.CreateControl();

        var designer = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(panel));
        AccessibleObject accessiblePanel = designer.AccessibilityObject;
        AccessibleObject accessibleFirst = GetAccessibilityObject(host, first);
        AccessibleObject accessibleLast = GetAccessibilityObject(host, last);

        Assert.Same(accessiblePanel, designer.AccessibilityObject);
        Assert.Equal(2, accessiblePanel.GetChildCount());
        Assert.Same(accessibleFirst, accessiblePanel.GetChild(0));
        Assert.Same(accessibleLast, accessiblePanel.GetChild(1));
        Assert.Same(accessibleFirst, accessiblePanel.Navigate(AccessibleNavigation.FirstChild));
        Assert.Same(accessibleLast, accessiblePanel.Navigate(AccessibleNavigation.LastChild));
        Assert.Null(accessiblePanel.GetChild(-1));
        Assert.Null(accessiblePanel.GetChild(2));
    }

    [WinFormsFact]
    public void AccessibilityObject_ReportsControlIdentityAndCurrentScreenBounds()
    {
        // The designer reports the button's name and role and tracks its screen bounds when it moves.
        using DesignSurface surface = new(typeof(AccessibilityRootComponent));
        var host = GetHost(surface);
        var panel = Assert.IsType<Panel>(host.CreateComponent(typeof(Panel)));
        panel.Bounds = new Rectangle(25, 30, 180, 90);
        var button = AddButton(host, panel, "designButton");
        button.Text = "Runtime caption";
        button.Location = new Point(15, 10);
        panel.CreateControl();

        AccessibleObject accessiblePanel = GetAccessibilityObject(host, panel);
        AccessibleObject accessibleButton = GetAccessibilityObject(host, button);
        Rectangle panelBounds = panel.RectangleToScreen(panel.ClientRectangle);
        Assert.Equal(panelBounds, accessiblePanel.Bounds);
        AccessibleObject runtimeParent = Assert.IsAssignableFrom<AccessibleObject>(button.AccessibilityObject.Parent);
        Assert.Equal(runtimeParent.Bounds, Assert.IsAssignableFrom<AccessibleObject>(accessibleButton.Parent).Bounds);
        Assert.Equal("designButton", accessibleButton.Name);
        Assert.Equal(AccessibleRole.PushButton, accessibleButton.Role);
        Assert.Equal(panel.RectangleToScreen(button.Bounds), accessibleButton.Bounds);

        Rectangle originalBounds = accessibleButton.Bounds;
        button.Location = new Point(45, 25);
        Rectangle movedBounds = panel.RectangleToScreen(button.Bounds);
        Assert.NotEqual(originalBounds, movedBounds);
        Assert.Equal(movedBounds, accessibleButton.Bounds);
    }

    [WinFormsFact]
    public void AccessibilityObject_TracksSelectedControlsAndPrimarySelection()
    {
        // Both designer selections are exposed, but only the primary one is reported as focused.
        using DesignSurface surface = new(typeof(AccessibilityRootComponent));
        var host = GetHost(surface);
        var selection = GetSelectionService(surface);
        var panel = Assert.IsType<Panel>(host.CreateComponent(typeof(Panel)));
        var first = AddButton(host, panel, "firstButton");
        var second = AddButton(host, panel, "secondButton");
        panel.CreateControl();

        AccessibleObject accessiblePanel = GetAccessibilityObject(host, panel);
        AccessibleObject accessibleFirst = GetAccessibilityObject(host, first);
        AccessibleObject accessibleSecond = GetAccessibilityObject(host, second);

        selection.SetSelectedComponents(new[] { first }, SelectionTypes.Replace);
        selection.SetSelectedComponents(new[] { second }, SelectionTypes.Add);

        Assert.Same(first, selection.PrimarySelection);
        Assert.Same(accessibleFirst, accessiblePanel.GetFocused());
        Assert.Same(accessibleFirst, accessibleFirst.GetFocused());
        Assert.Same(accessibleFirst, accessibleFirst.GetSelected());
        Assert.Same(accessibleSecond, accessibleSecond.GetSelected());
        Assert.Equal(AccessibleStates.Selected, accessibleSecond.State & (AccessibleStates.Selected | AccessibleStates.Focused));
        Assert.Null(accessibleSecond.GetFocused());

        selection.SetSelectedComponents(new[] { second }, SelectionTypes.Replace);

        Assert.Same(accessibleSecond, accessiblePanel.GetFocused());
        Assert.Same(accessibleSecond, accessibleSecond.GetSelected());
        Assert.Equal(AccessibleStates.None, accessibleFirst.State & (AccessibleStates.Selected | AccessibleStates.Focused));
        Assert.Null(accessibleFirst.GetSelected());
        Assert.Null(accessibleFirst.GetFocused());
    }

    [WinFormsFact]
    public void AccessibilityObject_DoesNotClickButtonOrChangeDesignerSelection()
    {
        // Design-time actions must not trigger the button's runtime click or change the selection.
        using DesignSurface surface = new(typeof(AccessibilityRootComponent));
        var host = GetHost(surface);
        var selection = GetSelectionService(surface);
        var panel = Assert.IsType<Panel>(host.CreateComponent(typeof(Panel)));
        var button = AddButton(host, panel, "designButton");
        panel.CreateControl();
        selection.SetSelectedComponents(new[] { panel }, SelectionTypes.Replace);

        int clicks = 0;
        button.Click += (_, _) => clicks++;
        button.AccessibilityObject.DoDefaultAction();
        Assert.Equal(1, clicks);

        AccessibleObject accessibleButton = GetAccessibilityObject(host, button);
        Assert.Empty(accessibleButton.DefaultAction!);
        accessibleButton.DoDefaultAction();
        accessibleButton.Select(AccessibleSelection.TakeSelection | AccessibleSelection.TakeFocus);

        Assert.Equal(1, clicks);
        Assert.Same(panel, Assert.Single(selection.GetSelectedComponents().Cast<object>()));
        Assert.Same(panel, selection.PrimarySelection);
        Assert.False(button.Focused);
    }

    [WinFormsFact]
    public void AccessibilityObject_UsesRuntimeChildAfterDesignerDisposalAndRejectsRemovedIndex()
    {
        // Unsiting the button disposes its designer; removing the live button then invalidates its index.
        using DesignSurface surface = new(typeof(AccessibilityRootComponent));
        var host = GetHost(surface);
        var panel = Assert.IsType<Panel>(host.CreateComponent(typeof(Panel)));
        using var button = AddButton(host, panel, "designButton");
        panel.CreateControl();

        AccessibleObject accessiblePanel = GetAccessibilityObject(host, panel);
        var designer = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(button));
        Assert.Same(designer.AccessibilityObject, accessiblePanel.GetChild(0));

        host.Container.Remove(button);

        Assert.Throws<InvalidOperationException>(() => designer.Component);
        Assert.Null(host.GetDesigner(button));
        Assert.Equal(1, accessiblePanel.GetChildCount());
        Assert.Same(button.AccessibilityObject, accessiblePanel.GetChild(0));

        panel.Controls.Remove(button);

        Assert.Equal(0, accessiblePanel.GetChildCount());
        Assert.Null(accessiblePanel.GetChild(0));
        Assert.Null(accessiblePanel.Navigate(AccessibleNavigation.FirstChild));
        Assert.Null(accessiblePanel.Navigate(AccessibleNavigation.LastChild));
    }

    private static IDesignerHost GetHost(DesignSurface surface)
    {
        Assert.True(surface.IsLoaded, string.Join("; ", surface.LoadErrors.Cast<object>()));

        return Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
    }

    private static ISelectionService GetSelectionService(DesignSurface surface)
        => Assert.IsAssignableFrom<ISelectionService>(surface.GetService(typeof(ISelectionService)));

    private static Button AddButton(IDesignerHost host, Panel panel, string name)
    {
        var button = Assert.IsType<Button>(host.CreateComponent(typeof(Button), name));
        panel.Controls.Add(button);

        return button;
    }

    private static AccessibleObject GetAccessibilityObject(IDesignerHost host, Control control)
        => Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(control)).AccessibilityObject;

    /// <summary>
    ///  Supplies a nonvisual root for the hosted controls.
    /// </summary>
    [Designer(typeof(AccessibilityRootDesigner), typeof(IRootDesigner))]
    private sealed class AccessibilityRootComponent : Component;

    /// <summary>
    ///  Hosts the components without installing document commands.
    /// </summary>
    private sealed class AccessibilityRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
