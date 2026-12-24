// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

public class TaskDialogVerificationCheckBoxTests
{
    // Scenario: Before a dialog is shown, the verification checkbox takes its initial state from the
    // constructor or string conversion and can be toggled freely without raising CheckedChanged.
    [WinFormsTheory]
    [BoolData]
    public void TaskDialogVerificationCheckBox_Checked_SetUnbound_DoesNotRaiseCheckedChanged(bool isChecked)
    {
        TaskDialogVerificationCheckBox checkBox = new("Verify", isChecked);
        TaskDialogVerificationCheckBox converted = "Converted";
        int eventCount = 0;
        checkBox.CheckedChanged += (_, _) => eventCount++;

        Assert.Equal(isChecked, checkBox.Checked);
        Assert.False(converted.Checked);
        Assert.Equal("Converted", converted.Text);

        checkBox.Checked = !isChecked;
        Assert.Equal(!isChecked, checkBox.Checked);

        checkBox.Checked = !isChecked;
        checkBox.Checked = isChecked;
        Assert.Equal(isChecked, checkBox.Checked);
        Assert.Equal(0, eventCount);
        Assert.Null(checkBox.BoundPage);
    }

    // Scenario: While the dialog is shown, an initially checked verification checkbox reports its
    // state, and setting Checked raises CheckedChanged only when the state actually changes; the
    // final state is kept after the dialog closes.
    [WinFormsFact]
    public void TaskDialogVerificationCheckBox_Checked_SetWhileShown_RaisesCheckedChangedOnlyOnChange()
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();
            List<Exception> threadExceptions = [];
            Application.ThreadException += (_, e) => threadExceptions.Add(e.Exception);

            TaskDialogVerificationCheckBox checkBox = new("Verify", isChecked: true);
            TaskDialogPage page = new() { Verification = checkBox };

            List<bool> events = [];
            checkBox.CheckedChanged += (_, _) => events.Add(checkBox.Checked);

            bool checkedOnCreated = false;
            bool boundOnCreated = false;
            List<bool> eventsAfterSameValue = null!;
            List<bool> eventsAfterUncheck = null!;
            List<bool> eventsAfterSecondUncheck = null!;
            page.Created += (_, _) =>
            {
                try
                {
                    checkedOnCreated = checkBox.Checked;
                    boundOnCreated = checkBox.BoundPage == page;

                    checkBox.Checked = true;
                    eventsAfterSameValue = [.. events];

                    checkBox.Checked = false;
                    eventsAfterUncheck = [.. events];

                    checkBox.Checked = false;
                    eventsAfterSecondUncheck = [.. events];

                    checkBox.Checked = true;
                }
                catch (Exception ex)
                {
                    threadExceptions.Add(ex);
                }
                finally
                {
                    page.BoundDialog!.Close();
                }
            };

            TaskDialog.ShowDialog(page);

            Assert.Empty(threadExceptions);
            Assert.True(checkedOnCreated);
            Assert.True(boundOnCreated);
            Assert.Empty(eventsAfterSameValue);
            Assert.Equal([false], eventsAfterUncheck);
            Assert.Equal([false], eventsAfterSecondUncheck);
            Assert.Equal([false, true], events);
            Assert.True(checkBox.Checked);
            Assert.Null(checkBox.BoundPage);
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    // Scenario: A verification checkbox without text is not shown, so setting Checked while the
    // dialog is shown is rejected and leaves the state unchanged without raising CheckedChanged.
    [WinFormsFact]
    public void TaskDialogVerificationCheckBox_Checked_SetWhileShownWithoutText_ThrowsInvalidOperationException()
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();
            List<Exception> threadExceptions = [];
            Application.ThreadException += (_, e) => threadExceptions.Add(e.Exception);

            TaskDialogPage page = new();
            TaskDialogVerificationCheckBox checkBox = page.Verification!;
            int eventCount = 0;
            checkBox.CheckedChanged += (_, _) => eventCount++;

            Exception? setWhileShown = null;
            bool checkedAfterAttempt = true;
            page.Created += (_, _) =>
            {
                try
                {
                    setWhileShown = Record.Exception(() => checkBox.Checked = true);
                    checkedAfterAttempt = checkBox.Checked;
                }
                catch (Exception ex)
                {
                    threadExceptions.Add(ex);
                }
                finally
                {
                    page.BoundDialog!.Close();
                }
            };

            TaskDialog.ShowDialog(page);

            Assert.Empty(threadExceptions);
            Assert.Null(checkBox.Text);
            Assert.IsType<InvalidOperationException>(setWhileShown);
            Assert.False(checkedAfterAttempt);
            Assert.Equal(0, eventCount);

            checkBox.Checked = true;
            Assert.True(checkBox.Checked);
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }
}
