// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class PictureBoxAnimationTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);

    // Scenario: An animated frame callback survives handle changes and disposal without creating a worker-thread handle.
    [WinFormsTheory]
    [InlineData("Destroy")]
    [InlineData("Recreate")]
    [InlineData("Dispose")]
    [InlineData("DisposeParent")]
    public void AnimationCallback_DuringHandleTeardown_DoesNotCreateWorkerHandle(string operation)
    {
        using MemoryStream imageStream = CreateAnimatedImageStream();
        using Bitmap image = new(imageStream);
        Assert.True(ImageAnimator.CanAnimate(image));

        using ManualResetEventSlim callbackEntered = new();
        using ManualResetEventSlim releaseCallback = new();
        using ManualResetEventSlim callbackResumed = new();
        using ManualResetEventSlim callbackCompleted = new();
        using ManualResetEventSlim teardownStarted = new();
        using BarrierPanel parent = new(teardownStarted);
        using CallbackPictureBox pictureBox = new(callbackEntered, releaseCallback, callbackResumed, callbackCompleted, teardownStarted)
        {
            Image = image
        };
        int ownerThreadId = Environment.CurrentManagedThreadId;
        int workerHandlesCreated = 0;
        pictureBox.HandleCreated += (_, _) =>
        {
            if (Environment.CurrentManagedThreadId != ownerThreadId)
            {
                Interlocked.Increment(ref workerHandlesCreated);
            }
        };
        parent.Controls.Add(pictureBox);
        Assert.True(pictureBox.Visible);
        Assert.NotEqual(IntPtr.Zero, pictureBox.Handle);
        pictureBox.Arm();

        Task<bool>? releaseOnTeardown = null;
        try
        {
            Assert.True(callbackEntered.Wait(s_timeout), "The animation callback did not reach the barrier.");
            releaseOnTeardown = Task.Run(() =>
            {
                bool started = teardownStarted.Wait(s_timeout);
                releaseCallback.Set();
                return started;
            });

            switch (operation)
            {
                case "Destroy":
                    pictureBox.DestroyTestHandle();
                    Assert.False(pictureBox.IsHandleCreated);
                    break;
                case "Recreate":
                    pictureBox.RecreateTestHandle();
                    Assert.True(pictureBox.IsHandleCreated);
                    break;
                case "Dispose":
                case "DisposeParent":
                    if (operation == "Dispose")
                    {
                        pictureBox.Dispose();
                    }
                    else
                    {
                        parent.Dispose();
                    }

                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation));
            }

            Assert.True(releaseOnTeardown.GetAwaiter().GetResult(), "Teardown did not reach the barrier.");
            Assert.True(callbackCompleted.Wait(s_timeout), "The animation callback did not complete.");
            Assert.Null(pictureBox.CallbackException);
            Assert.False(pictureBox.CallbackTimedOut);
            Assert.Equal(0, workerHandlesCreated);
            if (operation == "Destroy")
            {
                Assert.False(pictureBox.IsHandleCreated);
            }
        }
        finally
        {
            teardownStarted.Set();
            releaseCallback.Set();
            pictureBox.Dispose();
            releaseOnTeardown?.GetAwaiter().GetResult();
        }

        int callbacksAfterDisposal = pictureBox.WorkerCallbacks;
        using MemoryStream sentinelStream = CreateAnimatedImageStream();
        using Bitmap sentinelImage = new(sentinelStream);
        using ManualResetEventSlim sentinelAdvanced = new();
        int sentinelCallbacks = 0;
        EventHandler sentinelHandler = (_, _) =>
        {
            if (Interlocked.Increment(ref sentinelCallbacks) == 3)
            {
                sentinelAdvanced.Set();
            }
        };
        ImageAnimator.Animate(sentinelImage, sentinelHandler);
        try
        {
            Assert.True(sentinelAdvanced.Wait(s_timeout), "The animation worker did not advance after disposal.");
        }
        finally
        {
            ImageAnimator.StopAnimate(sentinelImage, sentinelHandler);
        }

        Assert.Equal(callbacksAfterDisposal, pictureBox.WorkerCallbacks);
        Assert.Null(pictureBox.CallbackException);
        Assert.Equal(0, workerHandlesCreated);
    }

    // Scenario: A frame callback completes while handle recreation holds the control lock.
    [WinFormsFact]
    public void AnimationCallback_WhileControlLockHeld_CompletesWithoutHoldingHandleLock()
    {
        using MemoryStream imageStream = CreateAnimatedImageStream();
        using Bitmap image = new(imageStream);
        using ManualResetEventSlim callbackEntered = new();
        using ManualResetEventSlim releaseCallback = new();
        using ManualResetEventSlim callbackResumed = new();
        using ManualResetEventSlim callbackCompleted = new();
        using ManualResetEventSlim teardownStarted = new();
        using Panel parent = new();
        using CallbackPictureBox pictureBox = new(callbackEntered, releaseCallback, callbackResumed, callbackCompleted, teardownStarted)
        {
            Image = image
        };
        parent.Controls.Add(pictureBox);
        Assert.NotEqual(IntPtr.Zero, pictureBox.Handle);
        Lock handleLock = pictureBox.TestAccessor.Dynamic._internalSyncObject;
        pictureBox.Arm();
        try
        {
            Assert.True(callbackEntered.Wait(s_timeout), "The animation callback did not reach the barrier.");
            lock (pictureBox)
            {
                releaseCallback.Set();
                Assert.True(callbackResumed.Wait(s_timeout), "The animation callback did not resume.");
                Assert.True(callbackCompleted.Wait(s_timeout), "The animation callback waited for the control lock.");

                bool acquired = handleLock.TryEnter();
                if (acquired)
                {
                    handleLock.Exit();
                }

                Assert.True(acquired, "The callback held the handle lock while waiting for the control lock.");
            }

            Assert.True(callbackCompleted.Wait(s_timeout), "The animation callback did not complete.");
            Assert.Null(pictureBox.CallbackException);
            Assert.False(pictureBox.CallbackTimedOut);
        }
        finally
        {
            releaseCallback.Set();
        }
    }

    // Scenario: A frame notification delayed by the control lock still invalidates the control.
    [WinFormsFact]
    public void AnimationCallback_WhileControlLockHeld_EventuallyInvalidates()
    {
        using PictureBox pictureBox = new();
        Assert.NotEqual(IntPtr.Zero, pictureBox.Handle);
        int invalidations = 0;
        pictureBox.Invalidated += (_, _) => invalidations++;
        Task? callback = null;
        try
        {
            lock (pictureBox)
            {
                callback = Task.Run(() => pictureBox.OnFrameChanged(null, EventArgs.Empty));
                Assert.True(callback.Wait(s_timeout), "The animation callback waited for the control lock.");
                Assert.Equal(0, invalidations);
            }

            Assert.True(
                SpinWait.SpinUntil(() =>
                {
                    Application.DoEvents();
                    return invalidations > 0;
                }, s_timeout),
                "The deferred frame notification did not invalidate the control.");
            Assert.Equal(1, invalidations);
        }
        finally
        {
            callback?.GetAwaiter().GetResult();
        }
    }

    // Scenario: A frame callback with no handle completes while the control lock is held.
    [WinFormsFact]
    public void AnimationCallback_WithoutHandle_DoesNotWaitForControlLock()
    {
        using ManualResetEventSlim callbackEntered = new();
        using ManualResetEventSlim releaseCallback = new();
        using ManualResetEventSlim callbackResumed = new();
        using ManualResetEventSlim callbackCompleted = new();
        using ManualResetEventSlim teardownStarted = new();
        using ManualResetEventSlim workerStarted = new();
        using Panel parent = new();
        using CallbackPictureBox pictureBox = new(callbackEntered, releaseCallback, callbackResumed, callbackCompleted, teardownStarted);
        parent.Controls.Add(pictureBox);
        Assert.NotEqual(IntPtr.Zero, pictureBox.Handle);
        pictureBox.DestroyTestHandle();
        Assert.False(pictureBox.IsHandleCreated);
        Task? callback = null;
        try
        {
            lock (pictureBox)
            {
                callback = Task.Run(() =>
                {
                    workerStarted.Set();
                    pictureBox.OnFrameChanged(null, EventArgs.Empty);
                });
                Assert.True(workerStarted.Wait(s_timeout), "The callback worker did not start.");
                Assert.True(callback.Wait(s_timeout), "The callback waited for the control lock without a handle.");
            }

            Assert.False(pictureBox.IsHandleCreated);
            Assert.Null(pictureBox.CallbackException);
        }
        finally
        {
            callback?.GetAwaiter().GetResult();
        }
    }

    // Scenario: A marshaled frame callback does not wait for a worker holding the control lock.
    [WinFormsFact]
    public void AnimationCallback_OnOwnerThread_DoesNotWaitForControlLock()
    {
        using ManualResetEventSlim callbackEntered = new();
        using ManualResetEventSlim releaseCallback = new();
        using ManualResetEventSlim callbackResumed = new();
        using ManualResetEventSlim callbackCompleted = new();
        using ManualResetEventSlim teardownStarted = new();
        using ManualResetEventSlim lockHeld = new();
        using ManualResetEventSlim releaseLock = new();
        using CallbackPictureBox pictureBox = new(callbackEntered, releaseCallback, callbackResumed, callbackCompleted, teardownStarted);
        Assert.NotEqual(IntPtr.Zero, pictureBox.Handle);
        Task<bool> worker = Task.Run(() =>
        {
            lock (pictureBox)
            {
                lockHeld.Set();
                return releaseLock.Wait(s_timeout);
            }
        });

        bool released;
        try
        {
            Assert.True(lockHeld.Wait(s_timeout), "The worker did not acquire the control lock.");
            pictureBox.OnFrameChanged(null, EventArgs.Empty);
        }
        finally
        {
            releaseLock.Set();
            released = worker.GetAwaiter().GetResult();
        }

        Assert.True(released, "The callback waited for the worker's control lock.");
        Assert.Null(pictureBox.CallbackException);
    }

    private static MemoryStream CreateAnimatedImageStream()
        => new(Convert.FromHexString(
            "47494638396101000100800000000000FFFFFF21FF0B4E45545343415045322E300301000000"
            + "21F904000A0000002C0000000001000100000202440100"
            + "21F904000A0000002C00000000010001000002024C01003B"));

    /// <summary>
    ///  Signals when parent disposal starts.
    /// </summary>
    private sealed class BarrierPanel(ManualResetEventSlim teardownStarted) : Panel
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                teardownStarted.Set();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///  Holds a real animation callback until the test releases it.
    /// </summary>
    private sealed class CallbackPictureBox(
        ManualResetEventSlim callbackEntered,
        ManualResetEventSlim releaseCallback,
        ManualResetEventSlim callbackResumed,
        ManualResetEventSlim callbackCompleted,
        ManualResetEventSlim teardownStarted) : PictureBox
    {
        private readonly int _ownerThreadId = Environment.CurrentManagedThreadId;
        private int _armed;
        private int _workerCallbacks;
        private Exception? _callbackException;
        private int _callbackTimedOut;

        internal int WorkerCallbacks => Volatile.Read(ref _workerCallbacks);
        internal Exception? CallbackException => Volatile.Read(ref _callbackException);
        internal bool CallbackTimedOut => Volatile.Read(ref _callbackTimedOut) != 0;

        internal void Arm() => Volatile.Write(ref _armed, 1);
        internal void DestroyTestHandle() => DestroyHandle();
        internal void RecreateTestHandle() => RecreateHandle();

        protected override void DestroyHandle()
        {
            teardownStarted.Set();
            base.DestroyHandle();
        }

        internal override void OnFrameChanged(object? sender, EventArgs e)
        {
            bool worker = Environment.CurrentManagedThreadId != _ownerThreadId;
            bool blocked = worker && Interlocked.Exchange(ref _armed, 0) != 0;
            if (worker)
            {
                Interlocked.Increment(ref _workerCallbacks);
            }

            try
            {
                if (blocked)
                {
                    callbackEntered.Set();
                    if (!releaseCallback.Wait(s_timeout))
                    {
                        Volatile.Write(ref _callbackTimedOut, 1);
                    }

                    callbackResumed.Set();
                }

                base.OnFrameChanged(sender, e);
            }
            catch (Exception exception)
            {
                Interlocked.CompareExchange(ref _callbackException, exception, null);
            }
            finally
            {
                if (blocked)
                {
                    callbackCompleted.Set();
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                teardownStarted.Set();
            }

            base.Dispose(disposing);
        }
    }
}
