// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms.DataBinding.TestUtilities;
using System.Windows.Forms.TestUtilities;
using Size = System.Drawing.Size;

namespace System.Windows.Forms.Tests;

public partial class ToolStripButtonTests
{
    [WinFormsFact]
    public void ToolStripButton_Ctor_Default()
    {
        using SubToolStripButton item = new();
        Assert.NotNull(item.AccessibilityObject);
        Assert.Same(item.AccessibilityObject, item.AccessibilityObject);
        Assert.Null(item.AccessibleDefaultActionDescription);
        Assert.Null(item.AccessibleDescription);
        Assert.Null(item.AccessibleName);
        Assert.Equal(AccessibleRole.Default, item.AccessibleRole);
        Assert.Equal(ToolStripItemAlignment.Left, item.Alignment);
        Assert.False(item.AllowDrop);
        Assert.Equal(AnchorStyles.Top | AnchorStyles.Left, item.Anchor);
        Assert.True(item.AutoSize);
        Assert.True(item.AutoToolTip);
        Assert.True(item.Available);
        Assert.Equal(Control.DefaultBackColor, item.BackColor);
        Assert.Null(item.BackgroundImage);
        Assert.Equal(ImageLayout.Tile, item.BackgroundImageLayout);
        Assert.Equal(new Rectangle(0, 0, 23, 23), item.Bounds);
        Assert.True(item.CanSelect);
        Assert.True(item.CanRaiseEvents);
        Assert.False(item.Checked);
        Assert.False(item.CheckOnClick);
        Assert.Equal(CheckState.Unchecked, item.CheckState);
        Assert.Null(item.Container);
        Assert.Equal(new Rectangle(2, 2, 19, 19), item.ContentRectangle);
        Assert.True(item.DefaultAutoToolTip);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DefaultDisplayStyle);
        Assert.Equal(new Padding(0, 1, 0, 2), item.DefaultMargin);
        Assert.Equal(Padding.Empty, item.DefaultPadding);
        Assert.Equal(new Size(23, 23), item.DefaultSize);
        Assert.False(item.DesignMode);
        Assert.True(item.DismissWhenClicked);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DisplayStyle);
        Assert.Equal(DockStyle.None, item.Dock);
        Assert.False(item.DoubleClickEnabled);
        Assert.True(item.Enabled);
        Assert.NotNull(item.Events);
        Assert.Same(item.Events, item.Events);
        Assert.NotNull(item.Font);
        Assert.NotSame(Control.DefaultFont, item.Font);
        Assert.Same(item.Font, item.Font);
        Assert.Equal(Control.DefaultForeColor, item.ForeColor);
        Assert.Equal(23, item.Height);
        Assert.Null(item.Image);
        Assert.Equal(ContentAlignment.MiddleCenter, item.ImageAlign);
        Assert.Equal(-1, item.ImageIndex);
        Assert.Empty(item.ImageKey);
        Assert.Equal(ToolStripItemImageScaling.SizeToFit, item.ImageScaling);
        Assert.Equal(Color.Empty, item.ImageTransparentColor);
        Assert.False(item.IsDisposed);
        Assert.False(item.IsOnDropDown);
        Assert.False(item.IsOnOverflow);
        Assert.Equal(new Padding(0, 1, 0, 2), item.Margin);
        Assert.Equal(MergeAction.Append, item.MergeAction);
        Assert.Equal(-1, item.MergeIndex);
        Assert.Empty(item.Name);
        Assert.Equal(ToolStripItemOverflow.AsNeeded, item.Overflow);
        Assert.Null(item.OwnerItem);
        Assert.Equal(Padding.Empty, item.Padding);
        Assert.Null(item.Parent);
        Assert.Equal(ToolStripItemPlacement.None, item.Placement);
        Assert.False(item.Pressed);
        Assert.Equal(RightToLeft.Inherit, item.RightToLeft);
        Assert.False(item.RightToLeftAutoMirrorImage);
        Assert.False(item.Selected);
        Assert.Equal(SystemInformation.MenuAccessKeysUnderlined, item.ShowKeyboardCues);
        Assert.Null(item.Site);
        Assert.Equal(new Size(23, 23), item.Size);
        Assert.Null(item.Tag);
        Assert.Empty(item.Text);
        Assert.Equal(ContentAlignment.MiddleCenter, item.TextAlign);
        Assert.Equal(ToolStripTextDirection.Horizontal, item.TextDirection);
        Assert.Equal(TextImageRelation.ImageBeforeText, item.TextImageRelation);
        Assert.Empty(item.ToolTipText);
        Assert.False(item.Visible);
        Assert.Equal(23, item.Width);
    }

    [WinFormsTheory]
    [StringWithNullData]
    public void ToolStripButton_Ctor_String(string text)
    {
        using SubToolStripButton item = new(text);
        Assert.NotNull(item.AccessibilityObject);
        Assert.Same(item.AccessibilityObject, item.AccessibilityObject);
        Assert.Null(item.AccessibleDefaultActionDescription);
        Assert.Null(item.AccessibleDescription);
        Assert.Null(item.AccessibleName);
        Assert.Equal(AccessibleRole.Default, item.AccessibleRole);
        Assert.Equal(ToolStripItemAlignment.Left, item.Alignment);
        Assert.False(item.AllowDrop);
        Assert.Equal(AnchorStyles.Top | AnchorStyles.Left, item.Anchor);
        Assert.True(item.AutoSize);
        Assert.True(item.AutoToolTip);
        Assert.True(item.Available);
        Assert.Equal(Control.DefaultBackColor, item.BackColor);
        Assert.Null(item.BackgroundImage);
        Assert.Equal(ImageLayout.Tile, item.BackgroundImageLayout);
        Assert.Equal(new Rectangle(0, 0, 23, 23), item.Bounds);
        Assert.True(item.CanSelect);
        Assert.True(item.CanRaiseEvents);
        Assert.False(item.Checked);
        Assert.False(item.CheckOnClick);
        Assert.Equal(CheckState.Unchecked, item.CheckState);
        Assert.Null(item.Container);
        Assert.Equal(new Rectangle(2, 2, 19, 19), item.ContentRectangle);
        Assert.True(item.DefaultAutoToolTip);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DefaultDisplayStyle);
        Assert.Equal(new Padding(0, 1, 0, 2), item.DefaultMargin);
        Assert.Equal(Padding.Empty, item.DefaultPadding);
        Assert.Equal(new Size(23, 23), item.DefaultSize);
        Assert.False(item.DesignMode);
        Assert.True(item.DismissWhenClicked);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DisplayStyle);
        Assert.Equal(DockStyle.None, item.Dock);
        Assert.False(item.DoubleClickEnabled);
        Assert.True(item.Enabled);
        Assert.NotNull(item.Events);
        Assert.Same(item.Events, item.Events);
        Assert.NotNull(item.Font);
        Assert.NotSame(Control.DefaultFont, item.Font);
        Assert.Same(item.Font, item.Font);
        Assert.Equal(Control.DefaultForeColor, item.ForeColor);
        Assert.Equal(23, item.Height);
        Assert.Null(item.Image);
        Assert.Equal(ContentAlignment.MiddleCenter, item.ImageAlign);
        Assert.Equal(-1, item.ImageIndex);
        Assert.Empty(item.ImageKey);
        Assert.Equal(ToolStripItemImageScaling.SizeToFit, item.ImageScaling);
        Assert.Equal(Color.Empty, item.ImageTransparentColor);
        Assert.False(item.IsDisposed);
        Assert.False(item.IsOnDropDown);
        Assert.False(item.IsOnOverflow);
        Assert.Equal(new Padding(0, 1, 0, 2), item.Margin);
        Assert.Equal(MergeAction.Append, item.MergeAction);
        Assert.Equal(-1, item.MergeIndex);
        Assert.Empty(item.Name);
        Assert.Equal(ToolStripItemOverflow.AsNeeded, item.Overflow);
        Assert.Null(item.OwnerItem);
        Assert.Equal(Padding.Empty, item.Padding);
        Assert.Null(item.Parent);
        Assert.Equal(ToolStripItemPlacement.None, item.Placement);
        Assert.False(item.Pressed);
        Assert.Equal(RightToLeft.Inherit, item.RightToLeft);
        Assert.False(item.RightToLeftAutoMirrorImage);
        Assert.False(item.Selected);
        Assert.Equal(SystemInformation.MenuAccessKeysUnderlined, item.ShowKeyboardCues);
        Assert.Null(item.Site);
        Assert.Equal(new Size(23, 23), item.Size);
        Assert.Null(item.Tag);
        Assert.Equal(text, item.Text);
        Assert.Equal(ContentAlignment.MiddleCenter, item.TextAlign);
        Assert.Equal(ToolStripTextDirection.Horizontal, item.TextDirection);
        Assert.Equal(TextImageRelation.ImageBeforeText, item.TextImageRelation);
        Assert.Equal(text, item.ToolTipText);
        Assert.False(item.Visible);
        Assert.Equal(23, item.Width);
    }

    public static IEnumerable<TheoryDataRow<Image>> Ctor_Image_TestData()
    {
        yield return new(null);
        yield return new(new Bitmap(10, 10));
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_Image_TestData))]
    public void ToolStripButton_Ctor_Image(Image image)
    {
        using SubToolStripButton item = new(image);
        Assert.NotNull(item.AccessibilityObject);
        Assert.Same(item.AccessibilityObject, item.AccessibilityObject);
        Assert.Null(item.AccessibleDefaultActionDescription);
        Assert.Null(item.AccessibleDescription);
        Assert.Null(item.AccessibleName);
        Assert.Equal(AccessibleRole.Default, item.AccessibleRole);
        Assert.Equal(ToolStripItemAlignment.Left, item.Alignment);
        Assert.False(item.AllowDrop);
        Assert.Equal(AnchorStyles.Top | AnchorStyles.Left, item.Anchor);
        Assert.True(item.AutoSize);
        Assert.True(item.AutoToolTip);
        Assert.True(item.Available);
        Assert.Equal(Control.DefaultBackColor, item.BackColor);
        Assert.Null(item.BackgroundImage);
        Assert.Equal(ImageLayout.Tile, item.BackgroundImageLayout);
        Assert.Equal(new Rectangle(0, 0, 23, 23), item.Bounds);
        Assert.True(item.CanSelect);
        Assert.True(item.CanRaiseEvents);
        Assert.False(item.Checked);
        Assert.False(item.CheckOnClick);
        Assert.Equal(CheckState.Unchecked, item.CheckState);
        Assert.Null(item.Container);
        Assert.Equal(new Rectangle(2, 2, 19, 19), item.ContentRectangle);
        Assert.True(item.DefaultAutoToolTip);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DefaultDisplayStyle);
        Assert.Equal(new Padding(0, 1, 0, 2), item.DefaultMargin);
        Assert.Equal(Padding.Empty, item.DefaultPadding);
        Assert.Equal(new Size(23, 23), item.DefaultSize);
        Assert.False(item.DesignMode);
        Assert.True(item.DismissWhenClicked);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DisplayStyle);
        Assert.Equal(DockStyle.None, item.Dock);
        Assert.False(item.DoubleClickEnabled);
        Assert.True(item.Enabled);
        Assert.NotNull(item.Events);
        Assert.Same(item.Events, item.Events);
        Assert.NotNull(item.Font);
        Assert.NotSame(Control.DefaultFont, item.Font);
        Assert.Same(item.Font, item.Font);
        Assert.Equal(Control.DefaultForeColor, item.ForeColor);
        Assert.Equal(23, item.Height);
        Assert.Same(image, item.Image);
        Assert.Equal(ContentAlignment.MiddleCenter, item.ImageAlign);
        Assert.Equal(-1, item.ImageIndex);
        Assert.Empty(item.ImageKey);
        Assert.Equal(ToolStripItemImageScaling.SizeToFit, item.ImageScaling);
        Assert.Equal(Color.Empty, item.ImageTransparentColor);
        Assert.False(item.IsDisposed);
        Assert.False(item.IsOnDropDown);
        Assert.False(item.IsOnOverflow);
        Assert.Equal(new Padding(0, 1, 0, 2), item.Margin);
        Assert.Equal(MergeAction.Append, item.MergeAction);
        Assert.Equal(-1, item.MergeIndex);
        Assert.Empty(item.Name);
        Assert.Equal(ToolStripItemOverflow.AsNeeded, item.Overflow);
        Assert.Null(item.OwnerItem);
        Assert.Equal(Padding.Empty, item.Padding);
        Assert.Null(item.Parent);
        Assert.Equal(ToolStripItemPlacement.None, item.Placement);
        Assert.False(item.Pressed);
        Assert.Equal(RightToLeft.Inherit, item.RightToLeft);
        Assert.False(item.RightToLeftAutoMirrorImage);
        Assert.False(item.Selected);
        Assert.Equal(SystemInformation.MenuAccessKeysUnderlined, item.ShowKeyboardCues);
        Assert.Null(item.Site);
        Assert.Equal(new Size(23, 23), item.Size);
        Assert.Null(item.Tag);
        Assert.Null(item.Text);
        Assert.Equal(ContentAlignment.MiddleCenter, item.TextAlign);
        Assert.Equal(ToolStripTextDirection.Horizontal, item.TextDirection);
        Assert.Equal(TextImageRelation.ImageBeforeText, item.TextImageRelation);
        Assert.Null(item.ToolTipText);
        Assert.False(item.Visible);
        Assert.Equal(23, item.Width);
    }

    public static IEnumerable<TheoryDataRow<string, Image>> Ctor_String_Image_TestData()
    {
        foreach (string text in new string[] { null, string.Empty, "text" })
        {
            yield return new(text, null);
            yield return new(text, new Bitmap(10, 10));
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_String_Image_TestData))]
    public void ToolStripButton_Ctor_String_Image(string text, Image image)
    {
        using SubToolStripButton item = new(text, image);
        Assert.NotNull(item.AccessibilityObject);
        Assert.Same(item.AccessibilityObject, item.AccessibilityObject);
        Assert.Null(item.AccessibleDefaultActionDescription);
        Assert.Null(item.AccessibleDescription);
        Assert.Null(item.AccessibleName);
        Assert.Equal(AccessibleRole.Default, item.AccessibleRole);
        Assert.Equal(ToolStripItemAlignment.Left, item.Alignment);
        Assert.False(item.AllowDrop);
        Assert.Equal(AnchorStyles.Top | AnchorStyles.Left, item.Anchor);
        Assert.True(item.AutoSize);
        Assert.True(item.AutoToolTip);
        Assert.True(item.Available);
        Assert.Equal(Control.DefaultBackColor, item.BackColor);
        Assert.Null(item.BackgroundImage);
        Assert.Equal(ImageLayout.Tile, item.BackgroundImageLayout);
        Assert.Equal(new Rectangle(0, 0, 23, 23), item.Bounds);
        Assert.True(item.CanSelect);
        Assert.True(item.CanRaiseEvents);
        Assert.False(item.Checked);
        Assert.False(item.CheckOnClick);
        Assert.Equal(CheckState.Unchecked, item.CheckState);
        Assert.Null(item.Container);
        Assert.Equal(new Rectangle(2, 2, 19, 19), item.ContentRectangle);
        Assert.True(item.DefaultAutoToolTip);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DefaultDisplayStyle);
        Assert.Equal(new Padding(0, 1, 0, 2), item.DefaultMargin);
        Assert.Equal(Padding.Empty, item.DefaultPadding);
        Assert.Equal(new Size(23, 23), item.DefaultSize);
        Assert.False(item.DesignMode);
        Assert.True(item.DismissWhenClicked);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DisplayStyle);
        Assert.Equal(DockStyle.None, item.Dock);
        Assert.False(item.DoubleClickEnabled);
        Assert.True(item.Enabled);
        Assert.NotNull(item.Events);
        Assert.Same(item.Events, item.Events);
        Assert.NotNull(item.Font);
        Assert.NotSame(Control.DefaultFont, item.Font);
        Assert.Same(item.Font, item.Font);
        Assert.Equal(Control.DefaultForeColor, item.ForeColor);
        Assert.Equal(23, item.Height);
        Assert.Same(image, item.Image);
        Assert.Equal(ContentAlignment.MiddleCenter, item.ImageAlign);
        Assert.Equal(-1, item.ImageIndex);
        Assert.Empty(item.ImageKey);
        Assert.Equal(ToolStripItemImageScaling.SizeToFit, item.ImageScaling);
        Assert.Equal(Color.Empty, item.ImageTransparentColor);
        Assert.False(item.IsDisposed);
        Assert.False(item.IsOnDropDown);
        Assert.False(item.IsOnOverflow);
        Assert.Equal(new Padding(0, 1, 0, 2), item.Margin);
        Assert.Equal(MergeAction.Append, item.MergeAction);
        Assert.Equal(-1, item.MergeIndex);
        Assert.Empty(item.Name);
        Assert.Equal(ToolStripItemOverflow.AsNeeded, item.Overflow);
        Assert.Null(item.OwnerItem);
        Assert.Equal(Padding.Empty, item.Padding);
        Assert.Null(item.Parent);
        Assert.Equal(ToolStripItemPlacement.None, item.Placement);
        Assert.False(item.Pressed);
        Assert.Equal(RightToLeft.Inherit, item.RightToLeft);
        Assert.False(item.RightToLeftAutoMirrorImage);
        Assert.False(item.Selected);
        Assert.Equal(SystemInformation.MenuAccessKeysUnderlined, item.ShowKeyboardCues);
        Assert.Null(item.Site);
        Assert.Equal(new Size(23, 23), item.Size);
        Assert.Null(item.Tag);
        Assert.Equal(text, item.Text);
        Assert.Equal(ContentAlignment.MiddleCenter, item.TextAlign);
        Assert.Equal(ToolStripTextDirection.Horizontal, item.TextDirection);
        Assert.Equal(TextImageRelation.ImageBeforeText, item.TextImageRelation);
        Assert.Equal(text, item.ToolTipText);
        Assert.False(item.Visible);
        Assert.Equal(23, item.Width);
    }

    public static IEnumerable<TheoryDataRow<string, Image, EventHandler>> Ctor_String_Image_EventHandler_TestData()
    {
        EventHandler onClick = (sender, e) => { };

        yield return new(null, null, null);
        yield return new(string.Empty, new Bitmap(10, 10), onClick);
        yield return new("text", new Bitmap(10, 10), onClick);
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_String_Image_EventHandler_TestData))]
    public void ToolStripButton_Ctor_String_Image_EventHandler(string text, Image image, EventHandler onClick)
    {
        using SubToolStripButton item = new(text, image, onClick);
        Assert.NotNull(item.AccessibilityObject);
        Assert.Null(item.AccessibleDefaultActionDescription);
        Assert.Null(item.AccessibleDescription);
        Assert.Null(item.AccessibleName);
        Assert.Equal(AccessibleRole.Default, item.AccessibleRole);
        Assert.Equal(ToolStripItemAlignment.Left, item.Alignment);
        Assert.False(item.AllowDrop);
        Assert.Equal(AnchorStyles.Top | AnchorStyles.Left, item.Anchor);
        Assert.True(item.AutoSize);
        Assert.True(item.AutoToolTip);
        Assert.True(item.Available);
        Assert.Null(item.BackgroundImage);
        Assert.Equal(ImageLayout.Tile, item.BackgroundImageLayout);
        Assert.Equal(new Rectangle(0, 0, 23, 23), item.Bounds);
        Assert.True(item.CanSelect);
        Assert.True(item.CanRaiseEvents);
        Assert.False(item.Checked);
        Assert.False(item.CheckOnClick);
        Assert.Equal(CheckState.Unchecked, item.CheckState);
        Assert.Null(item.Container);
        Assert.Equal(new Rectangle(2, 2, 19, 19), item.ContentRectangle);
        Assert.True(item.DefaultAutoToolTip);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DefaultDisplayStyle);
        Assert.Equal(new Padding(0, 1, 0, 2), item.DefaultMargin);
        Assert.Equal(Padding.Empty, item.DefaultPadding);
        Assert.Equal(new Size(23, 23), item.DefaultSize);
        Assert.False(item.DesignMode);
        Assert.True(item.DismissWhenClicked);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DisplayStyle);
        Assert.Equal(DockStyle.None, item.Dock);
        Assert.False(item.DoubleClickEnabled);
        Assert.True(item.Enabled);
        Assert.NotNull(item.Events);
        Assert.Same(item.Events, item.Events);
        Assert.NotNull(item.Font);
        Assert.NotSame(Control.DefaultFont, item.Font);
        Assert.Same(item.Font, item.Font);
        Assert.Equal(Control.DefaultForeColor, item.ForeColor);
        Assert.Equal(23, item.Height);
        Assert.Equal(image, item.Image);
        Assert.Equal(ContentAlignment.MiddleCenter, item.ImageAlign);
        Assert.Equal(-1, item.ImageIndex);
        Assert.Empty(item.ImageKey);
        Assert.Equal(ToolStripItemImageScaling.SizeToFit, item.ImageScaling);
        Assert.Equal(Color.Empty, item.ImageTransparentColor);
        Assert.False(item.IsDisposed);
        Assert.False(item.IsOnDropDown);
        Assert.False(item.IsOnOverflow);
        Assert.Equal(new Padding(0, 1, 0, 2), item.Margin);
        Assert.Equal(MergeAction.Append, item.MergeAction);
        Assert.Equal(-1, item.MergeIndex);
        Assert.Empty(item.Name);
        Assert.Equal(ToolStripItemOverflow.AsNeeded, item.Overflow);
        Assert.Null(item.OwnerItem);
        Assert.Equal(Padding.Empty, item.Padding);
        Assert.Null(item.Parent);
        Assert.Equal(ToolStripItemPlacement.None, item.Placement);
        Assert.False(item.Pressed);
        Assert.Equal(RightToLeft.Inherit, item.RightToLeft);
        Assert.False(item.RightToLeftAutoMirrorImage);
        Assert.False(item.Selected);
        Assert.Equal(SystemInformation.MenuAccessKeysUnderlined, item.ShowKeyboardCues);
        Assert.Null(item.Site);
        Assert.Equal(new Size(23, 23), item.Size);
        Assert.Null(item.Tag);
        Assert.Equal(text, item.Text);
        Assert.Equal(ContentAlignment.MiddleCenter, item.TextAlign);
        Assert.Equal(ToolStripTextDirection.Horizontal, item.TextDirection);
        Assert.Equal(TextImageRelation.ImageBeforeText, item.TextImageRelation);
        Assert.Equal(text, item.ToolTipText);
        Assert.False(item.Visible);
        Assert.Equal(23, item.Width);
    }

    [WinFormsFact]
    public void ToolStripButton_Ctor_String_Image_EventHandler_InvokeClick_CallsOnClick()
    {
        int callCount = 0;
        EventHandler onClick = (sender, e) => callCount++;
        using ToolStripButton item = new("text", null, onClick);
        item.PerformClick();
        Assert.Equal(1, callCount);
    }

    public static IEnumerable<TheoryDataRow<string, Image, EventHandler, string, string>> Ctor_String_Image_EventHandler_String_TestData()
    {
        EventHandler onClick = (sender, e) => { };

        yield return new(null, null, null, null, string.Empty);
        yield return new(string.Empty, new Bitmap(10, 10), onClick, string.Empty, string.Empty);
        yield return new("text", new Bitmap(10, 10), onClick, "name", "name");
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_String_Image_EventHandler_String_TestData))]
    public void ToolStripButton_Ctor_String_Image_EventHandler_String(string text, Image image, EventHandler onClick, string name, string expectedName)
    {
        using SubToolStripButton item = new(text, image, onClick, name);
        Assert.NotNull(item.AccessibilityObject);
        Assert.Null(item.AccessibleDefaultActionDescription);
        Assert.Null(item.AccessibleDescription);
        Assert.Null(item.AccessibleName);
        Assert.Equal(AccessibleRole.Default, item.AccessibleRole);
        Assert.Equal(ToolStripItemAlignment.Left, item.Alignment);
        Assert.False(item.AllowDrop);
        Assert.Equal(AnchorStyles.Top | AnchorStyles.Left, item.Anchor);
        Assert.True(item.AutoSize);
        Assert.True(item.AutoToolTip);
        Assert.True(item.Available);
        Assert.Null(item.BackgroundImage);
        Assert.Equal(ImageLayout.Tile, item.BackgroundImageLayout);
        Assert.Equal(new Rectangle(0, 0, 23, 23), item.Bounds);
        Assert.True(item.CanSelect);
        Assert.True(item.CanRaiseEvents);
        Assert.False(item.Checked);
        Assert.False(item.CheckOnClick);
        Assert.Equal(CheckState.Unchecked, item.CheckState);
        Assert.Null(item.Container);
        Assert.Equal(new Rectangle(2, 2, 19, 19), item.ContentRectangle);
        Assert.True(item.DefaultAutoToolTip);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DefaultDisplayStyle);
        Assert.Equal(new Padding(0, 1, 0, 2), item.DefaultMargin);
        Assert.Equal(Padding.Empty, item.DefaultPadding);
        Assert.Equal(new Size(23, 23), item.DefaultSize);
        Assert.False(item.DesignMode);
        Assert.True(item.DismissWhenClicked);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, item.DisplayStyle);
        Assert.Equal(DockStyle.None, item.Dock);
        Assert.False(item.DoubleClickEnabled);
        Assert.True(item.Enabled);
        Assert.NotNull(item.Events);
        Assert.Same(item.Events, item.Events);
        Assert.NotNull(item.Font);
        Assert.NotSame(Control.DefaultFont, item.Font);
        Assert.Same(item.Font, item.Font);
        Assert.Equal(Control.DefaultForeColor, item.ForeColor);
        Assert.Equal(23, item.Height);
        Assert.Equal(image, item.Image);
        Assert.Equal(ContentAlignment.MiddleCenter, item.ImageAlign);
        Assert.Equal(-1, item.ImageIndex);
        Assert.Empty(item.ImageKey);
        Assert.Equal(ToolStripItemImageScaling.SizeToFit, item.ImageScaling);
        Assert.Equal(Color.Empty, item.ImageTransparentColor);
        Assert.False(item.IsDisposed);
        Assert.False(item.IsOnDropDown);
        Assert.False(item.IsOnOverflow);
        Assert.Equal(new Padding(0, 1, 0, 2), item.Margin);
        Assert.Equal(MergeAction.Append, item.MergeAction);
        Assert.Equal(-1, item.MergeIndex);
        Assert.Equal(expectedName, item.Name);
        Assert.Equal(ToolStripItemOverflow.AsNeeded, item.Overflow);
        Assert.Null(item.OwnerItem);
        Assert.Equal(Padding.Empty, item.Padding);
        Assert.Null(item.Parent);
        Assert.Equal(ToolStripItemPlacement.None, item.Placement);
        Assert.False(item.Pressed);
        Assert.Equal(RightToLeft.Inherit, item.RightToLeft);
        Assert.False(item.RightToLeftAutoMirrorImage);
        Assert.False(item.Selected);
        Assert.Equal(SystemInformation.MenuAccessKeysUnderlined, item.ShowKeyboardCues);
        Assert.Null(item.Site);
        Assert.Equal(new Size(23, 23), item.Size);
        Assert.Null(item.Tag);
        Assert.Equal(text, item.Text);
        Assert.Equal(ContentAlignment.MiddleCenter, item.TextAlign);
        Assert.Equal(ToolStripTextDirection.Horizontal, item.TextDirection);
        Assert.Equal(TextImageRelation.ImageBeforeText, item.TextImageRelation);
        Assert.Equal(text, item.ToolTipText);
        Assert.False(item.Visible);
        Assert.Equal(23, item.Width);
    }

    [WinFormsFact]
    public void ToolStripButton_Ctor_String_Image_EventHandler_String_InvokeClick_CallsOnClick()
    {
        int callCount = 0;
        EventHandler onClick = (sender, e) => callCount++;
        using ToolStripButton item = new("text", null, onClick, "name");
        item.PerformClick();
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [BoolData]
    public void ToolStripButton_AutoToolTip_Set_GetReturnsExpected(bool value)
    {
        using ToolStripButton item = new()
        {
            AutoToolTip = value
        };
        Assert.Equal(value, item.AutoToolTip);

        // Set same.
        item.AutoToolTip = value;
        Assert.Equal(value, item.AutoToolTip);

        // Set different.
        item.AutoToolTip = !value;
        Assert.Equal(!value, item.AutoToolTip);
    }

    [WinFormsFact]
    public void ToolStripButton_BasicCommandBinding()
    {
        const string CommandParameter = nameof(CommandParameter);

        using SubToolStripButton button = new();

        // TestCommandExecutionAbility is controlling the execution context.
        CommandViewModel viewModel = new() { TestCommandExecutionAbility = true };

        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(button, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        button.CommandChanged += handler;
        button.Command = viewModel.TestCommand;
        Assert.Equal(1, callCount);

        button.CommandParameterChanged += handler;
        button.CommandParameter = CommandParameter;
        Assert.Equal(2, callCount);

        Assert.Same(viewModel.TestCommand, button.Command);
        Assert.True(button.Enabled);

        // OnClick is invoking the command in the ViewModel.
        // The CommandParameter should make its way into the viewmodel's CommandExecuteResult property.
        button.OnClick(EventArgs.Empty);
        Assert.Same(CommandParameter, viewModel.CommandExecuteResult);

        // We're changing the execution context.
        // The ViewModel calls RaiseCanExecuteChanged, which the Button should handle.
        viewModel.TestCommandExecutionAbility = false;
        Assert.False(button.Enabled);

        // Remove handler.
        button.CommandChanged -= handler;
        button.Command = null;
        Assert.Equal(2, callCount);

        button.CommandParameterChanged -= handler;
        button.CommandParameter = null;
        Assert.Equal(2, callCount);
    }

    public static TheoryData<bool, CheckState, CheckState> PerformClick_CheckOnClick_TheoryData() => new()
    {
        { true, CheckState.Unchecked, CheckState.Checked },
        { true, CheckState.Checked, CheckState.Unchecked },
        { true, CheckState.Indeterminate, CheckState.Unchecked },
        { false, CheckState.Unchecked, CheckState.Unchecked },
        { false, CheckState.Indeterminate, CheckState.Indeterminate }
    };

    [WinFormsTheory]
    [MemberData(nameof(PerformClick_CheckOnClick_TheoryData))]
    public void ToolStripButton_PerformClick_CheckOnClick_UpdatesCheckStateBeforeExecutingCommand(bool checkOnClick, CheckState initialState, CheckState expectedState)
    {
        // A user activating a bound button toggles CheckOnClick state first, so the
        // command already observes the new check state and receives the CommandParameter.
        using ToolStripButton button = new()
        {
            CheckOnClick = checkOnClick,
            CheckState = initialState,
            CommandParameter = "parameter"
        };

        int clickCount = 0;
        List<(object Parameter, CheckState State)> executions = [];
        button.Click += (sender, e) => clickCount++;
        button.Command = new RelayCommand(parameter => executions.Add((parameter, button.CheckState)));

        button.PerformClick();

        button.CheckState.Should().Be(expectedState);
        clickCount.Should().Be(1);
        executions.Should().Equal(("parameter", expectedState));
    }

    [WinFormsFact]
    public void ToolStripButton_PerformClick_CommandCannotExecute_DoesNotClickToggleOrExecute()
    {
        // While the bound command cannot execute the button is disabled, so activation must not raise
        // Click, flip CheckOnClick state or execute the command until CanExecuteChanged enables it again.
        bool canExecute = false;
        int executeCount = 0;
        RelayCommand command = new(parameter => executeCount++, parameter => canExecute);
        using ToolStripButton button = new() { CheckOnClick = true };

        int clickCount = 0;
        int canExecuteChangedCount = 0;
        button.Click += (sender, e) => clickCount++;
        button.CommandCanExecuteChanged += (sender, e) => canExecuteChangedCount++;
        button.Command = command;

        button.Enabled.Should().BeFalse();
        button.PerformClick();
        clickCount.Should().Be(0);
        executeCount.Should().Be(0);
        button.Checked.Should().BeFalse();

        canExecute = true;
        command.RaiseCanExecuteChanged();

        canExecuteChangedCount.Should().Be(1);
        button.Enabled.Should().BeTrue();
        button.PerformClick();
        clickCount.Should().Be(1);
        executeCount.Should().Be(1);
        button.Checked.Should().BeTrue();
    }

    public static TheoryData<string> PerformClick_InactiveItem_TheoryData() => new()
    {
        "ItemDisabled",
        "ItemUnavailable",
        "OwnerDisabled"
    };

    [WinFormsTheory]
    [MemberData(nameof(PerformClick_InactiveItem_TheoryData))]
    public void ToolStripButton_PerformClick_InactiveItem_DoesNotClickToggleOrExecute(string inactiveState)
    {
        // A disabled button, an unavailable button and a button on a disabled ToolStrip must ignore
        // activation even when its command could execute.
        using ToolStrip toolStrip = new();
        using ToolStripButton button = new() { CheckOnClick = true };
        toolStrip.Items.Add(button);

        int executeCount = 0;
        int clickCount = 0;
        int itemClickedCount = 0;
        button.Click += (sender, e) => clickCount++;
        toolStrip.ItemClicked += (sender, e) => itemClickedCount++;
        button.Command = new RelayCommand(parameter => executeCount++);

        switch (inactiveState)
        {
            case "ItemDisabled":
                button.Enabled = false;
                break;
            case "ItemUnavailable":
                button.Available = false;
                break;
            case "OwnerDisabled":
                toolStrip.Enabled = false;
                break;
        }

        button.PerformClick();

        clickCount.Should().Be(0);
        itemClickedCount.Should().Be(0);
        executeCount.Should().Be(0);
        button.Checked.Should().BeFalse();
    }

    [WinFormsFact]
    public void ToolStripButton_PerformClick_OnToolStrip_RaisesItemClickedAndExecutesCommand()
    {
        // Activating a bound button hosted on a ToolStrip notifies the strip and executes the command once.
        using ToolStrip toolStrip = new();
        using ToolStripButton button = new() { CheckOnClick = true, CommandParameter = 42 };
        toolStrip.Items.Add(button);

        List<object> parameters = [];
        List<ToolStripItem> clickedItems = [];
        toolStrip.ItemClicked += (sender, e) => clickedItems.Add(e.ClickedItem);
        button.Command = new RelayCommand(parameters.Add);

        button.PerformClick();

        clickedItems.Should().Equal(button);
        parameters.Should().Equal(42);
        button.Checked.Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripButton_CommandParameter_IsUsedForCanExecuteAndExecute()
    {
        // CanExecute and Execute both receive the current CommandParameter, so a parameter change
        // followed by CanExecuteChanged re-evaluates the enabled state and what the click executes.
        List<object> canExecuteParameters = [];
        List<object> executeParameters = [];
        RelayCommand command = new(
            executeParameters.Add,
            parameter =>
            {
                canExecuteParameters.Add(parameter);
                return "allowed".Equals(parameter);
            });

        using ToolStripButton button = new() { CommandParameter = "blocked" };
        int parameterChangedCount = 0;
        button.CommandParameterChanged += (sender, e) => parameterChangedCount++;

        button.Command = command;
        canExecuteParameters.Should().Equal("blocked");
        button.Enabled.Should().BeFalse();

        button.CommandParameter = "allowed";
        parameterChangedCount.Should().Be(1);
        command.RaiseCanExecuteChanged();
        canExecuteParameters.Should().Equal("blocked", "allowed");
        button.Enabled.Should().BeTrue();

        button.PerformClick();
        executeParameters.Should().Equal("allowed");

        // Setting an equal parameter value does not raise CommandParameterChanged.
        button.CommandParameter = "allowed";
        parameterChangedCount.Should().Be(1);

        // A parameter change alone does not re-query CanExecute, but the next click
        // executes with the current parameter rather than the last evaluated one.
        button.CommandParameter = "updated";
        parameterChangedCount.Should().Be(2);
        canExecuteParameters.Should().Equal("blocked", "allowed");
        button.Enabled.Should().BeTrue();
        button.PerformClick();
        executeParameters.Should().Equal("allowed", "updated");

        command.RaiseCanExecuteChanged();
        canExecuteParameters.Should().Equal("blocked", "allowed", "updated");
        button.Enabled.Should().BeFalse();
        button.PerformClick();
        executeParameters.Should().Equal("allowed", "updated");
    }

    [WinFormsTheory]
    [BoolData]
    public void ToolStripButton_Command_Replace_UpdatesSubscriptionsAndRestoresEnabled(bool initialEnabled)
    {
        // Replacing the command unsubscribes from the old command and follows the new one;
        // clearing it restores the Enabled value the button had before any command was bound.
        bool secondCanExecute = false;
        int firstExecuteCount = 0;
        int secondExecuteCount = 0;
        RelayCommand first = new(parameter => firstExecuteCount++);
        RelayCommand second = new(parameter => secondExecuteCount++, parameter => secondCanExecute);
        using ToolStripButton button = new() { Enabled = initialEnabled };

        int commandChangedCount = 0;
        int canExecuteChangedCount = 0;
        int clickCount = 0;
        button.CommandChanged += (sender, e) => commandChangedCount++;
        button.CommandCanExecuteChanged += (sender, e) => canExecuteChangedCount++;
        button.Click += (sender, e) => clickCount++;

        button.Command = first;
        commandChangedCount.Should().Be(1);
        button.Enabled.Should().BeTrue();

        // Assigning the same command again is a no-op.
        button.Command = first;
        commandChangedCount.Should().Be(1);

        button.Command = second;
        commandChangedCount.Should().Be(2);
        button.Command.Should().BeSameAs(second);
        button.Enabled.Should().BeFalse();

        // The replaced command no longer affects the button.
        first.RaiseCanExecuteChanged();
        canExecuteChangedCount.Should().Be(0);
        button.Enabled.Should().BeFalse();

        secondCanExecute = true;
        second.RaiseCanExecuteChanged();
        canExecuteChangedCount.Should().Be(1);
        button.Enabled.Should().BeTrue();

        button.PerformClick();
        clickCount.Should().Be(1);
        firstExecuteCount.Should().Be(0);
        secondExecuteCount.Should().Be(1);

        button.Command = null;
        commandChangedCount.Should().Be(3);
        button.Enabled.Should().Be(initialEnabled);

        // The cleared command is no longer subscribed or executed.
        second.RaiseCanExecuteChanged();
        canExecuteChangedCount.Should().Be(1);
        button.Enabled.Should().Be(initialEnabled);

        button.PerformClick();
        clickCount.Should().Be(initialEnabled ? 2 : 1);
        firstExecuteCount.Should().Be(0);
        secondExecuteCount.Should().Be(1);
    }

    [WinFormsTheory]
    [BoolData]
    public void ToolStripButton_CheckOnClick_Set_GetReturnsExpected(bool value)
    {
        using ToolStripButton item = new()
        {
            CheckOnClick = value
        };
        Assert.Equal(value, item.CheckOnClick);

        // Set same.
        item.CheckOnClick = value;
        Assert.Equal(value, item.CheckOnClick);

        // Set different.
        item.CheckOnClick = !value;
        Assert.Equal(!value, item.CheckOnClick);
    }

    [WinFormsTheory]
    [InlineData(true, CheckState.Checked, CheckState.Unchecked)]
    [InlineData(false, CheckState.Unchecked, CheckState.Checked)]
    public void ToolStripButton_Checked_Set_GetReturnsExpected(bool value, CheckState expectedCheckState1, CheckState expectedCheckState2)
    {
        using ToolStripButton item = new()
        {
            Checked = value
        };
        Assert.Equal(value, item.Checked);
        Assert.Equal(expectedCheckState1, item.CheckState);

        // Set same.
        item.Checked = value;
        Assert.Equal(value, item.Checked);
        Assert.Equal(expectedCheckState1, item.CheckState);

        // Set different.
        item.Checked = !value;
        Assert.Equal(!value, item.Checked);
        Assert.Equal(expectedCheckState2, item.CheckState);
    }

    [WinFormsTheory]
    [InlineData(true, CheckState.Checked, CheckState.Unchecked)]
    [InlineData(false, CheckState.Unchecked, CheckState.Checked)]
    public void ToolStripButton_Checked_SetWithOwner_GetReturnsExpected(bool value, CheckState expectedCheckState1, CheckState expectedCheckState2)
    {
        using ToolStrip owner = new();
        using ToolStripButton item = new()
        {
            Owner = owner,
            Checked = value
        };
        Assert.Equal(value, item.Checked);
        Assert.Equal(expectedCheckState1, item.CheckState);
        Assert.False(owner.IsHandleCreated);

        // Set same.
        item.Checked = value;
        Assert.Equal(value, item.Checked);
        Assert.Equal(expectedCheckState1, item.CheckState);
        Assert.False(owner.IsHandleCreated);

        // Set different.
        item.Checked = !value;
        Assert.Equal(!value, item.Checked);
        Assert.Equal(expectedCheckState2, item.CheckState);
        Assert.False(owner.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true, CheckState.Checked, CheckState.Unchecked)]
    [InlineData(false, CheckState.Unchecked, CheckState.Checked)]
    public void ToolStripButton_Checked_SetWithOwnerWithHandle_GetReturnsExpected(bool value, CheckState expectedCheckState1, CheckState expectedCheckState2)
    {
        using ToolStrip owner = new();
        using ToolStripButton item = new()
        {
            Owner = owner
        };
        Assert.NotEqual(IntPtr.Zero, owner.Handle);
        int invalidatedCallCount = 0;
        owner.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        owner.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        owner.HandleCreated += (sender, e) => createdCallCount++;

        item.Checked = value;
        Assert.Equal(value, item.Checked);
        Assert.Equal(expectedCheckState1, item.CheckState);
        Assert.True(owner.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        item.Checked = value;
        Assert.Equal(value, item.Checked);
        Assert.Equal(expectedCheckState1, item.CheckState);
        Assert.True(owner.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set different.
        item.Checked = !value;
        Assert.Equal(!value, item.Checked);
        Assert.Equal(expectedCheckState2, item.CheckState);
        Assert.True(owner.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsTheory]
    [InlineData(true, CheckState.Checked, CheckState.Unchecked)]
    [InlineData(false, CheckState.Unchecked, CheckState.Checked)]
    public void ToolStripButton_Checked_SetWithParent_GetReturnsExpected(bool value, CheckState expectedCheckState1, CheckState expectedCheckState2)
    {
        using ToolStrip parent = new();
        using SubToolStripButton item = new()
        {
            Parent = parent,
            Checked = value
        };
        Assert.Equal(value, item.Checked);
        Assert.Equal(expectedCheckState1, item.CheckState);
        Assert.False(parent.IsHandleCreated);

        // Set same.
        item.Checked = value;
        Assert.Equal(value, item.Checked);
        Assert.Equal(expectedCheckState1, item.CheckState);
        Assert.False(parent.IsHandleCreated);

        // Set different.
        item.Checked = !value;
        Assert.Equal(!value, item.Checked);
        Assert.Equal(expectedCheckState2, item.CheckState);
        Assert.False(parent.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true, 2, CheckState.Checked, CheckState.Unchecked)]
    [InlineData(false, 0, CheckState.Unchecked, CheckState.Checked)]
    public void ToolStripButton_Checked_SetWithParentWithHandle_GetReturnsExpected(bool value, int expectedInvalidatedCallCount, CheckState expectedCheckState1, CheckState expectedCheckState2)
    {
        using ToolStrip parent = new();
        using SubToolStripButton item = new()
        {
            Parent = parent
        };
        Assert.NotEqual(IntPtr.Zero, parent.Handle);
        int invalidatedCallCount = 0;
        parent.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        parent.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        parent.HandleCreated += (sender, e) => createdCallCount++;

        item.Checked = value;
        Assert.Equal(value, item.Checked);
        Assert.Equal(expectedCheckState1, item.CheckState);
        Assert.True(parent.IsHandleCreated);
        Assert.Equal(expectedInvalidatedCallCount, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        item.Checked = value;
        Assert.Equal(value, item.Checked);
        Assert.Equal(expectedCheckState1, item.CheckState);
        Assert.True(parent.IsHandleCreated);
        Assert.Equal(expectedInvalidatedCallCount, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set different.
        item.Checked = !value;
        Assert.Equal(!value, item.Checked);
        Assert.Equal(expectedCheckState2, item.CheckState);
        Assert.True(parent.IsHandleCreated);
        Assert.Equal(expectedInvalidatedCallCount + 2, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact]
    public void ToolStripButton_Checked_SetWithHandler_CallsCheckedChanged()
    {
        using ToolStripButton item = new()
        {
            Checked = true
        };
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        item.CheckedChanged += handler;
        int checkStateCallCount = 0;
        EventHandler checkStateHandler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(EventArgs.Empty, e);
            checkStateCallCount++;
        };
        item.CheckStateChanged += checkStateHandler;

        // Set different.
        item.Checked = false;
        Assert.False(item.Checked);
        Assert.Equal(1, callCount);
        Assert.Equal(1, checkStateCallCount);

        // Set same.
        item.Checked = false;
        Assert.False(item.Checked);
        Assert.Equal(1, callCount);
        Assert.Equal(1, checkStateCallCount);

        // Set different.
        item.Checked = true;
        Assert.True(item.Checked);
        Assert.Equal(2, callCount);
        Assert.Equal(2, checkStateCallCount);

        // Remove handler.
        item.CheckedChanged -= handler;
        item.Checked = false;
        Assert.False(item.Checked);
        Assert.Equal(2, callCount);
        Assert.Equal(3, checkStateCallCount);

        // Remove other handler.
        item.CheckStateChanged -= checkStateHandler;
        item.Checked = true;
        Assert.True(item.Checked);
        Assert.Equal(2, callCount);
        Assert.Equal(3, checkStateCallCount);
    }

    [WinFormsTheory]
    [EnumData<CheckState>]
    public void ToolStripButton_CheckState_Set_GetReturnsExpected(CheckState value)
    {
        using ToolStripButton item = new()
        {
            CheckState = value
        };
        Assert.Equal(value, item.CheckState);
        Assert.Equal(value != CheckState.Unchecked, item.Checked);

        // Set same.
        item.CheckState = value;
        Assert.Equal(value, item.CheckState);
        Assert.Equal(value != CheckState.Unchecked, item.Checked);
    }

    [WinFormsTheory]
    [EnumData<CheckState>]
    public void ToolStripButton_CheckState_SetWithOwner_GetReturnsExpected(CheckState value)
    {
        using ToolStrip owner = new();
        using ToolStripButton item = new()
        {
            Owner = owner,
            CheckState = value
        };
        Assert.Equal(value, item.CheckState);
        Assert.Equal(value != CheckState.Unchecked, item.Checked);
        Assert.False(owner.IsHandleCreated);

        // Set same.
        item.CheckState = value;
        Assert.Equal(value, item.CheckState);
        Assert.Equal(value != CheckState.Unchecked, item.Checked);
        Assert.False(owner.IsHandleCreated);
    }

    [WinFormsTheory]
    [EnumData<CheckState>]
    public void ToolStripButton_CheckState_SetWithOwnerWithHandle_GetReturnsExpected(CheckState value)
    {
        using ToolStrip owner = new();
        using ToolStripButton item = new()
        {
            Owner = owner
        };
        Assert.NotEqual(IntPtr.Zero, owner.Handle);
        int invalidatedCallCount = 0;
        owner.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        owner.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        owner.HandleCreated += (sender, e) => createdCallCount++;

        item.CheckState = value;
        Assert.Equal(value, item.CheckState);
        Assert.Equal(value != CheckState.Unchecked, item.Checked);
        Assert.True(owner.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        item.CheckState = value;
        Assert.Equal(value, item.CheckState);
        Assert.Equal(value != CheckState.Unchecked, item.Checked);
        Assert.True(owner.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact]
    public void ToolStripButton_CheckState_SetWithHandler_CallsCheckedChanged()
    {
        using ToolStripButton item = new()
        {
            CheckState = CheckState.Checked
        };
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        item.CheckedChanged += handler;
        int checkStateCallCount = 0;
        EventHandler checkStateHandler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(EventArgs.Empty, e);
            checkStateCallCount++;
        };
        item.CheckStateChanged += checkStateHandler;

        // Set different.
        item.CheckState = CheckState.Unchecked;
        Assert.Equal(CheckState.Unchecked, item.CheckState);
        Assert.Equal(1, callCount);
        Assert.Equal(1, checkStateCallCount);

        // Set same.
        item.CheckState = CheckState.Unchecked;
        Assert.Equal(CheckState.Unchecked, item.CheckState);
        Assert.Equal(1, callCount);
        Assert.Equal(1, checkStateCallCount);

        // Set different.
        item.CheckState = CheckState.Indeterminate;
        Assert.Equal(CheckState.Indeterminate, item.CheckState);
        Assert.Equal(2, callCount);
        Assert.Equal(2, checkStateCallCount);

        // Remove handler.
        item.CheckedChanged -= handler;
        item.CheckState = CheckState.Unchecked;
        Assert.Equal(CheckState.Unchecked, item.CheckState);
        Assert.Equal(2, callCount);
        Assert.Equal(3, checkStateCallCount);

        // Remove other handler.
        item.CheckStateChanged -= checkStateHandler;
        item.CheckState = CheckState.Indeterminate;
        Assert.Equal(CheckState.Indeterminate, item.CheckState);
        Assert.Equal(2, callCount);
        Assert.Equal(3, checkStateCallCount);
    }

    [WinFormsTheory]
    [InvalidEnumData<CheckState>]
    public void ToolStripButton_CheckState_SetInvalidValue_ThrowsInvalidEnumArgumentException(CheckState value)
    {
        using ToolStripButton item = new();
        Assert.Throws<InvalidEnumArgumentException>("value", () => item.CheckState = value);
    }

    [WinFormsFact]
    public void ToolStripButton_CreateAccessibilityInstance_Invoke_ReturnsExpected()
    {
        using SubToolStripButton item = new();
        ToolStripItem.ToolStripItemAccessibleObject accessibleObject = Assert.IsAssignableFrom<ToolStripItem.ToolStripItemAccessibleObject>(item.CreateAccessibilityInstance());
        Assert.Equal(AccessibleRole.PushButton, accessibleObject.Role);
        Assert.Equal(AccessibleStates.Focusable, accessibleObject.State);
        Assert.NotSame(accessibleObject, item.CreateAccessibilityInstance());
        Assert.NotSame(accessibleObject, item.AccessibilityObject);
    }

    [WinFormsFact]
    public void ToolStripButton_CreateAccessibilityInstance_InvokeWithCustomRole_ReturnsExpected()
    {
        using SubToolStripButton item = new()
        {
            AccessibleRole = AccessibleRole.HelpBalloon
        };
        ToolStripItem.ToolStripItemAccessibleObject accessibleObject = Assert.IsAssignableFrom<ToolStripItem.ToolStripItemAccessibleObject>(item.CreateAccessibilityInstance());
        Assert.Equal(AccessibleRole.HelpBalloon, accessibleObject.Role);
        Assert.Equal(AccessibleStates.Focusable, accessibleObject.State);
        Assert.NotSame(accessibleObject, item.CreateAccessibilityInstance());
        Assert.NotSame(accessibleObject, item.AccessibilityObject);
    }

    [WinFormsFact]
    public void ToolStripButton_CreateAccessibilityInstance_InvokeCheckOnClick_ReturnsExpected()
    {
        using SubToolStripButton item = new()
        {
            CheckOnClick = true
        };
        ToolStripItem.ToolStripItemAccessibleObject accessibleObject = Assert.IsAssignableFrom<ToolStripItem.ToolStripItemAccessibleObject>(item.CreateAccessibilityInstance());
        Assert.Equal(AccessibleRole.CheckButton, accessibleObject.Role);
        Assert.Equal(AccessibleStates.Focusable, accessibleObject.State);
        Assert.NotSame(accessibleObject, item.CreateAccessibilityInstance());
        Assert.NotSame(accessibleObject, item.AccessibilityObject);
    }

    [WinFormsTheory]
    [InlineData(true, CheckState.Checked, AccessibleStates.Focusable | AccessibleStates.Checked)]
    [InlineData(true, CheckState.Indeterminate, AccessibleStates.Focusable | AccessibleStates.Checked)]
    [InlineData(false, CheckState.Checked, AccessibleStates.Unavailable)]
    [InlineData(false, CheckState.Indeterminate, AccessibleStates.Unavailable)]
    public void ToolStripButton_CreateAccessibilityInstance_InvokeChecked_ReturnsExpected(bool enabled, CheckState checkState, AccessibleStates expectedState)
    {
        using SubToolStripButton item = new()
        {
            Enabled = enabled,
            CheckState = checkState
        };
        ToolStripItem.ToolStripItemAccessibleObject accessibleObject = Assert.IsAssignableFrom<ToolStripItem.ToolStripItemAccessibleObject>(item.CreateAccessibilityInstance());
        Assert.Equal(AccessibleRole.CheckButton, accessibleObject.Role);
        Assert.Equal(expectedState, accessibleObject.State);
        Assert.NotSame(accessibleObject, item.CreateAccessibilityInstance());
        Assert.NotSame(accessibleObject, item.AccessibilityObject);
    }

    [WinFormsTheory]
    [InlineData(true, AccessibleStates.Focused | AccessibleStates.HotTracked | AccessibleStates.Focusable)]
    [InlineData(false, AccessibleStates.Unavailable | AccessibleStates.Focused)]
    public void ToolStripButton_CreateAccessibilityInstance_InvokeSelected_ReturnsExpected(bool enabled, AccessibleStates expectedState)
    {
        using SubToolStripButton item = new()
        {
            Enabled = enabled
        };
        item.Select();
        Assert.Equal(item.CanSelect, item.Selected);

        ToolStripItem.ToolStripItemAccessibleObject accessibleObject = Assert.IsAssignableFrom<ToolStripItem.ToolStripItemAccessibleObject>(item.CreateAccessibilityInstance());
        Assert.Equal(AccessibleRole.PushButton, accessibleObject.Role);
        Assert.Equal(expectedState, accessibleObject.State);
        Assert.NotSame(accessibleObject, item.CreateAccessibilityInstance());
        Assert.NotSame(accessibleObject, item.AccessibilityObject);
    }

    public static IEnumerable<TheoryDataRow<Size>> GetPreferredSize_TestData()
    {
        yield return new(Size.Empty);
        yield return new(new Size(-1, -2));
        yield return new(new Size(10, 20));
        yield return new(new Size(30, 40));
        yield return new(new Size(int.MaxValue, int.MaxValue));
    }

    [WinFormsTheory]
    [MemberData(nameof(GetPreferredSize_TestData))]
    public void ToolStripButton_GetPreferredSize_Invoke_ReturnsExpected(Size proposedSize)
    {
        using ToolStripButton item = new();
        Assert.Equal(new Size(23, 4), item.GetPreferredSize(proposedSize));

        // Call again.
        Assert.Equal(new Size(23, 4), item.GetPreferredSize(proposedSize));
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void ToolStripButton_OnCheckedChanged_Invoke_CallsCheckedChanged(EventArgs eventArgs)
    {
        using SubToolStripButton item = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        item.CheckedChanged += handler;
        item.OnCheckedChanged(eventArgs);
        Assert.Equal(1, callCount);

        // Remove handler.
        item.CheckedChanged -= handler;
        item.OnCheckedChanged(eventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void ToolStripButton_OnCheckStateChanged_Invoke_CallsCheckStateChanged(EventArgs eventArgs)
    {
        using SubToolStripButton item = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        item.CheckStateChanged += handler;
        item.OnCheckStateChanged(eventArgs);
        Assert.Equal(1, callCount);

        // Remove handler.
        item.CheckStateChanged -= handler;
        item.OnCheckStateChanged(eventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void ToolStripButton_OnClick_Invoke_CallsClick(EventArgs eventArgs)
    {
        using SubToolStripButton item = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        item.Click += handler;
        item.OnClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(item.Checked);

        // Remove handler.
        item.Click -= handler;
        item.OnClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(item.Checked);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void ToolStripButton_OnClick_InvokeCheckOnClick_CallsClick(EventArgs eventArgs)
    {
        using SubToolStripButton item = new()
        {
            CheckOnClick = true
        };
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        item.Click += handler;
        item.OnClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.True(item.Checked);

        // Remove handler.
        item.Click -= handler;
        item.OnClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(item.Checked);
    }

    [WinFormsTheory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetPaintEventArgsTheoryData))]
    public void ToolStripButton_OnPaint_Invoke_DoesNotCallPaint(PaintEventArgs eventArgs)
    {
        using SubToolStripButton item = new();
        int callCount = 0;
        PaintEventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        item.Paint += handler;
        item.OnPaint(eventArgs);
        Assert.Equal(0, callCount);

        // Remove handler.
        item.Paint -= handler;
        item.OnPaint(eventArgs);
        Assert.Equal(0, callCount);
    }

    public static IEnumerable<TheoryDataRow<ContentAlignment, RightToLeft, ToolStripItemDisplayStyle, int, int, TextFormatFlags>> OnPaint_TestData()
    {
        yield return new(ContentAlignment.MiddleCenter, RightToLeft.No, ToolStripItemDisplayStyle.None, 0, 0, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.MiddleCenter, RightToLeft.No, ToolStripItemDisplayStyle.Image, 1, 0, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.MiddleCenter, RightToLeft.No, ToolStripItemDisplayStyle.ImageAndText, 1, 1, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix);

        yield return new(ContentAlignment.TopLeft, RightToLeft.Yes, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.HidePrefix | TextFormatFlags.RightToLeft);
        yield return new(ContentAlignment.TopLeft, RightToLeft.Inherit, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.TopLeft, RightToLeft.No, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.TopCenter, RightToLeft.Yes, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.HidePrefix | TextFormatFlags.RightToLeft);
        yield return new(ContentAlignment.TopCenter, RightToLeft.Inherit, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.TopCenter, RightToLeft.No, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.TopRight, RightToLeft.Yes, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Right | TextFormatFlags.Top | TextFormatFlags.HidePrefix | TextFormatFlags.RightToLeft);
        yield return new(ContentAlignment.TopRight, RightToLeft.Inherit, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Right | TextFormatFlags.Top | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.TopRight, RightToLeft.No, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Right | TextFormatFlags.Top | TextFormatFlags.HidePrefix);

        yield return new(ContentAlignment.MiddleLeft, RightToLeft.Yes, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix | TextFormatFlags.RightToLeft);
        yield return new(ContentAlignment.MiddleLeft, RightToLeft.Inherit, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.MiddleLeft, RightToLeft.No, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.MiddleCenter, RightToLeft.Yes, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix | TextFormatFlags.RightToLeft);
        yield return new(ContentAlignment.MiddleCenter, RightToLeft.Inherit, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.MiddleCenter, RightToLeft.No, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.MiddleRight, RightToLeft.Yes, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix | TextFormatFlags.RightToLeft);
        yield return new(ContentAlignment.MiddleRight, RightToLeft.Inherit, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.MiddleRight, RightToLeft.No, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix);

        yield return new(ContentAlignment.BottomLeft, RightToLeft.Yes, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.HidePrefix | TextFormatFlags.RightToLeft);
        yield return new(ContentAlignment.BottomLeft, RightToLeft.Inherit, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.BottomLeft, RightToLeft.No, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.BottomCenter, RightToLeft.Yes, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom | TextFormatFlags.HidePrefix | TextFormatFlags.RightToLeft);
        yield return new(ContentAlignment.BottomCenter, RightToLeft.Inherit, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.BottomCenter, RightToLeft.No, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.BottomRight, RightToLeft.Yes, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Right | TextFormatFlags.Bottom | TextFormatFlags.HidePrefix | TextFormatFlags.RightToLeft);
        yield return new(ContentAlignment.BottomRight, RightToLeft.Inherit, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Right | TextFormatFlags.Bottom | TextFormatFlags.HidePrefix);
        yield return new(ContentAlignment.BottomRight, RightToLeft.No, ToolStripItemDisplayStyle.Text, 0, 1, TextFormatFlags.Right | TextFormatFlags.Bottom | TextFormatFlags.HidePrefix);
    }

    [WinFormsTheory]
    [MemberData(nameof(OnPaint_TestData))]
    public void ToolStripButton_OnPaint_InvokeWithOwner_DoesNotCallPaint(ContentAlignment textAlign, RightToLeft rightToLeft, ToolStripItemDisplayStyle displayStyle, int expectedRenderItemImageCallCount, int expectedRenderItemTextCallCount, TextFormatFlags expectedTextFormat)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using PaintEventArgs eventArgs = new(graphics, new Rectangle(1, 2, 3, 4));

        SubToolStripRenderer renderer = new();
        using ToolStrip owner = new()
        {
            Renderer = renderer
        };
        using Font font = new("Arial", 8.25f);
        using SubToolStripButton item = new()
        {
            DisplayStyle = displayStyle,
            Font = font,
            ForeColor = Color.Red,
            RightToLeft = rightToLeft,
            Text = "Text",
            TextAlign = textAlign,
            TextDirection = ToolStripTextDirection.Vertical270,
            Owner = owner
        };

        int renderButtonBackgroundCallCount = 0;
        renderer.RenderButtonBackground += (sender, e) =>
        {
            Assert.Same(renderer, sender);
            Assert.Same(graphics, e.Graphics);
            Assert.Same(item, e.Item);
            Assert.Null(e.ToolStrip);
            renderButtonBackgroundCallCount++;
        };
        int renderItemImageCallCount = 0;
        renderer.RenderItemImage += (sender, e) =>
        {
            Assert.Same(renderer, sender);
            Assert.Same(graphics, e.Graphics);
            Assert.Same(item, e.Item);
            Assert.Null(e.ToolStrip);
            Assert.True(e.ImageRectangle.X >= 0);
            Assert.True(e.ImageRectangle.Y >= 0);
            Assert.Equal(0, e.ImageRectangle.Width);
            Assert.Equal(0, e.ImageRectangle.Height);
            renderItemImageCallCount++;
        };
        int renderItemTextCallCount = 0;
        renderer.RenderItemText += (sender, e) =>
        {
            Assert.Same(renderer, sender);
            Assert.Same(graphics, e.Graphics);
            Assert.Same(item, e.Item);
            Assert.Null(e.ToolStrip);
            Assert.Equal("Text", e.Text);
            Assert.Equal(Color.Red, e.TextColor);
            Assert.Equal(ToolStripTextDirection.Vertical270, e.TextDirection);
            Assert.Same(font, e.TextFont);
            Assert.Equal(expectedTextFormat, e.TextFormat);
            Assert.True(e.TextRectangle.X >= 0);
            Assert.True(e.TextRectangle.Y >= 0);
            Assert.True(e.TextRectangle.Width >= 0);
            Assert.True(e.TextRectangle.Height >= 0);
            renderItemTextCallCount++;
        };
        int callCount = 0;
        PaintEventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        item.Paint += handler;
        item.OnPaint(eventArgs);
        Assert.Equal(0, callCount);
        Assert.Equal(1, renderButtonBackgroundCallCount);
        Assert.Equal(expectedRenderItemImageCallCount, renderItemImageCallCount);
        Assert.Equal(expectedRenderItemTextCallCount, renderItemTextCallCount);

        // Remove handler.
        item.Paint -= handler;
        item.OnPaint(eventArgs);
        Assert.Equal(0, callCount);
        Assert.Equal(2, renderButtonBackgroundCallCount);
        Assert.Equal(expectedRenderItemImageCallCount * 2, renderItemImageCallCount);
        Assert.Equal(expectedRenderItemTextCallCount * 2, renderItemTextCallCount);
    }

    [WinFormsTheory]
    [MemberData(nameof(OnPaint_TestData))]
    public void ToolStripButton_OnPaint_InvokeWithOwnerCantShowKeyboardCues_DoesNotCallPaint(ContentAlignment textAlign, RightToLeft rightToLeft, ToolStripItemDisplayStyle displayStyle, int expectedRenderItemImageCallCount, int expectedRenderItemTextCallCount, TextFormatFlags expectedTextFormat)
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using PaintEventArgs eventArgs = new(graphics, new Rectangle(1, 2, 3, 4));

        SubToolStripRenderer renderer = new();
        using ToolStrip owner = new()
        {
            Renderer = renderer
        };
        using Font font = new("Arial", 8.25f);
        using CantShowKeyboardCuesToolStripButton item = new()
        {
            DisplayStyle = displayStyle,
            Font = font,
            ForeColor = Color.Red,
            RightToLeft = rightToLeft,
            Text = "Text",
            TextAlign = textAlign,
            TextDirection = ToolStripTextDirection.Vertical270,
            Owner = owner
        };

        int renderButtonBackgroundCallCount = 0;
        renderer.RenderButtonBackground += (sender, e) =>
        {
            Assert.Same(renderer, sender);
            Assert.Same(graphics, e.Graphics);
            Assert.Same(item, e.Item);
            Assert.Null(e.ToolStrip);
            renderButtonBackgroundCallCount++;
        };
        int renderItemImageCallCount = 0;
        renderer.RenderItemImage += (sender, e) =>
        {
            Assert.Same(renderer, sender);
            Assert.Same(graphics, e.Graphics);
            Assert.Same(item, e.Item);
            Assert.Null(e.ToolStrip);
            Assert.True(e.ImageRectangle.X >= 0);
            Assert.True(e.ImageRectangle.Y >= 0);
            Assert.Equal(0, e.ImageRectangle.Width);
            Assert.Equal(0, e.ImageRectangle.Height);
            renderItemImageCallCount++;
        };
        int renderItemTextCallCount = 0;
        renderer.RenderItemText += (sender, e) =>
        {
            Assert.Same(renderer, sender);
            Assert.Same(graphics, e.Graphics);
            Assert.Same(item, e.Item);
            Assert.Null(e.ToolStrip);
            Assert.Equal("Text", e.Text);
            Assert.Equal(Color.Red, e.TextColor);
            Assert.Equal(ToolStripTextDirection.Vertical270, e.TextDirection);
            Assert.Same(font, e.TextFont);
            Assert.Equal(expectedTextFormat, e.TextFormat);
            Assert.True(e.TextRectangle.X >= 0);
            Assert.True(e.TextRectangle.Y >= 0);
            Assert.True(e.TextRectangle.Width >= 0);
            Assert.True(e.TextRectangle.Height >= 0);
            renderItemTextCallCount++;
        };
        int callCount = 0;
        PaintEventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        item.Paint += handler;
        item.OnPaint(eventArgs);
        Assert.Equal(0, callCount);
        Assert.Equal(1, renderButtonBackgroundCallCount);
        Assert.Equal(expectedRenderItemImageCallCount, renderItemImageCallCount);
        Assert.Equal(expectedRenderItemTextCallCount, renderItemTextCallCount);

        // Remove handler.
        item.Paint -= handler;
        item.OnPaint(eventArgs);
        Assert.Equal(0, callCount);
        Assert.Equal(2, renderButtonBackgroundCallCount);
        Assert.Equal(expectedRenderItemImageCallCount * 2, renderItemImageCallCount);
        Assert.Equal(expectedRenderItemTextCallCount * 2, renderItemTextCallCount);
    }

    public static IEnumerable<TheoryDataRow<ToolStripItemDisplayStyle, PaintEventArgs>> OnPaint_WithParent_TestData()
    {
        foreach (ToolStripItemDisplayStyle displayStyle in Enum.GetValues(typeof(ToolStripItemDisplayStyle)))
        {
            yield return new(displayStyle, null);

            Bitmap image = new(10, 10);
            Graphics graphics = Graphics.FromImage(image);
            yield return new(displayStyle, new PaintEventArgs(graphics, new Rectangle(1, 2, 3, 4)));
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(OnPaint_WithParent_TestData))]
    public void ToolStripButton_OnPaint_InvokeWithParent_DoesNotCallPaint(ToolStripItemDisplayStyle displayStyle, PaintEventArgs eventArgs)
    {
        SubToolStripRenderer renderer = new();
        using ToolStrip parent = new()
        {
            Renderer = renderer
        };
        using Font font = new("Arial", 8.25f);
        using SubToolStripButton item = new()
        {
            DisplayStyle = displayStyle,
            Font = font,
            ForeColor = Color.Red,
            Text = "Text",
            TextDirection = ToolStripTextDirection.Vertical270,
            Parent = parent
        };

        int renderButtonBackgroundCallCount = 0;
        renderer.RenderButtonBackground += (sender, e) => renderButtonBackgroundCallCount++;
        int renderItemImageCallCount = 0;
        renderer.RenderItemImage += (sender, e) => renderItemImageCallCount++;
        int renderItemTextCallCount = 0;
        renderer.RenderItemText += (sender, e) => renderItemTextCallCount++;
        int callCount = 0;
        PaintEventHandler handler = (sender, e) => callCount++;

        // Call with handler.
        item.Paint += handler;
        item.OnPaint(eventArgs);
        Assert.Equal(0, callCount);
        Assert.Equal(0, renderButtonBackgroundCallCount);
        Assert.Equal(0, renderItemImageCallCount);
        Assert.Equal(0, renderItemTextCallCount);

        // Remove handler.
        item.Paint -= handler;
        item.OnPaint(eventArgs);
        Assert.Equal(0, callCount);
        Assert.Equal(0, renderButtonBackgroundCallCount);
        Assert.Equal(0, renderItemImageCallCount);
        Assert.Equal(0, renderItemTextCallCount);
    }

    [WinFormsFact]
    public void ToolStripButton_OnPaint_NullE_ThrowsNullReferenceException()
    {
        using ToolStrip owner = new();
        using SubToolStripButton item = new()
        {
            Owner = owner
        };
        Assert.Throws<NullReferenceException>(() => item.OnPaint(null));
    }

    [WinFormsTheory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ToolStripButton_ProcessDialogKey_EnterKey_PerformsClick(bool enabled, int expectedCallCount)
    {
        using SubToolStripButton item = new()
        {
            Enabled = enabled
        };

        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(EventArgs.Empty, e);
            Assert.True(item.Pressed);
            callCount++;
        };

        item.Click += handler;
        Assert.True(item.ProcessDialogKey(Keys.Enter));
        Assert.Equal(expectedCallCount, callCount);
        Assert.False(item.Pressed);
    }

    [WinFormsTheory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ToolStripButton_ProcessDialogKey_EnterKeyWithParent_PerformsClick(bool enabled, int expectedCallCount)
    {
        using ToolStrip parent = new();
        using SubToolStripButton item = new()
        {
            Parent = parent,
            Enabled = enabled
        };

        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(EventArgs.Empty, e);
            Assert.True(item.Pressed);
            callCount++;
        };

        item.Click += handler;
        Assert.True(item.ProcessDialogKey(Keys.Enter));
        Assert.Equal(expectedCallCount, callCount);
        Assert.False(item.Pressed);
    }

    [WinFormsTheory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ToolStripButton_ProcessDialogKey_EnterKeyWithDropDownParent_PerformsClick(bool enabled, int expectedCallCount)
    {
        ToolStripDropDown parent = new();
        using SubToolStripButton item = new()
        {
            Parent = parent,
            Enabled = enabled
        };

        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(EventArgs.Empty, e);
            Assert.True(item.Pressed);
            callCount++;
        };

        item.Click += handler;
        Assert.True(item.ProcessDialogKey(Keys.Enter));
        Assert.Equal(expectedCallCount, callCount);
        Assert.False(item.Pressed);
    }

    [WinFormsTheory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ToolStripButton_ProcessDialogKey_SpaceKey_PerformsClick(bool enabled, int expectedCallCount)
    {
        using SubToolStripButton item = new()
        {
            Enabled = enabled
        };

        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(EventArgs.Empty, e);
            Assert.True(item.Pressed);
            callCount++;
        };

        item.Click += handler;
        Assert.True(item.ProcessDialogKey(Keys.Enter));
        Assert.Equal(expectedCallCount, callCount);
        Assert.False(item.Pressed);
    }

    [WinFormsTheory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ToolStripButton_ProcessDialogKey_SpaceKeyWithParent_PerformsClick(bool enabled, int expectedCallCount)
    {
        ToolStripDropDown parent = new();
        using SubToolStripButton item = new()
        {
            Parent = parent,
            Enabled = enabled
        };

        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(EventArgs.Empty, e);
            Assert.True(item.Pressed);
            callCount++;
        };

        item.Click += handler;
        Assert.True(item.ProcessDialogKey(Keys.Enter));
        Assert.Equal(expectedCallCount, callCount);
        Assert.False(item.Pressed);
    }

    [WinFormsTheory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ToolStripButton_ProcessDialogKey_SpaceKeyWithDropDownParent_PerformsClick(bool enabled, int expectedCallCount)
    {
        ToolStripDropDown parent = new();
        using SubToolStripButton item = new()
        {
            Parent = parent,
            Enabled = enabled
        };

        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(item, sender);
            Assert.Same(EventArgs.Empty, e);
            Assert.True(item.Pressed);
            callCount++;
        };

        item.Click += handler;
        Assert.True(item.ProcessDialogKey(Keys.Enter));
        Assert.Equal(expectedCallCount, callCount);
        Assert.False(item.Pressed);
    }

    [WinFormsTheory]
    [InlineData(Keys.A)]
    [InlineData(Keys.None)]
    [InlineData((Keys.None - 1))]
    public void ToolStripButton_ProcessDialogKey_UnknownKey_ReturnsFalse(Keys keyData)
    {
        using SubToolStripButton item = new();
        int callCount = 0;
        item.Click += (sender, e) => callCount++;
        Assert.False(item.ProcessDialogKey(keyData));
        Assert.Equal(0, callCount);
        Assert.False(item.Pressed);
    }

    private class SubToolStripRenderer : ToolStripRenderer
    {
    }

    private class CantShowKeyboardCuesToolStripButton : ToolStripButton
    {
        protected internal override bool ShowKeyboardCues => false;

        public new void OnPaint(PaintEventArgs e) => base.OnPaint(e);
    }

    private class SubToolStripButton : ToolStripButton
    {
        public SubToolStripButton() : base()
        {
        }

        public SubToolStripButton(string text) : base(text)
        {
        }

        public SubToolStripButton(Image image) : base(image)
        {
        }

        public SubToolStripButton(string text, Image image) : base(text, image)
        {
        }

        public SubToolStripButton(string text, Image image, EventHandler onClick) : base(text, image, onClick)
        {
        }

        public SubToolStripButton(string text, Image image, EventHandler onClick, string name) : base(text, image, onClick, name)
        {
        }

        public new bool CanRaiseEvents => base.CanRaiseEvents;

        public new bool DefaultAutoToolTip => base.DefaultAutoToolTip;

        public new ToolStripItemDisplayStyle DefaultDisplayStyle => base.DefaultDisplayStyle;

        public new Padding DefaultMargin => base.DefaultMargin;

        public new Padding DefaultPadding => base.DefaultPadding;

        public new Size DefaultSize => base.DefaultSize;

        public new bool DesignMode => base.DesignMode;

        public new bool DismissWhenClicked => base.DismissWhenClicked;

        public new EventHandlerList Events => base.Events;

        public new ToolStrip Parent
        {
            get => base.Parent;
            set => base.Parent = value;
        }

        public new bool ShowKeyboardCues => base.ShowKeyboardCues;

        public new AccessibleObject CreateAccessibilityInstance() => base.CreateAccessibilityInstance();

        public new void OnCheckedChanged(EventArgs e) => base.OnCheckedChanged(e);

        public new void OnCheckStateChanged(EventArgs e) => base.OnCheckStateChanged(e);

        public new void OnClick(EventArgs e) => base.OnClick(e);

        public new void OnPaint(PaintEventArgs e) => base.OnPaint(e);

        public new bool ProcessDialogKey(Keys keyData) => base.ProcessDialogKey(keyData);
    }
}
