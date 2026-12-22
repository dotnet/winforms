// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

public class ApplicationDoEventsTests
{
    private const uint FirstMessage = PInvokeCore.WM_APP + 0x0101;
    private const uint SecondMessage = PInvokeCore.WM_APP + 0x0102;
    private const uint ThirdMessage = PInvokeCore.WM_APP + 0x0103;
    private const uint NestedMessage = PInvokeCore.WM_APP + 0x0104;
    private const string ComponentManagerSwitchName = "Switch.System.Windows.Forms.EnableMsoComponentManager";

    [WinFormsFact]
    public void Application_DoEvents_PostedMessages_DispatchedOnceInPostedOrder()
    {
        // Messages posted to a window stay queued until DoEvents pumps them, are then delivered
        // in the order they were posted, and are not delivered again by a later DoEvents call.
        AssertPostedMessagesDispatchedOnceInPostedOrder();
    }

    [WinFormsFact]
    public void Application_DoEvents_MessagePostedByHandler_DispatchedInSameCallAfterQueuedMessages()
    {
        // DoEvents keeps pumping until the queue is empty, so a message posted from inside a handler is
        // delivered by the same call, after the messages that were already queued ahead of it.
        AssertMessagePostedByHandlerDispatchedInSameCall();
    }

    [WinFormsFact]
    public void Application_DoEvents_CalledFromHandler_ReentersAndDispatchesPendingMessagesBeforeHandlerReturns()
    {
        // A handler that calls DoEvents is reentered by the nested pump: messages already queued and a
        // nested action posted by the handler itself both run before the outer handler finishes.
        AssertNestedCallReentersBeforeHandlerReturns();
    }

    [WinFormsFact]
    public void Application_DoEvents_BeginInvokeCallback_RunsInPostedOrderAndCompletes()
    {
        // A BeginInvoke callback is queued as a posted message, so DoEvents runs it in sequence with
        // other posted messages and the asynchronous result is completed afterwards.
        AssertBeginInvokeCallbackRunsInPostedOrder();
    }

    [WinFormsFact]
    public void Application_DoEvents_DispatchesMessagesWithoutRaisingIdle()
    {
        // DoEvents returns as soon as the queue is drained; unlike a running message loop it does not
        // perform idle processing, whether or not there was anything to dispatch.
        AssertDispatchesWithoutRaisingIdle();
    }

    [Fact]
    public void Application_DoEvents_ComponentManagerEnabled_DispatchesReentersAndSkipsIdle()
    {
        // With the Office component manager enabled DoEvents is pumped by a different loop, which must keep
        // the same ordering, reentrancy, and no-idle behavior. The switch is read once per process, so the
        // scenarios run in a child process that enables it before any message loop is created.
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            AppContext.SetSwitch(ComponentManagerSwitchName, isEnabled: true);
            Assert.IsType<Application.ComponentThreadContext>(Application.ThreadContext.FromCurrent());

            AssertPostedMessagesDispatchedOnceInPostedOrder();
            AssertMessagePostedByHandlerDispatchedInSameCall();
            AssertNestedCallReentersBeforeHandlerReturns();
            AssertBeginInvokeCallbackRunsInPostedOrder();
            AssertDispatchesWithoutRaisingIdle();
        });

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    [Theory]
    [BoolData]
    public void Application_DoEvents_QuitMessage_DispatchesEarlierMessagesAndLeavesQuitQueued(bool useComponentManager)
    {
        // When DoEvents retrieves a quit request it tears down the thread's WinForms windows and stops pumping,
        // but it posts the quit again so an outer message loop still exits with the same code. Run in a child
        // process so destroying every WinForms window on the calling thread cannot affect other tests.
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static (useComponentManagerString) =>
        {
            AppContext.SetSwitch(ComponentManagerSwitchName, bool.Parse(useComponentManagerString));
            Assert.IsType(
                bool.Parse(useComponentManagerString)
                    ? typeof(Application.ComponentThreadContext)
                    : typeof(Application.LightThreadContext),
                Application.ThreadContext.FromCurrent());

            // A shown top-level form is one of the thread windows that quit processing disposes.
            using Form form = new()
            {
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-32000, -32000)
            };
            form.Show();
            Assert.True(PInvoke.IsWindowVisible(form));

            using RecordingControl control = new();
            control.CreateControl();

            Post(control, FirstMessage);
            PInvoke.PostQuitMessage(42);

            Application.DoEvents();

            Assert.Equal(["First"], control.Log);
            Assert.True(form.IsDisposed);
            Assert.True(TryRemoveQuitMessage(out WPARAM exitCode));
            Assert.Equal(42u, (uint)exitCode);
            Assert.False(TryRemoveQuitMessage(out _));
        }, useComponentManager.ToString());

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    private static void AssertPostedMessagesDispatchedOnceInPostedOrder()
    {
        using RecordingControl control = new();
        control.CreateControl();

        Post(control, FirstMessage);
        Post(control, SecondMessage);
        Post(control, ThirdMessage);
        Assert.Empty(control.Log);

        Application.DoEvents();
        Assert.Equal(["First", "Second", "Third"], control.Log);

        Application.DoEvents();
        Assert.Equal(["First", "Second", "Third"], control.Log);
    }

    private static void AssertMessagePostedByHandlerDispatchedInSameCall()
    {
        using RecordingControl control = new();
        control.CreateControl();
        control.OnMessage = message =>
        {
            if (message == FirstMessage)
            {
                Post(control, NestedMessage);
            }
        };

        Post(control, FirstMessage);
        Post(control, SecondMessage);

        Application.DoEvents();

        Assert.Equal(["First", "Second", "Nested"], control.Log);
    }

    private static void AssertNestedCallReentersBeforeHandlerReturns()
    {
        using RecordingControl control = new();
        control.CreateControl();
        int depth = 0;
        List<string> order = [];
        List<int> depthWhenHandled = [];
        control.OnMessage = message =>
        {
            depthWhenHandled.Add(depth);
            if (message != FirstMessage)
            {
                order.Add(RecordingControl.NameOf(message));
                return;
            }

            order.Add("First:start");
            depth++;
            Post(control, NestedMessage);
            Application.DoEvents();
            depth--;
            order.Add("First:end");
        };

        Post(control, FirstMessage);
        Post(control, SecondMessage);

        Application.DoEvents();

        Assert.Equal(["First:start", "Second", "Nested", "First:end"], order);
        Assert.Equal([0, 1, 1], depthWhenHandled);
        Assert.Equal(0, depth);
    }

    private static void AssertBeginInvokeCallbackRunsInPostedOrder()
    {
        using RecordingControl control = new();
        control.CreateControl();

        Post(control, FirstMessage);
        IAsyncResult result = control.BeginInvoke(() => control.Log.Add("Callback"));
        Post(control, SecondMessage);

        Assert.False(result.IsCompleted);
        Assert.Empty(control.Log);

        Application.DoEvents();

        Assert.Equal(["First", "Callback", "Second"], control.Log);
        Assert.True(result.IsCompleted);
        control.EndInvoke(result);
    }

    private static void AssertDispatchesWithoutRaisingIdle()
    {
        using RecordingControl control = new();
        control.CreateControl();
        int idleCount = 0;
        EventHandler idle = (sender, e) => idleCount++;

        Application.Idle += idle;
        try
        {
            Post(control, FirstMessage);
            Application.DoEvents();
            Assert.Equal(["First"], control.Log);

            Application.DoEvents();
            Assert.Equal(["First"], control.Log);
        }
        finally
        {
            Application.Idle -= idle;
        }

        Assert.Equal(0, idleCount);
    }

    private static unsafe bool TryRemoveQuitMessage(out WPARAM exitCode)
    {
        MSG message;
        bool found = PInvokeCore.PeekMessage(
            &message, HWND.Null, PInvokeCore.WM_QUIT, PInvokeCore.WM_QUIT, PEEK_MESSAGE_REMOVE_TYPE.PM_REMOVE);
        exitCode = found ? message.wParam : default;
        return found;
    }

    private static void Post(Control control, uint message)
        => Assert.True(PInvokeCore.PostMessage(control, message));

    private sealed class RecordingControl : Control
    {
        public List<string> Log { get; } = [];

        public Action<uint>? OnMessage { get; set; }

        public static string NameOf(uint message) => message switch
        {
            FirstMessage => "First",
            SecondMessage => "Second",
            ThirdMessage => "Third",
            NestedMessage => "Nested",
            _ => throw new ArgumentOutOfRangeException(nameof(message))
        };

        protected override void WndProc(ref Message m)
        {
            uint message = (uint)m.Msg;
            if (message is >= FirstMessage and <= NestedMessage)
            {
                Log.Add(NameOf(message));
                OnMessage?.Invoke(message);
                return;
            }

            base.WndProc(ref m);
        }
    }
}
