// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.Versioning;

namespace System.Windows.Forms.Tests;

public class WindowsDesktopTargetingTests
{
    private const string MinimumWindowsPlatform = "windows6.1";

    public static TheoryData<string> ShippedWinFormsAssemblies => new()
    {
        "System.Windows.Forms",
        "System.Windows.Forms.Primitives",
        "System.Windows.Forms.Design",
        "System.Private.Windows.Core",
        "System.Private.Windows.GdiPlus",
        "System.Drawing.Common",
        "System.Design",
        "System.Drawing.Design",
        "System.Windows.Forms.Design.Editors"
    };

    // Scenario: each shipped WinForms assembly declares that it is supported only on
    // Windows (Windows 7 / 6.1 or later) so the platform compatibility analyzer flags non-Windows callers,
    // and it does not declare any assembly-wide unsupported platform that would contradict that.
    [Theory]
    [MemberData(nameof(ShippedWinFormsAssemblies))]
    public void ShippedAssembly_DeclaresWindowsAsOnlySupportedOSPlatform(string assemblyName)
    {
        Assembly assembly = Assembly.Load(assemblyName);

        assembly.GetCustomAttributes<SupportedOSPlatformAttribute>()
            .Should().ContainSingle()
            .Which.PlatformName.Should().Be(MinimumWindowsPlatform);
        assembly.GetCustomAttributes<UnsupportedOSPlatformAttribute>().Should().BeEmpty();
    }

    // Scenario: each shipped WinForms assembly is built for the same .NET (".NETCoreApp") version as this
    // Windows desktop test assembly, not for .NET Framework or .NET Standard, so the loaded implementation
    // is the modern Windows desktop build of WinForms.
    [Theory]
    [MemberData(nameof(ShippedWinFormsAssemblies))]
    public void ShippedAssembly_TargetsCurrentNetCoreApp(string assemblyName)
    {
        FrameworkName expected = GetTargetFramework(typeof(WindowsDesktopTargetingTests).Assembly);
        expected.Identifier.Should().Be(".NETCoreApp");

        FrameworkName actual = GetTargetFramework(Assembly.Load(assemblyName));

        actual.Identifier.Should().Be(".NETCoreApp");
        actual.Version.Should().Be(expected.Version);
    }

    // Scenario: the minimum Windows version that System.Windows.Forms declares is a Windows platform
    // that the current Windows host satisfies, so supported WinForms code paths are valid here.
    [Fact]
    public void WindowsFormsAssembly_DeclaredMinimumWindowsVersion_IsSatisfiedByHost()
    {
        string platformName = typeof(Control).Assembly
            .GetCustomAttribute<SupportedOSPlatformAttribute>()!.PlatformName;

        platformName.Should().StartWith("windows");
        Version minimumVersion = Version.Parse(platformName["windows".Length..]);
        minimumVersion.Should().Be(new Version(6, 1));

        OperatingSystem.IsWindows().Should().BeTrue();
        OperatingSystem.IsWindowsVersionAtLeast(minimumVersion.Major, minimumVersion.Minor).Should().BeTrue();
    }

    private static FrameworkName GetTargetFramework(Assembly assembly)
    {
        TargetFrameworkAttribute? targetFramework = assembly.GetCustomAttribute<TargetFrameworkAttribute>();
        targetFramework.Should().NotBeNull($"{assembly.GetName().Name} should declare its target framework");

        return new FrameworkName(targetFramework!.FrameworkName);
    }
}
