// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.VisualBasic.Devices.Tests;

public class ServerComputerTests
{
    [Fact]
    public void Properties()
    {
        ServerComputer computer = new();

        Assert.Equal(Environment.MachineName, computer.Name);

        var clock = computer.Clock;
        Assert.NotNull(clock);
        Assert.Same(clock, computer.Clock);

        var fileSystem = computer.FileSystem;
        Assert.NotNull(fileSystem);
        Assert.Same(fileSystem, computer.FileSystem);

        var info = computer.Info;
        Assert.NotNull(info);
        Assert.Same(info, computer.Info);

        var network = computer.Network;
        Assert.NotNull(network);
        Assert.Same(network, computer.Network);

        var registry = computer.Registry;
        Assert.NotNull(registry);
        Assert.Same(registry, computer.Registry);
    }

    [Fact]
    public void Properties_AcrossInstances_HaveExpectedIdentity()
    {
        // Clock is shared even with derived computers; the other services belong to their owners.
        ServerComputer first = new();
        ServerComputer second = new();
        Computer derived = new();
        Computer otherDerived = new();

        Assert.Same(first.Clock, second.Clock);
        Assert.Same(first.Clock, derived.Clock);
        Assert.Same(first.Clock, otherDerived.Clock);

        Assert.NotSame(first.FileSystem, second.FileSystem);
        Assert.NotSame(first.FileSystem, derived.FileSystem);
        Assert.NotSame(second.FileSystem, derived.FileSystem);
        Assert.NotSame(derived.FileSystem, otherDerived.FileSystem);

        Assert.NotSame(first.Info, second.Info);
        Assert.NotSame(first.Info, derived.Info);
        Assert.NotSame(second.Info, derived.Info);
        Assert.NotSame(derived.Info, otherDerived.Info);

        Assert.NotSame(first.Network, second.Network);
        Assert.NotSame(first.Network, derived.Network);
        Assert.NotSame(second.Network, derived.Network);
        Assert.NotSame(derived.Network, otherDerived.Network);

        Assert.NotSame(first.Registry, second.Registry);
        Assert.NotSame(first.Registry, derived.Registry);
        Assert.NotSame(second.Registry, derived.Registry);
        Assert.NotSame(derived.Registry, otherDerived.Registry);
    }
}
