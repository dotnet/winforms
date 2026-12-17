// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Reflection;
using Microsoft.VisualBasic.Logging;

namespace Microsoft.VisualBasic.ApplicationServices.Tests;

public class ApplicationBaseTests
{
    // Contains a space and '!', which are never valid in a culture name under either ICU or NLS.
    private const string InvalidCultureName = "invalid culture!";

    public static TheoryData<string, Type> InvalidCultureNames => new()
    {
        { null, typeof(ArgumentNullException) },
        { InvalidCultureName, typeof(CultureNotFoundException) }
    };

    [Fact]
    public void Culture()
    {
        // Starting from distinct thread cultures, ChangeCulture should replace only the formatting culture,
        // Culture should reflect the thread's current culture, and the UI culture should stay untouched.
        ApplicationBase app = new();
        CultureInfo originalCulture = Thread.CurrentThread.CurrentCulture;
        CultureInfo originalUICulture = Thread.CurrentThread.CurrentUICulture;
        try
        {
            CultureInfo seededCulture = new("fr-FR");
            CultureInfo seededUICulture = new("ja-JP");
            Thread.CurrentThread.CurrentCulture = seededCulture;
            Thread.CurrentThread.CurrentUICulture = seededUICulture;
            Assert.Same(seededCulture, app.Culture);

            app.ChangeCulture("en-US");

            Assert.Same(Thread.CurrentThread.CurrentCulture, app.Culture);
            Assert.Equal("en-US", app.Culture.Name);
            Assert.Same(seededUICulture, Thread.CurrentThread.CurrentUICulture);
            Assert.Same(seededUICulture, app.UICulture);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = originalCulture;
            Thread.CurrentThread.CurrentUICulture = originalUICulture;
        }
    }

    [Fact]
    public void UICulture()
    {
        // Starting from distinct thread cultures, ChangeUICulture should replace only the UI culture,
        // UICulture should reflect the thread's current UI culture, and the formatting culture should stay untouched.
        ApplicationBase app = new();
        CultureInfo originalCulture = Thread.CurrentThread.CurrentCulture;
        CultureInfo originalUICulture = Thread.CurrentThread.CurrentUICulture;
        try
        {
            CultureInfo seededCulture = new("fr-FR");
            CultureInfo seededUICulture = new("ja-JP");
            Thread.CurrentThread.CurrentCulture = seededCulture;
            Thread.CurrentThread.CurrentUICulture = seededUICulture;
            Assert.Same(seededUICulture, app.UICulture);

            app.ChangeUICulture("en-US");

            Assert.Same(Thread.CurrentThread.CurrentUICulture, app.UICulture);
            Assert.Equal("en-US", app.UICulture.Name);
            Assert.Same(seededCulture, Thread.CurrentThread.CurrentCulture);
            Assert.Same(seededCulture, app.Culture);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = originalCulture;
            Thread.CurrentThread.CurrentUICulture = originalUICulture;
        }
    }

    [Theory]
    [MemberData(nameof(InvalidCultureNames))]
    public void ChangeCulture_InvalidName_ThrowsAndLeavesCulturesUnchanged(string cultureName, Type expectedExceptionType)
    {
        // A null or malformed name should surface the CultureInfo construction error unchanged
        // and leave both the thread's culture and UI culture exactly as they were.
        ApplicationBase app = new();
        CultureInfo originalCulture = Thread.CurrentThread.CurrentCulture;
        CultureInfo originalUICulture = Thread.CurrentThread.CurrentUICulture;
        try
        {
            // Distinct invariant clones avoid depending on culture data while still letting
            // reference checks detect either setting being replaced or swapped.
            CultureInfo seededCulture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            CultureInfo seededUICulture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            Thread.CurrentThread.CurrentCulture = seededCulture;
            Thread.CurrentThread.CurrentUICulture = seededUICulture;

            Assert.Throws(expectedExceptionType, () => app.ChangeCulture(cultureName));

            Assert.Same(seededCulture, Thread.CurrentThread.CurrentCulture);
            Assert.Same(seededUICulture, Thread.CurrentThread.CurrentUICulture);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = originalCulture;
            Thread.CurrentThread.CurrentUICulture = originalUICulture;
        }
    }

    [Theory]
    [MemberData(nameof(InvalidCultureNames))]
    public void ChangeUICulture_InvalidName_ThrowsAndLeavesCulturesUnchanged(string cultureName, Type expectedExceptionType)
    {
        // A null or malformed name should surface the CultureInfo construction error unchanged
        // and leave both the thread's culture and UI culture exactly as they were.
        ApplicationBase app = new();
        CultureInfo originalCulture = Thread.CurrentThread.CurrentCulture;
        CultureInfo originalUICulture = Thread.CurrentThread.CurrentUICulture;
        try
        {
            // Distinct invariant clones avoid depending on culture data while still letting
            // reference checks detect either setting being replaced or swapped.
            CultureInfo seededCulture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            CultureInfo seededUICulture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            Thread.CurrentThread.CurrentCulture = seededCulture;
            Thread.CurrentThread.CurrentUICulture = seededUICulture;

            Assert.Throws(expectedExceptionType, () => app.ChangeUICulture(cultureName));

            Assert.Same(seededCulture, Thread.CurrentThread.CurrentCulture);
            Assert.Same(seededUICulture, Thread.CurrentThread.CurrentUICulture);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = originalCulture;
            Thread.CurrentThread.CurrentUICulture = originalUICulture;
        }
    }

    [Fact]
    public void GetEnvironmentVariable()
    {
        // A variable created for this test returns the exact value stored in the process.
        ApplicationBase app = new();
        string key = $"{nameof(ApplicationBaseTests)}_{Guid.NewGuid():N}";
        const string Value = "  synthetic test value  ";
        Assert.True(Environment.GetEnvironmentVariable(key, EnvironmentVariableTarget.Process) is null);
        try
        {
            Environment.SetEnvironmentVariable(key, Value, EnvironmentVariableTarget.Process);
            Assert.Equal(Value, app.GetEnvironmentVariable(key));
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, null, EnvironmentVariableTarget.Process);
        }
    }

    [Fact]
    public void GetEnvironmentVariable_ArgumentException()
    {
        // An absent process variable throws instead of returning null and identifies the requested name.
        ApplicationBase app = new();
        string key = $"{nameof(ApplicationBaseTests)}_{Guid.NewGuid():N}";
        Assert.True(Environment.GetEnvironmentVariable(key, EnvironmentVariableTarget.Process) is null);

        var exception = Assert.Throws<ArgumentException>("name", () => app.GetEnvironmentVariable(key));
        Assert.Contains(key, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GetEnvironmentVariable_NullName_ThrowsArgumentNullException()
    {
        // A null input is rejected rather than being treated as an absent variable.
        ApplicationBase app = new();
        Assert.Throws<ArgumentNullException>(() => app.GetEnvironmentVariable(null));
    }

    [Fact]
    [SkipOnTargetFramework(TargetFrameworkMonikers.NetFramework, "Different entry assembly")]
    public void Info()
    {
        // The metadata describes the running application's assembly and is cached by the getter.
        ApplicationBase app = new();
        var assembly = Assembly.GetEntryAssembly();
        Assert.NotNull(assembly);
        var assemblyName = assembly.GetName();
        AssemblyInfo info = app.Info;
        Assert.Equal(assemblyName.Name, info.AssemblyName);
        Assert.Equal(assemblyName.Version, info.Version);
        Assert.Equal(Path.GetDirectoryName(assembly.Location), info.DirectoryPath);
        Assert.Same(info, app.Info);
    }

    [Fact]
    public void Log()
    {
        // Reading the log returns the same instance and exposes its default configuration without writing an entry.
        ApplicationBase app = new();
        var log = app.Log;
        TraceSource traceSource = log.TraceSource;
        var fileWriter = Assert.IsType<FileLogTraceListener>(traceSource.Listeners["FileLog"]);

        Assert.Same(log, app.Log);
        Assert.Equal("DefaultSource", traceSource.Name);
        Assert.Equal(SourceLevels.Information, traceSource.Switch.Level);
        Assert.Same(fileWriter, log.DefaultFileLogWriter);
        Assert.Equal(LogFileLocation.LocalUserApplicationDirectory, fileWriter.Location);
    }
}
