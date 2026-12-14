// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Microsoft.DotNet.RemoteExecutor;
using Moq;

namespace System.Windows.Forms.Tests;

public class CommonDialogTests
{
    [WinFormsFact]
    public void Ctor_Default()
    {
        using SubCommonDialog dialog = new();
        Assert.True(dialog.CanRaiseEvents);
        Assert.Null(dialog.Container);
        Assert.False(dialog.DesignMode);
        Assert.NotNull(dialog.Events);
        Assert.Same(dialog.Events, dialog.Events);
        Assert.Null(dialog.Container);
        Assert.Null(dialog.Site);
        Assert.Null(dialog.Tag);
    }

    [WinFormsTheory]
    [StringWithNullData]
    public void Tag_Set_GetReturnsExpected(object value)
    {
        using SubCommonDialog dialog = new()
        {
            Tag = value
        };
        Assert.Same(value, dialog.Tag);

        // Set same.
        dialog.Tag = value;
        Assert.Same(value, dialog.Tag);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void OnHelpRequest_Invoke_CallsHelpRequest(EventArgs eventArgs)
    {
        using SubCommonDialog dialog = new();

        // No handler.
        dialog.OnHelpRequest(eventArgs);

        // Handler.
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(dialog, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        dialog.HelpRequest += handler;
        dialog.OnHelpRequest(eventArgs);
        Assert.Equal(1, callCount);

        // Should not call if the handler is removed.
        dialog.HelpRequest -= handler;
        dialog.OnHelpRequest(eventArgs);
        Assert.Equal(1, callCount);
    }

    public static IEnumerable<TheoryDataRow<int>> HookProc_TestData()
    {
        yield return new((int)PInvokeCore.WM_INITDIALOG);
        yield return new((int)PInvokeCore.WM_SETFOCUS);

        const int CDM_SETDEFAULTFOCUS = (int)PInvokeCore.WM_USER + 0x51;
        yield return new(CDM_SETDEFAULTFOCUS);

        yield return new(0);
        yield return new(-1);
    }

    [WinFormsTheory]
    [MemberData(nameof(HookProc_TestData))]
    public void HookProc_Invoke_ReturnsZero(int msg)
    {
        using SubCommonDialog dialog = new();
        Assert.Equal(IntPtr.Zero, dialog.HookProc(IntPtr.Zero, msg, IntPtr.Zero, IntPtr.Zero));
    }

    [WinFormsTheory]
    [InlineData(true, DialogResult.OK)]
    [InlineData(false, DialogResult.Cancel)]
    public void ShowDialog_NoOwner_ReturnsExpected(bool runDialogResult, DialogResult expectedDialogResult)
    {
        using SubCommonDialog dialog = new()
        {
            RunDialogResult = runDialogResult
        };
        Assert.Equal(expectedDialogResult, dialog.ShowDialog());
        Assert.Equal(expectedDialogResult, dialog.ShowDialog(null));
    }

    [WinFormsTheory]
    [InlineData(true, DialogResult.OK)]
    [InlineData(false, DialogResult.Cancel)]
    public void ShowDialog_NonControlOwner_ReturnsExpected(bool runDialogResult, DialogResult expectedDialogResult)
    {
        using SubCommonDialog dialog = new()
        {
            RunDialogResult = runDialogResult
        };
        var owner = new Mock<IWin32Window>(MockBehavior.Strict);
        owner
            .Setup(o => o.Handle)
            .Returns(IntPtr.Zero);
        Assert.Equal(expectedDialogResult, dialog.ShowDialog(owner.Object));
    }

    [WinFormsTheory(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    [InlineData(true, DialogResult.OK)]
    [InlineData(false, DialogResult.Cancel)]
    public void ShowDialog_NonControlOwnerWithVisualStyles_ReturnsExpected(bool runDialogResultParam, DialogResult expectedDialogResultParam)
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        RemoteExecutor.Invoke((runDialogResultString, expectedDialogResultString) =>
        {
            bool runDialogResult = bool.Parse(runDialogResultString);
            DialogResult expectedDialogResult = (DialogResult)Enum.Parse(typeof(DialogResult), expectedDialogResultString);

            Application.EnableVisualStyles();

            using SubCommonDialog dialog = new()
            {
                RunDialogResult = runDialogResult
            };
            var owner = new Mock<IWin32Window>(MockBehavior.Strict);
            owner
                .Setup(o => o.Handle)
                .Returns(IntPtr.Zero);
            Assert.Equal(expectedDialogResult, dialog.ShowDialog(owner.Object));
        }, runDialogResultParam.ToString(), expectedDialogResultParam.ToString()).Dispose();
    }

    [WinFormsTheory]
    [InlineData(true, DialogResult.OK)]
    [InlineData(false, DialogResult.Cancel)]
    public void ShowDialog_ControlOwner_ReturnsExpected(bool runDialogResult, DialogResult expectedDialogResult)
    {
        using SubCommonDialog dialog = new()
        {
            RunDialogResult = runDialogResult
        };
        using Control owner = new();
        Assert.Equal(expectedDialogResult, dialog.ShowDialog(owner));
    }

    [WinFormsTheory(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    [InlineData(true, DialogResult.OK)]
    [InlineData(false, DialogResult.Cancel)]
    public void ShowDialog_ControlOwnerWithVisualStyles_ReturnsExpected(bool runDialogResultParam, DialogResult expectedDialogResultParam)
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        RemoteExecutor.Invoke((runDialogResultString, expectedDialogResultString) =>
        {
            bool runDialogResult = bool.Parse(runDialogResultString);
            DialogResult expectedDialogResult = (DialogResult)Enum.Parse(typeof(DialogResult), expectedDialogResultString);

            Application.EnableVisualStyles();

            using SubCommonDialog dialog = new()
            {
                RunDialogResult = runDialogResult
            };
            using Control owner = new();
            Assert.Equal(expectedDialogResult, dialog.ShowDialog(owner));
        }, runDialogResultParam.ToString(), expectedDialogResultParam.ToString()).Dispose();
    }

    [WinFormsTheory]
    [InlineData(true, DialogResult.OK)]
    [InlineData(false, DialogResult.Cancel)]
    public void ShowDialog_ControlOwnerWithHandle_ReturnsExpected(bool runDialogResult, DialogResult expectedDialogResult)
    {
        using SubCommonDialog dialog = new()
        {
            RunDialogResult = runDialogResult
        };
        using Control owner = new();
        Assert.NotEqual(IntPtr.Zero, owner.Handle);
        Assert.Equal(expectedDialogResult, dialog.ShowDialog(owner));
    }

    [WinFormsTheory(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    [InlineData(true, DialogResult.OK)]
    [InlineData(false, DialogResult.Cancel)]
    public void ShowDialog_ControlOwnerWithHandleWithVisualStyles_ReturnsExpected(bool runDialogResultParam, DialogResult expectedDialogResultParam)
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        RemoteExecutor.Invoke((runDialogResultString, expectedDialogResultString) =>
        {
            bool runDialogResult = bool.Parse(runDialogResultString);
            DialogResult expectedDialogResult = (DialogResult)Enum.Parse(typeof(DialogResult), expectedDialogResultString);

            Application.EnableVisualStyles();

            using SubCommonDialog dialog = new()
            {
                RunDialogResult = runDialogResult
            };
            using Control owner = new();
            Assert.NotEqual(IntPtr.Zero, owner.Handle);
            Assert.Equal(expectedDialogResult, dialog.ShowDialog(owner));
        }, runDialogResultParam.ToString(), expectedDialogResultParam.ToString()).Dispose();
    }

    [WinFormsFact]
    public void ShowDialog_NonControlOwnerWithHandle_ThrowsWin32Exception()
    {
        using SubCommonDialog dialog = new();
        var owner = new Mock<IWin32Window>(MockBehavior.Strict);
        owner
            .Setup(o => o.Handle)
            .Returns(1);
        Assert.Throws<Win32Exception>(() => dialog.ShowDialog(owner.Object));
    }

    [WinFormsFact]
    public void OwnerWndProc_HelpMessage_CallsHelpRequest()
    {
        using SubCommonDialog dialog = new();
        FieldInfo field = typeof(CommonDialog).GetField("s_helpMessage", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(field);

        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(dialog, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        dialog.HelpRequest += handler;
        Assert.Equal(IntPtr.Zero, dialog.OwnerWndProc(IntPtr.Zero, (int)(MessageId)field.GetValue(null), IntPtr.Zero, IntPtr.Zero));
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void OwnerWndProc_NonHelpMessage_DoesNotCallHelpRequest()
    {
        using SubCommonDialog dialog = new();
        FieldInfo field = typeof(CommonDialog).GetField("s_helpMessage", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(field);

        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(dialog, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        dialog.HelpRequest += handler;
        Assert.Equal(IntPtr.Zero, dialog.OwnerWndProc(IntPtr.Zero, (int)(MessageId)field.GetValue(null) + 1, IntPtr.Zero, IntPtr.Zero));
        Assert.Equal(0, callCount);
    }

    // Scenario: a control owner is subclassed only while RunDialog runs. During that time the dialog
    // intercepts the common dialog help message and forwards every other message to the owner,
    // all within a single modal loop; afterwards the owner's window procedure is restored.
    [WinFormsTheory]
    [InlineData(true, DialogResult.OK)]
    [InlineData(false, DialogResult.Cancel)]
    public void ShowDialog_ControlOwnerWithHandle_HooksOwnerOnlyWhileRunDialogRuns(bool runDialogResult, DialogResult expectedDialogResult)
    {
        using MessageRecordingControl owner = new();
        HWND ownerHwnd = owner.HWND;
        Assert.False(ownerHwnd.IsNull);
        nint originalWndProc = PInvokeCore.GetWindowLong(ownerHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC);
        MessageId helpMessage = PInvoke.RegisterWindowMessage("commdlg_help");
        int helpRequestCount = 0;
        object helpSender = null;
        EventArgs helpEventArgs = null;
        using ModalEventCounter modalEvents = new();

        // Record the arguments here and assert after SendMessage returns, so an assertion failure is not
        // swallowed by the owner window procedure's exception handling.
        using SubCommonDialog dialog = new();
        dialog.HelpRequest += (sender, e) =>
        {
            helpSender = sender;
            helpEventArgs = e;
            helpRequestCount++;
        };

        dialog.RunDialogCallback = hwndOwner =>
        {
            Assert.Equal((nint)ownerHwnd, hwndOwner);
            Assert.NotEqual(originalWndProc, PInvokeCore.GetWindowLong(ownerHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
            Assert.Equal(1, modalEvents.EnterCount);
            Assert.Equal(0, modalEvents.LeaveCount);

            Assert.Equal(ForwardedResult, (nint)PInvokeCore.SendMessage(owner, s_forwardedMessage, (WPARAM)(nuint)ForwardedWParam, ForwardedLParam));
            Assert.Contains((int)s_forwardedMessage, owner.Messages);
            Assert.Equal(ForwardedWParam, owner.ForwardedWParamReceived);
            Assert.Equal(ForwardedLParam, owner.ForwardedLParamReceived);

            PInvokeCore.SendMessage(owner, helpMessage);
            Assert.Equal(1, helpRequestCount);
            Assert.Same(dialog, helpSender);
            Assert.Same(EventArgs.Empty, helpEventArgs);
            Assert.DoesNotContain((int)helpMessage, owner.Messages);

            return runDialogResult;
        };

        Assert.Equal(expectedDialogResult, dialog.ShowDialog(owner));
        Assert.Equal(1, dialog.RunDialogCallCount);
        Assert.Equal(originalWndProc, PInvokeCore.GetWindowLong(ownerHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
        Assert.Equal(1, modalEvents.EnterCount);
        Assert.Equal(1, modalEvents.LeaveCount);

        // Once unhooked, the help message reaches the owner and no longer raises HelpRequest.
        PInvokeCore.SendMessage(owner, helpMessage);
        Assert.Equal(1, helpRequestCount);
        Assert.Contains((int)helpMessage, owner.Messages);
    }

    // Scenario: a control owner without a handle gets its handle created, and that handle is the one passed to RunDialog.
    [WinFormsFact]
    public void ShowDialog_ControlOwnerWithoutHandle_CreatesAndPassesOwnerHandle()
    {
        using Control owner = new();
        Assert.False(owner.IsHandleCreated);
        IntPtr receivedOwner = IntPtr.Zero;
        using SubCommonDialog dialog = new()
        {
            RunDialogCallback = hwndOwner =>
            {
                receivedOwner = hwndOwner;
                return true;
            }
        };

        Assert.Equal(DialogResult.OK, dialog.ShowDialog(owner));
        Assert.True(owner.IsHandleCreated);
        Assert.Equal(owner.Handle, receivedOwner);
        Assert.Equal(1, dialog.RunDialogCallCount);
    }

    // Scenario: a non-control IWin32Window with a real window handle is used directly as the owner,
    // subclassed while RunDialog runs and restored afterwards.
    [WinFormsFact]
    public void ShowDialog_NonControlOwnerWithValidHandle_UsesAndRestoresOwnerHandle()
    {
        using Control window = new();
        HWND windowHwnd = window.HWND;
        nint originalWndProc = PInvokeCore.GetWindowLong(windowHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC);
        Mock<IWin32Window> owner = new(MockBehavior.Strict);
        owner
            .Setup(o => o.Handle)
            .Returns((nint)windowHwnd);

        using SubCommonDialog dialog = new()
        {
            RunDialogCallback = hwndOwner =>
            {
                Assert.Equal((nint)windowHwnd, hwndOwner);
                Assert.NotEqual(originalWndProc, PInvokeCore.GetWindowLong(windowHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
                return true;
            }
        };

        Assert.Equal(DialogResult.OK, dialog.ShowDialog(owner.Object));
        Assert.Equal(1, dialog.RunDialogCallCount);
        Assert.Equal(originalWndProc, PInvokeCore.GetWindowLong(windowHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
    }

    // Scenario: when RunDialog throws, the exception propagates, the owner is unhooked, the modal loop
    // is left, and the same dialog instance can be shown again.
    [WinFormsFact]
    public void ShowDialog_RunDialogThrows_RestoresOwnerAndAllowsReuse()
    {
        using MessageRecordingControl owner = new();
        HWND ownerHwnd = owner.HWND;
        nint originalWndProc = PInvokeCore.GetWindowLong(ownerHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC);
        MessageId helpMessage = PInvoke.RegisterWindowMessage("commdlg_help");
        int helpRequestCount = 0;
        InvalidOperationException expected = new("RunDialog failed.");
        using ModalEventCounter modalEvents = new();

        using SubCommonDialog dialog = new()
        {
            RunDialogCallback = hwndOwner => throw expected
        };
        dialog.HelpRequest += (sender, e) => helpRequestCount++;

        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => dialog.ShowDialog(owner)));
        Assert.Equal(1, dialog.RunDialogCallCount);
        Assert.Equal(originalWndProc, PInvokeCore.GetWindowLong(ownerHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
        Assert.Equal(1, modalEvents.EnterCount);
        Assert.Equal(1, modalEvents.LeaveCount);

        PInvokeCore.SendMessage(owner, helpMessage);
        Assert.Equal(0, helpRequestCount);
        Assert.Contains((int)helpMessage, owner.Messages);

        // The reentrancy guard was reset, so a subsequent call runs the dialog again.
        dialog.RunDialogCallback = hwndOwner => true;
        Assert.Equal(DialogResult.OK, dialog.ShowDialog(owner));
        Assert.Equal(2, dialog.RunDialogCallCount);
        Assert.Equal(originalWndProc, PInvokeCore.GetWindowLong(ownerHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
        Assert.Equal(2, modalEvents.EnterCount);
        Assert.Equal(2, modalEvents.LeaveCount);
    }

    // Scenario: showing the same dialog again while it is already running returns Cancel without
    // resolving the new owner, running the dialog, or touching the existing owner subclass.
    [WinFormsTheory]
    [InlineData(true, DialogResult.OK)]
    [InlineData(false, DialogResult.Cancel)]
    public void ShowDialog_Reentrant_ReturnsCancelWithoutRunningDialogAgain(bool runDialogResult, DialogResult expectedDialogResult)
    {
        using Control owner = new();
        HWND ownerHwnd = owner.HWND;
        nint originalWndProc = PInvokeCore.GetWindowLong(ownerHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC);
        Mock<IWin32Window> nestedOwner = new(MockBehavior.Strict);
        nestedOwner
            .Setup(o => o.Handle)
            .Returns(IntPtr.Zero);
        using ModalEventCounter modalEvents = new();
        using SubCommonDialog dialog = new();

        bool reentered = false;
        nint hookedWndProc = 0;
        nint wndProcAfterNestedCalls = 0;
        DialogResult nestedWithOwnerResult = DialogResult.None;
        DialogResult nestedWithoutOwnerResult = DialogResult.None;
        int enterCountAfterNestedCalls = -1;
        int leaveCountAfterNestedCalls = -1;

        dialog.RunDialogCallback = hwndOwner =>
        {
            // Only the outermost call reenters, so a broken guard fails the assertions below instead of recursing.
            if (reentered)
            {
                return false;
            }

            reentered = true;
            hookedWndProc = PInvokeCore.GetWindowLong(ownerHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC);
            nestedWithOwnerResult = dialog.ShowDialog(nestedOwner.Object);
            nestedWithoutOwnerResult = dialog.ShowDialog();
            wndProcAfterNestedCalls = PInvokeCore.GetWindowLong(ownerHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC);
            enterCountAfterNestedCalls = modalEvents.EnterCount;
            leaveCountAfterNestedCalls = modalEvents.LeaveCount;
            return runDialogResult;
        };

        Assert.Equal(expectedDialogResult, dialog.ShowDialog(owner));
        Assert.Equal(DialogResult.Cancel, nestedWithOwnerResult);
        Assert.Equal(DialogResult.Cancel, nestedWithoutOwnerResult);
        Assert.Equal(1, dialog.RunDialogCallCount);
        nestedOwner.Verify(o => o.Handle, Times.Never());
        Assert.NotEqual(originalWndProc, hookedWndProc);
        Assert.Equal(hookedWndProc, wndProcAfterNestedCalls);
        Assert.Equal(1, enterCountAfterNestedCalls);
        Assert.Equal(0, leaveCountAfterNestedCalls);
        Assert.Equal(originalWndProc, PInvokeCore.GetWindowLong(ownerHwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
        Assert.Equal(1, modalEvents.EnterCount);
        Assert.Equal(1, modalEvents.LeaveCount);
    }

    // Scenario: on a thread with no active window and no usable owner (none supplied, or an owner whose handle is zero),
    // ShowDialog creates a temporary owner window that exists while RunDialog runs and is destroyed on success and failure.
    // A fresh STA thread guarantees there is no active window, independent of other tests on the shared test thread.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ShowDialog_NoUsableOwnerAndNoActiveWindow_DestroysTemporaryOwnerWindow(bool useZeroHandleOwner, bool runDialogThrows)
    {
        ExceptionDispatchInfo failure = null;
        Thread thread = new(() =>
        {
            try
            {
                TemporaryOwnerWindowCore(useZeroHandleOwner, runDialogThrows);
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                // Dispose this thread's WinForms state so a later thread reusing the id does not inherit it.
                Application.ExitThread();
            }
        })
        {
            IsBackground = true
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The STA test thread did not finish in time.");
        failure?.Throw();
    }

    private static void TemporaryOwnerWindowCore(bool useZeroHandleOwner, bool runDialogThrows)
    {
        Assert.True(PInvoke.GetActiveWindow().IsNull);
        HWND receivedOwner = HWND.Null;
        bool receivedOwnerWasWindow = false;
        InvalidOperationException expected = new("RunDialog failed.");
        Mock<IWin32Window> owner = new(MockBehavior.Strict);
        owner
            .Setup(o => o.Handle)
            .Returns(IntPtr.Zero);

        using SubCommonDialog dialog = new()
        {
            RunDialogCallback = hwndOwner =>
            {
                receivedOwner = (HWND)hwndOwner;
                receivedOwnerWasWindow = PInvoke.IsWindow(receivedOwner);
                return runDialogThrows ? throw expected : true;
            }
        };

        IWin32Window ownerArgument = useZeroHandleOwner ? owner.Object : null;
        if (runDialogThrows)
        {
            Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => dialog.ShowDialog(ownerArgument)));
        }
        else
        {
            Assert.Equal(DialogResult.OK, dialog.ShowDialog(ownerArgument));
        }

        Assert.Equal(1, dialog.RunDialogCallCount);
        Assert.False(receivedOwner.IsNull);
        Assert.True(receivedOwnerWasWindow);
        Assert.False(PInvoke.IsWindow(receivedOwner));
    }

    // Scenario: an exception thrown by a HelpRequest handler inside the owner window procedure is routed to
    // Application.ThreadException, unless window procedures are debuggable, in which case it propagates.
    [WinFormsFact]
    public void OwnerWndProc_HelpRequestThrows_RoutesExceptionToThreadException()
    {
        using ThreadExceptionCapture exceptions = new();
        using SubCommonDialog dialog = new();
        MessageId helpMessage = PInvoke.RegisterWindowMessage("commdlg_help");
        InvalidOperationException expected = new("Help failed.");
        dialog.HelpRequest += (sender, e) => throw expected;

        // Ensure the dialog's cached help message id is initialized the same way ShowDialog does.
        Assert.Equal(DialogResult.Cancel, dialog.ShowDialog());

        if (NativeWindow.WndProcShouldBeDebuggable)
        {
            Assert.Same(expected, Assert.Throws<InvalidOperationException>(
                () => dialog.OwnerWndProc(IntPtr.Zero, (int)helpMessage, IntPtr.Zero, IntPtr.Zero)));
            Assert.Equal(0, exceptions.Count);
        }
        else
        {
            Assert.Equal(IntPtr.Zero, dialog.OwnerWndProc(IntPtr.Zero, (int)helpMessage, IntPtr.Zero, IntPtr.Zero));
            Assert.Equal(1, exceptions.Count);
            Assert.Same(expected, exceptions.Exception);
        }
    }

    private static readonly MessageId s_forwardedMessage = PInvokeCore.WM_APP + 0x10;
    private const nint ForwardedWParam = 0x1234;
    private const nint ForwardedLParam = 0x5678;
    private const nint ForwardedResult = 0x4321;

    private class MessageRecordingControl : Control
    {
        public List<int> Messages { get; } = [];

        public nint ForwardedWParamReceived { get; private set; }

        public nint ForwardedLParamReceived { get; private set; }

        protected override void WndProc(ref Message m)
        {
            Messages.Add(m.Msg);
            if (m.Msg == (int)s_forwardedMessage)
            {
                ForwardedWParamReceived = m.WParam;
                ForwardedLParamReceived = m.LParam;
                m.Result = ForwardedResult;
                return;
            }

            base.WndProc(ref m);
        }
    }

    private sealed class ModalEventCounter : IDisposable
    {
        private readonly EventHandler _enter;
        private readonly EventHandler _leave;

        public ModalEventCounter()
        {
            _enter = (sender, e) => EnterCount++;
            _leave = (sender, e) => LeaveCount++;
            Application.EnterThreadModal += _enter;
            Application.LeaveThreadModal += _leave;
        }

        public int EnterCount { get; private set; }

        public int LeaveCount { get; private set; }

        public void Dispose()
        {
            Application.EnterThreadModal -= _enter;
            Application.LeaveThreadModal -= _leave;
        }
    }

    private sealed class ThreadExceptionCapture : IDisposable
    {
        private readonly ThreadExceptionEventHandler _previous;
        private readonly ThreadExceptionEventHandler _handler;

        public ThreadExceptionCapture()
        {
            _previous = Application.ThreadContext.FromCurrent()._threadExceptionHandler;
            _handler = (sender, e) =>
            {
                Count++;
                Exception = e.Exception;
            };
            Application.ThreadException += _handler;
        }

        public int Count { get; private set; }

        public Exception Exception { get; private set; }

        public void Dispose()
        {
            Application.ThreadException -= _handler;
            if (_previous is not null)
            {
                Application.ThreadException += _previous;
            }
        }
    }

    private class SubCommonDialog : CommonDialog
    {
        public new bool CanRaiseEvents => base.CanRaiseEvents;

        public new bool DesignMode => base.DesignMode;

        public new EventHandlerList Events => base.Events;

        public override void Reset()
        {
        }

        public bool RunDialogResult { get; set; }

        public Func<IntPtr, bool> RunDialogCallback { get; set; }

        public int RunDialogCallCount { get; private set; }

        protected override bool RunDialog(IntPtr hwndOwner)
        {
            RunDialogCallCount++;
            return RunDialogCallback is null ? RunDialogResult : RunDialogCallback(hwndOwner);
        }

        public new void OnHelpRequest(EventArgs e) => base.OnHelpRequest(e);

        public new IntPtr HookProc(IntPtr hWnd, int msg, IntPtr wparam, IntPtr lparam)
        {
            return base.HookProc(hWnd, msg, wparam, lparam);
        }

        public new IntPtr OwnerWndProc(IntPtr hWnd, int msg, IntPtr wparam, IntPtr lparam)
        {
            return base.OwnerWndProc(hWnd, msg, wparam, lparam);
        }
    }
}
