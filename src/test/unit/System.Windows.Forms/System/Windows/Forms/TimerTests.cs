// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections.Concurrent;
using System.ComponentModel;
using Moq;

namespace System.Windows.Forms.Tests;

public class TimerTests
{
    [WinFormsFact]
    public void Timer_Ctor_Default()
    {
        using SubTimer timer = new();
        Assert.Null(timer.Container);
        Assert.False(timer.DesignMode);
        Assert.False(timer.Enabled);
        Assert.Equal(100, timer.Interval);
        Assert.Null(timer.Site);
        Assert.Null(timer.Tag);
    }

    [WinFormsFact]
    public void Timer_Ctor_IContainer()
    {
        using Container container = new();
        using SubTimer timer = new(container);
        Assert.Same(container, timer.Container);
        Assert.False(timer.DesignMode);
        Assert.False(timer.Enabled);
        Assert.Equal(100, timer.Interval);
        Assert.NotNull(timer.Site);
        Assert.Null(timer.Tag);
    }

    [WinFormsFact]
    public void Timer_Ctor_NullContainer_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("container", () => new Timer(null));
    }

    [WinFormsTheory]
    [BoolData]
    public void Timer_Enabled_Set_GetReturnsExpected(bool value)
    {
        using Timer timer = new()
        {
            Enabled = value
        };
        Assert.Equal(value, timer.Enabled);

        // Set same.
        timer.Enabled = value;
        Assert.Equal(value, timer.Enabled);
    }

    [WinFormsTheory]
    [BoolData]
    public void Timer_Enabled_SetDesignMode_GetReturnsExpected(bool value)
    {
        using SubTimer timer = new();
        Mock<ISite> mockSite = new(MockBehavior.Strict);
        mockSite
            .Setup(s => s.DesignMode)
            .Returns(true);
        timer.Site = mockSite.Object;
        Assert.True(timer.DesignMode);

        timer.Enabled = value;
        Assert.Equal(value, timer.Enabled);

        // Set same.
        timer.Enabled = value;
        Assert.Equal(value, timer.Enabled);

        // NB: disposing the component with strictly mocked object causes tests to fail
        // Moq.MockException : ISite.Container invocation failed with mock behavior Strict.
        // All invocations on the mock must have a corresponding setup.
        timer.Site = null;
    }

    [WinFormsTheory]
    [BoolData]
    public void Timer_Enabled_SetDesignModeAfterEnabling_GetReturnsExpected(bool value)
    {
        using SubTimer timer = new();
        Mock<ISite> mockSite = new(MockBehavior.Strict);
        mockSite
            .Setup(s => s.DesignMode)
            .Returns(true);
        timer.Site = mockSite.Object;
        Assert.True(timer.DesignMode);

        timer.Start();

        mockSite
            .Setup(s => s.DesignMode)
            .Returns(false);

        timer.Enabled = value;
        Assert.Equal(value, timer.Enabled);

        // Set same.
        timer.Enabled = value;
        Assert.Equal(value, timer.Enabled);

        // NB: disposing the component with strictly mocked object causes tests to fail
        // Moq.MockException : ISite.Container invocation failed with mock behavior Strict.
        // All invocations on the mock must have a corresponding setup.
        timer.Site = null;
    }

    [WinFormsTheory]
    [InlineData(1)]
    [InlineData(100)]
    public void Timer_Interval_Set_GetReturnsExpected(int value)
    {
        using Timer timer = new()
        {
            Interval = value
        };
        Assert.Equal(value, timer.Interval);

        // Set same.
        timer.Interval = value;
        Assert.Equal(value, timer.Interval);
    }

    [WinFormsTheory]
    [InlineData(1)]
    [InlineData(100)]
    public void Timer_Interval_SetStarted_GetReturnsExpected(int value)
    {
        using Timer timer = new();
        timer.Start();

        timer.Interval = value;
        Assert.Equal(value, timer.Interval);

        // Set same.
        timer.Interval = value;
        Assert.Equal(value, timer.Interval);
    }

    [WinFormsTheory]
    [InlineData(1)]
    [InlineData(100)]
    public void Timer_Interval_SetStopped_GetReturnsExpected(int value)
    {
        using Timer timer = new();
        timer.Start();
        timer.Stop();

        timer.Interval = value;
        Assert.Equal(value, timer.Interval);

        // Set same.
        timer.Interval = value;
        Assert.Equal(value, timer.Interval);
    }

    [WinFormsTheory]
    [InlineData(1)]
    [InlineData(100)]
    public void Timer_Interval_SetDesignMode_GetReturnsExpected(int value)
    {
        using SubTimer timer = new();
        Mock<ISite> mockSite = new(MockBehavior.Strict);
        mockSite
            .Setup(s => s.DesignMode)
            .Returns(true);
        timer.Site = mockSite.Object;
        Assert.True(timer.DesignMode);

        timer.Interval = value;
        Assert.Equal(value, timer.Interval);

        // Set same.
        timer.Interval = value;
        Assert.Equal(value, timer.Interval);

        // NB: disposing the component with strictly mocked object causes tests to fail
        // Moq.MockException : ISite.Container invocation failed with mock behavior Strict.
        // All invocations on the mock must have a corresponding setup.
        timer.Site = null;
    }

    [WinFormsTheory]
    [InlineData(1)]
    [InlineData(100)]
    public void Timer_Interval_SetDesignModeAfterEnabling_GetReturnsExpected(int value)
    {
        using SubTimer timer = new();
        Mock<ISite> mockSite = new(MockBehavior.Strict);
        mockSite
            .Setup(s => s.DesignMode)
            .Returns(true);
        timer.Site = mockSite.Object;
        Assert.True(timer.DesignMode);

        timer.Start();

        mockSite
            .Setup(s => s.DesignMode)
            .Returns(false);

        timer.Interval = value;
        Assert.Equal(value, timer.Interval);

        // Set same.
        timer.Interval = value;
        Assert.Equal(value, timer.Interval);

        // NB: disposing the component with strictly mocked object causes tests to fail
        // Moq.MockException : ISite.Container invocation failed with mock behavior Strict.
        // All invocations on the mock must have a corresponding setup.
        timer.Site = null;
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Timer_Interval_SetInvalid_ThrowsArgumentOutOfRangeException(int value)
    {
        using Timer timer = new();
        Assert.Throws<ArgumentOutOfRangeException>("value", () => timer.Interval = value);
    }

    [WinFormsTheory]
    [StringWithNullData]
    public void Timer_Tag_Set_GetReturnsExpected(object value)
    {
        using Timer timer = new()
        {
            Tag = value
        };
        Assert.Same(value, timer.Tag);

        // Set same.
        timer.Tag = value;
        Assert.Same(value, timer.Tag);
    }

    [WinFormsTheory]
    [StringWithNullData]
    public void Timer_Tag_SetDesignMode_GetReturnsExpected(object value)
    {
        using SubTimer timer = new();
        Mock<ISite> mockSite = new(MockBehavior.Strict);
        mockSite
            .Setup(s => s.DesignMode)
            .Returns(true);
        timer.Site = mockSite.Object;
        Assert.True(timer.DesignMode);

        timer.Tag = value;
        Assert.Same(value, timer.Tag);

        // Set same.
        timer.Tag = value;
        Assert.Same(value, timer.Tag);

        // NB: disposing the component with strictly mocked object causes tests to fail
        // Moq.MockException : ISite.Container invocation failed with mock behavior Strict.
        // All invocations on the mock must have a corresponding setup.
        timer.Site = null;
    }

    [WinFormsTheory]
    [BoolData]
    public void Timer_Start_Stop_Success(bool designMode)
    {
        using SubTimer timer = new();
        Mock<ISite> mockSite = new(MockBehavior.Strict);
        mockSite
            .Setup(s => s.DesignMode)
            .Returns(designMode);
        timer.Site = mockSite.Object;
        Assert.Equal(designMode, timer.DesignMode);

        // Start
        timer.Start();
        Assert.True(timer.Enabled);

        // Stop.
        timer.Stop();
        Assert.False(timer.Enabled);

        // NB: disposing the component with strictly mocked object causes tests to fail
        // Moq.MockException : ISite.Container invocation failed with mock behavior Strict.
        // All invocations on the mock must have a corresponding setup.
        timer.Site = null;
    }

    [WinFormsTheory]
    [BoolData]
    public void Timer_Start_MultipleTimes_Success(bool designMode)
    {
        using SubTimer timer = new();
        Mock<ISite> mockSite = new(MockBehavior.Strict);
        mockSite
            .Setup(s => s.DesignMode)
            .Returns(designMode);
        timer.Site = mockSite.Object;
        Assert.Equal(designMode, timer.DesignMode);

        // Start
        timer.Start();
        Assert.True(timer.Enabled);

        // Start again.
        timer.Start();
        Assert.True(timer.Enabled);

        // NB: disposing the component with strictly mocked object causes tests to fail
        // Moq.MockException : ISite.Container invocation failed with mock behavior Strict.
        // All invocations on the mock must have a corresponding setup.
        timer.Site = null;
    }

    [WinFormsTheory]
    [BoolData]
    public void Timer_Stop_Restart_Success(bool designMode)
    {
        using SubTimer timer = new();
        Mock<ISite> mockSite = new(MockBehavior.Strict);
        mockSite
            .Setup(s => s.DesignMode)
            .Returns(designMode);
        timer.Site = mockSite.Object;
        Assert.Equal(designMode, timer.DesignMode);

        // Start
        timer.Start();
        Assert.True(timer.Enabled);

        // Stop.
        timer.Stop();
        Assert.False(timer.Enabled);

        // Start again.
        timer.Start();
        Assert.True(timer.Enabled);

        // Stop again.
        timer.Stop();
        Assert.False(timer.Enabled);

        // NB: disposing the component with strictly mocked object causes tests to fail
        // Moq.MockException : ISite.Container invocation failed with mock behavior Strict.
        // All invocations on the mock must have a corresponding setup.
        timer.Site = null;
    }

    [WinFormsTheory]
    [BoolData]
    public void Timer_Stop_MultipleTimes_Success(bool designMode)
    {
        using SubTimer timer = new();
        Mock<ISite> mockSite = new(MockBehavior.Strict);
        mockSite
            .Setup(s => s.DesignMode)
            .Returns(designMode);
        timer.Site = mockSite.Object;
        Assert.Equal(designMode, timer.DesignMode);

        // Start
        timer.Start();
        Assert.True(timer.Enabled);

        // Stop.
        timer.Stop();
        Assert.False(timer.Enabled);

        // Stop again.
        timer.Stop();
        Assert.False(timer.Enabled);

        // NB: disposing the component with strictly mocked object causes tests to fail
        // Moq.MockException : ISite.Container invocation failed with mock behavior Strict.
        // All invocations on the mock must have a corresponding setup.
        timer.Site = null;
    }

    [WinFormsFact]
    public void Timer_OnTick_Invoke_CallsTick()
    {
        using SubTimer timer = new();
        EventArgs eventArgs = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(timer, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        timer.Tick += handler;
        timer.OnTick(eventArgs);
        Assert.Equal(1, callCount);

        // Remove handler.
        timer.Tick -= handler;
        timer.OnTick(eventArgs);
        Assert.Equal(1, callCount);
    }

    // Scenario: a due timer waits for the UI pump, ticks on its owning thread, and stops delivering
    // once stopped or disposed even though the thread continues pumping.
    [StaTheory]
    [BoolData]
    public void Timer_Tick_MessagePumpControlsDelivery(bool dispose)
    {
        try
        {
            VerifyMessagePumpDelivery(dispose);
        }
        finally
        {
            Application.ExitThread();
        }
    }

    private static void VerifyMessagePumpDelivery(bool dispose)
    {
        const int TickInterval = 50;
        using Timer timer = new() { Interval = int.MaxValue };
        ConcurrentQueue<(Thread Thread, object Sender, EventArgs Arguments)> ticks = new();
        Thread owner = Thread.CurrentThread;
        timer.Tick += (sender, e) => ticks.Enqueue((Thread.CurrentThread, sender, e));

        Assert.False(Application.MessageLoop);
        timer.Start();
        Assert.True(timer.Enabled);
        timer.Interval = TickInterval;

        HWND timerWindow = GetTimerWindow(timer);
        WaitForQueuedTimerMessage(timerWindow);
        Assert.False(Application.MessageLoop);
        Assert.Empty(ticks);

        Application.DoEvents();

        Assert.NotEmpty(ticks);
        Assert.True(PInvoke.IsWindow(timerWindow));

        int tickCountBeforeShutdown = ticks.Count;
        WaitForQueuedTimerMessage(timerWindow);
        if (dispose)
        {
            timer.Dispose();
        }
        else
        {
            timer.Stop();
        }

        Assert.False(timer.Enabled);
        Assert.False(PInvoke.IsWindow(timerWindow));
        Assert.Equal(tickCountBeforeShutdown, ticks.Count);

        using Timer sentinel = new() { Interval = 2 * TickInterval };
        bool sentinelTicked = false;
        sentinel.Tick += (_, _) => sentinelTicked = true;
        sentinel.Start();
        WaitForQueuedTimerMessage(GetTimerWindow(sentinel));
        Application.DoEvents();

        Assert.True(sentinelTicked, "A second timer should still tick while messages are pumped.");
        Assert.Equal(tickCountBeforeShutdown, ticks.Count);
        Assert.All(ticks, tick =>
        {
            Assert.Same(owner, tick.Thread);
            Assert.Same(timer, tick.Sender);
            Assert.Same(EventArgs.Empty, tick.Arguments);
        });
    }

    private static HWND GetTimerWindow(Timer timer)
    {
        object nativeWindow = timer.TestAccessor.Dynamic._timerWindow;
        var window = Assert.IsAssignableFrom<NativeWindow>(nativeWindow);
        Assert.False(window.HWND.IsNull);
        return window.HWND;
    }

    private static unsafe void WaitForQueuedTimerMessage(HWND window)
    {
        const int TimeoutMilliseconds = 10_000;
        long deadline = Environment.TickCount64 + TimeoutMilliseconds;

        while (true)
        {
            // A wake can be unrelated. Confirm this window's message without removing or dispatching it.
            MSG message = default;
            if (PInvokeCore.PeekMessage(
                &message, window, PInvokeCore.WM_TIMER, PInvokeCore.WM_TIMER, PEEK_MESSAGE_REMOVE_TYPE.PM_NOREMOVE))
            {
                Assert.Equal(PInvokeCore.WM_TIMER, message.message);
                Assert.Equal(window, message.hwnd);
                return;
            }

            long remaining = deadline - Environment.TickCount64;
            Assert.True(remaining > 0, "No WM_TIMER was queued for the timer window before the deadline.");
            uint result = (uint)PInvokeCore.MsgWaitForMultipleObjectsEx(
                0, null, (uint)remaining, QUEUE_STATUS_FLAGS.QS_TIMER, 0);
            Assert.True(result == (uint)WAIT_EVENT.WAIT_OBJECT_0, $"Waiting for timer input returned 0x{result:X}.");
        }
    }

    [WinFormsFact]
    public void Timer_Dispose_NotStarted_Success()
    {
        using Timer timer = new();
        timer.Dispose();
        Assert.False(timer.Enabled);

        // Call again.
        timer.Dispose();
        Assert.False(timer.Enabled);
    }

    [WinFormsFact]
    public void Timer_Dispose_Started_Success()
    {
        using Timer timer = new();
        timer.Start();

        timer.Dispose();
        Assert.False(timer.Enabled);

        // Call again.
        timer.Dispose();
        Assert.False(timer.Enabled);
    }

    [WinFormsFact]
    public void Timer_Dispose_Stopped_Success()
    {
        using Timer timer = new();
        timer.Start();
        timer.Stop();

        timer.Dispose();
        Assert.False(timer.Enabled);

        // Call again.
        timer.Dispose();
        Assert.False(timer.Enabled);
    }

    [WinFormsFact]
    public void Timer_ToString_Invoke_ReturnsExpected()
    {
        using Timer timer = new();
        Assert.Equal("System.Windows.Forms.Timer, Interval: 100", timer.ToString());
    }

    private class SubTimer : Timer
    {
        public SubTimer() : base()
        {
        }

        public SubTimer(IContainer container) : base(container)
        {
        }

        public new bool DesignMode => base.DesignMode;

        public new void OnTick(EventArgs e) => base.OnTick(e);
    }
}
