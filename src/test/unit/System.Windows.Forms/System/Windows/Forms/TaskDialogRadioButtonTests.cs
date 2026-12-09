// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

public class TaskDialogRadioButtonTests
{
    // Scenario: Before a dialog is shown, checking a radio button in a page's collection
    // unchecks the others, unchecking leaves none checked, and no CheckedChanged event is raised.
    [WinFormsFact]
    public void TaskDialogRadioButton_Checked_SetUnboundInCollection_KeepsSingleCheckedButton()
    {
        TaskDialogPage page = new();
        TaskDialogRadioButton first = page.RadioButtons.Add("First");
        TaskDialogRadioButton second = page.RadioButtons.Add("Second");
        TaskDialogRadioButton third = page.RadioButtons.Add("Third");
        int eventCount = 0;
        foreach (TaskDialogRadioButton radioButton in page.RadioButtons)
        {
            radioButton.CheckedChanged += (_, _) => eventCount++;
        }

        first.Checked = true;
        Assert.Equal([true, false, false], GetCheckedStates(page));

        third.Checked = true;
        Assert.Equal([false, false, true], GetCheckedStates(page));

        third.Checked = false;
        Assert.Equal([false, false, false], GetCheckedStates(page));

        second.Checked = true;
        second.Checked = true;
        Assert.Equal([false, true, false], GetCheckedStates(page));
        Assert.Equal(0, eventCount);
        Assert.All(page.RadioButtons, radioButton => Assert.Null(radioButton.BoundPage));
    }

    // Scenario: A radio button removed from a page's collection no longer unchecks its former
    // siblings, and a radio button that was never in a collection toggles independently.
    [WinFormsFact]
    public void TaskDialogRadioButton_Checked_SetUnboundOutsideCollection_DoesNotAffectOtherButtons()
    {
        TaskDialogPage page = new();
        TaskDialogRadioButton first = page.RadioButtons.Add("First");
        TaskDialogRadioButton removed = page.RadioButtons.Add("Removed");
        TaskDialogRadioButton standalone = new("Standalone");
        first.Checked = true;

        Assert.True(page.RadioButtons.Remove(removed));
        removed.Checked = true;
        standalone.Checked = true;

        Assert.True(first.Checked);
        Assert.True(removed.Checked);
        Assert.True(standalone.Checked);

        standalone.Checked = false;
        Assert.False(standalone.Checked);
        Assert.True(first.Checked);
    }

    // Scenario: Exclusivity is not enforced for a checked radio button added after another one
    // was checked, so showing such a page is rejected with the single-checked-button validation
    // error before any dialog is created.
    [WinFormsFact]
    public void TaskDialogPage_ShowDialog_MultipleCheckedRadioButtons_ThrowsInvalidOperationException()
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();

            TaskDialogPage page = new();
            TaskDialogRadioButton first = page.RadioButtons.Add("First");
            first.Checked = true;
            TaskDialogRadioButton second = new("Second") { Checked = true };
            page.RadioButtons.Add(second);

            // Closes the dialog if validation ever stops rejecting the page, so the test fails instead of hanging.
            bool created = false;
            page.Created += (_, _) =>
            {
                created = true;
                page.BoundDialog!.Close();
            };

            Assert.True(first.Checked);
            Assert.True(second.Checked);
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => TaskDialog.ShowDialog(page));

            Assert.Equal(SR.TaskDialogOnlySingleRadioButtonCanBeChecked, exception.Message);
            Assert.False(created);
            Assert.Null(page.BoundDialog);
            Assert.Null(first.BoundPage);
            Assert.Null(second.BoundPage);
            Assert.True(first.Checked);
            Assert.True(second.Checked);
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    // Scenario: While the dialog is shown, checking a radio button first raises CheckedChanged for
    // the previously checked button and then for the new one, with exactly one button checked in
    // both events; checking an already checked button raises nothing, and the final state is kept
    // after the dialog closes.
    [WinFormsFact]
    public void TaskDialogRadioButton_Checked_SetWhileShown_RaisesUncheckedThenCheckedEvents()
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();
            List<Exception> threadExceptions = [];
            Application.ThreadException += (_, e) => threadExceptions.Add(e.Exception);

            TaskDialogPage page = new();
            TaskDialogRadioButton first = page.RadioButtons.Add("First");
            TaskDialogRadioButton second = page.RadioButtons.Add("Second");
            TaskDialogRadioButton third = page.RadioButtons.Add("Third");
            first.Checked = true;

            List<string> events = [];
            foreach (TaskDialogRadioButton radioButton in page.RadioButtons)
            {
                radioButton.CheckedChanged += (sender, _) =>
                {
                    TaskDialogRadioButton button = (TaskDialogRadioButton)sender!;
                    events.Add($"{button.Text}:{button.Checked}:{string.Join(",", GetCheckedStates(page))}");
                };
            }

            List<string> createdEvents = null!;
            bool firstCheckedOnCreated = false;
            List<string> eventsAfterSecond = null!;
            List<string> eventsAfterRecheck = null!;
            page.Created += (_, _) =>
            {
                try
                {
                    createdEvents = [.. events];
                    firstCheckedOnCreated = first.Checked;

                    second.Checked = true;
                    eventsAfterSecond = [.. events];

                    second.Checked = true;
                    eventsAfterRecheck = [.. events];

                    third.Checked = true;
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
            Assert.Empty(createdEvents);
            Assert.True(firstCheckedOnCreated);
            Assert.Equal(
                ["First:False:False,True,False", "Second:True:False,True,False"],
                eventsAfterSecond);
            Assert.Equal(eventsAfterSecond, eventsAfterRecheck);
            Assert.Equal(
                [
                    "First:False:False,True,False",
                    "Second:True:False,True,False",
                    "Second:False:False,False,True",
                    "Third:True:False,False,True"
                ],
                events);
            Assert.Equal([false, false, true], GetCheckedStates(page));
            Assert.All(page.RadioButtons, radioButton => Assert.Null(radioButton.BoundPage));
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    // Scenario: While the dialog is shown, a radio button cannot be unchecked, whether it is the
    // checked button or not, and the rejected attempt changes no state and raises no event.
    [WinFormsFact]
    public void TaskDialogRadioButton_Checked_SetFalseWhileShown_ThrowsInvalidOperationException()
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();
            List<Exception> threadExceptions = [];
            Application.ThreadException += (_, e) => threadExceptions.Add(e.Exception);

            TaskDialogPage page = new();
            TaskDialogRadioButton first = page.RadioButtons.Add("First");
            TaskDialogRadioButton second = page.RadioButtons.Add("Second");
            first.Checked = true;

            int eventCount = 0;
            first.CheckedChanged += (_, _) => eventCount++;
            second.CheckedChanged += (_, _) => eventCount++;

            Exception? uncheckChecked = null;
            Exception? uncheckUnchecked = null;
            bool[] statesInCreated = null!;
            page.Created += (_, _) =>
            {
                try
                {
                    uncheckChecked = Record.Exception(() => first.Checked = false);
                    uncheckUnchecked = Record.Exception(() => second.Checked = false);
                    statesInCreated = GetCheckedStates(page);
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
            Assert.IsType<InvalidOperationException>(uncheckChecked);
            Assert.IsType<InvalidOperationException>(uncheckUnchecked);
            Assert.Equal([true, false], statesInCreated);
            Assert.Equal(0, eventCount);
            Assert.Equal([true, false], GetCheckedStates(page));
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    // Scenario: From within a radio button's CheckedChanged event, checking another radio button or
    // navigating the dialog is rejected; once the event returns, radio buttons can be toggled again.
    [WinFormsFact]
    public void TaskDialogRadioButton_CheckedChanged_SetCheckedOrNavigate_ThrowsInvalidOperationException()
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();
            List<Exception> threadExceptions = [];
            Application.ThreadException += (_, e) => threadExceptions.Add(e.Exception);

            TaskDialogPage page = new();
            TaskDialogRadioButton first = page.RadioButtons.Add("First");
            TaskDialogRadioButton second = page.RadioButtons.Add("Second");
            TaskDialogPage otherPage = new() { Text = "Other" };

            List<string> events = [];
            first.CheckedChanged += (_, _) => events.Add($"First:{first.Checked}");

            Exception? checkWithinEvent = null;
            Exception? navigateWithinEvent = null;
            second.CheckedChanged += (_, _) =>
            {
                events.Add($"Second:{second.Checked}");
                if (second.Checked)
                {
                    checkWithinEvent = Record.Exception(() => first.Checked = true);
                    navigateWithinEvent = Record.Exception(() => page.Navigate(otherPage));
                }
            };

            bool[] statesBeforeCheck = null!;
            bool[] statesAfterRejectedChanges = null!;
            page.Created += (_, _) =>
            {
                try
                {
                    statesBeforeCheck = GetCheckedStates(page);
                    second.Checked = true;
                    statesAfterRejectedChanges = GetCheckedStates(page);
                    first.Checked = true;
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
            Assert.Equal([false, false], statesBeforeCheck);
            Assert.IsType<InvalidOperationException>(checkWithinEvent);
            Assert.IsType<InvalidOperationException>(navigateWithinEvent);
            Assert.Equal([false, true], statesAfterRejectedChanges);
            Assert.Null(otherPage.BoundDialog);
            Assert.Equal(["Second:True", "Second:False", "First:True"], events);
            Assert.Equal([true, false], GetCheckedStates(page));
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    // Scenario: Toggling the verification checkbox can check a radio button from its CheckedChanged
    // event, and a radio button's CheckedChanged event can clear the checkbox, keeping both controls
    // and their events in sync.
    [WinFormsFact]
    public void TaskDialogRadioButton_Checked_ToggledFromVerificationCallbacks_StaysSynchronized()
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();
            List<Exception> threadExceptions = [];
            Application.ThreadException += (_, e) => threadExceptions.Add(e.Exception);

            TaskDialogPage page = new() { Verification = new TaskDialogVerificationCheckBox("Verify") };
            TaskDialogVerificationCheckBox verification = page.Verification;
            TaskDialogRadioButton first = page.RadioButtons.Add("First");
            TaskDialogRadioButton second = page.RadioButtons.Add("Second");

            List<string> events = [];
            verification.CheckedChanged += (_, _) =>
            {
                events.Add($"Verification:{verification.Checked}");
                if (verification.Checked)
                {
                    second.Checked = true;
                }
            };

            second.CheckedChanged += (_, _) => events.Add($"Second:{second.Checked}");
            first.CheckedChanged += (_, _) =>
            {
                events.Add($"First:{first.Checked}");
                if (first.Checked)
                {
                    verification.Checked = false;
                }
            };

            bool verificationAfterCheck = false;
            bool[] radioStatesAfterCheck = null!;
            page.Created += (_, _) =>
            {
                try
                {
                    verification.Checked = true;
                    verificationAfterCheck = verification.Checked;
                    radioStatesAfterCheck = GetCheckedStates(page);

                    first.Checked = true;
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
            Assert.True(verificationAfterCheck);
            Assert.Equal([false, true], radioStatesAfterCheck);
            Assert.Equal(
                ["Verification:True", "Second:True", "Second:False", "First:True", "Verification:False"],
                events);
            Assert.False(verification.Checked);
            Assert.Equal([true, false], GetCheckedStates(page));
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    // Scenario: While navigation to a new page is pending, checking radio buttons or the verification
    // checkbox on either page is rejected; after the new page is created its controls can be toggled,
    // and the previous page's radio buttons are unbound but keep their state and exclusivity.
    [WinFormsFact]
    public void TaskDialogRadioButton_Checked_SetDuringNavigation_ThrowsUntilNewPageCreated()
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();
            List<Exception> threadExceptions = [];
            Application.ThreadException += (_, e) => threadExceptions.Add(e.Exception);

            TaskDialogPage firstPage = new() { Verification = new TaskDialogVerificationCheckBox("Verify first") };
            TaskDialogRadioButton firstPageA = firstPage.RadioButtons.Add("First A");
            TaskDialogRadioButton firstPageB = firstPage.RadioButtons.Add("First B");
            firstPageA.Checked = true;

            TaskDialogPage secondPage = new() { Verification = new TaskDialogVerificationCheckBox("Verify") };
            TaskDialogRadioButton secondPageA = secondPage.RadioButtons.Add("Second A");
            TaskDialogRadioButton secondPageB = secondPage.RadioButtons.Add("Second B");

            List<string> events = [];
            foreach (TaskDialogRadioButton radioButton in firstPage.RadioButtons.Concat(secondPage.RadioButtons))
            {
                radioButton.CheckedChanged += (sender, _) =>
                {
                    TaskDialogRadioButton button = (TaskDialogRadioButton)sender!;
                    events.Add($"{button.Text}:{button.Checked}");
                };
            }

            secondPage.Verification.CheckedChanged += (_, _) => events.Add($"Verification:{secondPage.Verification.Checked}");
            firstPage.Verification.CheckedChanged += (_, _) => events.Add($"Verify first:{firstPage.Verification.Checked}");

            Exception? newPageRadioDuringNavigation = null;
            Exception? newPageVerificationDuringNavigation = null;
            Exception? oldPageRadioDuringNavigation = null;
            Exception? oldPageVerificationDuringNavigation = null;
            bool oldPageVerificationCheckedDuringNavigation = true;
            List<string> eventsDuringNavigation = null!;
            bool firstPageUnboundOnCreated = false;
            bool[] firstPageStatesOnCreated = null!;
            bool[] firstPageStatesAfterUnboundToggle = null!;

            firstPage.Created += (_, _) =>
            {
                try
                {
                    firstPage.Navigate(secondPage);

                    newPageRadioDuringNavigation = Record.Exception(() => secondPageB.Checked = true);
                    newPageVerificationDuringNavigation = Record.Exception(() => secondPage.Verification.Checked = true);
                    oldPageRadioDuringNavigation = Record.Exception(() => firstPageB.Checked = true);
                    oldPageVerificationDuringNavigation = Record.Exception(() => firstPage.Verification.Checked = true);
                    oldPageVerificationCheckedDuringNavigation = firstPage.Verification.Checked;
                    eventsDuringNavigation = [.. events];
                }
                catch (Exception ex)
                {
                    threadExceptions.Add(ex);

                    // The first page stays bound until navigation completes, so this closes the dialog
                    // whether or not navigation started.
                    firstPage.BoundDialog?.Close();
                }
            };

            secondPage.Created += (_, _) =>
            {
                try
                {
                    firstPageUnboundOnCreated = firstPageA.BoundPage is null && firstPageB.BoundPage is null;
                    firstPageStatesOnCreated = GetCheckedStates(firstPage);

                    secondPageB.Checked = true;
                    secondPage.Verification.Checked = true;

                    firstPageB.Checked = true;
                    firstPageStatesAfterUnboundToggle = GetCheckedStates(firstPage);
                }
                catch (Exception ex)
                {
                    threadExceptions.Add(ex);
                }
                finally
                {
                    secondPage.BoundDialog!.Close();
                }
            };

            TaskDialog.ShowDialog(firstPage);

            Assert.Empty(threadExceptions);
            Assert.IsType<InvalidOperationException>(newPageRadioDuringNavigation);
            Assert.IsType<InvalidOperationException>(newPageVerificationDuringNavigation);
            Assert.IsType<InvalidOperationException>(oldPageRadioDuringNavigation);
            Assert.IsType<InvalidOperationException>(oldPageVerificationDuringNavigation);
            Assert.False(oldPageVerificationCheckedDuringNavigation);
            Assert.Empty(eventsDuringNavigation);
            Assert.True(firstPageUnboundOnCreated);
            Assert.Equal([true, false], firstPageStatesOnCreated);
            Assert.Equal([false, true], firstPageStatesAfterUnboundToggle);
            Assert.Equal(["Second B:True", "Verification:True"], events);
            Assert.Equal([false, true], GetCheckedStates(secondPage));
            Assert.True(secondPage.Verification.Checked);
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    // Scenario: A radio button notification that reaches the shown dialog with an ID that does not belong
    // to the page is ignored safely: no exception is reported, no event is raised, and the checked state is
    // unchanged. Unknown-ID notifications are dispatched to the managed callback directly because the native
    // dialog does not forward unknown IDs; a native click on a valid ID still switches the checked button.
    [WinFormsFact]
    public void TaskDialog_RadioButtonClickedNotification_UnknownID_KeepsCheckedState()
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();
            List<Exception> threadExceptions = [];
            Application.ThreadException += (_, e) => threadExceptions.Add(e.Exception);

            TaskDialogPage page = new();
            TaskDialogRadioButton first = page.RadioButtons.Add("First");
            TaskDialogRadioButton second = page.RadioButtons.Add("Second");
            first.Checked = true;

            List<string> events = [];
            first.CheckedChanged += (_, _) => events.Add($"First:{first.Checked}:{second.Checked}");
            second.CheckedChanged += (_, _) => events.Add($"Second:{first.Checked}:{second.Checked}");

            List<HRESULT> unknownIDResults = [];
            List<string> eventsAfterUnknownIDs = null!;
            bool[] statesAfterUnknownIDs = null!;
            page.Created += (_, _) =>
            {
                try
                {
                    TaskDialog dialog = page.BoundDialog!;
                    Assert.NotEqual(IntPtr.Zero, dialog.Handle);

                    // IDs below, between and beyond the bound radio range, including a custom button ID.
                    foreach (int unknownID in (int[])[0, -1, second.RadioButtonID + 1, 100, int.MaxValue, int.MinValue])
                    {
                        unknownIDResults.Add(SendRadioButtonClickedNotification(dialog, unknownID));
                    }

                    eventsAfterUnknownIDs = [.. events];
                    statesAfterUnknownIDs = GetCheckedStates(page);

                    // Positive control: a real native click notification for a known ID still updates the
                    // selection, keeping the native and managed state in sync.
                    dialog.ClickRadioButton(second.RadioButtonID);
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
            Assert.Equal(6, unknownIDResults.Count);
            Assert.All(unknownIDResults, result => Assert.Equal(HRESULT.S_OK, result));
            Assert.Empty(eventsAfterUnknownIDs);
            Assert.Equal([true, false], statesAfterUnknownIDs);
            Assert.Equal(["First:False:True", "Second:False:True"], events);
            Assert.Equal([false, true], GetCheckedStates(page));
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    // Scenario: When the dialog reports that a radio button was clicked, the resulting CheckedChanged handler
    // cannot check another radio button or navigate the dialog, so the native selection and the managed state
    // cannot diverge; the reported button stays the only checked one.
    [WinFormsFact]
    public void TaskDialogRadioButton_CheckedChangedFromNotification_SetCheckedOrNavigate_ThrowsInvalidOperationException()
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            Application.EnableVisualStyles();
            List<Exception> threadExceptions = [];
            Application.ThreadException += (_, e) => threadExceptions.Add(e.Exception);

            TaskDialogPage page = new();
            TaskDialogRadioButton first = page.RadioButtons.Add("First");
            TaskDialogRadioButton second = page.RadioButtons.Add("Second");
            TaskDialogRadioButton third = page.RadioButtons.Add("Third");
            first.Checked = true;
            TaskDialogPage otherPage = new();

            List<string> events = [];
            foreach (TaskDialogRadioButton radioButton in page.RadioButtons)
            {
                radioButton.CheckedChanged += (sender, _) =>
                    events.Add($"{((TaskDialogRadioButton)sender!).Text}:{string.Join(",", GetCheckedStates(page))}");
            }

            Exception? setCheckedException = null;
            Exception? navigateException = null;
            second.CheckedChanged += (_, _) =>
            {
                if (second.Checked)
                {
                    setCheckedException = Record.Exception(() => third.Checked = true);
                    navigateException = Record.Exception(() => page.Navigate(otherPage));
                }
            };

            page.Created += (_, _) =>
            {
                TaskDialog dialog = page.BoundDialog!;
                try
                {
                    // The native dialog raises the radio-clicked notification for this message, as for a user click.
                    dialog.ClickRadioButton(second.RadioButtonID);
                }
                catch (Exception ex)
                {
                    threadExceptions.Add(ex);
                }
                finally
                {
                    dialog.Close();
                }
            };

            TaskDialog.ShowDialog(page);

            Assert.Empty(threadExceptions);
            Assert.IsType<InvalidOperationException>(setCheckedException);
            Assert.IsType<InvalidOperationException>(navigateException);
            Assert.Equal(["First:False,True,False", "Second:False,True,False"], events);
            Assert.Equal([false, true, false], GetCheckedStates(page));
            Assert.Null(otherPage.BoundDialog);
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    private static HRESULT SendRadioButtonClickedNotification(TaskDialog dialog, int radioButtonID)
        => (HRESULT)dialog.TestAccessor.Dynamic.HandleTaskDialogCallback(
            (HWND)dialog.Handle,
            TASKDIALOG_NOTIFICATIONS.TDN_RADIO_BUTTON_CLICKED,
            (WPARAM)radioButtonID,
            (LPARAM)0);

    // Scenario: When a page is bound for display, the checked radio button becomes the native default radio
    // button (or the no-default flag is used when none is checked) and the verification checkbox's checked
    // state becomes the native verification flag, so the shown controls start in sync with their properties.
    [WinFormsTheory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(2, false)]
    public void TaskDialogPage_Bind_CheckedStates_MapToNativeConfiguration(int checkedIndex, bool verificationChecked)
    {
        TaskDialogPage page = new() { Verification = new TaskDialogVerificationCheckBox("Verify", verificationChecked) };
        TaskDialogRadioButton[] radioButtons =
        [
            page.RadioButtons.Add("First"),
            page.RadioButtons.Add("Second"),
            page.RadioButtons.Add("Third")
        ];

        if (checkedIndex >= 0)
        {
            radioButtons[checkedIndex].Checked = true;
        }

        TaskDialog dialog = (TaskDialog)Activator.CreateInstance(typeof(TaskDialog), nonPublic: true)!;
        page.Bind(
            dialog,
            out TASKDIALOG_FLAGS flags,
            out _,
            out _,
            out IEnumerable<(int buttonID, string text)> radioButtonElements,
            out _,
            out _,
            out _,
            out int defaultRadioButtonID);

        try
        {
            (int buttonID, string text)[] elements = [.. radioButtonElements];
            Assert.Equal(["First", "Second", "Third"], elements.Select(e => e.text));
            Assert.Equal(radioButtons.Select(r => r.RadioButtonID), elements.Select(e => e.buttonID));
            Assert.Equal(3, elements.Select(e => e.buttonID).Distinct().Count());
            Assert.DoesNotContain(0, elements.Select(e => e.buttonID));

            Assert.Equal(checkedIndex >= 0 ? radioButtons[checkedIndex].RadioButtonID : 0, defaultRadioButtonID);
            Assert.Equal(checkedIndex < 0, flags.HasFlag(TASKDIALOG_FLAGS.TDF_NO_DEFAULT_RADIO_BUTTON));
            Assert.Equal(verificationChecked, flags.HasFlag(TASKDIALOG_FLAGS.TDF_VERIFICATION_FLAG_CHECKED));
            Assert.Equal(verificationChecked, page.Verification.Checked);
        }
        finally
        {
            page.Unbind();
        }

        Assert.Null(page.BoundDialog);
        Assert.All(radioButtons, radioButton => Assert.Null(radioButton.BoundPage));
    }

    private static bool[] GetCheckedStates(TaskDialogPage page)
        => [.. page.RadioButtons.Select(radioButton => radioButton.Checked)];
}
