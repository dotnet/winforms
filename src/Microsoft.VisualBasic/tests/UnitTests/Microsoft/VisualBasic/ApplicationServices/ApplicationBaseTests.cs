// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;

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
        ApplicationBase app = new();
        foreach (var (key, value) in GetEnvironmentVariables())
        {
            Assert.Equal(value, app.GetEnvironmentVariable(key));
        }
    }

    [Fact]
    public void GetEnvironmentVariable_ArgumentException()
    {
        ApplicationBase app = new();
        string key = GetEnvironmentVariables().LastOrDefault().Item1 ?? "";
        var ex = Assert.Throws<ArgumentException>(() => app.GetEnvironmentVariable($"{key}z"));
        _ = ex.ToString(); // ensure message can be formatted
    }

    private static (string, string)[] GetEnvironmentVariables()
    {
        List<(string, string)> pairs = [];
        var vars = Environment.GetEnvironmentVariables();
        foreach (string key in vars.Keys)
        {
            pairs.Add((key, (string)vars[key]));
        }

        return [.. pairs.OrderBy(pair => pair.Item1)];
    }

    [Fact]
    [SkipOnTargetFramework(TargetFrameworkMonikers.NetFramework, "Different entry assembly")]
    public void Info()
    {
        ApplicationBase app = new();
        var assembly = System.Reflection.Assembly.GetEntryAssembly() ?? System.Reflection.Assembly.GetCallingAssembly();
        var assemblyName = assembly.GetName();
        Assert.Equal(assemblyName.Name, app.Info.AssemblyName);
        Assert.Equal(assemblyName.Version, app.Info.Version);
    }

    [Fact]
    public void Log()
    {
        ApplicationBase app = new();
        var log = app.Log;
        _ = log.TraceSource;
        _ = log.DefaultFileLogWriter;
    }
}
