// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the exact movement and resize permissions exposed by hosted control designers.
/// </summary>
public class SelectionRuleMaskTests
{
    private const SelectionRules MoveAndResize = SelectionRules.Visible | SelectionRules.Moveable | SelectionRules.AllSizeable;
    private const SelectionRules MoveOnly = SelectionRules.Visible | SelectionRules.Moveable;
    private const SelectionRules HorizontalResize = SelectionRules.LeftSizeable | SelectionRules.RightSizeable;

    // Scenario: Docking permits resizing only at the free edge, or not at all when filled.
    [WinFormsTheory]
    [InlineData(DockStyle.None, MoveAndResize)]
    [InlineData(DockStyle.Top, SelectionRules.Visible | SelectionRules.BottomSizeable)]
    [InlineData(DockStyle.Left, SelectionRules.Visible | SelectionRules.RightSizeable)]
    [InlineData(DockStyle.Right, SelectionRules.Visible | SelectionRules.LeftSizeable)]
    [InlineData(DockStyle.Bottom, SelectionRules.Visible | SelectionRules.TopSizeable)]
    [InlineData(DockStyle.Fill, SelectionRules.Visible)]
    public void SelectionRules_DockStyle_ReportsExactMask(DockStyle dock, SelectionRules expected)
    {
        using DesignSurface surface = new(typeof(SelectionRulesRoot));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var control = (Panel)host.CreateComponent(typeof(Panel));
        var designer = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(control));

        control.Dock = dock;

        Assert.Equal(expected, designer.SelectionRules);
    }

    // Scenario: A mirrored parent swaps the free horizontal edge in the designer's coordinates.
    [WinFormsTheory]
    [InlineData(DockStyle.Left, SelectionRules.LeftSizeable)]
    [InlineData(DockStyle.Right, SelectionRules.RightSizeable)]
    public void SelectionRules_MirroredParent_SwapsHorizontalDockEdge(DockStyle dock, SelectionRules edge)
    {
        using Form parent = new() { RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
        using DesignSurface surface = new(typeof(SelectionRulesRoot));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var panel = (Panel)host.CreateComponent(typeof(Panel));
        var designer = Assert.IsType<PanelDesigner>(host.GetDesigner(panel));
        parent.Controls.Add(panel);
        panel.Dock = dock;

        Assert.True(parent.IsMirrored);
        Assert.Equal(SelectionRules.Visible | edge, designer.SelectionRules);
    }

    // Scenario: Locking replaces the layout permissions; unlocking restores the original mask.
    [WinFormsTheory]
    [InlineData(DockStyle.None, MoveAndResize)]
    [InlineData(DockStyle.Bottom, SelectionRules.Visible | SelectionRules.TopSizeable)]
    public void SelectionRules_LockedProperty_OverridesAndRestoresLayoutMask(DockStyle dock, SelectionRules unlocked)
    {
        using DesignSurface surface = new(typeof(SelectionRulesRoot));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var control = (Panel)host.CreateComponent(typeof(Panel));
        var designer = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(control));
        control.Dock = dock;
        PropertyDescriptor locked = TypeDescriptor.GetProperties(control)["Locked"]!;
        Assert.Equal(unlocked, designer.SelectionRules);

        locked.SetValue(control, true);
        Assert.Equal(SelectionRules.Visible | SelectionRules.Locked, designer.SelectionRules);

        locked.SetValue(control, false);
        Assert.Equal(unlocked, designer.SelectionRules);
    }

    // Scenario: An autosized panel can be resized in GrowOnly mode but not in GrowAndShrink mode.
    [WinFormsTheory]
    [InlineData(AutoSizeMode.GrowOnly, MoveAndResize)]
    [InlineData(AutoSizeMode.GrowAndShrink, MoveOnly)]
    public void SelectionRules_PanelAutoSizeMode_ReportsExactMask(AutoSizeMode mode, SelectionRules autoSized)
    {
        using DesignSurface surface = new(typeof(SelectionRulesRoot));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var panel = (Panel)host.CreateComponent(typeof(Panel));
        var designer = Assert.IsType<PanelDesigner>(host.GetDesigner(panel));
        panel.AutoSizeMode = mode;
        Assert.Equal(MoveAndResize, designer.SelectionRules);

        panel.AutoSize = true;

        Assert.Equal(autoSized, designer.SelectionRules);
    }

    // Scenario: A label stays moveable when autosized, but loses all resize edges until autosize is disabled.
    [WinFormsFact]
    public void SelectionRules_LabelAutoSize_TogglesResizeEdges()
    {
        using DesignSurface surface = new(typeof(SelectionRulesRoot));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var label = (Label)host.CreateComponent(typeof(Label));
        var designer = Assert.IsType<LabelDesigner>(host.GetDesigner(label));

        label.AutoSize = true;
        Assert.Equal(MoveOnly, designer.SelectionRules);

        label.AutoSize = false;
        Assert.Equal(MoveAndResize, designer.SelectionRules);
    }

    // Scenario: Changing combo box style limits the height without removing horizontal resizing or movement.
    [WinFormsTheory]
    [InlineData(ComboBoxStyle.DropDown)]
    [InlineData(ComboBoxStyle.DropDownList)]
    public void SelectionRules_ComboBoxDropDownStyle_LimitsHeight(ComboBoxStyle style)
    {
        using DesignSurface surface = new(typeof(SelectionRulesRoot));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var comboBox = (ComboBox)host.CreateComponent(typeof(ComboBox));
        var designer = Assert.IsType<ComboBoxDesigner>(host.GetDesigner(comboBox));
        comboBox.DropDownStyle = ComboBoxStyle.Simple;
        Assert.Equal(MoveAndResize, designer.SelectionRules);

        comboBox.DropDownStyle = style;

        Assert.Equal(MoveOnly | HorizontalResize, designer.SelectionRules);
    }

    // Scenario: Editable inheritance preserves layout permissions; read-only inheritance removes them without setting Locked.
    [WinFormsTheory]
    [InlineData(InheritanceLevel.Inherited, MoveAndResize)]
    [InlineData(InheritanceLevel.InheritedReadOnly, SelectionRules.Visible)]
    public void SelectionRules_InheritanceLevel_ReportsExactMask(InheritanceLevel level, SelectionRules expected)
    {
        using DesignSurface surface = new(typeof(SelectionRulesRoot));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        Mock<IInheritanceService> inheritance = new(MockBehavior.Strict);
        inheritance.Setup(service => service.GetInheritanceAttribute(It.IsAny<Panel>()))
            .Returns(new InheritanceAttribute(level));
        host.AddService(typeof(IInheritanceService), inheritance.Object);
        var panel = (Panel)host.CreateComponent(typeof(Panel));
        var designer = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(panel));

        Assert.Equal(expected, designer.SelectionRules);
    }

    /// <summary>
    ///  Provides a design root without activating the Form designer's clipboard commands.
    /// </summary>
    [Designer(typeof(SelectionRulesRootDesigner), typeof(IRootDesigner))]
    private sealed class SelectionRulesRoot : Component
    {
    }

    /// <summary>
    ///  Hosts the component model without creating a design view.
    /// </summary>
    private sealed class SelectionRulesRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
