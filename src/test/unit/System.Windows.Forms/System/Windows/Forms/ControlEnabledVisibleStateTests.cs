// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests how effective <see cref="Control.Enabled"/> and <see cref="Control.Visible"/> states resolve
///  through multi-level control hierarchies, including native window state and focus refusal.
/// </summary>
public class ControlEnabledVisibleStateTests
{
    /// <summary>
    ///  Identifies which control in a hierarchy carries a disabled or hidden local state.
    /// </summary>
    public enum StateOwner
    {
        Target,
        Parent,
        Grandparent
    }

    // Scenario: disabling a root makes every locally enabled descendant report disabled and receive a change
    // notification, and enabling the root restores them; a descendant disabled locally keeps its own value,
    // still receives the parent callback, but never raises EnabledChanged.
    [WinFormsFact]
    public void Control_Enabled_DisableAncestor_DescendantsResolveFromAncestorsAndKeepLocalValues()
    {
        using Control root = new();
        using StateTrackingControl middle = new();
        using StateTrackingControl leaf = new();
        using StateTrackingControl disabledLeaf = new() { Enabled = false };
        root.Controls.Add(middle);
        middle.Controls.Add(leaf);
        middle.Controls.Add(disabledLeaf);

        int middleCallCount = 0;
        int leafCallCount = 0;
        int disabledLeafCallCount = 0;
        middle.EnabledChanged += (sender, e) => middleCallCount++;
        leaf.EnabledChanged += (sender, e) => leafCallCount++;
        disabledLeaf.EnabledChanged += (sender, e) => disabledLeafCallCount++;

        root.Enabled = false;
        Assert.False(middle.Enabled);
        Assert.False(leaf.Enabled);
        Assert.False(disabledLeaf.Enabled);
        Assert.Equal(1, middleCallCount);
        Assert.Equal(1, leafCallCount);
        Assert.Equal(0, disabledLeafCallCount);
        Assert.Equal(1, middle.ParentEnabledChangedCallCount);
        Assert.Equal(1, leaf.ParentEnabledChangedCallCount);
        Assert.Equal(1, disabledLeaf.ParentEnabledChangedCallCount);

        // Only the locally disabled descendant has a non-default local value.
        Assert.False(ShouldSerialize(middle, nameof(Control.Enabled)));
        Assert.False(ShouldSerialize(leaf, nameof(Control.Enabled)));
        Assert.True(ShouldSerialize(disabledLeaf, nameof(Control.Enabled)));

        root.Enabled = true;
        Assert.True(middle.Enabled);
        Assert.True(leaf.Enabled);
        Assert.False(disabledLeaf.Enabled);
        Assert.Equal(2, middleCallCount);
        Assert.Equal(2, leafCallCount);
        Assert.Equal(0, disabledLeafCallCount);
        Assert.Equal(2, middle.ParentEnabledChangedCallCount);
        Assert.Equal(2, leaf.ParentEnabledChangedCallCount);
        Assert.Equal(2, disabledLeaf.ParentEnabledChangedCallCount);

        Assert.False(root.IsHandleCreated);
        Assert.False(middle.IsHandleCreated);
        Assert.False(leaf.IsHandleCreated);
        Assert.False(disabledLeaf.IsHandleCreated);
    }

    // Scenario: disabling a descendant while its grandparent is already disabled does not change its effective
    // state or raise a notification, and the local value survives when the grandparent is enabled again.
    [WinFormsFact]
    public void Control_Enabled_SetLocalFalseWhileAncestorDisabled_PersistsAfterAncestorEnabled()
    {
        using Control root = new();
        using Control middle = new();
        using Control leaf = new();
        root.Controls.Add(middle);
        middle.Controls.Add(leaf);
        root.Enabled = false;

        int leafCallCount = 0;
        leaf.EnabledChanged += (sender, e) => leafCallCount++;

        leaf.Enabled = false;
        Assert.False(leaf.Enabled);
        Assert.Equal(0, leafCallCount);
        Assert.True(ShouldSerialize(leaf, nameof(Control.Enabled)));

        root.Enabled = true;
        Assert.True(middle.Enabled);
        Assert.False(leaf.Enabled);
        Assert.Equal(0, leafCallCount);

        leaf.Enabled = true;
        Assert.True(leaf.Enabled);
        Assert.Equal(1, leafCallCount);
        Assert.False(ShouldSerialize(leaf, nameof(Control.Enabled)));
    }

    // Scenario: once handles exist, each EnabledChanged callback and each completed parent-enabled callback
    // observes a native enabled state that already matches the effective value, descendants created under a
    // disabled ancestor start natively disabled, and a locally disabled descendant stays natively disabled after
    // its ancestor is enabled.
    [WinFormsFact]
    public void Control_Enabled_ToggleAncestorWithHandles_NativeStateMatchesCallbacks()
    {
        using Control root = new();
        using StateTrackingControl middle = new();
        using StateTrackingControl leaf = new();
        using StateTrackingControl disabledLeaf = new() { Enabled = false };
        root.Controls.Add(middle);
        middle.Controls.Add(leaf);
        middle.Controls.Add(disabledLeaf);
        CreateHandles(root, middle, leaf, disabledLeaf);
        Assert.True(IsNativelyEnabled(root));
        Assert.True(IsNativelyEnabled(middle));
        Assert.True(IsNativelyEnabled(leaf));
        Assert.False(IsNativelyEnabled(disabledLeaf));

        List<(Control, bool, bool)> observed = [];
        EventHandler recordState = (sender, e) =>
        {
            Control control = (Control)sender!;
            observed.Add((control, control.Enabled, IsNativelyEnabled(control)));
        };

        middle.EnabledChanged += recordState;
        leaf.EnabledChanged += recordState;
        disabledLeaf.EnabledChanged += recordState;

        root.Enabled = false;
        (Control, bool, bool)[] expectedOnDisable = [(middle, false, false), (leaf, false, false)];
        Assert.Equal(expectedOnDisable, observed);
        Assert.Equal<(bool, bool?)>([(false, false)], middle.ParentEnabledChangedStates);
        Assert.Equal<(bool, bool?)>([(false, false)], leaf.ParentEnabledChangedStates);
        Assert.Equal<(bool, bool?)>([(false, false)], disabledLeaf.ParentEnabledChangedStates);
        Assert.False(IsNativelyEnabled(root));
        Assert.False(IsNativelyEnabled(middle));
        Assert.False(IsNativelyEnabled(leaf));
        Assert.False(IsNativelyEnabled(disabledLeaf));

        // A handle created while an ancestor is disabled starts natively disabled.
        using Control lateLeaf = new();
        middle.Controls.Add(lateLeaf);
        CreateHandles(lateLeaf);
        Assert.False(lateLeaf.Enabled);
        Assert.False(IsNativelyEnabled(lateLeaf));
        lateLeaf.EnabledChanged += recordState;

        observed.Clear();
        root.Enabled = true;
        (Control, bool, bool)[] expectedOnEnable = [(middle, true, true), (leaf, true, true), (lateLeaf, true, true)];
        Assert.Equal(expectedOnEnable, observed);
        Assert.Equal<(bool, bool?)>([(false, false), (true, true)], middle.ParentEnabledChangedStates);
        Assert.Equal<(bool, bool?)>([(false, false), (true, true)], leaf.ParentEnabledChangedStates);
        Assert.Equal<(bool, bool?)>([(false, false), (false, false)], disabledLeaf.ParentEnabledChangedStates);
        Assert.True(IsNativelyEnabled(root));
        Assert.True(IsNativelyEnabled(middle));
        Assert.True(IsNativelyEnabled(leaf));
        Assert.True(IsNativelyEnabled(lateLeaf));
        Assert.False(disabledLeaf.Enabled);
        Assert.False(IsNativelyEnabled(disabledLeaf));
    }

    // Scenario: hiding a root with handles hides descendants without notifying them and leaves their native
    // WS_VISIBLE styles intact; showing the root notifies only locally visible descendants, and every callback
    // observes native visibility that matches the effective value, while a locally hidden descendant stays hidden.
    [WinFormsFact]
    public void Control_Visible_ToggleAncestorWithHandles_DescendantsKeepLocalAndNativeState()
    {
        using Control root = new();
        using StateTrackingControl middle = new() { NativeVisibilityRoot = root };
        using StateTrackingControl leaf = new() { NativeVisibilityRoot = root };
        using StateTrackingControl hiddenLeaf = new() { Visible = false, NativeVisibilityRoot = root };
        root.Controls.Add(middle);
        middle.Controls.Add(leaf);
        middle.Controls.Add(hiddenLeaf);
        CreateHandles(root, middle, leaf, hiddenLeaf);
        Assert.True(HasVisibleStyle(root));
        Assert.True(HasVisibleStyle(middle));
        Assert.True(HasVisibleStyle(leaf));
        Assert.False(HasVisibleStyle(hiddenLeaf));

        List<(Control, bool, bool)> observed = [];
        EventHandler recordState = (sender, e) =>
        {
            Control control = (Control)sender!;
            observed.Add((control, control.Visible, IsNativelyVisibleWithin(control, root)));
        };

        middle.VisibleChanged += recordState;
        leaf.VisibleChanged += recordState;
        hiddenLeaf.VisibleChanged += recordState;

        root.Visible = false;
        Assert.False(middle.Visible);
        Assert.False(leaf.Visible);
        Assert.False(hiddenLeaf.Visible);
        Assert.Empty(observed);
        Assert.Equal(0, middle.ParentVisibleChangedCallCount);
        Assert.Equal(0, leaf.ParentVisibleChangedCallCount);
        Assert.Equal(0, hiddenLeaf.ParentVisibleChangedCallCount);
        Assert.False(HasVisibleStyle(root));
        Assert.True(HasVisibleStyle(middle));
        Assert.True(HasVisibleStyle(leaf));
        Assert.False(HasVisibleStyle(hiddenLeaf));
        Assert.False(ShouldSerialize(middle, nameof(Control.Visible)));
        Assert.False(ShouldSerialize(leaf, nameof(Control.Visible)));
        Assert.True(ShouldSerialize(hiddenLeaf, nameof(Control.Visible)));

        root.Visible = true;
        (Control, bool, bool)[] expectedOnShow = [(middle, true, true), (leaf, true, true)];
        Assert.Equal(expectedOnShow, observed);
        Assert.Equal<(bool, bool?)>([(true, true)], middle.ParentVisibleChangedStates);
        Assert.Equal<(bool, bool?)>([(true, true)], leaf.ParentVisibleChangedStates);
        Assert.Empty(hiddenLeaf.ParentVisibleChangedStates);
        Assert.True(HasVisibleStyle(root));
        Assert.False(hiddenLeaf.Visible);
        Assert.False(HasVisibleStyle(hiddenLeaf));
        Assert.False(IsNativelyVisibleWithin(hiddenLeaf, root));
    }

    // Scenario: changing a created child's local visibility while its parent is hidden updates the child's
    // native WS_VISIBLE style without making it effectively visible; showing the parent then makes the child
    // visible and notifies it only when the new local value is visible.
    [WinFormsTheory]
    [BoolData]
    public void Control_Visible_SetLocalWhileAncestorHiddenWithHandles_AppliesWhenAncestorShown(bool childInitiallyVisible)
    {
        using Control parent = new();
        using Control child = new() { Visible = childInitiallyVisible };
        parent.Controls.Add(child);
        CreateHandles(parent, child);
        parent.Visible = false;
        Assert.False(child.Visible);
        Assert.Equal(childInitiallyVisible, HasVisibleStyle(child));

        bool newValue = !childInitiallyVisible;
        child.Visible = newValue;
        Assert.False(child.Visible);
        Assert.Equal(newValue, HasVisibleStyle(child));
        Assert.Equal(!newValue, ShouldSerialize(child, nameof(Control.Visible)));

        List<(bool, bool)> observed = [];
        child.VisibleChanged += (sender, e) => observed.Add((child.Visible, IsNativelyVisibleWithin(child, parent)));

        parent.Visible = true;
        Assert.Equal(newValue, child.Visible);
        Assert.Equal(newValue, IsNativelyVisibleWithin(child, parent));
        (bool, bool)[] expectedOnShow = newValue ? [(true, true)] : [];
        Assert.Equal(expectedOnShow, observed);
    }

    // Scenario: a selectable descendant that is disabled or hidden, either locally or through its parent or
    // grandparent, stops being selectable and loses the native enabled or visible state that focus requires, while
    // an enabled, visible sibling in the same container stays selectable. Calling Focus() and Select() on the
    // descendant must leave it and its container without focus.
    [WinFormsTheory]
    [InlineData(StateOwner.Target, false)]
    [InlineData(StateOwner.Target, true)]
    [InlineData(StateOwner.Parent, false)]
    [InlineData(StateOwner.Parent, true)]
    [InlineData(StateOwner.Grandparent, false)]
    [InlineData(StateOwner.Grandparent, true)]
    public void Control_FocusAndSelect_DisabledOrHiddenDescendant_DoesNotAcquireFocus(StateOwner owner, bool hide)
    {
        using ContainerControl container = new();
        using Panel grandparent = new();
        using Panel parent = new();
        using Button target = new();
        using Button sibling = new();
        container.Controls.Add(grandparent);
        container.Controls.Add(sibling);
        grandparent.Controls.Add(parent);
        parent.Controls.Add(target);
        CreateHandles(container, grandparent, parent, target, sibling);

        // Baseline: before any state change the target is selectable, natively enabled, and natively visible
        // within the test tree.
        Assert.True(target.CanSelect);
        Assert.True(IsNativelyEnabled(target));
        Assert.True(IsNativelyVisibleWithin(target, container));

        // The test tree lives under the hidden parking window, so no control in it can take native focus,
        // even an enabled, visible one. CanFocus and Focus() are refused here independently of the state under
        // test; the native enabled and visible inputs to CanFocus are asserted directly below instead.
        Assert.False(sibling.CanFocus);
        Assert.False(sibling.Focus());

        Control stateOwner = owner switch
        {
            StateOwner.Target => target,
            StateOwner.Parent => parent,
            _ => grandparent
        };

        if (hide)
        {
            stateOwner.Visible = false;
            Assert.False(target.Visible);
            Assert.True(target.Enabled);
            Assert.True(IsNativelyEnabled(target));

            // Only a locally hidden target clears its own native style; an ancestor hides it natively.
            Assert.Equal(owner != StateOwner.Target, HasVisibleStyle(target));
            Assert.False(IsNativelyVisibleWithin(target, container));
        }
        else
        {
            stateOwner.Enabled = false;
            Assert.False(target.Enabled);
            Assert.True(target.Visible);
            Assert.False(IsNativelyEnabled(target));
            Assert.True(IsNativelyVisibleWithin(target, container));
        }

        Assert.True(sibling.CanSelect);
        Assert.False(target.CanSelect);
        Assert.False(target.CanFocus);

        Assert.False(target.Focus());
        Assert.False(target.Focused);
        Assert.False(target.ContainsFocus);
        Assert.False(container.ContainsFocus);

        // Select() still routes through the container's active-control logic; it must not move focus.
        target.Select();
        Assert.False(target.CanSelect);
        Assert.False(target.Focused);
        Assert.False(target.ContainsFocus);
        Assert.False(container.ContainsFocus);
    }

    // Creates handles from the root down so each child window is natively parented to its control parent.
    private static void CreateHandles(params Control[] controls)
    {
        foreach (Control control in controls)
        {
            Assert.NotEqual(IntPtr.Zero, control.Handle);
            if (control.Parent is { } parent)
            {
                Assert.Equal(parent.HWND, PInvoke.GetParent(control));
            }
        }
    }

    private static bool HasVisibleStyle(Control control) => HasVisibleStyle(ExistingHwnd(control));

    private static bool HasVisibleStyle(HWND hwnd)
        => ((WINDOW_STYLE)PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE)
            & WINDOW_STYLE.WS_VISIBLE) != 0;

    private static bool IsNativelyEnabled(Control control) => PInvoke.IsWindowEnabled(ExistingHwnd(control));

    // Reads the control's current native window without creating one, so a lost handle fails the test instead
    // of being silently replaced by a new window whose initial state could match the expectation.
    private static HWND ExistingHwnd(Control control)
    {
        Assert.True(control.IsHandleCreated);

        return control.HWNDInternal;
    }

    // Parentless test roots live under the hidden parking window, so native visibility is evaluated by walking
    // the native parent chain to the test root, which must be reached, and requiring WS_VISIBLE on every window
    // along the way, including the root.
    private static bool IsNativelyVisibleWithin(Control control, Control root)
    {
        HWND rootHwnd = ExistingHwnd(root);
        bool visible = true;
        for (HWND current = ExistingHwnd(control); !current.IsNull; current = PInvoke.GetParent(current))
        {
            visible &= HasVisibleStyle(current);
            if (current == rootHwnd)
            {
                return visible;
            }
        }

        Assert.Fail("The native window is not parented under the test root.");

        return false;
    }

    private static bool ShouldSerialize(Control control, string propertyName)
        => TypeDescriptor.GetProperties(control)[propertyName]!.ShouldSerializeValue(control);

    /// <summary>
    ///  Records the parent-state callbacks a control receives from its ancestors, together with the managed and
    ///  native state observed after the base implementation has run.
    /// </summary>
    /// <remarks>
    ///  <para>
    ///   The native value is <see langword="null"/> when the control has no handle, or when no
    ///   <see cref="NativeVisibilityRoot"/> is set for visibility snapshots.
    ///  </para>
    /// </remarks>
    private sealed class StateTrackingControl : Control
    {
        public Control? NativeVisibilityRoot { get; init; }

        public List<(bool Enabled, bool? NativeEnabled)> ParentEnabledChangedStates { get; } = [];

        public List<(bool Visible, bool? NativeVisible)> ParentVisibleChangedStates { get; } = [];

        public int ParentEnabledChangedCallCount => ParentEnabledChangedStates.Count;

        public int ParentVisibleChangedCallCount => ParentVisibleChangedStates.Count;

        protected override void OnParentEnabledChanged(EventArgs e)
        {
            // The base call synchronizes the native window, so sample state only after it returns.
            base.OnParentEnabledChanged(e);
            ParentEnabledChangedStates.Add((Enabled, IsHandleCreated ? (bool?)IsNativelyEnabled(this) : null));
        }

        protected override void OnParentVisibleChanged(EventArgs e)
        {
            base.OnParentVisibleChanged(e);
            bool? nativeVisible = IsHandleCreated && NativeVisibilityRoot is { } root
                ? IsNativelyVisibleWithin(this, root)
                : null;
            ParentVisibleChangedStates.Add((Visible, nativeVisible));
        }
    }
}
