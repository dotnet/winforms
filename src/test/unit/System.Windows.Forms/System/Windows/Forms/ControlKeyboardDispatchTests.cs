// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies how keyboard preprocessing decisions and key event results affect later message dispatch.
/// </summary>
public class ControlKeyboardDispatchTests
{
    private const string Preview = nameof(Control.PreviewKeyDown);
    private const string CmdKey = "ProcessCmdKey";
    private const string InputKey = "IsInputKey";
    private const string DialogKey = "ProcessDialogKey";
    private const string InputChar = "IsInputChar";
    private const string DialogChar = "ProcessDialogChar";

    [WinFormsTheory]
    // Shortcuts are consumed by the parent's command key processing before classification.
    [InlineData((int)PInvokeCore.WM_KEYDOWN, (int)Keys.S, true, true, true, false, false, PreProcessControlState.MessageProcessed, $"{Preview},{CmdKey}")]
    [InlineData((int)PInvokeCore.WM_SYSKEYDOWN, (int)Keys.S, true, true, true, false, false, PreProcessControlState.MessageProcessed, $"{Preview},{CmdKey}")]
    // A key the target recognizes is dispatched to it without dialog processing and is classified only once.
    [InlineData((int)PInvokeCore.WM_KEYDOWN, (int)Keys.Right, false, true, true, false, false, PreProcessControlState.MessageNeeded, $"{Preview},{CmdKey},{InputKey}")]
    [InlineData((int)PInvokeCore.WM_SYSKEYDOWN, (int)Keys.Right, false, true, true, false, false, PreProcessControlState.MessageNeeded, $"{Preview},{CmdKey},{InputKey}")]
    // Navigation keys the target doesn't recognize are consumed by the parent's dialog key processing.
    [InlineData((int)PInvokeCore.WM_KEYDOWN, (int)Keys.Right, false, false, true, false, false, PreProcessControlState.MessageProcessed, $"{Preview},{CmdKey},{InputKey},{DialogKey}")]
    [InlineData((int)PInvokeCore.WM_SYSKEYDOWN, (int)Keys.Right, false, false, true, false, false, PreProcessControlState.MessageProcessed, $"{Preview},{CmdKey},{InputKey},{DialogKey}")]
    // Unprocessed, unrecognized keys are checked again and then left for default dispatch.
    [InlineData((int)PInvokeCore.WM_KEYDOWN, (int)Keys.Right, false, false, false, false, false, PreProcessControlState.MessageNotNeeded, $"{Preview},{CmdKey},{InputKey},{DialogKey},{InputKey}")]
    [InlineData((int)PInvokeCore.WM_SYSKEYDOWN, (int)Keys.Right, false, false, false, false, false, PreProcessControlState.MessageNotNeeded, $"{Preview},{CmdKey},{InputKey},{DialogKey},{InputKey}")]
    // Text the target recognizes is dispatched to it without mnemonic processing and is classified only once.
    [InlineData((int)PInvokeCore.WM_CHAR, (int)'a', false, false, false, true, true, PreProcessControlState.MessageNeeded, InputChar)]
    // Text the target doesn't recognize is consumed by the parent's dialog character processing.
    [InlineData((int)PInvokeCore.WM_CHAR, (int)'a', false, false, false, false, true, PreProcessControlState.MessageProcessed, $"{InputChar},{DialogChar}")]
    // Unprocessed, unrecognized text is checked again and then left for default dispatch.
    [InlineData((int)PInvokeCore.WM_CHAR, (int)'a', false, false, false, false, false, PreProcessControlState.MessageNotNeeded, $"{InputChar},{DialogChar},{InputChar}")]
    // System characters always reach dialog character processing before the target can claim them.
    [InlineData((int)PInvokeCore.WM_SYSCHAR, (int)'a', false, false, false, true, true, PreProcessControlState.MessageProcessed, DialogChar)]
    [InlineData((int)PInvokeCore.WM_SYSCHAR, (int)'a', false, false, false, true, false, PreProcessControlState.MessageNeeded, $"{DialogChar},{InputChar}")]
    [InlineData((int)PInvokeCore.WM_SYSCHAR, (int)'a', false, false, false, false, false, PreProcessControlState.MessageNotNeeded, $"{DialogChar},{InputChar}")]
    // Key releases are never preprocessed even when every hook would claim them.
    [InlineData((int)PInvokeCore.WM_KEYUP, (int)Keys.S, true, true, true, true, true, PreProcessControlState.MessageNotNeeded, "")]
    [InlineData((int)PInvokeCore.WM_SYSKEYUP, (int)Keys.S, true, true, true, true, true, PreProcessControlState.MessageNotNeeded, "")]
    public void PreProcessControlMessage_RoutesThroughTargetAndParent(
        int messageId,
        int wParam,
        bool parentProcessesCmdKey,
        bool targetWantsKey,
        bool parentProcessesDialogKey,
        bool targetWantsChar,
        bool parentProcessesDialogChar,
        PreProcessControlState expectedState,
        string expectedCalls)
    {
        // The target classifies input while its parent owns shortcuts, navigation and mnemonics. The returned
        // state tells the message loop whether the message is consumed, needed by the target, or left alone.
        List<string> calls = [];
        using RoutingParent parent = new(calls, wParam)
        {
            ProcessesCmdKey = parentProcessesCmdKey,
            ProcessesDialogKey = parentProcessesDialogKey,
            ProcessesDialogChar = parentProcessesDialogChar
        };
        using RoutingTarget target = new(calls, wParam)
        {
            Parent = parent,
            WantsKey = targetWantsKey,
            WantsChar = targetWantsChar
        };
        target.PreviewKeyDown += (sender, e) =>
        {
            Assert.Same(target, sender);
            Assert.Equal((Keys)wParam, e.KeyData);
            Assert.False(e.IsInputKey);
            calls.Add(Preview);
        };

        Message message = new() { Msg = messageId, WParam = wParam };
        PreProcessControlState actual = Control.PreProcessControlMessageInternal(
            target, ref message, previewModifiers: Keys.None);

        Assert.Equal(expectedState, actual);
        Assert.Equal(expectedCalls, string.Join(",", calls));
        Assert.Equal(messageId, message.Msg);
        Assert.Equal(wParam, (int)message.WParam);
        Assert.False(target.IsHandleCreated);
        Assert.False(parent.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData("Target")]
    [InlineData("NativeChildOfTarget")]
    [InlineData("UnownedWindow")]
    [InlineData("Null")]
    public void PreProcessControlMessage_RoutesToControlOwningMessageHandle(string handleKind)
    {
        // The public entry point routes by the message's window handle, not by the instance it is called on.
        // A native child window resolves to its nearest control ancestor, while a handle that no control owns
        // is left for default dispatch without running any routing hooks.
        List<string> calls = [];
        List<string> unrelatedCalls = [];
        using RoutingParent parent = new(calls, (int)Keys.S) { Visible = false, ProcessesCmdKey = true };
        using RoutingTarget target = new(calls, (int)Keys.S) { Parent = parent };
        using RoutingParent unrelated = new(unrelatedCalls, (int)Keys.S) { ProcessesCmdKey = true };
        NativeWindow nativeWindow = new();

        try
        {
            HWND handle;
            switch (handleKind)
            {
                case "Target":
                    handle = (HWND)target.Handle;
                    break;
                case "NativeChildOfTarget":
                    nativeWindow.CreateHandle(new CreateParams
                    {
                        Parent = target.Handle,
                        Style = (int)WINDOW_STYLE.WS_CHILD
                    });
                    handle = (HWND)nativeWindow.Handle;
                    break;
                case "UnownedWindow":
                    nativeWindow.CreateHandle(new CreateParams { Parent = HWND.HWND_MESSAGE });
                    handle = (HWND)nativeWindow.Handle;
                    break;
                default:
                    handle = HWND.Null;
                    break;
            }

            bool routesToTarget = handleKind is "Target" or "NativeChildOfTarget";
            Message message = new() { HWnd = handle, Msg = (int)PInvokeCore.WM_KEYDOWN, WParam = (nint)Keys.S };
            PreProcessControlState actual = unrelated.PreProcessControlMessage(ref message);

            Assert.Equal(
                routesToTarget ? PreProcessControlState.MessageProcessed : PreProcessControlState.MessageNotNeeded,
                actual);
            Assert.Equal(routesToTarget ? CmdKey : "", string.Join(",", calls));
            Assert.Empty(unrelatedCalls);
            Assert.False(unrelated.IsHandleCreated);
        }
        finally
        {
            nativeWindow.DestroyHandle();
        }
    }

    [WinFormsTheory]
    [InlineData((int)PInvokeCore.WM_KEYDOWN, true)]
    [InlineData((int)PInvokeCore.WM_KEYDOWN, false)]
    [InlineData((int)PInvokeCore.WM_SYSKEYDOWN, true)]
    [InlineData((int)PInvokeCore.WM_SYSKEYDOWN, false)]
    [InlineData((int)PInvokeCore.WM_KEYUP, true)]
    [InlineData((int)PInvokeCore.WM_KEYUP, false)]
    [InlineData((int)PInvokeCore.WM_SYSKEYUP, true)]
    [InlineData((int)PInvokeCore.WM_SYSKEYUP, false)]
    [InlineData((int)PInvokeCore.WM_CHAR, true)]
    [InlineData((int)PInvokeCore.WM_CHAR, false)]
    public void WndProc_KeyMessage_HandledSkipsDefaultProcessing(int messageId, bool handled)
    {
        // Marking a key event handled stops the message from reaching default window processing.
        using DispatchControl control = new();
        int eventCount = 0;
        control.KeyDown += (_, e) =>
        {
            eventCount++;
            e.Handled = handled;
        };
        control.KeyUp += (_, e) =>
        {
            eventCount++;
            e.Handled = handled;
        };
        control.KeyPress += (_, e) =>
        {
            eventCount++;
            e.Handled = handled;
        };

        Message message = new() { Msg = messageId, WParam = (nint)Keys.A };
        Message original = message;
        control.Dispatch(ref message);

        Assert.Equal(1, eventCount);
        if (handled)
        {
            Assert.Empty(control.DefaultMessages);
        }
        else
        {
            Assert.Equal(original, Assert.Single(control.DefaultMessages));
        }

        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void WndProc_Char_ForwardsReplacedCharacterToDefaultProcessing()
    {
        // A character replaced by an unhandled KeyPress handler is what default processing receives.
        using DispatchControl control = new();
        control.KeyPress += (_, e) =>
        {
            Assert.Equal('a', e.KeyChar);
            e.KeyChar = 'b';
        };

        Message message = new() { Msg = (int)PInvokeCore.WM_CHAR, WParam = 'a' };
        control.Dispatch(ref message);

        Message forwarded = Assert.Single(control.DefaultMessages);
        Assert.Equal((int)PInvokeCore.WM_CHAR, forwarded.Msg);
        Assert.Equal('b', (char)(nint)forwarded.WParam);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData((int)PInvokeCore.WM_KEYDOWN, true)]
    [InlineData((int)PInvokeCore.WM_KEYDOWN, false)]
    [InlineData((int)PInvokeCore.WM_CHAR, true)]
    [InlineData((int)PInvokeCore.WM_CHAR, false)]
    public void WndProc_KeyMessage_ParentKeyPreviewPrecedesEventsAndDefaultProcessing(int messageId, bool parentConsumes)
    {
        // A parent sees the key preview before the child's key events and default processing, and consuming
        // the preview prevents both.
        List<string> trace = [];
        using PreviewParent parent = new() { Consumes = parentConsumes, Trace = trace };
        using DispatchControl control = new() { Parent = parent, Trace = trace };
        control.KeyDown += (_, _) => trace.Add("Event");
        control.KeyPress += (_, _) => trace.Add("Event");

        Message message = new() { Msg = messageId, WParam = (nint)Keys.A };
        control.Dispatch(ref message);

        Assert.Equal(parentConsumes ? "Preview" : "Preview,Event,Default", string.Join(",", trace));
        Assert.Equal(parentConsumes ? 0 : 1, control.DefaultMessages.Count);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData((int)PInvokeCore.WM_KEYDOWN, true)]
    [InlineData((int)PInvokeCore.WM_KEYDOWN, false)]
    [InlineData((int)PInvokeCore.WM_SYSKEYDOWN, true)]
    [InlineData((int)PInvokeCore.WM_SYSKEYDOWN, false)]
    [InlineData((int)PInvokeCore.WM_KEYUP, true)]
    [InlineData((int)PInvokeCore.WM_KEYUP, false)]
    public void WndProc_KeyMessage_SuppressKeyPressRemovesOnlyPendingCharacterMessages(int messageId, bool suppressKeyPress)
    {
        // SuppressKeyPress discards every character message already queued for this window, while Handled alone
        // leaves them for later dispatch. Other messages and other windows' characters are left untouched.
        using DispatchControl control = new() { Visible = false };
        using DispatchControl bystander = new() { Visible = false };
        HWND handle = (HWND)control.Handle;
        HWND bystanderHandle = (HWND)bystander.Handle;

        try
        {
            Post(handle, PInvokeCore.WM_CHAR);
            Post(handle, PInvokeCore.WM_CHAR);
            Post(handle, PInvokeCore.WM_DEADCHAR);
            Post(handle, PInvokeCore.WM_SYSCHAR);
            Post(handle, PInvokeCore.WM_SYSCHAR);
            Post(handle, PInvokeCore.WM_IME_CHAR);
            Post(handle, PInvokeCore.WM_IME_CHAR);
            Post(handle, PInvokeCore.WM_KEYUP);
            Post(bystanderHandle, PInvokeCore.WM_CHAR);
            Post(bystanderHandle, PInvokeCore.WM_SYSCHAR);
            Post(bystanderHandle, PInvokeCore.WM_IME_CHAR);

            int eventCount = 0;
            KeyEventHandler onKey = (_, e) =>
            {
                eventCount++;
                if (suppressKeyPress)
                {
                    e.SuppressKeyPress = true;
                }
                else
                {
                    e.Handled = true;
                }
            };

            control.KeyDown += onKey;
            control.KeyUp += onKey;

            Message message = new() { HWnd = handle, Msg = messageId, WParam = (nint)Keys.A };
            control.Dispatch(ref message);

            uint[] expectedPending = suppressKeyPress
                ? [PInvokeCore.WM_DEADCHAR, PInvokeCore.WM_KEYUP]
                : [
                    PInvokeCore.WM_CHAR,
                    PInvokeCore.WM_CHAR,
                    PInvokeCore.WM_DEADCHAR,
                    PInvokeCore.WM_SYSCHAR,
                    PInvokeCore.WM_SYSCHAR,
                    PInvokeCore.WM_KEYUP,
                    PInvokeCore.WM_IME_CHAR,
                    PInvokeCore.WM_IME_CHAR
                ];

            Assert.Equal(1, eventCount);
            Assert.Empty(control.DefaultMessages);
            Assert.Equal(expectedPending, RemoveQueuedTestMessages(handle));
            uint[] expectedBystanderPending = [PInvokeCore.WM_CHAR, PInvokeCore.WM_SYSCHAR, PInvokeCore.WM_IME_CHAR];
            Assert.Equal(expectedBystanderPending, RemoveQueuedTestMessages(bystanderHandle));
        }
        finally
        {
            RemoveQueuedTestMessages(handle);
            RemoveQueuedTestMessages(bystanderHandle);
        }
    }

    private static void Post(HWND handle, uint messageId)
        => Assert.True(PInvokeCore.PostMessage(handle, messageId, (WPARAM)(nuint)'a', default));

    /// <summary>
    ///  Removes and returns queued keyboard messages for <paramref name="handle"/>: first the keyboard range in
    ///  posting order, then any IME characters.
    /// </summary>
    private static List<uint> RemoveQueuedTestMessages(HWND handle)
    {
        List<uint> messages = [];
        RemoveQueuedMessages(handle, PInvokeCore.WM_KEYFIRST, PInvokeCore.WM_KEYLAST, messages);
        RemoveQueuedMessages(handle, PInvokeCore.WM_IME_CHAR, PInvokeCore.WM_IME_CHAR, messages);

        return messages;
    }

    private static unsafe void RemoveQueuedMessages(HWND handle, uint first, uint last, List<uint> messages)
    {
        MSG message;
        while (PInvokeCore.PeekMessage(&message, handle, first, last, PEEK_MESSAGE_REMOVE_TYPE.PM_REMOVE))
        {
            messages.Add(message.message);
        }
    }

    /// <summary>
    ///  Owns shortcut, navigation and mnemonic processing for <see cref="RoutingTarget"/>.
    /// </summary>
    private sealed class RoutingParent(List<string> calls, int expectedWParam) : Control
    {
        public bool ProcessesCmdKey { get; init; }

        public bool ProcessesDialogKey { get; init; }

        public bool ProcessesDialogChar { get; init; }

        /// <inheritdoc/>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            calls.Add(CmdKey);
            Assert.Equal((Keys)expectedWParam, keyData & Keys.KeyCode);

            return ProcessesCmdKey;
        }

        /// <inheritdoc/>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            calls.Add(DialogKey);
            Assert.Equal((Keys)expectedWParam, keyData & Keys.KeyCode);

            return ProcessesDialogKey;
        }

        /// <inheritdoc/>
        protected override bool ProcessDialogChar(char charCode)
        {
            calls.Add(DialogChar);
            Assert.Equal((char)expectedWParam, charCode);

            return ProcessesDialogChar;
        }
    }

    /// <summary>
    ///  Classifies keys and characters for preprocessing without querying a native window.
    /// </summary>
    private sealed class RoutingTarget(List<string> calls, int expectedWParam) : Control
    {
        public bool WantsKey { get; init; }

        public bool WantsChar { get; init; }

        /// <inheritdoc/>
        protected override bool IsInputKey(Keys keyData)
        {
            calls.Add(InputKey);
            Assert.Equal((Keys)expectedWParam, keyData & Keys.KeyCode);

            return WantsKey;
        }

        /// <inheritdoc/>
        protected override bool IsInputChar(char charCode)
        {
            calls.Add(InputChar);
            Assert.Equal((char)expectedWParam, charCode);

            return WantsChar;
        }
    }

    /// <summary>
    ///  Records key messages that reach default window processing instead of passing them to a native window.
    /// </summary>
    private sealed class DispatchControl : Control
    {
        public List<Message> DefaultMessages { get; } = [];

        public List<string>? Trace { get; init; }

        public void Dispatch(ref Message message) => WndProc(ref message);

        /// <inheritdoc/>
        protected override void DefWndProc(ref Message m)
        {
            if (m.MsgInternal == PInvokeCore.WM_KEYDOWN
                || m.MsgInternal == PInvokeCore.WM_SYSKEYDOWN
                || m.MsgInternal == PInvokeCore.WM_KEYUP
                || m.MsgInternal == PInvokeCore.WM_SYSKEYUP
                || m.MsgInternal == PInvokeCore.WM_CHAR)
            {
                DefaultMessages.Add(m);
                Trace?.Add("Default");
                return;
            }

            base.DefWndProc(ref m);
        }
    }

    /// <summary>
    ///  Optionally consumes key messages previewed by a child.
    /// </summary>
    private sealed class PreviewParent : Control
    {
        public bool Consumes { get; init; }

        public required List<string> Trace { get; init; }

        /// <inheritdoc/>
        protected override bool ProcessKeyPreview(ref Message m)
        {
            Trace.Add("Preview");

            return Consumes;
        }
    }
}
