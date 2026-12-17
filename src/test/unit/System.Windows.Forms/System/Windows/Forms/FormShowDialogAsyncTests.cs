// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the asynchronous modal lifetime of a <see cref="Form"/>.
/// </summary>
public class FormShowDialogAsyncTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);

    // Scenario: the caller keeps processing UI work while the dialog is modal and gets its chosen result after dismissal.
    [WinFormsTheory]
    [InlineData(false, DialogResult.OK)]
    [InlineData(true, DialogResult.Retry)]
    public async Task ShowDialogAsync_ReturnsBeforeUiWorkDismissesDialog(bool withOwner, DialogResult expected)
    {
        using NonActivatingForm owner = new();
        using NonActivatingForm dialog = new();
        if (withOwner)
        {
            owner.Show();
            Assert.True(PInvoke.IsWindowEnabled(owner));
        }

        CancellationToken testToken = TestContext.Current.CancellationToken;
        int callerThread = Environment.CurrentManagedThreadId;
        TaskCompletionSource<int> shown = new(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Shown += (_, _) => shown.TrySetResult(Environment.CurrentManagedThreadId);

        // A synchronous modal loop can pump messages without returning to the caller.
        using Timer watchdog = StartModalWatchdog(dialog);
        Task<DialogResult> operation = withOwner ? dialog.ShowDialogAsync(owner) : dialog.ShowDialogAsync();
        DialogResult result;

        try
        {
            int dialogThread = await shown.Task.WaitAsync(s_timeout, testToken);
            Assert.Equal(callerThread, dialogThread);
            Assert.Equal(callerThread, Environment.CurrentManagedThreadId);
            Assert.False(operation.IsCompleted);
            Assert.True(dialog.Visible);
            Assert.True(dialog.Modal);

            if (withOwner)
            {
                Assert.Same(owner, dialog.Owner);
                Assert.Equal(owner.Handle, PInvokeCore.GetWindowLong(dialog, WINDOW_LONG_PTR_INDEX.GWL_HWNDPARENT));
                Assert.False(PInvoke.IsWindowEnabled(owner));
            }

            Assert.Throws<InvalidOperationException>(() => { _ = dialog.ShowDialogAsync(); });
            Assert.Throws<InvalidOperationException>(() => { _ = dialog.ShowAsync(); });
        }
        finally
        {
            dialog.DialogResult = expected;
            result = await operation.WaitAsync(s_timeout, testToken);
        }

        Assert.True(watchdog.Enabled, "The dialog required watchdog dismissal.");
        Assert.Equal(expected, result);
        Assert.False(dialog.Visible);
        Assert.False(dialog.Modal);
        Assert.Null(dialog.Owner);
        if (withOwner)
        {
            Assert.True(PInvoke.IsWindowEnabled(owner));
        }
    }

    // Scenario: conflicting async show calls are rejected immediately without replacing the pending show.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShowDialogAsync_RejectsConflictingAsyncShow(bool startModal)
    {
        using NonActivatingForm dialog = new();
        using Timer watchdog = StartModalWatchdog(dialog);
        Task? firstShow = null;
        bool loaded = false;
        bool shownWithPendingTask = false;
        dialog.Load += (_, _) => loaded = true;
        dialog.Shown += (_, _) =>
        {
            shownWithPendingTask = dialog.Visible && dialog.Modal == startModal && firstShow is { IsCompleted: false };
            dialog.Close();
        };

        firstShow = startModal ? dialog.ShowDialogAsync() : dialog.ShowAsync();

        Exception? duplicateDialog = Record.Exception(() => { _ = dialog.ShowDialogAsync(); });
        Exception? overlappingModeless = startModal
            ? Record.Exception(() => { _ = dialog.ShowAsync(); })
            : null;

        bool rejectedBeforeLoad = !loaded;
        bool remainedPending = !firstShow.IsCompleted;
        await firstShow.WaitAsync(s_timeout, TestContext.Current.CancellationToken);

        Assert.True(watchdog.Enabled, "The form required watchdog dismissal.");
        Assert.True(rejectedBeforeLoad);
        Assert.True(remainedPending);
        Assert.True(shownWithPendingTask);
        Assert.IsType<InvalidOperationException>(duplicateDialog);
        if (startModal)
        {
            Assert.IsType<InvalidOperationException>(overlappingModeless);
        }
    }

    // Scenario: an already visible form faults the modal task without hiding, then can be shown modally once hidden.
    [WinFormsFact]
    public async Task ShowDialogAsync_VisibleFormFaultsReturnedTask()
    {
        using NonActivatingForm dialog = new();
        dialog.Show();

        CancellationToken testToken = TestContext.Current.CancellationToken;
        Task<DialogResult> operation = dialog.ShowDialogAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => operation.WaitAsync(s_timeout, testToken));
        Assert.True(dialog.Visible);
        Assert.False(dialog.Modal);

        dialog.Hide();
        using Timer watchdog = StartModalWatchdog(dialog);
        bool shownModally = false;
        dialog.Shown += (_, _) =>
        {
            shownModally = dialog.Visible && dialog.Modal;
            dialog.DialogResult = DialogResult.OK;
        };

        Assert.Equal(DialogResult.OK, await dialog.ShowDialogAsync().WaitAsync(s_timeout, testToken));
        Assert.True(watchdog.Enabled, "The dialog required watchdog dismissal.");
        Assert.True(shownModally);
    }

    // Scenario: after a successful show, the same form can start a new modal operation and return a different result.
    [WinFormsFact]
    public async Task ShowDialogAsync_CanShowSameFormAgain()
    {
        using NonActivatingForm dialog = new();
        using Timer watchdog = StartModalWatchdog(dialog);
        CancellationToken testToken = TestContext.Current.CancellationToken;
        DialogResult expected = DialogResult.OK;
        dialog.Shown += (_, _) => dialog.DialogResult = expected;

        Assert.Equal(DialogResult.OK, await dialog.ShowDialogAsync().WaitAsync(s_timeout, testToken));

        expected = DialogResult.Retry;
        Assert.Equal(DialogResult.Retry, await dialog.ShowDialogAsync().WaitAsync(s_timeout, testToken));
        Assert.True(watchdog.Enabled, "The dialog required watchdog dismissal.");
    }

    // Scenario: a synchronous modal loop rejects a nested async show through its task and can still dismiss normally.
    [WinFormsFact]
    public async Task ShowDialogAsync_WhileSynchronousDialogIsActiveFaultsReturnedTask()
    {
        using NonActivatingForm dialog = new();
        using Timer watchdog = StartModalWatchdog(dialog);
        Task? verifyRejection = null;
        dialog.Shown += (_, _) => verifyRejection = VerifyRejectionAsync();

        DialogResult result = dialog.ShowDialog();

        Assert.NotNull(verifyRejection);
        await verifyRejection;
        Assert.True(watchdog.Enabled, "The dialog required watchdog dismissal.");
        Assert.Equal(DialogResult.OK, result);

        async Task VerifyRejectionAsync()
        {
            try
            {
                Task<DialogResult> nested = dialog.ShowDialogAsync();
                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => nested.WaitAsync(s_timeout, TestContext.Current.CancellationToken));
            }
            finally
            {
                dialog.DialogResult = DialogResult.OK;
            }
        }
    }

    private static Timer StartModalWatchdog(Form dialog)
    {
        Timer watchdog = new() { Interval = (int)s_timeout.TotalMilliseconds };
        watchdog.Tick += (_, _) =>
        {
            watchdog.Stop();
            dialog.DialogResult = DialogResult.Cancel;
            dialog.Hide();
        };
        watchdog.Start();

        return watchdog;
    }

    /// <summary>
    ///  A form that requests non-activation when shown.
    /// </summary>
    private sealed class NonActivatingForm : Form
    {
        protected override bool ShowWithoutActivation => true;
    }
}
