// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.CSharp.Analyzers.Designer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Tests the C# WinForms Designer guardrail for interpolated strings in <c>InitializeComponent</c>.
/// </summary>
[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")]
public class InitializeComponentInterpolatedStringAnalyzerTests
{
    private static readonly ReferenceAssemblies s_referenceAssemblies =
        ReferenceAssemblies.Net.Net90.AddPackages([new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]);

    private const string InterpolatedStringMessage =
        "CodeDOM cannot represent interpolated strings in InitializeComponent; use the serialized string literal or a supported resource lookup";

    private const string MainSource =
        """
        using System.Windows.Forms;

        namespace Test;

        partial class Form1 : Form
        {
            public Form1()
            {
                InitializeComponent();
            }
        }
        """;

    // A single interpolated string in InitializeComponent reports exactly one warning on its opening $" token,
    // and the message tells the user to use the serialized string literal or a resource lookup instead.
    [Fact]
    public async Task InterpolatedString_ReportsLiteralGuidanceOnOpeningToken()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Text = {|#0:$"|}Name: {Name}";
                }
            }
            """);
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3009", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithMessage(InterpolatedStringMessage));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Every C# interpolated string form is reported once on its own opening token, whether it is verbatim,
    // raw, uses escaped braces or quotes, alignment and format clauses, has no holes, is a compile-time
    // constant, converts to FormattableString or sits inside an object initializer. Plain string literals
    // inside interpolation holes do not add reports, and each of two concatenated strings is reported.
    [Theory]
    [InlineData("""Text = {|WFO3009:$"|}plain";""")]
    [InlineData("""Text = {|WFO3009:$@"|}C:\{Name}";""")]
    [InlineData("""Text = {|WFO3009:@$"|}C:\{Name}";""")]
    [InlineData("""Text = {|WFO3009:$@"|}say ""hi"" {Name}";""")]
    [InlineData("""Text = {|WFO3009:$"|}{{literal}} \"{Name}\"";""")]
    [InlineData("""Text = {|WFO3009:$"|}{Controls.Count,5:D3}";""")]
    [InlineData(""""Text = {|WFO3009:$"""|}{Name}""";"""")]
    [InlineData("""Text = {|WFO3009:$"|}{string.Concat("a", "b")}";""")]
    [InlineData("""Text = {|WFO3009:$"|}{Name}" + {|WFO3009:$"|}{Controls.Count}";""")]
    [InlineData("""const string prefix = "A"; const string text = {|WFO3009:$"|}{prefix}B"; Text = text;""")]
    [InlineData("""System.FormattableString formattable = {|WFO3009:$"|}{Name}"; Text = formattable.Format;""")]
    [InlineData("""Controls.Add(new Button { Text = {|WFO3009:$"|}{Name}" });""")]
    public async Task InterpolatedStringForms_ReportOncePerString(string statement)
    {
        AnalyzerTestCase testCase = CreateTestCase(
            $$"""
            using System.Windows.Forms;

            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    {{statement}}
                }
            }
            """);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // A multi-dollar raw interpolated string is reported once on its whole $$""" opening token, and a
    // multi-line raw interpolated string is reported once where its opening token starts. Markup is disabled
    // because the test markup syntax treats $$ as a caret marker, so the locations are asserted explicitly.
    [Fact]
    public async Task RawInterpolatedStrings_ReportOnOpeningToken()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """"
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Text = $$"""{Name} {{Text}}""";
                    Name = $"""
                        {Text}
                        """;
                }
            }
            """");
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3009", DiagnosticSeverity.Warning)
                .WithSpan("/0/Form1.Designer.cs", 7, 16, 7, 21)
                .WithMessage(InterpolatedStringMessage));
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3009", DiagnosticSeverity.Warning)
                .WithLocation("/0/Form1.Designer.cs", 8, 16)
                .WithMessage(InterpolatedStringMessage));

        CSharpAnalyzerTest<InitializeComponentAnalyzer, DefaultVerifier> test = AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase);
        test.TestState.MarkupHandling = MarkupMode.None;

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    // An interpolated string nested inside another interpolation hole is a separate unsupported expression,
    // so the outer and inner strings each produce exactly one warning on their own opening token.
    [Fact]
    public async Task NestedInterpolatedString_ReportsOuterAndInnerOnce()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Text = {|#0:$"|}outer {{|#1:$"|}inner {Name}"}";
                }
            }
            """);
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3009", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithMessage(InterpolatedStringMessage));
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3009", DiagnosticSeverity.Warning)
                .WithLocation(1)
                .WithMessage(InterpolatedStringMessage));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Ordinary string literals remain valid in InitializeComponent, including literals that contain braces
    // or $" text, verbatim and raw literals, concatenation and string.Format calls.
    [Theory]
    [InlineData("""Text = "Name: {Name}";""")]
    [InlineData("""Text = @"C:\{Name}";""")]
    [InlineData(""""Text = """{Name}""";"""")]
    [InlineData("""Text = "$\"{Name}\"";""")]
    [InlineData("""Text = "Name: " + Name;""")]
    [InlineData("""Text = string.Format("{0}: {1}", Name, Controls.Count);""")]
    public async Task PlainStringLiteral_NoDiagnostic(string statement)
    {
        AnalyzerTestCase testCase = CreateTestCase(
            $$"""
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    {{statement}}
                }
            }
            """);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // An interpolated string inside a local function body is not reported again: only the local function
    // itself is reported, so the string does not produce a misleading second report.
    [Fact]
    public async Task InterpolatedStringInsideLocalFunction_ReportsOnlyLocalFunction()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    void {|WFO3000:Configure|}() { Text = $"{Name}"; }
                }
            }
            """);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Interpolated strings are reported only in the Designer InitializeComponent. User code, the Designer
    // Dispose method, a non-component type in a .Designer.cs file and an InitializeComponent declared in a
    // user code file remain valid, while the interpolated strings in the Designer InitializeComponent of a
    // form and of a non-control component in the same compilation are each reported once.
    [Fact]
    public async Task InterpolatedString_ReportsOnlyInDesignerInitializeComponent()
    {
        AnalyzerTestCase testCase = new(
            s_referenceAssemblies,
            new AnalyzerTestSource("Form1.cs",
                """
                using System.Windows.Forms;

                namespace Test;

                partial class Form1 : Form
                {
                    public Form1()
                    {
                        InitializeComponent();
                        Text = $"{Name} (user)";
                    }

                    private string BuildCaption() => $"{Name}: {Controls.Count}";
                }
                """),
            new AnalyzerTestSource("Form1.Designer.cs",
                """
                namespace Test;

                partial class Form1
                {
                    protected override void Dispose(bool disposing)
                    {
                        Text = $"Disposing {Name}";
                        base.Dispose(disposing);
                    }

                    private void InitializeComponent()
                    {
                        Text = BuildCaption();
                        Name = {|WFO3009:$"|}Form{Controls.Count}";
                    }
                }
                """),
            new AnalyzerTestSource("Model.cs",
                """
                namespace Test;

                partial class Model
                {
                    public string Value { get; set; }
                }
                """),
            new AnalyzerTestSource("Model.Designer.cs",
                """
                namespace Test;

                partial class Model
                {
                    private void InitializeComponent()
                    {
                        Value = $"{Value}!";
                    }
                }
                """),
            new AnalyzerTestSource("Widget.cs",
                """
                namespace Test;

                partial class Widget : System.ComponentModel.Component
                {
                    private string Value { get; set; }

                    private void InitializeComponent()
                    {
                        Value = $"{Site}";
                    }
                }
                """),
            new AnalyzerTestSource("Worker.cs",
                """
                namespace Test;

                partial class Worker : System.ComponentModel.Component
                {
                    private string Value { get; set; }
                }
                """),
            new AnalyzerTestSource("Worker.Designer.cs",
                """
                namespace Test;

                partial class Worker
                {
                    private void InitializeComponent()
                    {
                        Value = {|WFO3009:$"|}{Site}";
                    }
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    private static AnalyzerTestCase CreateTestCase(string designerSource)
        => new(
            s_referenceAssemblies,
            new AnalyzerTestSource("Form1.cs", MainSource),
            new AnalyzerTestSource("Form1.Designer.cs", designerSource));
}
