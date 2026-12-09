// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;
using System.Windows.Forms.Analyzers.Diagnostics;
using System.Windows.Forms.CSharp.Generators.ApplicationConfiguration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using static System.Windows.Forms.Analyzers.ApplicationConfig;

namespace System.Windows.Forms.Analyzers.Tests;

[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests hit OutOfMemoryException on x86 due to memory-mapped NuGet package extraction")]
public partial class ApplicationConfigurationGeneratorTests
{
    private const string SourceCompilable = """
        namespace MyProject
        {
            class Program
            {
                static void Main()
                {
                     ApplicationConfiguration.Initialize();
                }
            }
        }

        """;

    private const string SourceCompilationFailed = """
        namespace MyProject
        {
            class Program
            {
                static void Main()
                {
                     {|CS0103:ApplicationConfiguration|}.Initialize();
                }
            }
        }

        """;

    public static TheoryData<OutputKind> UnsupportedProjectTypes_TestData()
    {
        TheoryData<OutputKind> testData = new();

        foreach (OutputKind projectType in Enum.GetValues(typeof(OutputKind)))
        {
            if (projectType is not OutputKind.ConsoleApplication
                and not OutputKind.WindowsApplication)
            {
                testData.Add(projectType);
            }
        }

        return testData;
    }

    public static TheoryData<OutputKind, bool> UnsupportedProjectTypesWithConfigValidity_TestData()
    {
        TheoryData<OutputKind, bool> testData = new();

        foreach (OutputKind projectType in Enum.GetValues<OutputKind>())
        {
            if (projectType is OutputKind.ConsoleApplication or OutputKind.WindowsApplication)
            {
                continue;
            }

            testData.Add(projectType, false);
            testData.Add(projectType, true);
        }

        return testData;
    }

    [Theory]
    [MemberData(nameof(UnsupportedProjectTypes_TestData))]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_fails_if_project_type_unsupported(OutputKind projectType)
    {
        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = projectType,
                Sources = { SourceCompilationFailed },
                ExpectedDiagnostics =
                {
                    DiagnosticResult.CompilerError(DiagnosticIDs.UnsupportedProjectType).WithArguments("WindowsApplication"),
                }
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // A library or other non-application project that never calls ApplicationConfiguration.Initialize()
    // (only a similarly named user method) must not receive the unsupported project type error or any generated source,
    // and an invalid application setting must not produce a configuration error either.
    [Theory]
    [MemberData(nameof(UnsupportedProjectTypesWithConfigValidity_TestData))]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_no_diagnostic_if_project_type_unsupported_without_call(OutputKind projectType, bool invalidConfig)
    {
        const string source = """
            namespace MyProject
            {
                static class Configuration
                {
                    public static void Initialize() { }
                }

                class Program
                {
                    static void Main()
                    {
                         Configuration.Initialize();
                    }
                }
            }

            """;

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = projectType,
                Sources = { source },
            },
        };

        if (invalidConfig)
        {
            test.TestState.AnalyzerConfigFiles.Add(
                ("/.globalconfig",
                $"""
                is_global = true

                build_property.{PropertyNameCSharp.EnableVisualStyles} = maybe
                """));
        }

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // Several ApplicationConfiguration.Initialize() calls in an unsupported project type produce exactly one
    // unsupported project type error and still no generated bootstrap, so every call remains unresolved.
    [Theory]
    [MemberData(nameof(UnsupportedProjectTypes_TestData))]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_reports_single_diagnostic_for_multiple_calls_if_project_type_unsupported(OutputKind projectType)
    {
        const string source = """
            namespace MyProject
            {
                class Program
                {
                    static void Main()
                    {
                         {|CS0103:ApplicationConfiguration|}.Initialize();
                    }

                    static void Restart()
                    {
                         {|CS0103:ApplicationConfiguration|}.Initialize();
                    }
                }
            }

            """;

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = projectType,
                Sources = { source },
                ExpectedDiagnostics =
                {
                    DiagnosticResult.CompilerError(DiagnosticIDs.UnsupportedProjectType).WithArguments("WindowsApplication"),
                }
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // When the project configuration itself is invalid, the generator reports the configuration error instead of
    // the unsupported project type error, and still produces no generated bootstrap.
    [Theory]
    [MemberData(nameof(UnsupportedProjectTypes_TestData))]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_reports_config_diagnostic_before_project_type_if_unsupported(OutputKind projectType)
    {
        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = projectType,
                Sources = { SourceCompilationFailed },
                AnalyzerConfigFiles =
                {
                    ("/.globalconfig",
                    $"""
                    is_global = true

                    build_property.{PropertyNameCSharp.EnableVisualStyles} = maybe
                    """),
                },
                ExpectedDiagnostics =
                {
                    DiagnosticResult.CompilerError(DiagnosticIDs.PropertyCantBeSetToValue)
                        .WithArguments(PropertyNameCSharp.EnableVisualStyles, "maybe"),
                }
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(OutputKind.ConsoleApplication)]
    [InlineData(OutputKind.WindowsApplication)]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_pass_if_supported_project_type(OutputKind projectType)
    {
        SourceText generatedCode = await LoadFileContentAsync("GenerateInitialize_default_boilerplate");

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = projectType,
                Sources = { SourceCompilable },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", generatedCode),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_default_boilerplate()
    {
        SourceText generatedCode = await LoadFileContentAsync("GenerateInitialize_default_boilerplate");

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { SourceCompilable },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", generatedCode),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_user_settings_boilerplate()
    {
        SourceText generatedCode = await LoadFileContentAsync("GenerateInitialize_user_settings_boilerplate");

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { SourceCompilable },
                AnalyzerConfigFiles =
                {
                    ("/.globalconfig",
                    $"""
                    is_global = true

                    build_property.{PropertyNameCSharp.DefaultFont} = Microsoft Sans Serif, 8.25px
                    build_property.{PropertyNameCSharp.EnableVisualStyles} =
                    build_property.{PropertyNameCSharp.HighDpiMode} = {HighDpiMode.DpiUnawareGdiScaled}
                    build_property.{PropertyNameCSharp.UseCompatibleTextRendering} = true
                    """),
                },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", generatedCode),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // Top-level statements calling ApplicationConfiguration.Initialize() get the expected default bootstrap
    // for both supported application output kinds (Exe projects can stay ConsoleApplication).
    [Theory]
    [InlineData(OutputKind.ConsoleApplication)]
    [InlineData(OutputKind.WindowsApplication)]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_default_top_level(OutputKind projectType)
    {
        const string source =
            """
            ApplicationConfiguration.Initialize();
            """;

        SourceText generatedCode = await LoadFileContentAsync("GenerateInitialize_default_top_level");

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = projectType,
                Sources = { source },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", generatedCode),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_user_settings_top_level()
    {
        const string source =
            """
            ApplicationConfiguration.Initialize();
            """;

        SourceText generatedCode = await LoadFileContentAsync("GenerateInitialize_user_top_level");

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { source },
                AnalyzerConfigFiles =
                {
                    ("/.globalconfig",
                    $"""
                    is_global = true

                    build_property.{PropertyNameCSharp.DefaultFont} = Microsoft Sans Serif, 8.25px
                    build_property.{PropertyNameCSharp.EnableVisualStyles} =
                    build_property.{PropertyNameCSharp.HighDpiMode} = {HighDpiMode.DpiUnawareGdiScaled}
                    build_property.{PropertyNameCSharp.UseCompatibleTextRendering} = true
                    """),
                },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", generatedCode),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // Several Initialize calls in one file and in another file of the same namespace must still produce
    // exactly one ApplicationConfiguration.g.cs, so the partial class is never emitted twice.
    [Fact]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_multiple_calls_generate_single_source()
    {
        const string program = """
            namespace MyProject
            {
                class Program
                {
                    static void Main()
                    {
                        ApplicationConfiguration.Initialize();
                        ApplicationConfiguration.Initialize();
                    }
                }
            }

            """;

        const string helper = """
            namespace MyProject
            {
                class Startup
                {
                    static void Configure() => ApplicationConfiguration.Initialize();
                }
            }

            """;

        SourceText generatedCode = await LoadFileContentAsync("GenerateInitialize_default_boilerplate");

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { program, helper },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", generatedCode),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // A qualified call through a namespace alias is recognized, and the class is emitted into the caller's
    // declared namespace rather than one derived from the call's qualifier.
    [Fact]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_qualified_call_uses_caller_namespace()
    {
        const string source = """
            using ProjectAlias = MyProject;

            namespace MyProject
            {
                class Program
                {
                    static void Main()
                    {
                        ProjectAlias.ApplicationConfiguration.Initialize();
                    }
                }
            }

            """;

        SourceText generatedCode = await LoadFileContentAsync("GenerateInitialize_default_boilerplate");

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { source },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", generatedCode),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // A dotted block namespace is emitted verbatim as the generated namespace, so the call compiles.
    [Fact]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_dotted_namespace()
    {
        const string source = """
            namespace Contoso.Desktop.App
            {
                class Program
                {
                    static void Main()
                    {
                        ApplicationConfiguration.Initialize();
                    }
                }
            }

            """;

        SourceText template = await LoadFileContentAsync("GenerateInitialize_default_boilerplate");
        string expected = template.ToString().Replace("namespace MyProject", "namespace Contoso.Desktop.App");
        Assert.Contains("namespace Contoso.Desktop.App", expected);

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { source },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", SourceText.From(expected, Encoding.UTF8)),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // Characterizes current behavior: the generator only reads block namespaces, so a call inside a file-scoped
    // namespace produces the global-namespace class, which the call still binds to through normal name lookup.
    // User settings appear only in the bootstrap statements. Update the expected file if the generator starts
    // honoring file-scoped namespaces.
    [Fact]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_user_settings_file_scoped_namespace()
    {
        const string source = """
            namespace MyProject;

            class Program
            {
                static void Main()
                {
                    ApplicationConfiguration.Initialize();
                }
            }

            """;

        SourceText generatedCode = await LoadFileContentAsync("GenerateInitialize_user_file_scoped");

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { source },
                AnalyzerConfigFiles =
                {
                    ("/.globalconfig",
                    $"""
                    is_global = true

                    build_property.{PropertyNameCSharp.DefaultFont} = Microsoft Sans Serif, 8.25px
                    build_property.{PropertyNameCSharp.UseCompatibleTextRendering} = true
                    """),
                },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", generatedCode),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // When calls appear in several namespaces, the first source file containing a call decides the generated
    // namespace (not alphabetical order) and only one class is emitted; other callers reach it through a
    // qualified name. A leading file without a call does not affect the result.
    [Fact]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_calls_in_multiple_namespaces_use_first_calling_file()
    {
        const string noCall = """
            namespace Other
            {
                class Utility
                {
                }
            }

            """;

        const string first = """
            namespace Zeta
            {
                class Program
                {
                    static void Main()
                    {
                        ApplicationConfiguration.Initialize();
                    }
                }
            }

            """;

        const string second = """
            namespace Alpha
            {
                class Startup
                {
                    static void Configure() => Zeta.ApplicationConfiguration.Initialize();
                }
            }

            """;

        SourceText template = await LoadFileContentAsync("GenerateInitialize_default_boilerplate");
        string expected = template.ToString().Replace("namespace MyProject", "namespace Zeta");
        Assert.Contains("namespace Zeta", expected);

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { noCall, first, second },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", SourceText.From(expected, Encoding.UTF8)),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // When the top-level program is the first caller, the class is emitted in the global namespace and a
    // namespaced caller in another file still binds to that single class.
    [Fact]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_top_level_first_with_namespaced_caller()
    {
        const string program = """
            ApplicationConfiguration.Initialize();

            """;

        const string helper = """
            namespace MyProject
            {
                class Startup
                {
                    static void Configure() => ApplicationConfiguration.Initialize();
                }
            }

            """;

        SourceText generatedCode = await LoadFileContentAsync("GenerateInitialize_default_top_level");

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { program, helper },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", generatedCode),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // A malformed default font descriptor must surface as a WFO0002 error from the generator, and no
    // ApplicationConfiguration source is produced, so the user's Initialize() call does not bind.
    [Theory]
    [InlineData("Arial, 10, style=RandomEnum")]
    [InlineData("Arial, 11 em")]
    [InlineData("Arial, 10, style=56")]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_invalid_default_font_reports_diagnostic(string font)
    {
        string reason = Assert.ThrowsAny<ArgumentException>(() => ProjectFileReader.FontConverter.ConvertFrom(font)).Message;

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { SourceCompilationFailed },
                AnalyzerConfigFiles =
                {
                    ("/.globalconfig",
                    $"""
                    is_global = true

                    build_property.{PropertyNameCSharp.DefaultFont} = {font}
                    """),
                },
                ExpectedDiagnostics =
                {
                    DiagnosticResult.CompilerError(DiagnosticIDs.PropertyCantBeSetToValue)
                        .WithArguments(PropertyNameCSharp.DefaultFont, font, reason),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // The configured font name, size, unit and style flow into the generated Font construction. Quotes, backslashes
    // and other punctuation are stripped from the family name so it stays a valid string literal, the size is emitted
    // as invariant text even when the build runs under a comma-decimal culture, and the family name is not checked
    // against installed fonts.
    [Fact]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_default_font_is_escaped_and_culture_invariant()
    {
        const string fontExpression =
            "new global::System.Drawing.Font(new global::System.Drawing.FontFamily(\"CFontsNo Such Family 0\"), 8.25f, " +
            "(global::System.Drawing.FontStyle)5, (global::System.Drawing.GraphicsUnit)6)";

        string generatedCode = $$"""
            // <auto-generated />

            using System.Drawing;
            using System.Runtime.CompilerServices;
            using System.Windows.Forms;

            namespace MyProject
            {
                /// <summary>
                ///  Bootstrap the application configuration.
                /// </summary>
                [CompilerGenerated]
                internal static partial class ApplicationConfiguration
                {
                    /// <summary>
                    ///  Bootstrap the application as follows:
                    ///  <code>
                    ///  global::System.Windows.Forms.Application.EnableVisualStyles();
                    ///  global::System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
                    ///  global::System.Windows.Forms.Application.SetHighDpiMode(HighDpiMode.SystemAware);
                    ///  global::System.Windows.Forms.Application.SetDefaultFont({{fontExpression}});
                    /// </code>
                    /// </summary>
                    public static void Initialize()
                    {
                        global::System.Windows.Forms.Application.EnableVisualStyles();
                        global::System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
                        global::System.Windows.Forms.Application.{|CS0117:SetHighDpiMode|}({|CS0103:HighDpiMode|}.SystemAware);
                        global::System.Windows.Forms.Application.{|CS0117:SetDefaultFont|}({{fontExpression}});
                    }
                }
            }

            """;

        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { SourceCompilable },
                AnalyzerConfigFiles =
                {
                    ("/.globalconfig",
                    $"""
                    is_global = true

                    build_property.{PropertyNameCSharp.DefaultFont} = C:\Fonts\"No Such Family" {"{0}"}, 8.25mm, style=Bold, Underline
                    """),
                },
                GeneratedSources =
                {
                    (typeof(ApplicationConfigurationGenerator), "ApplicationConfiguration.g.cs", SourceText.From(generatedCode, Encoding.UTF8)),
                },
            },
        };

        using (new ThreadCultureChange("de-DE"))
        {
            await test.RunAsync(TestContext.Current.CancellationToken);
        }
    }

    private async Task<SourceText> LoadFileContentAsync(string testName)
    {
        string input = await TestFileLoader.GetGeneratorTestCodeAsync($"{GetType().Name}.{testName}.cs").ConfigureAwait(false);
        return SourceText.From(input, Encoding.UTF8);
    }
}
