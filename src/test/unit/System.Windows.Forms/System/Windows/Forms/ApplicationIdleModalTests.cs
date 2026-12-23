// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.ExceptionServices;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests idle delivery and modal transitions in isolated message loops.
/// </summary>
public class ApplicationIdleModalTests
{
    // Scenario: queued work drains before idle, and removed handlers stay detached on the next idle cycle.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Idle_QueuedWorkAndRemoval_PreserveDeliveryOrder(bool enableComponentManager)
        => RemoteExecutor.Invoke(
            static value => RunOnStaThread(bool.Parse(value), IdleCore),
            enableComponentManager.ToString(),
            new RemoteInvokeOptions { TimeOut = 60_000 }).Dispose();

    private static void IdleCore()
    {
        using Control dispatcher = new();
        using Control secondDispatcher = new();
        _ = dispatcher.Handle;
        _ = secondDispatcher.Handle;
        using ApplicationContext context = new();
        List<string> events = [];
        Thread expectedThread = Thread.CurrentThread;
        bool validEventArguments = true;
        int removedCalls = 0;
        EventHandler removed = (_, _) => removedCalls++;
        EventHandler firstIdle = null!;
        EventHandler lastIdle = null!;
        lastIdle = (sender, e) =>
        {
            validEventArguments &= ReferenceEquals(expectedThread, sender) && ReferenceEquals(EventArgs.Empty, e);
            events.Add("idle again");
            Application.Idle -= lastIdle;
            context.ExitThread();
        };
        firstIdle = (sender, e) =>
        {
            validEventArguments &= ReferenceEquals(expectedThread, sender) && ReferenceEquals(EventArgs.Empty, e);
            events.Add("idle");
            Application.Idle -= firstIdle;
            Application.Idle += lastIdle;
            dispatcher.BeginInvoke(() =>
            {
                events.Add("resumed work");
            });
        };

        Application.Idle += removed;
        Application.Idle += firstIdle;
        try
        {
            Application.Idle -= removed;
            dispatcher.BeginInvoke(() => events.Add("first queued work"));
            secondDispatcher.BeginInvoke(() => events.Add("second queued work"));
            Application.Run(context);
        }
        finally
        {
            Application.Idle -= removed;
            Application.Idle -= firstIdle;
            Application.Idle -= lastIdle;
        }

        Assert.Equal(["first queued work", "second queued work", "idle", "resumed work", "idle again"], events);
        Assert.Equal(0, removedCalls);
        Assert.True(validEventArguments);
    }

    // Scenario: nested dialogs share one modal event pair, and detached handlers are not called by a later dialog.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Modal_NestedDialogsAndRemoval_BracketOnlyOutermostOperation(bool enableComponentManager)
        => RemoteExecutor.Invoke(
            static value => RunOnStaThread(bool.Parse(value), NestedModalCore),
            enableComponentManager.ToString(),
            new RemoteInvokeOptions { TimeOut = 60_000 }).Dispose();

    private static void NestedModalCore()
    {
        using Form outer = new() { ShowInTaskbar = false };
        using Form inner = new() { ShowInTaskbar = false };
        using Form subsequent = new() { ShowInTaskbar = false };
        List<string> events = [];
        List<string> retainedEvents = [];
        Thread expectedThread = Thread.CurrentThread;
        bool validEventArguments = true;
        DialogResult innerResult = DialogResult.None;
        EventHandler enter = (sender, e) =>
        {
            validEventArguments &= ReferenceEquals(expectedThread, sender) && ReferenceEquals(EventArgs.Empty, e);
            events.Add("enter");
        };
        EventHandler leave = (sender, e) =>
        {
            validEventArguments &= ReferenceEquals(expectedThread, sender) && ReferenceEquals(EventArgs.Empty, e);
            events.Add("leave");
        };
        EventHandler retainedEnter = (_, _) => retainedEvents.Add("enter");
        EventHandler retainedLeave = (_, _) => retainedEvents.Add("leave");
        inner.Shown += (_, _) => inner.BeginInvoke(() =>
        {
            events.Add("inner work");
            inner.DialogResult = DialogResult.OK;
        });
        outer.Shown += (_, _) =>
        {
            events.Add("outer shown");
            outer.BeginInvoke(() =>
            {
                events.Add("outer work");
                innerResult = inner.ShowDialog(outer);
                events.Add("inner returned");
                outer.DialogResult = DialogResult.OK;
            });
        };
        outer.FormClosed += (_, _) => events.Add("outer closed");
        subsequent.Shown += (_, _) => subsequent.BeginInvoke(() =>
        {
            events.Add("unsubscribed work");
            subsequent.DialogResult = DialogResult.Cancel;
        });

        Application.EnterThreadModal += enter;
        Application.LeaveThreadModal += leave;
        Application.EnterThreadModal += retainedEnter;
        Application.LeaveThreadModal += retainedLeave;
        try
        {
            Assert.Equal(DialogResult.OK, outer.ShowDialog());
            events.Add("outer returned");
            Assert.Equal(DialogResult.OK, innerResult);
            Assert.Equal(
                ["enter", "outer shown", "outer work", "inner work", "inner returned", "outer closed", "leave", "outer returned"],
                events);
            Assert.Equal(["enter", "leave"], retainedEvents);

            Application.EnterThreadModal -= enter;
            Application.LeaveThreadModal -= leave;
            Assert.Equal(DialogResult.Cancel, subsequent.ShowDialog());
            Assert.Equal(
                ["enter", "outer shown", "outer work", "inner work", "inner returned", "outer closed", "leave", "outer returned", "unsubscribed work"],
                events);
            Assert.Equal(["enter", "leave", "enter", "leave"], retainedEvents);
            Assert.True(validEventArguments);
        }
        finally
        {
            Application.EnterThreadModal -= enter;
            Application.LeaveThreadModal -= leave;
            Application.EnterThreadModal -= retainedEnter;
            Application.LeaveThreadModal -= retainedLeave;
        }
    }

    // Scenario: a failure while showing a modal dialog still leaves modal state before propagating to its caller.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Modal_ShowThrows_StillRaisesLeaveThreadModal(bool enableComponentManager)
        => RemoteExecutor.Invoke(
            static value => RunOnStaThread(bool.Parse(value), ModalFailureCore),
            enableComponentManager.ToString(),
            new RemoteInvokeOptions { TimeOut = 60_000 }).Dispose();

    private static void ModalFailureCore()
    {
        List<string> events = [];
        InvalidOperationException expected = new("The dialog could not be shown.");
        using ThrowingModalForm dialog = new(expected) { ShowInTaskbar = false };
        EventHandler enter = (_, _) => events.Add("enter");
        EventHandler leave = (_, _) => events.Add("leave");

        Application.EnterThreadModal += enter;
        Application.LeaveThreadModal += leave;
        try
        {
            Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => dialog.ShowDialog()));
            Assert.Equal(["enter", "leave"], events);
            Assert.False(dialog.Modal);
            Assert.False(Application.MessageLoop);
        }
        finally
        {
            Application.EnterThreadModal -= enter;
            Application.LeaveThreadModal -= leave;
        }
    }

    private static void RunOnStaThread(bool enableComponentManager, Action action)
    {
        AppContext.SetSwitch("Switch.System.Windows.Forms.EnableMsoComponentManager", enableComponentManager);
        Exception? failure = null;
        Thread thread = new(() =>
        {
            failure = Record.Exception(() =>
            {
                Assert.Equal(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                if (enableComponentManager)
                {
                    Assert.IsType<Application.ComponentThreadContext>(Application.ThreadContext.FromCurrent());
                }
                else
                {
                    Assert.IsType<Application.LightThreadContext>(Application.ThreadContext.FromCurrent());
                }

                action();
            });
        })
        {
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The isolated message loop did not finish.");
        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>
    ///  Fails synchronously when the modal loop tries to display its form.
    /// </summary>
    private sealed class ThrowingModalForm(Exception exception) : Form
    {
        protected override void SetVisibleCore(bool value)
        {
            if (value)
            {
                throw exception;
            }

            base.SetVisibleCore(value);
        }
    }
}
