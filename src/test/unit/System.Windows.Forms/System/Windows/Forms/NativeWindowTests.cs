// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

public class NativeWindowTests
{
    [WinFormsFact]
    public void NativeWindow_Ctor_Default()
    {
        NativeWindow window = new();
        Assert.Equal(IntPtr.Zero, window.Handle);
    }

    [WinFormsFact]
    public void NativeWindow_AssignHandle_ControlHandle_Success()
    {
        using Control control = new();
        NativeWindow window = new();
        window.AssignHandle(control.Handle);
        Assert.Equal(control.Handle, window.Handle);
    }

    [WinFormsFact]
    public void NativeWindow_AssignHandle_TwoNativeWindows_Success()
    {
        using Form control = new();
        NativeWindow window1 = new();

        // ControlNativeWindow (via Form) will be registered with the Handle (by calling .Handle) already.
        // Invoking AssignHandle on it will set ControlNativeWindow to Previous and assign window1
        // in the dictionary of window handles (s_windowHandles).
        window1.AssignHandle(control.Handle);
        Assert.Equal(control.Handle, window1.Handle);

        // This will further chain window2, putting window1, then ControlNativeWindow as previous
        // (Previous) entries in the chain.
        NativeWindow window2 = new();
        window2.AssignHandle(control.Handle);
        Assert.Equal(control.Handle, window1.Handle);
        Assert.Equal(control.Handle, window2.Handle);
    }

    [WinFormsFact]
    public void NativeWindow_AssignHandle_ControlHandleAfterRelease_Success()
    {
        using Control control = new();
        NativeWindow window = new();
        window.AssignHandle(control.Handle);
        Assert.Equal(control.Handle, window.Handle);

        window.ReleaseHandle();
        Assert.Equal(IntPtr.Zero, window.Handle);

        window.AssignHandle(control.Handle);
        Assert.Equal(control.Handle, window.Handle);
    }

    [WinFormsFact]
    public void NativeWindow_AssignHandle_ZeroHandle_Success()
    {
        using (new NoAssertContext())
        {
            NativeWindow window = new();
            window.AssignHandle(IntPtr.Zero);
            Assert.Equal(IntPtr.Zero, window.Handle);
        }
    }

    [WinFormsFact]
    public void NativeWindow_AssignHandle_InvalidHandle_Success()
    {
        using (new NoAssertContext())
        {
            NativeWindow window = new();
            window.AssignHandle(250);
            Assert.Equal(250, window.Handle);
        }
    }

    [WinFormsFact]
    public void NativeWindow_AssignHandle_AlreadyHasHandle_Success()
    {
        using Control control = new();
        NativeWindow window = new();
        window.AssignHandle(control.Handle);
        Assert.Equal(control.Handle, window.Handle);
        Assert.Throws<InvalidOperationException>(() => window.AssignHandle(250));
        Assert.Equal(control.Handle, window.Handle);
    }

    [WinFormsTheory]
    [InlineData(null, 0)]
    [InlineData("SysTabControl32", 0)]
    [InlineData("SysTabControl32", 100)]
    public void NativeWindow_CreateHandle_Invoke_Success(string className, int classStyle)
    {
        NativeWindow window1 = new();
        CreateParams cp = new()
        {
            ClassName = className,
            ClassStyle = classStyle
        };
        window1.CreateHandle(cp);
        try
        {
            Assert.NotEqual(IntPtr.Zero, window1.Handle);
            Assert.Null(cp.Caption);

            // Call again on another class to test caching.
            NativeWindow window2 = new();
            window2.CreateHandle(cp);
            try
            {
                Assert.NotEqual(IntPtr.Zero, window2.Handle);
                Assert.NotEqual(window1.Handle, window2.Handle);
                Assert.Null(cp.Caption);
            }
            finally
            {
                window2.DestroyHandle();
            }
        }
        finally
        {
            window1.DestroyHandle();
        }
    }

    public static IEnumerable<TheoryDataRow<string, string>> CreateHandle_Caption_TestData()
    {
        yield return new(string.Empty, string.Empty);
        yield return new("abc", "abc");
        yield return new(new string('a', short.MaxValue + 1), new string('a', short.MaxValue));
    }

    [WinFormsTheory]
    [MemberData(nameof(CreateHandle_Caption_TestData))]
    public void NativeWindow_CreateHandle_InvokeWithCaption_Success(string caption, string expectedCaption)
    {
        using Control control = new();
        NativeWindow window = new();
        CreateParams cp = new()
        {
            Caption = caption
        };
        window.CreateHandle(cp);
        try
        {
            Assert.NotEqual(IntPtr.Zero, window.Handle);
            Assert.Equal(expectedCaption, cp.Caption);
        }
        finally
        {
            window.DestroyHandle();
        }
    }

    [WinFormsFact]
    public void NativeWindow_CreateHandle_NullCp_ThrowsNullReferenceException()
    {
        NativeWindow window = new();
        Assert.Throws<NullReferenceException>(() => window.CreateHandle(null));
        Assert.Equal(IntPtr.Zero, window.Handle);
    }

    [WinFormsFact]
    public void NativeWindow_CreateHandle_AlreadyHasHandle_ThrowsInvalidOperationException()
    {
        using Control control = new();
        NativeWindow window = new();
        window.AssignHandle(control.Handle);
        IntPtr handle = window.Handle;

        CreateParams cp = new();
        Assert.Throws<InvalidOperationException>(() => window.CreateHandle(cp));
        Assert.Equal(handle, window.Handle);
    }

    [WinFormsTheory]
    [InlineData("")]
    [InlineData("noSuchClassName")]
    public void NativeWindow_CreateHandle_InvalidWindowClassName_ThrowsWin32Exception(string className)
    {
        NativeWindow window = new();
        CreateParams cp = new()
        {
            ClassName = className
        };
        Assert.Throws<Win32Exception>(() => window.CreateHandle(cp));
        Assert.Equal(IntPtr.Zero, window.Handle);
    }

    [WinFormsFact]
    public void NativeWindow_CreateHandle_InvokeAlreadyExists_ThrowsWin32Exception()
    {
        NativeWindow window1 = new();
        CreateParams cp1 = new()
        {
            ClassName = "SysTabControl32"
        };
        window1.CreateHandle(cp1);
        try
        {
            Assert.NotEqual(IntPtr.Zero, window1.Handle);

            NativeWindow window2 = new();
            CreateParams cp2 = new()
            {
                ClassName = "systabcontrol32"
            };
            Assert.Throws<Win32Exception>(() => window2.CreateHandle(cp2));
            Assert.Equal(IntPtr.Zero, window2.Handle);
        }
        finally
        {
            window1.DestroyHandle();
        }
    }

    [WinFormsFact]
    public void NativeWindow_DestroyHandle_InvokeWithCreatedHandle_Success()
    {
        NativeWindow window = new();
        CreateParams cp = new();
        window.CreateHandle(cp);
        window.DestroyHandle();
        Assert.Equal(IntPtr.Zero, window.Handle);
    }

    [WinFormsFact]
    public void NativeWindow_DestroyHandle_InvokeWithValidAssignedHandle_Success()
    {
        using Control control = new();
        NativeWindow window = new();
        window.AssignHandle(control.Handle);
        window.DestroyHandle();
        Assert.Equal(IntPtr.Zero, window.Handle);
    }

    [WinFormsFact]
    public void NativeWindow_DestroyHandle_InvokeWithInvalidAssignedHandle_Nop()
    {
        using (new NoAssertContext())
        {
            NativeWindow window = new();
            window.AssignHandle(250);
            window.DestroyHandle();
            Assert.Equal(IntPtr.Zero, window.Handle);
        }
    }

    [WinFormsFact]
    public void NativeWindow_DestroyHandle_InvokeWithoutHandle_Nop()
    {
        NativeWindow window = new();
        window.DestroyHandle();
        Assert.Equal(IntPtr.Zero, window.Handle);
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1234)]
    [InlineData((int)PInvokeCore.WM_NCDESTROY)]
    public void NativeWindow_DefWndProc_InvokeWithCreatedHandle_Nop(int msg)
    {
        WndProcTrackingNativeWindow window = new();
        window.CreateHandle(new CreateParams());
        try
        {
            Message m = new()
            {
                Msg = msg,
                Result = 1
            };
            window.DefWndProc(ref m);
            Assert.Equal(IntPtr.Zero, m.Result);
            Assert.NotEqual(IntPtr.Zero, window.Handle);
        }
        finally
        {
            window.DestroyHandle();
        }
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1234)]
    public void NativeWindow_DefWndProc_InvokeWithValidAssignedHandle_Nop(int msg)
    {
        using Control control = new();
        WndProcTrackingNativeWindow window = new();
        window.AssignHandle(control.Handle);

        try
        {
            Message m = new()
            {
                Msg = msg,
                Result = 1
            };
            window.DefWndProc(ref m);
            Assert.Equal(IntPtr.Zero, m.Result);
            Assert.Equal(control.Handle, window.Handle);
        }
        finally
        {
            window.ReleaseHandle();
        }
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1234)]
    [InlineData((int)PInvokeCore.WM_NCDESTROY)]
    public void NativeWindow_DefWndProc_InvokeWithInvalidHandle_Nop(int msg)
    {
        using (new NoAssertContext())
        {
            WndProcTrackingNativeWindow window = new();
            window.AssignHandle(250);
            Message m = new()
            {
                Msg = msg,
                Result = 1
            };
            window.DefWndProc(ref m);
            Assert.Equal(IntPtr.Zero, m.Result);
            Assert.Equal(250, window.Handle);
        }
    }

    [WinFormsFact]
    public void NativeWindow_DefWindProc_InvokeAfterAssignHandle_Success()
    {
        using Control control = new();
        WndProcTrackingNativeWindow window1 = new()
        {
            MessageTypePredicate = (msg) => msg == 123456
        };
        window1.AssignHandle(control.Handle);

        Message m = new Message
        {
            Msg = 123456
        };

        // As we don't have a "Previous" the default window procedure gets called
        window1.DefWndProc(ref m);
        Assert.Empty(window1.Messages);

        // This will set the existing window as Previous. When Previous NativeWindows
        // are registered for the same handle, a chain of calls will happen until the original
        // registered NativeWindow for a given handle is reached (i.e. no Previous). The
        // call chain is like this:
        //
        //   DefWndProc() -> PreviousWindow.CallBack() -> WndProc() -> DefWndProc()
        WndProcTrackingNativeWindow window2 = new()
        {
            MessageTypePredicate = (msg) => msg == 123456
        };
        window2.AssignHandle(window1.Handle);
        window2.DefWndProc(ref m);
        Assert.Single(window1.Messages);
        Assert.Empty(window2.Messages);

        // Check that the message continues to work back.
        WndProcTrackingNativeWindow window3 = new()
        {
            MessageTypePredicate = (msg) => msg == 123456
        };
        window3.AssignHandle(window1.Handle);
        window3.DefWndProc(ref m);
        Assert.Equal(2, window1.Messages.Count);
        Assert.Single(window2.Messages);
        Assert.Empty(window3.Messages);
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1234)]
    [InlineData((int)PInvokeCore.WM_NCDESTROY)]
    public void NativeWindow_DefWndProc_InvokeWithoutHandle_Nop(int msg)
    {
        using (new NoAssertContext())
        {
            WndProcTrackingNativeWindow window = new();
            Message m = new()
            {
                Msg = msg,
                Result = 1
            };
            window.DefWndProc(ref m);
            Assert.Equal(IntPtr.Zero, m.Result);
            Assert.Empty(window.Messages);
        }
    }

    [WinFormsFact]
    public void NativeWindow_ReleaseHandle_InvokeWithCreatedHandle_Success()
    {
        using Control control = new();
        NativeWindow window = new();
        window.AssignHandle(control.Handle);
        window.ReleaseHandle();
        Assert.Equal(IntPtr.Zero, window.Handle);
    }

    [WinFormsFact]
    public void NativeWindow_ReleaseHandle_InvokeWithValidAssignedHandle_Success()
    {
        using Control control = new();
        NativeWindow window = new();
        window.AssignHandle(control.Handle);
        window.ReleaseHandle();
        Assert.Equal(IntPtr.Zero, window.Handle);
    }

    [WinFormsFact]
    public void NativeWindow_ReleaseHandle_InvokeWithInvalidAssignedHandle_Success()
    {
        using (new NoAssertContext())
        {
            using Control control = new();
            NativeWindow window = new();
            window.AssignHandle(250);
            window.ReleaseHandle();
            Assert.Equal(IntPtr.Zero, window.Handle);
        }
    }

    [WinFormsFact]
    public void NativeWindow_ReleaseHandle_InvokeWithoutHandle_Nop()
    {
        NativeWindow window = new();
        window.ReleaseHandle();
        Assert.Equal(IntPtr.Zero, window.Handle);
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1234)]
    [InlineData((int)PInvokeCore.WM_NCDESTROY)]
    public void NativeWindow_WndProc_InvokeWithCreatedHandle_Success(int msg)
    {
        SubNativeWindow window = new();
        window.CreateHandle(new CreateParams());

        try
        {
            Message m = new()
            {
                Msg = msg,
                Result = 1
            };
            window.WndProc(ref m);
            Assert.Equal(IntPtr.Zero, m.Result);
        }
        finally
        {
            window.DestroyHandle();
        }
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1234)]
    public void NativeWindow_WndProc_InvokeWithValidAssignedHandle_Success(int msg)
    {
        using Control control = new();
        SubNativeWindow window = new();
        window.AssignHandle(control.Handle);

        try
        {
            Message m = new()
            {
                Msg = msg,
                Result = 1
            };
            window.WndProc(ref m);
            Assert.Equal(IntPtr.Zero, m.Result);
            Assert.Equal(control.Handle, window.Handle);
        }
        finally
        {
            window.ReleaseHandle();
        }
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1234)]
    [InlineData((int)PInvokeCore.WM_NCDESTROY)]
    public void NativeWindow_WndProc_InvokeWithInvalidAssignedHandle_Nop(int msg)
    {
        using (new NoAssertContext())
        {
            SubNativeWindow window = new();
            window.AssignHandle(250);
            Message m = new()
            {
                Msg = msg,
                Result = 1
            };
            window.WndProc(ref m);
            Assert.Equal(IntPtr.Zero, m.Result);
            Assert.Equal(250, window.Handle);
        }
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1234)]
    [InlineData((int)PInvokeCore.WM_NCDESTROY)]
    public void NativeWindow_WndProc_InvokeWithoutHandle_Nop(int msg)
    {
        using (new NoAssertContext())
        {
            SubNativeWindow window = new();
            Message m = new()
            {
                Msg = msg,
                Result = 1
            };
            window.WndProc(ref m);
            Assert.Equal(IntPtr.Zero, m.Result);
        }
    }

    // Subclassing a window that no NativeWindow created must be fully reversible. Three wrappers are
    // assigned and the oldest is released first, so the surviving wrappers must be relinked to the
    // original native window procedure. Native callers keep receiving every remaining wrapper's
    // Result, and releasing the last wrapper restores the exact original procedure while the native
    // window stays alive and is no longer tracked.
    [WinFormsFact]
    public void NativeWindow_ReleaseHandle_OldestOfThreeAssignedWrappers_RelinksSurvivorsToOriginalWindowProcedure()
    {
        HWND hwnd = CreateMessageOnlyStaticWindow();
        ChainedResultWindow oldest = new(digit: 1);
        ChainedResultWindow middle = new(digit: 2);
        ChainedResultWindow head = new(digit: 3);
        try
        {
            nint originalWindowProc = PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC);

            // Static controls answer this query themselves (DefWindowProc would return zero), so the
            // answer only reaches the caller if the chain still ends at the original procedure.
            nint staticDialogCode = (nint)PInvokeCore.SendMessage(hwnd, PInvokeCore.WM_GETDLGCODE, default, default);
            Assert.NotEqual(0, staticDialogCode);

            oldest.AssignHandle(hwnd);
            middle.AssignHandle(hwnd);
            head.AssignHandle(hwnd);
            Assert.NotEqual(originalWindowProc, PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
            Assert.Equal(123, (nint)PInvokeCore.SendMessage(hwnd, ChainMessage, default, default));
            Assert.Equal(staticDialogCode, (nint)PInvokeCore.SendMessage(hwnd, PInvokeCore.WM_GETDLGCODE, default, default));

            oldest.ReleaseHandle();
            Assert.Equal(IntPtr.Zero, oldest.Handle);
            Assert.Same(head, NativeWindow.FromHandle(hwnd));
            Assert.Equal(23, (nint)PInvokeCore.SendMessage(hwnd, ChainMessage, default, default));
            Assert.Equal(staticDialogCode, (nint)PInvokeCore.SendMessage(hwnd, PInvokeCore.WM_GETDLGCODE, default, default));

            head.ReleaseHandle();
            Assert.Same(middle, NativeWindow.FromHandle(hwnd));
            Assert.Equal(2, (nint)PInvokeCore.SendMessage(hwnd, ChainMessage, default, default));
            Assert.Equal(staticDialogCode, (nint)PInvokeCore.SendMessage(hwnd, PInvokeCore.WM_GETDLGCODE, default, default));

            middle.ReleaseHandle();
            Assert.Equal(IntPtr.Zero, middle.Handle);
            Assert.True(PInvoke.IsWindow(hwnd));
            Assert.Equal(originalWindowProc, PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
            Assert.Null(NativeWindow.FromHandle(hwnd));
            Assert.Equal(0, (nint)PInvokeCore.SendMessage(hwnd, ChainMessage, default, default));
            Assert.Equal(new[] { 1, 3, 2 }, new[] { oldest.ChainMessageCount, middle.ChainMessageCount, head.ChainMessageCount });
        }
        finally
        {
            head.ReleaseHandle();
            middle.ReleaseHandle();
            oldest.ReleaseHandle();
            PInvoke.DestroyWindow(hwnd);
        }
    }

    // When a wrapper is abandoned (the finalizer path), it unsubclasses the window, but only a wrapper
    // that created the window asks for it to be closed. An assigned wrapper must never close a window
    // it does not own. The close request is posted, so the window is still alive afterwards and the
    // test removes the posted message from its own queue before cleaning up.
    [WinFormsTheory]
    [BoolData]
    public void NativeWindow_ForceExitMessageLoop_PostsCloseOnlyForOwnedWindow(bool owned)
    {
        ChainedResultWindow window = new(digit: 1);
        HWND hwnd;
        if (owned)
        {
            window.CreateHandle(MessageOnlyCreateParams());
            hwnd = window.HWND;
        }
        else
        {
            hwnd = CreateMessageOnlyStaticWindow();
        }

        try
        {
            nint originalWindowProc = owned ? 0 : PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC);
            if (!owned)
            {
                window.AssignHandle(hwnd);
            }

            nint subclassedWindowProc = PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC);

            window.ForceExitMessageLoop();

            Assert.Equal(IntPtr.Zero, window.Handle);
            Assert.Null(NativeWindow.FromHandle(hwnd));
            Assert.True(PInvoke.IsWindow(hwnd));
            Assert.Equal(owned, TryRemovePostedClose(hwnd));

            // The live window must no longer be routed to the detached wrapper.
            Assert.NotEqual(subclassedWindowProc, PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
            Assert.Equal(0, (nint)PInvokeCore.SendMessage(hwnd, ChainMessage, default, default));
            Assert.Equal(0, window.ChainMessageCount);
            if (!owned)
            {
                Assert.Equal(originalWindowProc, PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
            }
        }
        finally
        {
            TryRemovePostedClose(hwnd);
            PInvoke.DestroyWindow(hwnd);
        }
    }

    // Three wrappers subclass one owned window. A message sent by a native caller runs through every
    // wrapper, and each wrapper's Result mutation must reach the caller. Unlinking the middle or head
    // wrapper (in either order) must keep the remaining chain intact, stop delivery to the removed
    // wrapper, and finally restore the owner's window procedure before the owner destroys the window.
    [WinFormsTheory]
    [BoolData]
    public void NativeWindow_SendMessage_ThreeWrappers_ForwardsResultThroughChainAsWrappersUnlink(bool removeMiddleFirst)
    {
        ChainedResultWindow owner = new(digit: 1);
        ChainedResultWindow middle = new(digit: 2);
        ChainedResultWindow head = new(digit: 3);
        owner.CreateHandle(MessageOnlyCreateParams());
        HWND hwnd = owner.HWND;
        try
        {
            nint ownerWindowProc = PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC);
            middle.AssignHandle(hwnd);
            head.AssignHandle(hwnd);

            Assert.Same(head, NativeWindow.FromHandle(hwnd));
            Assert.Equal(123, (nint)PInvokeCore.SendMessage(hwnd, ChainMessage, default, default));
            Assert.Equal(new[] { 1, 1, 1 }, new[] { owner.ChainMessageCount, middle.ChainMessageCount, head.ChainMessageCount });

            ChainedResultWindow first = removeMiddleFirst ? middle : head;
            ChainedResultWindow second = removeMiddleFirst ? head : middle;

            first.ReleaseHandle();
            Assert.Equal(IntPtr.Zero, first.Handle);
            Assert.Same(removeMiddleFirst ? head : middle, NativeWindow.FromHandle(hwnd));
            Assert.Equal(removeMiddleFirst ? 13 : 12, (nint)PInvokeCore.SendMessage(hwnd, ChainMessage, default, default));
            Assert.Equal(1, first.ChainMessageCount);
            Assert.Equal(2, second.ChainMessageCount);

            second.ReleaseHandle();
            Assert.Equal(IntPtr.Zero, second.Handle);
            Assert.Same(owner, NativeWindow.FromHandle(hwnd));
            Assert.Equal(ownerWindowProc, PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_WNDPROC));
            Assert.Equal(1, (nint)PInvokeCore.SendMessage(hwnd, ChainMessage, default, default));
            Assert.Equal(new[] { 3, 1, 2 }, new[] { owner.ChainMessageCount, first.ChainMessageCount, second.ChainMessageCount });
            Assert.Equal((nint)hwnd, owner.Handle);
            Assert.True(PInvoke.IsWindow(hwnd));

            owner.DestroyHandle();
            Assert.False(PInvoke.IsWindow(hwnd));
            Assert.Equal(IntPtr.Zero, owner.Handle);
            Assert.Null(NativeWindow.FromHandle(hwnd));
        }
        finally
        {
            head.ReleaseHandle();
            middle.ReleaseHandle();
            owner.DestroyHandle();
            if (PInvoke.IsWindow(hwnd))
            {
                PInvoke.DestroyWindow(hwnd);
            }
        }
    }

    public enum DestroyRoute
    {
        NativeDestroyWindow,
        OwnerDestroyHandle,
        AssignedDestroyHandle
    }

    // However an owned window with assigned wrappers is destroyed (directly through Win32, by its
    // owner, or through an assigned wrapper), WM_NCDESTROY must travel the whole chain once and every
    // wrapper must release its handle, so no wrapper is left pointing at a destroyed window.
    // DestroyHandle is the explicit "destroy this window" request and is not limited to the owner, so
    // calling it on an assigned wrapper destroys the shared window too. Only the implicit close on the
    // abandoned-wrapper path is restricted to owners (see the ForceExitMessageLoop test above).
    [WinFormsTheory]
    [EnumData<DestroyRoute>]
    public void NativeWindow_DestroyOwnedWindowWithAssignedWrappers_ReleasesEveryWrapper(DestroyRoute route)
    {
        ChainedResultWindow owner = new(digit: 1);
        ChainedResultWindow middle = new(digit: 2);
        ChainedResultWindow head = new(digit: 3);
        owner.CreateHandle(MessageOnlyCreateParams());
        HWND hwnd = owner.HWND;
        try
        {
            middle.AssignHandle(hwnd);
            head.AssignHandle(hwnd);

            switch (route)
            {
                case DestroyRoute.NativeDestroyWindow:
                    Assert.True(PInvoke.DestroyWindow(hwnd));
                    break;
                case DestroyRoute.OwnerDestroyHandle:
                    owner.DestroyHandle();
                    break;
                case DestroyRoute.AssignedDestroyHandle:
                    head.DestroyHandle();
                    break;
            }

            Assert.False(PInvoke.IsWindow(hwnd));
            Assert.Null(NativeWindow.FromHandle(hwnd));
            foreach (ChainedResultWindow window in new[] { owner, middle, head })
            {
                Assert.Equal(IntPtr.Zero, window.Handle);
                Assert.Equal(1, window.NcDestroyCount);

                // One change when the handle was attached and one when it was released.
                Assert.Equal(2, window.HandleChangeCount);
            }
        }
        finally
        {
            head.ReleaseHandle();
            middle.ReleaseHandle();
            owner.DestroyHandle();
            if (PInvoke.IsWindow(hwnd))
            {
                PInvoke.DestroyWindow(hwnd);
            }
        }
    }

    private const uint ChainMessage = PInvokeCore.WM_APP + 0x5A;

    private static CreateParams MessageOnlyCreateParams() => new()
    {
        Parent = HWND.HWND_MESSAGE
    };

    private static unsafe HWND CreateMessageOnlyStaticWindow()
    {
        HWND hwnd = PInvoke.CreateWindowEx(
            dwExStyle: default,
            lpClassName: "Static",
            lpWindowName: null,
            dwStyle: default,
            X: 0,
            Y: 0,
            nWidth: 0,
            nHeight: 0,
            hWndParent: HWND.HWND_MESSAGE,
            hMenu: HMENU.Null,
            hInstance: HINSTANCE.Null,
            lpParam: null);

        Assert.False(hwnd.IsNull);
        return hwnd;
    }

    private static unsafe bool TryRemovePostedClose(HWND hwnd)
    {
        MSG message;
        return PInvokeCore.PeekMessage(&message, hwnd, PInvokeCore.WM_CLOSE, PInvokeCore.WM_CLOSE, PEEK_MESSAGE_REMOVE_TYPE.PM_REMOVE);
    }

    // Appends its digit to the result produced by the rest of the chain, so the value returned to the
    // native caller encodes exactly which wrappers handled the message and in what order.
    private sealed class ChainedResultWindow(int digit) : NativeWindow
    {
        public int ChainMessageCount { get; private set; }

        public int NcDestroyCount { get; private set; }

        public int HandleChangeCount { get; private set; }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.MsgInternal == ChainMessage)
            {
                ChainMessageCount++;
                m.Result = m.Result * 10 + digit;
            }
            else if (m.MsgInternal == PInvokeCore.WM_NCDESTROY)
            {
                NcDestroyCount++;
            }
        }

        protected override void OnHandleChange() => HandleChangeCount++;
    }

    private class SubNativeWindow : NativeWindow
    {
        public new void WndProc(ref Message m) => base.WndProc(ref m);
    }

    private class WndProcTrackingNativeWindow : NativeWindow
    {
        public Predicate<int> MessageTypePredicate { get; set; }

        public List<Message> Messages { get; } = [];

        protected override void WndProc(ref Message m)
        {
            if (MessageTypePredicate is null || MessageTypePredicate(m.Msg))
            {
                Messages.Add(m);
            }

            base.WndProc(ref m);
        }
    }
}
