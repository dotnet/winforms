// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Drawing.Design;
using System.Windows.Forms.Design.Behavior;
using Moq;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Covers container-specific behavior on a hosted design surface.
/// </summary>
public class PanelAndGroupBoxDesignSurfaceTests
{
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Panel_ScrollMessage_MovesSelectedChildGlyphs(bool horizontal)
    {
        // Scrolling either axis moves the selected child's adorners without reselecting it.
        using DesignSurface surface = CreateSurface();
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var root = (Control)host.RootComponent;
        using DesignerFrame frame = new(root.Site!) { Size = root.Size + root.Size };
        frame.Initialize(root);

        var services = (IServiceContainer)host;
        var toolbox = new Mock<IToolboxService>();
        toolbox.Setup(service => service.SetCursor()).Returns(true);
        services.AddService(typeof(IToolboxService), toolbox.Object);
        services.AddService(typeof(IOverlayService), frame);
        using BehaviorService behavior = new(root.Site!, frame);
        services.AddService(typeof(BehaviorService), behavior);
        using SelectionManager manager = new(root.Site!, behavior);
        services.AddService(typeof(SelectionManager), manager);

        var panel = (Panel)host.CreateComponent(typeof(Panel));
        Assert.IsType<PanelDesigner>(host.GetDesigner(panel));
        panel.AutoScroll = true;
        panel.BorderStyle = BorderStyle.FixedSingle;
        panel.AutoScrollMinSize = panel.Size + panel.Size;
        root.Controls.Add(panel);

        var child = (Button)host.CreateComponent(typeof(Button));
        child.Location = new(panel.Width / 4, panel.Height / 4);
        panel.Controls.Add(child);
        frame.CreateControl();
        panel.PerformLayout();
        Assert.True(panel.HorizontalScroll.Visible);
        Assert.True(panel.VerticalScroll.Visible);

        var selection = (ISelectionService)surface.GetService(typeof(ISelectionService))!;
        selection.SetSelectedComponents(new[] { child });
        Rectangle[] before = GetSelectionGlyphBounds(manager);
        Rectangle bodyBefore = GetBodyGlyphBounds(manager, child);
        Assert.NotEmpty(before);
        Assert.Equal(Point.Empty, panel.AutoScrollPosition);
        int invalidations = 0;
        panel.Invalidated += (_, _) => invalidations++;

        PInvokeCore.SendMessage(
            panel,
            horizontal ? PInvokeCore.WM_HSCROLL : PInvokeCore.WM_VSCROLL,
            (WPARAM)(int)SCROLLBAR_COMMAND.SB_LINEDOWN,
            0);

        Point offset = panel.AutoScrollPosition;
        Assert.True((horizontal ? offset.X : offset.Y) < 0);
        Assert.Equal(0, horizontal ? offset.Y : offset.X);
        Assert.Same(child, selection.PrimarySelection);
        Assert.Equal(before.Select(bounds => Translate(bounds, offset)), GetSelectionGlyphBounds(manager));
        Assert.Equal(Translate(bodyBefore, offset), GetBodyGlyphBounds(manager, child));
        Assert.True(invalidations > 0);
    }

    [WinFormsTheory]
    [InlineData(BorderStyle.FixedSingle)]
    [InlineData(BorderStyle.Fixed3D)]
    public void Panel_AddControl_UsesClientOriginAndScrollOffset(BorderStyle border)
    {
        // A drop inside the viewport excludes the native border and retains the scroll offset in design coordinates.
        using DesignSurface surface = CreateSurface();
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var root = (Control)host.RootComponent;
        var panel = (Panel)host.CreateComponent(typeof(Panel));
        var designer = Assert.IsType<PanelDesigner>(host.GetDesigner(panel));
        panel.BorderStyle = border;
        panel.AutoScroll = true;
        panel.AutoScrollMinSize = panel.Size + panel.Size;
        root.Controls.Add(panel);
        root.CreateControl();
        panel.PerformLayout();
        panel.AutoScrollPosition = new Point(panel.ClientSize.Width / 2, panel.ClientSize.Height / 2);

        Point clientPoint = new(panel.ClientSize.Width / 4, panel.ClientSize.Height / 4);
        Point screenLocation = panel.PointToScreen(clientPoint);
        Point scroll = panel.AutoScrollPosition;
        Point outerPoint = root.PointToScreen(panel.Location);
        Point clientOrigin = panel.PointToScreen(Point.Empty);
        Assert.InRange(clientOrigin.X - outerPoint.X, 1, clientPoint.X);
        Assert.InRange(clientOrigin.Y - outerPoint.Y, 1, clientPoint.Y);
        Assert.True(scroll.X < 0 && scroll.Y < 0);

        var child = (Button)host.CreateComponent(typeof(Button));
        designer.AddControl(child, new Hashtable { ["Location"] = screenLocation });

        Assert.Same(panel, child.Parent);
        Assert.Equal(scroll, panel.AutoScrollPosition);
        Assert.Equal(clientPoint, child.Location);
        Assert.Equal(new Point(clientPoint.X - scroll.X, clientPoint.Y - scroll.Y),
            TypeDescriptor.GetProperties(child)[nameof(Control.Location)]!.GetValue(child));
    }

    [WinFormsFact]
    public void Panel_GetHitTest_OnlyScrollBarsAreLive()
    {
        // Both native scroll bars are live; the client and leading border remain designer-owned.
        using DesignSurface surface = CreateSurface();
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var root = (Control)host.RootComponent;
        var panel = (Panel)host.CreateComponent(typeof(Panel));
        var designer = Assert.IsType<PanelDesigner>(host.GetDesigner(panel));
        panel.AutoScroll = true;
        panel.AutoScrollMinSize = panel.Size + panel.Size;
        panel.BorderStyle = BorderStyle.FixedSingle;
        root.Controls.Add(panel);
        root.CreateControl();
        panel.PerformLayout();
        Assert.True(panel.HorizontalScroll.Visible);
        Assert.True(panel.VerticalScroll.Visible);

        Rectangle outer = root.RectangleToScreen(panel.Bounds);
        Rectangle client = panel.RectangleToScreen(panel.ClientRectangle);
        int rightBorder = client.Left - outer.Left;
        int bottomBorder = client.Top - outer.Top;
        Point horizontalBar = new(client.Left + client.Width / 2, (client.Bottom + outer.Bottom - bottomBorder) / 2);
        Point verticalBar = new((client.Right + outer.Right - rightBorder) / 2, client.Top + client.Height / 2);
        Point clientCenter = new(horizontalBar.X, verticalBar.Y);
        Point leftBorder = new(outer.Left, clientCenter.Y);

        Assert.True(IsLiveRegion(horizontalBar));
        Assert.True(IsLiveRegion(verticalBar));
        Assert.False(IsLiveRegion(clientCenter));
        Assert.False(IsLiveRegion(leftBorder));

        bool IsLiveRegion(Point point)
        {
            PInvokeCore.SendMessage(panel, PInvokeCore.WM_NCHITTEST, 0, PARAM.FromLowHigh(point.X, point.Y));
            return (bool)designer.TestAccessor.Dynamic._liveRegion;
        }
    }

    [WinFormsTheory]
    [InlineData(GroupBoxPlacement.Default)]
    [InlineData(GroupBoxPlacement.Caption)]
    [InlineData(GroupBoxPlacement.LeadingBorder)]
    [InlineData(GroupBoxPlacement.Interior)]
    public void GroupBox_AddControl_RespectsChildDisplayArea(GroupBoxPlacement placement)
    {
        // Default placement and a drop in the caption/border use the child area origin; an interior drop stays put.
        using DesignSurface surface = CreateSurface();
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var root = (Control)host.RootComponent;
        var group = (GroupBox)host.CreateComponent(typeof(GroupBox));
        var designer = Assert.IsType<GroupBoxDesigner>(host.GetDesigner(group));
        group.Text = "Caption";
        root.Controls.Add(group);
        root.CreateControl();

        Rectangle area = group.DisplayRectangle;
        Assert.True(area.Left > group.ClientRectangle.Left);
        Assert.True(area.Top > group.ClientRectangle.Top);
        Point interior = new(area.Left + area.Width / 4, area.Top + area.Height / 4);
        Point expected = placement switch
        {
            GroupBoxPlacement.Default => area.Location,
            GroupBoxPlacement.Caption => new(interior.X, area.Top),
            GroupBoxPlacement.LeadingBorder => new(area.Left, interior.Y),
            _ => interior
        };

        Hashtable defaults = [];
        if (placement != GroupBoxPlacement.Default)
        {
            Point requested = placement switch
            {
                GroupBoxPlacement.Caption => new(interior.X, group.ClientRectangle.Top),
                GroupBoxPlacement.LeadingBorder => new(group.ClientRectangle.Left, interior.Y),
                _ => interior
            };

            defaults["Location"] = group.PointToScreen(requested);
        }

        var child = (Button)host.CreateComponent(typeof(Button));
        designer.AddControl(child, defaults);

        Assert.Same(group, child.Parent);
        Assert.Equal(expected, child.Location);
        Assert.True(area.Contains(child.Bounds));
    }

    [WinFormsTheory]
    [InlineData(InheritanceLevel.NotInherited, true)]
    [InlineData(InheritanceLevel.Inherited, true)]
    [InlineData(InheritanceLevel.InheritedReadOnly, false)]
    public void Panel_Inheritance_DeterminesDesignTimeEditability(InheritanceLevel level, bool editable)
    {
        // Private inheritance disables edits to the panel and its child collection; ordinary and editable inheritance do not.
        InheritanceAttribute inheritance = new(level);
        var inheritanceService = new Mock<IInheritanceService>();
        inheritanceService.Setup(service => service.GetInheritanceAttribute(It.IsAny<IComponent>()))
            .Returns((IComponent component) => component is Panel ? inheritance : InheritanceAttribute.NotInherited);

        using DesignSurface surface = CreateSurface(inheritanceService.Object);
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var panel = (Panel)host.CreateComponent(typeof(Panel));
        var designer = Assert.IsType<PanelDesigner>(host.GetDesigner(panel));
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(panel);

        Assert.Equal(!editable, properties[nameof(Control.Location)]!.IsReadOnly);
        Assert.Equal(!editable, properties[nameof(Control.Size)]!.IsReadOnly);
        Assert.Equal(editable, ((IOleDragClient)designer).CanModifyComponents);
        Assert.Equal(
            editable ? SelectionRules.Visible | SelectionRules.Moveable | SelectionRules.AllSizeable : SelectionRules.Visible,
            designer.SelectionRules);
    }

    private static Rectangle[] GetSelectionGlyphBounds(SelectionManager manager)
        => [.. manager.SelectionGlyphAdorner.Glyphs.Cast<Glyph>().Select(glyph => glyph.Bounds)];

    private static Rectangle GetBodyGlyphBounds(SelectionManager manager, Control child)
        => Assert.Single(manager.BodyGlyphAdorner.Glyphs.Cast<ControlBodyGlyph>(),
            glyph => glyph.RelatedComponent == child).Bounds;

    private static Rectangle Translate(Rectangle bounds, Point offset)
        => bounds with { X = bounds.X + offset.X, Y = bounds.Y + offset.Y };

    private static DesignSurface CreateSurface(IInheritanceService? inheritanceService = null)
    {
        DesignSurface surface = new();
        var services = (IServiceContainer)surface.GetService(typeof(IServiceContainer))!;
        WindowsFormsDesignerOptionService options = new();
        options.CompatibilityOptions.UseSnapLines = true;
        services.AddService(typeof(DesignerOptionService), options);
        if (inheritanceService is not null)
        {
            services.AddService(typeof(IInheritanceService), inheritanceService);
        }

        surface.BeginLoad(typeof(SurfaceRoot));
        return surface;
    }

    /// <summary>
    ///  Supplies the control root required by the selection manager without the document designer's clipboard commands.
    /// </summary>
    [Designer(typeof(SurfaceRootDesigner), typeof(IRootDesigner))]
    private sealed class SurfaceRoot : Control
    {
        /// <inheritdoc/>
        protected override Size DefaultSize => new(400, 300);
    }

    /// <summary>
    ///  Hosts the design-time component tree without activating a document designer.
    /// </summary>
    private sealed class SurfaceRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => Component;
    }

    /// <summary>
    ///  Identifies where a new control is placed relative to a group box.
    /// </summary>
    public enum GroupBoxPlacement
    {
        Default,
        Caption,
        LeadingBorder,
        Interior
    }
}
