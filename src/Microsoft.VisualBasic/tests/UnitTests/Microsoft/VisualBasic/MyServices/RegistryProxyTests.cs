// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable enable

using Microsoft.VisualBasic.Devices;
using Microsoft.Win32;

namespace Microsoft.VisualBasic.MyServices.Tests;

public class RegistryProxyTests
{
    [Fact]
    public void Properties()
    {
        var registry = (new ServerComputer()).Registry;
        Assert.Equal(Win32.Registry.CurrentUser, registry.CurrentUser);
        Assert.Equal(Win32.Registry.LocalMachine, registry.LocalMachine);
        Assert.Equal(Win32.Registry.ClassesRoot, registry.ClassesRoot);
        Assert.Equal(Win32.Registry.Users, registry.Users);
        Assert.Equal(Win32.Registry.PerformanceData, registry.PerformanceData);
        Assert.Equal(Win32.Registry.CurrentConfig, registry.CurrentConfig);
    }

    [Fact]
    public void GetValue_ArgumentException()
    {
        string keyName = GetUniqueName();
        var registry = (new ServerComputer()).Registry;
        Assert.Throws<ArgumentException>(() => registry.GetValue(keyName, "", null));
    }

    [Fact]
    public void SetValue_ArgumentException()
    {
        string keyName = GetUniqueName();
        string valueName = GetUniqueName();
        var registry = (new ServerComputer()).Registry;
        Assert.Throws<ArgumentException>(() => registry.SetValue(keyName, valueName, ""));
        Assert.Throws<ArgumentException>(() => registry.SetValue(keyName, valueName, "", Win32.RegistryValueKind.String));
    }

    // A null key path is rejected before any registry key is opened or created.
    [Fact]
    public void GetValue_NullKeyName_ThrowsArgumentNullException()
    {
        RegistryProxy registry = new ServerComputer().Registry;
        Action action = () => registry.GetValue(keyName: null!, "Value", defaultValue: null);
        action.Should().Throw<ArgumentNullException>().WithParameterName("keyName");
    }

    // A null key path is rejected by both SetValue overloads before any key is created.
    [Fact]
    public void SetValue_NullKeyName_ThrowsArgumentNullException()
    {
        RegistryProxy registry = new ServerComputer().Registry;
        Action inferred = () => registry.SetValue(keyName: null!, "Value", "data");
        Action explicitKind = () => registry.SetValue(keyName: null!, "Value", "data", RegistryValueKind.String);
        inferred.Should().Throw<ArgumentNullException>().WithParameterName("keyName");
        explicitKind.Should().Throw<ArgumentNullException>().WithParameterName("keyName");
    }

    // A root name that only resembles a real hive (extra suffix) is not accepted as a root.
    [Fact]
    public void GetValue_MisspelledRootName_ThrowsArgumentException()
    {
        RegistryProxy registry = new ServerComputer().Registry;
        Action action = () => registry.GetValue($@"HKEY_CURRENT_USERX\{GetUniqueName()}", "Value", defaultValue: null);
        action.Should().Throw<ArgumentException>().WithParameterName("keyName");
    }

    // When the owned key exists but the requested value does not, the caller's default is returned,
    // even though a differently named value is present in the same key.
    [Fact]
    public void GetValue_MissingValueInExistingKey_ReturnsSuppliedDefault()
    {
        using OwnedCurrentUserKey key = new();
        RegistryProxy registry = new ServerComputer().Registry;
        registry.SetValue(key.FullName, "Present", "data");
        object defaultValue = new();

        registry.GetValue(key.FullName, "Missing", defaultValue).Should().BeSameAs(defaultValue);
        registry.GetValue(key.FullName, "Missing", defaultValue: null).Should().BeNull();
        registry.GetValue(key.FullName, "Present", defaultValue).Should().Be("data");
    }

    // When the key itself does not exist, null is returned instead of the supplied default, and the
    // lookup does not create the key. The missing key sits beneath an owned parent so that cleanup
    // still removes anything a faulty lookup might create.
    [Fact]
    public void GetValue_MissingKey_ReturnsNull()
    {
        using OwnedCurrentUserKey key = new();
        RegistryProxy registry = new ServerComputer().Registry;

        registry.GetValue($@"{key.FullName}\Missing", "Missing", "default").Should().BeNull();
        using RegistryKey? created = Registry.CurrentUser.OpenSubKey($@"{key.SubKeyPath}\Missing");
        created.Should().BeNull();
    }

    public static TheoryData<object, RegistryValueKind, object> SetValue_InferredKind_TheoryData() => new()
    {
        { "text", RegistryValueKind.String, "text" },
        { 42, RegistryValueKind.DWord, 42 },
        { new byte[] { 1, 2, 3 }, RegistryValueKind.Binary, new byte[] { 1, 2, 3 } },
        { new[] { "first", "second" }, RegistryValueKind.MultiString, new[] { "first", "second" } },
        // Types without a dedicated registry kind are stored as their string representation.
        { 42L, RegistryValueKind.String, "42" },
        { true, RegistryValueKind.String, "True" }
    };

    // SetValue without a kind creates the owned key, infers the registry kind from the value type,
    // and the value reads back through both the path-based API and the CurrentUser root property.
    [Theory]
    [MemberData(nameof(SetValue_InferredKind_TheoryData))]
    public void SetValue_WithoutKind_InfersKindAndReadsBack(object value, RegistryValueKind expectedKind, object expectedValue)
    {
        using OwnedCurrentUserKey key = new();
        RegistryProxy registry = new ServerComputer().Registry;

        registry.SetValue(key.FullName, "Value", value);

        AssertReadback(registry.GetValue(key.FullName, "Value", defaultValue: null), expectedValue);
        using RegistryKey opened = registry.CurrentUser.OpenSubKey(key.SubKeyPath)!;
        opened.Should().NotBeNull();
        opened.GetValueKind("Value").Should().Be(expectedKind);
        AssertReadback(opened.GetValue("Value"), expectedValue);
    }

    public static TheoryData<object, RegistryValueKind, object> SetValue_ExplicitKind_TheoryData() => new()
    {
        { "text", RegistryValueKind.String, "text" },
        { "%SystemRoot%", RegistryValueKind.ExpandString, "%SystemRoot%" },
        { 7, RegistryValueKind.DWord, 7 },
        { "7", RegistryValueKind.DWord, 7 },
        { 7, RegistryValueKind.QWord, 7L },
        { long.MaxValue, RegistryValueKind.QWord, long.MaxValue },
        { new byte[] { 4, 5 }, RegistryValueKind.Binary, new byte[] { 4, 5 } },
        { new[] { "a", "b" }, RegistryValueKind.MultiString, new[] { "a", "b" } },
        { 42, RegistryValueKind.String, "42" }
    };

    // SetValue with an explicit kind stores the value with exactly that kind, converting compatible
    // values. The raw stored data reads back unchanged, and the proxy's GetValue returns the same data
    // except that expandable strings have their environment names expanded.
    [Theory]
    [MemberData(nameof(SetValue_ExplicitKind_TheoryData))]
    public void SetValue_WithKind_StoresRequestedKind(object value, RegistryValueKind kind, object expectedValue)
    {
        using OwnedCurrentUserKey key = new();
        RegistryProxy registry = new ServerComputer().Registry;

        registry.SetValue(key.FullName, "Value", value, kind);

        using RegistryKey opened = registry.CurrentUser.OpenSubKey(key.SubKeyPath)!;
        opened.Should().NotBeNull();
        opened.GetValueKind("Value").Should().Be(kind);
        AssertReadback(opened.GetValue("Value", defaultValue: null, RegistryValueOptions.DoNotExpandEnvironmentNames), expectedValue);

        object expectedProxyValue = kind == RegistryValueKind.ExpandString
            ? Environment.ExpandEnvironmentVariables((string)expectedValue)
            : expectedValue;
        AssertReadback(registry.GetValue(key.FullName, "Value", defaultValue: null), expectedProxyValue);
    }

    // Writing again to the same value replaces both its data and its kind.
    [Fact]
    public void SetValue_ExistingValue_ReplacesDataAndKind()
    {
        using OwnedCurrentUserKey key = new();
        RegistryProxy registry = new ServerComputer().Registry;

        registry.SetValue(key.FullName, "Value", "text");
        registry.SetValue(key.FullName, "Value", 5, RegistryValueKind.QWord);

        using RegistryKey opened = registry.CurrentUser.OpenSubKey(key.SubKeyPath)!;
        opened.GetValueKind("Value").Should().Be(RegistryValueKind.QWord);
        AssertReadback(registry.GetValue(key.FullName, "Value", defaultValue: null), 5L);
    }

    public static TheoryData<object, RegistryValueKind> SetValue_MismatchedKind_TheoryData() => new()
    {
        { "not a number", RegistryValueKind.DWord },
        { "not a number", RegistryValueKind.QWord },
        { "not bytes", RegistryValueKind.Binary },
        { "not an array", RegistryValueKind.MultiString },
        { new[] { "a", null! }, RegistryValueKind.MultiString }
    };

    // A value that cannot be converted to the requested kind is rejected and nothing is stored.
    [Theory]
    [MemberData(nameof(SetValue_MismatchedKind_TheoryData))]
    public void SetValue_MismatchedKind_ThrowsArgumentException(object value, RegistryValueKind kind)
    {
        using OwnedCurrentUserKey key = new();
        RegistryProxy registry = new ServerComputer().Registry;

        Action action = () => registry.SetValue(key.FullName, "Value", value, kind);

        action.Should().Throw<ArgumentException>();
        registry.GetValue(key.FullName, "Value", "absent").Should().Be("absent");
    }

    // An array type without a registry representation cannot have its kind inferred and nothing is stored.
    [Fact]
    public void SetValue_WithoutKind_UnsupportedArrayType_ThrowsArgumentException()
    {
        using OwnedCurrentUserKey key = new();
        RegistryProxy registry = new ServerComputer().Registry;

        Action action = () => registry.SetValue(key.FullName, "Value", new[] { 1, 2 });

        action.Should().Throw<ArgumentException>();
        registry.GetValue(key.FullName, "Value", "absent").Should().Be("absent");
    }

    // An undefined RegistryValueKind is rejected and nothing is stored.
    [Fact]
    public void SetValue_UndefinedKind_ThrowsArgumentException()
    {
        using OwnedCurrentUserKey key = new();
        RegistryProxy registry = new ServerComputer().Registry;

        Action action = () => registry.SetValue(key.FullName, "Value", "data", (RegistryValueKind)42);

        action.Should().Throw<ArgumentException>();
        registry.GetValue(key.FullName, "Value", "absent").Should().Be("absent");
    }

    // A null value is rejected by both overloads and nothing is stored.
    [Fact]
    public void SetValue_NullValue_ThrowsArgumentNullException()
    {
        using OwnedCurrentUserKey key = new();
        RegistryProxy registry = new ServerComputer().Registry;

        Action inferred = () => registry.SetValue(key.FullName, "Value", null!);
        Action explicitKind = () => registry.SetValue(key.FullName, "Value", null!, RegistryValueKind.String);

        inferred.Should().Throw<ArgumentNullException>();
        explicitKind.Should().Throw<ArgumentNullException>();
        registry.GetValue(key.FullName, "Value", "absent").Should().Be("absent");
    }

    private static string GetUniqueName() => Guid.NewGuid().ToString("D");

    // Registry readback must match the expected CLR type exactly, and array contents in order.
    private static void AssertReadback(object? actual, object expected)
    {
        actual.Should().BeOfType(expected.GetType());
        actual.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    /// <summary>
    ///  A uniquely named key directly under HKEY_CURRENT_USER\Software that this test owns. Only that
    ///  exact key is deleted on dispose, and only when it was verified absent before the test began.
    /// </summary>
    private sealed class OwnedCurrentUserKey : IDisposable
    {
        private readonly bool _owned;

        public OwnedCurrentUserKey()
        {
            SubKeyPath = CreateUniqueSubKeyPath();
            using (RegistryKey? existing = Registry.CurrentUser.OpenSubKey(SubKeyPath))
            {
                if (existing is not null)
                {
                    throw new InvalidOperationException($"Registry key '{SubKeyPath}' already exists and is not owned by this test.");
                }
            }

            _owned = true;
        }

        public string SubKeyPath { get; }

        public string FullName => $@"{Registry.CurrentUser.Name}\{SubKeyPath}";

        public static string CreateUniqueSubKeyPath() =>
            $@"Software\Microsoft.VisualBasic.Tests.RegistryProxy.{Guid.NewGuid():N}";

        public void Dispose()
        {
            if (_owned)
            {
                Registry.CurrentUser.DeleteSubKeyTree(SubKeyPath, throwOnMissingSubKey: false);
            }
        }
    }
}
