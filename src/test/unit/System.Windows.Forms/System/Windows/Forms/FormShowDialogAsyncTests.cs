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
        using ModalWatchdog watchdog = new(dialog, owner);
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
            // Let the show unwind before the dialog is disposed, without letting cleanup replace the original failure.
            await watchdog.DismissAndDrainAsync(operation);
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

    // Scenario: a dialog that already has an owner is shown with a different modal owner, keeps that owner's window
    // usable afterwards, and gets its original owner back after dismissal.
    [WinFormsFact]
    public async Task ShowDialogAsync_RestoresOriginalOwnerAfterDismissal()
    {
        using NonActivatingForm originalOwner = new();
        using NonActivatingForm modalOwner = new();
        using NonActivatingForm dialog = new() { Owner = originalOwner };
        modalOwner.Show();
        HWND modalOwnerHwnd = modalOwner.HWND;

        using ModalWatchdog watchdog = new(dialog, modalOwner);
        Task<DialogResult>? operation = null;
        bool ownedByModalOwnerWhilePending = false;
        dialog.Shown += (_, _) =>
        {
            ownedByModalOwnerWhilePending = dialog.Modal
                && dialog.Owner == modalOwner
                && PInvokeCore.GetWindowLong(dialog, WINDOW_LONG_PTR_INDEX.GWL_HWNDPARENT) == (nint)modalOwnerHwnd
                && !PInvoke.IsWindowEnabled(modalOwnerHwnd)
                && operation is { IsCompleted: false };
            dialog.DialogResult = DialogResult.OK;
        };

        operation = dialog.ShowDialogAsync(modalOwner);

        Assert.Equal(DialogResult.OK, await WaitWithWatchdogAsync(operation, watchdog, TestContext.Current.CancellationToken));
        Assert.True(ownedByModalOwnerWhilePending);
        Assert.Same(originalOwner, dialog.Owner);
        Assert.Contains(dialog, originalOwner.OwnedForms);
        Assert.DoesNotContain(dialog, modalOwner.OwnedForms);
        Assert.True(PInvoke.IsWindow(modalOwnerHwnd));
        Assert.Equal(modalOwnerHwnd, modalOwner.HWND);
        Assert.True(PInvoke.IsWindowEnabled(modalOwnerHwnd));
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

    // Waits for a show operation, failing with the watchdog message if the watchdog had to dismiss the dialog.
    // On any failure, including cancellation, a modal show unwinds before the caller disposes the dialog.
    private static async Task WaitWithWatchdogAsync(Task operation, ModalWatchdog watchdog, CancellationToken cancellationToken)
    {
        try
        {
            await Task.WhenAny(operation, watchdog.Fired).WaitAsync(s_waitTimeout, cancellationToken);
            Assert.False(watchdog.Fired.IsCompleted, WatchdogMessage);
        }
        catch
        {
            await watchdog.DismissAndDrainAsync(operation);
            throw;
        }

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
        private static readonly TimeSpan s_redismissInterval = TimeSpan.FromMilliseconds(250);

        private readonly TaskCompletionSource _fired = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly NonActivatingForm _dialog;
        private readonly NonActivatingForm? _owner;

        public ModalWatchdog(NonActivatingForm dialog, NonActivatingForm? owner = null)
        {
            _dialog = dialog;
            _owner = owner;
            _timer.Tick += (_, _) =>
            {
                _timer.Stop();
                Dismiss();
                _fired.TrySetResult();
            };
            _timer.Start();
        }

        public Task Fired => _fired.Task;

        /// <summary>
        ///  Dismisses the dialog after a failure and, for a modal show, waits for it to unwind before the caller disposes
        ///  the forms. This deliberately ignores test cancellation.
        /// </summary>
        /// <remarks>
        ///  <para>
        ///   A queued modal show resets the dialog result when it starts, so the dialog is dismissed repeatedly until
        ///   the show completes. A modeless show has no modal loop on the stack and completes when the form is disposed.
        ///   If the dialog is still modal when the wait limit expires, disposal of the forms is deferred until the modal
        ///   show unwinds. A pending task on a dialog that is no longer modal means the show never started or ended
        ///   without completing its task, so the caller disposes the forms normally.
        ///  </para>
        /// </remarks>
        public async Task DismissAndDrainAsync(Task operation)
        {
            Dismiss();
            if (operation is not Task<DialogResult>)
            {
                return;
            }

            Task limit = Task.Delay(s_waitTimeout);
            while (!operation.IsCompleted && !limit.IsCompleted)
            {
                await Task.WhenAny(operation, Task.Delay(s_redismissInterval));
                Dismiss();
            }

            if (!operation.IsCompleted && _dialog.Modal)
            {
                _dialog.SkipDispose = true;
                _owner?.SkipDispose = true;

                DeferDisposalUntilUnwound(operation, _dialog, _owner);
            }
        }

        // Disposes the forms once a modal show that outlived the drain unwinds. Modal teardown destroys the dialog handle
        // before the show returns, so cleanup is posted from that point straight to the UI thread's queue rather than
        // depending on the task completing. The test has already failed by then, so a late fault from the show and any
        // cleanup failure are observed here instead of surfacing as unobserved task exceptions.
        private static void DeferDisposalUntilUnwound(Task operation, NonActivatingForm dialog, NonActivatingForm? owner)
        {
            SynchronizationContext uiContext = SynchronizationContext.Current!;
            bool cleanedUp = false;

            dialog.HandleDestroyed += OnHandleDestroyed;
            _ = ObserveOperationAsync();

            void OnHandleDestroyed(object? sender, EventArgs e)
            {
                if (!dialog.RecreatingHandle)
                {
                    uiContext.Post(_ => CleanUp(), state: null);
                }
            }

            async Task ObserveOperationAsync()
            {
                try
                {
                    await operation;
                }
                catch
                {
                }

                CleanUp();
            }

            void CleanUp()
            {
                if (cleanedUp)
                {
                    return;
                }

                cleanedUp = true;
                dialog.HandleDestroyed -= OnHandleDestroyed;
                try
                {
                    dialog.SkipDispose = false;
                    dialog.Dispose();
                }
                catch
                {
                }
                finally
                {
                    if (owner is not null)
                    {
                        try
                        {
                            owner.SkipDispose = false;
                            owner.Dispose();
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }

        private void Dismiss()
        {
            _dialog.DialogResult = DialogResult.Cancel;
            _dialog.Hide();
        }

        public void Dispose() => _timer.Dispose();
    }

    /// <summary>
    ///  A form that requests non-activation when shown.
    /// </summary>
    private sealed class NonActivatingForm : Form
    {
        /// <summary>
        ///  Gets or sets a value indicating whether disposal is deferred because a failed modal show has not unwound.
        /// </summary>
        public bool SkipDispose { get; set; }

        protected override bool ShowWithoutActivation => true;

        protected override void Dispose(bool disposing)
        {
            if (!SkipDispose)
            {
                base.Dispose(disposing);
            }
        }
    }
}
