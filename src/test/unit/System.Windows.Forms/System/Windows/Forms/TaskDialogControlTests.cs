// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

public class TaskDialogControlTests
{
    public enum ControlKind
    {
        Button,
        CommandLinkButton,
        RadioButton,
        VerificationCheckBox,
        Expander,
        Footnote,
        ProgressBar
    }

    // Scenario: Every supported task dialog control starts with no Tag and no bound page, keeps the exact
    // application object assigned to Tag before, while and after its page is bound for display, does not share
    // that data with other instances (including a sibling bound to the same page), and reports its page only for
    // the lifetime of that binding.
    [WinFormsTheory]
    [InlineData(ControlKind.Button)]
    [InlineData(ControlKind.CommandLinkButton)]
    [InlineData(ControlKind.RadioButton)]
    [InlineData(ControlKind.VerificationCheckBox)]
    [InlineData(ControlKind.Expander)]
    [InlineData(ControlKind.Footnote)]
    [InlineData(ControlKind.ProgressBar)]
    public void TaskDialogControl_Tag_RetainsApplicationDataAcrossBinding(ControlKind kind)
    {
        TaskDialogPage page = new();
        TaskDialogControl control = AttachControl(page, CreateControl(kind));
        TaskDialogControl other = CreateControl(kind);
        TaskDialogButton sibling = kind == ControlKind.CommandLinkButton
            ? new TaskDialogCommandLinkButton("Sibling")
            : new TaskDialogButton("Sibling");
        page.Buttons.Add(sibling);

        Assert.Null(control.Tag);
        Assert.Null(control.BoundPage);
        Assert.Null(other.Tag);

        object unboundData = new();
        object siblingData = new();
        control.Tag = unboundData;
        sibling.Tag = siblingData;
        Assert.Same(unboundData, control.Tag);
        Assert.Null(other.Tag);

        TaskDialog dialog = CreateDialog();
        object boundData = new();
        page.Validate();
        Bind(page, dialog);
        try
        {
            Assert.Same(dialog, page.BoundDialog);
            Assert.Same(page, control.BoundPage);
            Assert.Same(unboundData, control.Tag);

            Assert.Same(page, sibling.BoundPage);

            control.Tag = boundData;
            Assert.Same(boundData, control.Tag);
            Assert.Same(siblingData, sibling.Tag);
            Assert.Same(page, control.BoundPage);
            Assert.Null(other.BoundPage);
        }
        finally
        {
            page.Unbind();
        }

        Assert.Null(page.BoundDialog);
        Assert.Null(control.BoundPage);
        Assert.Null(sibling.BoundPage);
        Assert.Same(boundData, control.Tag);
        Assert.Same(siblingData, sibling.Tag);
        Assert.Null(other.Tag);

        control.Tag = null;
        Assert.Null(control.Tag);
    }

    // Scenario: A verification checkbox, expander, footnote or progress bar can be referenced by two pages, but
    // while it is bound to the first page the second page fails the validation a dialog performs before showing
    // or navigating to it, the first binding stays intact, and once the first page is released the second page
    // can bind the same control. This also applies to a hidden control that is bound but not created natively.
    [WinFormsTheory]
    [InlineData(ControlKind.VerificationCheckBox, true)]
    [InlineData(ControlKind.VerificationCheckBox, false)]
    [InlineData(ControlKind.Expander, true)]
    [InlineData(ControlKind.Expander, false)]
    [InlineData(ControlKind.Footnote, true)]
    [InlineData(ControlKind.Footnote, false)]
    [InlineData(ControlKind.ProgressBar, true)]
    [InlineData(ControlKind.ProgressBar, false)]
    public void TaskDialogPage_Validate_ControlBoundToOtherPage_ThrowsUntilReleased(ControlKind kind, bool visible)
    {
        TaskDialogPage first = new();
        TaskDialogPage second = new();
        TaskDialogControl shared = AttachControl(first, visible ? CreateControl(kind) : CreateHiddenControl(kind));
        AttachControl(second, shared);
        TaskDialog firstDialog = CreateDialog();
        TaskDialog secondDialog = CreateDialog();

        first.Validate();
        Bind(first, firstDialog);
        try
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(second.Validate);
            Assert.Equal(
                string.Format(SR.TaskDialogControlAlreadyBound, nameof(TaskDialogPage), nameof(TaskDialog)),
                exception.Message);
            Assert.Same(first, shared.BoundPage);
            Assert.Equal(visible, shared.IsCreated);
            Assert.Same(firstDialog, first.BoundDialog);
            Assert.Null(second.BoundDialog);
        }
        finally
        {
            first.Unbind();
        }

        Assert.Null(first.BoundDialog);
        Assert.Null(shared.BoundPage);

        second.Validate();
        Bind(second, secondDialog);
        try
        {
            Assert.Same(second, shared.BoundPage);
            Assert.Equal(visible, shared.IsCreated);
            Assert.Same(secondDialog, second.BoundDialog);
            Assert.Null(first.BoundDialog);
        }
        finally
        {
            second.Unbind();
        }

        Assert.Null(second.BoundDialog);
        Assert.Null(shared.BoundPage);
    }

    private static TaskDialogControl CreateControl(ControlKind kind) => kind switch
    {
        ControlKind.Button => new TaskDialogButton("Button"),
        ControlKind.CommandLinkButton => new TaskDialogCommandLinkButton("Link"),
        ControlKind.RadioButton => new TaskDialogRadioButton("Radio"),
        ControlKind.VerificationCheckBox => new TaskDialogVerificationCheckBox("Verify"),
        ControlKind.Expander => new TaskDialogExpander("Details"),
        ControlKind.Footnote => new TaskDialogFootnote("Footnote"),
        ControlKind.ProgressBar => new TaskDialogProgressBar(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static TaskDialogControl CreateHiddenControl(ControlKind kind) => kind switch
    {
        ControlKind.VerificationCheckBox => new TaskDialogVerificationCheckBox(),
        ControlKind.Expander => new TaskDialogExpander(),
        ControlKind.Footnote => new TaskDialogFootnote(),
        ControlKind.ProgressBar => new TaskDialogProgressBar(TaskDialogProgressBarState.None),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static TaskDialogControl AttachControl(TaskDialogPage page, TaskDialogControl control)
    {
        switch (control)
        {
            case TaskDialogButton button:
                page.Buttons.Add(button);
                break;
            case TaskDialogRadioButton radioButton:
                page.RadioButtons.Add(radioButton);
                break;
            case TaskDialogVerificationCheckBox checkBox:
                page.Verification = checkBox;
                break;
            case TaskDialogExpander expander:
                page.Expander = expander;
                break;
            case TaskDialogFootnote footnote:
                page.Footnote = footnote;
                break;
            case TaskDialogProgressBar progressBar:
                page.ProgressBar = progressBar;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(control));
        }

        return control;
    }

    private static TaskDialog CreateDialog() => (TaskDialog)Activator.CreateInstance(typeof(TaskDialog), nonPublic: true)!;

    private static void Bind(TaskDialogPage page, TaskDialog dialog)
        => page.Bind(dialog, out _, out _, out _, out _, out _, out _, out _, out _);
}
