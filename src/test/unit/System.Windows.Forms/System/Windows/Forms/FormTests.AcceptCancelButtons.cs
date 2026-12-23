// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using Moq;

namespace System.Windows.Forms.Tests;

public partial class FormTests
{
    // Assigning a CancelButton gives a button without its own DialogResult the Cancel result, while an
    // explicitly chosen result is kept; clearing CancelButton leaves the button's result unchanged.
    [WinFormsTheory]
    [InlineData(DialogResult.None, DialogResult.Cancel)]
    [InlineData(DialogResult.Cancel, DialogResult.Cancel)]
    [InlineData(DialogResult.Abort, DialogResult.Abort)]
    [InlineData(DialogResult.OK, DialogResult.OK)]
    public void Form_CancelButton_Set_AssignsCancelOnlyWhenButtonHasNoDialogResult(DialogResult initialResult, DialogResult expectedResult)
    {
        using Form form = new();
        using Button button = new() { DialogResult = initialResult };

        form.CancelButton = button;
        Assert.Same(button, form.CancelButton);
        Assert.Equal(expectedResult, button.DialogResult);

        form.CancelButton = null;
        Assert.Null(form.CancelButton);
        Assert.Equal(expectedResult, button.DialogResult);
    }

    // Escape on a form with both an AcceptButton and a CancelButton clicks only the cancel button and reports
    // Cancel to the form; Shift is ignored, while Alt or Control combinations are not treated as
    // cancel-button activation. The default (accept) button is never clicked by Escape.
    [WinFormsTheory]
    [InlineData(Keys.Escape, true, 1)]
    [InlineData(Keys.Shift | Keys.Escape, true, 1)]
    [InlineData(Keys.Control | Keys.Escape, false, 0)]
    [InlineData(Keys.Alt | Keys.Escape, false, 0)]
    public void Form_ProcessDialogKey_EscapeWithCancelButton_ClicksCancelButton(Keys keyData, bool expectedHandled, int expectedClickCount)
    {
        using AcceptCancelForm form = new();
        using TextBox textBox = new() { Parent = form };
        using Button acceptButton = new() { Parent = form, DialogResult = DialogResult.OK };
        using Button cancelButton = new() { Parent = form };
        form.AcceptButton = acceptButton;
        form.CancelButton = cancelButton;
        form.SetManagedVisible();
        form.ActiveControl = textBox;

        int acceptClickCount = 0;
        acceptButton.Click += (sender, e) => acceptClickCount++;
        int clickCount = 0;
        cancelButton.Click += (sender, e) =>
        {
            Assert.Same(cancelButton, sender);
            clickCount++;
        };

        Assert.Equal(expectedHandled, form.ProcessDialogKey(keyData));
        Assert.Equal(0, acceptClickCount);
        Assert.Equal(expectedClickCount, clickCount);
        Assert.Equal(expectedClickCount == 1 ? DialogResult.Cancel : DialogResult.None, form.DialogResult);
        Assert.False(form.IsHandleCreated);
    }

    // Without a CancelButton, Escape is left unhandled by the form and is never routed to the AcceptButton.
    [WinFormsFact]
    public void Form_ProcessDialogKey_EscapeWithoutCancelButton_NotHandled()
    {
        using AcceptCancelForm form = new();
        Mock<IButtonControl> acceptButton = new(MockBehavior.Strict);
        acceptButton.Setup(b => b.NotifyDefault(It.IsAny<bool>()));
        acceptButton.Setup(b => b.PerformClick());
        form.AcceptButton = acceptButton.Object;

        Assert.False(form.ProcessDialogKey(Keys.Escape));
        acceptButton.Verify(b => b.PerformClick(), Times.Never());
    }

    // An AcceptButton that is an IButtonControl but not a Control is still the form's default button, so
    // Enter is consumed, but the form does not ask it to perform a click.
    [WinFormsFact]
    public void Form_ProcessDialogKey_EnterWithNonControlAcceptButton_HandledWithoutPerformClick()
    {
        using AcceptCancelForm form = new();
        Mock<IButtonControl> acceptButton = new(MockBehavior.Strict);
        acceptButton.Setup(b => b.NotifyDefault(It.IsAny<bool>()));
        acceptButton.Setup(b => b.PerformClick());
        form.AcceptButton = acceptButton.Object;

        Assert.True(form.ProcessDialogKey(Keys.Enter));
        acceptButton.Verify(b => b.NotifyDefault(true), Times.Once());
        acceptButton.Verify(b => b.PerformClick(), Times.Never());
    }

    // Unlike Enter, Escape asks any IButtonControl CancelButton to perform a click, even one that is not a
    // Control.
    [WinFormsFact]
    public void Form_ProcessDialogKey_EscapeWithNonControlCancelButton_CallsPerformClick()
    {
        using AcceptCancelForm form = new();
        Mock<IButtonControl> cancelButton = new(MockBehavior.Strict);
        cancelButton.Setup(b => b.DialogResult).Returns(DialogResult.Cancel);
        cancelButton.Setup(b => b.PerformClick());
        form.CancelButton = cancelButton.Object;

        Assert.True(form.ProcessDialogKey(Keys.Escape));
        cancelButton.Verify(b => b.PerformClick(), Times.Once());
    }

    // A CancelButton with CausesValidation disabled is clicked by Escape even though the active control
    // rejects validation, so the dialog can be cancelled with invalid input. With validation enabled, the
    // same rejection consumes Escape without clicking the button or changing the form's DialogResult.
    [WinFormsTheory]
    [InlineData(false, 0, 1, DialogResult.Cancel)]
    [InlineData(true, 1, 0, DialogResult.None)]
    public void Form_ProcessDialogKey_EscapeWithInvalidActiveControl_HonorsCancelButtonCausesValidation(
        bool causesValidation,
        int expectedValidatingCount,
        int expectedClickCount,
        DialogResult expectedDialogResult)
    {
        using AcceptCancelForm form = new();
        using TextBox textBox = new() { Parent = form };
        using Button cancelButton = new() { Parent = form, CausesValidation = causesValidation };
        form.CancelButton = cancelButton;
        form.SetManagedVisible();
        form.ActiveControl = textBox;

        int validatingCount = 0;
        textBox.Validating += (sender, e) =>
        {
            validatingCount++;
            e.Cancel = true;
        };
        int clickCount = 0;
        cancelButton.Click += (sender, e) => clickCount++;

        Assert.True(form.ProcessDialogKey(Keys.Escape));
        Assert.Equal(expectedValidatingCount, validatingCount);
        Assert.Equal(expectedClickCount, clickCount);
        Assert.Equal(expectedDialogResult, form.DialogResult);
        Assert.Same(textBox, form.ActiveControl);
        Assert.False(form.IsHandleCreated);
    }

    // The form's default button follows the active control: the AcceptButton is the default while a
    // non-button control is active, an active button temporarily takes over, and replacing or clearing
    // AcceptButton moves or removes the default. Each change notifies only the buttons whose state changes,
    // and the previous default button is always notified before the new one.
    [WinFormsFact]
    public void Form_DefaultButton_FollowsActiveControlAndAcceptButton_NotifiesDefault()
    {
        List<string> notifications = [];
        using AcceptCancelForm form = new();
        using TextBox textBox = new() { Parent = form };
        using DefaultTrackingButton acceptButton = new() { Parent = form, Name = "accept", Notifications = notifications };
        using DefaultTrackingButton otherButton = new() { Parent = form, Name = "other", Notifications = notifications };

        form.AcceptButton = acceptButton;
        Assert.True(acceptButton.IsDefault);
        Assert.False(otherButton.IsDefault);

        form.ActiveControl = textBox;
        Assert.True(acceptButton.IsDefault);
        Assert.False(otherButton.IsDefault);

        form.ActiveControl = otherButton;
        Assert.False(acceptButton.IsDefault);
        Assert.True(otherButton.IsDefault);

        form.ActiveControl = textBox;
        Assert.True(acceptButton.IsDefault);
        Assert.False(otherButton.IsDefault);

        form.AcceptButton = otherButton;
        Assert.False(acceptButton.IsDefault);
        Assert.True(otherButton.IsDefault);

        form.AcceptButton = null;
        Assert.False(acceptButton.IsDefault);
        Assert.False(otherButton.IsDefault);

        Assert.Equal(
            "accept:True,accept:False,other:True,other:False,accept:True,accept:False,other:True,other:False",
            string.Join(",", notifications));
    }

    // A button that is the active control inside a nested container control becomes the form's default
    // button, and the AcceptButton regains the default once a non-button control on the form is active. The
    // previous default button is notified before the new one.
    [WinFormsFact]
    public void Form_DefaultButton_ActiveButtonInNestedContainer_BecomesDefault()
    {
        List<string> notifications = [];
        using AcceptCancelForm form = new();
        using TextBox textBox = new() { Parent = form };
        using UserControl container = new() { Parent = form };
        using DefaultTrackingButton nestedButton = new() { Parent = container, Name = "nested", Notifications = notifications };
        using DefaultTrackingButton acceptButton = new() { Parent = form, Name = "accept", Notifications = notifications };
        form.AcceptButton = acceptButton;

        form.ActiveControl = nestedButton;
        Assert.Same(container, form.ActiveControl);
        Assert.Same(nestedButton, container.ActiveControl);
        Assert.True(nestedButton.IsDefault);
        Assert.False(acceptButton.IsDefault);

        form.ActiveControl = textBox;
        Assert.False(nestedButton.IsDefault);
        Assert.True(acceptButton.IsDefault);

        Assert.Equal("accept:True,accept:False,nested:True,nested:False,accept:True", string.Join(",", notifications));
    }

    // Removing the AcceptButton and CancelButton controls from the form clears both properties, withdraws
    // the default-button state, and leaves Enter and Escape unhandled.
    [WinFormsFact]
    public void Form_AcceptAndCancelButtons_RemovedFromForm_ClearsRouting()
    {
        using AcceptCancelForm form = new();
        using DefaultTrackingButton acceptButton = new() { Parent = form, Name = "accept" };
        using Button cancelButton = new() { Parent = form };
        form.AcceptButton = acceptButton;
        form.CancelButton = cancelButton;

        form.Controls.Remove(acceptButton);
        form.Controls.Remove(cancelButton);

        Assert.Null(form.AcceptButton);
        Assert.Null(form.CancelButton);
        Assert.False(acceptButton.IsDefault);
        Assert.Equal("accept:True,accept:False", string.Join(",", acceptButton.Notifications));
        Assert.False(form.ProcessDialogKey(Keys.Enter));
        Assert.False(form.ProcessDialogKey(Keys.Escape));
    }

    // Marking the form visible makes its buttons selectable for Button.PerformClick without creating or showing a
    // native window, so dialog-key routing and validation run through the logical active control, never real focus.
    private class AcceptCancelForm : Form
    {
        public void SetManagedVisible() => SetState(States.Visible, true);

        public new bool ProcessDialogKey(Keys keyData) => base.ProcessDialogKey(keyData);
    }

    private class DefaultTrackingButton : Button
    {
        public List<string> Notifications { get; init; } = [];

        public new bool IsDefault => base.IsDefault;

        public override void NotifyDefault(bool value)
        {
            Notifications.Add($"{Name}:{value}");
            base.NotifyDefault(value);
        }
    }
}
