// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the relationship between managed control bounds, native geometry, and layout events.
/// </summary>
public class ControlBoundsTests
{
    private static readonly Rectangle s_parentBounds = new(47, 59, 400, 420);
    private static readonly string[] s_resizeEvents =
        [nameof(Control.Layout), nameof(Control.Resize), nameof(Control.SizeChanged)];

    [WinFormsTheory]
    [InlineData(BoundsSpecified.None, 11, 23, 71, 83)]
    [InlineData(BoundsSpecified.X, -19, 23, 71, 83)]
    [InlineData(BoundsSpecified.Y, 11, 37, 71, 83)]
    [InlineData(BoundsSpecified.Width, 11, 23, 101, 83)]
    [InlineData(BoundsSpecified.Height, 11, 23, 71, 123)]
    [InlineData(BoundsSpecified.Location, -19, 37, 71, 83)]
    [InlineData(BoundsSpecified.Size, 11, 23, 101, 123)]
    [InlineData(BoundsSpecified.X | BoundsSpecified.Height, -19, 23, 71, 123)]
    [InlineData(BoundsSpecified.Y | BoundsSpecified.Width, 11, 37, 101, 83)]
    public void Control_SetBounds_WithHandle_ChangesOnlySpecifiedBounds(
        BoundsSpecified specified, int expectedX, int expectedY, int expectedWidth, int expectedHeight)
    {
        // A masked request can move, resize, do both, or leave every axis untouched.
        Rectangle original = new(11, 23, 71, 83);
        Rectangle expected = new(expectedX, expectedY, expectedWidth, expectedHeight);
        using Control parent = new() { Visible = false, Bounds = s_parentBounds };
        using Control control = new() { Parent = parent, Bounds = original };
        CreateChildHandle(parent, control);
        List<string> events = ObserveBoundsEvents(control);
        List<LayoutEventArgs> parentLayouts = [];
        parent.Layout += (_, e) => parentLayouts.Add(e);

        control.SetBounds(-19, 37, 101, 123, specified);

        AssertBounds(expected, control, parent);
        bool moved = expected.Location != original.Location;
        bool resized = expected.Size != original.Size;
        List<string> expectedEvents = [];
        if (moved)
        {
            expectedEvents.Add(nameof(Control.Move));
        }

        if (resized)
        {
            expectedEvents.AddRange(s_resizeEvents);
        }

        Assert.Equal(expectedEvents, events);
        Assert.Equal(resized ? 2 : moved ? 1 : 0, parentLayouts.Count);
        Assert.All(parentLayouts, e =>
        {
            Assert.Same(control, e.AffectedControl);
            Assert.Equal(nameof(Control.Bounds), e.AffectedProperty);
        });

        events.Clear();
        parentLayouts.Clear();
        control.SetBounds(-19, 37, 101, 123, specified);

        AssertBounds(expected, control, parent);
        Assert.Empty(events);
        Assert.Empty(parentLayouts);
    }

    [WinFormsTheory]
    [InlineData(120, 0, 120, 170)]
    [InlineData(0, 140, 160, 140)]
    public void Control_SetBounds_WithPartialMaximum_ClampsOnlyBoundedDimension(
        int maximumWidth, int maximumHeight, int expectedWidth, int expectedHeight)
    {
        // A zero maximum leaves its axis unbounded; a repeated clipped request can still lay out the parent.
        using Control parent = new() { Visible = false, Bounds = s_parentBounds };
        using Control control = new()
        {
            Parent = parent,
            MaximumSize = new Size(maximumWidth, maximumHeight),
            Bounds = new Rectangle(11, 23, 90, 100)
        };
        CreateChildHandle(parent, control);
        List<string> events = ObserveBoundsEvents(control);
        List<LayoutEventArgs> parentLayouts = [];
        parent.Layout += (_, e) => parentLayouts.Add(e);
        Rectangle expected = new(11, 23, expectedWidth, expectedHeight);

        control.SetBounds(-19, 37, 160, 170, BoundsSpecified.Size);

        AssertBounds(expected, control, parent);
        Assert.Equal(s_resizeEvents, events);
        Assert.Equal(2, parentLayouts.Count);

        events.Clear();
        parentLayouts.Clear();
        control.SetBounds(-19, 37, 160, 170, BoundsSpecified.Size);

        AssertBounds(expected, control, parent);
        Assert.Empty(events);
        LayoutEventArgs layout = Assert.Single(parentLayouts);
        Assert.Same(control, layout.AffectedControl);
        Assert.Equal(nameof(Control.Bounds), layout.AffectedProperty);
    }

    [WinFormsFact]
    public void Control_BoundsLocationAndSize_WithHandle_RespectSizeLimits()
    {
        // Bounds and Size can hit opposite limits in one request, while Location leaves size alone.
        using Control parent = new() { Visible = false, Bounds = s_parentBounds };
        using Control control = new()
        {
            Parent = parent,
            Bounds = new Rectangle(11, 23, 100, 110),
            MinimumSize = new Size(70, 80),
            MaximumSize = new Size(120, 140)
        };
        CreateChildHandle(parent, control);
        List<string> events = ObserveBoundsEvents(control);

        control.Bounds = new Rectangle(21, 27, 60, 150);

        AssertBounds(new Rectangle(21, 27, 70, 140), control, parent);
        Assert.Equal([nameof(Control.Move), .. s_resizeEvents], events);

        events.Clear();
        control.Location = new Point(23, 39);

        AssertBounds(new Rectangle(23, 39, 70, 140), control, parent);
        Assert.Equal(new Point(23, 39), control.Location);
        Assert.Equal([nameof(Control.Move)], events);

        Size requested = new(130, 60);
        events.Clear();
        control.Size = requested;

        AssertBounds(new Rectangle(23, 39, 120, 80), control, parent);
        Assert.Equal(new Size(120, 80), control.Size);
        Assert.Equal(s_resizeEvents, events);

        events.Clear();
        control.MinimumSize = Size.Empty;
        control.MaximumSize = Size.Empty;
        AssertBounds(new Rectangle(23, 39, 120, 80), control, parent);
        Assert.Empty(events);

        control.Size = requested;
        AssertBounds(new Rectangle(23, 39, 130, 60), control, parent);
        Assert.Equal(requested, control.Size);
        Assert.Equal(s_resizeEvents, events);
    }

    [WinFormsTheory]
    [InlineData(137, 93)]
    [InlineData(0, 0)]
    public void Control_ClientSize_WithBorder_UpdatesNativeClientAndOuterSize(int clientWidth, int clientHeight)
    {
        // Measure the border on the owned HWND, then resize it from both the client and outer sizes.
        Rectangle original = new(11, 23, 180, 190);
        Size requested = new(clientWidth, clientHeight);
        using Control parent = new() { Visible = false, Bounds = s_parentBounds };
        using BorderedControl control = new() { Parent = parent, Bounds = original };
        CreateChildHandle(parent, control);
        Size nonClient = GetNativeNonClientSize(control);
        List<string> events = ObserveBoundsEvents(control);

        control.ClientSize = requested;

        AssertBounds(new Rectangle(original.Location, requested + nonClient), control, parent);
        AssertClientGeometry(requested, control);
        Assert.Equal(s_resizeEvents, events);

        events.Clear();
        control.ClientSize = requested;

        AssertBounds(new Rectangle(original.Location, requested + nonClient), control, parent);
        AssertClientGeometry(requested, control);
        Assert.Empty(events);

        Size nextClient = new(151, 107);
        control.Size = nextClient + nonClient;

        AssertBounds(new Rectangle(original.Location, nextClient + nonClient), control, parent);
        AssertClientGeometry(nextClient, control);
        Assert.Equal(s_resizeEvents, events);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Control_ClientSize_WithBorder_ClampsNativeOuterSize(bool useMinimum)
    {
        // A limit clips the native client width but leaves the requested client height and managed client size intact.
        Rectangle original = new(11, 23, 180, 190);
        using Control parent = new() { Visible = false, Bounds = s_parentBounds };
        using BorderedControl control = new() { Parent = parent, Bounds = original };
        CreateChildHandle(parent, control);
        Size nonClient = GetNativeNonClientSize(control);
        Size requested = new(120, 130);
        Size limit = (useMinimum ? new Size(155, 100) : new Size(85, 145)) + nonClient;
        Size expectedNativeClient = new(useMinimum ? 155 : 85, requested.Height);

        control.Size = (useMinimum ? new Size(175, 185) : new Size(65, 75)) + nonClient;
        if (useMinimum)
        {
            control.MinimumSize = limit;
        }
        else
        {
            control.MaximumSize = limit;
        }

        List<string> events = ObserveBoundsEvents(control);
        control.ClientSize = requested;

        AssertBounds(new Rectangle(original.Location, expectedNativeClient + nonClient), control, parent);
        Assert.True(PInvokeCore.GetClientRect(control, out RECT nativeClient));
        Assert.Equal(new Rectangle(Point.Empty, expectedNativeClient), (Rectangle)nativeClient);
        Assert.Equal(requested, control.ClientSize);
        Assert.Equal(new Rectangle(Point.Empty, requested), control.ClientRectangle);
        Assert.Equal(s_resizeEvents, events);
    }

    private static void CreateChildHandle(Control parent, Control control)
    {
        // Create the parent HWND first so the child isn't attached to the parking window.
        Assert.NotEqual(IntPtr.Zero, parent.Handle);
        Assert.NotEqual(IntPtr.Zero, control.Handle);
    }

    private static List<string> ObserveBoundsEvents(Control control)
    {
        List<string> events = [];
        control.Move += (_, _) => events.Add(nameof(Control.Move));
        control.Layout += (_, _) => events.Add(nameof(Control.Layout));
        control.Resize += (_, _) => events.Add(nameof(Control.Resize));
        control.SizeChanged += (_, _) => events.Add(nameof(Control.SizeChanged));

        return events;
    }

    private static void AssertBounds(Rectangle expected, Control control, Control parent)
    {
        Assert.Equal(expected, control.Bounds);
        Assert.True(parent.IsHandleCreated);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(parent.HWND, PInvoke.GetParent(control));
        Assert.True(PInvokeCore.GetWindowRect(control, out RECT nativeBounds));
        PInvokeCore.MapWindowPoints(HWND.Null, parent, ref nativeBounds);
        Assert.Equal(expected, (Rectangle)nativeBounds);
    }

    private static void AssertClientGeometry(Size expected, Control control)
    {
        Rectangle expectedClient = new(Point.Empty, expected);
        Assert.True(PInvokeCore.GetClientRect(control, out RECT nativeClient));
        Assert.Equal(expectedClient, (Rectangle)nativeClient);
        Assert.Equal(expectedClient, control.ClientRectangle);
        Assert.Equal(expected, control.ClientSize);
    }

    private static Size GetNativeNonClientSize(Control control)
    {
        Assert.True(PInvokeCore.GetWindowRect(control, out RECT nativeBounds));
        Assert.True(PInvokeCore.GetClientRect(control, out RECT nativeClient));
        Size nonClient = nativeBounds.Size - nativeClient.Size;
        Assert.True(nonClient.Width > 0);
        Assert.True(nonClient.Height > 0);

        return nonClient;
    }

    /// <summary>
    ///  A control that has a native border without custom layout or client sizing.
    /// </summary>
    private sealed class BorderedControl : Control
    {
        /// <inheritdoc/>
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.Style |= (int)WINDOW_STYLE.WS_BORDER;
                return parameters;
            }
        }
    }
}
