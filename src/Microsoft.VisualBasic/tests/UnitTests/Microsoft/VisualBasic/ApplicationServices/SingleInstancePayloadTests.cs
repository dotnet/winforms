// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Runtime.Serialization;
using System.Text;

namespace Microsoft.VisualBasic.ApplicationServices.Tests;

// Covers the payload and listener-lifetime edges of the pipe that a second
// application instance uses to forward its command line to the first one.
// Every test uses its own pipe name so tests never contend for a shared pipe.
public class SingleInstancePayloadTests
{
    private const int ConnectTimeout = 10000;
    private static readonly TimeSpan s_completionTimeout = TimeSpan.FromSeconds(30);

    private readonly dynamic _testAccessor = typeof(WindowsFormsApplicationBase).Assembly
        .GetType("Microsoft.VisualBasic.ApplicationServices.SingleInstanceHelpers")
        .TestAccessor.Dynamic;

    private bool TryCreatePipeServer(string pipeName, out NamedPipeServerStream pipeServer) =>
        _testAccessor.TryCreatePipeServer(pipeName, out pipeServer);

    private Task WaitForClientConnectionsAsync(NamedPipeServerStream pipeServer, Action<string[]> callback, CancellationToken cancellationToken) =>
        _testAccessor.WaitForClientConnectionsAsync(pipeServer, callback, cancellationToken);

    private Task SendSecondInstanceArgsAsync(string pipeName, string[] args, CancellationToken cancellationToken) =>
        _testAccessor.SendSecondInstanceArgsAsync(pipeName, args, cancellationToken);

    private async Task SendArgsAsync(string pipeName, string[] args)
    {
        using CancellationTokenSource tokenSource = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        tokenSource.CancelAfter(ConnectTimeout);
        await SendSecondInstanceArgsAsync(pipeName, args, tokenSource.Token).WaitAsync(s_completionTimeout, TestContext.Current.CancellationToken);
    }

    private static string GetUniqueName() => Guid.NewGuid().ToString();

    public static TheoryData<string[]> UnicodeAndSpecialArgs => new()
    {
        new[] { "日本語", "中文文件.txt", "한국어" },
        new[] { "😀", "👍🏽", "👨‍👩‍👧‍👦", "𝄞" },
        new[] { "שלום", "مرحبا", "Ελληνικά", "Кириллица" },
        new[] { "e\u0301", "\u00e9", "Zo\u00eb" },
        new[] { "<tag attr=\"x\">&amp;</tag>", "'single'", "]]>", "&lt;" },
        new[] { " leading", "trailing ", "line1\r\nline2", "tab\tseparated", "" },
        new[] { @"C:\Users\Zoë\文档\file name with spaces.txt", "/switch:value", "--flag=\"quoted value\"" },
    };

    // Scenario: a later launch is started with non-ASCII, XML-special and
    // whitespace-sensitive command-line arguments. The running instance must
    // receive exactly the same strings, in the same order.
    [Theory]
    [MemberData(nameof(UnicodeAndSpecialArgs))]
    public async Task Forwarding_UnicodeAndSpecialArgs_RoundTripExactly(string[] args)
    {
        string[][] received = await SendAndCollectAsync(args);

        string[] actual = Assert.Single(received);
        Assert.Equal(args, actual);
    }

    // Scenario: a later launch forwards a very large command line made of
    // multi-byte characters. The payload spans many read buffers, so encoded
    // characters are split across buffer boundaries, and must still arrive intact.
    [Fact]
    public async Task Forwarding_ManyMultiByteArgs_SpanningReadBuffers_RoundTripExactly()
    {
        string[] args = Enumerable.Range(0, 500)
            .Select(i => $"{i}-€-日本-😀-{new string('€', i % 7)}{string.Concat(Enumerable.Repeat("👍🏽", i % 5))}")
            .ToArray();
        Assert.True(Encoding.UTF8.GetByteCount(string.Concat(args)) > 16 * 1024);

        string[][] received = await SendAndCollectAsync(args);

        string[] actual = Assert.Single(received);
        Assert.Equal(args, actual);
    }

    // Scenario: a later launch forwards an argument array that contains a null
    // entry. The listener preserves the null at its position rather than
    // dropping or reordering arguments.
    [Fact]
    public async Task Forwarding_NullElement_IsPreservedInPlace()
    {
        string[] args = ["before", null, "after"];

        string[][] received = await SendAndCollectAsync(args);

        string[] actual = Assert.Single(received);
        Assert.Equal(args, actual);
    }

    public static TheoryData<string> MalformedPayloads => new()
    {
        // Valid serialized arguments cut off mid-document.
        "Truncated",
        // XML whose root element doesn't describe a string array.
        "WrongRootElement",
        // A string array in the wrong data contract namespace.
        "WrongNamespace",
        // A document type definition with an internal entity.
        "DocumentTypeDefinition",
        // A well-formed string array whose value contains invalid UTF-8 bytes.
        "InvalidUtf8",
    };

    // Scenario: a misbehaving or crashing client sends malformed data to the
    // running instance. The data must be rejected without invoking the
    // callback, and the listener must keep serving the valid launches that follow.
    [Theory]
    [MemberData(nameof(MalformedPayloads))]
    public async Task MalformedPayload_IsRejected_AndListenerKeepsServing(string payloadKind)
    {
        byte[] payload = CreateMalformedPayload(payloadKind);
        string pipeName = GetUniqueName();
        Assert.True(TryCreatePipeServer(pipeName, out NamedPipeServerStream pipeServer));

        using CancellationTokenSource listenerTokenSource = new();
        ConcurrentQueue<string[]> received = new();
        Task listener;
        using (pipeServer)
        {
            listener = WaitForClientConnectionsAsync(pipeServer, received.Enqueue, listenerTokenSource.Token);

            await SendArgsAsync(pipeName, ["before"]);
            SendRawBytes(pipeName, payload);
            await SendArgsAsync(pipeName, ["after"]);
            FlushLastConnection(pipeName);

            Assert.False(listener.IsCompleted);
            Assert.Equal(new[] { new[] { "before" }, ["after"] }, received.ToArray());

            listenerTokenSource.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => listener.WaitAsync(s_completionTimeout, TestContext.Current.CancellationToken));
        }
    }

    // Scenario: several later launches try to connect while the running
    // instance is still busy with an unfinished launch, some sending valid
    // arguments and some sending malformed data. Every valid launch must be
    // delivered exactly once and no malformed data may reach the callback.
    [Fact]
    public async Task ConcurrentValidAndMalformedClients_DeliverOnlyValidArgsOnce()
    {
        const int ValidClients = 8;
        string pipeName = GetUniqueName();
        Assert.True(TryCreatePipeServer(pipeName, out NamedPipeServerStream pipeServer));

        using CancellationTokenSource listenerTokenSource = new();
        ConcurrentQueue<string[]> received = new();
        using (pipeServer)
        {
            Task listener = WaitForClientConnectionsAsync(pipeServer, received.Enqueue, listenerTokenSource.Token);

            // Occupy the only pipe instance so every client below has to wait
            // for it and the clients contend once it is released.
            NamedPipeClientStream blockingClient = CreateClientConnection(pipeName);
            Task[] clients;
            try
            {
                await WaitUntilAsync(() => pipeServer.IsConnected);

                byte[] truncated = CreateMalformedPayload("Truncated");
                byte[][] payloads = Enumerable.Range(0, ValidClients)
                    .SelectMany(i => new[] { Serialize([$"valid-{i}", "日本語-😀"]), truncated })
                    .ToArray();

                // Each client blocks in a synchronous connect on its own thread,
                // so waiting clients never starve the thread pool the listener needs.
                using CountdownEvent clientsStarted = new(payloads.Length);
                clients = payloads
                    .Select(payload => Task.Factory.StartNew(
                        () =>
                        {
                            clientsStarted.Signal();
                            SendRawBytes(pipeName, payload, (int)s_completionTimeout.TotalMilliseconds);
                        },
                        TestContext.Current.CancellationToken,
                        TaskCreationOptions.LongRunning,
                        TaskScheduler.Default))
                    .ToArray();

                Assert.True(clientsStarted.Wait(s_completionTimeout, TestContext.Current.CancellationToken));
                await Task.Delay(200, TestContext.Current.CancellationToken);
                Assert.DoesNotContain(clients, client => client.IsCompleted);
            }
            finally
            {
                blockingClient.Dispose();
            }

            await Task.WhenAll(clients).WaitAsync(s_completionTimeout, TestContext.Current.CancellationToken);
            FlushLastConnection(pipeName);

            Assert.False(listener.IsCompleted);
            string[][] expected = Enumerable.Range(0, ValidClients).Select(i => new[] { $"valid-{i}", "日本語-😀" }).ToArray();
            Assert.Equal(expected, received.OrderBy(args => int.Parse(args[0]["valid-".Length..])).ToArray());

            listenerTokenSource.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => listener.WaitAsync(s_completionTimeout, TestContext.Current.CancellationToken));
        }
    }

    // Scenario: the running instance shuts down while it is idle, waiting for
    // the next launch. Cancellation must end the listener promptly without
    // invoking the callback, and a later run can listen on the same name.
    [Fact]
    public async Task CancelWhileWaitingForConnection_EndsListener_AndNameIsReusable()
    {
        string pipeName = GetUniqueName();
        Assert.True(TryCreatePipeServer(pipeName, out NamedPipeServerStream pipeServer));

        ConcurrentQueue<string[]> received = new();
        using (pipeServer)
        using (CancellationTokenSource listenerTokenSource = new())
        {
            Task listener = WaitForClientConnectionsAsync(pipeServer, received.Enqueue, listenerTokenSource.Token);
            Assert.False(listener.IsCompleted);

            listenerTokenSource.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => listener.WaitAsync(s_completionTimeout, TestContext.Current.CancellationToken));
            Assert.True(listener.IsCanceled);
        }

        Assert.Empty(received);
        await AssertNameServesNextRunAsync(pipeName);
    }

    // Scenario: the running instance shuts down after a later launch has
    // connected but before it has finished sending its arguments, either
    // before any bytes or partway through. Cancellation must end the pending
    // read promptly, drop any partial data and let a later run listen on the
    // same name. With no bytes sent, the pipe read is the only operation that
    // can observe the cancellation.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelAfterClientConnected_EndsPendingRead_AndNameIsReusable(bool sendPartialPayload)
    {
        string pipeName = GetUniqueName();
        Assert.True(TryCreatePipeServer(pipeName, out NamedPipeServerStream pipeServer));

        ConcurrentQueue<string[]> received = new();
        using (pipeServer)
        using (CancellationTokenSource listenerTokenSource = new())
        {
            Task listener = WaitForClientConnectionsAsync(pipeServer, received.Enqueue, listenerTokenSource.Token);

            using NamedPipeClientStream pipeClient = CreateClientConnection(pipeName);
            if (sendPartialPayload)
            {
                byte[] payload = Serialize(["partial"]);
                pipeClient.Write(payload, 0, payload.Length / 2);
                pipeClient.Flush();
            }

            await WaitForPendingReadAsync(pipeServer);
            Assert.False(listener.IsCompleted);

            listenerTokenSource.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => listener.WaitAsync(s_completionTimeout, TestContext.Current.CancellationToken));
            Assert.True(listener.IsCanceled);
        }

        Assert.Empty(received);
        await AssertNameServesNextRunAsync(pipeName);
    }

    // Scenario: the listener is started after shutdown has already been
    // requested. It must complete as canceled immediately without accepting a
    // connection or invoking the callback.
    [Fact]
    public async Task AlreadyCanceledToken_CompletesListenerAsCanceled()
    {
        string pipeName = GetUniqueName();
        Assert.True(TryCreatePipeServer(pipeName, out NamedPipeServerStream pipeServer));

        ConcurrentQueue<string[]> received = new();
        using (pipeServer)
        {
            Task listener = WaitForClientConnectionsAsync(pipeServer, received.Enqueue, new CancellationToken(canceled: true));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => listener.WaitAsync(s_completionTimeout, TestContext.Current.CancellationToken));
            Assert.True(listener.IsCanceled);
            Assert.False(pipeServer.IsConnected);
        }

        Assert.Empty(received);
    }

    // Scenario: the running instance's pipe is disposed while the listener is
    // idle waiting for the next launch, or while it is reading from a launch
    // that connected but hasn't finished sending. The pending wait must end
    // with an error instead of hanging, no arguments may be delivered, and a
    // later run can listen on the same name.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisposeServerWhileListening_EndsListener_AndNameIsReusable(bool clientConnected)
    {
        string pipeName = GetUniqueName();
        Assert.True(TryCreatePipeServer(pipeName, out NamedPipeServerStream pipeServer));

        ConcurrentQueue<string[]> received = new();
        NamedPipeClientStream pipeClient = null;
        try
        {
            using (pipeServer)
            {
                Task listener = WaitForClientConnectionsAsync(pipeServer, received.Enqueue, CancellationToken.None);
                if (clientConnected)
                {
                    // Keep the client open without sending data, so the listener
                    // is blocked reading from it when the server is disposed.
                    pipeClient = CreateClientConnection(pipeName);
                    await WaitForPendingReadAsync(pipeServer);
                }

                Assert.False(listener.IsCompleted);

                pipeServer.Dispose();

                Exception exception = await Record.ExceptionAsync(() => listener.WaitAsync(s_completionTimeout, TestContext.Current.CancellationToken));
                Assert.NotNull(exception);
                Assert.IsNotType<TimeoutException>(exception);
                Assert.True(listener.IsCompleted);
                Assert.Empty(received);
            }
        }
        finally
        {
            pipeClient?.Dispose();
        }

        await AssertNameServesNextRunAsync(pipeName);
    }

    // Scenario: a later launch is waiting to connect when it gives up because
    // no running instance accepts its connection. The pending send must end
    // as canceled, and a run that starts afterwards with the same name still
    // receives the next launch.
    [Fact]
    public async Task SenderTimeoutWithoutServer_IsCanceled_AndLaterRunIsUnaffected()
    {
        string pipeName = GetUniqueName();
        using (CancellationTokenSource sendTokenSource = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken))
        {
            Task send = SendSecondInstanceArgsAsync(pipeName, ["timed-out"], sendTokenSource.Token);
            await Task.Delay(200, TestContext.Current.CancellationToken);
            Assert.False(send.IsCompleted);

            sendTokenSource.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => send.WaitAsync(s_completionTimeout, TestContext.Current.CancellationToken));
            Assert.True(send.IsCanceled);
        }

        string[][] received = await SendAndCollectAsync(["next"], pipeName);

        Assert.Equal(new[] { new[] { "next" } }, received);
    }

    // Starts a listener on a new pipe, sends the given arguments as a later
    // launch, and returns everything the listener received.
    private async Task<string[][]> SendAndCollectAsync(string[] args, string pipeName = null)
    {
        pipeName ??= GetUniqueName();
        Assert.True(TryCreatePipeServer(pipeName, out NamedPipeServerStream pipeServer));

        using CancellationTokenSource listenerTokenSource = new();
        ConcurrentQueue<string[]> received = new();
        using (pipeServer)
        {
            Task listener = WaitForClientConnectionsAsync(pipeServer, received.Enqueue, listenerTokenSource.Token);
            await SendArgsAsync(pipeName, args);
            FlushLastConnection(pipeName);

            Assert.False(listener.IsCompleted);
            listenerTokenSource.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => listener.WaitAsync(s_completionTimeout, TestContext.Current.CancellationToken));
        }

        return [.. received];
    }

    private async Task AssertNameServesNextRunAsync(string pipeName)
    {
        string[][] received = await SendAndCollectAsync(["next-run"], pipeName);
        Assert.Equal(new[] { new[] { "next-run" } }, received);
    }

    private static byte[] CreateMalformedPayload(string kind)
    {
        const string ArrayNamespace = "http://schemas.microsoft.com/2003/10/Serialization/Arrays";
        return kind switch
        {
            "Truncated" => Serialize(["truncated", "payload"]).AsSpan(0, 40).ToArray(),
            "WrongRootElement" => Encoding.UTF8.GetBytes($"<ArrayOfint xmlns=\"{ArrayNamespace}\"><int>1</int></ArrayOfint>"),
            "WrongNamespace" => Encoding.UTF8.GetBytes("<ArrayOfstring xmlns=\"urn:not-the-contract\"><string>x</string></ArrayOfstring>"),
            "DocumentTypeDefinition" => Encoding.UTF8.GetBytes(
                $"<!DOCTYPE ArrayOfstring [<!ENTITY e \"expanded\">]><ArrayOfstring xmlns=\"{ArrayNamespace}\"><string>&e;</string></ArrayOfstring>"),
            "InvalidUtf8" =>
            [
                .. Encoding.UTF8.GetBytes($"<ArrayOfstring xmlns=\"{ArrayNamespace}\"><string>a"),
                0xC3, 0x28,
                .. Encoding.UTF8.GetBytes("b</string></ArrayOfstring>"),
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    private static byte[] Serialize(string[] args)
    {
        using MemoryStream stream = new();
        new DataContractSerializer(typeof(string[])).WriteObject(stream, args);
        return stream.ToArray();
    }

    private static void SendRawBytes(string pipeName, byte[] payload, int connectTimeout = ConnectTimeout)
    {
        using NamedPipeClientStream pipeClient = CreateClientConnection(pipeName, connectTimeout);
        pipeClient.Write(payload, 0, payload.Length);
    }

    // Ensures the previous client connection has been consumed completely by
    // the listener by connecting once more; the single server instance accepts
    // a new connection only after it has processed and disconnected the previous one.
    private static void FlushLastConnection(string pipeName)
    {
        using NamedPipeClientStream _ = CreateClientConnection(pipeName);
    }

    private static NamedPipeClientStream CreateClientConnection(string pipeName, int connectTimeout = ConnectTimeout)
    {
        NamedPipeClientStream pipeClient = new(".", pipeName, PipeDirection.Out);
        try
        {
            pipeClient.Connect(connectTimeout);
        }
        catch
        {
            pipeClient.Dispose();
            throw;
        }

        return pipeClient;
    }

    // Waits until the listener has accepted the current connection. The helper
    // exposes no signal for the read it issues right after accepting, so a
    // short settle delay lets that read become pending before the caller
    // cancels the listener or disposes the server.
    private static async Task WaitForPendingReadAsync(NamedPipeServerStream pipeServer)
    {
        await WaitUntilAsync(() => pipeServer.IsConnected);
        await Task.Delay(100, TestContext.Current.CancellationToken);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(s_completionTimeout);
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}
