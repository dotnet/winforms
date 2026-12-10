// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;
using Microsoft.DotNet.RemoteExecutor;

using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

public class ApplicationContextTests
{
    [WinFormsFact]
    public void Ctor_Default()
    {
        using ApplicationContext context = new();

        Assert.Null(context.MainForm);
        Assert.Null(context.Tag);
    }

    public static IEnumerable<TheoryDataRow<Form>> Ctor_Form_TestData()
    {
        yield return new(null);
        yield return new(new Form());
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_Form_TestData))]
    public void Ctor_Form(Form mainForm)
    {
        using ApplicationContext context = new(mainForm);

        Assert.Same(mainForm, context.MainForm);
        Assert.Null(context.Tag);
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_Form_TestData))]
    public void MainForm_Set_GetReturnsExpected(Form value)
    {
        using ApplicationContext context = new()
        {
            MainForm = value
        };
        Assert.Equal(value, context.MainForm);

        // Set same
        context.MainForm = value;
        Assert.Equal(value, context.MainForm);
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_Form_TestData))]
    public void MainForm_SetWithNonNullOldValue_GetReturnsExpected(Form value)
    {
        using ApplicationContext context = new()
        {
            MainForm = new Form()
        };

        context.MainForm = value;
        Assert.Equal(value, context.MainForm);

        // Set same
        context.MainForm = value;
        Assert.Equal(value, context.MainForm);
    }

    [WinFormsFact]
    public void MainForm_DestroyHandleWithThreadExit_CallsHandler()
    {
        using SubForm mainForm = new();
        using ApplicationContext context = new(mainForm);
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(context, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        context.ThreadExit += handler;

        Assert.NotEqual(IntPtr.Zero, mainForm.Handle);
        Assert.Equal(0, callCount);

        mainForm.OnHandleDestroyed(EventArgs.Empty);
        Assert.Equal(1, callCount);

        // Call again.
        mainForm.OnHandleDestroyed(EventArgs.Empty);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void MainForm_DestroyOldHandleWithThreadExit_CallsHandler()
    {
        using SubForm mainForm = new();
        using SubForm newMainForm = new();
        using ApplicationContext context = new(mainForm)
        {
            MainForm = newMainForm
        };
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(context, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        context.ThreadExit += handler;

        Assert.NotEqual(IntPtr.Zero, mainForm.Handle);
        Assert.Equal(0, callCount);

        Assert.NotEqual(IntPtr.Zero, newMainForm.Handle);
        Assert.Equal(0, callCount);

        mainForm.OnHandleDestroyed(EventArgs.Empty);
        Assert.Equal(0, callCount);

        newMainForm.OnHandleDestroyed(EventArgs.Empty);
        Assert.Equal(1, callCount);

        // Call again.
        mainForm.OnHandleDestroyed(EventArgs.Empty);
        Assert.Equal(1, callCount);

        newMainForm.OnHandleDestroyed(EventArgs.Empty);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void MainForm_ReplacedThenOldFormHandleDestroyed_DoesNotExitThread()
    {
        // Replacing the main form must unhook the former form, so really destroying its native window
        // leaves the context running, while destroying the replacement's window still ends the context.
        using Form oldMainForm = new();
        using Form newMainForm = new();
        using MainFormClosedTrackingContext context = new(oldMainForm);
        int exitCount = 0;
        context.ThreadExit += (sender, e) => exitCount++;

        Assert.NotEqual(IntPtr.Zero, oldMainForm.Handle);
        Assert.NotEqual(IntPtr.Zero, newMainForm.Handle);

        context.MainForm = newMainForm;

        oldMainForm.Dispose();
        Assert.False(oldMainForm.IsHandleCreated);
        Assert.Equal(0, exitCount);
        Assert.Empty(context.ClosedSenders);
        Assert.Same(newMainForm, context.MainForm);
        Assert.False(newMainForm.IsDisposed);

        newMainForm.Dispose();
        Assert.Equal(1, exitCount);
        Assert.Same(newMainForm, Assert.Single(context.ClosedSenders));
    }

    [WinFormsFact]
    public void MainForm_SetToNull_OldFormHandleDestroyedDoesNotExitThread()
    {
        // Clearing the main form must unhook the former form so its window destruction is ignored.
        using Form oldMainForm = new();
        using ApplicationContext context = new(oldMainForm);
        int exitCount = 0;
        context.ThreadExit += (sender, e) => exitCount++;

        Assert.NotEqual(IntPtr.Zero, oldMainForm.Handle);

        context.MainForm = null;
        oldMainForm.Dispose();

        Assert.Equal(0, exitCount);
        Assert.Null(context.MainForm);
    }

    [WinFormsFact]
    public void MainForm_SetSameFormRepeatedly_HandleDestroyedExitsThreadOnce()
    {
        // Re-assigning the current main form must not stack extra destroy subscriptions.
        using Form mainForm = new();
        using MainFormClosedTrackingContext context = new(mainForm);
        context.MainForm = mainForm;
        context.MainForm = mainForm;
        int exitCount = 0;
        context.ThreadExit += (sender, e) => exitCount++;

        Assert.NotEqual(IntPtr.Zero, mainForm.Handle);
        mainForm.Dispose();

        Assert.Equal(1, exitCount);
        Assert.Same(mainForm, Assert.Single(context.ClosedSenders));
    }

    [WinFormsFact]
    public void MainForm_RestoreFormerMainForm_TracksOnlyRestoredForm()
    {
        // Swapping back to the original main form re-attaches it and detaches the interim form.
        using Form firstForm = new();
        using Form interimForm = new();
        using MainFormClosedTrackingContext context = new(firstForm);
        int exitCount = 0;
        context.ThreadExit += (sender, e) => exitCount++;

        Assert.NotEqual(IntPtr.Zero, firstForm.Handle);
        Assert.NotEqual(IntPtr.Zero, interimForm.Handle);

        context.MainForm = interimForm;
        context.MainForm = firstForm;

        interimForm.Dispose();
        Assert.Equal(0, exitCount);
        Assert.Same(firstForm, context.MainForm);

        firstForm.Dispose();
        Assert.Equal(1, exitCount);
        Assert.Same(firstForm, Assert.Single(context.ClosedSenders));
    }

    [Fact]
    public void MainForm_ReplacedDuringRun_ClosingOldFormKeepsMessageLoopRunning()
    {
        // While Application.Run is pumping a context, replacing its main form and closing the original
        // must keep the loop alive; only closing the replacement form ends Application.Run.
        // Disposing the handle enforces the remote timeout and verifies a successful exit code,
        // so a message loop that never exits fails the test instead of hanging it.
        RemoteExecutor.Invoke(() =>
        {
            using Form oldMainForm = new() { ShowInTaskbar = false };
            using Form newMainForm = new() { ShowInTaskbar = false };
            using ApplicationContext context = new(oldMainForm);
            int exitCount = 0;
            int exitCountAfterOldFormClosed = -1;
            Form mainFormAfterOldFormClosed = null;
            context.ThreadExit += (sender, e) => exitCount++;

            oldMainForm.Shown += (sender, e) =>
            {
                newMainForm.Show();
                context.MainForm = newMainForm;
                oldMainForm.Close();

                // Runs from the message loop only if it is still pumping after the old form closed.
                newMainForm.BeginInvoke(() =>
                {
                    exitCountAfterOldFormClosed = exitCount;
                    mainFormAfterOldFormClosed = context.MainForm;
                    newMainForm.Close();
                });
            };

            Application.Run(context);

            Assert.True(oldMainForm.IsDisposed);
            Assert.Equal(0, exitCountAfterOldFormClosed);
            Assert.Same(newMainForm, mainFormAfterOldFormClosed);
            Assert.Equal(1, exitCount);
        }).Dispose();
    }

    [WinFormsFact]
    public void MainForm_RecreateHandleWithThreadExit_DoesNotCallHandler()
    {
        // Recreating the main form's handle really destroys the old window, but the context must not treat that
        // as the main form closing. It must keep listening, so the later final destruction still raises ThreadExit.
        using SubForm mainForm = new();
        using ApplicationContext context = new(mainForm);
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(context, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        context.ThreadExit += handler;
        int handleDestroyedCount = 0;
        mainForm.HandleDestroyed += (sender, e) => handleDestroyedCount++;

        IntPtr originalHandle = mainForm.Handle;
        Assert.NotEqual(IntPtr.Zero, originalHandle);
        Assert.Equal(0, callCount);

        mainForm.RecreateHandle();
        Assert.Equal(1, handleDestroyedCount);
        Assert.True(mainForm.IsHandleCreated);
        Assert.NotEqual(originalHandle, mainForm.Handle);
        Assert.Equal(0, callCount);

        // Call again.
        mainForm.RecreateHandle();
        Assert.Equal(2, handleDestroyedCount);
        Assert.True(mainForm.IsHandleCreated);
        Assert.Equal(0, callCount);

        // Final destruction is not a recreation, so the context reports the main form as closed exactly once.
        mainForm.DestroyHandle();
        Assert.Equal(3, handleDestroyedCount);
        Assert.False(mainForm.IsHandleCreated);
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void MainForm_HandleRecreated_CallsOnMainFormClosedOnlyOnFinalDestruction(bool recreateThroughProperty, bool finalDestroyByDispose)
    {
        // Handle recreation, whether requested directly or caused by changing a style property such as
        // ShowInTaskbar, must never reach OnMainFormClosed. Only the final destruction of the main form, by
        // destroying its handle or disposing it, calls OnMainFormClosed once with the form as the sender.
        using SubForm mainForm = new();
        using MainFormClosedTrackingContext context = new(mainForm);
        int handleDestroyedCount = 0;
        mainForm.HandleDestroyed += (sender, e) => handleDestroyedCount++;

        IntPtr originalHandle = mainForm.Handle;
        Assert.NotEqual(IntPtr.Zero, originalHandle);

        if (recreateThroughProperty)
        {
            mainForm.ShowInTaskbar = !mainForm.ShowInTaskbar;
        }
        else
        {
            mainForm.RecreateHandle();
        }

        Assert.Equal(1, handleDestroyedCount);
        Assert.True(mainForm.IsHandleCreated);
        Assert.NotEqual(originalHandle, mainForm.Handle);
        Assert.Empty(context.MainFormClosedSenders);
        Assert.Equal(0, context.ExitThreadCoreCount);
        Assert.Same(mainForm, context.MainForm);

        if (finalDestroyByDispose)
        {
            mainForm.Dispose();
        }
        else
        {
            mainForm.DestroyHandle();
        }

        Assert.Equal(2, handleDestroyedCount);
        Assert.False(mainForm.IsHandleCreated);
        Assert.Equal([mainForm], context.MainFormClosedSenders);
        Assert.Equal(1, context.ExitThreadCoreCount);
    }

    [WinFormsTheory]
    [BoolData]
    public void MainForm_RecreateHandleInMessageLoop_KeepsLoopRunningUntilFinalClose(bool runWithContext)
    {
        // While a message loop is running for a main form, recreating that form's handle must not end the loop:
        // work posted afterwards is still dispatched and the form stays visible with its new window. Closing the
        // form afterwards is a final destruction, so it ends the loop and Application.Run returns.
        RemoteExecutor.Invoke((runWithContextString) =>
        {
            bool runWithContext = bool.Parse(runWithContextString);

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using Form mainForm = new();
            using MainFormClosedTrackingContext context = runWithContext ? new(mainForm) : null;

            // Work posted after the recreation goes through a different control, so it is queued behind any quit
            // request that a wrongly reported main-form closure would post.
            using Control continuationMarshaler = new();
            _ = continuationMarshaler.Handle;
            List<string> dispatched = [];
            int handleDestroyedCount = 0;
            mainForm.HandleDestroyed += (sender, e) => handleDestroyedCount++;
            IntPtr originalHandle = IntPtr.Zero;
            IntPtr recreatedHandle = IntPtr.Zero;
            bool loopRunningAfterRecreate = false;
            bool visibleAfterRecreate = false;
            int closedCountAfterRecreate = -1;
            int exitCountAfterRecreate = -1;

            mainForm.Shown += (sender, e) =>
            {
                if (dispatched.Count != 0)
                {
                    return;
                }

                dispatched.Add("Shown");
                originalHandle = mainForm.Handle;
                mainForm.BeginInvoke(() =>
                {
                    dispatched.Add("Recreate");
                    mainForm.ShowInTaskbar = !mainForm.ShowInTaskbar;
                    recreatedHandle = mainForm.Handle;
                    continuationMarshaler.BeginInvoke(() =>
                    {
                        dispatched.Add("AfterRecreate");
                        loopRunningAfterRecreate = Application.MessageLoop;
                        visibleAfterRecreate = mainForm.Visible;
                        closedCountAfterRecreate = context?.MainFormClosedSenders.Count ?? 0;
                        exitCountAfterRecreate = context?.ExitThreadCoreCount ?? 0;
                        mainForm.Close();
                    });
                });
            };

            if (runWithContext)
            {
                Application.Run(context);
            }
            else
            {
                Application.Run(mainForm);
            }

            Assert.Equal(["Shown", "Recreate", "AfterRecreate"], dispatched);
            Assert.NotEqual(IntPtr.Zero, originalHandle);
            Assert.NotEqual(IntPtr.Zero, recreatedHandle);
            Assert.NotEqual(originalHandle, recreatedHandle);
            Assert.True(loopRunningAfterRecreate);
            Assert.True(visibleAfterRecreate);
            Assert.Equal(0, closedCountAfterRecreate);
            Assert.Equal(0, exitCountAfterRecreate);
            Assert.Equal(2, handleDestroyedCount);
            Assert.True(mainForm.IsDisposed);
            Assert.False(Application.MessageLoop);
            if (runWithContext)
            {
                Assert.Equal([mainForm], context.MainFormClosedSenders);
                Assert.Equal(1, context.ExitThreadCoreCount);
            }
        }, runWithContext.ToString()).Dispose();
    }

    [WinFormsTheory]
    [StringWithNullData]
    public void Tag_Set_GetReturnsExpected(string value)
    {
        using ApplicationContext context = new()
        {
            Tag = value
        };
        Assert.Equal(value, context.Tag);

        // Set same
        context.Tag = value;
        Assert.Equal(value, context.Tag);
    }

    [WinFormsFact]
    public void Dispose_InvokeWithForm_Success()
    {
        using Form mainForm = new();
        using ApplicationContext context = new(mainForm);
        context.Dispose();
        Assert.Null(context.MainForm);
        Assert.True(mainForm.IsDisposed);

        context.Dispose();
        Assert.Null(context.MainForm);
        Assert.True(mainForm.IsDisposed);
    }

    [WinFormsFact]
    public void Dispose_InvokeWithDisposedForm_Success()
    {
        using Form mainForm = new();
        using ApplicationContext context = new(mainForm);
        mainForm.Dispose();
        Assert.True(mainForm.IsDisposed);

        context.Dispose();
        Assert.Null(context.MainForm);
        Assert.True(mainForm.IsDisposed);

        context.Dispose();
        Assert.Null(context.MainForm);
        Assert.True(mainForm.IsDisposed);
    }

    [WinFormsFact]
    public void Dispose_InvokeWithoutForm_Success()
    {
        using ApplicationContext context = new();
        context.Dispose();
        Assert.Null(context.MainForm);

        context.Dispose();
        Assert.Null(context.MainForm);
    }

    private class TestApplicationContext : ApplicationContext
    {
        public TestApplicationContext() : base()
        {
        }

        public int DisposeCallCount { get; private set; }

        public int ExitThreadCoreCount { get; private set; }

        protected override void Dispose(bool disposing)
        {
            DisposeCallCount++;
            base.Dispose(disposing);
        }

        protected override void ExitThreadCore()
        {
            ExitThreadCoreCount++;
            base.ExitThreadCore();
        }
    }

    [WinFormsFact]
    public void Dispose_Invoke_CallsDisposeDisposing()
    {
        TestApplicationContext context = new();
        context.Dispose();
        context.DisposeCallCount.Should().Be(1);

        // Call again.
        context.Dispose();
        context.DisposeCallCount.Should().Be(2);
    }

    [WinFormsFact]
    public void Dispose_InvokeDisposingWithForm_Success()
    {
        using Form mainForm = new();
        using SubApplicationContext context = new(mainForm);
        context.Dispose(true);
        Assert.Null(context.MainForm);
        Assert.True(mainForm.IsDisposed);

        context.Dispose(true);
        Assert.Null(context.MainForm);
        Assert.True(mainForm.IsDisposed);
    }

    [WinFormsFact]
    public void Dispose_InvokeNotDisposingWithForm_Nop()
    {
        using Form mainForm = new();
        using SubApplicationContext context = new(mainForm);
        context.Dispose(false);
        Assert.Same(mainForm, context.MainForm);
        Assert.False(mainForm.IsDisposed);

        context.Dispose(false);
        Assert.Same(mainForm, context.MainForm);
        Assert.False(mainForm.IsDisposed);
    }

    [WinFormsTheory]
    [BoolData]
    public void Dispose_InvokeDisposingNoForm_Nop(bool disposing)
    {
        using SubApplicationContext context = new();
        context.Dispose(disposing);
        Assert.Null(context.MainForm);

        context.Dispose(disposing);
        Assert.Null(context.MainForm);
    }

    [WinFormsFact]
    public void ExitThread_InvokeWithThreadExit_CallsHandler()
    {
        using ApplicationContext context = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(context, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        context.ThreadExit += handler;

        // Call with handler.
        context.ExitThread();
        Assert.Equal(1, callCount);

        // Call again.
        context.ExitThread();
        Assert.Equal(2, callCount);

        // Remove handler.
        context.ThreadExit -= handler;
        context.ExitThread();
        Assert.Equal(2, callCount);
    }

    [WinFormsFact]
    public void ExitThread_Invoke_CallsExitThreadCore()
    {
        TestApplicationContext context = new();
        context.ExitThread();
        context.ExitThreadCoreCount.Should().Be(1);

        // Call again.
        context.ExitThread();
        context.ExitThreadCoreCount.Should().Be(2);
    }

    [WinFormsFact]
    public void ExitThreadCore_InvokeWithThreadExit_CallsHandler()
    {
        using SubApplicationContext context = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(context, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        context.ThreadExit += handler;

        // Call with handler.
        context.ExitThreadCore();
        Assert.Equal(1, callCount);

        // Call again.
        context.ExitThreadCore();
        Assert.Equal(2, callCount);

        // Remove handler.
        context.ThreadExit -= handler;
        context.ExitThreadCore();
        Assert.Equal(2, callCount);
    }

    public static IEnumerable<TheoryDataRow<object, EventArgs>> OnMainFormClosed_TestData()
    {
        yield return new(null, null);
        yield return new(new object(), new EventArgs());
    }

    [WinFormsTheory]
    [MemberData(nameof(OnMainFormClosed_TestData))]
    public void OnMainFormClosed_InvokeWithThreadExit_CallsHandler(object sender, EventArgs e)
    {
        using SubApplicationContext context = new();
        int callCount = 0;
        EventHandler handler = (actualSender, actualE) =>
        {
            Assert.Same(context, actualSender);
            Assert.Same(EventArgs.Empty, actualE);
            callCount++;
        };
        context.ThreadExit += handler;

        // Call with handler.
        context.OnMainFormClosed(sender, e);
        Assert.Equal(1, callCount);

        // Call again.
        context.OnMainFormClosed(sender, e);
        Assert.Equal(2, callCount);

        // Remove handler.
        context.ThreadExit -= handler;
        context.OnMainFormClosed(sender, e);
        Assert.Equal(2, callCount);
    }

    [WinFormsFact]
    public void ApplicationContext_Subclasses_SuppressFinalizeCall()
    {
        foreach (var type in typeof(ApplicationContext).Assembly.GetTypes().
            Where(type => type == typeof(ApplicationContext) || type.IsSubclassOf(typeof(ApplicationContext))))
        {
            Assert.True(type == typeof(ApplicationContext) || type == Application.s_typeOfModalApplicationContext,
                $"Type {type} is not one of [{typeof(ApplicationContext)}, {Application.s_typeOfModalApplicationContext}]. " +
                $"Consider adding it here and to the ApplicationContext(Form? mainForm) constructor. Or add exclusion to this test (if a new class really needs a finalizer).");
        }
    }

    // Scenario: a context without a main form runs a real message loop until ExitThread is called. ExitThread
    // goes through the overridable ExitThreadCore, raises ThreadExit with the context as sender, ends the loop
    // and the context is disposed during loop teardown.
    [WinFormsFact]
    public async Task ApplicationRun_ContextWithoutMainForm_ExitThreadEndsLoop()
    {
        List<string> events = [];
        object threadExitSender = null;
        bool loopRunningBeforeExit = false;
        RecordingApplicationContext context = new(events);

        await RunOnStaThreadAsync(() =>
        {
            context.ThreadExit += (sender, e) =>
            {
                threadExitSender = sender;
                events.Add("ThreadExit");
            };

            RunUntilIdle(() =>
            {
                loopRunningBeforeExit = Application.MessageLoop;
                context.ExitThread();
                events.Add("ExitThread returned");
            });

            Application.Run(context);
            events.Add("Run returned");
        });

        loopRunningBeforeExit.Should().BeTrue();
        threadExitSender.Should().BeSameAs(context);
        context.MainForm.Should().BeNull();
        events.Should().Equal("ExitThreadCore", "ThreadExit", "ExitThread returned", "Dispose(True)", "Run returned");
    }

    // Scenario: a custom context overrides ExitThreadCore and refuses to exit. ExitThread still calls the
    // override, but ThreadExit is not raised and the message loop keeps dispatching work and reaches another
    // idle turn (so no quit is pending) until the context allows the exit.
    [WinFormsFact]
    public async Task ApplicationRun_ContextOverridingExitThreadCore_KeepsLoopAliveUntilExitAllowed()
    {
        List<string> events = [];
        bool loopRunningAfterRefusedExit = false;
        RecordingApplicationContext context = new(events) { AllowExit = false };

        await RunOnStaThreadAsync(() =>
        {
            context.ThreadExit += (sender, e) => events.Add("ThreadExit");

            RunUntilIdle(() =>
            {
                context.ExitThread();
                SynchronizationContext.Current.Post(_ =>
                {
                    loopRunningAfterRefusedExit = Application.MessageLoop;
                    events.Add("Posted work");
                    RunUntilIdle(() =>
                    {
                        events.Add("Idle");
                        context.AllowExit = true;
                        context.ExitThread();
                        events.Add("ExitThread returned");
                    });
                }, null);
            });

            Application.Run(context);
            events.Add("Run returned");
        });

        loopRunningAfterRefusedExit.Should().BeTrue();
        events.Should().Equal("ExitThreadCore", "Posted work", "Idle", "ExitThreadCore", "ThreadExit", "ExitThread returned", "Dispose(True)", "Run returned");
    }

    // Scenario: a custom context overrides OnMainFormClosed so that closing the main form does not end the
    // message loop. The loop keeps dispatching work and reaches another idle turn (so no quit is pending) after
    // the form is gone, and ends only when the context calls ExitThread.
    [WinFormsFact]
    public async Task ApplicationRun_ContextOverridingOnMainFormClosed_KeepsLoopAliveAfterMainFormCloses()
    {
        List<string> events = [];
        bool loopRunningAfterClose = false;
        bool mainFormDisposedAfterClose = false;
        object mainFormClosedSender = null;
        Form mainForm = null;
        RecordingApplicationContext context = null;

        await RunOnStaThreadAsync(() =>
        {
            mainForm = new Form
            {
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-32000, -32000),
                Size = new Size(100, 100)
            };

            context = new(events, mainForm) { HandleMainFormClosed = false };
            context.MainFormClosed += sender => mainFormClosedSender = sender;
            context.ThreadExit += (sender, e) => events.Add("ThreadExit");

            RunUntilIdle(() =>
            {
                mainForm.Close();
                SynchronizationContext.Current.Post(_ =>
                {
                    loopRunningAfterClose = Application.MessageLoop;
                    mainFormDisposedAfterClose = mainForm.IsDisposed;
                    events.Add("Posted work");
                    RunUntilIdle(() =>
                    {
                        events.Add("Idle");
                        context.ExitThread();
                        events.Add("ExitThread returned");
                    });
                }, null);
            });

            Application.Run(context);
            events.Add("Run returned");
        });

        mainFormClosedSender.Should().BeSameAs(mainForm);
        mainFormDisposedAfterClose.Should().BeTrue();
        loopRunningAfterClose.Should().BeTrue();
        context.MainForm.Should().BeNull();
        events.Should().Equal("OnMainFormClosed", "Posted work", "Idle", "ExitThreadCore", "ThreadExit", "ExitThread returned", "Dispose(True)", "Run returned");
    }

    // Runs the action once, the first time the current thread's message loop becomes idle.
    private static void RunUntilIdle(Action action)
    {
        EventHandler handler = null;
        handler = (sender, e) =>
        {
            Application.Idle -= handler;
            action();
        };

        Application.Idle += handler;
    }

    // Runs a message loop scenario on a dedicated STA thread so that loop teardown, which destroys all
    // WinForms windows on the thread, does not affect the shared test thread. An exception thrown by a loop
    // callback is captured and forces the loop to quit, so it fails the test instead of showing a dialog. If the
    // loop does not end in time, the test forces it to quit so that no loop or window outlives the test.
    private static async Task RunOnStaThreadAsync(Action body)
    {
        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Lock gate = new();
        Control dispatcher = null;
        bool abandoned = false;

        Thread thread = new(() =>
        {
            Control loopDispatcher = null;
            Application.ThreadContext threadContext = null;
            Exception failure = null;
            try
            {
                try
                {
                    lock (gate)
                    {
                        if (abandoned)
                        {
                            throw new OperationCanceledException();
                        }
                    }

                    // A handle-backed control gives the test a queue it can post a forced quit to, even before
                    // the message loop starts.
                    threadContext = Application.ThreadContext.FromCurrent();
                    loopDispatcher = new();
                    loopDispatcher.CreateControl();

                    lock (gate)
                    {
                        if (abandoned)
                        {
                            throw new OperationCanceledException();
                        }

                        dispatcher = loopDispatcher;
                    }

                    Exception loopException = null;
                    Application.ThreadException += (sender, e) =>
                    {
                        loopException ??= e.Exception;
                        Application.ThreadContext.FromCurrent().PostQuit();
                    };

                    body();

                    if (loopException is not null)
                    {
                        throw new InvalidOperationException("The message loop callback threw an exception.", loopException);
                    }
                }
                finally
                {
                    // Normal loop teardown already disposed both; this cleans up if the loop never ran.
                    try
                    {
                        loopDispatcher?.Dispose();
                    }
                    finally
                    {
                        threadContext?.Dispose(postQuit: false);
                    }
                }
            }
            catch (Exception ex)
            {
                failure = ex;
            }

            if (failure is null)
            {
                completion.SetResult();
            }
            else
            {
                completion.SetException(failure);
            }
        })
        {
            IsBackground = true
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        try
        {
            await completion.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
        {
            lock (gate)
            {
                abandoned = true;
                try
                {
                    dispatcher?.BeginInvoke(() => Application.ThreadContext.FromCurrent().PostQuit());
                }
                catch (Exception)
                {
                    // The dispatcher handle is already gone, so the loop has already ended.
                }
            }

            thread.Join(TimeSpan.FromSeconds(10));
            throw;
        }

        thread.Join();
    }

    private sealed class RecordingApplicationContext : ApplicationContext
    {
        private readonly List<string> _events;

        public RecordingApplicationContext(List<string> events, Form mainForm = null) : base(mainForm)
        {
            _events = events;
        }

        public bool AllowExit { get; set; } = true;

        public bool HandleMainFormClosed { get; set; } = true;

        public event Action<object> MainFormClosed;

        protected override void ExitThreadCore()
        {
            _events.Add("ExitThreadCore");
            if (AllowExit)
            {
                base.ExitThreadCore();
            }
        }

        protected override void OnMainFormClosed(object sender, EventArgs e)
        {
            _events.Add("OnMainFormClosed");
            MainFormClosed?.Invoke(sender);
            if (HandleMainFormClosed)
            {
                base.OnMainFormClosed(sender, e);
            }
        }

        protected override void Dispose(bool disposing)
        {
            _events.Add($"Dispose({disposing})");
            base.Dispose(disposing);
        }
    }

    private class SubApplicationContext : ApplicationContext
    {
        public SubApplicationContext() : base()
        {
        }

        public SubApplicationContext(Form mainForm) : base(mainForm)
        {
        }

        public new void Dispose(bool disposing) => base.Dispose(disposing);

        public new void ExitThreadCore() => base.ExitThreadCore();

        public new void OnMainFormClosed(object sender, EventArgs e) => base.OnMainFormClosed(sender, e);
    }

    private class MainFormClosedTrackingContext : ApplicationContext
    {
        public MainFormClosedTrackingContext(Form mainForm) : base(mainForm)
        {
        }

        public List<object> ClosedSenders { get; } = [];

        protected override void OnMainFormClosed(object sender, EventArgs e)
        {
            ClosedSenders.Add(sender);
            base.OnMainFormClosed(sender, e);
        }
    }

    private class SubForm : Form
    {
        public new void OnHandleDestroyed(EventArgs e) => base.OnHandleDestroyed(e);

        public new void RecreateHandle() => base.RecreateHandle();

        public new void DestroyHandle() => base.DestroyHandle();
    }

    private class MainFormClosedTrackingContext : ApplicationContext
    {
        public MainFormClosedTrackingContext(Form mainForm) : base(mainForm)
        {
        }

        public List<object> MainFormClosedSenders { get; } = [];

        public int ExitThreadCoreCount { get; private set; }

        protected override void OnMainFormClosed(object sender, EventArgs e)
        {
            MainFormClosedSenders.Add(sender);
            base.OnMainFormClosed(sender, e);
        }

        protected override void ExitThreadCore()
        {
            ExitThreadCoreCount++;
            base.ExitThreadCore();
        }
    }
}
