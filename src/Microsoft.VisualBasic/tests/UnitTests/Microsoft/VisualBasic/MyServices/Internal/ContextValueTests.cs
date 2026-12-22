// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.VisualBasic.MyServices.Internal.Tests;

public class ContextValueTests
{
    private static readonly TimeSpan s_threadTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan s_barrierTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public void NoValue()
    {
        Assert.Null((new ContextValue<string>()).Value);
        Assert.Throws<NullReferenceException>(() => (new ContextValue<int>()).Value);
    }

    // A nullable value type that was never set reads back as null rather than throwing.
    [Fact]
    public void Value_UnsetNullableValueType_ReturnsNull()
    {
        ContextValue<int?> context = new();

        Assert.Null(context.Value);

        context.Value = 5;
        Assert.Equal(5, context.Value);

        context.Value = null;
        Assert.Null(context.Value);
    }

    // Explicitly storing the default value of a value type is distinct from never setting it:
    // the stored default reads back instead of throwing.
    [Fact]
    public void Value_SetValueTypeDefault_ReturnsDefaultInsteadOfThrowing()
    {
        ContextValue<int> intContext = new()
        {
            Value = 0
        };
        ContextValue<DateTime> dateContext = new()
        {
            Value = default
        };

        Assert.Equal(0, intContext.Value);
        Assert.Equal(default, dateContext.Value);
    }

    // A reference value can be overwritten and explicitly cleared back to null on the same thread.
    [Fact]
    public void Value_OverwriteAndClearReference_ReturnsLatestValue()
    {
        ContextValue<string> context = new()
        {
            Value = "first"
        };
        Assert.Equal("first", context.Value);

        context.Value = "second";
        Assert.Equal("second", context.Value);

        context.Value = null;
        Assert.Null(context.Value);

        context.Value = string.Empty;
        Assert.Same(string.Empty, context.Value);
    }

    // The stored object is returned by reference, not copied.
    [Fact]
    public void Value_SetReference_ReturnsSameInstance()
    {
        List<int> list = [1, 2, 3];
        ContextValue<List<int>> context = new()
        {
            Value = list
        };

        Assert.Same(list, context.Value);
    }

    [Fact]
    public void MultipleInstances()
    {
        ContextValue<int> context1 = new()
        {
            Value = 1
        };
        ContextValue<int> context2 = new()
        {
            Value = 2
        };
        Assert.Equal(1, context1.Value);
        Assert.Equal(2, context2.Value);
    }

    // Setting one instance on a thread leaves other instances of the same type unset on that thread,
    // and changing or clearing one instance does not affect another.
    [Fact]
    public void Value_SetOneInstance_OtherInstancesOnSameThreadRemainIndependent()
    {
        ContextValue<int> intContext1 = new()
        {
            Value = 1
        };
        ContextValue<int> intContext2 = new();
        ContextValue<string> stringContext1 = new()
        {
            Value = "one"
        };
        ContextValue<string> stringContext2 = new();

        Assert.Throws<NullReferenceException>(() => intContext2.Value);
        Assert.Null(stringContext2.Value);

        intContext2.Value = 2;
        stringContext2.Value = "two";
        intContext1.Value = 10;
        stringContext1.Value = null;

        Assert.Equal(10, intContext1.Value);
        Assert.Equal(2, intContext2.Value);
        Assert.Null(stringContext1.Value);
        Assert.Equal("two", stringContext2.Value);
    }

    // A value set on the test thread is not visible on another thread, and setting or clearing the
    // value on the other thread does not change the test thread's value. Observations are captured on
    // the worker thread and asserted here so that a mismatch fails the test instead of crashing the worker.
    [Fact]
    public void MultipleThreads()
    {
        ContextValue<string> context = new()
        {
            Value = "Hello"
        };

        string initialOnWorker = "not observed";
        string afterSetOnWorker = null;
        string afterClearOnWorker = "not observed";

        RunOnOwnedThread(() =>
        {
            initialOnWorker = context.Value;
            context.Value = "World";
            afterSetOnWorker = context.Value;
            context.Value = null;
            afterClearOnWorker = context.Value;
        });

        Assert.Null(initialOnWorker);
        Assert.Equal("World", afterSetOnWorker);
        Assert.Null(afterClearOnWorker);
        Assert.Equal("Hello", context.Value);
    }

    // An unset value type throws on another thread even when the originating thread has a value, and a
    // value set on a thread that has since exited is not visible to a later thread.
    [Fact]
    public void Value_ValueTypeSetOnOtherThread_RemainsUnsetOnNewThreads()
    {
        ContextValue<int> context = new()
        {
            Value = 42
        };

        Exception firstWorkerGetException = null;
        int firstWorkerValueAfterSet = -1;

        RunOnOwnedThread(() =>
        {
            firstWorkerGetException = Record.Exception(() => context.Value);
            context.Value = 7;
            firstWorkerValueAfterSet = context.Value;
        });

        Exception secondWorkerGetException = null;

        RunOnOwnedThread(() => secondWorkerGetException = Record.Exception(() => context.Value));

        Assert.IsType<NullReferenceException>(firstWorkerGetException);
        Assert.Equal(7, firstWorkerValueAfterSet);
        Assert.IsType<NullReferenceException>(secondWorkerGetException);
        Assert.Equal(42, context.Value);
    }

    // Two threads running at the same time each write different values to the same two instances.
    // Every thread reads back only its own values for each instance, and the test thread's values
    // are unchanged.
    [Fact]
    public void Value_ConcurrentThreadsAndInstances_AreIsolated()
    {
        ContextValue<int> contextA = new()
        {
            Value = 1
        };
        ContextValue<int> contextB = new()
        {
            Value = 2
        };

        Barrier barrier = new(participantCount: 2);
        ThreadObservation first = new();
        ThreadObservation second = new();

        OwnedThread firstThread = StartOwnedThread(() => Observe(first, valueA: 10, valueB: 20));
        OwnedThread secondThread = StartOwnedThread(() => Observe(second, valueA: 100, valueB: 200));

        // Join both workers before asserting, and dispose the barrier only after both have exited so
        // that a worker still waiting on it can never observe a disposed barrier.
        bool firstJoined = firstThread.Join();
        bool secondJoined = secondThread.Join();
        if (firstJoined && secondJoined)
        {
            barrier.Dispose();
        }

        Assert.True(firstJoined);
        Assert.True(secondJoined);
        firstThread.AssertNoException();
        secondThread.AssertNoException();

        AssertObservation(first, expectedA: 10, expectedB: 20);
        AssertObservation(second, expectedA: 100, expectedB: 200);
        Assert.Equal(1, contextA.Value);
        Assert.Equal(2, contextB.Value);

        void Observe(ThreadObservation observation, int valueA, int valueB)
        {
            observation.InitialAException = Record.Exception(() => contextA.Value);
            observation.InitialBException = Record.Exception(() => contextB.Value);
            contextA.Value = valueA;
            contextB.Value = valueB;

            // Read back only after both threads have written their values.
            observation.BarrierReached = barrier.SignalAndWait(s_barrierTimeout);
            observation.FinalA = contextA.Value;
            observation.FinalB = contextB.Value;
        }

        static void AssertObservation(ThreadObservation observation, int expectedA, int expectedB)
        {
            Assert.IsType<NullReferenceException>(observation.InitialAException);
            Assert.IsType<NullReferenceException>(observation.InitialBException);
            Assert.True(observation.BarrierReached);
            Assert.Equal(expectedA, observation.FinalA);
            Assert.Equal(expectedB, observation.FinalB);
        }
    }

    // Two threads released together make the first access to storage that no other test uses, attempting
    // to race the lazy creation of the shared per-type storage. Because the race depends on timing, the
    // scenario is repeated with several distinct marker reference types, each of which has its own
    // storage that is uninitialized when this test first runs. Each thread must read back the object it
    // stored, and the test thread, which never set a value, must still see none.
    [Fact]
    public void Value_ConcurrentFirstUse_EachThreadKeepsItsOwnValue()
    {
        RunConcurrentFirstUseAttempt<byte>();
        RunConcurrentFirstUseAttempt<short>();
        RunConcurrentFirstUseAttempt<int>();
        RunConcurrentFirstUseAttempt<long>();
        RunConcurrentFirstUseAttempt<float>();
        RunConcurrentFirstUseAttempt<double>();
        RunConcurrentFirstUseAttempt<decimal>();
        RunConcurrentFirstUseAttempt<char>();
    }

    private static void RunConcurrentFirstUseAttempt<TAttempt>()
    {
        ContextValue<ColdStartValue<TAttempt>> context = new();

        Barrier barrier = new(participantCount: 2);
        ColdStartValue<TAttempt> firstValue = new();
        ColdStartValue<TAttempt> secondValue = new();
        ColdStartObservation first = new();
        ColdStartObservation second = new();

        OwnedThread firstThread = StartOwnedThread(() => Observe(first, firstValue));
        OwnedThread secondThread = StartOwnedThread(() => Observe(second, secondValue));

        bool firstJoined = firstThread.Join();
        bool secondJoined = secondThread.Join();
        if (firstJoined && secondJoined)
        {
            barrier.Dispose();
        }

        Assert.True(firstJoined);
        Assert.True(secondJoined);
        firstThread.AssertNoException();
        secondThread.AssertNoException();

        AssertObservation(first, firstValue);
        AssertObservation(second, secondValue);
        Assert.Null(context.Value);

        void Observe(ColdStartObservation observation, ColdStartValue<TAttempt> value)
        {
            // Release both threads together so that their first accesses overlap as closely as possible.
            // After a timed-out wait the thread stops, so that its next signal cannot be paired with the
            // other thread's wait for a different phase.
            observation.StartBarrierReached = barrier.SignalAndWait(s_barrierTimeout);
            if (!observation.StartBarrierReached)
            {
                return;
            }

            context.Value = value;

            // Read back only after both threads have written their values.
            observation.ReadBarrierReached = barrier.SignalAndWait(s_barrierTimeout);
            if (!observation.ReadBarrierReached)
            {
                return;
            }

            observation.Final = context.Value;
        }

        static void AssertObservation(ColdStartObservation observation, object expected)
        {
            Assert.True(observation.StartBarrierReached);
            Assert.True(observation.ReadBarrierReached);
            Assert.Same(expected, observation.Final);
        }
    }

    private static void RunOnOwnedThread(Action action) => StartOwnedThread(action).JoinAndAssertCompleted();

    private static OwnedThread StartOwnedThread(Action action)
    {
        OwnedThread ownedThread = new(action);
        ownedThread.Start();
        return ownedThread;
    }

    // Runs work on a dedicated background thread and records any exception so that it is reported on
    // the test thread instead of terminating the test process.
    private sealed class OwnedThread
    {
        private readonly Thread _thread;
        private Exception _exception;

        public OwnedThread(Action action)
        {
            _thread = new(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    _exception = ex;
                }
            })
            {
                IsBackground = true
            };
        }

        public void Start() => _thread.Start();

        public bool Join() => _thread.Join(s_threadTimeout);

        public void AssertNoException() => Assert.Null(_exception);

        public void JoinAndAssertCompleted()
        {
            Assert.True(Join());
            AssertNoException();
        }
    }

    private sealed class ThreadObservation
    {
        public Exception InitialAException { get; set; }
        public Exception InitialBException { get; set; }
        public bool BarrierReached { get; set; }
        public int FinalA { get; set; } = -1;
        public int FinalB { get; set; } = -1;
    }

    // Marker reference type used only by the concurrent first-use test. Each closed type is used by a single
    // attempt, so its shared storage is uninitialized when that attempt first runs.
    private sealed class ColdStartValue<TAttempt>
    {
    }

    private sealed class ColdStartObservation
    {
        public bool StartBarrierReached { get; set; }
        public bool ReadBarrierReached { get; set; }
        public object Final { get; set; }
    }
}
