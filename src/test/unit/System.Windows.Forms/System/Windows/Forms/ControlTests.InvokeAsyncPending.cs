// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Provides the gate harness for testing pending asynchronous control invocations.
/// </summary>
public partial class ControlTests
{
    private static async Task<TInvocation> VerifyPendingInvocationAsync<TInvocation>(
        int suspensionCount,
        Func<TestControl, Func<Task>, Action, CancellationToken, TInvocation> invoke)
        where TInvocation : Task
    {
        using TestControl control = new();
        control.EnsureHandle();
        using CancellationTokenSource deadline =
            CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        CancellationToken cancellationToken = deadline.Token;

        (TaskCompletionSource Reached, TaskCompletionSource Release)[] gates = new (TaskCompletionSource, TaskCompletionSource)[suspensionCount];
        for (int i = 0; i < gates.Length; i++)
        {
            gates[i] = (new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously));
        }

        int nextGate = 0;
        TaskCompletionSource<bool> completedAtCallbackEnd = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool callbackFinished = false;
        TInvocation? invocation = null;
        try
        {
            // Keep the task returned by InvokeAsync, rather than a Task.Run proxy.
            invocation = await Task.Run<TInvocation>(() =>
            {
                Assert.True(control.InvokeRequired);

                return invoke(control, SuspendAsync, FinishCallback, cancellationToken);
            }, cancellationToken).WaitAsync(cancellationToken);

            foreach (var (reached, release) in gates)
            {
                // This continuation runs on the same STA that enters the gate, so the callback
                // must yield before the test can observe the signal and release the gate.
                await Task.WhenAny(reached.Task, invocation).WaitAsync(cancellationToken);
                if (invocation.IsCompleted)
                {
                    await invocation;
                    Assert.Fail("InvokeAsync completed before the callback was released.");
                }

                release.SetResult();
            }

            await invocation.WaitAsync(cancellationToken);
            Assert.True(Volatile.Read(ref callbackFinished), "InvokeAsync finished before the callback reached its end.");
            Assert.False(
                await completedAtCallbackEnd.Task.WaitAsync(cancellationToken),
                "InvokeAsync was already complete at the end of the callback.");

            return invocation;
        }
        finally
        {
            foreach (var (_, release) in gates)
            {
                release.TrySetCanceled();
            }
        }

        Task SuspendAsync()
        {
            var (reached, release) = gates[nextGate++];
            reached.SetResult();

            return release.Task;
        }

        void FinishCallback()
        {
            Assert.NotNull(invocation);
            Volatile.Write(ref callbackFinished, true);
            // Report the check separately so early invocation completion cannot hide it.
            completedAtCallbackEnd.SetResult(invocation.IsCompleted);
        }
    }
}
