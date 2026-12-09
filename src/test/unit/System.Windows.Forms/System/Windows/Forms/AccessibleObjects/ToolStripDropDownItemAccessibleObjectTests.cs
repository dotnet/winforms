// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;
using Windows.Win32.UI.Accessibility;

namespace System.Windows.Forms.Tests.AccessibleObjects;

public class ToolStripDropDownItemAccessibleObjectTests
{
    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_Ctor_OwnerToolStripDropDownItemCannotBeNull()
    {
        Assert.Throws<ArgumentNullException>(() => new ToolStripDropDownItemAccessibleObject(null));
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_Ctor_Default()
    {
        using SubToolStripDropDownItem control = new();
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.NotNull(accessibleObject);
        Assert.Equal(control, accessibleObject.Owner);
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_Role_ReturnsExpected_ControlHasDefaultRole()
    {
        using SubToolStripDropDownItem control = new();
        control.AccessibleRole = AccessibleRole.Default;
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.Equal(AccessibleRole.MenuItem, accessibleObject.Role);
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_Role_ReturnsExpected_ControlHasNotDefaultRole()
    {
        AccessibleRole testRole = AccessibleRole.Cell;
        using SubToolStripDropDownItem control = new();
        control.AccessibleRole = testRole;
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.Equal(testRole, accessibleObject.Role);
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_IsIAccessibleExSupported_ReturnsExpected()
    {
        using SubToolStripDropDownItem control = new();
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.True(accessibleObject.IsIAccessibleExSupported());
    }

    [WinFormsTheory]
    [InlineData(false, ((int)ExpandCollapseState.ExpandCollapseState_Collapsed))]
    [InlineData(true, ((int)ExpandCollapseState.ExpandCollapseState_Expanded))]
    public void ToolStripDropDownItemAccessibleObject_ExpandCollapseState_ReturnsExpected(bool visible, int expected)
    {
        using SubToolStripDropDownItem control = new();
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;
        control.DropDown.Items.Add(new SubToolStripDropDownItem());
        control.DropDown.Visible = visible;

        Assert.Equal((ExpandCollapseState)expected, accessibleObject.ExpandCollapseState);
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_GetChildCount_ReturnsExpected_IfNoDropDownItems()
    {
        using SubToolStripDropDownItem control = new();
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.Equal(-1, accessibleObject.GetChildCount());
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_GetChildCount_ReturnsExpected_IfCollapsed()
    {
        using SubToolStripDropDownItem control = new();
        control.DropDown.Items.Add(new SubToolStripDropDownItem());
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.Equal(0, accessibleObject.GetChildCount());
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_GetChildCount_ReturnsExpected()
    {
        int testCount = 2;
        using SubToolStripDropDownItem control = new();
        for (int i = 0; i < testCount; i++)
        {
            control.DropDown.Items.Add(new SubToolStripDropDownItem() { Available = true });
        }

        control.DropDown.Visible = true;
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.Equal(testCount, accessibleObject.GetChildCount());
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_GetChildCount_ReturnsNull_IfNoDropDownItems()
    {
        using SubToolStripDropDownItem control = new();
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.Null(accessibleObject.GetChild(0));
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_GetChild_ReturnsExpected()
    {
        using NoAssertContext context = new();
        using SubToolStripDropDownItem control = new();
        using SubToolStripDropDownItem item1 = new() { Available = true };
        using SubToolStripDropDownItem item2 = new() { Available = true };
        control.DropDown.Items.AddRange(new[] { item1, item2 });

        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.Null(accessibleObject.GetChild(-1));
        Assert.Equal(item1.AccessibilityObject, accessibleObject.GetChild(0));
        Assert.Equal(item2.AccessibilityObject, accessibleObject.GetChild(1));
        Assert.Null(accessibleObject.GetChild(2));
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_FragmentNavigate_NextSibling_ReturnsExpected()
    {
        using NoAssertContext context = new();
        using SubToolStripDropDownItem control = new();
        using SubToolStripDropDownItem item1 = new();
        using SubToolStripDropDownItem item2 = new();
        using SubToolStripDropDownItem notItem = new();
        control.DropDown.Items.AddRange(new[] { item1, item2 });

        var accessibleObjectItem1 = (ToolStripDropDownItemAccessibleObject)item1.AccessibilityObject;
        var accessibleObjectItem2 = (ToolStripDropDownItemAccessibleObject)item2.AccessibilityObject;
        var accessibleObjectNotItem = (ToolStripDropDownItemAccessibleObject)notItem.AccessibilityObject;

        Assert.Equal(accessibleObjectItem2, accessibleObjectItem1.FragmentNavigate(NavigateDirection.NavigateDirection_NextSibling));
        Assert.Null(accessibleObjectItem2.FragmentNavigate(NavigateDirection.NavigateDirection_NextSibling));
        Assert.Null(accessibleObjectNotItem.FragmentNavigate(NavigateDirection.NavigateDirection_NextSibling));
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_FragmentNavigate_PreviousSibling_ReturnsExpected()
    {
        using NoAssertContext context = new();
        using SubToolStripDropDownItem control = new();
        using SubToolStripDropDownItem item1 = new();
        using SubToolStripDropDownItem item2 = new();
        using SubToolStripDropDownItem notItem = new();
        control.DropDown.Items.AddRange(new[] { item1, item2 });

        var accessibleObjectItem1 = (ToolStripDropDownItemAccessibleObject)item1.AccessibilityObject;
        var accessibleObjectItem2 = (ToolStripDropDownItemAccessibleObject)item2.AccessibilityObject;
        var accessibleObjectNotItem = (ToolStripDropDownItemAccessibleObject)notItem.AccessibilityObject;

        Assert.Null(accessibleObjectItem1.FragmentNavigate(NavigateDirection.NavigateDirection_PreviousSibling));
        Assert.Equal(accessibleObjectItem1, accessibleObjectItem2.FragmentNavigate(NavigateDirection.NavigateDirection_PreviousSibling));
        Assert.Null(accessibleObjectNotItem.FragmentNavigate(NavigateDirection.NavigateDirection_PreviousSibling));
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_GetChildFragmentCount_ReturnsExpected()
    {
        int testCount = 2;
        using SubToolStripDropDownItem control = new();
        for (int i = 0; i < testCount; i++)
        {
            control.DropDownItems.Add(new SubToolStripDropDownItem() { Available = true });
        }

        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;
        accessibleObject.GetChildCount();

        Assert.Equal(testCount, accessibleObject.GetChildFragmentCount());
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_GetChildFragmentIndex_ReturnsExpected()
    {
        using NoAssertContext context = new();
        using SubToolStripDropDownItem control = new();

        using SubToolStripDropDownItem item1 = new() { Available = true };
        using SubToolStripDropDownItem item2 = new() { Available = true };
        using SubToolStripDropDownItem notItem = new();
        control.DropDownItems.AddRange(new[] { item1, item2 });

        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;
        var accessibleObjectItem1 = (ToolStripDropDownItemAccessibleObject)item1.AccessibilityObject;
        var accessibleObjectItem2 = (ToolStripDropDownItemAccessibleObject)item2.AccessibilityObject;
        var accessibleObjectNotItem = (ToolStripDropDownItemAccessibleObject)notItem.AccessibilityObject;

        Assert.Equal(0, accessibleObject.GetChildFragmentIndex(accessibleObjectItem1));
        Assert.Equal(1, accessibleObject.GetChildFragmentIndex(accessibleObjectItem2));
        Assert.Equal(-1, accessibleObject.GetChildFragmentIndex(accessibleObjectNotItem));
    }

    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_ReleaseUiaProvider_DropDown()
    {
        using NoAssertContext context = new();
        using SubToolStripDropDownItem toolStripDropDownItem = new();

        _ = toolStripDropDownItem.AccessibilityObject;
        _ = toolStripDropDownItem.DropDown.AccessibilityObject;

        Assert.True(toolStripDropDownItem.DropDown.IsAccessibilityObjectCreated);

        toolStripDropDownItem.ReleaseUiaProvider();

        Assert.False(toolStripDropDownItem.DropDown.IsAccessibilityObjectCreated);
    }

    // A populated drop-down item opens its drop-down as its default action instead of being clicked.
    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_DoDefaultAction_WithDropDownItems_OpensDropDown()
    {
        using SubToolStripDropDownItem control = new();
        control.DropDownItems.Add(new SubToolStripDropDownItem());
        int clickCount = 0;
        control.Click += (sender, e) => clickCount++;
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        accessibleObject.DoDefaultAction();

        Assert.True(control.DropDown.Visible);
        Assert.Equal(ExpandCollapseState.ExpandCollapseState_Expanded, accessibleObject.ExpandCollapseState);
        Assert.Equal(0, clickCount);
    }

    // Without visible drop-down items the default action falls back to clicking the item,
    // which only happens while the item is enabled, and never opens the empty drop-down.
    [WinFormsTheory]
    [InlineData(true, false, 1)]
    [InlineData(false, false, 0)]
    [InlineData(true, true, 1)]
    public void ToolStripDropDownItemAccessibleObject_DoDefaultAction_WithoutAvailableDropDownItems_PerformsClick(bool enabled, bool hasHiddenDropDownItem, int expectedClickCount)
    {
        using SubToolStripDropDownItem control = new() { Enabled = enabled };
        if (hasHiddenDropDownItem)
        {
            control.DropDownItems.Add(new SubToolStripDropDownItem() { Available = false });
        }

        int clickCount = 0;
        control.Click += (sender, e) => clickCount++;
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        accessibleObject.DoDefaultAction();

        Assert.Equal(expectedClickCount, clickCount);
        Assert.False(control.HasDropDownItems);
        Assert.False(control.DropDown.Visible);
    }

    // The ExpandCollapse pattern is only offered while the drop-down has at least one available item.
    [WinFormsTheory]
    [InlineData(0, 0, false)]
    [InlineData(0, 1, false)]
    [InlineData(1, 0, true)]
    [InlineData(1, 1, true)]
    public void ToolStripDropDownItemAccessibleObject_IsPatternSupported_ExpandCollapse_ReturnsExpected(int availableItemCount, int hiddenItemCount, bool expected)
    {
        using SubToolStripDropDownItem control = new();
        for (int i = 0; i < availableItemCount; i++)
        {
            control.DropDownItems.Add(new SubToolStripDropDownItem());
        }

        for (int i = 0; i < hiddenItemCount; i++)
        {
            control.DropDownItems.Add(new SubToolStripDropDownItem() { Available = false });
        }

        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.Equal(expected, accessibleObject.IsPatternSupported(UIA_PATTERN_ID.UIA_ExpandCollapsePatternId));
        Assert.Equal(expected ? 0 : -1, accessibleObject.GetChildCount());
    }

    // UIA Expand opens the drop-down and Collapse closes it; repeating either call keeps the current state.
    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_ExpandCollapse_TogglesDropDown()
    {
        using SubToolStripDropDownItem control = new();
        control.DropDownItems.Add(new SubToolStripDropDownItem());
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        accessibleObject.Collapse();
        Assert.False(control.DropDown.Visible);
        Assert.Equal(ExpandCollapseState.ExpandCollapseState_Collapsed, accessibleObject.ExpandCollapseState);

        accessibleObject.Expand();
        Assert.True(control.DropDown.Visible);
        Assert.True(control.DropDown.IsHandleCreated);
        Assert.Equal(ExpandCollapseState.ExpandCollapseState_Expanded, accessibleObject.ExpandCollapseState);
        Assert.Equal(1, accessibleObject.GetChildCount());

        accessibleObject.Expand();
        Assert.True(control.DropDown.Visible);

        accessibleObject.Collapse();
        Assert.False(control.DropDown.Visible);
        Assert.Equal(ExpandCollapseState.ExpandCollapseState_Collapsed, accessibleObject.ExpandCollapseState);
        Assert.Equal(0, accessibleObject.GetChildCount());

        accessibleObject.Collapse();
        Assert.False(control.DropDown.Visible);
    }

    // When expanded, hidden drop-down items are excluded from the children while disabled items stay exposed.
    // Collapsing hides all children again even though the drop-down handle still exists.
    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_GetChild_Expanded_SkipsHiddenAndKeepsDisabledItems()
    {
        using NoAssertContext context = new();
        using SubToolStripDropDownItem control = new();
        using SubToolStripDropDownItem availableItem = new();
        using SubToolStripDropDownItem hiddenItem = new() { Available = false };
        using SubToolStripDropDownItem disabledItem = new() { Enabled = false };
        control.DropDownItems.AddRange(new[] { availableItem, hiddenItem, disabledItem });
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        accessibleObject.Expand();

        Assert.Equal(2, accessibleObject.GetChildCount());
        Assert.Same(availableItem.AccessibilityObject, accessibleObject.GetChild(0));
        Assert.Same(disabledItem.AccessibilityObject, accessibleObject.GetChild(1));
        Assert.Null(accessibleObject.GetChild(2));
        Assert.Null(accessibleObject.GetChild(3));
        Assert.Equal(2, accessibleObject.GetChildFragmentCount());
        Assert.Equal(0, accessibleObject.GetChildFragmentIndex((ToolStripItem.ToolStripItemAccessibleObject)availableItem.AccessibilityObject));
        Assert.Equal(-1, accessibleObject.GetChildFragmentIndex((ToolStripItem.ToolStripItemAccessibleObject)hiddenItem.AccessibilityObject));

        accessibleObject.Collapse();

        Assert.True(control.DropDown.IsHandleCreated);
        Assert.Equal(0, accessibleObject.GetChildCount());
    }

    // The first and last child of a drop-down item is its drop-down, but only while that drop-down is shown.
    // UIA fragment lookup goes through the drop-down provider, so a hosted control exposes its own provider
    // while MSAA child lookup exposes the hosting strip item.
    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_FragmentNavigate_Child_ReturnsDropDownOnlyWhenExpanded()
    {
        using SubToolStripDropDownItem control = new();
        using SubToolStripDropDownItem item = new();
        using ToolStripTextBox textBoxItem = new();
        control.DropDownItems.AddRange(new ToolStripItem[] { item, textBoxItem });
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;

        Assert.Null(accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_FirstChild));
        Assert.Null(accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_LastChild));

        accessibleObject.Expand();

        Assert.Same(control.DropDown.AccessibilityObject, accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_FirstChild));
        Assert.Same(control.DropDown.AccessibilityObject, accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_LastChild));
        Assert.Same(item.AccessibilityObject, accessibleObject.GetChildFragment(0, NavigateDirection.NavigateDirection_FirstChild));
        Assert.Same(textBoxItem.TextBox.AccessibilityObject, accessibleObject.GetChildFragment(1, NavigateDirection.NavigateDirection_FirstChild));
        Assert.Same(textBoxItem.AccessibilityObject, accessibleObject.GetChild(1));
        Assert.Null(accessibleObject.GetChildFragment(-1, NavigateDirection.NavigateDirection_FirstChild));

        accessibleObject.Collapse();

        Assert.Null(accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_FirstChild));
        Assert.Null(accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_LastChild));
    }

    // An item inside a drop-down reports itself offscreen exactly when its containing drop-down is hidden,
    // even when its own bounds are empty, which would otherwise make a strip item offscreen.
    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_IsOffscreen_FollowsContainingDropDownVisibility()
    {
        using SubToolStripDropDownItem control = new();
        using EmptyBoundsToolStripDropDownItem item = new();
        control.DropDownItems.Add(item);
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;
        AccessibleObject itemAccessibleObject = item.AccessibilityObject;

        Assert.True((bool)itemAccessibleObject.GetPropertyValue(UIA_PROPERTY_ID.UIA_IsOffscreenPropertyId));

        accessibleObject.Expand();
        Assert.False((bool)itemAccessibleObject.GetPropertyValue(UIA_PROPERTY_ID.UIA_IsOffscreenPropertyId));

        accessibleObject.Collapse();
        Assert.True((bool)itemAccessibleObject.GetPropertyValue(UIA_PROPERTY_ID.UIA_IsOffscreenPropertyId));
    }

    // Disposing the item releases its auto-generated drop-down, so no children or ExpandCollapse pattern remain.
    [WinFormsFact]
    public void ToolStripDropDownItemAccessibleObject_AfterOwnerDisposed_ExposesNoChildren()
    {
        SubToolStripDropDownItem control = new();
        control.DropDownItems.Add(new SubToolStripDropDownItem());
        var accessibleObject = (ToolStripDropDownItemAccessibleObject)control.AccessibilityObject;
        ToolStripDropDown dropDown = control.DropDown;

        control.Dispose();

        Assert.True(dropDown.IsDisposed);
        Assert.False(control.HasDropDown);
        Assert.False(accessibleObject.IsPatternSupported(UIA_PATTERN_ID.UIA_ExpandCollapsePatternId));
        Assert.Equal(-1, accessibleObject.GetChildCount());
        Assert.Null(accessibleObject.GetChild(0));
    }

    private class SubToolStripDropDownItem : ToolStripDropDownItem
    {
        public SubToolStripDropDownItem() : base() { }
    }

    private class EmptyBoundsToolStripDropDownItem : ToolStripDropDownItem
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new EmptyBoundsAccessibleObject(this);

        private class EmptyBoundsAccessibleObject : ToolStripDropDownItemAccessibleObject
        {
            public EmptyBoundsAccessibleObject(ToolStripDropDownItem item) : base(item) { }

            public override Rectangle Bounds => Rectangle.Empty;
        }
    }
}
