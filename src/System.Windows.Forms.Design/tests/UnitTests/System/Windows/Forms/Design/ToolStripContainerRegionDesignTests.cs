// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Drawing.Design;
using System.Windows.Forms.Design.Behavior;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises the nested regions of a ToolStripContainer in a real designer host.
/// </summary>
public class ToolStripContainerRegionDesignTests
{
    // Each built-in region has a named nested site and exposes the same designer through the host and container.
    [WinFormsTheory]
    [InlineData(0, nameof(ToolStripContainer.ContentPanel), typeof(ToolStripContentPanelDesigner))]
    [InlineData(1, nameof(ToolStripContainer.LeftToolStripPanel), typeof(ToolStripPanelDesigner))]
    [InlineData(2, nameof(ToolStripContainer.RightToolStripPanel), typeof(ToolStripPanelDesigner))]
    [InlineData(3, nameof(ToolStripContainer.TopToolStripPanel), typeof(ToolStripPanelDesigner))]
    [InlineData(4, nameof(ToolStripContainer.BottomToolStripPanel), typeof(ToolStripPanelDesigner))]
    public void InternalControlDesigner_Region_ExposesNamedNestedDesigner(int index, string name, Type designerType)
    {
        using RegionDesign design = new();
        Control region = GetRegion(design.Container, index);

        ControlDesigner designer = Assert.IsAssignableFrom<ControlDesigner>(design.Designer.InternalControlDesigner(index));

        Assert.IsType(designerType, designer);
        Assert.Same(region, designer.Control);
        Assert.Same(design.Host.GetDesigner(region), designer);
        INestedSite site = Assert.IsAssignableFrom<INestedSite>(region.Site);
        Assert.Equal(name, site.Name);
        INestedContainer nestedContainer = Assert.IsAssignableFrom<INestedContainer>(site.Container);
        Assert.Same(design.Container, nestedContainer.Owner);
        Assert.Same(design.Container, region.Parent);
    }

    // Invalid indices must not alias an existing region or throw when the host contains all five designers.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(5)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void InternalControlDesigner_InvalidIndex_ReturnsNull(int index)
    {
        using RegionDesign design = new();

        Assert.Null(design.Designer.InternalControlDesigner(index));
    }

    // Edge regions accept ToolStrip variants, reject ordinary controls, and cannot be moved out of their container.
    [WinFormsTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EdgeRegion_ParentingPolicies_RestrictChildrenAndLockRegion(int index)
    {
        using RegionDesign design = new();
        var designer = Assert.IsType<ToolStripPanelDesigner>(design.Designer.InternalControlDesigner(index));
        using ToolStrip strip = new();
        using MenuStrip menu = new();
        using StatusStrip status = new();
        using Button button = new();
        using Panel panel = new();

        Assert.True(designer.CanParent(strip));
        Assert.True(designer.CanParent(menu));
        Assert.True(designer.CanParent(status));
        Assert.False(designer.CanParent(button));
        Assert.False(designer.CanParent(panel));
        Assert.False(designer.CanBeParentedTo(design.Designer));
        Assert.False(designer.CanBeParentedTo(design.Host.GetDesigner(design.Host.RootComponent)!));
        Assert.Equal(SelectionRules.Locked, designer.SelectionRules);
        Assert.False(designer.ParticipatesWithSnapLines);
        Assert.False(design.Designer.CanParent(strip));
        Assert.False(design.Designer.CanParent(button));
    }

    // Content accepts ordinary controls and strips but rejects ancestors; the region itself remains fixed to its container.
    [WinFormsFact]
    public void ContentRegion_ParentingPolicies_AcceptChildrenButPreventMovingRegion()
    {
        using RegionDesign design = new();
        var designer = Assert.IsType<ToolStripContentPanelDesigner>(design.Designer.InternalControlDesigner(0));
        using Button button = new();
        using ToolStrip strip = new();

        Assert.True(designer.CanParent(button));
        Assert.True(designer.CanParent(strip));
        Assert.False(designer.CanParent(design.Container));
        Assert.False(designer.CanBeParentedTo(design.Designer));
        Assert.False(designer.CanBeParentedTo(design.Host.GetDesigner(design.Host.RootComponent)!));
        Assert.True(designer.ParticipatesWithSnapLines);

        design.Container.ContentPanel.Controls.Add(button);
        Assert.Same(design.Container.ContentPanel, button.Parent);
        Assert.Contains(button, design.Designer.AssociatedComponents.Cast<Control>());
    }

    // A standalone panel remains moveable, unlike the locked edge regions inside a ToolStripContainer.
    [WinFormsFact]
    public void StandalonePanel_CanBeParentedToContainerDesigner()
    {
        using RegionDesign design = new();
        var panel = (ToolStripPanel)design.Host.CreateComponent(typeof(ToolStripPanel), "standalone");
        var designer = Assert.IsType<ToolStripPanelDesigner>(design.Host.GetDesigner(panel));

        Assert.True(designer.CanBeParentedTo(design.Designer));
        Assert.True(designer.SelectionRules.HasFlag(SelectionRules.Moveable));
    }

    // The container routes new children to the appropriate region instead of parenting them directly.
    [WinFormsTheory]
    [InlineData(typeof(Button), 0)]
    [InlineData(typeof(Panel), 0)]
    [InlineData(typeof(ToolStrip), 3)]
    [InlineData(typeof(MenuStrip), 3)]
    [InlineData(typeof(StatusStrip), 4)]
    public void Container_ChildRouting_UsesAppropriateRegion(Type childType, int expectedIndex)
    {
        using RegionDesign design = new();
        using Control child = (Control)Activator.CreateInstance(childType)!;

        Control parent = design.Designer.TestAccessor.Dynamic.GetParentForComponent(child);

        Assert.Same(GetRegion(design.Container, expectedIndex), parent);
    }

    // Each edge keeps strips in that edge and redirects ordinary controls into the content region.
    [WinFormsTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EdgeRegion_ChildRouting_RedirectsOrdinaryControlsToContent(int index)
    {
        using RegionDesign design = new();
        var designer = Assert.IsType<ToolStripPanelDesigner>(design.Designer.InternalControlDesigner(index));
        using ToolStrip strip = new();
        using Button button = new();

        Control stripParent = designer.TestAccessor.Dynamic.GetParentForComponent(strip);
        Control buttonParent = designer.TestAccessor.Dynamic.GetParentForComponent(button);

        Assert.Same(designer.Control, stripParent);
        Assert.Same(design.Container.ContentPanel, buttonParent);
    }

    // The container offers edges and margins, while the content offers only padding guides, independent of pixel offsets.
    [WinFormsFact]
    public void SnapLines_SeparateContainerEdgesFromContentPadding()
    {
        using RegionDesign design = new();
        var contentDesigner = Assert.IsType<ToolStripContentPanelDesigner>(design.Designer.InternalControlDesigner(0));
        SnapLine[] containerLines = design.Designer.SnapLines.Cast<SnapLine>().ToArray();
        SnapLine[] contentLines = contentDesigner.SnapLines.Cast<SnapLine>().ToArray();

        Assert.Equal(8, containerLines.Length);
        Assert.Equal(4, contentLines.Length);
        Assert.Equal(
            [SnapLineType.Top, SnapLineType.Bottom, SnapLineType.Left, SnapLineType.Right],
            containerLines.Where(line => line.Filter is null).Select(line => line.SnapLineType));
        Assert.Equal(
            [
                (SnapLineType.Horizontal, SnapLine.MarginTop),
                (SnapLineType.Horizontal, SnapLine.MarginBottom),
                (SnapLineType.Vertical, SnapLine.MarginLeft),
                (SnapLineType.Vertical, SnapLine.MarginRight)
            ],
            containerLines.Where(line => line.Filter is not null).Select(line => (line.SnapLineType, line.Filter)));
        Assert.Equal(
            [
                (SnapLineType.Vertical, SnapLine.PaddingLeft),
                (SnapLineType.Vertical, SnapLine.PaddingRight),
                (SnapLineType.Horizontal, SnapLine.PaddingTop),
                (SnapLineType.Horizontal, SnapLine.PaddingBottom)
            ],
            contentLines.Select(line => (line.SnapLineType, line.Filter)));
    }

    // A visible edge has a reusable selector; direct behavior calls expand/select and collapse/select its parent without real input.
    [WinFormsTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EdgeRegion_SelectionGlyph_TracksVisibilityExpansionAndSelection(int index)
    {
        using RegionDesign design = new();
        var designer = Assert.IsType<ToolStripPanelDesigner>(design.Designer.InternalControlDesigner(index));
        var glyph = Assert.IsType<ToolStripPanelSelectionGlyph>(designer.GetGlyph());
        var behavior = Assert.IsType<ToolStripPanelSelectionBehavior>(glyph.Behavior);
        var selection = (ISelectionService)design.Surface.GetService(typeof(ISelectionService))!;

        Assert.Same(designer.Control, glyph.RelatedComponent);
        Assert.Equal(index == 3, glyph.IsExpanded);
        selection.SetSelectedComponents(new[] { design.Container }, SelectionTypes.Replace);
        Assert.Contains(glyph, design.SelectionManager.BodyGlyphAdorner.Glyphs.Cast<Glyph>());
        designer.Control.Visible = false;
        design.SelectionManager.Refresh();
        Assert.Null(designer.GetGlyph());
        Assert.DoesNotContain(glyph, design.SelectionManager.BodyGlyphAdorner.Glyphs.Cast<Glyph>());
        designer.Control.Visible = true;
        design.SelectionManager.Refresh();
        Assert.Same(glyph, designer.GetGlyph());
        Assert.Contains(glyph, design.SelectionManager.BodyGlyphAdorner.Glyphs.Cast<Glyph>());

        selection.SetSelectedComponents(new[] { designer.Control }, SelectionTypes.Replace);
        if (glyph.IsExpanded)
        {
            behavior.OnMouseDown(glyph, MouseButtons.Left, Point.Empty);
            Assert.False(glyph.IsExpanded);
            Assert.Same(design.Container, selection.PrimarySelection);
        }

        selection.SetSelectedComponents(new[] { design.Container }, SelectionTypes.Replace);
        Assert.Equal(Padding.Empty, designer.Control.Padding);
        behavior.OnMouseDown(glyph, MouseButtons.Right, Point.Empty);
        Assert.False(glyph.IsExpanded);
        Assert.Same(design.Container, selection.PrimarySelection);

        behavior.OnMouseDown(glyph, MouseButtons.Left, Point.Empty);
        Assert.True(glyph.IsExpanded);
        Padding padding = designer.Control.Padding;
        int inwardPadding = designer.Control.Dock switch
        {
            DockStyle.Top => padding.Bottom,
            DockStyle.Bottom => padding.Top,
            DockStyle.Left => padding.Right,
            DockStyle.Right => padding.Left,
            _ => throw new InvalidOperationException()
        };
        Assert.True(inwardPadding > 0);
        Assert.Same(designer.Control, selection.PrimarySelection);
        Assert.True(selection.GetComponentSelected(designer.Control));

        behavior.OnMouseDown(glyph, MouseButtons.Left, Point.Empty);
        Assert.False(glyph.IsExpanded);
        Assert.Equal(Padding.Empty, designer.Control.Padding);
        Assert.Same(design.Container, selection.PrimarySelection);
        Assert.False(selection.GetComponentSelected(designer.Control));
    }

    // Moving a hosted strip across horizontal and vertical regions preserves its site, undocked state and item ownership.
    [WinFormsTheory]
    [InlineData(3, 4)]
    [InlineData(4, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    public void MoveToolStrip_BetweenRegions_PreservesDockSiteAndItemOwner(int sourceIndex, int targetIndex)
    {
        using RegionDesign design = new();
        var strip = (ToolStrip)design.Host.CreateComponent(typeof(ToolStrip), "tools");
        using ToolStripButton item = new("Action");
        strip.Items.Add(item);
        var source = (ToolStripPanel)GetRegion(design.Container, sourceIndex);
        var target = (ToolStripPanel)GetRegion(design.Container, targetIndex);
        source.Controls.Add(strip);
        ISite? site = strip.Site;
        IDesigner? stripDesigner = design.Host.GetDesigner(strip);
        PropertyDescriptor dock = TypeDescriptor.GetProperties(strip)[nameof(Control.Dock)]!;
        var targetDesigner = Assert.IsType<ToolStripPanelDesigner>(design.Host.GetDesigner(target));
        var glyph = Assert.IsType<ToolStripPanelSelectionGlyph>(targetDesigner.GetGlyph());
        var behavior = Assert.IsType<ToolStripPanelSelectionBehavior>(glyph.Behavior);
        var changes = (IComponentChangeService)design.Surface.GetService(typeof(IComponentChangeService))!;
        List<object?> changing = [];
        List<object?> changed = [];
        changes.ComponentChanging += (_, e) => changing.Add(e.Component);
        changes.ComponentChanged += (_, e) => changed.Add(e.Component);
        var selection = (ISelectionService)design.Surface.GetService(typeof(ISelectionService))!;
        List<IComponent> moving = [strip];
        List<DesignerTransactionCloseEventArgs> transactions = [];
        design.Host.TransactionClosed += (_, e) =>
        {
            if (e.LastTransaction)
            {
                transactions.Add(e);
            }
        };

        Assert.Equal(DockStyle.None, strip.Dock);
        Assert.Same(source, strip.Parent);

        // Call the same move worker as the drop behavior without starting an OLE drag operation.
        behavior.TestAccessor.Dynamic.ReParentControls(moving, false);

        Assert.DoesNotContain(strip, source.Controls.Cast<Control>());
        Assert.Contains(strip, target.Controls.Cast<Control>());
        Assert.Same(target, strip.Parent);
        Assert.Equal(DockStyle.None, strip.Dock);
        Assert.Equal(DockStyle.None, dock.GetValue(strip));
        Assert.Same(site, strip.Site);
        Assert.Equal("tools", strip.Site!.Name);
        Assert.Same(stripDesigner, design.Host.GetDesigner(strip));
        Assert.Same(strip, item.Owner);
        Assert.Same(strip, item.GetCurrentParent());
        Assert.Contains(item, strip.Items.Cast<ToolStripItem>());
        Assert.Contains(strip, design.Designer.AssociatedComponents.Cast<Control>());
        Assert.Contains(source, changing);
        Assert.Contains(target, changing);
        Assert.Contains(source, changed);
        Assert.Contains(target, changed);
        Assert.Same(strip, selection.PrimarySelection);
        Assert.False(design.Host.InTransaction);
        Assert.True(Assert.Single(transactions).TransactionCommitted);
    }

    // A multi-strip move processes every strip once and selects both instead of moving the first strip repeatedly.
    [WinFormsFact]
    public void MoveToolStrips_BetweenRegions_MovesAndSelectsEveryStrip()
    {
        using RegionDesign design = new();
        var first = (ToolStrip)design.Host.CreateComponent(typeof(ToolStrip), "first");
        var second = (ToolStrip)design.Host.CreateComponent(typeof(ToolStrip), "second");
        using ToolStripButton firstItem = new("First action");
        using ToolStripButton secondItem = new("Second action");
        first.Items.Add(firstItem);
        second.Items.Add(secondItem);
        ToolStripPanel source = design.Container.TopToolStripPanel;
        ToolStripPanel target = design.Container.LeftToolStripPanel;
        source.Controls.Add(first);
        source.Controls.Add(second);
        ISite? firstSite = first.Site;
        ISite? secondSite = second.Site;
        var designer = Assert.IsType<ToolStripPanelDesigner>(design.Host.GetDesigner(target));
        var glyph = Assert.IsType<ToolStripPanelSelectionGlyph>(designer.GetGlyph());
        var behavior = Assert.IsType<ToolStripPanelSelectionBehavior>(glyph.Behavior);
        var selection = (ISelectionService)design.Surface.GetService(typeof(ISelectionService))!;
        List<IComponent> moving = [first, second];
        List<Control?> added = [];
        target.ControlAdded += (_, e) => added.Add(e.Control);
        List<DesignerTransactionCloseEventArgs> transactions = [];
        design.Host.TransactionClosed += (_, e) =>
        {
            if (e.LastTransaction)
            {
                transactions.Add(e);
            }
        };

        behavior.TestAccessor.Dynamic.ReParentControls(moving, false);

        Assert.Empty(source.Controls);
        Assert.Equal(new[] { first, second }, added);
        Assert.Same(target, first.Parent);
        Assert.Same(target, second.Parent);
        Assert.Equal(DockStyle.None, first.Dock);
        Assert.Equal(DockStyle.None, second.Dock);
        Assert.Same(firstSite, first.Site);
        Assert.Same(secondSite, second.Site);
        Assert.Same(first, firstItem.Owner);
        Assert.Same(second, secondItem.Owner);
        Assert.Equal(2, selection.SelectionCount);
        Assert.True(selection.GetComponentSelected(first));
        Assert.True(selection.GetComponentSelected(second));
        Assert.False(design.Host.InTransaction);
        Assert.True(Assert.Single(transactions).TransactionCommitted);
    }

    // Non-strip siblings stay in content and never retain the primary selection when the strips move to an edge.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void MoveToolStrips_MixedChildren_SelectsOnlyMovedStrips(bool ordinaryControlFirst)
    {
        using RegionDesign design = new();
        var button = (Button)design.Host.CreateComponent(typeof(Button), "button");
        var first = (ToolStrip)design.Host.CreateComponent(typeof(ToolStrip), "first");
        var second = (ToolStrip)design.Host.CreateComponent(typeof(ToolStrip), "second");
        ToolStripContentPanel source = design.Container.ContentPanel;
        source.Controls.AddRange([button, first, second]);
        ToolStripPanel target = design.Container.BottomToolStripPanel;
        var designer = Assert.IsType<ToolStripPanelDesigner>(design.Host.GetDesigner(target));
        var glyph = Assert.IsType<ToolStripPanelSelectionGlyph>(designer.GetGlyph());
        var behavior = Assert.IsType<ToolStripPanelSelectionBehavior>(glyph.Behavior);
        var selection = (ISelectionService)design.Surface.GetService(typeof(ISelectionService))!;
        List<IComponent> moving = ordinaryControlFirst ? [button, first, second] : [first, button, second];
        selection.SetSelectedComponents(moving, SelectionTypes.Replace);

        behavior.TestAccessor.Dynamic.ReParentControls(moving, false);

        Assert.Same(source, button.Parent);
        Assert.Same(button, Assert.Single(source.Controls));
        Assert.Same(target, first.Parent);
        Assert.Same(target, second.Parent);
        Assert.Equal(2, selection.SelectionCount);
        Assert.Same(first, selection.PrimarySelection);
        Assert.True(selection.GetComponentSelected(first));
        Assert.True(selection.GetComponentSelected(second));
        Assert.False(selection.GetComponentSelected(button));
    }

    // An empty or entirely non-strip move leaves the content and its selection untouched.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MoveToolStrips_NoStrips_PreservesSelection(bool includeOrdinaryControl)
    {
        using RegionDesign design = new();
        var button = (Button)design.Host.CreateComponent(typeof(Button), "button");
        design.Container.ContentPanel.Controls.Add(button);
        ToolStripPanel target = design.Container.BottomToolStripPanel;
        var designer = Assert.IsType<ToolStripPanelDesigner>(design.Host.GetDesigner(target));
        var glyph = Assert.IsType<ToolStripPanelSelectionGlyph>(designer.GetGlyph());
        var behavior = Assert.IsType<ToolStripPanelSelectionBehavior>(glyph.Behavior);
        var selection = (ISelectionService)design.Surface.GetService(typeof(ISelectionService))!;
        selection.SetSelectedComponents(new[] { button }, SelectionTypes.Replace);
        List<IComponent> moving = includeOrdinaryControl ? [button] : [];

        behavior.TestAccessor.Dynamic.ReParentControls(moving, false);

        Assert.Same(design.Container.ContentPanel, button.Parent);
        Assert.Empty(target.Controls);
        Assert.Same(button, selection.PrimarySelection);
        Assert.Equal(1, selection.SelectionCount);
        Assert.False(design.Host.InTransaction);
    }

    private static Control GetRegion(ToolStripContainer container, int index)
        => index switch
        {
            0 => container.ContentPanel,
            1 => container.LeftToolStripPanel,
            2 => container.RightToolStripPanel,
            3 => container.TopToolStripPanel,
            4 => container.BottomToolStripPanel,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

    /// <summary>
    ///  Hosts the production designers without the clipboard-reading DocumentDesigner and CommandSet of a Form root.
    /// </summary>
    private sealed class RegionDesign : IDisposable
    {
        private readonly DesignerFrame? _frame;

        public RegionDesign()
        {
            try
            {
                Surface.BeginLoad(typeof(RegionRoot));
                Assert.True(Surface.IsLoaded);
                Assert.Empty(Surface.LoadErrors);
                Host = (IDesignerHost)Surface.GetService(typeof(IDesignerHost))!;
                // Keep the real glyph path from changing the native cursor during selection refresh.
                Mock<IToolboxService> toolbox = new();
                toolbox.Setup(service => service.SetCursor()).Returns(true);
                Host.AddService(typeof(IToolboxService), toolbox.Object);
                _frame = new DesignerFrame(Host.RootComponent.Site!);
                _frame.Initialize((Control)Host.RootComponent);
                BehaviorService behavior = new(Surface, _frame);
                Host.AddService(typeof(BehaviorService), behavior);
                SelectionManager = new SelectionManager(Surface, behavior);
                Host.AddService(typeof(SelectionManager), SelectionManager);
                Container = (ToolStripContainer)Host.CreateComponent(typeof(ToolStripContainer), "container");
                Designer = Assert.IsType<ToolStripContainerDesigner>(Host.GetDesigner(Container));
                ((Control)Host.RootComponent).Controls.Add(Container);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public DesignSurface Surface { get; } = new();
        public IDesignerHost Host { get; }
        public ToolStripContainer Container { get; }
        public ToolStripContainerDesigner Designer { get; }
        public SelectionManager SelectionManager { get; }

        public void Dispose()
        {
            try
            {
                Surface.Dispose();
            }
            finally
            {
                _frame?.Dispose();
            }
        }
    }

    /// <summary>
    ///  Provides a control tree without installing the document editing commands of a Form or UserControl root.
    /// </summary>
    [Designer(typeof(RegionRootDesigner), typeof(IRootDesigner))]
    private sealed class RegionRoot : Control
    {
    }

    /// <summary>
    ///  Supplies the root-designer contract without creating a document view or clipboard commands.
    /// </summary>
    private sealed class RegionRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology)
            => throw new NotSupportedException();
    }
}
