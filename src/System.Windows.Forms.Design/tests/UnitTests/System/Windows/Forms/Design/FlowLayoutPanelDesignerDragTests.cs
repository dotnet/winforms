// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Windows.Forms.Design.Behavior;
using Windows.Win32;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises flow-layout drag feedback and ordering on a hosted designer.
/// </summary>
[Collection("Sequential")]
public class FlowLayoutPanelDesignerDragTests
{
    [WinFormsTheory]
    [InlineData(FlowDirection.LeftToRight, false)]
    [InlineData(FlowDirection.LeftToRight, true)]
    [InlineData(FlowDirection.RightToLeft, false)]
    [InlineData(FlowDirection.RightToLeft, true)]
    [InlineData(FlowDirection.TopDown, false)]
    [InlineData(FlowDirection.TopDown, true)]
    [InlineData(FlowDirection.BottomUp, false)]
    [InlineData(FlowDirection.BottomUp, true)]
    public void Drop_MovesChildBeforeTheChildIndicatedByTheMarker(FlowDirection direction, bool wrap)
    {
        // Drag the last child over a child in the first or wrapped lane and drop at the marked edge.
        using DragFixture fixture = new(direction, wrap);
        (Control first, Control second, Control third, Control last) = fixture.Children;
        bool horizontal = direction is FlowDirection.LeftToRight or FlowDirection.RightToLeft;
        Func<Control, int> lane = horizontal ? child => child.Top : child => child.Left;
        Assert.Equal(lane(first), lane(second));
        Assert.Equal(wrap, lane(third) > lane(first));

        Control target = wrap ? third : second;
        fixture.Drag(last, target.PointToScreen(Center(target.ClientRectangle)), args =>
        {
            Point targetOrigin = fixture.BehaviorService.MapAdornerWindowPoint(target.Handle, Point.Empty);
            Rectangle targetBounds = new(targetOrigin, target.Size);
            (Point start, Point end) = fixture.Marker;
            if (horizontal)
            {
                int edge = direction == FlowDirection.LeftToRight ? targetBounds.Left : targetBounds.Right;
                Assert.Equal(edge, start.X);
                Assert.Equal(edge, end.X);
                Assert.Equal(targetBounds.Top, start.Y);
                Assert.InRange(end.Y, start.Y + 1, targetBounds.Bottom);
            }
            else
            {
                int edge = direction == FlowDirection.TopDown ? targetBounds.Top : targetBounds.Bottom;
                Assert.Equal(edge, start.Y);
                Assert.Equal(edge, end.Y);
                Assert.Equal(targetBounds.Left, start.X);
                Assert.InRange(end.X, start.X + 1, targetBounds.Right);
            }

            fixture.Drop(args);
            Control[] expected = wrap ? [first, second, last, third] : [first, last, second, third];
            Assert.Equal(expected, fixture.Panel.Controls.Cast<Control>());
        });
    }

    [WinFormsFact]
    public void Drop_InSpaceAtTheEndOfAWrappedRow_InsertsBeforeTheNextRow()
    {
        // Drop in the unused tail of the first row, where no child is hit.
        using DragFixture fixture = new(FlowDirection.LeftToRight, wrap: true);
        (Control first, Control second, Control third, Control last) = fixture.Children;
        Point rowTail = new(second.Right, second.Top + second.Height / 2);
        Assert.True(fixture.Panel.ClientRectangle.Contains(rowTail));
        Assert.True(third.Top >= second.Bottom);

        fixture.Drag(last, fixture.Panel.PointToScreen(rowTail), args =>
        {
            Point trailingEdge = fixture.BehaviorService.MapAdornerWindowPoint(second.Handle, new(second.Width, 0));
            (Point start, Point end) = fixture.Marker;
            Assert.Equal(trailingEdge, start);
            Assert.Equal(start.X, end.X);
            Assert.True(end.Y > start.Y);

            fixture.Drop(args);
            Assert.Equal([first, second, last, third], fixture.Panel.Controls.Cast<Control>());
        });
    }

    [WinFormsFact]
    public void Drop_InSpaceBeyondTheLastLane_AppendsWithoutAMarker()
    {
        // Drag over a child first, then beyond all wrapped rows; the old marker must disappear before the append.
        using DragFixture fixture = new(FlowDirection.LeftToRight, wrap: true);
        (Control first, Control second, Control third, Control last) = fixture.Children;
        fixture.Drag(first, third.PointToScreen(Center(third.ClientRectangle)), args =>
        {
            Assert.NotEqual(Point.Empty, fixture.Marker.Start);
            int lastRowBottom = Math.Max(third.Bottom, last.Bottom);
            Assert.True(lastRowBottom < fixture.Panel.ClientSize.Height);
            args = fixture.DragOver(args.Data!, fixture.Panel.PointToScreen(new(second.Left, lastRowBottom + 1)));
            Assert.Equal((Point.Empty, Point.Empty), fixture.Marker);

            fixture.Drop(args);
            Assert.Equal([second, third, last, first], fixture.Panel.Controls.Cast<Control>());
        });
    }

    [WinFormsFact]
    public void Cancel_WithAMarker_ClearsFeedbackAndKeepsChildOrder()
    {
        // Cancel a drag that already displayed an insertion marker without dropping the dragged child.
        using DragFixture fixture = new(FlowDirection.TopDown, wrap: true);
        (Control first, Control second, Control third, Control last) = fixture.Children;
        fixture.Drag(last, third.PointToScreen(Center(third.ClientRectangle)), _ =>
        {
            Assert.NotEqual(Point.Empty, fixture.Marker.Start);
            Assert.NotEqual(Point.Empty, fixture.Marker.End);
        }, cancel: true);

        Assert.Equal((Point.Empty, Point.Empty), fixture.Marker);
        Assert.Equal([first, second, third, last], fixture.Panel.Controls.Cast<Control>());
    }

    private static Point Center(Rectangle bounds)
        => new(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);

    /// <summary>
    ///  Hosts the attributed designer and a hidden adorner window without the form document designer.
    /// </summary>
    private sealed class DragFixture : IDisposable
    {
        private readonly DesignSurface _surface = new(typeof(DragRoot));
        private readonly Form _window = new() { StartPosition = FormStartPosition.Manual, Location = new(100, 100) };
        private readonly FlowLayoutPanelDesigner _designer;

        internal DragFixture(FlowDirection direction, bool wrap)
        {
            var host = (IDesignerHost)_surface.GetService(typeof(IDesignerHost))!;
            var frame = (DesignerFrame)_surface.View;
            frame.Dock = DockStyle.Fill;
            _window.ClientSize = new Size(200, 200);
            _window.Controls.Add(frame);
            host.AddService(typeof(IOverlayService), frame);
            BehaviorService = new(host, frame);
            host.AddService(typeof(BehaviorService), BehaviorService);

            Panel = (FlowLayoutPanel)host.CreateComponent(typeof(FlowLayoutPanel));
            _designer = Assert.IsType<FlowLayoutPanelDesigner>(host.GetDesigner(Panel));
            Panel.FlowDirection = direction;
            Panel.WrapContents = wrap;
            Panel.Bounds = direction is FlowDirection.LeftToRight or FlowDirection.RightToLeft
                ? new Rectangle(20, 20, 95, 130)
                : new Rectangle(20, 20, 130, 95);
            frame.Initialize(Panel);

            Children = (AddChild(), AddChild(), AddChild(), AddChild());
            _window.TestAccessor.Dynamic.CreateControl(true);
            Control adorner = BehaviorService.AdornerWindowControl;
            Assert.True(PInvoke.IsChild(frame, adorner));
            Assert.False(adorner.ClientRectangle.IsEmpty);
            Panel.PerformLayout();

            Control AddChild()
            {
                var child = (Button)host.CreateComponent(typeof(Button));
                child.Size = new Size(40, 40);
                child.Margin = Padding.Empty;
                Panel.Controls.Add(child);

                return child;
            }
        }

        internal BehaviorService BehaviorService { get; }

        internal FlowLayoutPanel Panel { get; }

        internal (Control First, Control Second, Control Third, Control Last) Children { get; }

        internal (Point Start, Point End) Marker
            => ((Point)_designer.TestAccessor.Dynamic._oldPoint1, (Point)_designer.TestAccessor.Dynamic._oldPoint2);

        internal void Drag(Control child, Point position, Action<DragEventArgs> over, bool cancel = false)
        {
            DropSourceBehavior source = new([child], Panel, child.PointToScreen(Center(child.ClientRectangle)));
            try
            {
                _designer.TestAccessor.Dynamic.OnDragEnter(CreateArgs(source.DataObject, position));
                over(DragOver(source.DataObject, position));
                if (cancel)
                {
                    Assert.False((bool)child.TestAccessor.Dynamic.DesiredVisibility);
                    Assert.True((bool)Panel.TestAccessor.Dynamic.IsLayoutSuspended);
                    QueryContinueDragEventArgs query = new(keyState: 0, escapePressed: true, DragAction.Cancel);
                    source.QueryContinueDrag(Panel, query);
                    Assert.Equal(DragAction.Cancel, query.Action);
                    Assert.True((bool)child.TestAccessor.Dynamic.DesiredVisibility);
                    Assert.False((bool)Panel.TestAccessor.Dynamic.IsLayoutSuspended);
                }
            }
            finally
            {
                try
                {
                    _designer.TestAccessor.Dynamic.OnDragLeave(EventArgs.Empty);
                }
                finally
                {
                    source.CleanupDrag();
                }
            }
        }

        internal DragEventArgs DragOver(IDataObject data, Point position)
        {
            DragEventArgs args = CreateArgs(data, position);
            _designer.TestAccessor.Dynamic.OnDragOver(args);
            return args;
        }

        internal void Drop(DragEventArgs args)
        {
            args.Effect = DragDropEffects.Move;
            _designer.TestAccessor.Dynamic.OnDragDrop(args);
        }

        private static DragEventArgs CreateArgs(IDataObject data, Point position)
            => new(data, keyState: 0, position.X, position.Y, DragDropEffects.Move, DragDropEffects.Move);

        public void Dispose()
        {
            BehaviorService.Dispose();
            _surface.Dispose();
            _window.Dispose();
        }
    }

    /// <summary>
    ///  Provides a root site without document-designer commands or clipboard integration.
    /// </summary>
    [Designer(typeof(DragRootDesigner), typeof(IRootDesigner))]
    private sealed class DragRoot : Component;

    /// <summary>
    ///  Exposes the hidden frame needed by the behavior service.
    /// </summary>
    private sealed class DragRootDesigner : ComponentDesigner, IRootDesigner
    {
        private DesignerFrame? _frame;

        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology)
            => _frame ??= new DesignerFrame(Component.Site!);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _frame?.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
