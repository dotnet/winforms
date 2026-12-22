// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Runtime.CompilerServices;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the managed state of a control before its native window exists.
/// </summary>
public class ControlConstructionTests
{
    /// <summary>
    ///  Identifies the public constructor exercised by a test case.
    /// </summary>
    public enum Constructor
    {
        Default,
        Text,
        TextAndBounds,
        ParentAndText,
        ParentTextAndBounds
    }

    // Scenario: each public constructor initializes managed state, and reading each property
    // individually leaves the control without a native window.
    [WinFormsTheory]
    [InlineData(Constructor.Default, null, 0, 0, 0, 0)]
    [InlineData(Constructor.Text, "Text", 0, 0, 0, 0)]
    [InlineData(Constructor.TextAndBounds, null, -1, -2, -3, -4)]
    [InlineData(Constructor.TextAndBounds, "Text", 1, 2, 3, 4)]
    [InlineData(Constructor.ParentAndText, "", 0, 0, 0, 0)]
    [InlineData(Constructor.ParentAndText, "Child", 0, 0, 0, 0)]
    [InlineData(Constructor.ParentTextAndBounds, "Child", 1, 2, 3, 4)]
    public void Control_Ctor_InitializesWithoutCreatingHandle(
        Constructor constructor, string? text, int left, int top, int width, int height)
    {
        using Control? parent = constructor is Constructor.ParentAndText or Constructor.ParentTextAndBounds
            ? new Control()
            : null;
        using Control control = constructor switch
        {
            Constructor.Default => new(),
            Constructor.Text => new(text),
            Constructor.TextAndBounds => new(text, left, top, width, height),
            Constructor.ParentAndText => new(parent, text),
            Constructor.ParentTextAndBounds => new(parent, text, left, top, width, height),
            _ => throw new ArgumentOutOfRangeException(nameof(constructor))
        };

        Assert.False(control.IsHandleCreated);
        Assert.False(parent?.IsHandleCreated ?? false);

        bool handleCreated = false;
        control.HandleCreated += (_, _) => handleCreated = true;

        Assert.Empty(Read(control.Name));
        Assert.Null(Read(control.Tag));
        Assert.Equal(text ?? string.Empty, Read(control.Text));
        Assert.Same(parent, Read(control.Parent));
        Assert.Equal(new Rectangle(left, top, width, height), Read(control.Bounds));
        Assert.Equal(new Rectangle(0, 0, width, height), Read(control.ClientRectangle));
        Assert.Equal(new Size(width, height), Read(control.ClientSize));
        Assert.Equal(new Point(left, top), Read(control.Location));
        Assert.Equal(new Size(width, height), Read(control.Size));
        Assert.False(Read(control.Created));
        Assert.True(Read(control.Enabled));
        Assert.True(Read(control.Visible));
        Assert.True(Read(control.TabStop));
        Assert.True(Read(control.CausesValidation));

        const ControlStyles DefaultStyles =
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.StandardClick
            | ControlStyles.StandardDoubleClick | ControlStyles.UseTextForAccessibility | ControlStyles.Selectable;
        foreach (ControlStyles style in Enum.GetValues<ControlStyles>())
        {
            Assert.Equal((DefaultStyles & style) == style, Read(GetStyle(control, style), $"GetStyle({style})"));
        }

        _ = Read(control.AccessibilityObject);
        _ = Read(control.AccessibleDefaultActionDescription);
        _ = Read(control.AccessibleDescription);
        _ = Read(control.AccessibleName);
        _ = Read(control.AccessibleRole);
        _ = Read(control.AllowDrop);
        _ = Read(control.Anchor);
        _ = Read(control.AutoScrollOffset);
        _ = Read(control.AutoSize);
        _ = Read(control.BackColor);
        _ = Read(control.BackgroundImage);
        _ = Read(control.BackgroundImageLayout);
        _ = Read(control.BindingContext);
        _ = Read(control.Bottom);
        _ = Read(control.CanFocus);
        _ = Read(control.CanSelect);
        _ = Read(control.Capture);
        _ = Read(control.CompanyName);
        _ = Read(control.Container);
        _ = Read(control.ContainsFocus);
        _ = Read(control.ContextMenuStrip);
        _ = Read(control.Controls);
        _ = Read(control.Cursor);
        Assert.Empty(Read(control.DataBindings));
        _ = Read(control.DisplayRectangle);
        _ = Read(control.Disposing);
        _ = Read(control.Dock);
        _ = Read(control.Focused);
        _ = Read(control.Font);
        _ = Read(control.ForeColor);
        _ = Read(control.HasChildren);
        _ = Read(control.Height);
        _ = Read(control.ImeMode);
        _ = Read(control.InvokeRequired);
        _ = Read(control.IsAccessible);
        _ = Read(control.IsAncestorSiteInDesignMode);
        _ = Read(control.IsDisposed);
        _ = Read(control.IsMirrored);
        _ = Read(control.LayoutEngine);
        _ = Read(control.Left);
        _ = Read(control.Margin);
        _ = Read(control.MaximumSize);
        _ = Read(control.MinimumSize);
        _ = Read(control.Padding);
        _ = Read(control.PreferredSize);
        _ = Read(control.ProductName);
        _ = Read(control.ProductVersion);
        _ = Read(control.RecreatingHandle);
        _ = Read(control.Region);
        _ = Read(control.Right);
        _ = Read(control.RightToLeft);
        _ = Read(control.Site);
        _ = Read(control.TabIndex);
        _ = Read(control.Top);
        _ = Read(control.TopLevelControl);
        _ = Read(control.UseWaitCursor);
        _ = Read(control.VisualStylesMode);
        _ = Read(control.Width);
        _ = Read(control.WindowTarget);

        T Read<T>(T value, [CallerArgumentExpression(nameof(value))] string? member = null)
        {
            Assert.False(control.IsHandleCreated || handleCreated, $"{member} created a handle.");
            Assert.False(parent?.IsHandleCreated ?? false, $"{member} created the parent's handle.");
            return value;
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method)]
    private static extern bool GetStyle(Control control, ControlStyles style);
}
