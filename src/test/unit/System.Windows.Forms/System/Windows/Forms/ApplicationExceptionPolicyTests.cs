// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Runtime.ExceptionServices;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests exception policy in fresh processes so handle creation and application defaults cannot leak between tests.
/// </summary>
public class ApplicationExceptionPolicyTests
{
    [Theory]
    [InlineData(UnhandledExceptionMode.Automatic, UnhandledExceptionMode.Automatic, false, false)]
    [InlineData(UnhandledExceptionMode.Automatic, UnhandledExceptionMode.CatchException, false, false)]
    [InlineData(UnhandledExceptionMode.Automatic, UnhandledExceptionMode.ThrowException, true, false)]
    [InlineData(UnhandledExceptionMode.CatchException, UnhandledExceptionMode.Automatic, false, false)]
    [InlineData(UnhandledExceptionMode.CatchException, UnhandledExceptionMode.CatchException, false, false)]
    [InlineData(UnhandledExceptionMode.CatchException, UnhandledExceptionMode.ThrowException, true, false)]
    [InlineData(UnhandledExceptionMode.ThrowException, UnhandledExceptionMode.Automatic, true, true)]
    [InlineData(UnhandledExceptionMode.ThrowException, UnhandledExceptionMode.CatchException, false, true)]
    [InlineData(UnhandledExceptionMode.ThrowException, UnhandledExceptionMode.ThrowException, true, true)]
    public void SetUnhandledExceptionMode_ThreadPolicyOverridesApplicationPolicy(
        UnhandledExceptionMode applicationMode,
        UnhandledExceptionMode threadMode,
        bool propagates,
        bool otherThreadPropagates)
    {
        // Scenario: explicit thread policy wins; Automatic inherits the application policy, and other threads remain independent.
        using RemoteInvokeHandle child = RemoteExecutor.Invoke((applicationValue, threadValue, expected, otherExpected) =>
        {
            UnhandledExceptionMode applicationMode = Enum.Parse<UnhandledExceptionMode>(applicationValue);
            UnhandledExceptionMode threadMode = Enum.Parse<UnhandledExceptionMode>(threadValue);
            RunInSta(() =>
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: false);
                Application.SetUnhandledExceptionMode(applicationMode, threadScope: false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: true);
                Application.SetUnhandledExceptionMode(threadMode, threadScope: true);
                AssertExceptionRouting(bool.Parse(expected));
            });

            RunInSta(() => AssertExceptionRouting(bool.Parse(otherExpected)));
        }, applicationMode.ToString(), threadMode.ToString(), propagates.ToString(), otherThreadPropagates.ToString());
    }

    [Fact]
    public void SetUnhandledExceptionMode_DefaultOverloadChangesOnlyCurrentThread()
    {
        // Scenario: the one-argument overload overrides the calling thread without replacing the application's default.
        using RemoteInvokeHandle child = RemoteExecutor.Invoke(() =>
        {
            RunInSta(() =>
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                AssertExceptionRouting(propagates: false);
            });

            RunInSta(() => AssertExceptionRouting(propagates: true));
        });
    }

    [Fact]
    public void SetUnhandledExceptionMode_ApplicationPolicyPreservesCurrentThreadOverride()
    {
        // Scenario: changing the application default does not overwrite an already configured thread override.
        using RemoteInvokeHandle child = RemoteExecutor.Invoke(() =>
        {
            RunInSta(() =>
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException, threadScope: true);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: false);
                AssertExceptionRouting(propagates: false);
            });

            RunInSta(() => AssertExceptionRouting(propagates: true));
        });
    }

    [Theory]
    [InlineData(UnhandledExceptionMode.CatchException)]
    [InlineData(UnhandledExceptionMode.Automatic)]
    public void SetUnhandledExceptionMode_HandledWindowMessage_RaisesThreadException(UnhandledExceptionMode mode)
    {
        // Scenario: native window dispatch reports the original exception and remains usable after a handled failure.
        using RemoteInvokeHandle child = RemoteExecutor.Invoke(modeValue =>
        {
            RunInSta(() =>
            {
                Application.SetUnhandledExceptionMode(Enum.Parse<UnhandledExceptionMode>(modeValue));
                InvalidOperationException expected = new("The window procedure failed.");
                int handlerCalls = 0;
                object? actualSender = null;
                Exception? actualException = null;
                Application.ThreadException += (sender, e) =>
                {
                    actualSender = sender;
                    actualException = e.Exception;
                    handlerCalls++;
                };
                using ExceptionControl control = new(expected);
                Assert.NotEqual(IntPtr.Zero, control.Handle);

                PInvokeCore.SendMessage(control, PInvokeCore.WM_APP);
                Assert.Equal(1, handlerCalls);
                Assert.Same(Thread.CurrentThread, actualSender);
                Assert.Same(expected, actualException);
                PInvokeCore.SendMessage(control, PInvokeCore.WM_APP);
                Assert.Equal(2, handlerCalls);
                Assert.Same(Thread.CurrentThread, actualSender);
                Assert.Same(expected, actualException);
            });
        }, mode.ToString());
    }

    [Fact]
    public void SetUnhandledExceptionMode_ThrowException_WindowCallbackPropagates()
    {
        // Scenario: the window callback rethrows the original exception without notifying ThreadException in propagation mode.
        using RemoteInvokeHandle child = RemoteExecutor.Invoke(() =>
        {
            RunInSta(() =>
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                int handlerCalls = 0;
                Application.ThreadException += (_, _) => handlerCalls++;
                InvalidOperationException expected = new("The window procedure failed.");
                using ExceptionControl control = new(expected);
                var window = NativeWindow.FromHandle(control.Handle);
                Assert.NotNull(window);
                TestAccessor<NativeWindow> accessor = new(window);

                // Stay at the managed callback boundary instead of letting an exception cross native code.
                Assert.Same(expected, Assert.Throws<InvalidOperationException>(() =>
                    accessor.Dynamic.Callback((HWND)control.Handle, PInvokeCore.WM_APP, default(WPARAM), default(LPARAM))));
                Assert.Equal(0, handlerCalls);
            });
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SetUnhandledExceptionMode_AfterHandleCreation_RejectsOnlyAffectedScope(bool threadScope, bool disposeHandle)
    {
        // Scenario: creating even a subsequently destroyed handle locks its thread and the application, but not another thread.
        using RemoteInvokeHandle child = RemoteExecutor.Invoke((scopeValue, disposeValue) =>
        {
            bool threadScope = bool.Parse(scopeValue);
            RunInSta(() =>
            {
                NativeWindow window = new();
                try
                {
                    window.CreateHandle(new CreateParams());
                    IntPtr handle = window.Handle;
                    Assert.NotEqual(IntPtr.Zero, handle);
                    if (bool.Parse(disposeValue))
                    {
                        window.DestroyHandle();
                        Assert.Equal(IntPtr.Zero, window.Handle);
                        Assert.False(PInvoke.IsWindow((HWND)handle));
                    }

                    foreach (UnhandledExceptionMode mode in Enum.GetValues<UnhandledExceptionMode>())
                    {
                        Assert.Throws<InvalidOperationException>(() => Application.SetUnhandledExceptionMode(mode, threadScope));
                    }

                    RunInSta(() =>
                    {
                        if (threadScope)
                        {
                            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: true);
                            AssertExceptionRouting(propagates: true);
                        }
                        else
                        {
                            Assert.Throws<InvalidOperationException>(() =>
                                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException, threadScope: false));
                        }
                    });
                }
                finally
                {
                    window.DestroyHandle();
                }
            });
        }, threadScope.ToString(), disposeHandle.ToString());
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(-1, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    [InlineData(int.MaxValue, false)]
    [InlineData(int.MaxValue, true)]
    public void SetUnhandledExceptionMode_InvalidMode_ThrowsWithoutChangingPolicy(int value, bool threadScope)
    {
        // Scenario: an invalid mode is rejected before handles exist, preserving the previously configured policy.
        using RemoteInvokeHandle child = RemoteExecutor.Invoke((modeValue, scopeValue) =>
        {
            RunInSta(() =>
            {
                bool threadScope = bool.Parse(scopeValue);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope);
                Assert.Throws<InvalidEnumArgumentException>("mode", () =>
                    Application.SetUnhandledExceptionMode((UnhandledExceptionMode)int.Parse(modeValue), threadScope));
                AssertExceptionRouting(propagates: true);
            });
        }, value.ToString(), threadScope.ToString());
    }

    private static void AssertExceptionRouting(bool propagates)
    {
        InvalidOperationException expected = new("The UI callback failed.");
        int handlerCalls = 0;
        ThreadExceptionEventHandler handler = (sender, e) =>
        {
            Assert.Same(Thread.CurrentThread, sender);
            Assert.Same(expected, e.Exception);
            handlerCalls++;
        };
        Application.ThreadException += handler;
        try
        {
            using Control control = new();
            Assert.NotEqual(IntPtr.Zero, control.Handle);
            int callbackCalls = 0;
            IAsyncResult failed = control.BeginInvoke(() =>
            {
                callbackCalls++;
                throw expected;
            });

            // Invoke at a managed boundary: propagation is observable without escaping a native callback and terminating the host.
            if (propagates)
            {
                Assert.Same(expected, Assert.Throws<InvalidOperationException>(() =>
                    control.TestAccessor.Dynamic.InvokeMarshaledCallbacks()));
            }
            else
            {
                control.TestAccessor.Dynamic.InvokeMarshaledCallbacks();
            }

            Assert.Equal(1, callbackCalls);
            Assert.True(failed.IsCompleted);
            Assert.Equal(propagates ? 0 : 1, handlerCalls);

            bool continued = false;
            IAsyncResult following = control.BeginInvoke(() => continued = true);
            control.TestAccessor.Dynamic.InvokeMarshaledCallbacks();
            Assert.True(continued);
            Assert.True(following.IsCompleted);
            Assert.Equal(propagates ? 0 : 1, handlerCalls);
        }
        finally
        {
            Application.ThreadException -= handler;
        }
    }

    private static void RunInSta(Action action)
    {
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        })
        {
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The STA exception-policy test did not finish.");
        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>
    ///  Throws only for the test's explicit message, leaving handle creation and destruction unaffected.
    /// </summary>
    private sealed class ExceptionControl(Exception exception) : Control
    {
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == PInvokeCore.WM_APP)
            {
                throw exception;
            }

            base.WndProc(ref m);
        }
    }
}
