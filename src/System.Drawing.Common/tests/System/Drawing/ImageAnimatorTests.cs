// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Reflection;

namespace System.Drawing.Tests;

public class ImageAnimatorTests
{
    [Fact]
    public void UpdateFrames_Succeeds_WithNothingAnimating()
    {
        ImageAnimator.UpdateFrames();
    }

    [Theory]
    [InlineData("1bit.png")]
    [InlineData("48x48_one_entry_1bit.ico")]
    [InlineData("81773-interlaced.gif")]
    public void CanAnimate_ReturnsFalse_ForNonAnimatedImages(string imageName)
    {
        using Bitmap image = new(Helpers.GetTestBitmapPath(imageName));
        Assert.False(ImageAnimator.CanAnimate(image));
    }

    [Fact]
    public void Animate_Succeeds_ForNonAnimatedImages_WithNothingAnimating()
    {
        Bitmap image = new(Helpers.GetTestBitmapPath("1bit.png"));
        ImageAnimator.Animate(image, (object o, EventArgs e) => { });
    }

    [Fact]
    public void Animate_Succeeds_ForNonAnimatedImages_WithCurrentAnimations()
    {
        Bitmap animatedImage = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-2.gif"));
        ImageAnimator.Animate(animatedImage, (object o, EventArgs e) => { });

        Bitmap image = new(Helpers.GetTestBitmapPath("1bit.png"));
        ImageAnimator.Animate(image, (object o, EventArgs e) => { });
    }

    [Fact]
    public void UpdateFrames_Succeeds_ForNonAnimatedImages_WithNothingAnimating()
    {
        Bitmap image = new(Helpers.GetTestBitmapPath("1bit.png"));
        ImageAnimator.UpdateFrames(image);
    }

    [Fact]
    public void UpdateFrames_Succeeds_ForNonAnimatedImages_WithCurrentAnimations()
    {
        Bitmap animatedImage = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-2.gif"));
        ImageAnimator.Animate(animatedImage, (object o, EventArgs e) => { });

        Bitmap image = new(Helpers.GetTestBitmapPath("1bit.png"));
        ImageAnimator.UpdateFrames(image);
    }

    [Fact]
    public void StopAnimate_Succeeds_ForNonAnimatedImages_WithNothingAnimating()
    {
        Bitmap image = new(Helpers.GetTestBitmapPath("1bit.png"));
        ImageAnimator.StopAnimate(image, (object o, EventArgs e) => { });
    }

    [Fact]
    public void StopAnimate_Succeeds_ForNonAnimatedImages_WithCurrentAnimations()
    {
        Bitmap animatedImage = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-2.gif"));
        ImageAnimator.Animate(animatedImage, (object o, EventArgs e) => { });

        Bitmap image = new(Helpers.GetTestBitmapPath("1bit.png"));
        ImageAnimator.StopAnimate(image, (object o, EventArgs e) => { });
    }

    [Theory]
    [InlineData("animated-timer-1fps-repeat-2.gif")]
    [InlineData("animated-timer-1fps-repeat-infinite.gif")]
    [InlineData("animated-timer-10fps-repeat-2.gif")]
    [InlineData("animated-timer-10fps-repeat-infinite.gif")]
    [InlineData("animated-timer-100fps-repeat-2.gif")]
    [InlineData("animated-timer-100fps-repeat-infinite.gif")]
    public void CanAnimate_ReturnsTrue_ForAnimatedImages(string imageName)
    {
        using Bitmap image = new(Helpers.GetTestBitmapPath(imageName));
        Assert.True(ImageAnimator.CanAnimate(image));
    }

    [Fact]
    public void Animate_Succeeds_ForAnimatedImages_WithNothingAnimating()
    {
        Bitmap image = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-2.gif"));
        ImageAnimator.Animate(image, (object o, EventArgs e) => { });
    }

    [Fact]
    public void Animate_Succeeds_ForAnimatedImages_WithCurrentAnimations()
    {
        Bitmap animatedImage = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-2.gif"));
        ImageAnimator.Animate(animatedImage, (object o, EventArgs e) => { });

        Bitmap image = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-infinite.gif"));
        ImageAnimator.Animate(image, (object o, EventArgs e) => { });
    }

    [Fact]
    public void UpdateFrames_Succeeds_ForAnimatedImages_WithNothingAnimating()
    {
        Bitmap animatedImage = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-2.gif"));
        ImageAnimator.UpdateFrames(animatedImage);
    }

    [Fact]
    public void UpdateFrames_Succeeds_WithCurrentAnimations()
    {
        Bitmap animatedImage = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-2.gif"));
        ImageAnimator.Animate(animatedImage, (object o, EventArgs e) => { });
        ImageAnimator.UpdateFrames();
    }

    [Fact]
    public void UpdateFrames_Succeeds_ForAnimatedImages_WithCurrentAnimations()
    {
        Bitmap animatedImage = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-2.gif"));
        ImageAnimator.Animate(animatedImage, (object o, EventArgs e) => { });
        ImageAnimator.UpdateFrames(animatedImage);
    }

    [Fact]
    public void StopAnimate_Succeeds_ForAnimatedImages_WithNothingAnimating()
    {
        Bitmap image = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-2.gif"));
        ImageAnimator.StopAnimate(image, (object o, EventArgs e) => { });
    }

    [Fact]
    public void StopAnimate_Succeeds_ForAnimatedImages_WithCurrentAnimations()
    {
        Bitmap animatedImage = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-2.gif"));
        ImageAnimator.Animate(animatedImage, (object o, EventArgs e) => { });

        Bitmap image = new(Helpers.GetTestBitmapPath("animated-timer-100fps-repeat-infinite.gif"));
        ImageAnimator.StopAnimate(animatedImage, (object o, EventArgs e) => { });
        ImageAnimator.StopAnimate(image, (object o, EventArgs e) => { });
    }

    // Generous upper bound for waiting on the shared animation thread; tests never rely on it being tight.
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    // GIF frame delays are in hundredths of a second. This keeps a frame on screen for the whole test.
    private const ushort HoldFrameDelay = 60_000;

    private static readonly Color[] s_palette = [Color.Black, Color.Red, Color.Lime, Color.Blue];

    [Fact]
    public void CanAnimate_NullImage_ReturnsFalse()
    {
        // A null image is reported as not animatable instead of throwing.
        ImageAnimator.CanAnimate(null).Should().BeFalse();
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void CanAnimate_TimeFrameCount_ReturnsTrueOnlyForMultipleFrames(int frameCount, bool expected)
    {
        // Only images with more than one time-based frame can be animated; a single-frame GIF cannot.
        (byte, ushort)[] frames = new (byte, ushort)[frameCount];
        for (int i = 0; i < frameCount; i++)
        {
            frames[i] = ((byte)(i % s_palette.Length), 5);
        }

        using AnimatedGif gif = new(loopCount: 0, frames);
        ImageAnimator.CanAnimate(gif.Bitmap).Should().Be(expected);
    }

    [Fact]
    public void CanAnimate_MultiPageImageWithoutTimeDimension_ReturnsFalse()
    {
        // A two page TIFF has multiple frames, but they are pages rather than time-based frames.
        using MemoryStream stream = new();
        using (Bitmap firstPage = new(1, 1))
        using (Bitmap secondPage = new(1, 1))
        {
            ImageCodecInfo tiffEncoder = ImageCodecInfo.GetImageEncoders().Single(e => e.FormatID == ImageFormat.Tiff.Guid);
            using (EncoderParameters parameters = CreateSaveFlag(EncoderValue.MultiFrame))
            {
                firstPage.Save(stream, tiffEncoder, parameters);
            }

            using (EncoderParameters parameters = CreateSaveFlag(EncoderValue.FrameDimensionPage))
            {
                firstPage.SaveAdd(secondPage, parameters);
            }

            using (EncoderParameters parameters = CreateSaveFlag(EncoderValue.Flush))
            {
                firstPage.SaveAdd(parameters);
            }
        }

        stream.Position = 0;
        using Bitmap image = new(stream);
        image.GetFrameCount(FrameDimension.Page).Should().Be(2);
        image.FrameDimensionsList.Should().NotContain(FrameDimension.Time.Guid);

        ImageAnimator.CanAnimate(image).Should().BeFalse();

        static EncoderParameters CreateSaveFlag(EncoderValue value)
        {
            EncoderParameters parameters = new(1);
            parameters.Param[0] = new EncoderParameter(Imaging.Encoder.SaveFlag, (long)value);
            return parameters;
        }
    }

    [Fact]
    public void CanAnimateAndAnimate_DisposedImage_ThrowArgumentException()
    {
        // Querying the frames of a disposed image fails in GDI+, so CanAnimate and Animate surface the error.
        using AnimatedGif gif = new(loopCount: 0, (1, 5), (2, 5));
        gif.Bitmap.Dispose();

        Action canAnimate = () => ImageAnimator.CanAnimate(gif.Bitmap);
        Action animate = () => ImageAnimator.Animate(gif.Bitmap, (sender, e) => { });

        canAnimate.Should().Throw<ArgumentException>();
        animate.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ImageAnimator_NullOrDisposedUnregisteredImage_IsIgnored()
    {
        // Null images, and disposed images that were never registered, are ignored by the update and stop methods.
        EventHandler handler = (sender, e) => { };
        using AnimatedGif gif = new(loopCount: 0, (1, 5), (2, 5));
        gif.Bitmap.Dispose();

        Action act = () =>
        {
            ImageAnimator.Animate(null!, handler);
            ImageAnimator.UpdateFrames(null);
            ImageAnimator.StopAnimate(null!, handler);
            ImageAnimator.UpdateFrames(gif.Bitmap);
            ImageAnimator.StopAnimate(gif.Bitmap, handler);
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void Animate_AnimatedImage_RaisesFrameChangedOnBackgroundThread()
    {
        // Frame changes are reported with the animated image as the sender, from the background animation thread.
        using AnimatedGif gif = new(loopCount: 0, (1, 5), (2, HoldFrameDelay));
        FrameChangedRecorder recorder = new();

        ImageAnimator.Animate(gif.Bitmap, recorder.Handler);
        try
        {
            recorder.WaitForCount(1).Should().BeTrue();
        }
        finally
        {
            ImageAnimator.StopAnimate(gif.Bitmap, recorder.Handler);
        }

        recorder.LastSender.Should().BeSameAs(gif.Bitmap);
        recorder.LastEventArgs.Should().BeSameAs(EventArgs.Empty);
        recorder.RaisedOnBackgroundThread.Should().BeTrue();
        recorder.RaisingThreadId.Should().NotBe(Environment.CurrentManagedThreadId);
    }

    [Fact]
    public void UpdateFrames_Image_SelectsCurrentFrameOfThatImageOnly()
    {
        // The animator only tracks the current frame; UpdateFrames(image) applies it to the given image and no other.
        using AnimatedGif first = new(loopCount: 0, (1, 5), (2, HoldFrameDelay));
        using AnimatedGif second = new(loopCount: 0, (3, 5), (1, HoldFrameDelay));
        FrameChangedRecorder firstRecorder = new();
        FrameChangedRecorder secondRecorder = new();

        try
        {
            ImageAnimator.Animate(first.Bitmap, firstRecorder.Handler);
            ImageAnimator.Animate(second.Bitmap, secondRecorder.Handler);
            firstRecorder.WaitForCount(1).Should().BeTrue();
            secondRecorder.WaitForCount(1).Should().BeTrue();

            first.CurrentArgb.Should().Be(s_palette[1].ToArgb());
            second.CurrentArgb.Should().Be(s_palette[3].ToArgb());

            ImageAnimator.UpdateFrames(first.Bitmap);

            first.CurrentArgb.Should().Be(s_palette[2].ToArgb());
            second.CurrentArgb.Should().Be(s_palette[3].ToArgb());

            ImageAnimator.UpdateFrames(second.Bitmap);

            second.CurrentArgb.Should().Be(s_palette[1].ToArgb());
        }
        finally
        {
            ImageAnimator.StopAnimate(first.Bitmap, firstRecorder.Handler);
            ImageAnimator.StopAnimate(second.Bitmap, secondRecorder.Handler);
        }
    }

    [Fact]
    public void UpdateFrames_SelectsCurrentFrameOfAllAnimatedImages()
    {
        // UpdateFrames() applies the pending frame to every animated image once the animation thread has advanced them.
        using AnimatedGif first = new(loopCount: 0, (1, 5), (2, HoldFrameDelay));
        using AnimatedGif second = new(loopCount: 0, (3, 5), (1, HoldFrameDelay));
        FrameChangedRecorder firstRecorder = new();
        FrameChangedRecorder secondRecorder = new();

        try
        {
            ImageAnimator.Animate(first.Bitmap, firstRecorder.Handler);
            ImageAnimator.Animate(second.Bitmap, secondRecorder.Handler);
            firstRecorder.WaitForCount(1).Should().BeTrue();
            secondRecorder.WaitForCount(1).Should().BeTrue();

            first.CurrentArgb.Should().Be(s_palette[1].ToArgb());
            second.CurrentArgb.Should().Be(s_palette[3].ToArgb());

            // The animation thread records that a frame is pending after raising the event; let that pass finish
            // so a single UpdateFrames() call must select the pending frame of both images.
            WaitForAnimationPass();
            ImageAnimator.UpdateFrames();

            first.CurrentArgb.Should().Be(s_palette[2].ToArgb());
            second.CurrentArgb.Should().Be(s_palette[1].ToArgb());
        }
        finally
        {
            ImageAnimator.StopAnimate(first.Bitmap, firstRecorder.Handler);
            ImageAnimator.StopAnimate(second.Bitmap, secondRecorder.Handler);
        }
    }

    [Theory]
    [InlineData(10, 100)]
    [InlineData(0, ImageAnimator.AnimationDelayMS)]
    public void ImageInfo_AdvanceAnimationBy_ChangesFrameOnlyAfterFrameDelay(ushort delay, int expectedFrameMilliseconds)
    {
        // The first frame stays current for its delay (a zero delay lasts one animation tick); only time past
        // that boundary reports a frame change, and UpdateFrame then selects the new frame in the image.
        using AnimatedGif gif = new(loopCount: 0, (1, delay), (2, HoldFrameDelay));
        int frameChangedCount = 0;
        ImageInfoAccessor imageInfo = new(gif.Bitmap)
        {
            FrameChangedHandler = (sender, e) => frameChangedCount++
        };

        imageInfo.AdvanceAnimationBy(expectedFrameMilliseconds);

        imageInfo.Frame.Should().Be(0);
        imageInfo.FrameDirty.Should().BeFalse();
        frameChangedCount.Should().Be(0);

        imageInfo.AdvanceAnimationBy(1);

        imageInfo.Frame.Should().Be(1);
        imageInfo.FrameDirty.Should().BeTrue();
        frameChangedCount.Should().Be(1);
        gif.CurrentArgb.Should().Be(s_palette[1].ToArgb());

        imageInfo.UpdateFrame();

        imageInfo.FrameDirty.Should().BeFalse();
        gif.CurrentArgb.Should().Be(s_palette[2].ToArgb());
    }

    [Theory]
    [InlineData(0, new int[] { 0, 0, 1, 1, 2, 2, 0, 0, 1, 1, 2, 2, 0, 0, 1, 1, 2, 2, 0, 0 })]
    [InlineData(1, new int[] { 0, 0, 1, 1, 2, 2, 0, 0, 1, 1, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2 })]
    [InlineData(2, new int[] { 0, 0, 1, 1, 2, 2, 0, 0, 1, 1, 2, 2, 0, 0, 1, 1, 2, 2, 2, 2 })]
    public void ImageInfo_AdvanceAnimationBy_HonorsLoopCount(short loopCount, int[] expectedFrames)
    {
        // Three 100 ms frames advanced in 50 ms steps for one second: 0 loops forever, while 1 and 2 play
        // two and three times respectively and then stay on the last frame.
        using AnimatedGif gif = new(loopCount, (1, 10), (2, 10), (3, 10));
        ImageInfoAccessor imageInfo = new(gif.Bitmap);

        int[] frames = new int[expectedFrames.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            imageInfo.AdvanceAnimationBy(50);
            frames[i] = imageInfo.Frame;
        }

        frames.Should().Equal(expectedFrames);
    }

    [Fact]
    public void Animate_ZeroFrameDelays_StillAnimates()
    {
        // Frames with a zero delay are given a minimal display time instead of making the image a still image.
        using AnimatedGif gif = new(loopCount: 0, (1, 0), (2, 0));
        FrameChangedRecorder recorder = new();

        ImageAnimator.Animate(gif.Bitmap, recorder.Handler);
        try
        {
            recorder.WaitForCount(3).Should().BeTrue();
        }
        finally
        {
            ImageAnimator.StopAnimate(gif.Bitmap, recorder.Handler);
        }
    }

    [Fact]
    public void Animate_FiniteLoopCount_StopsOnLastFrame()
    {
        // On the real animation thread, a GIF that repeats once stops on its last frame and reports no further
        // changes, while an endlessly looping copy keeps going.
        (byte, ushort)[] frames = [(1, 30), (2, 30), (3, 30)];
        using AnimatedGif finite = new(loopCount: 1, frames);
        using AnimatedGif infinite = new(loopCount: 0, frames);
        FrameChangedRecorder finiteRecorder = new();
        FrameChangedRecorder infiniteRecorder = new();

        try
        {
            ImageAnimator.Animate(finite.Bitmap, finiteRecorder.Handler);
            ImageAnimator.Animate(infinite.Bitmap, infiniteRecorder.Handler);
            // Both images advance by the same elapsed time on the shared thread. Each frame change of the endless copy
            // crosses another 300 ms frame boundary, so twelve changes take longer than the two plays of the finite one.
            infiniteRecorder.WaitForCount(12).Should().BeTrue();

            // Two plays of three frames report at most five changes; a delayed tick can skip some of them.
            int finiteCount = finiteRecorder.Count;
            finiteCount.Should().BeInRange(1, 5);

            ImageAnimator.UpdateFrames(finite.Bitmap);
            finite.CurrentArgb.Should().Be(s_palette[3].ToArgb());

            infiniteRecorder.WaitForCount(infiniteRecorder.Count + 4).Should().BeTrue();
            finiteRecorder.Count.Should().Be(finiteCount);
        }
        finally
        {
            ImageAnimator.StopAnimate(finite.Bitmap, finiteRecorder.Handler);
            ImageAnimator.StopAnimate(infinite.Bitmap, infiniteRecorder.Handler);
        }
    }

    [Fact]
    public void Animate_SameImageAndHandlerTwice_RegistersOnce()
    {
        // Animating an image again with the same handler replaces the previous registration, so one stop silences it.
        using AnimatedGif sentinel = new(loopCount: 0, (1, 5), (2, 5));
        using AnimatedGif gif = new(loopCount: 0, (1, 5), (2, 5));
        FrameChangedRecorder sentinelRecorder = new();
        FrameChangedRecorder recorder = new();

        try
        {
            ImageAnimator.Animate(sentinel.Bitmap, sentinelRecorder.Handler);
            ImageAnimator.Animate(gif.Bitmap, recorder.Handler);
            ImageAnimator.Animate(gif.Bitmap, recorder.Handler);
            recorder.WaitForCount(1).Should().BeTrue();

            ImageAnimator.StopAnimate(gif.Bitmap, recorder.Handler);
            int countAfterStop = recorder.Count;

            // The sentinel shares the animation thread; its frame changes prove that time passed while stopped.
            sentinelRecorder.WaitForCount(sentinelRecorder.Count + 10).Should().BeTrue();
            recorder.Count.Should().Be(countAfterStop);
        }
        finally
        {
            ImageAnimator.StopAnimate(gif.Bitmap, recorder.Handler);
            ImageAnimator.StopAnimate(gif.Bitmap, recorder.Handler);
            ImageAnimator.StopAnimate(sentinel.Bitmap, sentinelRecorder.Handler);
        }
    }

    [Fact]
    public void Animate_SameImageWithDifferentHandlers_RaisesBothHandlers()
    {
        // Each distinct handler registered for the same image receives frame change notifications.
        using AnimatedGif gif = new(loopCount: 0, (1, 5), (2, 5));
        FrameChangedRecorder firstRecorder = new();
        FrameChangedRecorder secondRecorder = new();

        try
        {
            ImageAnimator.Animate(gif.Bitmap, firstRecorder.Handler);
            ImageAnimator.Animate(gif.Bitmap, secondRecorder.Handler);
            firstRecorder.WaitForCount(1).Should().BeTrue();
            secondRecorder.WaitForCount(1).Should().BeTrue();

            firstRecorder.LastSender.Should().BeSameAs(gif.Bitmap);
            secondRecorder.LastSender.Should().BeSameAs(gif.Bitmap);
        }
        finally
        {
            // StopAnimate only inspects the first registration for an image, so stop in registration order.
            ImageAnimator.StopAnimate(gif.Bitmap, firstRecorder.Handler);
            ImageAnimator.StopAnimate(gif.Bitmap, secondRecorder.Handler);
        }
    }

    [Fact]
    public void Animate_StaticImage_DoesNotRaiseFrameChangedOrChangeFrame()
    {
        // A still image is not registered for animation: no frame change is reported and its pixels never change.
        using AnimatedGif sentinel = new(loopCount: 0, (1, 5), (2, 5));
        using AnimatedGif still = new(loopCount: 0, (3, 5));
        FrameChangedRecorder sentinelRecorder = new();
        FrameChangedRecorder recorder = new();

        try
        {
            ImageAnimator.Animate(sentinel.Bitmap, sentinelRecorder.Handler);
            ImageAnimator.Animate(still.Bitmap, recorder.Handler);

            // The sentinel shares the animation thread; its frame changes prove that animation ticks occurred.
            sentinelRecorder.WaitForCount(sentinelRecorder.Count + 10).Should().BeTrue();
            ImageAnimator.UpdateFrames(still.Bitmap);
            ImageAnimator.UpdateFrames();

            recorder.Count.Should().Be(0);
            still.CurrentArgb.Should().Be(s_palette[3].ToArgb());
        }
        finally
        {
            ImageAnimator.StopAnimate(still.Bitmap, recorder.Handler);
            ImageAnimator.StopAnimate(sentinel.Bitmap, sentinelRecorder.Handler);
        }
    }

    /// <summary>
    ///  Wraps the animator's private per-image state so tests can advance it by exact amounts of time.
    /// </summary>
    private sealed class ImageInfoAccessor
    {
        private const BindingFlags InstanceMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly Type s_type = typeof(ImageAnimator).GetNestedType("ImageInfo", BindingFlags.NonPublic)!;
        private readonly object _imageInfo;

        public ImageInfoAccessor(Image image) => _imageInfo = Activator.CreateInstance(s_type, image)!;

        public int Frame => (int)s_type.GetField("_frame", InstanceMembers)!.GetValue(_imageInfo)!;

        public bool FrameDirty => (bool)s_type.GetProperty("FrameDirty", InstanceMembers)!.GetValue(_imageInfo)!;

        public EventHandler? FrameChangedHandler
        {
            get => (EventHandler?)s_type.GetProperty("FrameChangedHandler", InstanceMembers)!.GetValue(_imageInfo);
            init => s_type.GetProperty("FrameChangedHandler", InstanceMembers)!.SetValue(_imageInfo, value);
        }

        public void AdvanceAnimationBy(long milliseconds) =>
            s_type.GetMethod("AdvanceAnimationBy", InstanceMembers)!.Invoke(_imageInfo, [milliseconds]);

        public void UpdateFrame() => s_type.GetMethod("UpdateFrame", InstanceMembers)!.Invoke(_imageInfo, null);
    }

    // StopAnimate takes the animator's write lock, so it returns only after the animation thread finishes its current pass.
    private static void WaitForAnimationPass()
    {
        using Bitmap unregistered = new(1, 1);
        ImageAnimator.StopAnimate(unregistered, (sender, e) => { });
    }

    private sealed class FrameChangedRecorder
    {
        private int _count;

        public FrameChangedRecorder() => Handler = OnFrameChanged;

        public EventHandler Handler { get; }

        public int Count => Volatile.Read(ref _count);

        public object? LastSender { get; private set; }

        public EventArgs? LastEventArgs { get; private set; }

        public bool RaisedOnBackgroundThread { get; private set; }

        public int RaisingThreadId { get; private set; }

        public bool WaitForCount(int count) => SpinWait.SpinUntil(() => Count >= count, s_timeout);

        private void OnFrameChanged(object? sender, EventArgs e)
        {
            LastSender = sender;
            LastEventArgs = e;
            RaisedOnBackgroundThread = Thread.CurrentThread.IsBackground;
            RaisingThreadId = Environment.CurrentManagedThreadId;
            Interlocked.Increment(ref _count);
        }
    }

    /// <summary>
    ///  A 1x1 animated GIF where each frame is a solid palette color with its own delay.
    /// </summary>
    private sealed class AnimatedGif : IDisposable
    {
        private readonly MemoryStream _stream;

        public AnimatedGif(short loopCount, params (byte ColorIndex, ushort Delay)[] frames)
        {
            _stream = new MemoryStream(CreateGif(loopCount, frames));
            Bitmap = new Bitmap(_stream);
        }

        public Bitmap Bitmap { get; }

        public int CurrentArgb
        {
            get
            {
                lock (Bitmap)
                {
                    return Bitmap.GetPixel(0, 0).ToArgb();
                }
            }
        }

        public void Dispose()
        {
            Bitmap.Dispose();
            _stream.Dispose();
        }

        private static byte[] CreateGif(short loopCount, (byte ColorIndex, ushort Delay)[] frames)
        {
            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);

            writer.Write("GIF89a"u8);

            // Logical screen: 1x1 with a four entry global color table.
            writer.Write((ushort)1);
            writer.Write((ushort)1);
            writer.Write((byte)0x81);
            writer.Write((byte)0);
            writer.Write((byte)0);

            foreach (Color color in s_palette)
            {
                writer.Write(color.R);
                writer.Write(color.G);
                writer.Write(color.B);
            }

            // Application extension holding the loop count; 0 loops forever.
            writer.Write((byte[])[0x21, 0xFF, 0x0B]);
            writer.Write("NETSCAPE2.0"u8);
            writer.Write((byte[])[0x03, 0x01]);
            writer.Write(loopCount);
            writer.Write((byte)0);

            foreach ((byte colorIndex, ushort delay) in frames)
            {
                // Graphic control extension with the frame delay in hundredths of a second.
                writer.Write((byte[])[0x21, 0xF9, 0x04, 0x04]);
                writer.Write(delay);
                writer.Write((byte[])[0x00, 0x00]);

                // Image descriptor covering the whole 1x1 screen.
                writer.Write((byte)0x2C);
                writer.Write((ushort)0);
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)1);
                writer.Write((byte)0);

                // LZW data (minimum code size 2): clear code, the color index, end of information.
                writer.Write((byte[])[0x02, 0x02, (byte)(0x44 | (colorIndex << 3)), 0x01, 0x00]);
            }

            writer.Write((byte)0x3B);
            writer.Flush();

            return stream.ToArray();
        }
    }
}
