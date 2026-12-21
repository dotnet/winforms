// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests implicit and explicit validation along managed focus transitions.
/// </summary>
public class FocusTransitionValidationTests
{
    [WinFormsTheory]
    [InlineData(AutoValidate.EnablePreventFocusChange, false, false)]
    [InlineData(AutoValidate.EnablePreventFocusChange, false, true)]
    [InlineData(AutoValidate.EnableAllowFocusChange, false, false)]
    [InlineData(AutoValidate.EnableAllowFocusChange, false, true)]
    [InlineData(AutoValidate.Disable, false, true)]
    [InlineData(AutoValidate.EnablePreventFocusChange, true, true)]
    [InlineData(AutoValidate.EnableAllowFocusChange, true, true)]
    [InlineData(AutoValidate.Disable, true, true)]
    public void SelectNextControl_ValidationModeDeterminesWhetherSelectionMoves(
        AutoValidate mode,
        bool inherit,
        bool cancel)
    {
        // Selecting the next control applies the source's effective validation mode before entering the destination.
        using ContainerControl outer = new()
        {
            AutoValidate = inherit ? mode : AutoValidate.EnablePreventFocusChange
        };
        ContainerControl inner = new() { AutoValidate = inherit ? AutoValidate.Inherit : mode };
        Control source = new() { TabIndex = 0 };
        Control destination = new() { TabIndex = 1 };
        inner.Controls.AddRange([source, destination]);
        outer.Controls.Add(inner);
        inner.ActiveControl = source;
        Assert.Same(source, inner.ActiveControl);
        Assert.Same(inner, outer.ActiveControl);

        List<string> events = [];
        WatchTransition(source, "source", events, cancel);
        WatchTransition(destination, "destination", events);

        Assert.True(inner.SelectNextControl(source, forward: true, tabStopOnly: true, nested: false, wrap: false));

        bool blocked = cancel && mode == AutoValidate.EnablePreventFocusChange;
        Assert.Same(blocked ? source : destination, inner.ActiveControl);
        Assert.Same(inner, outer.ActiveControl);
        string[] expected = (mode, cancel) switch
        {
            (AutoValidate.Disable, _) => ["source Leave", "destination Enter"],
            (AutoValidate.EnablePreventFocusChange, true) => ["source Leave", "source Validating", "source Enter"],
            (_, true) => ["source Leave", "source Validating", "destination Enter"],
            _ => ["source Leave", "source Validating", "source Validated", "destination Enter"]
        };
        Assert.Equal(expected, events);
        Assert.False(outer.IsHandleCreated);
        Assert.False(inner.IsHandleCreated);
        Assert.False(source.IsHandleCreated);
        Assert.False(destination.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(AutoValidate.EnableAllowFocusChange, false, false)]
    [InlineData(AutoValidate.EnableAllowFocusChange, true, false)]
    [InlineData(AutoValidate.EnableAllowFocusChange, false, true)]
    [InlineData(AutoValidate.EnablePreventFocusChange, true, false)]
    public void ActiveControl_LeavingNestedContainer_ValidatesFromLeafOutward(
        AutoValidate sourceMode,
        bool cancelLeaf,
        bool cancelBranch)
    {
        // Leaving a nested branch validates from the leaf outward and uses the source's policy on cancellation.
        using Form form = new()
        {
            AutoValidate = sourceMode == AutoValidate.EnableAllowFocusChange
                ? AutoValidate.EnablePreventFocusChange
                : AutoValidate.EnableAllowFocusChange
        };
        ContainerControl branch = new() { AutoValidate = sourceMode };
        Control leaf = new();
        Control destination = new();
        branch.Controls.Add(leaf);
        form.Controls.AddRange([branch, destination]);
        form.ActiveControl = leaf;
        Assert.Same(branch, form.ActiveControl);
        Assert.Same(leaf, branch.ActiveControl);

        List<string> events = [];
        WatchTransition(form, "form", events);
        WatchTransition(branch, "branch", events, cancelBranch);
        WatchTransition(leaf, "leaf", events, cancelLeaf);
        WatchTransition(destination, "destination", events);

        form.ActiveControl = destination;

        bool blocked = sourceMode == AutoValidate.EnablePreventFocusChange;
        Assert.Same(blocked ? branch : destination, form.ActiveControl);
        Assert.Same(blocked ? leaf : null, branch.ActiveControl);
        string[] expected = (blocked, cancelLeaf, cancelBranch) switch
        {
            (true, _, _) => ["leaf Leave", "branch Leave", "leaf Validating", "branch Enter", "leaf Enter"],
            (_, true, _) => ["leaf Leave", "branch Leave", "leaf Validating", "destination Enter"],
            (_, _, true) => ["leaf Leave", "branch Leave", "leaf Validating", "leaf Validated",
                "branch Validating", "destination Enter"],
            _ => ["leaf Leave", "branch Leave", "leaf Validating", "leaf Validated",
                "branch Validating", "branch Validated", "destination Enter"]
        };
        Assert.Equal(expected, events);
        Assert.False(form.IsHandleCreated);
        Assert.False(branch.IsHandleCreated);
        Assert.False(leaf.IsHandleCreated);
        Assert.False(destination.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Select_DestinationDoesNotCauseValidation_LeavesOriginalControlPending(bool validateExplicitly)
    {
        // Entering a nonvalidating control defers validation of the original control rather than dropping it.
        using ContainerControl container = new() { AutoValidate = AutoValidate.EnablePreventFocusChange };
        Control source = new();
        Control bypass = new() { CausesValidation = false };
        Control destination = new();
        container.Controls.AddRange([source, bypass, destination]);
        source.Select();
        Assert.Same(source, container.ActiveControl);

        List<string> events = [];
        WatchTransition(source, "source", events);
        WatchTransition(bypass, "bypass", events);
        WatchTransition(destination, "destination", events);

        bypass.Select();

        Assert.Same(bypass, container.ActiveControl);
        Assert.Equal(["source Leave", "bypass Enter"], events);
        events.Clear();

        if (validateExplicitly)
        {
            Assert.True(container.Validate());
            Assert.Equal(["source Validating", "source Validated"], events);
            Assert.Same(bypass, container.ActiveControl);
            events.Clear();
        }

        destination.Select();

        Assert.Same(destination, container.ActiveControl);
        Assert.Equal(validateExplicitly
            ? ["bypass Leave", "destination Enter"]
            : ["bypass Leave", "source Validating", "source Validated", "destination Enter"], events);
        Assert.False(container.IsHandleCreated);
        Assert.False(source.IsHandleCreated);
        Assert.False(bypass.IsHandleCreated);
        Assert.False(destination.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitValidation_AfterSelectionWithAutoValidateDisabled_DistinguishesActiveControlFromChildren(bool cancel)
    {
        // Forced validation checks the current selection; bulk validation also checks inactive eligible children.
        using ContainerControl container = new() { AutoValidate = AutoValidate.Disable };
        Control inactive = new();
        Control bypass = new() { CausesValidation = false };
        Control active = new();
        container.Controls.AddRange([inactive, bypass, active]);
        container.ActiveControl = inactive;

        List<string> events = [];
        WatchTransition(inactive, "inactive", events);
        WatchTransition(bypass, "bypass", events);
        WatchTransition(active, "active", events, cancel);

        container.ActiveControl = active;
        Assert.Same(active, container.ActiveControl);
        Assert.Equal(["inactive Leave", "active Enter"], events);
        events.Clear();

        Assert.Equal(!cancel, container.Validate());
        Assert.Equal(cancel ? ["active Validating"] : ["active Validating", "active Validated"], events);
        Assert.Same(active, container.ActiveControl);
        events.Clear();

        Assert.True(container.Validate(checkAutoValidate: true));
        Assert.Empty(events);

        Assert.Equal(!cancel, container.ValidateChildren());
        Assert.Equal(cancel
            ? ["inactive Validating", "inactive Validated", "active Validating"]
            : ["inactive Validating", "inactive Validated", "active Validating", "active Validated"], events);
        Assert.Same(active, container.ActiveControl);
        Assert.False(container.IsHandleCreated);
        Assert.False(inactive.IsHandleCreated);
        Assert.False(bypass.IsHandleCreated);
        Assert.False(active.IsHandleCreated);
    }

    private static void WatchTransition(Control control, string name, List<string> events, bool cancel = false)
    {
        control.Leave += (_, _) => events.Add($"{name} Leave");
        control.Validating += (_, e) =>
        {
            events.Add($"{name} Validating");
            e.Cancel = cancel;
        };
        control.Validated += (_, _) => events.Add($"{name} Validated");
        control.Enter += (_, _) => events.Add($"{name} Enter");
    }
}
