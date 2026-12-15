// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

public class ControlInvokeAsyncTaskResultTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);

    // Scenario: a Func<Task> passed to the synchronous generic InvokeAsync overload from a worker thread
    // runs once on the owning UI thread, and the returned task completes with that exact inner task as
    // its value while the inner task is still pending.
    [WinFormsFact]
    public async Task InvokeAsync_FuncTask_ReturnsInnerTaskWithoutAwaitingIt()
    {
        CancellationToken testToken = TestContext.Current.CancellationToken;
        using Control control = new();
        _ = control.Handle;

        TaskCompletionSource inner = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Task>? outer = null;

        // If the overload blocked the UI thread waiting for the inner task, this off-thread timer releases it
        // so the test fails on the pending-state assertion instead of hanging.
        using CancellationTokenSource watchdog = new(s_timeout);
        using CancellationTokenRegistration watchdogRegistration = watchdog.Token.Register(
            () =>
            {
                if (Volatile.Read(ref outer) is not { IsCompletedSuccessfully: true })
                {
                    inner.TrySetCanceled();
                }
            },
            useSynchronizationContext: false);

        int ownerThread = Environment.CurrentManagedThreadId;
        int callbackThread = 0;
        int callbackCount = 0;
        Func<Task> callback = () =>
        {
            callbackCount++;
            callbackThread = Environment.CurrentManagedThreadId;
            return inner.Task;
        };

        try
        {
            await Task.Run(
                () =>
                {
                    Assert.NotEqual(ownerThread, Environment.CurrentManagedThreadId);
                    Volatile.Write(ref outer, control.InvokeAsync(callback, testToken));
                },
                testToken);

            Assert.NotNull(outer);

            // If the overload awaited the inner task, this would time out instead of hanging.
            Task returned = await outer.WaitAsync(s_timeout, testToken);
            watchdogRegistration.Dispose();

            Assert.True(outer.IsCompletedSuccessfully);
            Assert.Same(inner.Task, returned);
            Assert.False(inner.Task.IsCompleted);
            Assert.Equal(1, callbackCount);
            Assert.Equal(ownerThread, callbackThread);

            inner.SetResult();
            await returned.WaitAsync(s_timeout, testToken);
            Assert.Equal(1, callbackCount);
        }
        finally
        {
            // Never leave the inner task pending if an assertion fails early.
            inner.TrySetCanceled();
        }
    }

    // Scenario: a Func<Task<T>> passed to the synchronous generic InvokeAsync overload completes with
    // the inner task itself rather than its eventual value; the value is only available from the inner task.
    [WinFormsFact]
    public async Task InvokeAsync_FuncTaskOfT_ReturnsInnerTaskBeforeItsValueIsAvailable()
    {
        CancellationToken testToken = TestContext.Current.CancellationToken;
        using Control control = new();
        _ = control.Handle;

        TaskCompletionSource<int> inner = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Task<int>>? outer = null;

        // If the overload blocked the UI thread waiting for the inner task, this off-thread timer releases it
        // so the test fails on the pending-state assertion instead of hanging.
        using CancellationTokenSource watchdog = new(s_timeout);
        using CancellationTokenRegistration watchdogRegistration = watchdog.Token.Register(
            () =>
            {
                if (Volatile.Read(ref outer) is not { IsCompletedSuccessfully: true })
                {
                    inner.TrySetCanceled();
                }
            },
            useSynchronizationContext: false);

        int ownerThread = Environment.CurrentManagedThreadId;
        int callbackThread = 0;
        int callbackCount = 0;
        Func<Task<int>> callback = () =>
        {
            callbackCount++;
            callbackThread = Environment.CurrentManagedThreadId;
            return inner.Task;
        };

        try
        {
            Volatile.Write(ref outer, control.InvokeAsync(callback, testToken));
            Assert.NotNull(outer);

            // If the overload awaited the inner task, this would time out instead of hanging.
            Task<int> returned = await outer.WaitAsync(s_timeout, testToken);
            watchdogRegistration.Dispose();

            Assert.True(outer.IsCompletedSuccessfully);
            Assert.Same(inner.Task, returned);
            Assert.False(returned.IsCompleted);
            Assert.Equal(1, callbackCount);
            Assert.Equal(ownerThread, callbackThread);

            inner.SetResult(42);
            Assert.Equal(42, await returned.WaitAsync(s_timeout, testToken));
            Assert.Equal(1, callbackCount);
        }
        finally
        {
            // Never leave the inner task pending if an assertion fails early.
            inner.TrySetCanceled();
        }
    }
}
