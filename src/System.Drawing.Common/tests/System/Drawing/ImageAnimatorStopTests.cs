// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;

namespace System.Drawing.Tests;

/// <summary>
///  Tests the lifetime of image animation registrations.
/// </summary>
public class ImageAnimatorStopTests
{
    private const string AnimatedImageName = "animated-timer-100fps-repeat-infinite.gif";
    private static readonly TimeSpan s_callbackTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public void StopAnimate_OnlyStopsMatchingRegistrationAndAllowsRestart()
    {
        // Stop the second handler on a shared image without stopping the first, then restart it.
        using Bitmap image = new(Helpers.GetTestBitmapPath(AnimatedImageName));
        using Bitmap otherImage = new(Helpers.GetTestBitmapPath(AnimatedImageName));
        FrameCounter first = new();
        FrameCounter second = new();
        EventHandler firstHandler = first.OnFrameChanged;
        EventHandler secondHandler = second.OnFrameChanged;

        try
        {
            ImageAnimator.Animate(image, firstHandler);
            ImageAnimator.Animate(image, secondHandler);
            first.WaitForCount(1);
            second.WaitForCount(1);

            ImageAnimator.StopAnimate(otherImage, secondHandler);
            ImageAnimator.StopAnimate(image, static (_, _) => { });
            second.WaitForCount(second.Count + 1);

            // A separately constructed delegate for the same target and method matches the registration.
            ImageAnimator.StopAnimate(image, new EventHandler(second.OnFrameChanged));
            int stoppedCount = second.Count;

            // The first handler confirms the worker is still advancing this very image while the second is stopped.
            first.WaitForCount(first.Count + 2);
            Assert.Equal(stoppedCount, second.Count);

            ImageAnimator.StopAnimate(image, secondHandler);
            first.WaitForCount(first.Count + 1);
            Assert.Equal(stoppedCount, second.Count);

            ImageAnimator.Animate(image, secondHandler);
            second.WaitForCount(stoppedCount + 1);
        }
        finally
        {
            ImageAnimator.StopAnimate(image, firstHandler);
            ImageAnimator.StopAnimate(image, secondHandler);
        }
    }

    [Fact]
    public void StopAnimate_ReleasesImageAndCallbackTarget()
    {
        // Neither the stopped bitmap nor its callback target should be rooted by the animator.
        using Bitmap continuingImage = new(Helpers.GetTestBitmapPath(AnimatedImageName));
        FrameCounter continuing = new();
        EventHandler continuingHandler = continuing.OnFrameChanged;
        EventHandler firstHandler = static (_, _) => { };

        try
        {
            ImageAnimator.Animate(continuingImage, continuingHandler);
            var (image, target) = CreateStoppedAnimation(firstHandler);

            try
            {
                // Let the worker advance again so a temporary reference from the last pass cannot skew collection.
                continuing.WaitForCount(continuing.Count + 2);
                GC.Collect();
                GC.WaitForPendingFinalizers();

                Assert.False(image.IsAlive, "The stopped image is still rooted.");
                Assert.False(target.IsAlive, "The stopped callback target is still rooted.");
            }
            finally
            {
                if (image.Target is Bitmap stoppedImage)
                {
                    ImageAnimator.StopAnimate(stoppedImage, firstHandler);
                    if (target.Target is FrameCounter stoppedTarget)
                    {
                        ImageAnimator.StopAnimate(stoppedImage, stoppedTarget.OnFrameChanged);
                    }
                }
            }
        }
        finally
        {
            ImageAnimator.StopAnimate(continuingImage, continuingHandler);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Image, WeakReference Target) CreateStoppedAnimation(EventHandler firstHandler)
    {
        Bitmap image = new(Helpers.GetTestBitmapPath(AnimatedImageName));
        FrameCounter target = new();
        EventHandler handler = target.OnFrameChanged;

        try
        {
            ImageAnimator.Animate(image, firstHandler);
            ImageAnimator.Animate(image, handler);
            target.WaitForCount(1);
            return (new WeakReference(image), new WeakReference(target));
        }
        finally
        {
            ImageAnimator.StopAnimate(image, handler);
            ImageAnimator.StopAnimate(image, firstHandler);
        }
    }

    /// <summary>
    ///  Counts callbacks without accessing bitmap state on the animation thread.
    /// </summary>
    private sealed class FrameCounter
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public void OnFrameChanged(object? sender, EventArgs e)
            => Interlocked.Increment(ref _count);

        public void WaitForCount(int count)
            => Assert.True(SpinWait.SpinUntil(() => Count >= count, s_callbackTimeout), "Timed out waiting for frame changes.");
    }
}
