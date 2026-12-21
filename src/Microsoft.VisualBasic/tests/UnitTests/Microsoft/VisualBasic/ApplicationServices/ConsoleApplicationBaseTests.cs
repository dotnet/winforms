// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.ObjectModel;

namespace Microsoft.VisualBasic.ApplicationServices.Tests;

public class ConsoleApplicationBaseTests
{
    [Fact]
    public void CommandLineArgs()
    {
        // The default collection omits the executable and is cached for later reads.
        ConsoleApplicationBase app = new();
        ReadOnlyCollection<string> arguments = app.CommandLineArgs;

        Assert.True(
            Environment.GetCommandLineArgs().Skip(1).SequenceEqual(arguments),
            "Expected the process arguments after the executable.");
        Assert.True(ReferenceEquals(arguments, app.CommandLineArgs), "Expected the cached argument collection.");
    }

    [Fact]
    public void CommandLineArgs_UsesReadOnlyOverride()
    {
        // A derived application supplies arguments as-is, and callers cannot mutate them through the list view.
        TestConsoleApplication app = new();
        ReadOnlyCollection<string> supplied = new(["--sample", "two words"]);
        app.SetCommandLine(supplied);

        ReadOnlyCollection<string> arguments = app.CommandLineArgs;
        Assert.True(ReferenceEquals(supplied, arguments), "Expected the supplied argument collection.");

        IList<string> list = arguments;
        Assert.Throws<NotSupportedException>(() => list.Add("--extra"));
        Assert.Throws<NotSupportedException>(() =>
        {
            list[0] = "--changed";
        });

        Assert.Equal(["--sample", "two words"], arguments);
        Assert.True(ReferenceEquals(arguments, app.CommandLineArgs), "Expected the cached argument collection.");
    }

    [Fact]
    public void CommandLineArgs_OverridesReplacePreviouslyReadArguments()
    {
        // A derived application can replace the cached default arguments, then replace its override with an empty collection.
        TestConsoleApplication app = new();
        _ = app.CommandLineArgs;

        ReadOnlyCollection<string> supplied = new(["--sample"]);
        app.SetCommandLine(supplied);
        Assert.True(ReferenceEquals(supplied, app.CommandLineArgs), "Expected the supplied collection to replace the default.");

        ReadOnlyCollection<string> empty = new([]);
        app.SetCommandLine(empty);

        ReadOnlyCollection<string> arguments = app.CommandLineArgs;
        Assert.True(ReferenceEquals(empty, arguments), "Expected the empty replacement collection.");
        Assert.Empty(arguments);
        Assert.True(ReferenceEquals(arguments, app.CommandLineArgs), "Expected the cached argument collection.");
    }

    /// <summary>
    ///  Supplies synthetic arguments through the protected setter.
    /// </summary>
    private sealed class TestConsoleApplication : ConsoleApplicationBase
    {
        public void SetCommandLine(ReadOnlyCollection<string> arguments)
            => InternalCommandLine = arguments;
    }
}
