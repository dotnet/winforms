// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests loading images through the PictureBox loader.
/// </summary>
public class PictureBoxLoadingTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    // Scenario: a synchronous load installs the file image and clearing its location removes it.
    [WinFormsFact]
    public void Load_LocalFile_InstallsImageAndClearingLocationRemovesIt()
    {
        using TempFile file = TempFile.Create(CreateImageBytes());
        using PictureBox pictureBox = new() { ImageLocation = file.Path };

        pictureBox.Load();

        using Image loadedImage = Assert.IsAssignableFrom<Image>(pictureBox.Image);
        Assert.Equal(new Size(3, 2), loadedImage.Size);
        Assert.Equal(Color.Red.ToArgb(), ((Bitmap)loadedImage).GetPixel(0, 0).ToArgb());
        Assert.Equal(file.Path, pictureBox.ImageLocation);

        pictureBox.ImageLocation = null;
        Assert.Null(pictureBox.Image);
    }

    // Scenario: a malformed local file raises an error without replacing an explicitly supplied image.
    [WinFormsFact]
    public void Load_MalformedFile_ThrowsAndPreservesImage()
    {
        using TempFile file = TempFile.Create("not an image");
        using Bitmap existingImage = new(1, 1);
        using PictureBox pictureBox = new() { Image = existingImage };

        Assert.Throws<ArgumentException>(() => pictureBox.Load(file.Path));
        Assert.Same(existingImage, pictureBox.Image);
        Assert.Equal(file.Path, pictureBox.ImageLocation);
    }

    // Scenario: an asynchronous file load displays the initial image, reports progress and installs the decoded image.
    [WinFormsFact]
    public async Task LoadAsync_LocalFile_ReportsProgressAndCompletion()
    {
        using TempFile file = TempFile.Create(CreateImageBytes());
        using Bitmap initialImage = new(1, 1);
        using PictureBox pictureBox = new() { InitialImage = initialImage };
        List<int> progress = [];
        TaskCompletionSource<AsyncCompletedEventArgs> completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        pictureBox.LoadProgressChanged += (sender, e) =>
        {
            Assert.Same(pictureBox, sender);
            progress.Add(e.ProgressPercentage);
        };
        pictureBox.LoadCompleted += (sender, e) =>
        {
            Assert.Same(pictureBox, sender);
            completed.TrySetResult(e);
        };

        pictureBox.LoadAsync(file.Path);
        Assert.Same(initialImage, pictureBox.Image);
        AsyncCompletedEventArgs result = await completed.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);

        Assert.Null(result.Error);
        Assert.False(result.Cancelled);
        Assert.Equal(file.Path, pictureBox.ImageLocation);
        Assert.NotEmpty(progress);
        Assert.All(progress, value => Assert.InRange(value, 0, 100));
        Assert.Contains(100, progress);
        using Image loadedImage = Assert.IsAssignableFrom<Image>(pictureBox.Image);
        Assert.NotSame(initialImage, loadedImage);
        Assert.Equal(new Size(3, 2), loadedImage.Size);
        Assert.Equal(Color.Red.ToArgb(), ((Bitmap)loadedImage).GetPixel(0, 0).ToArgb());
    }

    // Scenario: a partial remote response reports intermediate progress before the completed image is available.
    [WinFormsFact]
    public async Task LoadAsync_PartialResponse_ReportsIntermediateProgress()
    {
        using Bitmap sourceImage = new(256, 256);
        using MemoryStream imageStream = new();
        sourceImage.Save(imageStream, ImageFormat.Bmp);
        byte[] imageBytes = imageStream.ToArray();
        using PictureBox pictureBox = new();
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(s_timeout);
        TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        TaskCompletionSource requestReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseRemainder = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<int> intermediateProgress = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<AsyncCompletedEventArgs> completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<int> progress = [];
        pictureBox.LoadProgressChanged += (_, e) =>
        {
            progress.Add(e.ProgressPercentage);
            if (e.ProgressPercentage is > 0 and < 100)
            {
                intermediateProgress.TrySetResult(e.ProgressPercentage);
            }
        };
        pictureBox.LoadCompleted += (_, e) => completed.TrySetResult(e);
        Task server = ServeImageAsync(listener, imageBytes, requestReceived, releaseResponse, timeout.Token, releaseRemainder.Task);
        bool loadStarted = false;

        try
        {
            pictureBox.LoadAsync($"http://127.0.0.1:{port}/image.bmp");
            loadStarted = true;
            await requestReceived.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            releaseResponse.TrySetResult();
            int partial = await intermediateProgress.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            Assert.InRange(partial, 1, 99);
            Assert.False(completed.Task.IsCompleted);

            releaseRemainder.TrySetResult();
            await server.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            AsyncCompletedEventArgs result = await completed.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            Assert.Null(result.Error);
            Assert.False(result.Cancelled);
            Assert.Contains(100, progress);
            using Image loadedImage = Assert.IsAssignableFrom<Image>(pictureBox.Image);
            Assert.Equal(sourceImage.Size, loadedImage.Size);
        }
        finally
        {
            if (loadStarted && !completed.Task.IsCompleted)
            {
                pictureBox.CancelAsync();
            }

            releaseResponse.TrySetResult();
            releaseRemainder.TrySetResult();
            if (!requestReceived.Task.IsCompleted)
            {
                timeout.Cancel();
            }

            try
            {
                await server.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                // A failed assertion may leave the test server waiting for a request.
            }
            finally
            {
                listener.Stop();
            }
        }
    }

    // Scenario: missing or malformed files report an error and show the error image, then a later load can succeed.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoadAsync_FailedFile_ReportsErrorAndCanLoadAgain(bool malformed)
    {
        using TempFile file = malformed ? TempFile.Create("not an image") : TempFile.Create();
        using TempFile validFile = TempFile.Create(CreateImageBytes());
        using Bitmap initialImage = new(1, 1);
        using Bitmap errorImage = new(2, 2);
        using PictureBox pictureBox = new() { InitialImage = initialImage, ErrorImage = errorImage };
        TaskCompletionSource<AsyncCompletedEventArgs> completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int completionCount = 0;
        pictureBox.LoadCompleted += (_, e) =>
        {
            completionCount++;
            completed.TrySetResult(e);
        };

        pictureBox.ImageLocation = file.Path;
        pictureBox.LoadAsync();
        Assert.Same(initialImage, pictureBox.Image);
        AsyncCompletedEventArgs failure = await completed.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
        Assert.NotNull(failure.Error);
        Assert.False(failure.Cancelled);
        Assert.Same(errorImage, pictureBox.Image);
        Assert.Equal(1, completionCount);

        completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        pictureBox.LoadAsync(validFile.Path);
        Assert.Same(initialImage, pictureBox.Image);
        AsyncCompletedEventArgs success = await completed.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
        Assert.Null(success.Error);
        Assert.False(success.Cancelled);
        Assert.Equal(2, completionCount);
        using Image loadedImage = Assert.IsAssignableFrom<Image>(pictureBox.Image);
        Assert.Equal(new Size(3, 2), loadedImage.Size);
    }

    // Scenario: cancelling a pending load preserves its initial image and permits another load after completion.
    [WinFormsFact]
    public async Task CancelAsync_PendingLoad_ReportsCancellationAndCanLoadAgain()
    {
        await ExercisePendingLoadAsync(cancel: true);
    }

    // Scenario: removing handlers and disposing during a pending load prevents delivery to the removed handlers.
    [WinFormsFact]
    public async Task DisposeAndUnsubscribe_PendingLoad_RemovedHandlersAreNotCalled()
    {
        await ExercisePendingLoadAsync(cancel: false);
    }

    private static byte[] CreateImageBytes()
    {
        using Bitmap image = new(3, 2);
        image.SetPixel(0, 0, Color.Red);
        using MemoryStream stream = new();
        image.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static async Task ExercisePendingLoadAsync(bool cancel)
    {
        byte[] imageBytes = CreateImageBytes();
        using TempFile file = TempFile.Create(imageBytes);
        using Bitmap initialImage = new(1, 1);
        using PictureBox pictureBox = new() { InitialImage = initialImage };
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(s_timeout);
        TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        TaskCompletionSource requestReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task server = ServeImageAsync(listener, imageBytes, requestReceived, releaseResponse, timeout.Token);
        TaskCompletionSource<AsyncCompletedEventArgs> completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int removedCompletionCount = 0;
        int removedProgressCount = 0;
        int completionCount = 0;
        int progressCount = 0;
        bool loadStarted = false;
        AsyncCompletedEventHandler removedCompletion = (_, _) => removedCompletionCount++;
        ProgressChangedEventHandler removedProgress = (_, _) => removedProgressCount++;
        pictureBox.LoadCompleted += removedCompletion;
        pictureBox.LoadProgressChanged += removedProgress;
        pictureBox.LoadProgressChanged += (_, _) => progressCount++;
        pictureBox.LoadCompleted += (_, e) =>
        {
            completionCount++;
            completed.TrySetResult(e);
        };

        try
        {
            pictureBox.LoadAsync($"http://127.0.0.1:{port}/image.png");
            loadStarted = true;
            Assert.Same(initialImage, pictureBox.Image);
            await requestReceived.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);

            if (cancel)
            {
                pictureBox.CancelAsync();
            }
            else
            {
                pictureBox.LoadCompleted -= removedCompletion;
                pictureBox.LoadProgressChanged -= removedProgress;
                pictureBox.Dispose();
            }

            releaseResponse.TrySetResult();
            await server.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            AsyncCompletedEventArgs result = await completed.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            Assert.Null(result.Error);
            Assert.Equal(cancel, result.Cancelled);
            Assert.Equal(1, completionCount);

            if (cancel)
            {
                Assert.Same(initialImage, pictureBox.Image);
                Assert.Equal(1, removedCompletionCount);
                completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
                pictureBox.LoadAsync(file.Path);
                AsyncCompletedEventArgs success = await completed.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
                Assert.Null(success.Error);
                Assert.False(success.Cancelled);
                Assert.Equal(2, completionCount);
                using Image loadedImage = Assert.IsAssignableFrom<Image>(pictureBox.Image);
                Assert.Equal(new Size(3, 2), loadedImage.Size);
            }
            else
            {
                Assert.True(pictureBox.IsDisposed);
                Assert.False(pictureBox.IsHandleCreated);
                Assert.Equal(0, removedCompletionCount);
                Assert.Equal(0, removedProgressCount);
                Assert.True(progressCount > 0);
                using Image loadedImage = Assert.IsAssignableFrom<Image>(pictureBox.Image);
                Assert.Equal(new Size(3, 2), loadedImage.Size);
            }
        }
        finally
        {
            if (loadStarted && !completed.Task.IsCompleted)
            {
                pictureBox.CancelAsync();
            }

            releaseResponse.TrySetResult();
            if (!requestReceived.Task.IsCompleted)
            {
                timeout.Cancel();
            }

            try
            {
                await server.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                // A failed assertion may leave the test server waiting for a request.
            }
            finally
            {
                listener.Stop();
            }
        }
    }

    private static async Task ServeImageAsync(
        TcpListener listener,
        byte[] imageBytes,
        TaskCompletionSource requestReceived,
        TaskCompletionSource releaseResponse,
        CancellationToken cancellationToken,
        Task? releaseRemainder = null)
    {
        using TcpClient client = await listener.AcceptTcpClientAsync(cancellationToken);
        using NetworkStream stream = client.GetStream();
        byte[] request = new byte[4096];
        int read = await stream.ReadAsync(request, cancellationToken);
        if (read == 0)
        {
            throw new IOException("The client closed before sending its request.");
        }

        requestReceived.TrySetResult();
        await releaseResponse.Task.WaitAsync(cancellationToken);
        byte[] headers = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 200 OK\r\nContent-Length: {imageBytes.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(headers, cancellationToken);
        if (releaseRemainder is null)
        {
            await stream.WriteAsync(imageBytes, cancellationToken);
        }
        else
        {
            const int FirstChunkSize = 4096;
            await stream.WriteAsync(imageBytes.AsMemory(0, FirstChunkSize), cancellationToken);
            await releaseRemainder.WaitAsync(cancellationToken);
            await stream.WriteAsync(imageBytes.AsMemory(FirstChunkSize), cancellationToken);
        }
    }
}
