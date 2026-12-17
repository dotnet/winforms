// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests managed ancestry and native coordinate queries on a control hierarchy.
/// </summary>
public class ControlHierarchyNavigationTests
{
    [WinFormsFact]
    public void Control_HierarchyQueries_OnHiddenDescendant_DoNotCreateHandles()
    {
        // A hidden leaf belongs to the form but resolves its nearest container separately.
        using Form form = new();
        using ContainerControl container = new() { Parent = form };
        using Panel panel = new() { Parent = container };
        using Control leaf = new() { Parent = panel, Visible = false };
        using Panel sibling = new() { Parent = form };

        Assert.True(form.Contains(leaf));
        Assert.False(sibling.Contains(leaf));
        Assert.Same(form, leaf.FindForm());
        Assert.Same(form, form.FindForm());
        Assert.Same(container, leaf.GetContainerControl());
        Assert.Same(form, sibling.GetContainerControl());

        Assert.False(form.IsHandleCreated);
        Assert.False(container.IsHandleCreated);
        Assert.False(panel.IsHandleCreated);
        Assert.False(leaf.IsHandleCreated);
        Assert.False(sibling.IsHandleCreated);
    }

    [WinFormsFact]
    public void Control_GetChildAtPoint_UsesImmediateChildrenAndReceiverCoordinates()
    {
        // The same physical point hits the panel from the form and the leaf from the panel.
        using Form form = new() { ClientSize = new Size(200, 150) };
        using Panel panel = new()
        {
            Parent = form,
            Bounds = new Rectangle(31, 23, 100, 90),
            BorderStyle = BorderStyle.FixedSingle
        };
        using Control leaf = new() { Parent = panel, Bounds = new Rectangle(11, 13, 30, 20) };
        Point formOrigin = GetNativeClientOrigin(form);
        Point panelOrigin = GetNativeClientOrigin(panel);
        _ = leaf.Handle;
        Assert.Equal(form.HWND, PInvoke.GetParent(panel));
        Assert.Equal(panel.HWND, PInvoke.GetParent(leaf));
        Assert.True(PInvokeCore.GetWindowRect(leaf.HWND, out RECT leafBounds));

        Point panelPoint = new(leafBounds.left + 2 - panelOrigin.X, leafBounds.top + 3 - panelOrigin.Y);
        Point formPoint = new(leafBounds.left + 2 - formOrigin.X, leafBounds.top + 3 - formOrigin.Y);
        Assert.Same(panel, form.GetChildAtPoint(formPoint));
        Assert.Same(panel, form.GetChildAtPoint(formPoint, GetChildAtPointSkip.None));
        Assert.Same(leaf, panel.GetChildAtPoint(panelPoint));
        Assert.Null(panel.GetChildAtPoint(new Point(leafBounds.right - panelOrigin.X, panelPoint.Y)));
        Assert.Null(form.GetChildAtPoint(new Point(-1, formPoint.Y), GetChildAtPointSkip.None));
    }

    [WinFormsTheory]
    [InlineData(GetChildAtPointSkip.None)]
    [InlineData(GetChildAtPointSkip.Invisible)]
    [InlineData(GetChildAtPointSkip.Disabled)]
    [InlineData(GetChildAtPointSkip.Transparent)]
    [InlineData(GetChildAtPointSkip.Invisible | GetChildAtPointSkip.Disabled)]
    [InlineData(GetChildAtPointSkip.Invisible | GetChildAtPointSkip.Transparent)]
    [InlineData(GetChildAtPointSkip.Disabled | GetChildAtPointSkip.Transparent)]
    [InlineData(GetChildAtPointSkip.Invisible | GetChildAtPointSkip.Disabled | GetChildAtPointSkip.Transparent)]
    public void Control_GetChildAtPoint_SkipFlags_ExcludeOnlyMatchingChildren(GetChildAtPointSkip skipValue)
    {
        // Each excluded front window should independently reveal the eligible child behind it.
        using Form form = new() { ClientSize = new Size(200, 100) };
        using Control invisible = new() { Bounds = new Rectangle(10, 10, 30, 30), Visible = false };
        using Control disabled = new() { Bounds = new Rectangle(50, 10, 30, 30), Enabled = false };
        using TransparentControl transparent = new() { Bounds = new Rectangle(90, 10, 30, 30) };
        using Control fallback = new() { Bounds = new Rectangle(0, 0, 130, 50) };
        form.Controls.AddRange([invisible, disabled, transparent, fallback]);
        Point formOrigin = GetNativeClientOrigin(form);
        Point invisiblePoint = GetHitPoint(invisible);
        Point disabledPoint = GetHitPoint(disabled);
        Point transparentPoint = GetHitPoint(transparent);
        Assert.Equal(form.HWND, PInvoke.GetParent(fallback));

        Assert.Same(
            skipValue.HasFlag(GetChildAtPointSkip.Invisible) ? fallback : invisible,
            form.GetChildAtPoint(invisiblePoint, skipValue));
        Assert.Same(
            skipValue.HasFlag(GetChildAtPointSkip.Disabled) ? fallback : disabled,
            form.GetChildAtPoint(disabledPoint, skipValue));
        Assert.Same(
            skipValue.HasFlag(GetChildAtPointSkip.Transparent) ? fallback : transparent,
            form.GetChildAtPoint(transparentPoint, skipValue));

        if (skipValue == GetChildAtPointSkip.None)
        {
            Assert.Same(invisible, form.GetChildAtPoint(invisiblePoint));
            Assert.Same(disabled, form.GetChildAtPoint(disabledPoint));
            Assert.Same(transparent, form.GetChildAtPoint(transparentPoint));
        }

        Point GetHitPoint(Control child)
        {
            Point childOrigin = GetNativeClientOrigin(child);
            Assert.Equal(form.HWND, PInvoke.GetParent(child));

            return new Point(childOrigin.X - formOrigin.X + 1, childOrigin.Y - formOrigin.Y + 1);
        }
    }

    [WinFormsTheory]
    [InlineData((GetChildAtPointSkip)(-1))]
    [InlineData((GetChildAtPointSkip)8 | GetChildAtPointSkip.Invisible)]
    public void Control_GetChildAtPoint_InvalidSkipFlags_DoNotCreateHandle(GetChildAtPointSkip skipValue)
    {
        // Reject negative flags and a mix of known and unknown bits before creating an HWND.
        using Control control = new();

        Assert.Throws<InvalidEnumArgumentException>(nameof(skipValue), () => control.GetChildAtPoint(Point.Empty, skipValue));
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void Control_PointToClientAndScreen_UseNativeClientOriginsInNestedHierarchy()
    {
        // A point outside the leaf client area still translates using the native client origins.
        using Form form = new() { ClientSize = new Size(200, 150) };
        using Panel panel = new()
        {
            Parent = form,
            Bounds = new Rectangle(31, 23, 100, 90),
            BorderStyle = BorderStyle.FixedSingle
        };
        using Control leaf = new() { Parent = panel, Bounds = new Rectangle(11, 13, 30, 20) };

        _ = form.Handle;
        Point panelOrigin = GetNativeClientOrigin(panel);
        Point leafOrigin = GetNativeClientOrigin(leaf);
        Assert.Equal(form.HWND, PInvoke.GetParent(panel));
        Assert.Equal(panel.HWND, PInvoke.GetParent(leaf));

        Point leafPoint = new(-3, 5);
        Point screenPoint = new(leafOrigin.X + leafPoint.X, leafOrigin.Y + leafPoint.Y);
        Point panelPoint = new(screenPoint.X - panelOrigin.X, screenPoint.Y - panelOrigin.Y);

        Assert.Equal(screenPoint, leaf.PointToScreen(leafPoint));
        Assert.Equal(leafPoint, leaf.PointToClient(screenPoint));
        Assert.Equal(screenPoint, panel.PointToScreen(panelPoint));
        Assert.Equal(panelPoint, panel.PointToClient(screenPoint));
    }

    private static Point GetNativeClientOrigin(Control control)
    {
        Point origin = Point.Empty;
        Assert.True(PInvoke.ClientToScreen(control, ref origin));

        return origin;
    }

    /// <summary>
    ///  A control whose native window can be excluded by transparent hit testing.
    /// </summary>
    private sealed class TransparentControl : Control
    {
        /// <inheritdoc/>
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= (int)WINDOW_EX_STYLE.WS_EX_TRANSPARENT;
                return parameters;
            }
        }
    }
}
