// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the asynchronous modal lifetime of a <see cref="Form"/>.
/// </summary>
public class FormShowDialogAsyncTests
{
    // The watchdog dismisses a stuck modal loop and wakes the pending wait well before any wait gives up.
    private static readonly TimeSpan s_watchdogInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan s_waitTimeout = TimeSpan.FromSeconds(60);
    private const string WatchdogMessage = "The dialog required watchdog dismissal.";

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
        using ModalWatchdog watchdog = new(dialog);
        Task<DialogResult> operation = withOwner ? dialog.ShowDialogAsync(owner) : dialog.ShowDialogAsync();

        try
        {
            // The operation must not finish before the dialog is shown, and a missing Shown must not wait out the timeout.
            Task first = await Task.WhenAny(shown.Task, operation, watchdog.Fired).WaitAsync(s_waitTimeout, testToken);
            Assert.False(watchdog.Fired.IsCompleted, WatchdogMessage);
            Assert.Same(shown.Task, first);

            int dialogThread = await shown.Task;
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
            Assert.False(operation.IsCompleted);
        }
        catch
        {
            // Dismiss and drain the dialog without letting cleanup replace the original failure.
            dialog.DialogResult = expected;
            await Task.WhenAny(operation, watchdog.Fired, Task.Delay(s_waitTimeout, testToken));
            throw;
        }

        dialog.DialogResult = expected;
        DialogResult result = await WaitWithWatchdogAsync(operation, watchdog, testToken);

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
        using ModalWatchdog watchdog = new(dialog);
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
        await WaitWithWatchdogAsync(firstShow, watchdog, TestContext.Current.CancellationToken);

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

        await Assert.ThrowsAsync<InvalidOperationException>(() => operation.WaitAsync(s_waitTimeout, testToken));
        Assert.True(dialog.Visible);
        Assert.False(dialog.Modal);

        dialog.Hide();
        using ModalWatchdog watchdog = new(dialog);
        Task<DialogResult>? retry = null;
        bool shownModallyWhilePending = false;
        dialog.Shown += (_, _) =>
        {
            shownModallyWhilePending = dialog.Visible && dialog.Modal && retry is { IsCompleted: false };
            dialog.DialogResult = DialogResult.OK;
        };

        retry = dialog.ShowDialogAsync();
        Assert.Equal(DialogResult.OK, await WaitWithWatchdogAsync(retry, watchdog, testToken));
        Assert.True(shownModallyWhilePending);
    }

    // Scenario: after a successful show, the same form can start a new modal operation and return a different result.
    [WinFormsFact]
    public async Task ShowDialogAsync_CanShowSameFormAgain()
    {
        using NonActivatingForm dialog = new();
        CancellationToken testToken = TestContext.Current.CancellationToken;

        Assert.Equal(DialogResult.OK, await ShowOnceAsync(DialogResult.OK));
        Assert.Equal(DialogResult.Retry, await ShowOnceAsync(DialogResult.Retry));

        // Each modal run gets its own watchdog and must stay pending until it is dismissed from Shown.
        async Task<DialogResult> ShowOnceAsync(DialogResult expected)
        {
            using ModalWatchdog watchdog = new(dialog);
            Task<DialogResult>? operation = null;
            bool shownModallyWhilePending = false;
            EventHandler onShown = (_, _) =>
            {
                shownModallyWhilePending = dialog.Visible && dialog.Modal && operation is { IsCompleted: false };
                dialog.DialogResult = expected;
            };

            dialog.Shown += onShown;
            try
            {
                operation = dialog.ShowDialogAsync();
                DialogResult result = await WaitWithWatchdogAsync(operation, watchdog, testToken);
                Assert.True(shownModallyWhilePending);

                return result;
            }
            finally
            {
                dialog.Shown -= onShown;
            }
        }
    }

    // Scenario: a synchronous modal loop rejects a nested async show through its task and can still dismiss normally.
    [WinFormsFact]
    public async Task ShowDialogAsync_WhileSynchronousDialogIsActiveFaultsReturnedTask()
    {
        using NonActivatingForm dialog = new();
        using ModalWatchdog watchdog = new(dialog);
        CancellationToken testToken = TestContext.Current.CancellationToken;
        Task? verifyRejection = null;
        dialog.Shown += (_, _) => verifyRejection = VerifyRejectionAsync();

        DialogResult result = dialog.ShowDialog();

        Assert.NotNull(verifyRejection);
        await verifyRejection.WaitAsync(s_waitTimeout, testToken);
        Assert.False(watchdog.Fired.IsCompleted, WatchdogMessage);
        Assert.Equal(DialogResult.OK, result);

        async Task VerifyRejectionAsync()
        {
            try
            {
                Task<DialogResult> nested = dialog.ShowDialogAsync();
                await Task.WhenAny(nested, watchdog.Fired).WaitAsync(s_waitTimeout, testToken);
                Assert.False(watchdog.Fired.IsCompleted, WatchdogMessage);
                await Assert.ThrowsAsync<InvalidOperationException>(() => nested);
            }
            finally
            {
                dialog.DialogResult = DialogResult.OK;
            }
        }
    }

    // Waits for a modal operation, failing promptly with the watchdog message if the watchdog had to dismiss the dialog.
    private static async Task WaitWithWatchdogAsync(Task operation, ModalWatchdog watchdog, CancellationToken cancellationToken)
    {
        await Task.WhenAny(operation, watchdog.Fired).WaitAsync(s_waitTimeout, cancellationToken);
        Assert.False(watchdog.Fired.IsCompleted, WatchdogMessage);
        await operation;
    }

    private static async Task<DialogResult> WaitWithWatchdogAsync(
        Task<DialogResult> operation,
        ModalWatchdog watchdog,
        CancellationToken cancellationToken)
    {
        await WaitWithWatchdogAsync((Task)operation, watchdog, cancellationToken);

        return await operation;
    }

    /// <summary>
    ///  Dismisses a dialog that is still shown after the watchdog interval and signals <see cref="Fired"/>.
    /// </summary>
    private sealed class ModalWatchdog : IDisposable
    {
        private readonly Timer _timer = new() { Interval = (int)s_watchdogInterval.TotalMilliseconds };
        private readonly TaskCompletionSource _fired = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ModalWatchdog(Form dialog)
        {
            _timer.Tick += (_, _) =>
            {
                _timer.Stop();
                dialog.DialogResult = DialogResult.Cancel;
                dialog.Hide();
                _fired.TrySetResult();
            };
            _timer.Start();
        }

        public Task Fired => _fired.Task;

        public void Dispose() => _timer.Dispose();
    }

    /// <summary>
    ///  A form that requests non-activation when shown.
    /// </summary>
    private sealed class NonActivatingForm : Form
    {
        protected override bool ShowWithoutActivation => true;
    }
}
