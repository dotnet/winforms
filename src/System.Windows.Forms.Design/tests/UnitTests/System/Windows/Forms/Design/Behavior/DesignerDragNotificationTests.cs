// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;

namespace System.Windows.Forms.Design.Behavior.Tests;

/// <summary>
///  Covers drag notifications and selection refresh without starting an OLE drag loop.
/// </summary>
[Collection("Sequential")]
public class DesignerDragNotificationTests
{
    /// <summary>
    ///  Outcomes of the simulated drag loop.
    /// </summary>
    public enum DragOutcome
    {
        Cancel,
        DropWithoutEffect,
        ReturnWithoutCallback,
        Reparent,
        CheckoutCanceled,
        CheckoutFailure
    }

    [WinFormsTheory]
    [InlineData(DragOutcome.Cancel)]
    [InlineData(DragOutcome.DropWithoutEffect)]
    [InlineData(DragOutcome.ReturnWithoutCallback)]
    [InlineData(DragOutcome.Reparent)]
    [InlineData(DragOutcome.CheckoutCanceled)]
    [InlineData(DragOutcome.CheckoutFailure)]
    public void DoDragDrop_BalancesNotificationsAndCleanup(DragOutcome outcome)
    {
        // A drag either reparents the selected controls, cancels without moving them, or cleans up after a failed checkout.
        using DesignSurface surface = new(typeof(DesignRoot));
        using Form window = new();
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var root = (DesignRoot)host.RootComponent!;
        using DesignerFrame frame = new(root.Site!) { Dock = DockStyle.Fill };
        window.Controls.Add(frame);
        frame.Initialize(root);
        // Create hidden handles parent-first so coordinates never come from the parking window.
        _ = window.Handle;
        _ = frame.Handle;
        _ = root.Parent!.Handle;
        _ = root.Handle;
        host.AddService(typeof(IOverlayService), frame);
        WindowsFormsDesignerOptionService options = new();
        options.CompatibilityOptions.UseSnapLines = false;
        host.AddService(typeof(DesignerOptionService), options);
        using BehaviorService service = new(host, frame);
        host.AddService(typeof(BehaviorService), service);
        using SelectionManager manager = new(host, service);
        host.AddService(typeof(SelectionManager), manager);

        var source = (DragControl)host.CreateComponent(typeof(DragControl));
        source.Bounds = new Rectangle(0, 0, 120, 100);
        var target = (DragControl)host.CreateComponent(typeof(DragControl));
        target.Bounds = new Rectangle(130, 0, 120, 100);
        root.Controls.Add(source);
        root.Controls.Add(target);

        var first = (DragControl)host.CreateComponent(typeof(DragControl));
        var second = (DragControl)host.CreateComponent(typeof(DragControl));
        first.Bounds = new Rectangle(10, 10, 20, 20);
        second.Bounds = new Rectangle(35, 10, 20, 20);
        source.Controls.Add(first);
        source.Controls.Add(second);
        first.AllowDrop = true;
        second.AllowDrop = true;
        target.AllowDrop = true;
        var designer = (DragControlDesigner)host.GetDesigner(first)!;
        var selection = (ISelectionService)surface.GetService(typeof(ISelectionService))!;
        CheckoutException failure = new("Checkout failed");
        List<string> notifications = [];
        IComponent[] expectedComponents = [first, second];
        List<IComponent> components = [first, second];
        PropertyDescriptor visible = TypeDescriptor.GetProperties(typeof(Control))[nameof(Control.Visible)]!;
        Point start = new(10, 10);
        Size pointerDelta = new(140, 0);
        bool reparent = outcome == DragOutcome.Reparent;
        _ = source.Handle;
        _ = target.Handle;
        Point expectedFirst = reparent
            ? target.PointToClient(first.PointToScreen(Point.Empty) + pointerDelta)
            : first.Location;
        Point expectedSecond = reparent
            ? target.PointToClient(second.PointToScreen(Point.Empty) + pointerDelta)
            : second.Location;
        bool rejectCheckout = outcome is DragOutcome.CheckoutCanceled or DragOutcome.CheckoutFailure;
        var changes = (IComponentChangeService)surface.GetService(typeof(IComponentChangeService))!;
        if (rejectCheckout)
        {
            changes.ComponentChanging += (_, args) =>
            {
                if (ReferenceEquals(args.Component, target) && args.Member?.Name == nameof(Control.Controls))
                {
                    throw outcome == DragOutcome.CheckoutCanceled ? CheckoutException.Canceled : failure;
                }
            };
        }

        DropSourceBehavior? pendingDrag = null;
        try
        {
            designer.BeginMouseDrag(start);
            Assert.True(first.Capture);
            selection.SetSelectedComponents(expectedComponents, SelectionTypes.Replace);
            Assert.NotEmpty(manager.SelectionGlyphAdorner.Glyphs);
            Assert.False(GetBodyGlyph(manager, first).Bounds.IsEmpty);
            Assert.False(GetBodyGlyph(manager, second).Bounds.IsEmpty);
            Assert.False(GetBodyGlyph(manager, source).Bounds.IsEmpty);
            Assert.False(GetBodyGlyph(manager, target).Bounds.IsEmpty);

            service.BeginDrag += (sender, args) =>
            {
                Assert.Same(service, sender);
                Assert.Equal(expectedComponents, args.DragComponents.Cast<IComponent>());
                Assert.DoesNotContain(manager.BodyGlyphAdorner.Glyphs.Cast<ControlBodyGlyph>(),
                    glyph => expectedComponents.Contains(glyph.RelatedComponent));
                Assert.DoesNotContain(manager.BodyGlyphAdorner.Glyphs.Cast<ControlBodyGlyph>(),
                    glyph => ReferenceEquals(glyph.RelatedComponent, source));
                Assert.False(GetBodyGlyph(manager, target).Bounds.IsEmpty);
                notifications.Add("Begin");
            };
            service.EndDrag += (sender, args) =>
            {
                Assert.Same(service, sender);
                Assert.Equal(expectedComponents, args.DragComponents.Cast<IComponent>());
                Assert.False(service.Dragging);
                Assert.False(service.CancelDrag);
                notifications.Add("End");
            };
            service.Synchronize += (sender, args) =>
            {
                Assert.Same(service, sender);
                Assert.Same(EventArgs.Empty, args);
                notifications.Add("Sync");
            };

            DropSourceBehavior drag = new(components, source, start);
            pendingDrag = drag;
            int layouts = 0;
            source.Layout += (_, _) => layouts++;
            DragDropEffects RunDrag() => service.DoDragDrop(drag, (data, effects) =>
            {
                Assert.True(service.Dragging);
                // A hidden ancestor makes Visible false even when the child is set to show.
                Assert.True(visible.ShouldSerializeValue(first));
                Assert.True(visible.ShouldSerializeValue(second));
                Assert.False(manager.SelectionGlyphAdorner.Enabled);
                Assert.True((effects & DragDropEffects.Move) != 0);
                source.PerformLayout();
                Assert.Equal(0, layouts);
                notifications.Add("Drag");

                if (outcome == DragOutcome.ReturnWithoutCallback)
                {
                    return DragDropEffects.None;
                }

                if (outcome == DragOutcome.Cancel)
                {
                    QueryContinueDragEventArgs query = new(keyState: 0, escapePressed: false, action: DragAction.Continue);
                    drag.QueryContinueDrag(service, query);
                    Assert.Equal(DragAction.Continue, query.Action);
                    Assert.True(visible.ShouldSerializeValue(first));

                    service.CancelDrag = true;
                    drag.QueryContinueDrag(service, query);
                    Assert.Equal(DragAction.Cancel, query.Action);
                    return DragDropEffects.None;
                }

                var dragData = Assert.IsType<DropSourceBehavior.BehaviorDataObject>(data);
                dragData.Target = target;
                drag.GiveFeedback(new GiveFeedbackEventArgs(DragDropEffects.Move, useDefaultCursors: true),
                    mouseLocation: start + pointerDelta, altKeyPressed: false);
                if (outcome == DragOutcome.DropWithoutEffect)
                {
                    Assert.Null(dragData.Target);
                    drag.GiveFeedback(service, new GiveFeedbackEventArgs(DragDropEffects.None, useDefaultCursors: true));
                    QueryContinueDragEventArgs query = new(keyState: 0, escapePressed: false, action: DragAction.Drop);
                    drag.QueryContinueDrag(service, query);
                    Assert.Equal(DragAction.Cancel, query.Action);
                    return DragDropEffects.None;
                }

                QueryContinueDragEventArgs validDrop = new(keyState: 0, escapePressed: false, action: DragAction.Drop);
                drag.QueryContinueDrag(service, validDrop);
                Assert.Equal(DragAction.Drop, validDrop.Action);
                dragData.Target = target;
                dragData.EndDragDrop(allowSetChildIndexOnDrop: true);
                return DragDropEffects.Move;
            });

            if (outcome == DragOutcome.CheckoutFailure)
            {
                Assert.Same(failure, Assert.Throws<CheckoutException>(() => RunDrag()));
            }
            else
            {
                Assert.Equal(reparent ? DragDropEffects.Move : DragDropEffects.None, RunDrag());
            }

            string[] expectedNotifications = outcome == DragOutcome.ReturnWithoutCallback
                ? ["Begin", "Drag", "End", "Sync"]
                : ["Begin", "Drag", "Sync", "End"];
            Assert.Equal(expectedNotifications, notifications);
            Assert.False(host.InTransaction);
            Assert.True(layouts > 0);
            Assert.False(visible.ShouldSerializeValue(first));
            Assert.False(visible.ShouldSerializeValue(second));
            Assert.True(manager.SelectionGlyphAdorner.Enabled);
            Assert.Same(reparent ? target : source, first.Parent);
            Assert.Same(first.Parent, second.Parent);
            Assert.NotEmpty(manager.SelectionGlyphAdorner.Glyphs);
            Assert.Equal(expectedFirst, first.Location);
            Assert.Equal(expectedSecond, second.Location);
            Assert.Equal(service.ControlRectInAdornerWindow(first), GetBodyGlyph(manager, first).Bounds);
            Assert.Equal(service.ControlRectInAdornerWindow(second), GetBodyGlyph(manager, second).Bounds);

            drag.CleanupDrag();
            Assert.Equal(expectedNotifications, notifications);
        }
        finally
        {
            try
            {
                pendingDrag?.CleanupDrag();
            }
            finally
            {
                designer.EndMouseDrag();
            }
        }

        Assert.False(first.Capture);
    }

    [WinFormsFact]
    public void MouseDragEnd_ReleasesOwnedCapture()
    {
        // Ending a pending mouse drag releases capture even when there was no movement.
        using Form window = new();
        using Panel control = new();
        window.Controls.Add(control);
        using DragControlDesigner designer = new();
        designer.Initialize(control);

        try
        {
            designer.BeginMouseDrag(Point.Empty);
            Assert.True(control.Capture);
            designer.EndMouseDrag();
            Assert.False(control.Capture);
        }
        finally
        {
            designer.EndMouseDrag();
        }
    }

    private static ControlBodyGlyph GetBodyGlyph(SelectionManager manager, Control control)
        => Assert.Single(manager.BodyGlyphAdorner.Glyphs.Cast<ControlBodyGlyph>(),
            glyph => ReferenceEquals(glyph.RelatedComponent, control));

    /// <summary>
    ///  Supplies the control root that the selection manager needs.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class DesignRoot : Panel
    {
        public DesignRoot() => Size = new Size(300, 200);
    }

    /// <summary>
    ///  Provides a design surface without document commands or clipboard integration.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => Component;
    }

    /// <summary>
    ///  Uses the test designer for both dragged controls and the drop target.
    /// </summary>
    [Designer(typeof(DragControlDesigner))]
    private sealed class DragControl : Panel;

    /// <summary>
    ///  Exposes drag start and end without sending mouse messages.
    /// </summary>
    private sealed class DragControlDesigner : ControlDesigner
    {
        public void BeginMouseDrag(Point point) => OnMouseDragBegin(point.X, point.Y);

        public void EndMouseDrag() => OnMouseDragEnd(cancel: true);

        protected override void OnSetCursor()
        {
        }
    }
}
