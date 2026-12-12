// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Windows.Forms.CSharp.Analyzers.Designer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Tests the C# WinForms Designer guardrail for conditional expressions in <c>InitializeComponent</c>.
/// </summary>
[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")]
public class InitializeComponentConditionalExpressionAnalyzerTests
{
    private static readonly ReferenceAssemblies s_referenceAssemblies =
        ReferenceAssemblies.Net.Net90.AddPackages([new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]);

    private const string ConditionalExpressionMessage =
        "CodeDOM cannot represent conditional expressions in InitializeComponent; serialize a fixed value and move runtime-only choices to the user partial";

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

    // The analyzer publishes the conditional expression rule as an enabled-by-default Designer error
    // whose title and documentation link point users at the supported fixed-value pattern.
    [Fact]
    public void Descriptor_IsEnabledDesignerError()
    {
        DiagnosticDescriptor descriptor = Assert.Single(
            new InitializeComponentAnalyzer().SupportedDiagnostics,
            static item => item.Id == "WFO3006");

        Assert.Equal(DiagnosticSeverity.Error, descriptor.DefaultSeverity);
        Assert.True(descriptor.IsEnabledByDefault);
        Assert.Equal("WinForms Designer", descriptor.Category);
        Assert.Equal(
            "Avoid conditional expressions in InitializeComponent",
            descriptor.Title.ToString(CultureInfo.InvariantCulture));
        Assert.Equal("https://aka.ms/winforms-warnings/wfo3006", descriptor.HelpLinkUri);
    }

    // A single ternary in InitializeComponent reports exactly one error on its question token, and the
    // message tells the user to serialize a fixed value and move the runtime choice to the user partial.
    [Fact]
    public async Task ConditionalExpression_ReportsFixedValueGuidanceOnQuestionToken()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Text = DesignMode {|#0:?|} "Design" : "Runtime";
                }
            }
            """);
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3006", DiagnosticSeverity.Error)
                .WithLocation(0)
                .WithMessage(ConditionalExpressionMessage));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Ternaries are reported wherever they appear in InitializeComponent statements (local initializers,
    // arguments and object initializers), and nested, chained or sibling ternaries report once each.
    // A constant condition is still reported because CodeDOM cannot represent the syntax.
    [Theory]
    [InlineData("int count = DesignMode {|WFO3006:?|} 0 : Controls.Count;")]
    [InlineData("Controls.Add(DesignMode {|WFO3006:?|} new Button() : new Button());")]
    [InlineData("Controls.Add(new Button { Visible = DesignMode {|WFO3006:?|} false : true });")]
    [InlineData("Width = DesignMode {|WFO3006:?|} (Enabled {|WFO3006:?|} 1 : 2) : 3;")]
    [InlineData("Width = DesignMode {|WFO3006:?|} 1 : Enabled {|WFO3006:?|} 2 : 3;")]
    [InlineData("Width = (DesignMode {|WFO3006:?|} 1 : 2) + (Enabled {|WFO3006:?|} 3 : 4);")]
    [InlineData("Width = true {|WFO3006:?|} 1 : 2;")]
    public async Task ConditionalExpression_ReportsOncePerExpression(string statement)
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

    // The fixed-value rewrites recommended by the diagnostic are ordinary explicit assignments of
    // constants and must not be reported.
    [Theory]
    [InlineData("int count = 0;")]
    [InlineData("const int count = 3;")]
    [InlineData("Text = \"Runtime\";")]
    [InlineData("Visible = true;")]
    [InlineData("Controls.Add(new Button { Visible = false });")]
    public async Task ExplicitConstantAssignment_NoDiagnostic(string statement)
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

    // A ternary inside a lambda, anonymous method or local function is not reported separately: only
    // the enclosing nested function is reported. A ternary outside the nested function is still reported.
    [Theory]
    [InlineData("System.EventHandler handler = (_, _) {|WFO3010:=>|} Text = DesignMode ? \"a\" : \"b\";")]
    [InlineData("System.Func<bool, int> pick = value {|WFO3010:=>|} value ? 1 : 2;")]
    [InlineData("System.EventHandler handler = {|WFO3010:delegate|} { Text = DesignMode ? \"a\" : \"b\"; };")]
    [InlineData("int {|WFO3000:Pick|}(bool value) => value ? 1 : 2;")]
    [InlineData("System.EventHandler handler = DesignMode {|WFO3006:?|} null : (_, _) {|WFO3010:=>|} Text = Enabled ? \"a\" : \"b\";")]
    public async Task ConditionalExpressionInNestedFunction_ReportsOnlyNestedFunction(string statement)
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

    // Runtime choices belong in the user partial and Dispose, so ternaries there are not reported.
    [Fact]
    public async Task ConditionalExpressionOutsideInitializeComponent_NoDiagnostic()
    {
        AnalyzerTestCase testCase = new(
            s_referenceAssemblies,
            new AnalyzerTestSource(
                "Form1.cs",
                """
                using System.Windows.Forms;

                namespace Test;

                partial class Form1 : Form
                {
                    public Form1()
                    {
                        InitializeComponent();
                        Text = DesignMode ? "Design" : "Runtime";
                    }
                }
                """),
            new AnalyzerTestSource(
                "Form1.Designer.cs",
                """
                namespace Test;

                partial class Form1
                {
                    protected override void Dispose(bool disposing)
                    {
                        base.Dispose(disposing ? true : false);
                    }

                    private void InitializeComponent()
                    {
                        Text = "Runtime";
                    }
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Other question-mark operators and if statements have their own diagnostics and are not reported
    // as conditional expressions; nullable type syntax is not reported at all.
    [Theory]
    [InlineData("object value = Tag {|WFO3007:??|} this;")]
    [InlineData("Control control = Parent{|WFO3008:?|}.Parent;")]
    [InlineData("{|WFO3000:if|} (DesignMode) Text = \"Design\"; else Text = \"Runtime\";")]
    [InlineData("int? count = null;")]
    public async Task OtherConditionalConstructs_DoNotReportConditionalExpression(string statement)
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

    private static AnalyzerTestCase CreateTestCase(string designerSource)
        => new(
            s_referenceAssemblies,
            new AnalyzerTestSource("Form1.cs", MainSource),
            new AnalyzerTestSource("Form1.Designer.cs", designerSource));
}
