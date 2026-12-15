// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.DotNet.RemoteExecutor;
using System.Runtime.ExceptionServices;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests task dialog page navigation and native callback lifetimes.
/// </summary>
public class TaskDialogNavigationTests
{
    private const int RemoteTimeoutMilliseconds = 120_000;

    [ThreadStatic]
    private static TaskCompletionSource<Exception?>? s_completion;

    private static RemoteInvokeOptions RemoteOptions
        => new() { TimeOut = RemoteTimeoutMilliseconds };

    // Scenario: navigating an unattached page or navigating to null is rejected.
    [Fact]
    public void Navigate_UnboundPage_RejectsNavigation()
    {
        TaskDialogPage page = new();

        Assert.Throws<ArgumentNullException>("page", () => page.Navigate(null!));
        Assert.Equal(
            SR.TaskDialogCannotNavigateWithoutDialog,
            Assert.Throws<InvalidOperationException>(() => page.Navigate(new TaskDialogPage())).Message);
        Assert.Null(page.BoundDialog);
    }

    // Scenario: navigation keeps the window while replacing page controls and pairing lifecycle events.
    [WinFormsFact]
    public void Navigate_ReplacesControlsAndPreservesDialog()
        => RemoteExecutor.Invoke(
            static () => RunOnStaThread(Navigate_ReplacesControlsAndPreservesDialogCore), RemoteOptions).Dispose();

    private static void Navigate_ReplacesControlsAndPreservesDialogCore()
    {
        TaskDialogButton oldButton = new("Old button");
        TaskDialogRadioButton oldRadio = new("Old radio");
        TaskDialogButton newButton = new("New button");
        TaskDialogRadioButton newRadio = new("New radio");
        TaskDialogPage first = new() { Buttons = { oldButton }, RadioButtons = { oldRadio } };
        TaskDialogPage second = new() { Buttons = { newButton }, RadioButtons = { newRadio } };
        TaskDialogPage reentrantTarget = new();
        List<string> events = [];
        List<Exception> failures = [];
        TaskDialog? dialog = null;
        IntPtr originalHandle = IntPtr.Zero;
        Exception? reentrantException = null;
        int oldClicks = 0;
        int newClicks = 0;
        int oldRadioChanges = 0;
        int newRadioChanges = 0;
        string createdEventName = $"{nameof(TaskDialogPage)}.{nameof(TaskDialogPage.Created)}";
        string waitingPageError = string.Format(SR.TaskDialogNavigationNotCompleted, createdEventName);
        string waitingDialogError = string.Format(SR.TaskDialogCannotUpdateAfterNavigation, createdEventName);

        oldButton.Click += (_, _) => oldClicks++;
        newButton.Click += (_, _) => newClicks++;
        oldRadio.CheckedChanged += (_, _) => oldRadioChanges++;
        newRadio.CheckedChanged += (_, _) => newRadioChanges++;
        first.Destroyed += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("first destroyed");
            Assert.NotNull(dialog);
            Assert.Same(dialog, first.BoundDialog);
            Assert.Same(first, oldButton.BoundPage);
            Assert.Same(first, oldRadio.BoundPage);
            reentrantException = Record.Exception(() => first.Navigate(reentrantTarget));
        });
        second.Destroyed += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("second destroyed");
            Assert.Same(dialog, second.BoundDialog);
            Assert.Same(second, newButton.BoundPage);
            Assert.Same(second, newRadio.BoundPage);
        });
        second.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("second created");
            Assert.NotNull(dialog);
            Assert.Same(dialog, second.BoundDialog);
            Assert.True(dialog.IsHandleCreated);
            Assert.Equal(originalHandle, dialog.Handle);
            Assert.Null(first.BoundDialog);
            Assert.Null(oldButton.BoundPage);
            Assert.Null(oldRadio.BoundPage);
            Assert.Same(second, newButton.BoundPage);
            Assert.Same(second, newRadio.BoundPage);

            Assert.Equal(
                SR.TaskDialogControlNotBound,
                Assert.Throws<InvalidOperationException>(oldButton.PerformClick).Message);
            oldRadio.Checked = true;
            Assert.False(newRadio.Checked);
            newRadio.Checked = true;
            Assert.True(newRadio.Checked);
        });
        first.Created += (_, _) =>
        {
            dialog = first.BoundDialog;
            CaptureCallbackFailure(failures, () =>
            {
                events.Add("first created");
                var currentDialog = Assert.IsType<TaskDialog>(dialog);
                Assert.True(currentDialog.IsHandleCreated);
                originalHandle = currentDialog.Handle;
                Assert.NotEqual(IntPtr.Zero, originalHandle);
                Assert.Same(first, oldButton.BoundPage);
                Assert.Same(first, oldRadio.BoundPage);
                Assert.Equal(
                    string.Format(SR.TaskDialogPageIsAlreadyBound, nameof(TaskDialogPage), nameof(TaskDialog)),
                    Assert.Throws<InvalidOperationException>(() => first.Navigate(first)).Message);
                Assert.Same(first, oldButton.BoundPage);

                PostDialogAction(failures, () =>
                {
                    first.Navigate(second);
                    Assert.True(second.WaitingForInitialization);
                    Assert.Same(first, oldButton.BoundPage);
                    Assert.Same(second, newButton.BoundPage);
                    Assert.Equal(
                        waitingDialogError,
                        Assert.Throws<InvalidOperationException>(oldButton.PerformClick).Message);
                    Assert.Equal(
                        waitingDialogError,
                        Assert.Throws<InvalidOperationException>(() => oldRadio.Checked = true).Message);
                    Assert.Equal(
                        waitingPageError,
                        Assert.Throws<InvalidOperationException>(newButton.PerformClick).Message);
                    Assert.Equal(
                        waitingPageError,
                        Assert.Throws<InvalidOperationException>(() => newRadio.Checked = true).Message);
                    PumpUntil(() => !second.WaitingForInitialization || failures.Count > 0 || !currentDialog.IsHandleCreated);
                    if (failures.Count == 0)
                    {
                        Assert.True(currentDialog.IsHandleCreated);
                        Assert.Same(currentDialog, second.BoundDialog);
                        newButton.PerformClick();
                    }
                });
            });
        };

        TaskDialogButton result = TaskDialog.ShowDialog(first);

        ThrowCallbackFailure(failures);
        Assert.Same(newButton, result);
        Assert.Equal(["first created", "first destroyed", "second created", "second destroyed"], events);
        Assert.Equal(
            SR.TaskDialogCannotNavigateWithinNavigationEventHandler,
            Assert.IsType<InvalidOperationException>(reentrantException).Message);
        Assert.Null(reentrantTarget.BoundDialog);
        Assert.Equal(0, oldClicks);
        Assert.Equal(1, newClicks);
        Assert.Equal(0, oldRadioChanges);
        Assert.Equal(1, newRadioChanges);
        Assert.Null(first.BoundDialog);
        Assert.Null(second.BoundDialog);
        Assert.Null(newButton.BoundPage);
        Assert.Null(newRadio.BoundPage);
        Assert.NotNull(dialog);
        Assert.False(dialog.IsHandleCreated);
    }

    // Scenario: consecutive navigation skips intermediate lifecycle callbacks and unbinds its controls.
    [WinFormsFact]
    public void Navigate_QueuedPages_UsesOnlyTheFinalPage()
        => RemoteExecutor.Invoke(
            static () => RunOnStaThread(Navigate_QueuedPages_UsesOnlyTheFinalPageCore), RemoteOptions).Dispose();

    private static void Navigate_QueuedPages_UsesOnlyTheFinalPageCore()
    {
        TaskDialogButton firstButton = new("First");
        TaskDialogButton intermediateButton = new("Intermediate");
        TaskDialogButton lastButton = new("Last");
        TaskDialogPage first = new() { Buttons = { firstButton } };
        TaskDialogPage intermediate = new() { Buttons = { intermediateButton } };
        TaskDialogPage last = new() { Buttons = { lastButton } };
        List<string> events = [];
        List<Exception> failures = [];
        TaskDialog? dialog = null;
        IntPtr originalHandle = IntPtr.Zero;

        first.Destroyed += (_, _) => events.Add("first destroyed");
        intermediate.Created += (_, _) => events.Add("intermediate created");
        intermediate.Destroyed += (_, _) => events.Add("intermediate destroyed");
        last.Destroyed += (_, _) => events.Add("last destroyed");
        last.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("last created");
            Assert.NotNull(dialog);
            Assert.Same(dialog, last.BoundDialog);
            Assert.True(dialog.IsHandleCreated);
            Assert.Equal(originalHandle, dialog.Handle);
            Assert.Null(first.BoundDialog);
            Assert.Null(intermediate.BoundDialog);
            Assert.Null(firstButton.BoundPage);
            Assert.Null(intermediateButton.BoundPage);
            Assert.Same(last, lastButton.BoundPage);
            Assert.Equal(
                SR.TaskDialogControlNotBound,
                Assert.Throws<InvalidOperationException>(intermediateButton.PerformClick).Message);
        });
        first.Created += (_, _) =>
        {
            dialog = first.BoundDialog;
            CaptureCallbackFailure(failures, () =>
            {
                events.Add("first created");
                var currentDialog = Assert.IsType<TaskDialog>(dialog);
                Assert.True(currentDialog.IsHandleCreated);
                originalHandle = currentDialog.Handle;
                Assert.NotEqual(IntPtr.Zero, originalHandle);
                PostDialogAction(failures, () =>
                {
                    first.Navigate(intermediate);
                    Assert.True(intermediate.WaitingForInitialization);
                    first.Navigate(last);
                    PumpUntil(() => !last.WaitingForInitialization || failures.Count > 0 || !currentDialog.IsHandleCreated);
                    if (failures.Count == 0)
                    {
                        Assert.True(currentDialog.IsHandleCreated);
                        Assert.Same(currentDialog, last.BoundDialog);
                        lastButton.PerformClick();
                    }
                });
            });
        };

        TaskDialogButton result = TaskDialog.ShowDialog(first);

        ThrowCallbackFailure(failures);
        Assert.Same(lastButton, result);
        Assert.Equal(["first created", "first destroyed", "last created", "last destroyed"], events);
        Assert.Null(intermediate.BoundDialog);
        Assert.Null(last.BoundDialog);
        Assert.Null(lastButton.BoundPage);
    }

    // Scenario: navigating while Created is on the native callback stack can reuse an earlier page.
    [WinFormsFact]
    public void Navigate_FromCreated_ReusesEarlierPage()
        => RemoteExecutor.Invoke(
            static () => RunOnStaThread(Navigate_FromCreated_ReusesEarlierPageCore), RemoteOptions).Dispose();

    private static void Navigate_FromCreated_ReusesEarlierPageCore()
    {
        TaskDialogButton firstButton = new("Finish");
        TaskDialogButton secondButton = new("Second");
        TaskDialogPage first = new() { Buttons = { firstButton } };
        TaskDialogPage second = new() { Buttons = { secondButton } };
        List<string> events = [];
        List<Exception> failures = [];
        TaskDialog? dialog = null;
        IntPtr originalHandle = IntPtr.Zero;
        int firstCreatedCount = 0;
        bool inSecondCreated = false;

        first.Destroyed += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add(firstCreatedCount == 1 ? "first destroyed" : "first destroyed again");
            Assert.Same(dialog, first.BoundDialog);
            Assert.Same(first, firstButton.BoundPage);
        });
        second.Destroyed += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("second destroyed");
            Assert.True(inSecondCreated);
            Assert.Same(dialog, second.BoundDialog);
            Assert.Same(second, secondButton.BoundPage);
        });
        second.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("second created");
            var currentDialog = Assert.IsType<TaskDialog>(second.BoundDialog);
            Assert.Same(dialog, currentDialog);
            Assert.True(currentDialog.IsHandleCreated);
            Assert.Equal(originalHandle, currentDialog.Handle);
            Assert.Null(first.BoundDialog);
            Assert.Null(firstButton.BoundPage);

            inSecondCreated = true;
            try
            {
                second.Navigate(first);
            }
            finally
            {
                inSecondCreated = false;
            }
        });
        first.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            firstCreatedCount++;
            var currentDialog = Assert.IsType<TaskDialog>(first.BoundDialog);
            Assert.True(currentDialog.IsHandleCreated);
            if (firstCreatedCount == 1)
            {
                events.Add("first created");
                dialog = currentDialog;
                originalHandle = currentDialog.Handle;
                Assert.NotEqual(IntPtr.Zero, originalHandle);
                PostDialogAction(failures, () => first.Navigate(second));
            }
            else
            {
                events.Add("first created again");
                Assert.Equal(2, firstCreatedCount);
                Assert.Same(dialog, currentDialog);
                Assert.Equal(originalHandle, currentDialog.Handle);
                Assert.Null(second.BoundDialog);
                Assert.Null(secondButton.BoundPage);
                Assert.Same(first, firstButton.BoundPage);
                PostDialogAction(failures, firstButton.PerformClick);
            }
        });

        TaskDialogButton result = TaskDialog.ShowDialog(first);

        ThrowCallbackFailure(failures);
        Assert.Same(firstButton, result);
        Assert.Equal(2, firstCreatedCount);
        Assert.Equal(
            ["first created", "first destroyed", "second created",
             "second destroyed", "first created again", "first destroyed again"],
            events);
        Assert.Null(first.BoundDialog);
        Assert.Null(second.BoundDialog);
        Assert.Null(firstButton.BoundPage);
        Assert.Null(secondButton.BoundPage);
    }

    // Scenario: an invalid destination is rejected before and after the current page's Destroyed event.
    [WinFormsFact]
    public void Navigate_InvalidDestinationBeforeAndDuringDestroyed_LeavesCurrentPageBound()
        => RemoteExecutor.Invoke(
            static () => RunOnStaThread(Navigate_InvalidDestinationBeforeAndDuringDestroyed_LeavesCurrentPageBoundCore),
            RemoteOptions).Dispose();

    private static void Navigate_InvalidDestinationBeforeAndDuringDestroyed_LeavesCurrentPageBoundCore()
    {
        TaskDialogButton targetButton = new(string.Empty);
        TaskDialogButton recoveryButton = new("Recovery");
        TaskDialogPage first = new() { Buttons = { new TaskDialogButton("First") } };
        TaskDialogPage second = new() { Buttons = { targetButton } };
        TaskDialogPage recovery = new() { Buttons = { recoveryButton } };
        List<string> events = [];
        List<Exception> failures = [];
        TaskDialog? dialog = null;
        IntPtr originalHandle = IntPtr.Zero;

        first.Destroyed += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("first destroyed");
            Assert.NotNull(dialog);
            Assert.Same(dialog, first.BoundDialog);
            targetButton.Text = string.Empty;
        });
        second.Created += (_, _) => events.Add("second created");
        recovery.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("recovery created");
            Assert.NotNull(dialog);
            Assert.Same(dialog, recovery.BoundDialog);
            Assert.True(dialog.IsHandleCreated);
            Assert.Equal(originalHandle, dialog.Handle);
            Assert.Null(first.BoundDialog);
            Assert.Null(second.BoundDialog);
            Assert.Same(recovery, recoveryButton.BoundPage);
        });
        recovery.Destroyed += (_, _) => events.Add("recovery destroyed");
        first.Created += (_, _) =>
        {
            dialog = first.BoundDialog;
            CaptureCallbackFailure(failures, () =>
            {
                events.Add("first created");
                var currentDialog = Assert.IsType<TaskDialog>(dialog);
                Assert.True(currentDialog.IsHandleCreated);
                originalHandle = currentDialog.Handle;
                Assert.NotEqual(IntPtr.Zero, originalHandle);
                PostDialogAction(failures, () =>
                {
                    Assert.Equal(
                        SR.TaskDialogButtonTextMustNotBeNull,
                        Assert.Throws<InvalidOperationException>(() => first.Navigate(second)).Message);
                    Assert.Equal(["first created"], events);
                    Assert.Same(currentDialog, first.BoundDialog);
                    Assert.Null(second.BoundDialog);

                    targetButton.Text = "Valid";
                    Assert.Equal(
                        SR.TaskDialogButtonTextMustNotBeNull,
                        Assert.Throws<InvalidOperationException>(() => first.Navigate(second)).Message);
                    Assert.Equal(["first created", "first destroyed"], events);
                    // The old page remains bound when destination revalidation aborts navigation.
                    Assert.Same(currentDialog, first.BoundDialog);
                    Assert.Null(second.BoundDialog);
                    Assert.True(currentDialog.IsHandleCreated);
                    first.Navigate(recovery);
                    PumpUntil(() => !recovery.WaitingForInitialization || failures.Count > 0 || !currentDialog.IsHandleCreated);
                    if (failures.Count == 0)
                    {
                        Assert.True(currentDialog.IsHandleCreated);
                        Assert.Same(currentDialog, recovery.BoundDialog);
                        recoveryButton.PerformClick();
                    }
                });
            });
        };

        TaskDialogButton result = TaskDialog.ShowDialog(first);

        ThrowCallbackFailure(failures);
        Assert.Same(recoveryButton, result);
        Assert.Equal(["first created", "first destroyed", "recovery created", "recovery destroyed"], events);
        Assert.Null(first.BoundDialog);
        Assert.Null(second.BoundDialog);
        Assert.Null(recovery.BoundDialog);
        Assert.Null(targetButton.BoundPage);
        Assert.Null(recoveryButton.BoundPage);
    }

    // Scenario: closing from Destroyed prevents navigation before the destination is bound.
    [WinFormsFact]
    public void Navigate_ClosedDuringDestroyed_DoesNotBindDestination()
        => RemoteExecutor.Invoke(
            static () => RunOnStaThread(Navigate_ClosedDuringDestroyed_DoesNotBindDestinationCore),
            RemoteOptions).Dispose();

    private static void Navigate_ClosedDuringDestroyed_DoesNotBindDestinationCore()
    {
        TaskDialogPage first = new() { Buttons = { new TaskDialogButton("First") } };
        TaskDialogPage second = new() { Buttons = { new TaskDialogButton("Second") } };
        List<string> events = [];
        List<Exception> failures = [];
        TaskDialog? dialog = null;

        first.Destroyed += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("first destroyed");
            Assert.NotNull(dialog);
            Assert.Same(dialog, first.BoundDialog);
            dialog.Close();
        });
        second.Created += (_, _) => events.Add("second created");
        first.Created += (_, _) =>
        {
            dialog = first.BoundDialog;
            CaptureCallbackFailure(failures, () =>
            {
                events.Add("first created");
                Assert.NotNull(dialog);
                PostDialogAction(failures, () =>
                {
                    Assert.Equal(
                        SR.TaskDialogCannotNavigateClosedDialog,
                        Assert.Throws<InvalidOperationException>(() => first.Navigate(second)).Message);
                    Assert.Null(second.BoundDialog);
                });
            });
        };

        TaskDialogButton result = TaskDialog.ShowDialog(first);

        ThrowCallbackFailure(failures);
        Assert.Equal(TaskDialogButton.Cancel, result);
        Assert.Equal(["first created", "first destroyed"], events);
        Assert.Null(first.BoundDialog);
        Assert.Null(second.BoundDialog);
    }

    // Scenario: closing during pending navigation returns Cancel without invoking stale callbacks.
    [WinFormsFact]
    public void Navigate_CloseWhilePending_UnbindsBothPages()
        => RemoteExecutor.Invoke(
            static () => RunOnStaThread(Navigate_CloseWhilePending_UnbindsBothPagesCore), RemoteOptions).Dispose();

    private static void Navigate_CloseWhilePending_UnbindsBothPagesCore()
    {
        TaskDialogButton cancelButton = TaskDialogButton.Cancel;
        TaskDialogButton nextButton = new("Next");
        TaskDialogRadioButton oldRadio = new("Old radio");
        TaskDialogRadioButton newRadio = new("New radio");
        TaskDialogPage first = new() { Buttons = { cancelButton }, RadioButtons = { oldRadio } };
        TaskDialogPage second = new() { Buttons = { nextButton }, RadioButtons = { newRadio } };
        List<string> events = [];
        List<Exception> failures = [];
        int cancelClicks = 0;

        cancelButton.Click += (_, _) => cancelClicks++;
        first.Destroyed += (_, _) => events.Add("first destroyed");
        second.Created += (_, _) => events.Add("second created");
        second.Destroyed += (_, _) => events.Add("second destroyed");
        first.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("first created");
            var dialog = Assert.IsType<TaskDialog>(first.BoundDialog);
            PostDialogAction(failures, () =>
            {
                first.Navigate(second);
                Assert.True(second.WaitingForInitialization);
                Assert.Same(first, cancelButton.BoundPage);
                Assert.Same(second, nextButton.BoundPage);
                Assert.True(dialog.IsHandleCreated);
                dialog.Close();
            });
        });

        TaskDialogButton result = TaskDialog.ShowDialog(first);

        ThrowCallbackFailure(failures);
        Assert.Same(cancelButton, result);
        Assert.Equal(["first created", "first destroyed"], events);
        Assert.Equal(0, cancelClicks);
        Assert.Null(first.BoundDialog);
        Assert.Null(second.BoundDialog);
        Assert.Null(cancelButton.BoundPage);
        Assert.Null(oldRadio.BoundPage);
        Assert.Null(nextButton.BoundPage);
        Assert.Null(newRadio.BoundPage);
    }

    // Scenario: a button click that navigates without a nested pump follows its close policy.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Navigate_FromButtonClickWithoutMessagePump_RespectsClosePolicy(bool allowCloseDialog)
        => RemoteExecutor.Invoke(
            static value => RunOnStaThread(() =>
                Navigate_FromButtonClickWithoutMessagePump_RespectsClosePolicyCore(bool.Parse(value))),
            allowCloseDialog.ToString(),
            RemoteOptions).Dispose();

    private static void Navigate_FromButtonClickWithoutMessagePump_RespectsClosePolicyCore(bool allowCloseDialog)
    {
        TaskDialogButton navigateButton = new("Navigate") { AllowCloseDialog = allowCloseDialog };
        TaskDialogButton finishButton = new("Finish");
        TaskDialogPage first = new() { Buttons = { navigateButton } };
        TaskDialogPage second = new() { Buttons = { finishButton } };
        List<string> events = [];
        List<Exception> failures = [];
        TaskDialog? dialog = null;

        first.Destroyed += (_, _) => events.Add("first destroyed");
        second.Destroyed += (_, _) => events.Add("second destroyed");
        second.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("second created");
            Assert.False(allowCloseDialog);
            Assert.Same(dialog, second.BoundDialog);
            Assert.Null(navigateButton.BoundPage);
            PostDialogAction(failures, finishButton.PerformClick);
        });
        navigateButton.Click += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("navigate click");
            first.Navigate(second);
            events.Add("navigate returned");
        });
        first.Created += (_, _) =>
        {
            dialog = first.BoundDialog;
            CaptureCallbackFailure(failures, () =>
            {
                events.Add("first created");
                Assert.NotNull(dialog);
                PostDialogAction(failures, navigateButton.PerformClick);
            });
        };

        TaskDialogButton result = TaskDialog.ShowDialog(first);

        ThrowCallbackFailure(failures);
        if (allowCloseDialog)
        {
            Assert.Same(navigateButton, result);
            Assert.Equal(["first created", "navigate click", "first destroyed", "navigate returned"], events);
        }
        else
        {
            Assert.Same(finishButton, result);
            Assert.Equal(
                ["first created", "navigate click", "first destroyed", "navigate returned",
                 "second created", "second destroyed"],
                events);
        }

        Assert.Null(first.BoundDialog);
        Assert.Null(second.BoundDialog);
        Assert.Null(navigateButton.BoundPage);
        Assert.Null(finishButton.BoundPage);
    }

    // Scenario: a programmatic button click navigates and pumps messages without returning an obsolete button.
    [WinFormsFact]
    public void Navigate_FromButtonClickDuringMessagePump_PreservesNewPage()
        => RemoteExecutor.Invoke(
            static () => RunOnStaThread(Navigate_FromButtonClickDuringMessagePump_PreservesNewPageCore),
            RemoteOptions).Dispose();

    private static void Navigate_FromButtonClickDuringMessagePump_PreservesNewPageCore()
    {
        TaskDialogButton navigateButton = new("Navigate");
        TaskDialogRadioButton selectedRadio = new("Selected") { Checked = true };
        TaskDialogRadioButton otherRadio = new("Other");
        TaskDialogButton innerButton = new("Stay") { AllowCloseDialog = false };
        TaskDialogButton finishButton = new("Finish");
        TaskDialogPage first = new()
        {
            Buttons = { navigateButton },
            RadioButtons = { selectedRadio, otherRadio }
        };
        TaskDialogPage second = new() { Buttons = { innerButton, finishButton } };
        List<string> events = [];
        List<Exception> failures = [];
        TaskDialog? dialog = null;
        IntPtr originalHandle = IntPtr.Zero;
        int originalButtonId = 0;

        first.Destroyed += (_, _) => events.Add("first destroyed");
        second.Destroyed += (_, _) => events.Add("second destroyed");
        innerButton.Click += (_, _) => events.Add("inner click");
        finishButton.Click += (_, _) => events.Add("finish click");
        second.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("second created");
            Assert.NotNull(dialog);
            Assert.Same(dialog, second.BoundDialog);
            Assert.True(dialog.IsHandleCreated);
            Assert.Equal(originalHandle, dialog.Handle);
            Assert.Equal(originalButtonId, innerButton.ButtonID);
            Assert.NotEqual(originalButtonId, finishButton.ButtonID);
            Assert.Null(navigateButton.BoundPage);
            Assert.Null(selectedRadio.BoundPage);
            Assert.Null(otherRadio.BoundPage);
        });
        navigateButton.Click += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("navigate click");
            first.Navigate(second);
            var currentDialog = Assert.IsType<TaskDialog>(dialog);
            PumpUntil(() => events.Contains("second created") || failures.Count > 0 || !currentDialog.IsHandleCreated);
            if (failures.Count > 0)
            {
                return;
            }

            Assert.Contains("second created", events);
            Assert.True(currentDialog.IsHandleCreated);
            innerButton.PerformClick();
            events.Add("navigate click returned");
        });
        first.Created += (_, _) =>
        {
            dialog = first.BoundDialog;
            CaptureCallbackFailure(failures, () =>
            {
                events.Add("first created");
                var currentDialog = Assert.IsType<TaskDialog>(dialog);
                Assert.True(currentDialog.IsHandleCreated);
                originalHandle = currentDialog.Handle;
                Assert.NotEqual(IntPtr.Zero, originalHandle);
                originalButtonId = navigateButton.ButtonID;
                PostDialogAction(failures, () =>
                {
                    navigateButton.PerformClick();
                    if (failures.Count == 0)
                    {
                        Assert.True(currentDialog.IsHandleCreated);
                        Assert.Same(currentDialog, second.BoundDialog);
                        finishButton.PerformClick();
                    }
                });
            });
        };

        TaskDialogButton result = TaskDialog.ShowDialog(first);

        ThrowCallbackFailure(failures);
        Assert.Same(finishButton, result);
        Assert.Equal(
            ["first created", "navigate click", "first destroyed", "second created", "inner click",
             "navigate click returned", "finish click", "second destroyed"],
            events);
        Assert.Null(first.BoundDialog);
        Assert.Null(second.BoundDialog);
    }

    // Scenario: a nested dialog closes after the original dialog is closed during a navigation click.
    [WinFormsFact]
    public void Navigate_FromButtonClick_ClosesOriginalDuringNestedDialog()
        => RemoteExecutor.Invoke(
            static () => RunOnStaThread(Navigate_FromButtonClick_ClosesOriginalDuringNestedDialogCore),
            RemoteOptions).Dispose();

    private static void Navigate_FromButtonClick_ClosesOriginalDuringNestedDialogCore()
    {
        TaskDialogButton navigateButton = new("Navigate");
        TaskDialogRadioButton oldRadio = new("Selected") { Checked = true };
        TaskDialogButton stayButton = new("Stay") { AllowCloseDialog = false };
        TaskDialogButton finishButton = new("Finish");
        TaskDialogPage first = new() { Buttons = { navigateButton }, RadioButtons = { oldRadio } };
        TaskDialogPage second = new() { Buttons = { stayButton, finishButton } };
        TaskDialogPage nested = new() { Buttons = { TaskDialogButton.Cancel } };
        List<string> events = [];
        List<Exception> failures = [];
        TaskDialog? dialog = null;
        IntPtr originalHandle = IntPtr.Zero;
        int originalButtonId = 0;

        first.Destroyed += (_, _) => events.Add("first destroyed");
        second.Destroyed += (_, _) => events.Add("second destroyed");
        nested.Destroyed += (_, _) => events.Add("nested destroyed");
        second.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("second created");
            var currentDialog = Assert.IsType<TaskDialog>(second.BoundDialog);
            Assert.Same(dialog, currentDialog);
            Assert.True(currentDialog.IsHandleCreated);
            Assert.Equal(originalHandle, currentDialog.Handle);
            Assert.NotEqual(originalButtonId, finishButton.ButtonID);
            Assert.Null(oldRadio.BoundPage);
        });
        nested.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("nested created");
            var nestedDialog = Assert.IsType<TaskDialog>(nested.BoundDialog);
            var currentDialog = Assert.IsType<TaskDialog>(dialog);
            PostDialogAction(failures, () =>
            {
                PumpUntil(() => events.Contains("second created") || failures.Count > 0 || !currentDialog.IsHandleCreated);
                if (failures.Count == 0)
                {
                    Assert.True(currentDialog.IsHandleCreated);
                    Assert.Same(currentDialog, second.BoundDialog);
                    Assert.True(nestedDialog.IsHandleCreated);
                    finishButton.PerformClick();
                    events.Add("original close requested");
                    Assert.True(nestedDialog.IsHandleCreated);
                    nestedDialog.Close();
                }
            });
        });
        navigateButton.Click += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("navigate click");
            first.Navigate(second);
            TaskDialogButton nestedResult = TaskDialog.ShowDialog(nested);
            Assert.Equal(TaskDialogButton.Cancel, nestedResult);
            events.Add("nested returned");
        });
        first.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("first created");
            var currentDialog = Assert.IsType<TaskDialog>(first.BoundDialog);
            dialog = currentDialog;
            Assert.True(currentDialog.IsHandleCreated);
            originalHandle = currentDialog.Handle;
            Assert.NotEqual(IntPtr.Zero, originalHandle);
            originalButtonId = navigateButton.ButtonID;
            PostDialogAction(failures, navigateButton.PerformClick);
        });

        TaskDialogButton result = TaskDialog.ShowDialog(first);

        ThrowCallbackFailure(failures);
        Assert.Same(finishButton, result);
        Assert.Equal(
            ["first created", "first destroyed", "second created", "second destroyed"],
            events.Where(static name =>
                name.StartsWith("first ", StringComparison.Ordinal) || name.StartsWith("second ", StringComparison.Ordinal)));
        Assert.Equal(1, events.Count(static name => name == "navigate click"));
        Assert.Equal(1, events.Count(static name => name == "nested created"));
        Assert.Equal(1, events.Count(static name => name == "original close requested"));
        Assert.Equal(1, events.Count(static name => name == "nested destroyed"));
        Assert.Equal(1, events.Count(static name => name == "nested returned"));
        Assert.True(events.IndexOf("second created") < events.IndexOf("original close requested"));
        Assert.True(events.IndexOf("nested created") < events.IndexOf("original close requested"));
        Assert.True(events.IndexOf("original close requested") < events.IndexOf("nested destroyed"));
        Assert.True(events.IndexOf("nested destroyed") < events.IndexOf("nested returned"));
        Assert.Null(first.BoundDialog);
        Assert.Null(second.BoundDialog);
        Assert.Null(nested.BoundDialog);
        Assert.Null(oldRadio.BoundPage);
        Assert.Null(finishButton.BoundPage);
    }

    // Scenario: native and programmatic radio-change callbacks cannot navigate until they return.
    [WinFormsFact]
    public void Navigate_FromRadioCallbacks_IsRejectedWithoutLosingTheDialog()
        => RemoteExecutor.Invoke(
            static () => RunOnStaThread(Navigate_FromRadioCallbacks_IsRejectedWithoutLosingTheDialogCore),
            RemoteOptions).Dispose();

    private static void Navigate_FromRadioCallbacks_IsRejectedWithoutLosingTheDialogCore()
    {
        TaskDialogRadioButton firstRadio = new("First");
        TaskDialogRadioButton secondRadio = new("Second");
        TaskDialogButton finishButton = new("Finish");
        TaskDialogPage first = new() { RadioButtons = { firstRadio, secondRadio } };
        TaskDialogPage second = new() { Buttons = { finishButton } };
        List<string> events = [];
        List<Exception> failures = [];
        TaskDialog? dialog = null;
        IntPtr originalHandle = IntPtr.Zero;
        bool navigationInitiated = false;
        bool firstLastReported = false;
        bool secondLastReported = false;
        string expectedNavigationError = string.Format(
            SR.TaskDialogCannotNavigateWithinRadioButtonCheckedChanged,
            $"{nameof(TaskDialogRadioButton)}.{nameof(TaskDialogRadioButton.CheckedChanged)}");

        first.Destroyed += (_, _) => events.Add("first destroyed");
        second.Destroyed += (_, _) => events.Add("second destroyed");
        second.Created += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            events.Add("second created");
            Assert.NotNull(dialog);
            Assert.Same(dialog, second.BoundDialog);
            Assert.True(dialog.IsHandleCreated);
            Assert.Equal(originalHandle, dialog.Handle);
            Assert.Null(firstRadio.BoundPage);
            Assert.Null(secondRadio.BoundPage);
        });
        firstRadio.CheckedChanged += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            Assert.DoesNotContain("second created", events);
            if (!navigationInitiated)
            {
                Assert.NotEqual(firstLastReported, firstRadio.Checked);
            }

            firstLastReported = firstRadio.Checked;
            events.Add(firstRadio.Checked ? "first checked" : "first unchecked");
            Assert.Same(first, firstRadio.BoundPage);
            AssertNavigationRejected();
        });
        secondRadio.CheckedChanged += (_, _) => CaptureCallbackFailure(failures, () =>
        {
            Assert.DoesNotContain("second created", events);
            if (!navigationInitiated)
            {
                Assert.NotEqual(secondLastReported, secondRadio.Checked);
            }

            secondLastReported = secondRadio.Checked;
            events.Add(secondRadio.Checked ? "second checked" : "second unchecked");
            Assert.Same(first, secondRadio.BoundPage);
            AssertNavigationRejected();
        });
        first.Created += (_, _) =>
        {
            dialog = first.BoundDialog;
            CaptureCallbackFailure(failures, () =>
            {
                events.Add("first created");
                var currentDialog = Assert.IsType<TaskDialog>(dialog);
                Assert.True(currentDialog.IsHandleCreated);
                originalHandle = currentDialog.Handle;
                Assert.NotEqual(IntPtr.Zero, originalHandle);
                PostDialogAction(failures, () =>
                {
                    currentDialog.ClickRadioButton(firstRadio.RadioButtonID);
                    if (failures.Count == 0)
                    {
                        Assert.True(firstRadio.Checked);
                        secondRadio.Checked = true;
                        Assert.False(firstRadio.Checked);
                        Assert.True(secondRadio.Checked);
                        Assert.Equal(
                            ["first created", "first checked", "first unchecked", "second checked"],
                            events);
                        Assert.Null(second.BoundDialog);
                        navigationInitiated = true;
                        first.Navigate(second);
                        PumpUntil(() => !second.WaitingForInitialization || failures.Count > 0 || !currentDialog.IsHandleCreated);
                        if (failures.Count == 0)
                        {
                            Assert.True(currentDialog.IsHandleCreated);
                            Assert.Same(currentDialog, second.BoundDialog);
                            finishButton.PerformClick();
                        }
                    }
                });
            });
        };

        TaskDialogButton result = TaskDialog.ShowDialog(first);

        ThrowCallbackFailure(failures);
        Assert.Same(finishButton, result);
        Assert.Equal(
            ["first created", "first destroyed", "second created", "second destroyed"],
            events.Where(static name =>
                name.EndsWith(" created", StringComparison.Ordinal) || name.EndsWith(" destroyed", StringComparison.Ordinal)));
        Assert.Null(first.BoundDialog);
        Assert.Null(second.BoundDialog);

        void AssertNavigationRejected()
        {
            Assert.Equal(
                expectedNavigationError,
                Assert.Throws<InvalidOperationException>(() => first.Navigate(second)).Message);
            Assert.Same(dialog, first.BoundDialog);
            if (navigationInitiated)
            {
                Assert.Same(dialog, second.BoundDialog);
                Assert.True(second.WaitingForInitialization);
            }
            else
            {
                Assert.Null(second.BoundDialog);
            }
        }
    }

    private static void RunOnStaThread(Action action)
    {
        TaskCompletionSource<Exception?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread thread = new(() =>
        {
            s_completion = completion;
            try
            {
                Assert.Equal(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
                Assert.Equal(ApartmentState.STA, Application.OleRequired());
                // This thread exits after disposing its cached marshaling control.
                using (WindowsFormsSynchronizationContext context = new())
                {
                    SynchronizationContext.SetSynchronizationContext(context);
                    try
                    {
                        action();
                    }
                    finally
                    {
                        SynchronizationContext.SetSynchronizationContext(null);
                    }
                }

                completion.TrySetResult(null);
            }
            catch (Exception exception)
            {
                completion.TrySetResult(exception);
            }
            finally
            {
                s_completion = null;
            }
        })
        {
            IsBackground = true
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(completion.Task.Wait(TimeSpan.FromSeconds(45)), "The task dialog test did not complete.");
        Exception? failure = completion.Task.GetAwaiter().GetResult();
        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The task dialog test thread did not exit.");
    }

    private static void PostDialogAction(List<Exception> failures, Action callback)
    {
        var context = Assert.IsType<WindowsFormsSynchronizationContext>(SynchronizationContext.Current);
        context.Post(_ => CaptureCallbackFailure(failures, callback), null);
    }

    private static void PumpUntil(Func<bool> condition)
    {
        Stopwatch timeout = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(timeout.Elapsed < TimeSpan.FromSeconds(30), "Task dialog navigation did not complete.");
            Application.DoEvents();
            Thread.Sleep(1);
        }
    }

    private static void CaptureCallbackFailure(List<Exception> failures, Action callback)
    {
        try
        {
            callback();
        }
        catch (Exception exception)
        {
            failures.Add(exception);
            // Fail the isolated process rather than unwind through a native callback.
            s_completion!.TrySetResult(exception);
        }
    }

    private static void ThrowCallbackFailure(List<Exception> failures)
    {
        if (failures.Count > 0)
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }
    }
}
