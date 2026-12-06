// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the lifetime of controls referenced by asynchronous invocations.
/// </summary>
[Collection(nameof(ControlInvokeAsyncLifetimeTests))]
[CollectionDefinition(nameof(ControlInvokeAsyncLifetimeTests), DisableParallelization = true)]
public class ControlInvokeAsyncLifetimeTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern int SetPropW(IntPtr window, string name, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr GetPropW(IntPtr window, string name);

    // Scenario: keeping an invocation task alive retains its control while the task is pending.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task InvokeAsync_PendingTask_RetainsControl(bool asynchronous, bool hasResult)
    {
        int callbackCount = 0;
        string propertyName = $"InvokeAsyncLifetime-{Guid.NewGuid():N}";
        var (invocation, weakControl, cleanupControl, window) = CreatePendingInvocation(
            asynchronous,
            hasResult,
            () => callbackCount++,
            propertyName);

        try
        {
            Assert.False(invocation.IsCompleted);
            GC.Collect();
            Task finalizers = Task.Run(GC.WaitForPendingFinalizers, TestContext.Current.CancellationToken);
            Assert.True(finalizers.Wait(s_timeout, TestContext.Current.CancellationToken));
            GC.Collect();

            Assert.True(weakControl.TryGetTarget(out Control? retained));
            Assert.NotNull(retained);
            Assert.NotEqual(IntPtr.Zero, GetPropW((IntPtr)window, propertyName));
            await invocation.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            Assert.True(invocation.IsCompletedSuccessfully);
            Assert.Equal(1, callbackCount);
            GC.KeepAlive(retained);
        }
        finally
        {
            if (cleanupControl.TryGetTarget(out Control? control))
            {
                control.Dispose();
            }

            if (GetPropW((IntPtr)window, propertyName) != IntPtr.Zero)
            {
                // Cleanup must finish even if the test has been cancelled.
                await Task.Run(GC.WaitForPendingFinalizers, CancellationToken.None)
                    .WaitAsync(s_timeout, CancellationToken.None);
                Application.DoEvents();
            }

            Assert.Equal(IntPtr.Zero, GetPropW((IntPtr)window, propertyName));
            _ = invocation.Exception;
        }
    }

    // Scenario: a successful, cancelled, or faulted invocation task does not keep its disposed control alive.
    [WinFormsTheory]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, true, false)]
    [InlineData(false, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, false, true)]
    public async Task InvokeAsync_CompletedTask_ReleasesControl(
        bool asynchronous,
        bool hasResult,
        bool cancel,
        bool fault)
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        var (invocation, weakControl) = await CompleteAndDisposeControl(
            asynchronous,
            hasResult,
            cancel,
            fault,
            testCancellation);

        Assert.True(await WaitForCollection(weakControl, testCancellation));
        Assert.Equal(cancel, invocation.IsCanceled);
        Assert.Equal(fault, invocation.IsFaulted);
        Assert.Equal(!cancel && !fault, invocation.IsCompletedSuccessfully);
        GC.KeepAlive(invocation);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Task Invocation, WeakReference<Control> Weak, WeakReference<Control> Cleanup, HWND Window)
        CreatePendingInvocation(bool asynchronous, bool hasResult, Action callback, string propertyName)
    {
        Control control = new();
        try
        {
            HWND window = (HWND)control.Handle;
            Assert.NotEqual(0, SetPropW((IntPtr)window, propertyName, (IntPtr)1));
            Task invocation = ControlTests.InvokeAsyncWithCallback(
                control,
                asynchronous,
                hasResult,
                _ => callback(),
                CancellationToken.None);
            return (invocation, new(control), new(control, trackResurrection: true), window);
        }
        catch
        {
            control.Dispose();
            throw;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<(Task Invocation, WeakReference<Control> Weak)> CompleteAndDisposeControl(
        bool asynchronous,
        bool hasResult,
        bool cancel,
        bool fault,
        CancellationToken testCancellation)
    {
        using Control control = new();
        _ = control.Handle;
        using CancellationTokenSource cancellation = new();
        Task invocation = ControlTests.InvokeAsyncWithCallback(
            control,
            asynchronous,
            hasResult,
            _ =>
            {
                if (fault)
                {
                    throw new InvalidOperationException("Callback failed.");
                }
            },
            cancellation.Token);

        if (cancel)
        {
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => invocation.WaitAsync(s_timeout, testCancellation));
        }
        else if (fault)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => invocation.WaitAsync(s_timeout, testCancellation));
        }
        else
        {
            await invocation.WaitAsync(s_timeout, testCancellation);
        }

        await control.InvokeAsync(() => { }, testCancellation).WaitAsync(s_timeout, testCancellation);
        return (invocation, new(control));
    }

    private static async Task<bool> WaitForCollection(WeakReference<Control> weak, CancellationToken cancellationToken)
    {
        const int MaxAttempts = 5;
        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            GC.Collect();
            await Task.Run(GC.WaitForPendingFinalizers, cancellationToken).WaitAsync(s_timeout, cancellationToken);
            GC.Collect();
            if (!IsAlive(weak))
            {
                return true;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool IsAlive(WeakReference<Control> weak) => weak.TryGetTarget(out _);
}
