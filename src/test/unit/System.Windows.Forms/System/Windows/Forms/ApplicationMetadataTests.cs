// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.Win32;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests application metadata and paths across managed and native host layouts.
/// </summary>
public class ApplicationMetadataTests
{
    private const string Product = "Metadata Test Product";
    private const string Version = "2.3.4-test";
    private const string FixtureNamespace = "MetadataFixture";

    // Scenario: both the normal and alternate application base are independent of the working directory and native image.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StartupAndExecutablePaths_UseApplicationBaseAndNativeHost(bool alternateBase)
    {
        string workingDirectory = Environment.SystemDirectory;
        RemoteExecutor.Invoke(static (expectedWorkingDirectory, alternateBase) =>
        {
            string? executablePath = Environment.ProcessPath;
            Assert.NotNull(executablePath);
            Assert.Equal(expectedWorkingDirectory, Directory.GetCurrentDirectory(), ignoreCase: true);

            string startupPath = AppContext.BaseDirectory;
            if (bool.Parse(alternateBase))
            {
                // Model a host that sets an application base outside both the current and executable directories.
                string alternateBasePath = Path.Combine(Path.GetTempPath(), "WinForms Metadata Layout");
                startupPath = alternateBasePath + Path.DirectorySeparatorChar;
                AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", startupPath);
                Assert.NotEqual(Path.GetDirectoryName(executablePath), alternateBasePath, StringComparer.OrdinalIgnoreCase);
            }

            Assert.NotEqual(expectedWorkingDirectory, Path.TrimEndingDirectorySeparator(startupPath), StringComparer.OrdinalIgnoreCase);
            Assert.Equal(startupPath, Application.StartupPath);
            Assert.Equal(executablePath, Application.ExecutablePath, ignoreCase: true);
        }, workingDirectory, alternateBase.ToString(), new() { StartInfo = { WorkingDirectory = workingDirectory } }).Dispose();
    }

    // Scenario: an app without a file-backed managed entry assembly reads metadata from the native host.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProductMetadata_NoFileBackedEntryAssembly_UsesNativeHostVersionResources(bool hasEntryAssembly)
    {
        RemoteExecutor.Invoke(static hasEntryAssembly =>
        {
            if (bool.Parse(hasEntryAssembly))
            {
                SetMemoryLoadedEntryAssembly(CreateEntryAssembly(FixtureNamespace));
            }
            else
            {
                Assembly.SetEntryAssembly(null);
            }

            string? executablePath = Environment.ProcessPath;
            Assert.NotNull(executablePath);
            FileVersionInfo version = FileVersionInfo.GetVersionInfo(executablePath);
            Assert.All(new[] { version.CompanyName, version.ProductName, version.ProductVersion },
                value => Assert.False(string.IsNullOrWhiteSpace(value)));

            Assert.Equal(version.CompanyName?.Trim(), Application.CompanyName);
            Assert.Equal(version.ProductName?.Trim(), Application.ProductName);
            Assert.Equal(version.ProductVersion?.Trim(), Application.ProductVersion);
        }, hasEntryAssembly.ToString()).Dispose();
    }

    // Scenario: without managed attributes, a file-backed assembly uses its own version resource or falls back to its main type.
    [Theory]
    [InlineData("Fixture.Group.Editor", "Fixture", "Editor", "1.0.0.0", false)]
    [InlineData("Fixture", "Fixture", "Fixture", "1.0.0.0", false)]
    [InlineData("", "Program", "Program", "1.0.0.0", false)]
    [InlineData("Fixture.Group.Editor", "Native Company", "Native Product", "4.5.6", true)]
    public void ProductMetadata_FileBackedEntryAssembly_UsesVersionResourcesOrMainType(
        string entryNamespace, string company, string product, string version, bool includeVersionResource)
    {
        string assemblyPath = Path.GetTempFileName();
        try
        {
            using Stream? versionResource = includeVersionResource
                ? CreateEntryAssembly(entryNamespace, GetAssemblyAttributes($" {company} ", $" {product} ", version))
                    .CreateDefaultWin32Resources(versionResource: true, noManifest: true, manifestContents: null, iconInIcoFormat: null)
                : null;
            using (FileStream stream = File.Create(assemblyPath))
            {
                EmitEntryAssembly(CreateEntryAssembly(entryNamespace), stream, versionResource);
            }

            RemoteExecutor.Invoke(static (assemblyPath, company, product, version) =>
            {
                Assembly.SetEntryAssembly(Assembly.LoadFile(assemblyPath));

                Assert.Equal(company, Application.CompanyName);
                Assert.Equal(product, Application.ProductName);
                Assert.Equal(version, Application.ProductVersion);
            }, assemblyPath, company, product, version).Dispose();
        }
        finally
        {
            File.Delete(assemblyPath);
        }
    }

    // Scenario: explicit entry assembly metadata determines directories under the roaming, local, and common data roots.
    [Fact]
    public void AppDataPaths_UseManagedMetadataAndCreateDirectories()
    {
        string company = $"WinForms Application Metadata Test {Guid.NewGuid():N}";
        string[] companyPaths =
        [
            GetCompanyDataPath(Environment.SpecialFolder.ApplicationData, company),
            GetCompanyDataPath(Environment.SpecialFolder.LocalApplicationData, company),
            GetCompanyDataPath(Environment.SpecialFolder.CommonApplicationData, company)
        ];

        Assert.All(companyPaths, path => Assert.False(Directory.Exists(path), path));

        try
        {
            RemoteExecutor.Invoke(static company =>
            {
                SetEntryAssemblyWithMetadata(company);

                Assert.Equal(company, Application.CompanyName);
                Assert.Equal(Product, Application.ProductName);
                Assert.Equal(Version, Application.ProductVersion);

                AssertDataPath(Environment.SpecialFolder.ApplicationData, company, Application.UserAppDataPath);
                AssertDataPath(Environment.SpecialFolder.LocalApplicationData, company, Application.LocalUserAppDataPath);
                AssertDataPath(Environment.SpecialFolder.CommonApplicationData, company, Application.CommonAppDataPath);
            }, company).Dispose();
        }
        finally
        {
            foreach (string path in companyPaths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, recursive: true);
                }
            }
        }
    }

    // Scenario: registry data uses a company/product/version key under Software without requiring machine-wide writes.
    [Fact]
    public void AppDataRegistry_UsesManagedMetadataForKeyNames()
    {
        string company = $"WinForms Application Metadata Test {Guid.NewGuid():N}";
        string companyKeyPath = $@"Software\{company}";
        using (RegistryKey? existingCompany = Registry.CurrentUser.OpenSubKey(companyKeyPath))
        {
            Assert.Null(existingCompany);
        }

        try
        {
            RemoteExecutor.Invoke(static company =>
            {
                SetEntryAssemblyWithMetadata(company);

                string keyPath = $@"Software\{company}\{Product}\{Version}";
                Assert.Equal(keyPath, Application.CommonAppDataRegistryKeyName);
                using RegistryKey userData = Application.UserAppDataRegistry;
                Assert.Equal($@"HKEY_CURRENT_USER\{keyPath}", userData.Name);
                using RegistryKey? createdKey = Registry.CurrentUser.OpenSubKey(keyPath);
                Assert.NotNull(createdKey);
            }, company).Dispose();
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(companyKeyPath, throwOnMissingSubKey: false);
        }
    }

    private static void AssertDataPath(Environment.SpecialFolder folder, string company, string actual)
    {
        string expected = Path.Combine(GetCompanyDataPath(folder, company), Product, Version);
        Assert.Equal(expected, actual);
        Assert.True(Directory.Exists(expected), expected);
    }

    private static string GetCompanyDataPath(Environment.SpecialFolder folder, string company)
    {
        string root = Environment.GetFolderPath(folder);
        Assert.True(Path.IsPathFullyQualified(root), $"{folder}: '{root}'");

        return Path.Combine(root, company);
    }

    private static void SetEntryAssemblyWithMetadata(string company)
        => SetMemoryLoadedEntryAssembly(CreateEntryAssembly(FixtureNamespace, GetAssemblyAttributes(company, Product, Version)));

    private static void SetMemoryLoadedEntryAssembly(CSharpCompilation compilation)
    {
        using MemoryStream stream = new();
        EmitEntryAssembly(compilation, stream);
        Assembly.SetEntryAssembly(Assembly.Load(stream.ToArray()));
    }

    private static string GetAssemblyAttributes(string company, string product, string version)
        => $$"""
            [assembly: System.Reflection.AssemblyCompany("{{company}}")]
            [assembly: System.Reflection.AssemblyProduct("{{product}}")]
            [assembly: System.Reflection.AssemblyInformationalVersion("{{version}}")]
            """;

    private static CSharpCompilation CreateEntryAssembly(string entryNamespace, string assemblyAttributes = "")
    {
        string namespaceDeclaration = entryNamespace.Length == 0 ? "" : $"namespace {entryNamespace};";
        string source = $$"""
            {{assemblyAttributes}}
            {{namespaceDeclaration}}
            internal static class Program
            {
                private static void Main() { }
            }
            """;

        return CSharpCompilation.Create(
            "MetadataFixture",
            [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.ConsoleApplication));
    }

    private static void EmitEntryAssembly(CSharpCompilation compilation, Stream stream, Stream? versionResource = null)
    {
        EmitResult result = compilation.Emit(stream, win32Resources: versionResource);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
    }
}
