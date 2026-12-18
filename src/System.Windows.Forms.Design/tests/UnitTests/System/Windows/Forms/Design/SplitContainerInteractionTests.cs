// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Drawing.Design;
using System.Windows.Forms.Design.Behavior;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the panel and splitter interactions of a hosted split container.
/// </summary>
public class SplitContainerInteractionTests
{
    [WinFormsFact]
    public void InternalPanelDesigners_RouteToolboxChildrenToTheSelectedPanel()
    {
        // Toolbox insertion goes to the default or selected panel, never directly to the container.
        using DesignSurface surface = new(typeof(DesignRoot));
        var host = surface.GetRequiredService<IDesignerHost>();
        SplitContainer split = CreateSplitContainer(host);
        var designer = Assert.IsType<SplitContainerDesigner>(host.GetDesigner(split));

        Assert.Equal(2, designer.NumberOfInternalControlDesigners());
        var panel1Designer = Assert.IsType<SplitterPanelDesigner>(designer.InternalControlDesigner(0));
        var panel2Designer = Assert.IsType<SplitterPanelDesigner>(designer.InternalControlDesigner(1));
        Assert.Same(split.Panel1, panel1Designer.Control);
        Assert.Same(split.Panel2, panel2Designer.Control);
        Assert.Null(designer.InternalControlDesigner(-1));
        Assert.Null(designer.InternalControlDesigner(2));

        ToolboxItem tool = new(typeof(Button));
        designer.TestAccessor.Dynamic.CreateTool(tool);
        var firstChild = Assert.IsType<Button>(Assert.Single(split.Panel1.Controls));
        Assert.Empty(split.Panel2.Controls);
        Assert.False(designer.CanParent(firstChild));
        Assert.True(panel1Designer.CanParent(firstChild));
        Assert.True(panel2Designer.CanParent(firstChild));
        Assert.False(panel2Designer.CanParent(split));

        var selection = surface.GetRequiredService<ISelectionService>();
        selection.SetSelectedComponents(new object[] { split.Panel2 }, SelectionTypes.Replace);
        designer.TestAccessor.Dynamic.CreateTool(tool);

        var secondChild = Assert.IsType<Button>(Assert.Single(split.Panel2.Controls));
        Assert.Same(split.Panel2, secondChild.Parent);
        Assert.Same(firstChild, Assert.Single(split.Panel1.Controls));
    }

    [WinFormsFact]
    public void OrientationAndSplitterMovement_RefreshPanelBodyGlyphs()
    {
        // Changing orientation redraws both panel glyphs; moving hides and then restores selection glyphs.
        using DesignSurface surface = new(typeof(DesignRoot));
        var host = surface.GetRequiredService<IDesignerHost>();
        var root = Assert.IsType<DesignRoot>(host.RootComponent);
        using DesignerFrame frame = new(root.Site!) { Visible = false };
        frame.Initialize(root);
        host.AddService<IOverlayService>(frame);

        try
        {
            VerifyGlyphRefresh(surface, host, frame);
        }
        finally
        {
            host.RemoveService<IOverlayService>();
        }
    }

    private static void VerifyGlyphRefresh(DesignSurface surface, IDesignerHost host, DesignerFrame frame)
    {
        Mock<IToolboxService> toolbox = new();
        toolbox.Setup(service => service.SetCursor()).Returns(true);
        host.AddService(toolbox.Object);

        using BehaviorService behavior = new(surface, frame);
        using SelectionManager manager = new(surface, behavior);
        host.AddService(behavior);
        host.AddService(manager);
        try
        {
            VerifyGlyphRefresh(host, behavior, manager);
        }
        finally
        {
            host.RemoveService<SelectionManager>();
            host.RemoveService<BehaviorService>();
        }
    }

    private static void VerifyGlyphRefresh(IDesignerHost host, BehaviorService behavior, SelectionManager manager)
    {
        SplitContainer split = CreateSplitContainer(host);
        var selection = host.GetRequiredService<ISelectionService>();
        selection.SetSelectedComponents(new object[] { split }, SelectionTypes.Replace);

        Assert.Equal(Orientation.Vertical, split.Orientation);
        Rectangle vertical1 = AssertPanelGlyphBounds(manager, behavior, split.Panel1);
        Rectangle vertical2 = AssertPanelGlyphBounds(manager, behavior, split.Panel2);
        Assert.NotEmpty(manager.SelectionGlyphAdorner.Glyphs);
        Assert.Contains(manager.BodyGlyphAdorner.Glyphs.Cast<ControlBodyGlyph>(), glyph => glyph.RelatedComponent == split);

        PropertyDescriptor orientation = TypeDescriptor.GetProperties(split)[nameof(SplitContainer.Orientation)]!;
        orientation.SetValue(split, Orientation.Horizontal);

        Assert.Equal(Orientation.Horizontal, split.Orientation);
        Rectangle horizontal1 = AssertPanelGlyphBounds(manager, behavior, split.Panel1);
        Rectangle horizontal2 = AssertPanelGlyphBounds(manager, behavior, split.Panel2);
        Assert.NotEqual(vertical1, horizontal1);
        Assert.NotEqual(vertical2, horizontal2);
        Assert.True(manager.SelectionGlyphAdorner.Enabled);
        Assert.True(manager.BodyGlyphAdorner.Enabled);
        ControlBodyGlyph[] panelGlyphs = [.. manager.BodyGlyphAdorner.Glyphs.Cast<ControlBodyGlyph>()
            .Where(glyph => glyph.RelatedComponent is SplitterPanel)];

        int nextDistance = split.SplitterDistance + 10;
        var moving = new SplitterCancelEventArgs(mouseCursorX: 0, mouseCursorY: 0, splitX: 0, splitY: nextDistance);
        split.OnSplitterMoving(moving);

        Assert.False(moving.Cancel);
        Assert.False(manager.SelectionGlyphAdorner.Enabled);
        Assert.True(manager.BodyGlyphAdorner.Enabled);
        Assert.Equal(panelGlyphs, manager.BodyGlyphAdorner.Glyphs.Cast<ControlBodyGlyph>());

        split.SplitterDistance = nextDistance;

        Assert.Equal(nextDistance, split.SplitterDistance);
        Assert.True(manager.SelectionGlyphAdorner.Enabled);
        Assert.True(manager.BodyGlyphAdorner.Enabled);
        Assert.NotEmpty(manager.SelectionGlyphAdorner.Glyphs);
        Assert.Contains(manager.BodyGlyphAdorner.Glyphs.Cast<ControlBodyGlyph>(), glyph => glyph.RelatedComponent == split);
        Assert.NotEqual(horizontal1, AssertPanelGlyphBounds(manager, behavior, split.Panel1));
        Assert.NotEqual(horizontal2, AssertPanelGlyphBounds(manager, behavior, split.Panel2));
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SplitterHitTest_RequiresAnEditableSelectedContainer(bool inheritedReadOnly)
    {
        // Selection opens the splitter to native interaction only when it is editable.
        using DesignSurface surface = new(typeof(DesignRoot));
        var host = surface.GetRequiredService<IDesignerHost>();
        SplitContainer split = CreateSplitContainer(host, inheritedReadOnly);
        var designer = Assert.IsType<SplitContainerDesigner>(host.GetDesigner(split));
        Point splitterPoint = split.SplitterRectangle.Location;
        var selection = surface.GetRequiredService<ISelectionService>();
        selection.SetSelectedComponents(new object[] { split.Panel1 }, SelectionTypes.Replace);
        Assert.False((bool)designer.TestAccessor.Dynamic.GetHitTest(splitterPoint));

        selection.SetSelectedComponents(new object[] { split }, SelectionTypes.Replace);
        Assert.Equal(!inheritedReadOnly, (bool)designer.TestAccessor.Dynamic.GetHitTest(splitterPoint));

        selection.SetSelectedComponents(new object[] { host.RootComponent }, SelectionTypes.Replace);
        Assert.False((bool)designer.TestAccessor.Dynamic.GetHitTest(splitterPoint));
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToolboxDrag_OnlyEditablePanelsAcceptTheSameTool(bool inheritedReadOnly)
    {
        // The container rejects drag entry. The same payload can create a button in either editable panel,
        // but each read-only panel rejects it at drag entry, drag over, and drop.
        using DesignSurface surface = new(typeof(DesignRoot));
        var host = surface.GetRequiredService<IDesignerHost>();
        Mock<IUIService> ui = new(MockBehavior.Strict);
        ui.SetupGet(service => service.Styles).Returns(new Hashtable());
        host.AddService(ui.Object);

        SplitContainer split = CreateSplitContainer(host, inheritedReadOnly);
        var designer = Assert.IsType<SplitContainerDesigner>(host.GetDesigner(split));
        DataObject payload = new();
        ToolboxItem tool = new(typeof(Button));
        Mock<IToolboxService> toolbox = new();
        toolbox.Setup(service => service.DeserializeToolboxItem(payload, host)).Returns(tool);
        host.AddService(toolbox.Object);

        DragEventArgs containerDrag = CreateToolboxDrag(payload);
        designer.TestAccessor.Dynamic.OnDragEnter(containerDrag);
        Assert.Equal(DragDropEffects.None, containerDrag.Effect);
        Assert.Empty(host.Container.Components.OfType<Button>());

        for (int i = 0; i < 2; i++)
        {
            var panelDesigner = Assert.IsType<SplitterPanelDesigner>(designer.InternalControlDesigner(i));

            DragEventArgs enter = CreateToolboxDrag(payload);
            panelDesigner.TestAccessor.Dynamic.OnDragEnter(enter);
            Assert.Equal(inheritedReadOnly ? DragDropEffects.None : DragDropEffects.Move, enter.Effect);

            DragEventArgs over = CreateToolboxDrag(payload);
            panelDesigner.TestAccessor.Dynamic.OnDragOver(over);
            Assert.Equal(inheritedReadOnly ? DragDropEffects.None : DragDropEffects.Copy, over.Effect);

            DragEventArgs drop = CreateToolboxDrag(payload);
            panelDesigner.TestAccessor.Dynamic.OnDragDrop(drop);
            if (inheritedReadOnly)
            {
                Assert.Equal(DragDropEffects.None, drop.Effect);
                Assert.Empty(panelDesigner.Control.Controls);
            }
            else
            {
                Assert.IsType<Button>(Assert.Single(panelDesigner.Control.Controls));
            }
        }

        toolbox.Verify(service => service.DeserializeToolboxItem(payload, host),
            inheritedReadOnly ? Times.Never() : Times.Exactly(2));
    }

    private static SplitContainer CreateSplitContainer(IDesignerHost host, bool inheritedReadOnly = false)
    {
        if (inheritedReadOnly)
        {
            Mock<IInheritanceService> inheritance = new();
            inheritance.Setup(service => service.GetInheritanceAttribute(It.IsAny<IComponent>()))
                .Returns((IComponent component) => component is SplitContainer
                    ? InheritanceAttribute.InheritedReadOnly
                    : InheritanceAttribute.NotInherited);
            host.AddService(inheritance.Object);
        }

        var split = (SplitContainer)host.CreateComponent(typeof(SplitContainer));
        split.Size = new Size(240, 180);
        split.Parent = (Control)host.RootComponent;

        return split;
    }

    private static DragEventArgs CreateToolboxDrag(DataObject payload)
        => new(
            data: payload,
            keyState: 0,
            x: 10,
            y: 10,
            allowedEffect: DragDropEffects.Move | DragDropEffects.Copy,
            effect: DragDropEffects.Move);

    private static Rectangle AssertPanelGlyphBounds(SelectionManager manager, BehaviorService behavior, SplitterPanel panel)
    {
        Rectangle bounds = behavior.ControlRectInAdornerWindow(panel);
        ControlBodyGlyph[] glyphs = [.. manager.BodyGlyphAdorner.Glyphs.Cast<ControlBodyGlyph>()
            .Where(glyph => glyph.RelatedComponent == panel)];
        Assert.Contains(glyphs, glyph => glyph.Bounds == bounds);

        return bounds;
    }

    /// <summary>
    ///  Provides a control tree without using the clipboard-aware document designer.
    /// </summary>
    [Designer(typeof(DesignRootDesigner), typeof(IRootDesigner))]
    private sealed class DesignRoot : Control
    {
    }

    /// <summary>
    ///  Hosts the design tree without installing document commands.
    /// </summary>
    private sealed class DesignRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => Component;
    }
}
