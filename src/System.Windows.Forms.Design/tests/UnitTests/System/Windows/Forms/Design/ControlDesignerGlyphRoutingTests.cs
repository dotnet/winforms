// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Windows.Forms.Design.Behavior;
using Moq;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises selection glyphs and window message routing on a hosted control.
/// </summary>
public class ControlDesignerGlyphRoutingTests
{
    private const int ControlProbeMessage = 0x8001; // WM_APP + 1
    private static readonly WPARAM s_nativeProbe = (WPARAM)1;
    private static readonly Rectangle s_liveRegion = new(-30, -20, 10, 10);

    [WinFormsTheory]
    [InlineData(GlyphSelectionType.SelectedPrimary)]
    [InlineData(GlyphSelectionType.Selected)]
    public void GetGlyphs_SelectionRoutesTopEdgeAndCornerToResize(GlyphSelectionType selectionType)
    {
        // The selected control's top edge and corner offer different resize directions,
        // while a point in the body does not hit either selection glyph.
        using Panel parent = new() { Size = new Size(200, 150) };
        using DesignSurface surface = new(typeof(TestRoot));
        (ProbeControl control, RoutingDesigner designer) = CreateControl(surface);
        using DesignerFrame frame = new(control.Site!);
        using BehaviorService behaviorService = new(surface, frame);
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        host.AddService(typeof(BehaviorService), behaviorService);
        control.Bounds = new Rectangle(24, 30, 100, 60);
        parent.Controls.Add(control);

        Rectangle bounds = behaviorService.ControlRectInAdornerWindow(control);
        GlyphCollection glyphs = designer.GetGlyphs(selectionType);

        var edge = Assert.Single(glyphs.OfType<SelectionBorderGlyph>(),
            glyph => glyph.SelectionRules == SelectionRules.TopSizeable);
        var corner = Assert.Single(glyphs.OfType<GrabHandleGlyph>(),
            glyph => glyph.SelectionRules == (SelectionRules.TopSizeable | SelectionRules.LeftSizeable));
        Point topEdge = new(bounds.Left + bounds.Width / 4, edge.Bounds.Top);
        Point interior = new(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
        Assert.True(topEdge.Y < bounds.Top);
        Assert.Same(Cursors.SizeNS, edge.GetHitTest(topEdge));
        Assert.Same(Cursors.SizeNWSE, corner.GetHitTest(bounds.Location));
        Assert.IsType<ResizeBehavior>(edge.Behavior);
        Assert.Same(edge.Behavior, corner.Behavior);
        Assert.All(glyphs.Cast<Glyph>(), glyph => Assert.Null(glyph.GetHitTest(interior)));

        ControlBodyGlyph hostedBody = designer.GetControlGlyphInternal(selectionType);
        Assert.Equal(bounds, hostedBody.Bounds);
        Assert.IsType<ControlDesigner.TransparentBehavior>(hostedBody.Behavior);
        Adorner adorner = new();
        adorner.Glyphs.AddRange(glyphs);
        ControlBodyGlyph fallback = new(bounds, Cursors.Default, control, behavior: null);
        adorner.Glyphs.Add(fallback);
        behaviorService.Adorners.Add(adorner);

        Control adornerWindow = behaviorService.AdornerWindowControl;
        Point screenInterior = behaviorService.AdornerWindowPointToScreen(interior);
        Assert.Equal((IntPtr)PInvoke.HTCLIENT, Dispatch(
            adornerWindow, (int)PInvokeCore.WM_NCHITTEST, behaviorService.AdornerWindowPointToScreen(topEdge)));
        Assert.Equal((IntPtr)PInvoke.HTCLIENT, Dispatch(adornerWindow, (int)PInvokeCore.WM_NCHITTEST, screenInterior));

        // A missing body hit would fall through to the opaque fallback, not HTTRANSPARENT.
        // Use the hosted bounds and behavior with a cursor independent of desktop state.
        adorner.Glyphs.Insert(glyphs.Count, new ControlBodyGlyph(hostedBody.Bounds, Cursors.Default, control, hostedBody.Behavior));
        Assert.Equal((IntPtr)PInvoke.HTTRANSPARENT, Dispatch(
            adornerWindow, (int)PInvokeCore.WM_NCHITTEST, screenInterior));
    }

    [WinFormsFact]
    public void GetControlGlyph_BodyIsTransparentAndHonorsVisibilityAndBounds()
    {
        // The hosted designer supplies a transparent body behavior; the glyph stops
        // hitting at the right boundary or when its associated control is hidden.
        using DesignSurface surface = new(typeof(TestRoot));
        (ProbeControl control, RoutingDesigner designer) = CreateControl(surface);
        ControlBodyGlyph hostedGlyph = designer.GetControlGlyphInternal(GlyphSelectionType.NotSelected);
        var behavior = Assert.IsType<ControlDesigner.TransparentBehavior>(hostedGlyph.Behavior);
        Assert.Same(control, hostedGlyph.RelatedComponent);
        Assert.True(behavior.IsTransparent(s_liveRegion.Location));
        Assert.False(behavior.IsTransparent(new Point(s_liveRegion.Right, s_liveRegion.Top)));

        // Supply a known cursor without changing the system cursor.
        Rectangle bounds = new(12, 14, 40, 30);
        ControlBodyGlyph body = new(bounds, Cursors.Default, control, behavior);
        Assert.Same(Cursors.Default, body.GetHitTest(bounds.Location));
        Assert.Null(body.GetHitTest(new Point(bounds.Right, bounds.Top)));
        control.Visible = false;
        Assert.Null(body.GetHitTest(bounds.Location));
    }

    [WinFormsFact]
    public void WndProc_HitTestOptInRoutesHoverToControlUntilMissOrFailure()
    {
        // Passing through the live region reaches the control, but leaving it or
        // failing the hit test sends subsequent hover messages back to the designer.
        using DesignSurface surface = new(typeof(TestRoot));
        (ProbeControl control, RoutingDesigner designer) = CreateControl(surface);
        Mock<IUIService> ui = new();
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        host.AddService(typeof(IUIService), ui.Object);
        Point inside = s_liveRegion.Location;
        Point outside = new(s_liveRegion.Right, s_liveRegion.Top);

        Dispatch(control, (int)PInvokeCore.WM_NCHITTEST, outside);
        Dispatch(control, (int)PInvokeCore.WM_MOUSEHOVER);
        Assert.Equal(1, designer.HoverCount);
        Assert.Equal(0, control.HoverCount);

        Dispatch(control, (int)PInvokeCore.WM_NCHITTEST, inside);
        Dispatch(control, (int)PInvokeCore.WM_MOUSEHOVER);
        Assert.Equal(1, designer.HoverCount);
        Assert.Equal(1, control.HoverCount);

        designer.ThrowOnHitTest = true;
        Dispatch(control, (int)PInvokeCore.WM_NCHITTEST, inside);
        Dispatch(control, (int)PInvokeCore.WM_MOUSEHOVER);
        ui.Verify(service => service.ShowError(It.IsAny<Exception>()), Times.Never);
        Assert.Equal(2, designer.HoverCount);
        Assert.Equal(1, control.HoverCount);

        designer.ThrowOnHitTest = false;
        Dispatch(control, (int)PInvokeCore.WM_NCHITTEST, inside);
        Dispatch(control, (int)PInvokeCore.WM_MOUSEHOVER);
        Assert.Equal(2, control.HoverCount);
        Dispatch(control, (int)PInvokeCore.WM_NCHITTEST, outside);
        Dispatch(control, (int)PInvokeCore.WM_MOUSEHOVER);
        Assert.Equal(3, designer.HoverCount);
        Assert.Equal(2, control.HoverCount);
    }

    [WinFormsFact]
    public void WndProc_ExtensionCanDelegateToControlOrNativeDefault()
    {
        // Delegating through the designer base reaches the original control window
        // target; BaseWndProc instead skips it and writes the native default result.
        using DesignSurface surface = new(typeof(TestRoot));
        (ProbeControl control, RoutingDesigner designer) = CreateControl(surface);
        const string WindowText = "Native window text";
        control.Text = WindowText;

        Assert.Equal((IntPtr)ProbeControl.HandledResult, Dispatch(control, ControlProbeMessage));
        Assert.Equal((IntPtr)WindowText.Length,
            Dispatch(control, (int)PInvokeCore.WM_GETTEXTLENGTH, wParam: s_nativeProbe));
        Assert.Equal(2, designer.ProbeCount);
        Assert.Equal(1, control.ProbeCount);
    }

    [WinFormsFact]
    public void Dispose_RestoresOriginalWindowTargetsForChildAndGrandchild()
    {
        // Unsited descendants share the hosted parent's designer window procedure
        // until disposal, then continue processing messages on their own targets.
        using DesignSurface surface = new(typeof(TestRoot));
        (ProbeControl control, RoutingDesigner designer) = CreateControl(surface);
        using ProbeControl child = new();
        using ProbeControl grandchild = new();
        IWindowTarget childTarget = child.WindowTarget;
        IWindowTarget grandchildTarget = grandchild.WindowTarget;
        control.Controls.Add(child);
        child.Controls.Add(grandchild);

        Assert.NotSame(childTarget, child.WindowTarget);
        Assert.NotSame(grandchildTarget, grandchild.WindowTarget);
        Assert.Equal((IntPtr)ProbeControl.HandledResult, Dispatch(child, ControlProbeMessage));
        Assert.Equal((IntPtr)ProbeControl.HandledResult, Dispatch(grandchild, ControlProbeMessage));
        Assert.Equal(2, designer.ProbeCount);
        Assert.Equal(0, control.ProbeCount);
        Assert.Equal(1, child.ProbeCount);
        Assert.Equal(1, grandchild.ProbeCount);

        designer.Dispose();

        Assert.Same(childTarget, child.WindowTarget);
        Assert.Same(grandchildTarget, grandchild.WindowTarget);
        Assert.Equal((IntPtr)ProbeControl.HandledResult, Dispatch(child, ControlProbeMessage));
        Assert.Equal((IntPtr)ProbeControl.HandledResult, Dispatch(grandchild, ControlProbeMessage));
        Assert.Equal(2, designer.ProbeCount);
        Assert.Equal(2, child.ProbeCount);
        Assert.Equal(2, grandchild.ProbeCount);
    }

    private static (ProbeControl Control, RoutingDesigner Designer) CreateControl(DesignSurface surface)
    {
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var control = Assert.IsType<ProbeControl>(host.CreateComponent(typeof(ProbeControl)));
        var designer = Assert.IsType<RoutingDesigner>(host.GetDesigner(control));
        return (control, designer);
    }

    private static IntPtr Dispatch(Control control, int message, Point point = default, WPARAM wParam = default)
    {
        Message m = Message.Create((HWND)control.Handle, (uint)message, wParam, PARAM.FromPoint(point));
        m.ResultInternal = (LRESULT)int.MinValue;
        control.WindowTarget.OnMessage(ref m);
        return m.ResultInternal;
    }

    /// <summary>
    ///  Gives the surface a nonvisual root without the document designer's clipboard commands.
    /// </summary>
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRoot : Component;

    /// <summary>
    ///  Supplies the root designer required to load the design surface.
    /// </summary>
    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Records messages that reach control processing rather than the designer or Windows.
    /// </summary>
    [Designer(typeof(RoutingDesigner))]
    private sealed class ProbeControl : Control
    {
        internal const int HandledResult = 42;
        internal int HoverCount { get; private set; }
        internal int ProbeCount { get; private set; }

        /// <inheritdoc/>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == ControlProbeMessage
                || (m.Msg == (int)PInvokeCore.WM_GETTEXTLENGTH && m.WParamInternal == s_nativeProbe))
            {
                ProbeCount++;
                m.ResultInternal = (LRESULT)HandledResult;
                return;
            }

            if (m.Msg == (int)PInvokeCore.WM_MOUSEHOVER)
            {
                HoverCount++;
                return;
            }

            base.WndProc(ref m);
        }
    }

    /// <summary>
    ///  Opts into a live screen region and exercises the designer's message forwarding hooks.
    /// </summary>
    private sealed class RoutingDesigner : ControlDesigner
    {
        internal int HoverCount { get; private set; }
        internal int ProbeCount { get; private set; }
        internal bool ThrowOnHitTest { get; set; }

        /// <inheritdoc/>
        protected override bool GetHitTest(Point point)
            => ThrowOnHitTest ? throw new InvalidOperationException() : s_liveRegion.Contains(point);

        /// <inheritdoc/>
        protected override void OnMouseHover() => HoverCount++;

        /// <inheritdoc/>
        protected override void OnSetCursor()
        {
        }

        /// <inheritdoc/>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == (int)PInvokeCore.WM_GETTEXTLENGTH && m.WParamInternal == s_nativeProbe)
            {
                ProbeCount++;
                BaseWndProc(ref m);
                return;
            }

            if (m.Msg == ControlProbeMessage)
            {
                ProbeCount++;
            }

            base.WndProc(ref m);
        }
    }
}
