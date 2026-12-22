// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

public partial class ControlTests
{
    private static readonly TimeSpan s_crossThreadWorkerTimeout = TimeSpan.FromSeconds(10);

    // Scenario: with cross-thread checks enabled, the thread that created the control can still use it freely,
    // while reading Handle from a worker thread is detected and rejected with a message naming the control.
    [WinFormsFact]
    public async Task Control_Handle_GetFromWorkerThreadWithCrossThreadChecks_ThrowsInvalidOperationException()
    {
        bool originalCheck = Control.CheckForIllegalCrossThreadCalls;
        try
        {
            Control.CheckForIllegalCrossThreadCalls = true;
            using Control control = new() { Name = "guardedControl", Visible = false };
            IntPtr handle = control.Handle;
            Assert.NotEqual(IntPtr.Zero, handle);

            // Same-thread access stays valid while the check is enabled.
            Assert.False(control.InvokeRequired);
            Assert.Equal(handle, control.Handle);
            control.Text = "owner";
            Assert.Equal("owner", control.Text);

            Exception exception = await Task.Run(
                () => Record.Exception(() => control.Handle),
                TestContext.Current.CancellationToken);

            InvalidOperationException invalidOperation = Assert.IsType<InvalidOperationException>(exception);
            Assert.Equal(string.Format(SR.IllegalCrossThreadCall, control.Name), invalidOperation.Message);
            Assert.Equal(handle, control.Handle);
        }
        finally
        {
            Control.CheckForIllegalCrossThreadCalls = originalCheck;
        }
    }

    // Scenario: with cross-thread checks enabled, a child without its own handle is still guarded through the
    // parent's handle, so a worker reading the child's Handle is rejected instead of creating the child's window
    // on the wrong thread.
    [WinFormsFact]
    public async Task Control_Handle_GetUncreatedChildFromWorkerThreadWithCrossThreadChecks_ThrowsWithoutCreatingHandle()
    {
        bool originalCheck = Control.CheckForIllegalCrossThreadCalls;
        try
        {
            Control.CheckForIllegalCrossThreadCalls = true;
            using Control parent = new() { Visible = false };
            using OwnerThreadOnlyHandleControl child = new() { Name = "guardedChild", Visible = false };
            parent.Controls.Add(child);
            Assert.NotEqual(IntPtr.Zero, parent.Handle);
            Assert.False(child.IsHandleCreated);

            (bool invokeRequired, Exception exception) = await Task.Run(
                () => (child.InvokeRequired, Record.Exception(() => child.Handle)),
                TestContext.Current.CancellationToken);

            Assert.True(invokeRequired);
            InvalidOperationException invalidOperation = Assert.IsType<InvalidOperationException>(exception);
            Assert.Equal(string.Format(SR.IllegalCrossThreadCall, child.Name), invalidOperation.Message);
            Assert.False(child.IsHandleCreated);
        }
        finally
        {
            Control.CheckForIllegalCrossThreadCalls = originalCheck;
        }
    }

    // Scenario: with cross-thread checks enabled, the members documented as safe from any thread (InvokeRequired,
    // Invoke, BeginInvoke, EndInvoke and CreateGraphics) work from a worker, including EndInvoke while it still has
    // to wait for the owning thread, but none of them makes the worker allowed to touch the control afterwards: a
    // direct Handle read after each one is still rejected.
    [WinFormsFact]
    public async Task Control_ThreadSafeMembers_FromWorkerThreadWithCrossThreadChecks_DoNotAllowLaterHandleAccess()
    {
        bool originalCheck = Control.CheckForIllegalCrossThreadCalls;
        try
        {
            Control.CheckForIllegalCrossThreadCalls = true;
            using Control control = new() { Visible = false };
            IntPtr handle = control.Handle;
            int ownerThread = Environment.CurrentManagedThreadId;
            int invokeThread = 0;
            int beginInvokeThread = 0;
            bool endInvokeStarted = false;
            bool endInvokeWaitObserved = false;

            (
                bool workerInvokeRequired,
                Exception handleAfterInvokeRequired,
                IntPtr invokedHandle,
                Exception handleAfterInvoke,
                Exception handleAfterBeginInvoke,
                object endInvokeResult,
                Exception handleAfterEndInvoke) = await WaitForInvokeWorkerAsync(
                control,
                Task.Run(
                    () =>
                    {
                        Thread workerThread = Thread.CurrentThread;

                        bool invokeRequired = control.InvokeRequired;
                        Exception afterInvokeRequired = Record.Exception(() => control.Handle);

                        IntPtr handleFromInvoke = control.Invoke(() =>
                        {
                            invokeThread = Environment.CurrentManagedThreadId;
                            return control.Handle;
                        });
                        Exception afterInvoke = Record.Exception(() => control.Handle);

                        // The callback holds the owning thread until the worker is blocked inside EndInvoke, so
                        // EndInvoke must take its waiting path, which looks up the marshaling handle from the worker.
                        IAsyncResult asyncResult = control.BeginInvoke((Func<IntPtr>)(() =>
                        {
                            beginInvokeThread = Environment.CurrentManagedThreadId;
                            endInvokeWaitObserved = SpinWait.SpinUntil(
                                () => Volatile.Read(ref endInvokeStarted)
                                    && (workerThread.ThreadState & Threading.ThreadState.WaitSleepJoin) != 0,
                                s_crossThreadWorkerTimeout);
                            return control.Handle;
                        }));
                        Exception afterBeginInvoke = Record.Exception(() => control.Handle);

                        Volatile.Write(ref endInvokeStarted, true);
                        object endInvokeValue = control.EndInvoke(asyncResult);
                        Exception afterEndInvoke = Record.Exception(() => control.Handle);

                        return (
                            invokeRequired,
                            afterInvokeRequired,
                            handleFromInvoke,
                            afterInvoke,
                            afterBeginInvoke,
                            endInvokeValue,
                            afterEndInvoke);
                    },
                    TestContext.Current.CancellationToken));

            // CreateGraphics does not need the owning thread, so it runs on its own worker after the marshaling
            // calls have finished.
            (Exception createGraphicsException, Exception handleAfterCreateGraphics) = await Task.Run(
                () => (
                    Record.Exception(() => control.CreateGraphics().Dispose()),
                    Record.Exception(() => control.Handle)),
                TestContext.Current.CancellationToken);

            Assert.True(workerInvokeRequired);
            Assert.IsType<InvalidOperationException>(handleAfterInvokeRequired);
            Assert.Equal(handle, invokedHandle);
            Assert.Equal(ownerThread, invokeThread);
            Assert.IsType<InvalidOperationException>(handleAfterInvoke);
            Assert.IsType<InvalidOperationException>(handleAfterBeginInvoke);
            Assert.True(endInvokeWaitObserved);
            Assert.Equal(handle, Assert.IsType<IntPtr>(endInvokeResult));
            Assert.Equal(ownerThread, beginInvokeThread);
            Assert.IsType<InvalidOperationException>(handleAfterEndInvoke);
            Assert.Null(createGraphicsException);
            Assert.IsType<InvalidOperationException>(handleAfterCreateGraphics);
            Assert.False(control.InvokeRequired);
        }
        finally
        {
            Control.CheckForIllegalCrossThreadCalls = originalCheck;
        }
    }

    /// <summary>
    ///  Refuses to create its window on any thread other than the one that constructed it, so a failing
    ///  cross-thread guard cannot leave a window owned by a worker thread.
    /// </summary>
    private sealed class OwnerThreadOnlyHandleControl : Control
    {
        private readonly int _ownerThread = Environment.CurrentManagedThreadId;

        protected override void CreateHandle()
        {
            if (Environment.CurrentManagedThreadId != _ownerThread)
            {
                throw new NotSupportedException("Handle creation was attempted on a worker thread.");
            }

            base.CreateHandle();
        }
    }
}
