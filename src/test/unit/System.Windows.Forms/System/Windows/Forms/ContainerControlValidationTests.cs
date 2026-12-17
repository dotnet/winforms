// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the scope and outcomes of explicit container validation.
/// </summary>
public class ContainerControlValidationTests
{
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidateChildren_CombinedConstraints_ValidatesOnlyMatchingControls(bool immediateOnly)
    {
        // Require every flag, but traverse past a parent whose own TabStop disqualifies it.
        using ContainerControl container = new();
        using ContainerControl branch = new() { TabStop = false };
        using Control grandchild = new();
        using Control eligible = new();
        using Label nonselectable = new() { TabStop = true };
        using Control disabled = new() { Enabled = false };
        using Control hidden = new() { Visible = false };
        branch.Controls.Add(grandchild);
        container.Controls.AddRange([branch, eligible, nonselectable, disabled, hidden]);

        ValidationEvents events = new();
        events.Watch(branch, cancel: true);
        events.Watch(nonselectable, cancel: true);
        events.Watch(disabled, cancel: true);
        events.Watch(hidden, cancel: true);
        events.Watch(grandchild);
        events.Watch(eligible);

        ValidationConstraints constraints = ValidationConstraints.Selectable | ValidationConstraints.Enabled
            | ValidationConstraints.Visible | ValidationConstraints.TabStop;
        if (immediateOnly)
        {
            constraints |= ValidationConstraints.ImmediateChildren;
        }

        Assert.True(container.ValidateChildren(constraints));
        Control[] expected = immediateOnly ? [eligible] : [grandchild, eligible];
        events.AssertEvents(expected, expected);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(ValidationConstraints.Enabled)]
    [InlineData(ValidationConstraints.Visible)]
    public void ValidateChildren_InheritedConstraint_ExcludesDescendant(ValidationConstraints constraint)
    {
        // A locally enabled and visible child inherits its parent's disabled or hidden state.
        using ContainerControl container = new();
        using ContainerControl branch = new()
        {
            Enabled = constraint != ValidationConstraints.Enabled,
            Visible = constraint != ValidationConstraints.Visible
        };
        using Control grandchild = new();
        branch.Controls.Add(grandchild);
        container.Controls.Add(branch);

        ValidationEvents events = new();
        events.Watch(branch);
        events.Watch(grandchild, cancel: true);

        Assert.True(container.ValidateChildren(constraint));
        events.AssertEvents([], []);

        Assert.False(container.ValidateChildren(ValidationConstraints.None));
        events.AssertEvents([grandchild, branch], [branch]);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(null)]
    [InlineData(ValidationConstraints.None)]
    [InlineData(ValidationConstraints.ImmediateChildren)]
    public void ValidateChildren_CancellingGrandchild_ReportsFailureOnlyWhenVisited(ValidationConstraints? constraints)
    {
        // A descendant can fail bulk validation without preventing its parent or a later sibling from validating.
        using ContainerControl container = new();
        using ContainerControl branch = new();
        using Control grandchild = new();
        using Control sibling = new();
        branch.Controls.Add(grandchild);
        container.Controls.AddRange([branch, sibling]);

        ValidationEvents events = new();
        events.Watch(grandchild, cancel: true);
        events.Watch(branch);
        events.Watch(sibling);

        bool result = constraints is { } flags ? container.ValidateChildren(flags) : container.ValidateChildren();

        bool immediateOnly = constraints == ValidationConstraints.ImmediateChildren;
        Assert.Equal(immediateOnly, result);
        events.AssertOrder(immediateOnly
            ? [(branch, nameof(Control.Validating)), (branch, nameof(Control.Validated)),
                (sibling, nameof(Control.Validating)), (sibling, nameof(Control.Validated))]
            : [(grandchild, nameof(Control.Validating)),
                (branch, nameof(Control.Validating)), (branch, nameof(Control.Validated)),
                (sibling, nameof(Control.Validating)), (sibling, nameof(Control.Validated))]);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData((ValidationConstraints)0x20 | ValidationConstraints.Selectable)]
    [InlineData((ValidationConstraints)int.MinValue | ValidationConstraints.ImmediateChildren)]
    public void ValidateChildren_UnknownBitWithKnownFlags_ThrowsBeforeValidatingChildren(ValidationConstraints constraints)
    {
        // A known flag must not make an otherwise invalid mask validate a populated container.
        using ContainerControl container = new();
        using Control child = new();
        container.Controls.Add(child);

        ValidationEvents events = new();
        events.Watch(child);

        Assert.Throws<InvalidEnumArgumentException>("validationConstraints", () => container.ValidateChildren(constraints));
        events.AssertEvents([], []);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidateChildren_HandlerThrows_PropagatesException(bool throwFromValidated)
    {
        // Bulk validation propagates exceptions from either event rather than treating them as cancellations.
        using ContainerControl container = new();
        using Control child = new();
        container.Controls.Add(child);
        InvalidOperationException exception = new();

        ValidationEvents events = new();
        events.Watch(child);
        if (throwFromValidated)
        {
            child.Validated += (_, _) => throw exception;
        }
        else
        {
            child.Validating += (_, _) => throw exception;
        }

        Assert.Same(exception, Assert.Throws<InvalidOperationException>(() => container.ValidateChildren()));
        events.AssertEvents([child], throwFromValidated ? [child] : []);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_NoActiveControl_ReturnsTrueWithoutValidatingChildren(bool checkAutoValidate)
    {
        // Explicit validation does not fall back to a bulk scan when there is no active control.
        using ContainerControl container = new() { AutoValidate = AutoValidate.EnablePreventFocusChange };
        using Control child = new();
        container.Controls.Add(child);

        ValidationEvents events = new();
        events.Watch(child, cancel: true);

        Assert.True(container.Validate(checkAutoValidate));
        events.AssertEvents([], []);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(AutoValidate.Disable, true, false, false)]
    [InlineData(AutoValidate.Disable, false, false, false)]
    [InlineData(AutoValidate.EnableAllowFocusChange, true, false, false)]
    [InlineData(AutoValidate.EnableAllowFocusChange, true, true, false)]
    [InlineData(AutoValidate.EnableAllowFocusChange, true, false, true)]
    public void Validate_ActivePath_HonorsAutoValidateAndStopsOnCancellation(
        AutoValidate autoValidate,
        bool checkAutoValidate,
        bool cancelChild,
        bool cancelParent)
    {
        // Validate follows the active child's ancestor path, not its siblings or the container itself.
        using ContainerControl container = new() { AutoValidate = autoValidate };
        Control parent = new();
        Control child = new();
        Control sibling = new();
        parent.Controls.Add(child);
        container.Controls.AddRange([parent, sibling]);
        container.ActiveControl = child;
        Assert.Same(child, container.ActiveControl);
        Assert.False(container.IsHandleCreated);

        ValidationEvents events = new();
        events.Watch(container);
        events.Watch(child, cancelChild);
        events.Watch(parent, cancelParent);
        events.Watch(sibling);

        bool skipped = checkAutoValidate && autoValidate == AutoValidate.Disable;
        Assert.Equal(skipped || !(cancelChild || cancelParent), container.Validate(checkAutoValidate));
        if (skipped)
        {
            events.AssertEvents([], []);
        }
        else if (cancelChild)
        {
            events.AssertEvents([child], []);
        }
        else
        {
            events.AssertEvents([child, parent], cancelParent ? [child] : [child, parent]);
        }

        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_NestedActiveControl_PropagatesValidationResult(bool cancel)
    {
        // The outer call validates the active descendant first and stops before its container if it cancels.
        using ContainerControl container = new() { AutoValidate = AutoValidate.EnableAllowFocusChange };
        ContainerControl branch = new();
        Control child = new();
        branch.Controls.Add(child);
        container.Controls.Add(branch);
        container.ActiveControl = branch;
        branch.ActiveControl = child;
        Assert.Same(branch, container.ActiveControl);
        Assert.Same(child, branch.ActiveControl);
        Assert.False(container.IsHandleCreated);

        ValidationEvents events = new();
        events.Watch(branch);
        events.Watch(child, cancel);

        Assert.Equal(!cancel, container.Validate(checkAutoValidate: true));
        events.AssertOrder(cancel
            ? [(child, nameof(Control.Validating))]
            : [(child, nameof(Control.Validating)), (child, nameof(Control.Validated)),
                (branch, nameof(Control.Validating)), (branch, nameof(Control.Validated))]);
        Assert.False(container.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_NestedAutoValidateDisabled_ForwardsCheckToActiveContainer(bool checkAutoValidate)
    {
        // The outer call can check or force validation of the child in an auto-validation-disabled branch.
        using ContainerControl container = new() { AutoValidate = AutoValidate.EnableAllowFocusChange };
        ContainerControl branch = new() { AutoValidate = AutoValidate.Disable };
        Control child = new();
        branch.Controls.Add(child);
        container.Controls.Add(branch);
        container.ActiveControl = branch;
        branch.ActiveControl = child;

        ValidationEvents events = new();
        events.Watch(branch);
        events.Watch(child);

        Assert.True(container.Validate(checkAutoValidate));
        Control[] expected = checkAutoValidate ? [branch] : [child, branch];
        events.AssertEvents(expected, expected);
        Assert.False(container.IsHandleCreated);
    }

    /// <summary>
    ///  Records which controls received each validation event.
    /// </summary>
    private sealed class ValidationEvents
    {
        private readonly List<(Control Control, string EventName)> _events = [];

        public void Watch(Control control, bool cancel = false)
        {
            control.Validating += (_, e) =>
            {
                _events.Add((control, nameof(Control.Validating)));
                e.Cancel = cancel;
            };
            control.Validated += (_, _) => _events.Add((control, nameof(Control.Validated)));
        }

        public void AssertEvents(Control[] validating, Control[] validated)
        {
            Assert.Equal<Control>(validating, ControlsForEvent(nameof(Control.Validating)));
            Assert.Equal<Control>(validated, ControlsForEvent(nameof(Control.Validated)));
        }

        public void AssertOrder((Control Control, string EventName)[] expected)
            => Assert.Equal<(Control Control, string EventName)>(expected, _events);

        private IEnumerable<Control> ControlsForEvent(string eventName)
            => _events.Where(e => e.EventName == eventName).Select(e => e.Control);
    }
}
