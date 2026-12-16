// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Runtime.ExceptionServices;

namespace System.Windows.Forms.Tests;

// Every WindowsFormsSynchronizationContext created on a thread, every copy of one, and the context installed for the
// shared WinForms test thread all send through that thread's single marshaling control, and Dispose disposes that
// control. Scenarios that dispose a context, pump messages, or install and uninstall contexts therefore run on their
// own new STA thread, whose marshaling control and WinForms thread context belong only to the test.
public partial class WindowsFormsSynchronizationContextTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    [WinFormsFact]
    public void WindowsFormsSynchronizationContext_CreateCopy_Invoke_Success()
    {
        WindowsFormsSynchronizationContext context = new();
        WindowsFormsSynchronizationContext copy = Assert.IsType<WindowsFormsSynchronizationContext>(context.CreateCopy());
        Assert.NotSame(context, copy);

        // Send something.
        object state = new();
        int callCount = 0;
        SendOrPostCallback callback = (actualState) =>
        {
            Assert.Same(state, actualState);
            callCount++;
        };
        copy.Send(callback, state);
        Assert.Equal(1, callCount);

        // Call again.
        copy.Send(callback, state);
        Assert.Equal(2, callCount);
    }

    // Scenario: a copy made on a worker thread keeps sending through the original context's marshaling control, so
    // callbacks it posts and sends run on the thread that created the original context, in the order they were made.
    [WinFormsFact]
    public void WindowsFormsSynchronizationContext_CreateCopy_InvokeFromWorkerThread_RoutesToOwningThread()
    {
        RunOnOwnedStaThread(() =>
        {
            int ownerThreadId = Environment.CurrentManagedThreadId;
            using WindowsFormsSynchronizationContext context = new();
            Control marshalingControl = context.TestAccessor.Dynamic._controlToSendTo;
            WindowsFormsSynchronizationContext copy = null;
            List<(string Name, int ThreadId)> calls = [];

            Worker worker = new(() =>
            {
                copy = Assert.IsType<WindowsFormsSynchronizationContext>(context.CreateCopy());
                copy.Post(_ => calls.Add(("Post", Environment.CurrentManagedThreadId)), null);
                copy.Send(_ => calls.Add(("Send", Environment.CurrentManagedThreadId)), null);
            });

            PumpMessagesUntil(() => worker.IsCompleted);
            worker.Join();

            Assert.NotSame(context, copy);
            Assert.Same(marshalingControl, (Control)copy.TestAccessor.Dynamic._controlToSendTo);
            Assert.NotEqual(ownerThreadId, worker.ThreadId);
            Assert.Equal([("Post", ownerThreadId), ("Send", ownerThreadId)], calls);
        });
    }

    // Scenario: disposing a context disposes the marshaling control it sends through and destroys that control's
    // window. Disposing again, and calling Send or Post on the context or on a copy made after disposal, does nothing.
    [WinFormsFact]
    public void WindowsFormsSynchronizationContext_Dispose_MultipleTimes_Success()
    {
        RunOnOwnedStaThread(() =>
        {
            WindowsFormsSynchronizationContext context = new();
            Control marshalingControl = context.TestAccessor.Dynamic._controlToSendTo;
            Assert.Same(Application.ThreadContext.FromCurrent().MarshallingControl, marshalingControl);
            HWND handle = (HWND)marshalingControl.Handle;
            Assert.True(PInvoke.IsWindow(handle));

            int callCount = 0;
            SendOrPostCallback callback = (state) => callCount++;
            context.Dispose();
            Assert.True(marshalingControl.IsDisposed);
            Assert.False(marshalingControl.IsHandleCreated);
            Assert.False(PInvoke.IsWindow(handle));
            context.Send(callback, new object());
            context.Post(callback, new object());
            DrainPostedMessages();
            Assert.Equal(0, callCount);

            // Call again.
            context.Dispose();
            context.Send(callback, new object());
            Assert.Equal(0, callCount);

            // A copy made after disposal has no marshaling control to send through either.
            WindowsFormsSynchronizationContext copy = Assert.IsType<WindowsFormsSynchronizationContext>(context.CreateCopy());
            copy.Send(callback, new object());
            copy.Post(callback, new object());
            copy.Dispose();
            DrainPostedMessages();
            Assert.Equal(0, callCount);
        });
    }

    public static IEnumerable<TheoryDataRow<object>> Send_TestData()
    {
        yield return new(null);
        yield return new(new object());
    }

    [WinFormsTheory]
    [MemberData(nameof(Send_TestData))]
    public void WindowsFormsSynchronizationContext_Send_InvokeSameThread_Success(object state)
    {
        int callCount = 0;
        SendOrPostCallback callback = (actualState) =>
        {
            Assert.Same(state, actualState);
            callCount++;
        };
        WindowsFormsSynchronizationContext context = new();
        context.Send(callback, state);
        Assert.Equal(1, callCount);

        // Call again.
        context.Send(callback, state);
        Assert.Equal(2, callCount);
    }

    // Scenario: Send from a worker thread runs the callback on the thread that created the context, passes the state
    // through, and returns only after the callback has finished.
    [WinFormsTheory]
    [MemberData(nameof(Send_TestData))]
    public void WindowsFormsSynchronizationContext_Send_InvokeFromWorkerThread_RunsOnOwningThreadBeforeReturning(object state)
    {
        RunOnOwnedStaThread(() =>
        {
            int ownerThreadId = Environment.CurrentManagedThreadId;
            using WindowsFormsSynchronizationContext context = new();
            int callCount = 0;
            int callbackThreadId = 0;
            object receivedState = "not called";
            bool callbackFinishedWhenSendReturned = false;

            Worker worker = new(() =>
            {
                context.Send(
                    actualState =>
                    {
                        receivedState = actualState;
                        callbackThreadId = Environment.CurrentManagedThreadId;
                        callCount++;
                    },
                    state);

                callbackFinishedWhenSendReturned = callCount == 1;
            });

            PumpMessagesUntil(() => worker.IsCompleted);
            worker.Join();

            Assert.True(callbackFinishedWhenSendReturned);
            Assert.Equal(1, callCount);
            Assert.Same(state, receivedState);
            Assert.Equal(ownerThreadId, callbackThreadId);
            Assert.NotEqual(ownerThreadId, worker.ThreadId);
        });
    }

    // Scenario: an exception thrown by a callback sent from a worker thread reaches the worker's Send call rather
    // than the owning thread, which shows that Send waits for the callback instead of queuing it.
    [WinFormsFact]
    public void WindowsFormsSynchronizationContext_Send_InvokeFromWorkerThreadCallbackThrows_RethrowsToCaller()
    {
        RunOnOwnedStaThread(() =>
        {
            int ownerThreadId = Environment.CurrentManagedThreadId;
            using WindowsFormsSynchronizationContext context = new();
            InvalidOperationException thrown = new("Callback failure");
            int callbackThreadId = 0;
            Exception caught = null;

            Worker worker = new(() =>
            {
                caught = Assert.Throws<InvalidOperationException>(() => context.Send(
                    _ =>
                    {
                        callbackThreadId = Environment.CurrentManagedThreadId;
                        throw thrown;
                    },
                    null));
            });

            PumpMessagesUntil(() => worker.IsCompleted);
            worker.Join();

            Assert.Same(thrown, caught);
            Assert.Equal(ownerThreadId, callbackThreadId);
        });
    }

    // Scenario: Send throws once the thread that created the context has exited, and so does Send on a copy, because
    // copies keep the original destination thread. The callback never runs.
    [WinFormsFact]
    public void WindowsFormsSynchronizationContext_Send_InvokeDeletedThread_ThrowsInvalidAsynchronousStateException()
    {
        int callCount = 0;
        SendOrPostCallback callback = (actualState) => callCount++;
        WindowsFormsSynchronizationContext context = null;
        WindowsFormsSynchronizationContext copy = null;
        RunOnOwnedStaThread(() =>
        {
            context = new WindowsFormsSynchronizationContext();
            copy = Assert.IsType<WindowsFormsSynchronizationContext>(context.CreateCopy());
        });

        Assert.Throws<InvalidAsynchronousStateException>(() => context.Send(callback, new object()));
        Assert.Throws<InvalidAsynchronousStateException>(() => copy.Send(callback, new object()));
        Assert.Equal(0, callCount);
    }

    // Scenario: once a context has been disposed, Send does not run the callback and does not throw, however often
    // it is called.
    [WinFormsTheory]
    [MemberData(nameof(Send_TestData))]
    public void WindowsFormsSynchronizationContext_Send_InvokeDisposed_Nop(object state)
    {
        RunOnOwnedStaThread(() =>
        {
            int callCount = 0;
            SendOrPostCallback callback = (actualState) => callCount++;
            WindowsFormsSynchronizationContext context = new();
            context.Dispose();

            context.Send(callback, state);
            Assert.Equal(0, callCount);

            // Call again.
            context.Send(callback, state);
            Assert.Equal(0, callCount);
        });
    }

    public static IEnumerable<TheoryDataRow<object>> Post_TestData()
    {
        yield return new(null);
        yield return new(new object());
    }

    // Scenario: Post from the thread that created the context never runs the callback inline. The callbacks stay
    // queued until that thread pumps messages, then each runs once, on that thread, in posted order, with its state.
    [WinFormsTheory]
    [MemberData(nameof(Post_TestData))]
    public void WindowsFormsSynchronizationContext_Post_InvokeSameThread_Success(object state)
    {
        RunOnOwnedStaThread(() =>
        {
            int ownerThreadId = Environment.CurrentManagedThreadId;
            List<(string Name, object State, int ThreadId)> calls = [];
            using WindowsFormsSynchronizationContext context = new();

            context.Post(actualState => calls.Add(("First", actualState, Environment.CurrentManagedThreadId)), state);
            Assert.Empty(calls);

            // Call again.
            context.Post(actualState => calls.Add(("Second", actualState, Environment.CurrentManagedThreadId)), state);
            Assert.Empty(calls);

            PumpMessagesUntil(() => calls.Count == 2);
            Assert.Equal([("First", state, ownerThreadId), ("Second", state, ownerThreadId)], calls);
        });
    }

    // Scenario: callbacks posted from a worker thread do not run until the thread that created the context pumps
    // messages, then each runs once, on that thread, in posted order, with its own state.
    [WinFormsFact]
    public void WindowsFormsSynchronizationContext_Post_InvokeFromWorkerThread_RunsInPostedOrderOnOwningThread()
    {
        RunOnOwnedStaThread(() =>
        {
            int ownerThreadId = Environment.CurrentManagedThreadId;
            using WindowsFormsSynchronizationContext context = new();
            object[] states = [new object(), null, new object()];
            List<(object State, int ThreadId)> calls = [];
            bool posted = false;

            Worker worker = new(() =>
            {
                foreach (object state in states)
                {
                    context.Post(actualState => calls.Add((actualState, Environment.CurrentManagedThreadId)), state);
                }

                Volatile.Write(ref posted, true);
            });

            // Wait without pumping (a thread join could pump) so the callbacks cannot run before they are all posted.
            Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref posted) || worker.IsCompleted, s_timeout));
            if (!Volatile.Read(ref posted))
            {
                // The worker stopped before posting everything; surface its exception.
                worker.Join();
            }

            Assert.True(Volatile.Read(ref posted));
            Assert.Empty(calls);

            PumpMessagesUntil(() => calls.Count == states.Length);
            worker.Join();
            Assert.Equal([(states[0], ownerThreadId), (states[1], ownerThreadId), (states[2], ownerThreadId)], calls);
            Assert.NotEqual(ownerThreadId, worker.ThreadId);
        });
    }

    // Scenario: once a context has been disposed, Post does not queue or run the callback and does not throw,
    // however often it is called.
    [WinFormsTheory]
    [MemberData(nameof(Send_TestData))]
    public void WindowsFormsSynchronizationContext_Post_InvokeDisposed_Nop(object state)
    {
        RunOnOwnedStaThread(() =>
        {
            int callCount = 0;
            SendOrPostCallback callback = (actualState) => callCount++;
            WindowsFormsSynchronizationContext context = new();
            context.Dispose();

            context.Post(callback, state);
            DrainPostedMessages();
            Assert.Equal(0, callCount);

            // Call again.
            context.Post(callback, state);
            DrainPostedMessages();
            Assert.Equal(0, callCount);
        });
    }

    [WinFormsFact]
    public void WindowsFormsSynchronizationContext_Send_NoDynamicInvoke()
    {
        string stackTrace = null;
        WindowsFormsSynchronizationContext context = new();
        context.Send(_ => { stackTrace = Environment.StackTrace; }, null);

        Assert.NotNull(stackTrace);

        // check that the WindowsFormsSynchronizationContext.Send does not involve DynamicInvoke, for performance reasons.
        // see https://github.com/dotnet/winforms/issues/9965
        Assert.DoesNotContain("System.Delegate.DynamicInvokeImpl", stackTrace);
    }

    // Scenario: on a UI thread with no context or a plain SynchronizationContext, creating a control installs a
    // WindowsFormsSynchronizationContext that sends through the thread's marshaling control, and later controls keep
    // it. Uninstall restores the previous context (a new plain one when there was none) and turns AutoInstall off, so
    // controls created afterwards do not install another context.
    [WinFormsTheory]
    [BoolData]
    public void WindowsFormsSynchronizationContext_Uninstall_AfterControlInstalledContext_RestoresPreviousContext(bool hasPreviousContext)
    {
        RunOnOwnedStaThread(() =>
        {
            SynchronizationContext originalContext = SynchronizationContext.Current;
            bool originalAutoInstall = WindowsFormsSynchronizationContext.AutoInstall;
            SynchronizationContext previousContext = hasPreviousContext ? new SynchronizationContext() : null;
            WindowsFormsSynchronizationContext installedContext = null;
            try
            {
                Assert.Null(originalContext);
                Assert.True(originalAutoInstall);
                SynchronizationContext.SetSynchronizationContext(previousContext);

                using Control first = new();
                installedContext = Assert.IsType<WindowsFormsSynchronizationContext>(SynchronizationContext.Current);
                Assert.Same(
                    Application.ThreadContext.FromCurrent().MarshallingControl,
                    (Control)installedContext.TestAccessor.Dynamic._controlToSendTo);

                using Control second = new();
                Assert.Same(installedContext, SynchronizationContext.Current);

                WindowsFormsSynchronizationContext.Uninstall();
                Assert.False(WindowsFormsSynchronizationContext.AutoInstall);
                SynchronizationContext restoredContext = SynchronizationContext.Current;
                if (hasPreviousContext)
                {
                    Assert.Same(previousContext, restoredContext);
                }
                else
                {
                    Assert.IsType<SynchronizationContext>(restoredContext);
                }

                using Control third = new();
                Assert.Same(restoredContext, SynchronizationContext.Current);
            }
            finally
            {
                WindowsFormsSynchronizationContext.AutoInstall = originalAutoInstall;
                SynchronizationContext.SetSynchronizationContext(originalContext);

                // Release the owned thread's marshaling control now that nothing else on the thread uses it.
                installedContext?.Dispose();
            }
        });
    }

    // Scenario: creating a control never replaces a custom synchronization context that is already current, and
    // Uninstall leaves that context in place while still turning AutoInstall off.
    [WinFormsFact]
    public void WindowsFormsSynchronizationContext_Uninstall_CustomContextCurrent_KeepsCustomContext()
    {
        RunOnOwnedStaThread(() =>
        {
            SynchronizationContext originalContext = SynchronizationContext.Current;
            bool originalAutoInstall = WindowsFormsSynchronizationContext.AutoInstall;
            CustomSynchronizationContext customContext = new();
            try
            {
                SynchronizationContext.SetSynchronizationContext(customContext);

                using Control control = new();
                Assert.Same(customContext, SynchronizationContext.Current);

                WindowsFormsSynchronizationContext.Uninstall();
                Assert.Same(customContext, SynchronizationContext.Current);
                Assert.False(WindowsFormsSynchronizationContext.AutoInstall);
            }
            finally
            {
                WindowsFormsSynchronizationContext.AutoInstall = originalAutoInstall;
                SynchronizationContext.SetSynchronizationContext(originalContext);
            }
        });
    }

    // Scenario: with AutoInstall turned off on a UI thread, creating a control leaves the thread without a
    // synchronization context. The setting is per thread, so a new thread still starts with AutoInstall on.
    [WinFormsFact]
    public void WindowsFormsSynchronizationContext_AutoInstall_SetFalse_ControlCreationDoesNotInstallOnThatThreadOnly()
    {
        RunOnOwnedStaThread(() =>
        {
            SynchronizationContext originalContext = SynchronizationContext.Current;
            bool originalAutoInstall = WindowsFormsSynchronizationContext.AutoInstall;
            try
            {
                WindowsFormsSynchronizationContext.AutoInstall = false;
                Assert.False(WindowsFormsSynchronizationContext.AutoInstall);

                using Control control = new();
                Assert.Null(SynchronizationContext.Current);

                bool otherThreadAutoInstall = false;
                RunOnOwnedStaThread(() => otherThreadAutoInstall = WindowsFormsSynchronizationContext.AutoInstall);
                Assert.True(otherThreadAutoInstall);
            }
            finally
            {
                WindowsFormsSynchronizationContext.AutoInstall = originalAutoInstall;
                SynchronizationContext.SetSynchronizationContext(originalContext);
            }
        });
    }

    // Scenario: when a UI thread with a plain SynchronizationContext starts pumping messages, the message loop
    // installs a WindowsFormsSynchronizationContext for the callbacks it dispatches, then restores the exact previous
    // context when the loop ends and leaves AutoInstall on.
    [WinFormsFact]
    public void WindowsFormsSynchronizationContext_AutoInstall_MessageLoop_InstallsDuringLoopAndRestoresPreviousContext()
    {
        RunOnOwnedStaThread(() =>
        {
            SynchronizationContext originalContext = SynchronizationContext.Current;
            bool originalAutoInstall = WindowsFormsSynchronizationContext.AutoInstall;
            SynchronizationContext previousContext = new();
            SynchronizationContext contextDuringLoop = null;
            Control control = null;
            try
            {
                // Create the target control without installing a context so only the message loop can install one.
                WindowsFormsSynchronizationContext.AutoInstall = false;
                control = new();
                control.CreateControl();
                WindowsFormsSynchronizationContext.AutoInstall = true;
                SynchronizationContext.SetSynchronizationContext(previousContext);

                control.BeginInvoke(() => contextDuringLoop = SynchronizationContext.Current);
                Application.DoEvents();

                Assert.IsType<WindowsFormsSynchronizationContext>(contextDuringLoop);
                Assert.Same(previousContext, SynchronizationContext.Current);
                Assert.True(WindowsFormsSynchronizationContext.AutoInstall);
            }
            finally
            {
                control?.Dispose();
                WindowsFormsSynchronizationContext.AutoInstall = originalAutoInstall;
                SynchronizationContext.SetSynchronizationContext(originalContext);

                // Release the owned thread's marshaling control now that nothing else on the thread uses it.
                (contextDuringLoop as WindowsFormsSynchronizationContext)?.Dispose();
            }
        });
    }

    // Runs the scenario on a new STA thread so the marshaling control and WinForms thread context it creates belong
    // only to the test, then disposes that thread context so it does not linger after the thread exits.
    private static void RunOnOwnedStaThread(Action scenario)
    {
        ExceptionDispatchInfo failure = null;
        Thread thread = new(() =>
        {
            // Report failures from marshaled callbacks instead of showing the default thread exception dialog.
            ThreadExceptionEventHandler handler = (sender, e) => failure ??= ExceptionDispatchInfo.Capture(e.Exception);
            Application.ThreadException += handler;
            try
            {
                scenario();
            }
            catch (Exception ex)
            {
                failure ??= ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                Application.ThreadException -= handler;
                Application.ExitThread();
            }
        })
        {
            IsBackground = true
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        // Allow for a scenario that is itself waiting up to the full timeout before failing.
        Assert.True(thread.Join(s_timeout * 2), "The STA test thread did not finish in time.");
        failure?.Throw();
    }

    // Pumps the current thread's messages until the condition holds, failing after a bounded wait.
    private static void PumpMessagesUntil(Func<bool> condition)
    {
        // Keep the message pump from auto-installing extra contexts on the owned thread.
        bool autoInstall = WindowsFormsSynchronizationContext.AutoInstall;
        WindowsFormsSynchronizationContext.AutoInstall = false;
        try
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            while (!condition())
            {
                Assert.True(stopwatch.Elapsed < s_timeout, "Timed out waiting for marshaled callbacks.");
                Application.DoEvents();
                Thread.Sleep(1);
            }
        }
        finally
        {
            WindowsFormsSynchronizationContext.AutoInstall = autoInstall;
        }
    }

    // Pumps the owned thread until a sentinel callback posted now has run, so any message queued before it has also
    // been dispatched.
    private static void DrainPostedMessages()
    {
        // The sentinel control must not install a context, which would reuse a marshaling control the test disposed.
        bool autoInstall = WindowsFormsSynchronizationContext.AutoInstall;
        WindowsFormsSynchronizationContext.AutoInstall = false;
        try
        {
            using Control sentinel = new();
            sentinel.CreateControl();
            bool sentinelRan = false;
            sentinel.BeginInvoke(() => sentinelRan = true);
            PumpMessagesUntil(() => sentinelRan);
        }
        finally
        {
            WindowsFormsSynchronizationContext.AutoInstall = autoInstall;
        }
    }

    private sealed class CustomSynchronizationContext : SynchronizationContext
    {
    }

    // A background thread that calls into a context; Join rethrows anything the work threw.
    private sealed class Worker
    {
        private readonly Thread _thread;
        private ExceptionDispatchInfo _failure;

        public Worker(Action work)
        {
            _thread = new(() =>
            {
                try
                {
                    work();
                }
                catch (Exception ex)
                {
                    _failure = ExceptionDispatchInfo.Capture(ex);
                }
            })
            {
                IsBackground = true
            };

            _thread.Start();
        }

        public bool IsCompleted => !_thread.IsAlive;

        public int ThreadId => _thread.ManagedThreadId;

        public void Join()
        {
            Assert.True(_thread.Join(s_timeout), "The worker thread did not finish in time.");
            _failure?.Throw();
        }
    }
}
