// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

public class ApplicationMessageFilterTests
{
    // Private message ids above WM_USER; they are only ever posted to this test's own windows.
    private const int TestMessage = 0x0400 + 0x2A1;
    private const int ReplacementMessage = 0x0400 + 0x2A2;

    [WinFormsFact]
    public void Application_AddMessageFilter_ConsumingFilter_BlocksDispatchUntilRemoved()
    {
        // A filter that consumes a message posted to our own window stops the message loop from
        // dispatching it. After the filter is removed, the next posted message reaches the window again.
        using RecordingControl control = new();
        RecordingFilter filter = new(control.Handle, consume: true);

        using (new MessageFilterScope(filter))
        {
            PostAndPump(control, TestMessage, 1, 2);

            Assert.Equal([(TestMessage, 1, 2)], filter.Seen);
            Assert.Empty(control.Received);
        }

        PostAndPump(control, TestMessage, 3, 4);

        Assert.Equal([(TestMessage, 1, 2)], filter.Seen);
        Assert.Equal([(TestMessage, 3, 4)], control.Received);
    }

    [WinFormsFact]
    public void Application_AddMessageFilter_PassThroughFilter_SeesMessageBeforeDispatch()
    {
        // A filter that returns false observes the message first and the window still receives it.
        using RecordingControl control = new();
        List<string> order = [];
        control.OnReceived = () => order.Add("window");
        RecordingFilter filter = new(control.Handle, consume: false) { OnSeen = () => order.Add("filter") };

        using (new MessageFilterScope(filter))
        {
            PostAndPump(control, TestMessage, 5, 6);
        }

        Assert.Equal([(TestMessage, 5, 6)], filter.Seen);
        Assert.Equal([(TestMessage, 5, 6)], control.Received);
        Assert.Equal(["filter", "window"], order);
    }

    [WinFormsFact]
    public void Application_AddMessageFilter_ModifyingFilter_DispatchesRewrittenMessage()
    {
        // A modifying filter changes the message by reference; the message loop dispatches the rewritten
        // message, including its new target window, instead of the original one.
        using RecordingControl source = new();
        using RecordingControl target = new();
        RewritingModifyFilter filter = new(source.Handle, target.Handle);

        using (new MessageFilterScope(filter))
        {
            PostAndPump(source, TestMessage, 7, 8);
        }

        Assert.Empty(source.Received);
        Assert.Equal([(ReplacementMessage, 70, 80)], target.Received);
    }

    [WinFormsFact]
    public void Application_AddMessageFilter_PlainFilterChanges_AreNotDispatched()
    {
        // A plain filter receives its own copy of the message, so changing it does not alter what the
        // message loop dispatches, nor which window receives it.
        using RecordingControl source = new();
        using RecordingControl other = new();
        RewritingPlainFilter filter = new(source.Handle, other.Handle);

        using (new MessageFilterScope(filter))
        {
            PostAndPump(source, TestMessage, 7, 8);
        }

        Assert.Equal(1, filter.CallCount);
        Assert.Equal([(TestMessage, 7, 8)], source.Received);
        Assert.Empty(other.Received);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Application_FilterMessage_ModifyingFilter_CopiesChangesBackToCaller(bool consume)
    {
        // FilterMessage passes the message by reference: changes made by a modifying filter are copied
        // back to the caller's message whether or not the filter consumes it, and the filter's result
        // is returned.
        RewritingModifyFilter filter = new(hwnd: 0x1234, newHwnd: 0x5678, consume);
        Message message = Message.Create(0x1234, TestMessage, 7, 8);

        using (new MessageFilterScope(filter))
        {
            Assert.Equal(consume, Application.FilterMessage(ref message));
        }

        Assert.Equal((nint)0x5678, message.HWnd);
        Assert.Equal(ReplacementMessage, message.Msg);
        Assert.Equal((nint)70, message.WParam);
        Assert.Equal((nint)80, message.LParam);
    }

    [WinFormsFact]
    public void Application_FilterMessage_PlainFilterChanges_ReachLaterFiltersButNotCaller()
    {
        // A plain filter's changes are visible to filters that run after it for the same message, but the
        // caller's message is left unchanged.
        RewritingPlainFilter rewriter = new(hwnd: 0x1234, newHwnd: 0x5678);
        RecordingFilter observer = new(hwnd: 0x5678, consume: false);
        Message message = Message.Create(0x1234, TestMessage, 7, 8);

        using (new MessageFilterScope(rewriter))
        using (new MessageFilterScope(observer))
        {
            Assert.False(Application.FilterMessage(ref message));
        }

        Assert.Equal([(ReplacementMessage, 70, 80)], observer.Seen);
        Assert.Equal((nint)0x1234, message.HWnd);
        Assert.Equal(TestMessage, message.Msg);
        Assert.Equal((nint)7, message.WParam);
        Assert.Equal((nint)8, message.LParam);
    }

    [WinFormsFact]
    public void Application_FilterMessage_ModifyingFilterAddedLater_RunsBeforePlainFilters()
    {
        // Modifying filters are placed ahead of previously added plain filters, so they run first.
        List<string> order = [];
        RecordingFilter plain = new(hwnd: 0x1234, consume: false) { OnSeen = () => order.Add("plain") };
        RecordingModifyFilter modifying = new(hwnd: 0x1234) { OnSeen = () => order.Add("modifying") };
        Message message = Message.Create(0x1234, TestMessage, 1, 2);

        using (new MessageFilterScope(plain))
        using (new MessageFilterScope(modifying))
        {
            Assert.False(Application.FilterMessage(ref message));
        }

        Assert.Equal(["modifying", "plain"], order);
    }

    [WinFormsFact]
    public void Application_FilterMessage_MixedFilters_CopiesBackOnlyModifyingFilterChanges()
    {
        // When a modifying filter runs before a plain filter, the plain filter sees the rewritten message,
        // but only the modifying filter's changes reach the caller; the plain filter's later edits do not.
        RecordingFilter plain = new(hwnd: 0x5678, consume: false)
        {
            Mutate = (ref Message m) =>
            {
                m.HWnd = 0x9ABC;
                m.WParam = 999;
                m.LParam = 999;
            }
        };

        RewritingModifyFilter modifying = new(hwnd: 0x1234, newHwnd: 0x5678);
        Message message = Message.Create(0x1234, TestMessage, 7, 8);

        using (new MessageFilterScope(plain))
        using (new MessageFilterScope(modifying))
        {
            Assert.False(Application.FilterMessage(ref message));
        }

        Assert.Equal([(ReplacementMessage, 70, 80)], plain.Seen);
        Assert.Equal((nint)0x5678, message.HWnd);
        Assert.Equal(ReplacementMessage, message.Msg);
        Assert.Equal((nint)70, message.WParam);
        Assert.Equal((nint)80, message.LParam);
    }

    [WinFormsFact]
    public void Application_FilterMessage_ConsumingFilter_StopsLaterFilters()
    {
        // Once a filter consumes a message, filters added after it are not called for that message.
        RecordingFilter consuming = new(hwnd: 0x1234, consume: true);
        RecordingFilter later = new(hwnd: 0x1234, consume: false);
        Message message = Message.Create(0x1234, TestMessage, 1, 2);

        using (new MessageFilterScope(consuming))
        using (new MessageFilterScope(later))
        {
            Assert.True(Application.FilterMessage(ref message));
        }

        Assert.Single(consuming.Seen);
        Assert.Empty(later.Seen);
    }

    [WinFormsFact]
    public void Application_FilterMessage_FiltersChangedDuringFiltering_ApplyFromNextMessage()
    {
        // Adding or removing filters from inside PreFilterMessage does not change the filters used for the
        // current message, even when the filter re-enters FilterMessage; the change applies from the next
        // top-level message.
        RecordingFilter removed = new(hwnd: 0x1234, consume: false);
        RecordingFilter added = new(hwnd: 0x1234, consume: false);
        bool changed = false;
        RecordingFilter changer = new(hwnd: 0x1234, consume: false)
        {
            OnSeen = () =>
            {
                if (!changed)
                {
                    changed = true;
                    Application.RemoveMessageFilter(removed);
                    Application.AddMessageFilter(added);

                    Message nested = Message.Create(0x1234, TestMessage, 9, 0);
                    Assert.False(Application.FilterMessage(ref nested));
                }
            }
        };

        using (new MessageFilterScope(changer))
        using (new MessageFilterScope(removed))
        {
            try
            {
                Message first = Message.Create(0x1234, TestMessage, 1, 0);
                Assert.False(Application.FilterMessage(ref first));

                Assert.Equal([(TestMessage, 9, 0), (TestMessage, 1, 0)], removed.Seen);
                Assert.Empty(added.Seen);

                Message second = Message.Create(0x1234, TestMessage, 2, 0);
                Assert.False(Application.FilterMessage(ref second));
            }
            finally
            {
                Application.RemoveMessageFilter(added);
            }
        }

        Assert.Equal([(TestMessage, 1, 0), (TestMessage, 9, 0), (TestMessage, 2, 0)], changer.Seen);
        Assert.Equal([(TestMessage, 9, 0), (TestMessage, 1, 0)], removed.Seen);
        Assert.Equal([(TestMessage, 2, 0)], added.Seen);
    }

    [WinFormsFact]
    public void Application_AddMessageFilter_SameFilterTwice_IsCalledOncePerRegistration()
    {
        // Each registration of the same filter instance is called; removing it once removes one registration.
        RecordingFilter filter = new(hwnd: 0x1234, consume: false);
        Message message = Message.Create(0x1234, TestMessage, 1, 2);

        using (new MessageFilterScope(filter))
        {
            using (new MessageFilterScope(filter))
            {
                Assert.False(Application.FilterMessage(ref message));
                Assert.Equal(2, filter.Seen.Count);
            }

            Assert.False(Application.FilterMessage(ref message));
            Assert.Equal(3, filter.Seen.Count);
        }

        Assert.False(Application.FilterMessage(ref message));
        Assert.Equal(3, filter.Seen.Count);
    }

    [WinFormsFact]
    public void Application_AddMessageFilter_Null_IsIgnored()
    {
        // Adding a null filter is a no-op: filtering does not throw and leaves the message alone.
        Application.AddMessageFilter(null);
        Message message = Message.Create(0x1234, TestMessage, 1, 2);

        Assert.False(Application.FilterMessage(ref message));
        Assert.Equal(TestMessage, message.Msg);
        Assert.Equal((nint)1, message.WParam);
        Assert.Equal((nint)2, message.LParam);
    }

    [WinFormsFact]
    public void Application_RemoveMessageFilter_NotAdded_LeavesInstalledFiltersActive()
    {
        // Removing a filter that was never added does nothing; installed filters keep receiving messages.
        RecordingFilter installed = new(hwnd: 0x1234, consume: true);
        RecordingFilter neverAdded = new(hwnd: 0x1234, consume: true);
        Message message = Message.Create(0x1234, TestMessage, 1, 2);

        using (new MessageFilterScope(installed))
        {
            Application.RemoveMessageFilter(neverAdded);
            Assert.True(Application.FilterMessage(ref message));
        }

        Assert.Single(installed.Seen);
        Assert.Empty(neverAdded.Seen);
    }

    private static void PostAndPump(Control control, int msg, nint wParam, nint lParam)
    {
        Assert.True(PInvokeCore.PostMessage(control, (MessageId)msg, (WPARAM)(nuint)wParam, (LPARAM)lParam));

        // DoEvents drains everything currently queued for this thread, including the message just posted.
        Application.DoEvents();
    }

    private sealed class MessageFilterScope : IDisposable
    {
        private readonly IMessageFilter _filter;

        public MessageFilterScope(IMessageFilter filter)
        {
            _filter = filter;
            Application.AddMessageFilter(filter);
        }

        public void Dispose() => Application.RemoveMessageFilter(_filter);
    }

    private sealed class RecordingControl : Control
    {
        public RecordingControl() => Assert.NotEqual(0, Handle);

        public List<(int Msg, nint WParam, nint LParam)> Received { get; } = [];

        public Action? OnReceived { get; set; }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg is TestMessage or ReplacementMessage)
            {
                Received.Add((m.Msg, m.WParam, m.LParam));
                OnReceived?.Invoke();
                return;
            }

            base.WndProc(ref m);
        }
    }

    private delegate void MessageMutator(ref Message m);

    private class RecordingFilter(nint hwnd, bool consume) : IMessageFilter
    {
        public List<(int Msg, nint WParam, nint LParam)> Seen { get; } = [];

        public Action? OnSeen { get; init; }

        public MessageMutator? Mutate { get; init; }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.HWnd != hwnd || m.Msg is not (TestMessage or ReplacementMessage))
            {
                return false;
            }

            Seen.Add((m.Msg, m.WParam, m.LParam));
            OnSeen?.Invoke();
            Mutate?.Invoke(ref m);
            return consume;
        }
    }

    private sealed class RecordingModifyFilter(nint hwnd) : RecordingFilter(hwnd, consume: false), IMessageModifyAndFilter
    {
    }

    private class RewritingPlainFilter(nint hwnd, nint newHwnd, bool consume = false) : IMessageFilter
    {
        public int CallCount { get; private set; }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.HWnd != hwnd || m.Msg != TestMessage)
            {
                return false;
            }

            CallCount++;
            m.HWnd = newHwnd;
            m.Msg = ReplacementMessage;
            m.WParam = m.WParam * 10;
            m.LParam = m.LParam * 10;
            return consume;
        }
    }

    private sealed class RewritingModifyFilter(nint hwnd, nint newHwnd, bool consume = false)
        : RewritingPlainFilter(hwnd, newHwnd, consume), IMessageModifyAndFilter
    {
    }
}
