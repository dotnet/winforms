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
///  Exercises parenting and toolbox drag policies on a hosted design surface.
/// </summary>
public class ParentControlDesignerHostedTests
{
    [WinFormsFact]
    public void CanParent_RejectsAncestorAndAcceptsUnrelatedControl()
    {
        // Both overloads accept an unrelated control but reject a move that would create a parenting cycle.
        using HostedSurface surface = new();
        DesignPanel ancestor = surface.Create<DesignPanel>(surface.Root);
        DesignPanel parent = surface.Create<DesignPanel>(ancestor);
        DesignPanel candidate = surface.Create<DesignPanel>(surface.Root);
        ContainerDesigner designer = surface.GetContainerDesigner(parent);

        Assert.True(designer.CanParent(candidate));
        Assert.True(designer.CanParent(surface.GetContainerDesigner(candidate)));
        Assert.False(designer.CanParent(ancestor));
        Assert.False(designer.CanParent(surface.GetContainerDesigner(ancestor)));
    }

    [WinFormsFact]
    public void CreateTool_WithoutBounds_UsesDefaultSizeAndOffsetsFromSelection()
    {
        // With no supplied bounds, the first tool starts at the container origin and the next offsets from it.
        using HostedSurface surface = new(useSnapLines: false);
        DesignPanel parent = surface.Create<DesignPanel>(surface.Root);
        ContainerDesigner designer = surface.GetContainerDesigner(parent);
        designer.SetGridSize(new Size(10, 12));
        ISelectionService selection = (ISelectionService)surface.Host.GetService(typeof(ISelectionService))!;
        selection.SetSelectedComponents(new[] { parent });
        ToolboxItem tool = new(typeof(ToolControl));

        designer.CreateFromToolbox(tool);
        ToolControl first = Assert.IsType<ToolControl>(Assert.Single(parent.Controls));
        Assert.Equal(new Rectangle(Point.Empty, ToolControl.ToolSize), first.Bounds);
        Assert.Same(first, selection.PrimarySelection);

        designer.CreateFromToolbox(tool);
        ToolControl second = Assert.IsType<ToolControl>(selection.PrimarySelection);
        Assert.NotSame(first, second);
        Assert.Same(parent, second.Parent);
        Assert.Equal(new Rectangle(new Point(10, 12), ToolControl.ToolSize), second.Bounds);
    }

    [WinFormsTheory]
    [InlineData(true, false, 25, 18, 20, 12)]
    [InlineData(true, true, 26, 19, 30, 24)]
    [InlineData(false, true, 26, 19, 26, 19)]
    public void CreateTool_WithLocation_SnapsOnlyWhenEnabled(
        bool snapToGrid, bool drawGrid, int x, int y, int expectedX, int expectedY)
    {
        // Location-only insertion rounds on the hidden or visible grid without changing the tool's default size.
        using HostedSurface surface = new(useSnapLines: false);
        DesignPanel parent = surface.Create<DesignPanel>(surface.Root);
        ContainerDesigner designer = surface.GetContainerDesigner(parent);
        designer.SetGridSize(new Size(10, 12));
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(parent);
        PropertyDescriptor drawGridProperty = properties["DrawGrid"]!;
        drawGridProperty.SetValue(parent, drawGrid);
        properties["SnapToGrid"]!.SetValue(parent, snapToGrid);
        Assert.Equal(drawGrid, drawGridProperty.GetValue(parent));

        designer.CreateFromToolbox(new ToolboxItem(typeof(ToolControl)), parent.PointToScreen(new Point(x, y)));

        ToolControl control = Assert.IsType<ToolControl>(Assert.Single(parent.Controls));
        Assert.Equal(new Rectangle(new Point(expectedX, expectedY), ToolControl.ToolSize), control.Bounds);
    }

    [WinFormsFact]
    public void CreateTool_WithBounds_SnapsLocationButPreservesRequestedSize()
    {
        // Drawing explicit bounds should not round the requested size to a grid multiple.
        using HostedSurface surface = new(useSnapLines: false);
        DesignPanel parent = surface.Create<DesignPanel>(surface.Root);
        ContainerDesigner designer = surface.GetContainerDesigner(parent);
        designer.SetGridSize(new Size(10, 12));
        Size requestedSize = new(27, 35);

        designer.CreateFromToolbox(
            new ToolboxItem(typeof(ToolControl)),
            new Rectangle(parent.PointToScreen(new Point(26, 19)), requestedSize));

        ToolControl control = Assert.IsType<ToolControl>(Assert.Single(parent.Controls));
        Assert.Equal(new Rectangle(new Point(30, 24), requestedSize), control.Bounds);
    }

    [WinFormsFact]
    public void SnapLines_UsesAllFourAsymmetricPaddingEdges()
    {
        // Container padding contributes matching, always-active snap lines at each usable edge.
        using HostedSurface surface = new();
        DesignPanel parent = surface.Create<DesignPanel>(surface.Root);
        parent.ClientSize = new Size(200, 150);
        parent.Padding = new Padding(left: 7, top: 11, right: 13, bottom: 17);
        ContainerDesigner designer = surface.GetContainerDesigner(parent);
        SnapLine[] lines = designer.SnapLines.Cast<SnapLine>().ToArray();

        AssertPaddingLine(SnapLineType.Vertical, SnapLine.PaddingLeft, 7);
        AssertPaddingLine(SnapLineType.Vertical, SnapLine.PaddingRight, 187);
        AssertPaddingLine(SnapLineType.Horizontal, SnapLine.PaddingTop, 11);
        AssertPaddingLine(SnapLineType.Horizontal, SnapLine.PaddingBottom, 133);

        void AssertPaddingLine(SnapLineType type, string filter, int offset)
        {
            SnapLine line = Assert.Single(lines, line => line.Filter == filter);
            Assert.Equal(type, line.SnapLineType);
            Assert.Equal(offset, line.Offset);
            Assert.Equal(SnapLinePriority.Always, line.Priority);
        }
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void CreateTool_LassoPolicyControlsReparenting(bool allowLasso)
    {
        // A drawn container adopts a fully covered child only if its designer allows lassoing.
        using HostedSurface surface = new();
        DesignPanel parent = surface.Create<DesignPanel>(surface.Root);
        ToolControl covered = surface.Create<ToolControl>(parent);
        covered.Bounds = new Rectangle(25, 25, 10, 10);
        ToolControl partial = surface.Create<ToolControl>(parent);
        partial.Bounds = new Rectangle(65, 65, 10, 10);
        Type childType = allowLasso ? typeof(DesignPanel) : typeof(RestrictedPanel);
        Rectangle lasso = new(parent.PointToScreen(new Point(20, 20)), new Size(50, 50));

        surface.GetContainerDesigner(parent).CreateFromToolbox(new ToolboxItem(childType), lasso);

        DesignPanel drawn = Assert.Single(parent.Controls.OfType<DesignPanel>());
        Assert.IsType(childType, drawn);
        Assert.Same(allowLasso ? drawn : parent, covered.Parent);
        Assert.Equal(allowLasso ? new Point(5, 5) : new Point(25, 25), covered.Location);
        Assert.Same(parent, partial.Parent);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnDragEnter_ToolboxBehaviorUsesContainerDragBoxPolicy(bool allowDragBox)
    {
        // The real toolbox drag behavior receives the target's rendering policy and leaves the stack on exit.
        using HostedSurface surface = new();
        using DragServices dragServices = new(surface);
        Mock<IToolboxService> toolbox = new();
        DataObject data = new();
        toolbox.Setup(service => service.DeserializeToolboxItem(data, surface.Host))
            .Returns(new ToolboxItem(typeof(ToolControl)));
        surface.Host.AddService(typeof(IToolboxService), toolbox.Object);
        DesignPanel parent = allowDragBox
            ? surface.Create<DesignPanel>(surface.Root)
            : surface.Create<RestrictedPanel>(surface.Root);
        ContainerDesigner designer = surface.GetContainerDesigner(parent);
        DragEventArgs args = new(data, 0, 0, 0, DragDropEffects.Copy, DragDropEffects.None);

        try
        {
            designer.EnterDrag(args);

            var behavior = Assert.IsType<ToolboxItemSnapLineBehavior>(dragServices.Behavior.CurrentBehavior);
            bool drawsDragBox = behavior.TestAccessor.Dynamic._targetAllowsDragBox;
            Assert.Equal(allowDragBox, drawsDragBox);
            Assert.Equal(DragDropEffects.Copy, args.Effect);
        }
        finally
        {
            designer.LeaveDrag();
        }

        Assert.Null(dragServices.Behavior.CurrentBehavior);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnDragDrop_ReorderingPolicyControlsDestinationChildIndex(bool allowReordering)
    {
        // Both destinations accept the same move, but only the default policy applies the source z-order.
        using HostedSurface surface = new();
        using DragServices dragServices = new(surface);
        DesignPanel source = surface.Create<DesignPanel>(surface.Root);
        DesignPanel target = allowReordering
            ? surface.Create<DesignPanel>(surface.Root)
            : surface.Create<RestrictedPanel>(surface.Root);
        ToolControl sourceSibling = surface.Create<ToolControl>(source);
        ToolControl moved = surface.Create<ToolControl>(source);
        ToolControl first = surface.Create<ToolControl>(target);
        ToolControl second = surface.Create<ToolControl>(target);
        Assert.Equal(1, source.Controls.GetChildIndex(moved));
        DropSourceBehavior drag = new([moved], source, Point.Empty);
        try
        {
            drag.GiveFeedback(source, new GiveFeedbackEventArgs(DragDropEffects.Move, true));
            dragServices.SetDropTargetServices(drag, target);
            DragEventArgs args = new(drag.DataObject, 0, 0, 0, DragDropEffects.Move, DragDropEffects.Move);

            surface.GetContainerDesigner(target).CompleteDrop(args);

            Assert.Same(target, moved.Parent);
            Assert.Same(sourceSibling, Assert.Single(source.Controls));
            Assert.Equal(allowReordering ? new[] { first, moved, second } : new[] { first, second, moved },
                target.Controls.Cast<ToolControl>());
        }
        finally
        {
            drag.CleanupDrag();
        }
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void QueryContinueDrag_CanceledMoveRestoresControlWithoutChangingOwnership(bool escapePressed)
    {
        // Escape and releasing without valid feedback both restore the source control instead of transferring it.
        using HostedSurface surface = new();
        using DragServices dragServices = new(surface);
        DesignPanel source = surface.Create<DesignPanel>(surface.Root);
        DesignPanel target = surface.Create<DesignPanel>(surface.Root);
        ToolControl moved = surface.Create<ToolControl>(source);
        moved.Location = new Point(15, 20);
        Rectangle originalBounds = moved.Bounds;
        ISite? originalSite = moved.Site;
        DropSourceBehavior drag = new([moved], source, Point.Empty);
        try
        {
            Assert.False(moved.Visible);
            if (escapePressed)
            {
                drag.GiveFeedback(source, new GiveFeedbackEventArgs(DragDropEffects.Move, true));
            }

            dragServices.SetDropTargetServices(drag, target);
            var data = Assert.IsType<DropSourceBehavior.BehaviorDataObject>(drag.DataObject);
            data.Target = target;
            QueryContinueDragEventArgs args = new(
                keyState: 0,
                escapePressed: escapePressed,
                action: escapePressed ? DragAction.Cancel : DragAction.Drop);

            drag.QueryContinueDrag(source, args);

            Assert.Equal(DragAction.Cancel, args.Action);
            Assert.True(moved.Visible);
            Assert.Same(source, moved.Parent);
            Assert.Same(originalSite, moved.Site);
            Assert.Same(moved, Assert.Single(source.Controls));
            Assert.Empty(target.Controls);
            Assert.Equal(originalBounds, moved.Bounds);
        }
        finally
        {
            drag.CleanupDrag();
        }
    }

    /// <summary>
    ///  Hosts real attributed designers without installing the document designer's clipboard commands.
    /// </summary>
    private sealed class HostedSurface : IDisposable
    {
        private readonly DesignSurface _surface = new();

        public HostedSurface(bool useSnapLines = true)
        {
            Host = (IDesignerHost)_surface.GetService(typeof(IDesignerHost))!;
            WindowsFormsDesignerOptionService options = new();
            options.CompatibilityOptions.UseSnapLines = useSnapLines;
            Host.AddService(typeof(DesignerOptionService), options);
            _surface.BeginLoad(typeof(VisualRoot));
            Assert.Empty(_surface.LoadErrors);
            Root = Assert.IsType<VisualRoot>(Host.RootComponent);
        }

        public IDesignerHost Host { get; }

        public Control Root { get; }

        public T Create<T>(Control parent) where T : Control
        {
            T control = Assert.IsType<T>(Host.CreateComponent(typeof(T)));
            parent.Controls.Add(control);
            return control;
        }

        public ContainerDesigner GetContainerDesigner(DesignPanel panel)
            => Assert.IsAssignableFrom<ContainerDesigner>(Host.GetDesigner(panel));

        public void Dispose() => _surface.Dispose();
    }

    /// <summary>
    ///  Supplies a behavior service and selection adorners without showing a document window.
    /// </summary>
    private sealed class DragServices : IDisposable
    {
        private readonly IDesignerHost _host;
        private readonly DesignerFrame _frame;
        private readonly SelectionManager _selectionManager;

        public DragServices(HostedSurface surface)
        {
            _host = surface.Host;
            _frame = new DesignerFrame(surface.Root.Site!);
            _frame.Initialize(surface.Root);
            _host.AddService(typeof(IOverlayService), _frame);
            Behavior = new BehaviorService(_host, _frame);
            _host.AddService(typeof(BehaviorService), Behavior);
            _selectionManager = new SelectionManager(_host, Behavior);
            _host.AddService(typeof(SelectionManager), _selectionManager);
        }

        public BehaviorService Behavior { get; }

        public void SetDropTargetServices(DropSourceBehavior drag, Control target)
        {
            // Supply the services normally captured by mouse feedback without consulting the system pointer.
            dynamic accessor = drag.TestAccessor.Dynamic;
            accessor._serviceProviderTarget = target.Site;
            accessor._destHost = _host;
            accessor._behaviorServiceTarget = Behavior;
        }

        public void Dispose()
        {
            _host.RemoveService(typeof(SelectionManager));
            _selectionManager.Dispose();
            _host.RemoveService(typeof(BehaviorService));
            Behavior.Dispose();
            _host.RemoveService(typeof(IOverlayService));
            _frame.Dispose();
        }
    }

    /// <summary>
    ///  Provides the control root required by the selection manager.
    /// </summary>
    [Designer(typeof(VisualRootDesigner), typeof(IRootDesigner))]
    private sealed class VisualRoot : Control;

    /// <summary>
    ///  Supplies the root view without document-level services.
    /// </summary>
    private sealed class VisualRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => Component!;
    }

    /// <summary>
    ///  A panel that uses the default parenting policies.
    /// </summary>
    [Designer(typeof(ContainerDesigner))]
    public class DesignPanel : Panel;

    /// <summary>
    ///  A panel whose designer opts out of generic drag behaviors.
    /// </summary>
    [Designer(typeof(RestrictedDesigner))]
    public sealed class RestrictedPanel : DesignPanel;

    /// <summary>
    ///  A toolbox control whose default size does not match the grid.
    /// </summary>
    public sealed class ToolControl : Control
    {
        internal static Size ToolSize => new(33, 23);

        /// <inheritdoc/>
        protected override Size DefaultSize => ToolSize;
    }

    /// <summary>
    ///  Exposes protected designer entry points for hosted tests.
    /// </summary>
    private class ContainerDesigner : ParentControlDesigner
    {
        public void SetGridSize(Size size) => GridSize = size;

        public void CreateFromToolbox(ToolboxItem item) => CreateTool(item);

        public void CreateFromToolbox(ToolboxItem item, Point location)
            => CreateTool(item, location);

        public void CreateFromToolbox(ToolboxItem item, Rectangle bounds)
            => CreateTool(item, bounds);

        public void EnterDrag(DragEventArgs args) => OnDragEnter(args);

        public void LeaveDrag() => OnDragLeave(EventArgs.Empty);

        public void CompleteDrop(DragEventArgs args) => OnDragDrop(args);
    }

    /// <summary>
    ///  Disables the default lasso, generic drag box, and child reordering policies.
    /// </summary>
    private sealed class RestrictedDesigner : ContainerDesigner
    {
        /// <inheritdoc/>
        protected override bool AllowControlLasso => false;

        /// <inheritdoc/>
        protected override bool AllowGenericDragBox => false;

        /// <inheritdoc/>
        protected internal override bool AllowSetChildIndexOnDrop => false;
    }
}
