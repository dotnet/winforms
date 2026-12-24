// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Microsoft.VisualBasic.Devices.Tests;

/// <summary>
///  Tests for <see cref="Network.DownloadFile(string, string)"/> and its overloads. Successful downloads are
///  served by an in-process HTTP server bound to the IPv4 loopback address on an ephemeral port, and every
///  destination lives under a test-owned temporary directory. The progress UI is never requested.
/// </summary>
public class NetworkDownloadFileTests : FileCleanupTestBase
{
    // Dummy credentials that are only ever sent to the in-process loopback server.
    private const string TestUserName = "loopback-user";
    private const string TestPassword = "loopback-password";
    private const int TestTimeout = 30_000;

    private static readonly string s_expectedAuthorization =
        $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes($"{TestUserName}:{TestPassword}"))}";

    private readonly Network _network = new();

    // Every byte value plus a recognizable tail, so truncation, encoding or line-ending rewrites are detectable.
    private static byte[] CreatePayload()
    {
        byte[] payload = new byte[512 + 4];
        for (int i = 0; i < 512; i++)
        {
            payload[i] = (byte)i;
        }

        "\r\n\0\n"u8.CopyTo(payload.AsSpan(512));
        return payload;
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            Directory.Delete(TestDirectory, recursive: true);
        }
        catch
        {
        }

        base.Dispose(disposing);
    }

    // The string and Uri two-argument overloads download the exact server bytes to a new owned file
    // without sending any credentials.
    [Theory]
    [BoolData]
    public void DownloadFile_AddressAndFileName_WritesExactBytesWithoutCredentials(bool useUri)
    {
        byte[] payload = CreatePayload();
        using LoopbackFileServer server = new(payload);
        string destination = GetTestFilePath();

        if (useUri)
        {
            _network.DownloadFile(new Uri(server.Address), destination);
        }
        else
        {
            _network.DownloadFile(server.Address, destination);
        }

        File.ReadAllBytes(destination).Should().Equal(payload);
        server.RequestCount.Should().Be(1);
        server.AuthorizationHeaders.Should().ContainSingle().Which.Should().BeNull();
        server.RequestTargets.Should().ContainSingle().Which.Should().Be(LoopbackFileServer.RequestPath);
    }

    // The string and Uri overloads that take a user name and password answer a Basic challenge with
    // exactly those credentials and then save the exact server bytes.
    [Theory]
    [BoolData]
    public void DownloadFile_UserNameAndPassword_SendsCredentialsAndWritesExactBytes(bool useUri)
    {
        byte[] payload = CreatePayload();
        using LoopbackFileServer server = new(payload, s_expectedAuthorization);
        string destination = GetTestFilePath();

        if (useUri)
        {
            _network.DownloadFile(new Uri(server.Address), destination, TestUserName, TestPassword);
        }
        else
        {
            _network.DownloadFile(server.Address, destination, TestUserName, TestPassword);
        }

        File.ReadAllBytes(destination).Should().Equal(payload);
        server.AuthorizationHeaders.Should().Equal(new string[] { null, s_expectedAuthorization });
    }

    // The ICredentials overload sends the supplied credentials to the server, whether they are a single
    // NetworkCredential or a CredentialCache entry scoped to the loopback address and the Basic scheme.
    [Theory]
    [BoolData]
    public void DownloadFile_NetworkCredentials_SendsCredentialsAndWritesExactBytes(bool useCredentialCache)
    {
        byte[] payload = CreatePayload();
        using LoopbackFileServer server = new(payload, s_expectedAuthorization);
        string destination = GetTestFilePath();
        Uri address = new(server.Address);
        NetworkCredential credential = new(TestUserName, TestPassword);
        ICredentials credentials = credential;
        if (useCredentialCache)
        {
            credentials = new CredentialCache { { new Uri(address, "/"), "Basic", credential } };
        }

        _network.DownloadFile(
            address,
            destination,
            credentials,
            showUI: false,
            TestTimeout,
            overwrite: false);

        File.ReadAllBytes(destination).Should().Equal(payload);
        server.AuthorizationHeaders.Should().Equal(new string[] { null, s_expectedAuthorization });
    }

    // Overloads without credentials, and the ICredentials overload given null, stay anonymous when the server
    // challenges for authentication: the request is rejected, no credentials are sent and no file is left behind.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void DownloadFile_AnonymousOverloads_DoNotAnswerChallenge(int overload)
    {
        using LoopbackFileServer server = new(CreatePayload(), s_expectedAuthorization);
        string destination = GetTestFilePath();

        Action action = overload switch
        {
            0 => () => _network.DownloadFile(server.Address, destination),
            1 => () => _network.DownloadFile(new Uri(server.Address), destination),
            _ => () => _network.DownloadFile(new Uri(server.Address), destination, networkCredentials: null, showUI: false, TestTimeout, overwrite: false),
        };

        AssertUnauthorized(action);
        server.AuthorizationHeaders.Should().ContainSingle().Which.Should().BeNull();
        File.Exists(destination).Should().BeFalse();
    }

    // The overloads that also take a cancel option download the exact server bytes when no progress UI is
    // requested, and a null ICredentials downloads anonymously.
    [Theory]
    [InlineData(0, UICancelOption.ThrowException)]
    [InlineData(0, UICancelOption.DoNothing)]
    [InlineData(1, UICancelOption.ThrowException)]
    [InlineData(1, UICancelOption.DoNothing)]
    [InlineData(2, UICancelOption.ThrowException)]
    [InlineData(2, UICancelOption.DoNothing)]
    public void DownloadFile_CancelOptionOverloads_WriteExactBytes(int overload, UICancelOption onUserCancel)
    {
        byte[] payload = CreatePayload();
        using LoopbackFileServer server = new(payload);
        string destination = GetTestFilePath();

        switch (overload)
        {
            case 0:
                _network.DownloadFile(server.Address, destination, "", "", showUI: false, TestTimeout, overwrite: false, onUserCancel);
                break;
            case 1:
                _network.DownloadFile(new Uri(server.Address), destination, "", "", showUI: false, TestTimeout, overwrite: false, onUserCancel);
                break;
            default:
                _network.DownloadFile(new Uri(server.Address), destination, networkCredentials: null, showUI: false, TestTimeout, overwrite: false, onUserCancel);
                break;
        }

        File.ReadAllBytes(destination).Should().Equal(payload);
        server.AuthorizationHeaders.Should().ContainSingle().Which.Should().BeNull();
    }

    // The ICredentials overload also rejects an existing destination when overwrite is false, before any request.
    [Fact]
    public void DownloadFile_NetworkCredentialsExistingFileWithoutOverwrite_ThrowsAndPreservesFile()
    {
        byte[] original = [9, 8, 7];
        using LoopbackFileServer server = new(CreatePayload());
        string destination = GetTestFilePath();
        File.WriteAllBytes(destination, original);

        Action action = () => _network.DownloadFile(
            new Uri(server.Address),
            destination,
            new NetworkCredential(TestUserName, TestPassword),
            showUI: false,
            TestTimeout,
            overwrite: false);

        action.Should().Throw<IOException>().Which.Should().BeOfType<IOException>();
        File.ReadAllBytes(destination).Should().Equal(original);
        server.RequestCount.Should().Be(0);
    }

    // A user name or password that is missing or blank means no credentials are attached, so a server
    // that requires authentication rejects the request and no destination file is left behind.
    [Theory]
    [InlineData(TestUserName, "", false)]
    [InlineData(TestUserName, "", true)]
    [InlineData(TestUserName, " ", false)]
    [InlineData("", TestPassword, false)]
    [InlineData("", TestPassword, true)]
    [InlineData(" ", TestPassword, false)]
    [InlineData(TestUserName, null, true)]
    [InlineData(null, null, false)]
    public void DownloadFile_IncompleteCredentials_SendsNoCredentials(string userName, string password, bool useUri)
    {
        using LoopbackFileServer server = new(CreatePayload(), s_expectedAuthorization);
        string destination = GetTestFilePath();

        Action action = useUri
            ? () => _network.DownloadFile(new Uri(server.Address), destination, userName, password)
            : () => _network.DownloadFile(server.Address, destination, userName, password);

        AssertUnauthorized(action);
        server.AuthorizationHeaders.Should().ContainSingle().Which.Should().BeNull();
        File.Exists(destination).Should().BeFalse();
    }

    // With overwrite set to false, an existing destination is rejected before any request is made and
    // its original contents are preserved.
    [Theory]
    [BoolData]
    public void DownloadFile_ExistingFileWithoutOverwrite_ThrowsAndPreservesFile(bool useUri)
    {
        byte[] original = [1, 2, 3, 4];
        using LoopbackFileServer server = new(CreatePayload());
        string destination = GetTestFilePath();
        File.WriteAllBytes(destination, original);

        Action action = useUri
            ? () => _network.DownloadFile(new Uri(server.Address), destination)
            : () => _network.DownloadFile(server.Address, destination);

        action.Should().Throw<IOException>().Which.Should().BeOfType<IOException>();
        File.ReadAllBytes(destination).Should().Equal(original);
        server.RequestCount.Should().Be(0);
    }

    // With overwrite set to true, an existing destination is replaced by the exact server bytes.
    [Theory]
    [BoolData]
    public void DownloadFile_ExistingFileWithOverwrite_ReplacesContents(bool useUri)
    {
        byte[] payload = CreatePayload();
        using LoopbackFileServer server = new(payload);
        string destination = GetTestFilePath();
        File.WriteAllBytes(destination, new byte[payload.Length * 2]);

        if (useUri)
        {
            _network.DownloadFile(new Uri(server.Address), destination, "", "", showUI: false, TestTimeout, overwrite: true);
        }
        else
        {
            _network.DownloadFile(server.Address, destination, "", "", showUI: false, TestTimeout, overwrite: true);
        }

        File.ReadAllBytes(destination).Should().Equal(payload);
        server.RequestCount.Should().Be(1);
    }

    // A destination inside a directory that does not exist yet creates that directory and saves the file.
    [Fact]
    public void DownloadFile_MissingTargetDirectory_CreatesDirectory()
    {
        byte[] payload = CreatePayload();
        using LoopbackFileServer server = new(payload);
        string directory = Path.Join(TestDirectory, "new", "nested");
        string destination = Path.Join(directory, "payload.bin");

        _network.DownloadFile(server.Address, destination);

        File.ReadAllBytes(destination).Should().Equal(payload);
    }

    // A destination that names an existing directory is rejected as missing a file name before any request,
    // and the directory is left untouched.
    [Theory]
    [BoolData]
    public void DownloadFile_DestinationIsDirectory_ThrowsInvalidOperationException(bool overwrite)
    {
        using LoopbackFileServer server = new(CreatePayload());
        string directory = Path.Join(TestDirectory, "existing");
        Directory.CreateDirectory(directory);

        Action action = () => _network.DownloadFile(server.Address, directory, "", "", showUI: false, TestTimeout, overwrite);

        action.Should().Throw<InvalidOperationException>();
        Directory.Exists(directory).Should().BeTrue();
        Directory.EnumerateFileSystemEntries(directory).Should().BeEmpty();
        server.RequestCount.Should().Be(0);
    }

    // A null or empty destination file name is rejected before any request.
    [Theory]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData("", false)]
    [InlineData("", true)]
    public void DownloadFile_NullOrEmptyDestination_ThrowsArgumentNullException(string destinationFileName, bool useUri)
    {
        using LoopbackFileServer server = new(CreatePayload());

        Action action = useUri
            ? () => _network.DownloadFile(new Uri(server.Address), destinationFileName)
            : () => _network.DownloadFile(server.Address, destinationFileName);

        action.Should().Throw<ArgumentNullException>().WithParameterName("destinationFileName");
        server.RequestCount.Should().Be(0);
    }

    // A destination ending in a directory separator has no file name and is rejected before any request,
    // without creating the named directory.
    [Theory]
    [InlineData('\\')]
    [InlineData('/')]
    public void DownloadFile_DestinationEndsWithSeparator_ThrowsArgumentException(char separator)
    {
        using LoopbackFileServer server = new(CreatePayload());
        string directory = Path.Join(TestDirectory, "notcreated");

        Action action = () => _network.DownloadFile(server.Address, directory + separator);

        action.Should().Throw<ArgumentException>().WithParameterName("destinationFileName");
        Directory.Exists(directory).Should().BeFalse();
        server.RequestCount.Should().Be(0);
    }

    // A null Uri address is rejected before the destination or its directory is created.
    [Fact]
    public void DownloadFile_NullUri_ThrowsArgumentNullException()
    {
        string destination = GetMissingDirectoryFilePath(out string directory);

        Action action = () => _network.DownloadFile((Uri)null, destination);

        action.Should().Throw<ArgumentNullException>().WithParameterName("address");
        Directory.Exists(directory).Should().BeFalse();
    }

    // A null, empty or whitespace string address is rejected before the destination or its directory is created.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DownloadFile_NullOrWhiteSpaceAddress_ThrowsArgumentNullException(string address)
    {
        string destination = GetMissingDirectoryFilePath(out string directory);

        Action action = () => _network.DownloadFile(address, destination);

        action.Should().Throw<ArgumentNullException>().WithParameterName("address");
        Directory.Exists(directory).Should().BeFalse();
    }

    // A string address that is not a valid absolute URI is rejected before the destination or its directory
    // is created.
    [Fact]
    public void DownloadFile_InvalidAddress_ThrowsArgumentException()
    {
        string destination = GetMissingDirectoryFilePath(out string directory);

        Action action = () => _network.DownloadFile("not a uri", destination);

        action.Should().Throw<ArgumentException>().WithParameterName("address");
        Directory.Exists(directory).Should().BeFalse();
    }

    // A zero or negative connection timeout is rejected before any request or write, even when overwrite
    // would otherwise allow replacing an existing file, and a missing target directory is not created.
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(-1, false)]
    [InlineData(-1, true)]
    [InlineData(int.MinValue, false)]
    public void DownloadFile_NonPositiveTimeout_ThrowsArgumentException(int connectionTimeout, bool useUri)
    {
        byte[] original = [5, 6, 7];
        using LoopbackFileServer server = new(CreatePayload());
        string existing = GetTestFilePath();
        File.WriteAllBytes(existing, original);
        string missing = GetMissingDirectoryFilePath(out string missingDirectory);

        foreach (string destination in new[] { existing, missing })
        {
            Action action = useUri
                ? () => _network.DownloadFile(new Uri(server.Address), destination, "", "", showUI: false, connectionTimeout, overwrite: true)
                : () => _network.DownloadFile(server.Address, destination, "", "", showUI: false, connectionTimeout, overwrite: true);

            action.Should().Throw<ArgumentException>().WithParameterName("connectionTimeout");
        }

        File.ReadAllBytes(existing).Should().Equal(original);
        Directory.Exists(missingDirectory).Should().BeFalse();
        server.RequestCount.Should().Be(0);
    }

    // The connection timeout is validated before the Uri address, so a null Uri with an invalid timeout
    // reports the timeout.
    [Fact]
    public void DownloadFile_NullUriAndNonPositiveTimeout_ReportsTimeoutFirst()
    {
        string destination = GetMissingDirectoryFilePath(out string directory);

        Action action = () => _network.DownloadFile(
            (Uri)null,
            destination,
            networkCredentials: null,
            showUI: false,
            connectionTimeout: 0,
            overwrite: false);

        action.Should().Throw<ArgumentException>().WithParameterName("connectionTimeout");
        Directory.Exists(directory).Should().BeFalse();
    }

    // A positive connection timeout ends a request whose response is delayed well beyond that timeout (but
    // well below the default timeout), and the partially created destination file is removed. If the
    // requested timeout were ignored, the delayed response would complete the download instead.
    [Fact]
    public void DownloadFile_ResponseSlowerThanTimeout_TimesOutAndRemovesFile()
    {
        using LoopbackFileServer server = new(CreatePayload(), responseDelay: TimeSpan.FromSeconds(20));
        string destination = GetTestFilePath();

        Action action = () => _network.DownloadFile(server.Address, destination, "", "", showUI: false, connectionTimeout: 2_000, overwrite: false);

        action.Should().Throw<WebException>().Which.Status.Should().Be(WebExceptionStatus.Timeout);
        File.Exists(destination).Should().BeFalse();
        server.WaitForRequest(TimeSpan.FromSeconds(10)).Should().BeTrue();
        server.RequestTargets.Should().Equal(new[] { LoopbackFileServer.RequestPath });
    }

    private string GetMissingDirectoryFilePath(out string directory)
    {
        directory = Path.Join(TestDirectory, GetTestFileName());
        return Path.Join(directory, "payload.bin");
    }

    private static void AssertUnauthorized(Action action)
    {
        WebException exception = action.Should().Throw<WebException>().Which;
        using WebResponse response = exception.Response;
        exception.Status.Should().Be(WebExceptionStatus.ProtocolError);
        response.Should().BeOfType<HttpWebResponse>().Which.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    ///  Minimal HTTP/1.1 server bound to 127.0.0.1 on an ephemeral port. It answers one request per
    ///  connection and records each request target and Authorization header.
    /// </summary>
    private sealed class LoopbackFileServer : IDisposable
    {
        public const string RequestPath = "/payload.bin";

        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cancellation = new();
        private readonly ConcurrentQueue<string> _authorizationHeaders = new();
        private readonly ConcurrentQueue<string> _requestTargets = new();
        private readonly TaskCompletionSource _requestReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly byte[] _payload;
        private readonly string _requiredAuthorization;
        private readonly TimeSpan _responseDelay;
        private readonly Thread _serverThread;
        private TcpClient _currentClient;

        public LoopbackFileServer(
            byte[] payload,
            string requiredAuthorization = null,
            TimeSpan responseDelay = default)
        {
            _payload = payload;
            _requiredAuthorization = requiredAuthorization;
            _responseDelay = responseDelay;
            _listener = new TcpListener(IPAddress.Loopback, port: 0);
            _listener.Start();
            int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            Address = $"http://127.0.0.1:{port}{RequestPath}";

            // Any request to this address, including one that a test expects validation to prevent, must connect to
            // the listener directly and never reach a proxy. Proxy settings are only read here, never changed, so an
            // environment that would proxy loopback traffic fails with a clear reason before any download starts. The
            // Windows system proxy always reports addresses as not bypassed and signals a direct route by returning no
            // proxy, so both are accepted. Resolving the route can itself consult automatic proxy discovery or a
            // configuration script, so these tests expect a machine whose loopback route is direct without automatic
            // proxy configuration and stays that way for the whole run, because each download resolves its route again.
            try
            {
                Uri address = new(Address);
                IWebProxy proxy = WebRequest.DefaultWebProxy;
                bool direct = proxy is null || proxy.IsBypassed(address) || proxy.GetProxy(address) is null;
                direct.Should().BeTrue("requests to the loopback test server must not be routed through a proxy");
            }
            catch
            {
                _listener.Stop();
                _cancellation.Dispose();
                throw;
            }

            // A dedicated thread reads each request as soon as it arrives, independent of thread pool load, so a
            // request is recorded promptly rather than after a client timeout may already have reset its connection.
            CancellationToken token = _cancellation.Token;
            _serverThread = new Thread(() => ServeConnections(token)) { IsBackground = true, Name = nameof(LoopbackFileServer) };
            _serverThread.Start();
        }

        public string Address { get; }

        public int RequestCount => _requestTargets.Count;

        public string[] AuthorizationHeaders => [.. _authorizationHeaders];

        public string[] RequestTargets => [.. _requestTargets];

        // Waits a bounded time for the server thread to record a request.
        public bool WaitForRequest(TimeSpan timeout) => _requestReceived.Task.Wait(timeout);

        private void ServeConnections(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    using TcpClient client = _listener.AcceptTcpClient();
                    Volatile.Write(ref _currentClient, client);
                    try
                    {
                        if (token.IsCancellationRequested)
                        {
                            return;
                        }

                        Handle(client.GetStream(), token);
                    }
                    catch (IOException) when (!token.IsCancellationRequested)
                    {
                        // The client closed the connection; wait for the next one.
                    }
                    finally
                    {
                        Volatile.Write(ref _currentClient, null);
                    }
                }
            }
            catch (Exception)
            {
                // Stopping the listener or closing the current connection during Dispose ends the loop. Any other
                // failure leaves the client without a response, which fails the test, so it must not escape this
                // thread and end the test process.
            }
        }

        private void Handle(NetworkStream stream, CancellationToken token)
        {
            using StreamReader reader = new(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            string requestLine = reader.ReadLine();
            if (string.IsNullOrEmpty(requestLine))
            {
                return;
            }

            string authorization = null;
            string header;
            while (!string.IsNullOrEmpty(header = reader.ReadLine()))
            {
                const string AuthorizationPrefix = "Authorization:";
                if (header.StartsWith(AuthorizationPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    authorization = header[AuthorizationPrefix.Length..].Trim();
                }
            }

            string[] parts = requestLine.Split(' ');
            string target = parts.Length > 1 ? parts[1] : requestLine;
            _authorizationHeaders.Enqueue(authorization);
            _requestTargets.Enqueue(target);
            _requestReceived.TrySetResult();

            if (_responseDelay > TimeSpan.Zero && token.WaitHandle.WaitOne(_responseDelay))
            {
                return;
            }

            byte[] response;
            if (target != RequestPath)
            {
                // Only the payload path is served, so an overload that requests a different path fails.
                response = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 404 Not Found\r\n"
                    + "Content-Length: 0\r\n"
                    + "Connection: close\r\n\r\n");
            }
            else if (_requiredAuthorization is not null && authorization != _requiredAuthorization)
            {
                response = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 401 Unauthorized\r\n"
                    + "WWW-Authenticate: Basic realm=\"loopback\"\r\n"
                    + "Content-Length: 0\r\n"
                    + "Connection: close\r\n\r\n");
            }
            else
            {
                byte[] headers = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 200 OK\r\n"
                    + "Content-Type: application/octet-stream\r\n"
                    + $"Content-Length: {_payload.Length}\r\n"
                    + "Connection: close\r\n\r\n");
                response = [.. headers, .. _payload];
            }

            stream.Write(response);
            stream.Flush();
        }

        public void Dispose()
        {
            _cancellation.Cancel();
            _listener.Stop();
            Interlocked.Exchange(ref _currentClient, null)?.Dispose();

            // The server thread still uses the cancellation source, so it is only disposed once that thread has exited.
            bool exited = _serverThread.Join(TimeSpan.FromSeconds(10));
            if (exited)
            {
                _cancellation.Dispose();
            }

            exited.Should().BeTrue("the loopback server thread must stop when the server is disposed");
        }
    }
}
