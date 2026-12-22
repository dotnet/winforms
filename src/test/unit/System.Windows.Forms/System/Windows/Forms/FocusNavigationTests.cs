// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests selection and managed focus transitions without activating a window.
/// </summary>
public class FocusNavigationTests
{
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Control_SelectNextControl_FiltersCandidatesInTabOrder(bool tabStopOnly)
    {
        // Traverse by tab index rather than insertion order, skipping unavailable controls even when TabStop is ignored.
        using ContainerControl container = new();
        Control start = new() { TabIndex = 0 };
        Control disabled = new() { TabIndex = 1, Enabled = false };
        Control hidden = new() { TabIndex = 2, Visible = false };
        Label nonSelectable = new() { TabIndex = 3, TabStop = true };
        Control notTabStop = new() { TabIndex = 4, TabStop = false };
        Control last = new() { TabIndex = 5 };
        container.Controls.AddRange([last, notTabStop, nonSelectable, hidden, disabled, start]);
        container.ActiveControl = start;

        Assert.True(container.SelectNextControl(start, forward: true, tabStopOnly: tabStopOnly, nested: false, wrap: false));
        Assert.Same(tabStopOnly ? last : notTabStop, container.ActiveControl);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Control_SelectNextControl_PanelDescendantDependsOnNested(bool nested)
    {
        // A panel's child is a candidate only when the search includes descendants.
        using ContainerControl container = new();
        Control start = new() { TabIndex = 0 };
        Panel panel = new() { TabIndex = 1, TabStop = false };
        Control descendant = new();
        Control last = new() { TabIndex = 2 };
        panel.Controls.Add(descendant);
        container.Controls.AddRange([start, panel, last]);
        container.ActiveControl = start;

        Assert.True(container.SelectNextControl(start, forward: true, tabStopOnly: true, nested: nested, wrap: false));
        Assert.Same(nested ? descendant : last, container.ActiveControl);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Control_SelectNextControl_NestedContainerSelectsChildInSearchDirection(bool forward)
    {
        // Selecting a nested container during traversal enters it at the corresponding end of its tab order.
        using ContainerControl outer = new();
        ContainerControl inner = new() { TabStop = true };
        Control first = new() { TabIndex = 0 };
        Control last = new() { TabIndex = 1 };
        inner.Controls.AddRange([last, first]);
        outer.Controls.Add(inner);

        Assert.True(outer.SelectNextControl(ctl: null, forward: forward, tabStopOnly: true, nested: true, wrap: false));
        Assert.Same(inner, outer.ActiveControl);
        Assert.Same(forward ? first : last, inner.ActiveControl);
        Assert.False(outer.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Control_SelectNextControl_BoundaryWrapsOnlyWhenRequested(bool forward)
    {
        // At either end of the tab order, search leaves selection unchanged unless wrapping is requested.
        using ContainerControl container = new();
        Control first = new() { TabIndex = 0 };
        Control last = new() { TabIndex = 1 };
        container.Controls.AddRange([last, first]);
        Control start = forward ? last : first;
        container.ActiveControl = start;

        Assert.False(container.SelectNextControl(start, forward: forward, tabStopOnly: true, nested: false, wrap: false));
        Assert.Same(start, container.ActiveControl);

        Assert.True(container.SelectNextControl(start, forward: forward, tabStopOnly: true, nested: false, wrap: true));
        Assert.Same(forward ? first : last, container.ActiveControl);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsFact]
    public void Control_SelectNextControl_WrapWithOneOrNoEligibleCandidate()
    {
        // Ignore a foreign start, allow wrapping back to the only eligible control, and stop if none qualify.
        using ContainerControl container = new();
        using Control foreign = new();
        Control onlyCandidate = new() { TabIndex = 0 };
        Control notTabStop = new() { TabIndex = 1, TabStop = false };
        container.Controls.AddRange([notTabStop, onlyCandidate]);
        int enters = 0;
        onlyCandidate.Enter += (_, _) => enters++;

        Assert.True(container.SelectNextControl(foreign, forward: true, tabStopOnly: true, nested: false, wrap: false));
        Assert.Same(onlyCandidate, container.ActiveControl);

        Assert.True(container.SelectNextControl(onlyCandidate, forward: true, tabStopOnly: true, nested: false, wrap: true));
        Assert.Same(onlyCandidate, container.ActiveControl);

        onlyCandidate.TabStop = false;
        Assert.False(container.SelectNextControl(onlyCandidate, forward: true, tabStopOnly: true, nested: false, wrap: true));
        Assert.Same(onlyCandidate, container.ActiveControl);
        Assert.Equal(1, enters);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsFact]
    public void Control_SelectNextControl_WrapStopsWhenTraversalCannotRevisitNestedStart()
    {
        // An outer search starting inside a nested container cannot descend back into it if it is not a tab stop.
        using ContainerControl outer = new();
        ContainerControl inner = new() { TabStop = false };
        Control leaf = new();
        inner.Controls.Add(leaf);
        outer.Controls.Add(inner);
        outer.ActiveControl = leaf;

        Assert.False(outer.SelectNextControl(leaf, forward: true, tabStopOnly: true, nested: true, wrap: true));
        Assert.Same(inner, outer.ActiveControl);
        Assert.Same(leaf, inner.ActiveControl);
        Assert.False(outer.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Control_ExplicitSelection_UpdatesNestedActiveControlsAndRaisesOrderedEvents(bool useSelect)
    {
        // Directly selecting a non-tab-stop leaf enters its container first; leaving the branch reverses that order.
        using ContainerControl outer = new();
        ContainerControl inner = new();
        Control leaf = new() { TabStop = false };
        Control sibling = new();
        inner.Controls.Add(leaf);
        outer.Controls.AddRange([inner, sibling]);
        outer.ActiveControl = sibling;
        List<string> events = [];
        sibling.Leave += (_, _) => events.Add("sibling Leave");
        inner.Enter += (_, _) => events.Add("inner Enter");
        leaf.Enter += (_, _) => events.Add("leaf Enter");
        leaf.Leave += (_, _) => events.Add("leaf Leave");
        inner.Leave += (_, _) => events.Add("inner Leave");
        sibling.Enter += (_, _) => events.Add("sibling Enter");

        SelectLeaf();
        Assert.Same(inner, outer.ActiveControl);
        Assert.Same(leaf, inner.ActiveControl);
        Assert.Equal(["sibling Leave", "inner Enter", "leaf Enter"], events);

        events.Clear();
        SelectLeaf();
        Assert.Empty(events);

        outer.ActiveControl = sibling;
        Assert.Same(sibling, outer.ActiveControl);
        Assert.Null(inner.ActiveControl);
        Assert.Equal(["leaf Leave", "inner Leave", "sibling Enter"], events);
        Assert.False(outer.IsHandleCreated);

        void SelectLeaf()
        {
            if (useSelect)
            {
                leaf.Select();
            }
            else
            {
                outer.ActiveControl = leaf;
            }
        }
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Control_ProcessDialogKey_TabFromChildMovesManagedSelectionAndOrdersEnterLeave(bool forward)
    {
        // A child forwards Tab or Shift+Tab to its container, which moves selection in that direction without native focus.
        using ContainerControl container = new();
        DialogKeyControl first = new() { TabIndex = 0 };
        DialogKeyControl second = new() { TabIndex = 1 };
        container.Controls.AddRange([second, first]);
        DialogKeyControl start = forward ? first : second;
        DialogKeyControl target = forward ? second : first;
        container.ActiveControl = start;
        List<string> events = [];
        start.Leave += (_, _) => events.Add("start Leave");
        target.Enter += (_, _) => events.Add("target Enter");

        Keys originalLastKeyData = typeof(Control).TestAccessor.Dynamic.LastKeyData;
        try
        {
            Assert.True(start.ProcessDialogKey(forward ? Keys.Tab : Keys.Shift | Keys.Tab));
        }
        finally
        {
            // The container records the last dialog key in process-wide WinForms state.
            typeof(Control).TestAccessor.Dynamic.LastKeyData = originalLastKeyData;
        }

        Assert.Same(target, container.ActiveControl);
        Assert.Equal(["start Leave", "target Enter"], events);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsFact]
    public void Control_FocusMessages_RaiseOrderedNotificationsWithoutMovingNativeFocus()
    {
        // Dispatch focus notifications to two parked controls and check how their handlers order the managed events.
        using ContainerControl container = new();
        Control first = new();
        Control second = new();
        container.Controls.AddRange([first, second]);
        container.ActiveControl = first;
        nint firstHandle = first.Handle;
        nint secondHandle = second.Handle;
        List<string> events = [];
        first.LostFocus += (_, _) => events.Add("first LostFocus");
        first.Leave += (_, _) => events.Add("first Leave");
        second.Enter += (_, _) => events.Add("second Enter");
        second.GotFocus += (_, _) => events.Add("second GotFocus");

        PInvokeCore.SendMessage(first, PInvokeCore.WM_KILLFOCUS, (WPARAM)(nuint)secondHandle);
        Assert.Same(first, container.ActiveControl);
        Assert.Equal(["first LostFocus"], events);

        PInvokeCore.SendMessage(second, PInvokeCore.WM_SETFOCUS, (WPARAM)(nuint)firstHandle);
        Assert.Same(second, container.ActiveControl);
        Assert.Equal(["first LostFocus", "first Leave", "second Enter", "second GotFocus"], events);
        Assert.False(first.Focused);
        Assert.False(second.Focused);
    }

    [WinFormsFact]
    public void Control_Focus_ShownFormMovesNativeFocusThroughNestedContainerWithOrderedEvents()
    {
        // Real Focus() calls on a shown, non-activated form move native focus into and out of a nested container in event order.
        using NonActivatingForm host = new()
        {
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            Location = new(0, 0),
            Size = new(160, 120)
        };
        Control first = new();
        ContainerControl inner = new();
        Control leaf = new();
        inner.Controls.Add(leaf);
        host.Controls.AddRange([first, inner]);
        host.Show();
        Assert.True(first.CanFocus);
        Assert.True(leaf.CanFocus);

        // Positive baseline: focusing a direct child succeeds and makes it the form's active control.
        Assert.True(first.Focus());
        Assert.True(first.Focused);
        Assert.Same(first, host.ActiveControl);

        List<string> events = [];
        first.LostFocus += (_, _) => events.Add("first LostFocus");
        first.Leave += (_, _) => events.Add("first Leave");
        first.Enter += (_, _) => events.Add("first Enter");
        first.GotFocus += (_, _) => events.Add("first GotFocus");
        inner.Enter += (_, _) => events.Add("inner Enter");
        inner.Leave += (_, _) => events.Add("inner Leave");
        leaf.Enter += (_, _) => events.Add("leaf Enter");
        leaf.GotFocus += (_, _) => events.Add("leaf GotFocus");
        leaf.LostFocus += (_, _) => events.Add("leaf LostFocus");
        leaf.Leave += (_, _) => events.Add("leaf Leave");

        Assert.True(leaf.Focus());
        Assert.True(leaf.Focused);
        Assert.False(first.Focused);
        Assert.True(inner.ContainsFocus);
        Assert.Same(inner, host.ActiveControl);
        Assert.Same(leaf, inner.ActiveControl);
        Assert.Equal(["first LostFocus", "first Leave", "inner Enter", "leaf Enter", "leaf GotFocus"], events);

        events.Clear();
        Assert.True(first.Focus());
        Assert.True(first.Focused);
        Assert.False(inner.ContainsFocus);
        Assert.Same(first, host.ActiveControl);
        Assert.Null(inner.ActiveControl);
        Assert.Equal(["leaf LostFocus", "leaf Leave", "inner Leave", "first Enter", "first GotFocus"], events);
    }

    /// <summary>
    ///  Exposes dialog-key processing so a test can supply the complete key data.
    /// </summary>
    private sealed class DialogKeyControl : Control
    {
        public new bool ProcessDialogKey(Keys keyData) => base.ProcessDialogKey(keyData);
    }

    /// <summary>
    ///  Shows without activating, so only the test's own Focus() calls can activate the form.
    /// </summary>
    private sealed class NonActivatingForm : Form
    {
        protected override bool ShowWithoutActivation => true;
    }
}
