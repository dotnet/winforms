// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Immutable;
using System.Text;
using System.Windows.Forms.Analyzers.Diagnostics;
using System.Windows.Forms.CSharp.Generators.ApplicationConfiguration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

public partial class ApplicationConfigurationGeneratorTests
{
    // A null value means the MSBuild property is not defined at all.
    [Theory]
    [InlineData("false", null, false, false)]
    [InlineData("FALSE", "TRUE", false, true)]
    [InlineData("True", "false", true, false)]
    [InlineData(null, "true", true, true)]
    [InlineData("true", "", true, false)]
    [InlineData("", "", true, false)]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_honors_boolean_properties(
        string? visualStyles,
        string? compatibleTextRendering,
        bool expectEnableVisualStyles,
        bool expectCompatibleTextRendering)
    {
        // Scenario: the visual-style and text-rendering MSBuild properties are parsed case-insensitively.
        // An explicit "false" for visual styles removes the EnableVisualStyles call, the text-rendering value
        // flows into the SetCompatibleTextRenderingDefault argument, and absent or empty values fall back to
        // the defaults (visual styles on, compatible text rendering off). The generated bootstrap must also
        // compile against the real Windows Forms reference assemblies.
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        ImmutableArray<MetadataReference> references = await ReferenceAssemblies.Net.Net90
            .AddPackages([new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")])
            .ResolveAsync(LanguageNames.CSharp, cancellationToken);

        CSharpCompilation compilation = CSharpCompilation.Create(
            "MyProject",
            [CSharpSyntaxTree.ParseText(SourceCompilable, cancellationToken: cancellationToken)],
            references,
            new CSharpCompilationOptions(OutputKind.WindowsApplication));

        CompilerAnalyzerConfigOptionsProvider optionsProvider = new(
            ImmutableDictionary<object, AnalyzerConfigOptions>.Empty,
            new CompilerAnalyzerConfigOptions(BuildBuildProperties(visualStyles, compatibleTextRendering)));

        GeneratorDriver driver = CSharpGeneratorDriver
            .Create([new ApplicationConfigurationGenerator().AsSourceGenerator()], optionsProvider: optionsProvider)
            .RunGeneratorsAndUpdateCompilation(
                compilation,
                out Compilation outputCompilation,
                out ImmutableArray<Diagnostic> generatorDiagnostics,
                cancellationToken);

        Assert.Empty(generatorDiagnostics);

        GeneratedSourceResult generated = Assert.Single(Assert.Single(driver.GetRunResult().Results).GeneratedSources);
        Assert.Equal("ApplicationConfiguration.g.cs", generated.HintName);

        List<string> expectedCalls = [];
        if (expectEnableVisualStyles)
        {
            expectedCalls.Add("global::System.Windows.Forms.Application.EnableVisualStyles()");
        }

        expectedCalls.Add(
            $"global::System.Windows.Forms.Application.SetCompatibleTextRenderingDefault({(expectCompatibleTextRendering ? "true" : "false")})");

        // Only the calls controlled by these two properties are compared, in the order they are emitted.
        MethodDeclarationSyntax initialize = generated.SyntaxTree.GetRoot(cancellationToken)
            .DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .Single(method => method.Identifier.ValueText == "Initialize");

        InvocationExpressionSyntax[] inScopeInvocations = [.. initialize.Body!.Statements
            .OfType<ExpressionStatementSyntax>()
            .Select(statement => statement.Expression)
            .OfType<InvocationExpressionSyntax>()
            .Where(invocation => invocation.Expression is MemberAccessExpressionSyntax
            {
                Name.Identifier.ValueText: "EnableVisualStyles" or "SetCompatibleTextRenderingDefault"
            })];

        Assert.Equal(expectedCalls, inScopeInvocations.Select(invocation => invocation.ToString()));

        // The user's ApplicationConfiguration.Initialize() call and the compared generated calls must compile
        // against the real Windows Forms reference assemblies.
        SyntaxTree userTree = Assert.Single(compilation.SyntaxTrees);
        Assert.Empty(outputCompilation.GetSemanticModel(userTree).GetDiagnostics(cancellationToken: cancellationToken)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        SemanticModel generatedModel = outputCompilation.GetSemanticModel(generated.SyntaxTree);
        foreach (InvocationExpressionSyntax invocation in inScopeInvocations)
        {
            Assert.Empty(generatedModel.GetDiagnostics(invocation.Span, cancellationToken)
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        }

        // The <code> documentation block of Initialize() mirrors the compared calls in the same order.
        string documentation = initialize.GetLeadingTrivia().ToString();
        int codeStart = documentation.IndexOf("<code>", StringComparison.Ordinal);
        int codeEnd = documentation.IndexOf("</code>", StringComparison.Ordinal);
        Assert.True(codeStart >= 0 && codeEnd > codeStart, "Initialize() documentation must contain a <code> block.");

        string[] documentedCalls = [.. documentation[(codeStart + "<code>".Length)..codeEnd]
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Contains("EnableVisualStyles") || line.Contains("SetCompatibleTextRenderingDefault"))];

        Assert.Equal(expectedCalls.Select(call => $"///  {call};"), documentedCalls);

        // The opposite setting must not appear anywhere in the generated file.
        string generatedText = generated.SourceText.ToString();
        if (!expectEnableVisualStyles)
        {
            Assert.DoesNotContain("EnableVisualStyles", generatedText);
        }

        Assert.DoesNotContain(
            $"SetCompatibleTextRenderingDefault({(expectCompatibleTextRendering ? "false" : "true")})",
            generatedText);
    }

    [Theory]
    [InlineData("yes", null, "ApplicationVisualStyles", "yes")]
    [InlineData("1", "true", "ApplicationVisualStyles", "1")]
    [InlineData("enabled", "false", "ApplicationVisualStyles", "enabled")]
    [InlineData(null, "no", "ApplicationUseCompatibleTextRendering", "no")]
    [InlineData("true", "0", "ApplicationUseCompatibleTextRendering", "0")]
    [InlineData("false", "truee", "ApplicationUseCompatibleTextRendering", "truee")]
    [InlineData("off", "on", "ApplicationVisualStyles", "off")]
    public async Task CS_ApplicationConfigurationGenerator_GenerateInitialize_fails_if_boolean_property_invalid(
        string? visualStyles,
        string? compatibleTextRendering,
        string expectedPropertyName,
        string expectedValue)
    {
        // Scenario: a value that is not a recognized boolean must report a single WFO0002 error naming the
        // offending property and value, and must not emit a bootstrap that silently uses a different setting.
        // When both properties are invalid, only the visual-style property is reported because it is read first.
        var test = new Verifiers.CSharpIncrementalSourceGeneratorVerifier<ApplicationConfigurationGenerator>.Test
        {
            TestState =
            {
                OutputKind = OutputKind.WindowsApplication,
                Sources = { SourceCompilationFailed },
                AnalyzerConfigFiles =
                {
                    ("/.globalconfig", BuildGlobalConfig(visualStyles, compatibleTextRendering)),
                },
                ExpectedDiagnostics =
                {
                    DiagnosticResult.CompilerError(DiagnosticIDs.PropertyCantBeSetToValue)
                        .WithArguments(expectedPropertyName, expectedValue),
                },
            },
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    private static string BuildGlobalConfig(string? visualStyles, string? compatibleTextRendering)
    {
        StringBuilder config = new("is_global = true\r\n");

        if (visualStyles is not null)
        {
            config.Append($"build_property.ApplicationVisualStyles = {visualStyles}\r\n");
        }

        if (compatibleTextRendering is not null)
        {
            config.Append($"build_property.ApplicationUseCompatibleTextRendering = {compatibleTextRendering}\r\n");
        }

        return config.ToString();
    }

    private static ImmutableDictionary<string, string> BuildBuildProperties(string? visualStyles, string? compatibleTextRendering)
    {
        ImmutableDictionary<string, string>.Builder properties = ImmutableDictionary.CreateBuilder<string, string>(AnalyzerConfigOptions.KeyComparer);

        if (visualStyles is not null)
        {
            properties.Add("build_property.ApplicationVisualStyles", visualStyles);
        }

        if (compatibleTextRendering is not null)
        {
            properties.Add("build_property.ApplicationUseCompatibleTextRendering", compatibleTextRendering);
        }

        return properties.ToImmutable();
    }
}
