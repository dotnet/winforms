// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms.Design.Behavior;
using DesignBehavior = System.Windows.Forms.Design.Behavior.Behavior;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests glyph hit testing, input routing, and painting on a designer surface.
/// </summary>
public class DesignerGlyphDispatchTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComponentGlyph_PreservesIdentityWithoutClaimingHits(bool supplyBehavior)
    {
        // A passive component glyph retains its component without participating in hit testing.
        using Component component = new();
        DesignBehavior? behavior = supplyBehavior ? new RecordingBehavior() : null;
        ComponentGlyph glyph = supplyBehavior ? new(component, behavior) : new(component);

        Assert.Same(component, glyph.RelatedComponent);
        Assert.Same(behavior, glyph.Behavior);
        Assert.Equal(Rectangle.Empty, glyph.Bounds);
        Assert.Null(glyph.GetHitTest(Point.Empty));
    }

    [WinFormsTheory]
    [InlineData(2, 3, true, true, true)]
    [InlineData(5, 7, true, true, true)]
    [InlineData(1, 3, true, true, false)]
    [InlineData(2, 2, true, true, false)]
    [InlineData(6, 3, true, true, false)]
    [InlineData(2, 8, true, true, false)]
    [InlineData(3, 4, false, true, false)]
    [InlineData(3, 4, true, false, false)]
    public void ControlBodyGlyph_GetHitTest_UsesBoundsVisibilityAndCursor(
        int x, int y, bool visible, bool hasCursor, bool hit)
    {
        // A control body claims only points inside its rectangle while visible and with a cursor.
        using Control control = new() { Visible = visible };
        RecordingBehavior behavior = new();
        Rectangle bounds = new(2, 3, 4, 5);
        Cursor? cursor = hasCursor ? Cursors.Hand : null;
        ControlBodyGlyph glyph = new(bounds, cursor, control, behavior);

        Assert.Same(control, glyph.RelatedComponent);
        Assert.Same(behavior, glyph.Behavior);
        Assert.Equal(bounds, glyph.Bounds);
        Assert.Same(hit ? Cursors.Hand : null, glyph.GetHitTest(new(x, y)));
    }

    [WinFormsFact]
    public void ControlBodyGlyph_GetHitTest_TracksParentVisibilityChanges()
    {
        // The same glyph stops claiming its point while the control's parent is hidden.
        using Control parent = new();
        using Control child = new() { Parent = parent };
        Point hit = new(3, 4);
        ControlBodyGlyph glyph = new(new Rectangle(2, 3, 4, 5), Cursors.Hand, child, behavior: null);

        Assert.Null(glyph.Behavior);
        Assert.Same(Cursors.Hand, glyph.GetHitTest(hit));

        parent.Hide();
        Assert.Null(glyph.GetHitTest(hit));

        parent.Show();
        Assert.Same(Cursors.Hand, glyph.GetHitTest(hit));
    }

    [WinFormsFact]
    public void ControlBodyGlyph_WithDesigner_DelegatesTransparencyToDesigner()
    {
        // A non-control body can be hit and its generated behavior consults the supplied designer.
        using Component component = new();
        Point hit = new(3, 4);
        using PointHitTestDesigner designer = new(hit);
        Rectangle bounds = new(2, 3, 4, 5);
        ControlBodyGlyph glyph = new(bounds, Cursors.Hand, component, designer);

        Assert.Same(component, glyph.RelatedComponent);
        Assert.Equal(bounds, glyph.Bounds);
        Assert.Same(Cursors.Hand, glyph.GetHitTest(hit));
        var behavior = Assert.IsType<ControlDesigner.TransparentBehavior>(glyph.Behavior);
        Assert.True(behavior.IsTransparent(hit));
        Assert.False(behavior.IsTransparent(bounds.Location));
    }

    [WinFormsFact]
    public void BehaviorService_MouseDown_RoutesToFirstGlyphReturningCursor()
    {
        // Overlap goes to the first non-null cursor; reordering changes the recipient and leaving clears it.
        using DesignSurface surface = new(typeof(GlyphRootComponent));
        ISite site = GetRootSite(surface);
        using DesignerFrame frame = new(site);
        using BehaviorService service = new(site, frame);
        Control window = service.AdornerWindowControl;
        Adorner adorner = new();
        service.Adorners.Add(adorner);

        Rectangle bounds = new(2, 2, 5, 5);
        Point overlap = new(4, 4);
        RecordingBehavior ignored = new();
        RecordingBehavior first = new();
        RecordingBehavior second = new(handled: false);
        RectangleGlyph miss = new(bounds, null, Brushes.Black, ignored);
        RectangleGlyph front = new(bounds, Cursors.Hand, Brushes.Red, first);
        RectangleGlyph back = new(new Rectangle(4, 4, 5, 5), Cursors.Cross, Brushes.Blue, second);
        adorner.Glyphs.AddRange(miss, front, back);

        Assert.False(PropagateHitTest(service, overlap));
        Assert.Same(Cursors.Hand, window.Cursor);
        Assert.True(OnMouseDown(service, MouseButtons.Left, overlap));
        Assert.Equal((front, MouseButtons.Left, overlap), Assert.Single(first.MouseDowns));
        Assert.Empty(second.MouseDowns);

        adorner.Glyphs.Remove(back);
        adorner.Glyphs.Insert(1, back);
        Assert.False(PropagateHitTest(service, overlap));
        Assert.Same(Cursors.Cross, window.Cursor);
        Assert.False(OnMouseDown(service, MouseButtons.Right, overlap));
        Assert.Equal((back, MouseButtons.Right, overlap), Assert.Single(second.MouseDowns));

        Assert.False(PropagateHitTest(service, bounds.Location));
        Assert.Same(Cursors.Hand, window.Cursor);
        Assert.True(OnMouseDown(service, MouseButtons.Left, bounds.Location));
        Assert.Equal((front, MouseButtons.Left, bounds.Location), first.MouseDowns[1]);

        Assert.True(PropagateHitTest(service, Point.Empty));
        Assert.Same(Cursors.Default, window.Cursor);
        Assert.False(OnMouseDown(service, MouseButtons.Left, Point.Empty));
        Assert.Equal(2, first.MouseDowns.Count);
        Assert.Single(second.MouseDowns);
        Assert.Empty(ignored.MouseDowns);

        Point transparentHit = new(10, 10);
        using PointHitTestDesigner designer = new(transparentHit);
        ControlBodyGlyph transparent = new(new Rectangle(transparentHit, new Size(2, 2)), Cursors.SizeAll, null, designer);
        adorner.Glyphs.Add(transparent);
        Assert.True(PropagateHitTest(service, transparentHit));
        Assert.Same(Cursors.SizeAll, window.Cursor);
    }

    [WinFormsFact]
    public void BehaviorService_Paint_DrawsOverlappingGlyphsBackToFront()
    {
        // Each glyph fills its own bounds and the first glyph is painted on top in the overlap.
        using DesignSurface surface = new(typeof(GlyphRootComponent));
        ISite site = GetRootSite(surface);
        using DesignerFrame frame = new(site);
        using BehaviorService service = new(site, frame);
        Adorner adorner = new();
        service.Adorners.Add(adorner);
        adorner.Glyphs.Add(new RectangleGlyph(new Rectangle(2, 2, 5, 5), null, Brushes.Red));
        adorner.Glyphs.Add(new RectangleGlyph(new Rectangle(4, 4, 5, 5), null, Brushes.Blue));

        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.White);
        using PaintEventArgs args = new(graphics, new Rectangle(Point.Empty, bitmap.Size));
        PropagatePaint(service, args);

        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(2, 2).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(4, 4).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(7, 7).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bitmap.GetPixel(9, 9).ToArgb());
    }

    private static ISite GetRootSite(DesignSurface surface)
        => Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost))).RootComponent!.Site!;

    // Invoke the same dispatch methods as the adorner window without creating a native mouse hook.
    [UnsafeAccessor(UnsafeAccessorKind.Method)]
    private static extern bool PropagateHitTest(BehaviorService service, Point point);

    [UnsafeAccessor(UnsafeAccessorKind.Method)]
    private static extern bool OnMouseDown(BehaviorService service, MouseButtons button, Point point);

    [UnsafeAccessor(UnsafeAccessorKind.Method)]
    private static extern void PropagatePaint(BehaviorService service, PaintEventArgs args);

    /// <summary>A component root that does not activate the form designer.</summary>
    [Designer(typeof(GlyphRootDesigner), typeof(IRootDesigner))]
    private sealed class GlyphRootComponent : Component;

    /// <summary>Provides only the root designer services needed to load the design surface.</summary>
    private sealed class GlyphRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>Identifies the point at which the supplied designer permits transparent input.</summary>
    private sealed class PointHitTestDesigner(Point hit) : ControlDesigner
    {
        /// <inheritdoc/>
        protected override bool GetHitTest(Point point) => point == hit;
    }

    /// <summary>Records the glyph, button and location delivered by the behavior service.</summary>
    private sealed class RecordingBehavior(bool handled = true) : DesignBehavior
    {
        public List<(Glyph Glyph, MouseButtons Button, Point Location)> MouseDowns { get; } = [];

        /// <inheritdoc/>
        public override bool OnMouseDown(Glyph? glyph, MouseButtons button, Point mouseLoc)
        {
            MouseDowns.Add((Assert.IsAssignableFrom<Glyph>(glyph), button, mouseLoc));

            return handled;
        }
    }

    /// <summary>Paints a solid rectangle and returns a configurable cursor inside it.</summary>
    private sealed class RectangleGlyph(Rectangle bounds, Cursor? cursor, Brush brush, DesignBehavior? behavior = null)
        : Glyph(behavior)
    {
        /// <inheritdoc/>
        public override Rectangle Bounds => bounds;

        /// <inheritdoc/>
        public override Cursor? GetHitTest(Point point) => Bounds.Contains(point) ? cursor : null;

        /// <inheritdoc/>
        public override void Paint(PaintEventArgs args) => args.Graphics.FillRectangle(brush, Bounds);
    }
}
