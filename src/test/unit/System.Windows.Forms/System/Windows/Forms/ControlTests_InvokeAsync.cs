// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Threading.Tasks.Sources;
using System.Windows.Forms.Primitives;

namespace System.Windows.Forms.Tests;

// We need to do tests with this, so need to disable this rule.
#pragma warning disable xUnit1030 // Do not call ConfigureAwait(false) in test method
#pragma warning disable xUnit1051 // Calls to methods which accept CancellationToken should use TestContext.Current.CancellationToken
public partial class ControlTests
{
    private sealed class TestControl : Control
    {
        public void EnsureHandle() => _ = Handle;
        public void DestroyTestHandle() => DestroyHandle();
        public void RecreateTestHandle() => RecreateHandle();
    }

    // Scenario: destroying or disposing the marshaling handle cancels queued invocations
    // when their cancellation token is linked to handle destruction.
    [WinFormsTheory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public async Task InvokeAsync_Queued_HandleDestroyed_CancelsWithoutRunning(int overload, bool dispose)
    {
        using CancellationTokenSource cancellation = new();
        using TestControl control = new();
        control.EnsureHandle();
        control.HandleDestroyed += (_, _) =>
        {
            if (!control.RecreatingHandle)
            {
                cancellation.Cancel();
            }
        };
        int callbackCount = 0;

        Task operation = QueueInvocation(control, overload, () => callbackCount++, cancellation.Token);

        Assert.False(operation.IsCompleted);
        Assert.Equal(0, callbackCount);

        if (dispose)
        {
            control.Dispose();
        }
        else
        {
            control.DestroyTestHandle();
        }

        Assert.False(control.IsHandleCreated);
        Assert.Equal(dispose, control.IsDisposed);
        Assert.True(cancellation.IsCancellationRequested);
        OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => operation.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.True(operation.IsCanceled);
        Assert.Equal(0, callbackCount);
    }

    // Scenario: permanently losing the marshaling handle completes a queued BeginInvoke
    // with an ObjectDisposedException rather than executing the callback.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BeginInvoke_Queued_HandleDestroyed_CompletesWithException(bool dispose)
    {
        using TestControl control = new();
        control.EnsureHandle();
        int callbackCount = 0;
        IAsyncResult operation = control.BeginInvoke(() => callbackCount++);
        using WaitHandle waitHandle = operation.AsyncWaitHandle;

        Assert.False(operation.IsCompleted);
        Assert.False(waitHandle.WaitOne(0));
        if (dispose)
        {
            control.Dispose();
        }
        else
        {
            control.DestroyTestHandle();
        }

        Assert.False(control.IsHandleCreated);
        Assert.Equal(dispose, control.IsDisposed);
        Assert.True(operation.IsCompleted);
        Assert.True(waitHandle.WaitOne(0));
        Assert.Throws<ObjectDisposedException>(() => control.EndInvoke(operation));
        Assert.Equal(0, callbackCount);
    }

    // Scenario: queued invocations survive handle recreation without canceling the operation
    // and run once on the recreated handle.
    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task InvokeAsync_Queued_HandleRecreated_ExecutesOnce(int overload)
    {
        using CancellationTokenSource cancellation = new();
        using TestControl control = new();
        control.EnsureHandle();
        control.HandleDestroyed += (_, _) =>
        {
            if (!control.RecreatingHandle)
            {
                cancellation.Cancel();
            }
        };
        int callbackCount = 0;
        int callbackThread = 0;
        int ownerThread = Environment.CurrentManagedThreadId;
        Task operation = QueueInvocation(control, overload, () =>
        {
            callbackCount++;
            callbackThread = Environment.CurrentManagedThreadId;
        }, cancellation.Token);

        Assert.False(operation.IsCompleted);
        control.RecreateTestHandle();
        Assert.True(control.IsHandleCreated);
        Assert.False(cancellation.IsCancellationRequested);
        Assert.False(operation.IsCompleted);

        await operation.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        if (operation is Task<int> result)
        {
            Assert.Equal(42, await result.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        }

        Assert.Equal(1, callbackCount);
        Assert.Equal(ownerThread, callbackThread);
    }

    // Scenario: recreating a marshaling handle preserves queued callbacks and executes them once.
    [WinFormsFact]
    public async Task BeginInvoke_Queued_HandleRecreated_ExecutesOnce()
    {
        using TestControl control = new();
        control.EnsureHandle();
        int callbackCount = 0;
        int callbackThread = 0;
        int ownerThread = Environment.CurrentManagedThreadId;
        TaskCompletionSource callback = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IAsyncResult operation = control.BeginInvoke(() =>
        {
            callbackCount++;
            callbackThread = Environment.CurrentManagedThreadId;
            callback.SetResult();
        });

        Assert.False(operation.IsCompleted);
        control.RecreateTestHandle();
        Assert.True(control.IsHandleCreated);
        Assert.False(operation.IsCompleted);

        await callback.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.True(operation.IsCompleted);
        Assert.Null(control.EndInvoke(operation));
        Assert.Equal(1, callbackCount);
        Assert.Equal(ownerThread, callbackThread);
    }

    private static Task QueueInvocation(TestControl control, int overload, Action callback, CancellationToken token)
    {
        if (overload is < 0 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(overload));
        }

        return InvokeAsyncWithCallback(
            control,
            asynchronous: overload is 2 or 3,
            hasResult: overload is 1 or 3,
            callback: _ => callback(),
            cancellationToken: token);
    }

    // Scenario: an action posted from a worker runs on the control's owning thread.
    [WinFormsFact]
    public async Task InvokeAsync_Action_ExecutesOnUIThread()
    {
        using var control = new TestControl();
        control.EnsureHandle();

        int? originalThread = Environment.CurrentManagedThreadId;
        Assert.NotNull(originalThread);

        int? newTaskThread = null;
        int? invokeThread = null;

        await Task.Run(async () =>
        {
            newTaskThread = Environment.CurrentManagedThreadId;
            Assert.True(control.InvokeRequired);

            // Invoke the Action on the UI thread.
            await control.InvokeAsync(UiAccessAction)
                .ConfigureAwait(false);
        }).ConfigureAwait(true);

        Assert.NotNull(newTaskThread);
        Assert.NotEqual(originalThread.Value, newTaskThread.Value);
        Assert.Equal(originalThread, invokeThread);

        // Add verification that we're back on the original thread
        Assert.Equal(originalThread.Value, Environment.CurrentManagedThreadId);

        // Local function, which becomes the Action to be invoked.
        void UiAccessAction()
        {
            invokeThread = Environment.CurrentManagedThreadId;

            for (int i = 0; i < 10; i++)
            {
                control.Text += i.ToString();
            }
        }
    }

    // Scenario: a function posted from a worker runs on the owning thread and returns its value.
    [WinFormsFact]
    public async Task InvokeAsync_FuncT_ExecutesOnUIThread_AndReturnsValue()
    {
        using var control = new TestControl();
        control.EnsureHandle();

        int? originalThread = Environment.CurrentManagedThreadId;
        Assert.NotNull(originalThread);

        int? newTaskThread = null;
        int? invokeThread = null;
        int result = 0;

        await Task.Run(async () =>
        {
            newTaskThread = Environment.CurrentManagedThreadId;
            Assert.True(control.InvokeRequired);

            // Invoke the Func<T> on the UI thread.
            result = await control.InvokeAsync(UiAccessFunc)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);

        Assert.NotNull(newTaskThread);
        Assert.NotEqual(originalThread.Value, newTaskThread.Value);
        Assert.Equal(originalThread, invokeThread);
        Assert.Equal(42, result);

        // Local function, which becomes the Func<T> to be invoked.
        int UiAccessFunc()
        {
            invokeThread = Environment.CurrentManagedThreadId;

            return 42;
        }
    }

    // Scenario: an asynchronous callback starts on the owning thread and follows its await context.
    [WinFormsFact]
    public async Task InvokeAsync_AsyncCallback_ExecutesOnUIThread()
    {
        using var control = new TestControl();
        control.EnsureHandle();

        int? originalThread = Environment.CurrentManagedThreadId;
        Assert.NotNull(originalThread);

        int? newTaskThread = null;
        int? invokeThreadBeforeAwaitInInvokeDelegate = null;
        int? invokeThreadAfterAwaitInInvokeDelegate = null;

        await Task.Run(async () =>
        {
            newTaskThread = Environment.CurrentManagedThreadId;
            Assert.True(control.InvokeRequired);

            // Invoke the async callback on the UI thread.
            await control.InvokeAsync(UiAccessAsyncCallback)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);

        Assert.NotNull(newTaskThread);
        Assert.NotEqual(originalThread.Value, newTaskThread.Value);
        Assert.Equal(originalThread, invokeThreadBeforeAwaitInInvokeDelegate);

        // Local function, which becomes the async callback to be invoked.
        async ValueTask UiAccessAsyncCallback(CancellationToken ct)
        {
            invokeThreadBeforeAwaitInInvokeDelegate = Environment.CurrentManagedThreadId;

            await Task.Delay(10, ct).ConfigureAwait(true);

            invokeThreadAfterAwaitInInvokeDelegate = Environment.CurrentManagedThreadId;
            Assert.Equal(invokeThreadBeforeAwaitInInvokeDelegate, invokeThreadAfterAwaitInInvokeDelegate);

            await Task.Delay(10, ct).ConfigureAwait(false);

            invokeThreadAfterAwaitInInvokeDelegate = Environment.CurrentManagedThreadId;
            Assert.NotEqual(invokeThreadBeforeAwaitInInvokeDelegate, invokeThreadAfterAwaitInInvokeDelegate);
        }
    }

    // Scenario: an asynchronous callback can access the control while it resumes on the owning thread.
    [WinFormsFact]
    public async Task InvokeAsync_AsyncCallback_ExecutesOnUIThread_ControlInvocation()
    {
        using var control = new TestControl();
        control.EnsureHandle();

        int? originalThread = Environment.CurrentManagedThreadId;
        Assert.NotNull(originalThread);

        int? newTaskThread = null;
        int? invokeThreadInInvokeDelegate = null;

        await Task.Run(async () =>
        {
            newTaskThread = Environment.CurrentManagedThreadId;
            Assert.True(control.InvokeRequired);

            // Invoke the async callback on the UI thread.
            await control.InvokeAsync(UiAccessAsyncCallback)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);

        Assert.NotNull(newTaskThread);
        Assert.NotEqual(originalThread.Value, newTaskThread.Value);
        Assert.Equal(originalThread, invokeThreadInInvokeDelegate);

        // Local function, which becomes the async callback to be invoked.
        async ValueTask UiAccessAsyncCallback(CancellationToken ct)
        {
            invokeThreadInInvokeDelegate = Environment.CurrentManagedThreadId;

            await Task.Delay(10, ct).ConfigureAwait(true);
            Assert.False(control.InvokeRequired, "InvokeAsync should not be required after the first await with ConfigureAwait(true).");

            await Task.Delay(10, ct).ConfigureAwait(true);
            Assert.False(control.InvokeRequired, "InvokeAsync should not be required after a subsequent await with ConfigureAwait(true).");

            await Task.Delay(10, ct).ConfigureAwait(false);
            Assert.True(control.InvokeRequired, "InvokeAsync should always be required after an await with ConfigureAwait(false).");
        }
    }

    // Scenario: an asynchronous function starts on the owning thread and returns its value.
    [WinFormsFact]
    public async Task InvokeAsync_AsyncCallbackT_ExecutesOnUIThread_AndReturnsValue()
    {
        using var control = new TestControl();
        control.EnsureHandle();

        int? originalThread = Environment.CurrentManagedThreadId;
        Assert.NotNull(originalThread);

        int? newTaskThread = null;
        int? invokeThreadBeforeAwaitInInvokeDelegate = null;
        int? invokeThreadAfterAwaitInInvokeDelegate = null;
        int result = 0;

        await Task.Run(async () =>
        {
            newTaskThread = Environment.CurrentManagedThreadId;
            Assert.True(control.InvokeRequired);

            // Invoke the async callback on the UI thread.
            result = await control.InvokeAsync(UiAccessAsyncCallback)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);

        Assert.NotNull(newTaskThread);
        Assert.NotEqual(originalThread.Value, newTaskThread.Value);
        Assert.Equal(originalThread, invokeThreadBeforeAwaitInInvokeDelegate);
        Assert.Equal(99, result);

        // Local function, which becomes the async callback to be invoked.
        async ValueTask<int> UiAccessAsyncCallback(CancellationToken ct)
        {
            invokeThreadBeforeAwaitInInvokeDelegate = Environment.CurrentManagedThreadId;

            await Task.Delay(10, ct).ConfigureAwait(true);

            invokeThreadAfterAwaitInInvokeDelegate = Environment.CurrentManagedThreadId;
            Assert.Equal(invokeThreadBeforeAwaitInInvokeDelegate, invokeThreadAfterAwaitInInvokeDelegate);

            await Task.Delay(10, ct).ConfigureAwait(false);

            invokeThreadAfterAwaitInInvokeDelegate = Environment.CurrentManagedThreadId;
            Assert.NotEqual(invokeThreadBeforeAwaitInInvokeDelegate, invokeThreadAfterAwaitInInvokeDelegate);

            return 99;
        }
    }

    // Scenario: an already-cancelled action completes successfully without executing its callback.
    [WinFormsFact]
    public async Task InvokeAsync_Action_Cancellation_PreCancelledToken_ReturnsEarly()
    {
        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        int callbackCount = 0;
        Task invocation = control.InvokeAsync(() => { callbackCount++; }, cancellation.Token);

        Assert.True(invocation.IsCompletedSuccessfully);
        await invocation;
        await control.InvokeAsync(() => { }).WaitAsync(s_invokeAsyncTestTimeout, TestContext.Current.CancellationToken);
        Assert.Equal(0, callbackCount);
    }

    // Scenario: an already-cancelled synchronous function returns default values without executing.
    [WinFormsFact]
    public async Task InvokeAsync_FuncT_Cancellation_PreCancelledToken_ReturnsDefault()
    {
        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        int callbackCount = 0;
        Task<int> number = control.InvokeAsync(() => { callbackCount++; return 42; }, cancellation.Token);
        Task<string> text = control.InvokeAsync(() => { callbackCount++; return "value"; }, cancellation.Token);

        Assert.True(number.IsCompletedSuccessfully);
        Assert.True(text.IsCompletedSuccessfully);
        Assert.Equal(0, await number);
        Assert.Null(await text);
        await control.InvokeAsync(() => { }).WaitAsync(s_invokeAsyncTestTimeout, TestContext.Current.CancellationToken);
        Assert.Equal(0, callbackCount);
    }

    // Scenario: an already-cancelled asynchronous action completes successfully without executing.
    [WinFormsFact]
    public async Task InvokeAsync_AsyncCallback_Cancellation_PreCancelledToken_ReturnsEarly()
    {
        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        int callbackCount = 0;
        Task invocation = control.InvokeAsync(
            _ => { callbackCount++; return ValueTask.CompletedTask; },
            cancellation.Token);

        Assert.True(invocation.IsCompletedSuccessfully);
        await invocation;
        await control.InvokeAsync(() => { }).WaitAsync(s_invokeAsyncTestTimeout, TestContext.Current.CancellationToken);
        Assert.Equal(0, callbackCount);
    }

    // Scenario: an already-cancelled asynchronous function returns default values without executing.
    [WinFormsFact]
    public async Task InvokeAsync_AsyncCallbackT_Cancellation_PreCancelledToken_ReturnsDefault()
    {
        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        int callbackCount = 0;
        Task<int> number = control.InvokeAsync(
            _ => { callbackCount++; return ValueTask.FromResult(42); },
            cancellation.Token);
        Task<string> text = control.InvokeAsync(
            _ => { callbackCount++; return ValueTask.FromResult("value"); },
            cancellation.Token);

        Assert.True(number.IsCompletedSuccessfully);
        Assert.True(text.IsCompletedSuccessfully);
        Assert.Equal(0, await number);
        Assert.Null(await text);
        await control.InvokeAsync(() => { }).WaitAsync(s_invokeAsyncTestTimeout, TestContext.Current.CancellationToken);
        Assert.Equal(0, callbackCount);
    }

    // Scenario: cancellation after posting but before dispatch cancels the task and skips the queued callback.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task InvokeAsync_Cancellation_BeforeQueuedExecution(bool asynchronous, bool hasResult)
    {
        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource cancellation = new();
        int callbackCount = 0;
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        Task<(Task Invocation, bool WasPending)> worker = Task.Run(() =>
        {
            Task invocation = InvokeAsyncWithCallback(
                control,
                asynchronous,
                hasResult,
                _ => Interlocked.Increment(ref callbackCount),
                cancellation.Token);
            bool wasPending = !invocation.IsCompleted;
            cancellation.Cancel();
            return (invocation, wasPending);
        }, testCancellation);

        try
        {
            // Hold the UI thread until the worker has posted and cancelled the invocation.
            Assert.True(worker.Wait(s_invokeAsyncTestTimeout, testCancellation));
            var (invocation, wasPending) = worker.GetAwaiter().GetResult();
            Assert.True(wasPending);
            using WaitHandle completion = ((IAsyncResult)invocation).AsyncWaitHandle;
            Assert.True(completion.WaitOne(s_invokeAsyncTestTimeout));
            Assert.True(invocation.IsCanceled);
            Assert.Equal(0, callbackCount);
            OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => invocation.WaitAsync(s_invokeAsyncTestTimeout, testCancellation));

            Assert.Equal(cancellation.Token, exception.CancellationToken);
            await control.InvokeAsync(() => { }).WaitAsync(s_invokeAsyncTestTimeout, testCancellation);
            Assert.Equal(0, callbackCount);
        }
        finally
        {
            if (!worker.IsCompleted)
            {
                await worker.WaitAsync(s_invokeAsyncTestTimeout, CancellationToken.None);
            }
        }
    }

    // Scenario: a queued invocation remains pending after handle destruction until its token is cancelled.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task InvokeAsync_QueuedHandleDestroyed_CancelsOnRequest(bool asynchronous, bool hasResult)
    {
        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource cancellation = new();
        int callbackCount = 0;
        Task invocation = InvokeAsyncWithCallback(
            control,
            asynchronous,
            hasResult,
            _ => callbackCount++,
            cancellation.Token);

        Assert.False(invocation.IsCompleted);
        control.DestroyTestHandle();
        Assert.False(control.IsHandleCreated);
        Assert.False(invocation.IsCompleted);
        Assert.Equal(0, callbackCount);
        cancellation.Cancel();
        using WaitHandle completion = ((IAsyncResult)invocation).AsyncWaitHandle;
        Assert.True(completion.WaitOne(s_invokeAsyncTestTimeout));
        Assert.True(invocation.IsCanceled);
        OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => invocation.WaitAsync(s_invokeAsyncTestTimeout, TestContext.Current.CancellationToken));
        Assert.Equal(cancellation.Token, exception.CancellationToken);

        control.EnsureHandle();
        await control.InvokeAsync(() => { }).WaitAsync(s_invokeAsyncTestTimeout, TestContext.Current.CancellationToken);
        Assert.Equal(0, callbackCount);
    }

    // Scenario: a running callback that observes its cancelled token propagates cancellation.
    [WinFormsFact]
    public async Task InvokeAsync_Action_Cancellation_DuringExecution()
    {
        using var control = new TestControl();
        control.EnsureHandle();

        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource<bool>();

        Task task = control.InvokeAsync(async ct =>
        {
            started.SetResult(true);

            // Simulate work that checks cancellation
            for (int i = 0; i < 10; i++)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Delay(10, ct).ConfigureAwait(false);
            }
        }, cts.Token);

        // Wait for it to start
        await started.Task.ConfigureAwait(false);

        // Cancel while running
        await cts.CancelAsync().ConfigureAwait(false);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await task.ConfigureAwait(false))
            .ConfigureAwait(false);
    }

    // Scenario: an asynchronous callback can cancel and observe its own invocation token.
    [WinFormsFact]
    public async Task InvokeAsync_AsyncCallback_Cancellation_WhileRunning()
    {
        using var control = new TestControl();
        control.EnsureHandle();

        using var cts = new CancellationTokenSource();

        Task task = control.InvokeAsync(async ct =>
        {
            await cts.CancelAsync().ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            await Task.Delay(10, ct).ConfigureAwait(false);
        }, cts.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await task.ConfigureAwait(false)).ConfigureAwait(false);
    }

    // Scenario: missing or destroyed handles produce faulted tasks even when cancellation was requested first.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvokeAsync_Throws_InvalidOperationException_IfHandleNotCreated(bool preCancelled)
    {
        using TestControl control = new();
        using CancellationTokenSource cancellation = new();
        if (preCancelled)
        {
            cancellation.Cancel();
        }

        Task[] operations =
        [
            control.InvokeAsync((Action)(() => { }), cancellation.Token),
            control.InvokeAsync(() => 42, cancellation.Token),
            control.InvokeAsync(_ => ValueTask.CompletedTask, cancellation.Token),
            control.InvokeAsync(_ => ValueTask.FromResult(42), cancellation.Token)
        ];
        foreach (Task operation in operations)
        {
            Assert.True(operation.IsFaulted);
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => operation.WaitAsync(s_invokeAsyncTestTimeout, TestContext.Current.CancellationToken));
        }

        Assert.False(control.IsHandleCreated);
        control.EnsureHandle();
        control.DestroyTestHandle();
        Assert.False(control.IsHandleCreated);
        Task destroyedHandle = control.InvokeAsync(() => { }, cancellation.Token);
        Assert.True(destroyedHandle.IsFaulted);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => destroyedHandle.WaitAsync(s_invokeAsyncTestTimeout, TestContext.Current.CancellationToken));
    }

    // Scenario: null callbacks produce argument-faulted tasks before handle or cancellation checks.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task InvokeAsync_NullCallback_ReturnsFaultedTask(bool createHandle, bool preCancelled)
    {
        using TestControl control = new();
        using CancellationTokenSource cancellation = new();
        if (createHandle)
        {
            control.EnsureHandle();
        }

        if (preCancelled)
        {
            cancellation.Cancel();
        }

        Task[] operations =
        [
            control.InvokeAsync((Action)null!, cancellation.Token),
            control.InvokeAsync((Func<int>)null!, cancellation.Token),
            control.InvokeAsync((Func<CancellationToken, ValueTask>)null!, cancellation.Token),
            control.InvokeAsync((Func<CancellationToken, ValueTask<int>>)null!, cancellation.Token)
        ];
        foreach (Task operation in operations)
        {
            Assert.True(operation.IsFaulted);
            ArgumentNullException exception = await Assert.ThrowsAsync<ArgumentNullException>(
                () => operation.WaitAsync(s_invokeAsyncTestTimeout, TestContext.Current.CancellationToken));
            Assert.Equal("callback", exception.ParamName);
        }

        Assert.Equal(createHandle, control.IsHandleCreated);
    }

    // Scenario: exceptions from each callback overload propagate to the caller.
    [WinFormsFact]
    public async Task InvokeAsync_Propagates_Exception_FromCallback()
    {
        using var control = new TestControl();
        control.EnsureHandle();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            control.InvokeAsync(() => throw new InvalidOperationException()))
            .ConfigureAwait(false);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            control.InvokeAsync<int>(() => throw new InvalidOperationException()))
            .ConfigureAwait(false);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            control.InvokeAsync(ct => throw new InvalidOperationException()))
            .ConfigureAwait(false);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            control.InvokeAsync<int>(ct => throw new InvalidOperationException()))
            .ConfigureAwait(false);
    }

    // Scenario: callback exceptions preserve fault or cancellation state and identity for every overload.
    [WinFormsTheory]
    [InlineData(false, false, InvokeAsyncFailure.Fault)]
    [InlineData(false, false, InvokeAsyncFailure.MatchingToken)]
    [InlineData(false, false, InvokeAsyncFailure.MatchingDefaultToken)]
    [InlineData(false, false, InvokeAsyncFailure.DefaultToken)]
    [InlineData(false, false, InvokeAsyncFailure.DifferentToken)]
    [InlineData(false, true, InvokeAsyncFailure.Fault)]
    [InlineData(false, true, InvokeAsyncFailure.MatchingToken)]
    [InlineData(false, true, InvokeAsyncFailure.MatchingDefaultToken)]
    [InlineData(false, true, InvokeAsyncFailure.DefaultToken)]
    [InlineData(false, true, InvokeAsyncFailure.DifferentToken)]
    [InlineData(true, false, InvokeAsyncFailure.Fault)]
    [InlineData(true, false, InvokeAsyncFailure.MatchingToken)]
    [InlineData(true, false, InvokeAsyncFailure.MatchingDefaultToken)]
    [InlineData(true, false, InvokeAsyncFailure.DefaultToken)]
    [InlineData(true, false, InvokeAsyncFailure.DifferentToken)]
    [InlineData(true, true, InvokeAsyncFailure.Fault)]
    [InlineData(true, true, InvokeAsyncFailure.MatchingToken)]
    [InlineData(true, true, InvokeAsyncFailure.MatchingDefaultToken)]
    [InlineData(true, true, InvokeAsyncFailure.DefaultToken)]
    [InlineData(true, true, InvokeAsyncFailure.DifferentToken)]
    public async Task InvokeAsync_CallbackException_ReportsTaskState(
        bool asynchronous,
        bool hasResult,
        InvokeAsyncFailure failure)
    {
        if (failure is InvokeAsyncFailure.DefaultToken or InvokeAsyncFailure.DifferentToken)
        {
            Assert.True(
                LocalAppContextSwitches.InvokeAsyncFaultOnMismatchedCancellation,
                "The default task-state assertions require the .NET 12 cancellation behavior.");
        }

        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource cancellation = new();
        using CancellationTokenSource otherCancellation = new();
        CancellationToken invocationToken = failure is InvokeAsyncFailure.MatchingDefaultToken
            ? default
            : cancellation.Token;
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int callbackCount = 0;
        Exception expected = failure switch
        {
            InvokeAsyncFailure.Fault => new InvalidOperationException("Callback failed."),
            InvokeAsyncFailure.MatchingToken => new OperationCanceledException(cancellation.Token),
            InvokeAsyncFailure.MatchingDefaultToken => new OperationCanceledException(),
            InvokeAsyncFailure.DefaultToken => new OperationCanceledException(),
            InvokeAsyncFailure.DifferentToken => new OperationCanceledException(otherCancellation.Token),
            _ => throw new ArgumentOutOfRangeException(nameof(failure))
        };

        Task invocation = (asynchronous, hasResult) switch
        {
            (false, false) => control.InvokeAsync((Action)Fail, invocationToken),
            (false, true) => control.InvokeAsync(() => { Fail(); return 42; }, invocationToken),
            (true, false) => control.InvokeAsync(FailAsync, invocationToken),
            (true, true) => control.InvokeAsync(FailAsyncWithResult, invocationToken)
        };

        try
        {
            if (asynchronous)
            {
                await started.Task.WaitAsync(s_invokeAsyncTestTimeout, testCancellation);
                Assert.False(invocation.IsCompleted);
                release.SetResult();
            }

            if (failure is InvokeAsyncFailure.MatchingToken or InvokeAsyncFailure.MatchingDefaultToken)
            {
                OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => invocation.WaitAsync(s_invokeAsyncTestTimeout, testCancellation));
                Assert.True(invocation.IsCanceled);
                Assert.Equal(invocationToken, exception.CancellationToken);
            }
            else
            {
                Exception exception = failure is InvokeAsyncFailure.Fault
                    ? await Assert.ThrowsAsync<InvalidOperationException>(
                        () => invocation.WaitAsync(s_invokeAsyncTestTimeout, testCancellation))
                    : await Assert.ThrowsAnyAsync<OperationCanceledException>(
                        () => invocation.WaitAsync(s_invokeAsyncTestTimeout, testCancellation));
                Assert.Same(expected, exception);
                Assert.True(invocation.IsFaulted);
                Assert.Same(expected, Assert.Single(invocation.Exception.InnerExceptions));
            }

            Assert.Equal(1, callbackCount);
        }
        finally
        {
            release.TrySetResult();
        }

        void Fail()
        {
            callbackCount++;
            throw expected;
        }

        async ValueTask FailAsync(CancellationToken callbackToken)
        {
            Assert.Equal(invocationToken, callbackToken);
            callbackCount++;
            started.TrySetResult();
            await release.Task.WaitAsync(s_invokeAsyncTestTimeout, testCancellation);
            throw expected;
        }

        async ValueTask<int> FailAsyncWithResult(CancellationToken callbackToken)
        {
            await FailAsync(callbackToken);
            return 42;
        }
    }

    // Scenario: cancellation completes a running synchronous callback's task before its result or fault.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task InvokeAsync_SynchronousCallback_CancellationAfterStart(bool hasResult, bool faultAfterCancellation)
    {
        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource cancellation = new();
        using ManualResetEventSlim entered = new();
        using ManualResetEventSlim release = new();
        using ThreadExceptionCapture escapedExceptions = new();
        TaskCompletionSource<bool> finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        InvalidOperationException expected = new("Callback failed after cancellation.");
        int ownerThread = Environment.CurrentManagedThreadId;
        int callbackThread = 0;
        int callbackCount = 0;

        Task invocation = hasResult
            ? control.InvokeAsync(() => { Callback(); return 42; }, cancellation.Token)
            : control.InvokeAsync((Action)Callback, cancellation.Token);
        Task worker = Task.Run(async () =>
        {
            try
            {
                Assert.True(entered.Wait(s_invokeAsyncTestTimeout, testCancellation));
                cancellation.Cancel();
                OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => invocation.WaitAsync(s_invokeAsyncTestTimeout, testCancellation));
                Assert.Equal(cancellation.Token, exception.CancellationToken);
                Assert.True(invocation.IsCanceled);
                Assert.False(finished.Task.IsCompleted);
            }
            finally
            {
                release.Set();
            }
        }, testCancellation);

        try
        {
            await worker.WaitAsync(s_invokeAsyncTestTimeout, testCancellation);
            Assert.True(await finished.Task.WaitAsync(s_invokeAsyncTestTimeout, testCancellation));
            await control.InvokeAsync(static () => { }).WaitAsync(s_invokeAsyncTestTimeout, testCancellation);
            Assert.Equal(0, escapedExceptions.Count);
            Assert.Equal(1, callbackCount);
            Assert.Equal(ownerThread, callbackThread);
            Assert.True(invocation.IsCanceled);
        }
        finally
        {
            release.Set();
            cancellation.Cancel();
            if (!worker.IsCompleted)
            {
                await worker.WaitAsync(s_invokeAsyncTestTimeout, CancellationToken.None);
            }

            if (entered.IsSet)
            {
                await finished.Task.WaitAsync(s_invokeAsyncTestTimeout, CancellationToken.None);
                await control.InvokeAsync(static () => { }).WaitAsync(s_invokeAsyncTestTimeout, CancellationToken.None);
            }
        }

        void Callback()
        {
            callbackCount++;
            callbackThread = Environment.CurrentManagedThreadId;
            entered.Set();
            bool released = release.Wait(s_invokeAsyncTestTimeout);
            finished.TrySetResult(released);
            if (released && faultAfterCancellation)
            {
                throw expected;
            }
        }
    }

    // Scenario: a running asynchronous callback finishes or faults without escaping after its task cancels.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task InvokeAsync_AsyncCallback_CancellationAfterStart(bool hasResult, bool faultAfterCancellation)
    {
        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource cancellation = new();
        using ThreadExceptionCapture escapedExceptions = new();
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        SynchronizationContext? previousContext = SynchronizationContext.Current;
        Assert.NotNull(previousContext);
        AsyncVoidTrackingSynchronizationContext trackingContext = new(previousContext);
        TrackedCallbackSource callback = new();
        InvalidOperationException expected = new("Callback failed after cancellation.");
        CancellationToken receivedToken = default;
        int ownerThread = Environment.CurrentManagedThreadId;
        int callbackThread = 0;
        int callbackCount = 0;
        bool completed = false;
        bool invocationPosted = false;
        SynchronizationContext.SetSynchronizationContext(trackingContext);

        try
        {
            Task invocation = hasResult
                ? control.InvokeAsync(token =>
                {
                    receivedToken = token;
                    callbackThread = Environment.CurrentManagedThreadId;
                    callbackCount++;
                    return callback.AsValueTaskWithResult();
                }, cancellation.Token)
                : control.InvokeAsync(token =>
                {
                    receivedToken = token;
                    callbackThread = Environment.CurrentManagedThreadId;
                    callbackCount++;
                    return callback.AsValueTask();
                }, cancellation.Token);
            invocationPosted = true;

            // Dispatch while the tracking context is installed so the async-void wrapper captures it.
            Application.DoEvents();
            await callback.Registered.WaitAsync(s_invokeAsyncTestTimeout, testCancellation);
            Assert.Equal(cancellation.Token, receivedToken);
            Assert.Equal(1, callbackCount);
            Assert.Equal(ownerThread, callbackThread);
            Assert.False(invocation.IsCompleted);
            cancellation.Cancel();
            OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => invocation.WaitAsync(s_invokeAsyncTestTimeout, testCancellation));
            Assert.Equal(cancellation.Token, exception.CancellationToken);
            Assert.True(invocation.IsCanceled);
            Assert.False(callback.ContinuationCompleted.IsCompleted);

            if (faultAfterCancellation)
            {
                callback.SetException(expected);
            }
            else
            {
                callback.SetResult();
            }

            completed = true;
            await callback.ContinuationCompleted.WaitAsync(s_invokeAsyncTestTimeout, testCancellation);
            await trackingContext.Completion.WaitAsync(s_invokeAsyncTestTimeout, testCancellation);
            await trackingContext.DrainAsync().WaitAsync(s_invokeAsyncTestTimeout, testCancellation);
            Assert.Same(faultAfterCancellation ? expected : null, callback.ObservedException);
            Assert.Equal(0, escapedExceptions.Count);
            Assert.True(invocation.IsCanceled);
            Assert.Equal(1, callbackCount);
        }
        finally
        {
            if (!completed)
            {
                callback.SetResult();
            }

            cancellation.Cancel();
            try
            {
                if (invocationPosted)
                {
                    await trackingContext.DrainAsync().WaitAsync(s_invokeAsyncTestTimeout, CancellationToken.None);
                    await trackingContext.Completion.WaitAsync(s_invokeAsyncTestTimeout, CancellationToken.None);
                    await trackingContext.DrainAsync().WaitAsync(s_invokeAsyncTestTimeout, CancellationToken.None);
                }
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
            }
        }
    }

    // Scenario: cancelling the token after a callback completes does not change its successful result.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task InvokeAsync_Cancellation_AfterCompletion(bool asynchronous, bool hasResult)
    {
        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource cancellation = new();
        int callbackCount = 0;
        Task invocation = InvokeAsyncWithCallback(
            control,
            asynchronous,
            hasResult,
            _ => callbackCount++,
            cancellation.Token);

        await invocation.WaitAsync(s_invokeAsyncTestTimeout, TestContext.Current.CancellationToken);
        cancellation.Cancel();
        Assert.True(invocation.IsCompletedSuccessfully);
        Assert.Equal(1, callbackCount);
        if (hasResult)
        {
            Assert.Equal(42, await (Task<int>)invocation);
        }
    }

    // Scenario: an asynchronous callback can invoke the same control again.
    [WinFormsFact]
    public async Task InvokeAsync_Reentry_Supported()
    {
        using var control = new TestControl();
        control.EnsureHandle();

        bool innerCalled = false;

        await control.InvokeAsync(async ct =>
        {
            await control.InvokeAsync(() => innerCalled = true, ct)
            .ConfigureAwait(false);
        }).ConfigureAwait(false);

        Assert.True(innerCalled);
    }

    // Scenario: concurrent invocations each execute once on the control.
    [WinFormsFact]
    public async Task InvokeAsync_MultipleConcurrentCalls_AreThreadSafe()
    {
        using var control = new TestControl();
        control.EnsureHandle();

        int counter = 0;
        Task[] tasks = new Task[10];

        for (int i = 0; i < tasks.Length; i++)
        {
            tasks[i] = control.InvokeAsync(() => Interlocked.Increment(ref counter));
        }

        await Task.WhenAll(tasks).ConfigureAwait(false);
        Assert.Equal(10, counter);
    }

    private static readonly TimeSpan s_invokeAsyncTestTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    ///  Identifies the exception returned by a callback.
    /// </summary>
    public enum InvokeAsyncFailure
    {
        Fault,
        MatchingToken,
        MatchingDefaultToken,
        DefaultToken,
        DifferentToken
    }

    internal static Task InvokeAsyncWithCallback(
        Control control,
        bool asynchronous,
        bool hasResult,
        Action<CancellationToken> callback,
        CancellationToken cancellationToken)
        => (asynchronous, hasResult) switch
        {
            (false, false) => control.InvokeAsync((Action)(() => callback(cancellationToken)), cancellationToken),
            (false, true) => control.InvokeAsync(() => { callback(cancellationToken); return 42; }, cancellationToken),
            (true, false) => control.InvokeAsync(token => { callback(token); return ValueTask.CompletedTask; }, cancellationToken),
            (true, true) => control.InvokeAsync(token => { callback(token); return ValueTask.FromResult(42); }, cancellationToken)
        };

    /// <summary>
    ///  Tracks completion of a marshaled async-void callback while forwarding to the UI context.
    /// </summary>
    private sealed class AsyncVoidTrackingSynchronizationContext(SynchronizationContext inner) : SynchronizationContext
    {
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Completion => _completion.Task;

        public override void Post(SendOrPostCallback callback, object? state) => inner.Post(callback, state);

        public override void Send(SendOrPostCallback callback, object? state) => inner.Send(callback, state);

        public override void OperationStarted() => inner.OperationStarted();

        public override void OperationCompleted()
        {
            inner.OperationCompleted();
            _completion.TrySetResult();
        }

        public Task DrainAsync()
        {
            TaskCompletionSource drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Post(static state => ((TaskCompletionSource)state!).SetResult(), drained);
            return drained.Task;
        }
    }

    /// <summary>
    ///  Tracks completion consumption by an asynchronous invocation callback.
    /// </summary>
    private sealed class TrackedCallbackSource : IValueTaskSource, IValueTaskSource<int>
    {
        private readonly TaskCompletionSource _registered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _continuationCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private ManualResetValueTaskSourceCore<int> _source = new() { RunContinuationsAsynchronously = true };

        public Task Registered => _registered.Task;

        public Task ContinuationCompleted => _continuationCompleted.Task;

        public Exception? ObservedException { get; private set; }

        public ValueTask AsValueTask() => new(this, _source.Version);

        public ValueTask<int> AsValueTaskWithResult() => new(this, _source.Version);

        public void SetResult() => _source.SetResult(42);

        public void SetException(Exception exception) => _source.SetException(exception);

        public ValueTaskSourceStatus GetStatus(short token) => _source.GetStatus(token);

        public void OnCompleted(
            Action<object?> continuation,
            object? state,
            short token,
            ValueTaskSourceOnCompletedFlags flags)
        {
            _source.OnCompleted(
                _ =>
                {
                    try
                    {
                        continuation(state);
                    }
                    finally
                    {
                        _continuationCompleted.TrySetResult();
                    }
                },
                null,
                token,
                flags);
            _registered.TrySetResult();
        }

        public int GetResult(short token)
        {
            try
            {
                return _source.GetResult(token);
            }
            catch (Exception exception)
            {
                ObservedException = exception;
                throw;
            }
        }

        void IValueTaskSource.GetResult(short token) => GetResult(token);
    }
}
#pragma warning restore xUnit1030 // Do not call ConfigureAwait(false) in test method
#pragma warning restore xUnit1051 // Calls to methods which accept CancellationToken should use TestContext.Current.CancellationToken
