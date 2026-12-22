// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the relationship between child collection order, window order, layout, and lookup.
/// </summary>
public class ControlChildOrderTests
{
    [WinFormsFact]
    public void ControlCollection_SetChildIndex_OnBaseControlSkipsHandlelessSibling()
    {
        // A plain Control preserves the managed position of a handleless sibling while moving the existing windows.
        using Control parent = new() { Visible = false };
        using Control front = new() { Visible = false };
        using Control pending = new() { Visible = false };
        using Control middle = new() { Visible = false };
        using Control back = new() { Visible = false };
        Control.ControlCollection children = parent.Controls;
        children.AddRange(front, middle, pending, back);
        HWND parentWindow = (HWND)parent.Handle;
        HWND frontWindow = (HWND)front.Handle;
        HWND middleWindow = (HWND)middle.Handle;
        HWND backWindow = (HWND)back.Handle;

        Assert.False(pending.IsHandleCreated);
        AssertNativeChildOrder(parentWindow, frontWindow, middleWindow, backWindow);

        children.SetChildIndex(front, 2);

        Assert.Equal(new[] { middle, pending, front, back }, children.Cast<Control>());
        Assert.Equal(2, children.GetChildIndex(front));
        Assert.False(pending.IsHandleCreated);
        AssertNativeChildOrder(parentWindow, middleWindow, frontWindow, backWindow);

        HWND pendingWindow = (HWND)pending.Handle;

        AssertNativeChildOrder(parentWindow, middleWindow, pendingWindow, frontWindow, backWindow);
        Assert.Equal(new[] { middle, pending, front, back }, children.Cast<Control>());
    }

    [WinFormsFact]
    public void ControlCollection_GetChildIndex_ReflectsNativeOrderInPanel()
    {
        // A Panel updates its collection when a child window moves behind a sibling and when it becomes frontmost.
        const SET_WINDOW_POS_FLAGS ReorderOnly =
            SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;
        using Panel parent = new() { Visible = false };
        using Control first = new() { Visible = false };
        using Control second = new() { Visible = false };
        using Control third = new() { Visible = false };
        Control.ControlCollection children = parent.Controls;
        children.AddRange(first, second, third);
        HWND parentWindow = (HWND)parent.Handle;
        HWND firstWindow = (HWND)first.Handle;
        HWND secondWindow = (HWND)second.Handle;
        HWND thirdWindow = (HWND)third.Handle;

        AssertNativeChildOrder(parentWindow, firstWindow, secondWindow, thirdWindow);

        Assert.True(PInvoke.SetWindowPos(firstWindow, secondWindow, 0, 0, 0, 0, ReorderOnly));

        AssertNativeChildOrder(parentWindow, secondWindow, firstWindow, thirdWindow);
        Assert.Equal(new[] { second, first, third }, children.Cast<Control>());
        Assert.Equal(1, children.GetChildIndex(first));

        Assert.True(PInvoke.SetWindowPos(firstWindow, HWND.HWND_TOP, 0, 0, 0, 0, ReorderOnly));

        AssertNativeChildOrder(parentWindow, firstWindow, secondWindow, thirdWindow);
        Assert.Equal(new[] { first, second, third }, children.Cast<Control>());
        Assert.Equal(0, children.GetChildIndex(first));
    }

    [WinFormsTheory]
    [BoolData]
    public void Control_ChildOrderChanges_ReflowTopDockedSiblings(bool createHandles)
    {
        // Reordering runs docking layout without creating handles or disturbing native z-order when handles exist.
        const int ParentSize = 100;
        const int FirstHeight = 10;
        const int SecondHeight = 20;
        const int ThirdHeight = 30;
        using Panel parent = new() { Width = ParentSize, Height = ParentSize, Visible = false };
        // Hide the parent, not the children, so the children still take part in docking layout.
        using Control first = new() { Dock = DockStyle.Top, Height = FirstHeight };
        using Control second = new() { Dock = DockStyle.Top, Height = SecondHeight };
        using Control third = new() { Dock = DockStyle.Top, Height = ThirdHeight };
        Control.ControlCollection children = parent.Controls;
        children.AddRange(first, second, third);
        if (createHandles)
        {
            _ = parent.Handle;
            _ = first.Handle;
            _ = second.Handle;
            _ = third.Handle;
        }

        var firstChild = (first, FirstHeight);
        var secondChild = (second, SecondHeight);
        var thirdChild = (third, ThirdHeight);
        AssertOrder(firstChild, secondChild, thirdChild);

        children.SetChildIndex(first, 1);
        AssertOrder(secondChild, firstChild, thirdChild);

        third.BringToFront();
        AssertOrder(thirdChild, secondChild, firstChild);

        second.SendToBack();
        AssertOrder(thirdChild, firstChild, secondChild);

        void AssertOrder(params (Control Child, int Height)[] expected)
        {
            Assert.Equal(expected.Select(item => item.Child), children.Cast<Control>());
            Assert.Equal(createHandles, parent.IsHandleCreated);

            int top = 0;
            // Docking starts at the back of the z-order.
            for (int i = expected.Length - 1; i >= 0; i--)
            {
                var (child, height) = expected[i];
                Assert.Equal(new Rectangle(0, top, ParentSize, height), child.Bounds);
                Assert.Equal(createHandles, child.IsHandleCreated);
                top += height;
            }

            if (createHandles)
            {
                AssertNativeChildOrder(parent.HWNDInternal, [.. expected.Select(item => item.Child.HWNDInternal)]);
            }
        }
    }

    [WinFormsTheory]
    [BoolData]
    public void ControlCollection_ChildIndex_RejectsControlsThatAreNotDirectChildren(bool isDescendant)
    {
        // Neither an unattached control nor a grandchild can be reordered in this collection.
        using Control parent = new();
        using Control first = new();
        using Control second = new();
        using Control nonmember = new();
        Control.ControlCollection children = parent.Controls;
        children.AddRange(first, second);
        if (isDescendant)
        {
            first.Controls.Add(nonmember);
        }

        bool layoutOccurred = false;
        parent.Layout += (_, _) => layoutOccurred = true;

        Assert.Equal(-1, children.GetChildIndex(nonmember, throwException: false));
        Assert.Throws<ArgumentException>(() => children.GetChildIndex(nonmember));
        Assert.Throws<ArgumentException>(() => children.GetChildIndex(nonmember, throwException: true));
        Assert.Throws<ArgumentException>(() => children.SetChildIndex(nonmember, 0));

        Assert.Equal(new[] { first, second }, children.Cast<Control>());
        Assert.Same(isDescendant ? first : null, nonmember.Parent);
        Assert.False(layoutOccurred);
        Assert.False(parent.IsHandleCreated);
        Assert.False(nonmember.IsHandleCreated);
    }

    [WinFormsFact]
    public void ControlCollection_IndexOfKey_ReevaluatesCachedIndexAfterReorder()
    {
        // When the cached slot no longer has the requested name, lookup finds the first match in the new order.
        const string Key = "target";
        using Control parent = new();
        using Control first = new() { Name = Key };
        using Control spacer = new();
        using Control duplicate = new() { Name = "TARGET" };
        Control.ControlCollection children = parent.Controls;
        children.AddRange(first, spacer, duplicate);

        Assert.Equal(0, children.IndexOfKey(Key));
        Assert.Same(first, children[Key]);

        children.SetChildIndex(first, 2);

        Assert.Equal(1, children.IndexOfKey(Key));
        Assert.Same(duplicate, children[Key]);
        Assert.False(parent.IsHandleCreated);
    }

    [WinFormsFact]
    public void ControlCollection_Find_FindsDeepMatchesOnlyWithinRequestedSubtree()
    {
        // Direct lookup excludes nested controls; recursive lookup finds matches at different depths and in both branches.
        const string Key = "target";
        using Control parent = new() { Name = Key };
        using Control firstBranch = new();
        using Control secondBranch = new();
        using Control nestedContainer = new();
        using Control deepMatch = new() { Name = "TARGET" };
        using Control shallowMatch = new() { Name = "Target" };
        Control.ControlCollection children = parent.Controls;
        children.AddRange(firstBranch, secondBranch);
        firstBranch.Controls.Add(nestedContainer);
        nestedContainer.Controls.Add(deepMatch);
        secondBranch.Controls.Add(shallowMatch);

        Assert.Equal(-1, children.IndexOfKey(Key));
        Assert.False(children.ContainsKey(Key));
        Assert.Null(children[Key]);
        Assert.Empty(children.Find(Key, searchAllChildren: false));

        Assert.Equal([deepMatch, shallowMatch], children.Find(Key, searchAllChildren: true));
        Assert.Same(deepMatch, Assert.Single(firstBranch.Controls.Find(Key, searchAllChildren: true)));
        Assert.False(parent.IsHandleCreated);
    }

    private static void AssertNativeChildOrder(HWND parentWindow, params HWND[] expected)
    {
        Assert.False(parentWindow.IsNull);
        Assert.False(PInvoke.IsWindowVisible(parentWindow));
        HWND actual = PInvoke.GetWindow(parentWindow, GET_WINDOW_CMD.GW_CHILD);
        foreach (HWND childWindow in expected)
        {
            Assert.False(childWindow.IsNull);
            Assert.Equal(childWindow, actual);
            Assert.False(PInvoke.IsWindowVisible(childWindow));
            actual = PInvoke.GetWindow(childWindow, GET_WINDOW_CMD.GW_HWNDNEXT);
        }

        Assert.True(actual.IsNull);
    }
}
