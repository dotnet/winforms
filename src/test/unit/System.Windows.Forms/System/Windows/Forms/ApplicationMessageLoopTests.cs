// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.ExceptionServices;

namespace System.Windows.Forms.Tests;

// The shared WinForms test thread already runs a message loop, so Application.MessageLoop never consults a host
// callback there. Every scenario below runs on its own new STA thread, which starts with no loop and no callback.
public class ApplicationMessageLoopTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    // Scenario: a UI thread with no running WinForms loop and no host callback reports that no message loop exists.
    [WinFormsFact]
    public void Application_MessageLoop_NoLoopAndNoCallback_ReturnsFalse()
    {
        RunOnStaThread(() => Assert.False(Application.MessageLoop));
    }

    // Scenario: a host that pumps messages itself registers a callback; MessageLoop returns whatever the callback
    // reports and asks the callback exactly once per query.
    [WinFormsTheory]
    [BoolData]
    public void Application_RegisterMessageLoop_MessageLoopReturnsCallbackResult(bool hostLoopRunning)
    {
        RunOnStaThread(() =>
        {
            int callCount = 0;
            Application.RegisterMessageLoop(() =>
            {
                callCount++;
                return hostLoopRunning;
            });

            try
            {
                Assert.Equal(hostLoopRunning, Application.MessageLoop);
                Assert.Equal(1, callCount);

                Assert.Equal(hostLoopRunning, Application.MessageLoop);
                Assert.Equal(2, callCount);
            }
            finally
            {
                Application.UnregisterMessageLoop();
            }
        });
    }

    // Scenario: once the host unregisters, its callback is no longer consulted and MessageLoop falls back to false.
    [WinFormsFact]
    public void Application_UnregisterMessageLoop_RemovesRegisteredCallback()
    {
        RunOnStaThread(() =>
        {
            int callCount = 0;
            Application.RegisterMessageLoop(() =>
            {
                callCount++;
                return true;
            });

            try
            {
                Assert.True(Application.MessageLoop);
                Assert.Equal(1, callCount);
            }
            finally
            {
                Application.UnregisterMessageLoop();
            }

            Assert.False(Application.MessageLoop);
            Assert.Equal(1, callCount);
        });
    }

    // Scenario: unregistering when no callback is registered, or unregistering twice, is a harmless no-op.
    [WinFormsFact]
    public void Application_UnregisterMessageLoop_NoCallbackRegistered_Nop()
    {
        RunOnStaThread(() =>
        {
            Application.UnregisterMessageLoop();
            Application.UnregisterMessageLoop();

            Assert.False(Application.MessageLoop);
        });
    }

    // Scenario: registering a null callback clears a previously registered host callback, like UnregisterMessageLoop.
    [WinFormsFact]
    public void Application_RegisterMessageLoop_Null_RemovesRegisteredCallback()
    {
        RunOnStaThread(() =>
        {
            int callCount = 0;
            Application.RegisterMessageLoop(() =>
            {
                callCount++;
                return true;
            });

            try
            {
                Application.RegisterMessageLoop(null);

                Assert.False(Application.MessageLoop);
                Assert.Equal(0, callCount);
            }
            finally
            {
                Application.UnregisterMessageLoop();
            }
        });
    }

    // Scenario: only one host callback is kept per thread; registering a second one replaces the first, which is
    // never consulted again, and unregistering removes the replacement.
    [WinFormsFact]
    public void Application_RegisterMessageLoop_Twice_ReplacesPreviousCallback()
    {
        RunOnStaThread(() =>
        {
            int firstCallCount = 0;
            int secondCallCount = 0;
            Application.RegisterMessageLoop(() =>
            {
                firstCallCount++;
                return false;
            });

            try
            {
                Application.RegisterMessageLoop(() =>
                {
                    secondCallCount++;
                    return true;
                });

                Assert.True(Application.MessageLoop);
                Assert.Equal(0, firstCallCount);
                Assert.Equal(1, secondCallCount);
            }
            finally
            {
                Application.UnregisterMessageLoop();
            }

            Assert.False(Application.MessageLoop);
            Assert.Equal(0, firstCallCount);
            Assert.Equal(1, secondCallCount);
        });
    }

    // Scenario: an exception thrown by the host callback is not swallowed; it surfaces from MessageLoop unchanged.
    [WinFormsFact]
    public void Application_MessageLoop_CallbackThrows_PropagatesException()
    {
        RunOnStaThread(() =>
        {
            InvalidOperationException expected = new("Host loop state is unavailable.");
            Application.RegisterMessageLoop(() => throw expected);

            try
            {
                InvalidOperationException actual = Assert.Throws<InvalidOperationException>(() => Application.MessageLoop);
                Assert.Same(expected, actual);
            }
            finally
            {
                Application.UnregisterMessageLoop();
            }
        });
    }

    // Scenario: host callbacks are tracked per UI thread. Each thread consults only its own callback, a callback on
    // another thread is never invoked, and unregistering on one thread leaves the other thread's callback in place.
    [WinFormsFact]
    public void Application_RegisterMessageLoop_IsPerThread()
    {
        // Signals are intentionally not disposed: a thread that misses its join deadline may still set them later.
        ManualResetEventSlim secondRegistered = new();
        ManualResetEventSlim firstRegistered = new();
        ManualResetEventSlim secondChecked = new();
        ManualResetEventSlim firstUnregistered = new();
        int firstCallCount = 0;
        int secondCallCount = 0;

        StaThread first = new(() =>
        {
            try
            {
                Assert.True(secondRegistered.Wait(s_timeout));

                // The other thread's callback is not visible here.
                Assert.False(Application.MessageLoop);
                Assert.Equal(0, secondCallCount);

                Application.RegisterMessageLoop(() =>
                {
                    firstCallCount++;
                    return true;
                });

                try
                {
                    try
                    {
                        Assert.True(Application.MessageLoop);
                        Assert.Equal(1, firstCallCount);
                    }
                    finally
                    {
                        firstRegistered.Set();
                    }

                    Assert.True(secondChecked.Wait(s_timeout));
                }
                finally
                {
                    Application.UnregisterMessageLoop();
                }

                Assert.False(Application.MessageLoop);
                Assert.Equal(1, firstCallCount);
            }
            finally
            {
                // Never leave the other thread waiting on a signal this thread failed to send.
                firstRegistered.Set();
                firstUnregistered.Set();
            }
        });

        StaThread second = new(() =>
        {
            try
            {
                Application.RegisterMessageLoop(() =>
                {
                    secondCallCount++;
                    return false;
                });

                try
                {
                    try
                    {
                        secondRegistered.Set();
                        Assert.True(firstRegistered.Wait(s_timeout));

                        // The other thread's callback reports a running loop, but this thread consults only its own.
                        Assert.False(Application.MessageLoop);
                        Assert.Equal(1, secondCallCount);
                        Assert.Equal(1, firstCallCount);
                    }
                    finally
                    {
                        secondChecked.Set();
                    }

                    // Unregistering on the other thread does not remove this thread's callback.
                    Assert.True(firstUnregistered.Wait(s_timeout));
                    Assert.False(Application.MessageLoop);
                    Assert.Equal(2, secondCallCount);
                    Assert.Equal(1, firstCallCount);
                }
                finally
                {
                    Application.UnregisterMessageLoop();
                }
            }
            finally
            {
                secondRegistered.Set();
                secondChecked.Set();
            }
        });

        JoinAll(first, second);
    }

    // Scenario: while a WinForms message loop is running on the thread, MessageLoop reports true from the thread's own
    // loop state without asking the host callback, even though the callback reports that no loop is running.
    [WinFormsFact]
    public void Application_MessageLoop_RunningLoop_ReturnsTrueWithoutCallingCallback()
    {
        int callCount = 0;
        bool insideRun = false;
        int callCountInsideRun = -1;

        // Application.Run disposes this thread's context, and the registered callback with it, when the loop ends.
        StaThread loopThread = new(
            () =>
            {
                Application.RegisterMessageLoop(() =>
                {
                    callCount++;
                    return false;
                });

                Assert.False(Application.MessageLoop);
                Assert.Equal(1, callCount);

                using ApplicationContext context = new();
                EventHandler? onIdle = null;
                onIdle = (sender, e) =>
                {
                    Application.Idle -= onIdle;
                    try
                    {
                        insideRun = Application.MessageLoop;
                        callCountInsideRun = callCount;
                    }
                    finally
                    {
                        context.ExitThread();
                    }
                };

                Application.Idle += onIdle;
                Application.Run(context);
            },
            disposeThreadContext: false);

        JoinAll(loopThread);
        Assert.True(insideRun);
        Assert.Equal(1, callCountInsideRun);
        Assert.Equal(1, callCount);
    }

    // Scenario: a WinForms message loop running on another UI thread does not make this thread report a loop; this
    // thread still reports only its own state, including the answer of its own host callback.
    [WinFormsFact]
    public void Application_MessageLoop_OtherThreadRunningLoop_ReportsCurrentThreadState()
    {
        // Signals are intentionally not disposed: a thread that misses its join deadline may still set them later.
        ManualResetEventSlim loopRunning = new();
        ManualResetEventSlim otherChecked = new();
        bool insideRun = false;
        bool checkedWhileLoopRunning = false;

        // Application.Run disposes this thread's context when the loop ends.
        StaThread loopThread = new(
            () =>
            {
                try
                {
                    using ApplicationContext context = new();
                    EventHandler? onIdle = null;
                    onIdle = (sender, e) =>
                    {
                        Application.Idle -= onIdle;
                        try
                        {
                            insideRun = Application.MessageLoop;

                            // Keep this thread's loop running until the other thread has observed its own state.
                            loopRunning.Set();
                            checkedWhileLoopRunning = otherChecked.Wait(s_timeout);
                        }
                        finally
                        {
                            context.ExitThread();
                        }
                    };

                    Application.Idle += onIdle;
                    Application.Run(context);
                }
                finally
                {
                    loopRunning.Set();
                }
            },
            disposeThreadContext: false);

        StaThread checkingThread = new(() =>
        {
            try
            {
                Assert.True(loopRunning.Wait(s_timeout));
                Assert.False(Application.MessageLoop);

                int callCount = 0;
                Application.RegisterMessageLoop(() =>
                {
                    callCount++;
                    return true;
                });

                try
                {
                    Assert.True(Application.MessageLoop);
                    Assert.Equal(1, callCount);
                }
                finally
                {
                    Application.UnregisterMessageLoop();
                }

                Assert.False(Application.MessageLoop);
            }
            finally
            {
                otherChecked.Set();
            }
        });

        JoinAll(checkingThread, loopThread);
        Assert.True(insideRun);
        Assert.True(checkedWhileLoopRunning, "The other thread's loop ended before this thread's state was checked.");
    }

    private static void RunOnStaThread(Action action) => JoinAll(new StaThread(action));

    // Waits for every thread before reporting failures, so shared signals outlive all threads that use them and a
    // peer's original failure is reported rather than only the timeout it caused.
    private static void JoinAll(params StaThread[] threads)
    {
        List<Exception> failures = [];
        foreach (StaThread thread in threads)
        {
            if (thread.Join() is { } failure)
            {
                failures.Add(failure.SourceException);
            }
        }

        if (failures.Count == 1)
        {
            ExceptionDispatchInfo.Throw(failures[0]);
        }

        if (failures.Count > 1)
        {
            throw new AggregateException(failures);
        }
    }

    private sealed class StaThread
    {
        private readonly Thread _thread;
        private ExceptionDispatchInfo? _exception;

        // Threads that never complete Application.Run dispose their WinForms thread context on exit so it doesn't
        // linger in the process. Application.Run already disposes it when its loop ends, so a Run thread disposes it
        // only when it fails, possibly before reaching Run.
        public StaThread(Action action, bool disposeThreadContext = true)
        {
            _thread = new(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    _exception = ExceptionDispatchInfo.Capture(ex);
                }
                finally
                {
                    if (disposeThreadContext || _exception is not null)
                    {
                        Application.ExitThread();
                    }
                }
            })
            {
                IsBackground = true
            };

            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }

        public ExceptionDispatchInfo? Join()
        {
            // Allow for a peer thread that is itself waiting up to the full timeout before failing.
            if (!_thread.Join(s_timeout * 2))
            {
                return ExceptionDispatchInfo.Capture(new TimeoutException("The STA test thread did not finish in time."));
            }

            return _exception;
        }
    }
}
