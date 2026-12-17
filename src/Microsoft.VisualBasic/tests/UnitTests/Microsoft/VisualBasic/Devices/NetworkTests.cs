// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.VisualBasic.Devices.Tests;

public class NetworkTests
{
    [Fact]
    public void IsAvailable()
    {
        Network network = new();
        Assert.Equal(System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable(), network.IsAvailable);
    }

    /// <summary>
    ///  The ping API exposed by <see cref="Network"/> is in units of Milliseconds, Pinging
    ///  local server takes approximately 1 Millisecond so there is no reliable way
    ///  to test a short timeout that for a timeout exception.
    /// </summary>
    [Fact]
    public void Ping_LongTimeout_Success()
    {
        Network network = new();
        network.Ping("127.0.0.1", 100).Should().BeTrue();
    }

    [Fact]
    public void Ping_Success()
    {
        Network network = new();
        network.Ping("127.0.0.1").Should().BeTrue();
    }

    [Fact]
    public void Ping_Throw()
    {
        Network network = new();
        Assert.Throws<ArgumentNullException>(() => network.Ping((string)null));
    }

    [Fact]
    public void PingUri_Success()
    {
        // Ping uses the URI host rather than its port or path.
        Network network = new();
        network.Ping(new Uri("http://127.0.0.1:12345/path")).Should().BeTrue();
    }

    [Fact]
    public void PingUriTimeout_Success()
    {
        // An absolute URI can be pinged with an explicit timeout.
        Network network = new();
        network.Ping(new Uri("http://127.0.0.1:12345/path"), 100).Should().BeTrue();
    }

    [Fact]
    public void PingUri_Throw()
    {
        // A null URI is rejected before checking network availability.
        Network network = new();
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => network.Ping((Uri)null));
        Assert.Equal("address", exception.ParamName);
    }

    [Fact]
    public void PingUriTimeout_Throw()
    {
        // A null URI is rejected before either the timeout or network availability is checked.
        Network network = new();
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => network.Ping((Uri)null, -1));
        Assert.Equal("address", exception.ParamName);
    }

    [Fact]
    public void PingUri_Relative_Throw()
    {
        // A relative URI has no host to ping.
        Network network = new();
        Uri address = new("relative/path", UriKind.Relative);
        InvalidOperationException expected = Assert.Throws<InvalidOperationException>(() => address.Host);
        InvalidOperationException actual = Assert.Throws<InvalidOperationException>(() => network.Ping(address));
        Assert.Equal(expected.Message, actual.Message);
    }

    [Fact]
    public void PingUriTimeout_Relative_Throw()
    {
        // Host extraction fails before checking an invalid timeout or network availability.
        Network network = new();
        Uri address = new("relative/path", UriKind.Relative);
        InvalidOperationException expected = Assert.Throws<InvalidOperationException>(() => address.Host);
        InvalidOperationException actual = Assert.Throws<InvalidOperationException>(() => network.Ping(address, -1));
        Assert.Equal(expected.Message, actual.Message);
    }

    // Not tested:
    //    Public Sub UploadFile(...) [multiple overloads]
}
