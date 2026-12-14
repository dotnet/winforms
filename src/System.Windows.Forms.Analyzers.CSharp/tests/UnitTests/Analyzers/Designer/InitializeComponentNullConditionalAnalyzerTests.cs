// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Windows.Forms.CSharp.Analyzers.Designer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Tests the C# WinForms Designer guardrail for null-conditional access in <c>InitializeComponent</c>.
/// </summary>
[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")]
public class InitializeComponentNullConditionalAnalyzerTests
{
    private static readonly ReferenceAssemblies s_referenceAssemblies =
        ReferenceAssemblies.Net.Net90.AddPackages([new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]);

    private const string NullConditionalMessage =
        "CodeDOM cannot represent null-conditional access in InitializeComponent; keep designer assignments explicit and move null-dependent runtime logic to the user partial";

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

    // A single null-conditional member access in InitializeComponent reports exactly one error on the
    // question-mark token, with guidance to keep assignments explicit and move the logic to user code.
    // The UI culture is scoped to invariant so the English message check does not depend on the runner.
    [Fact]
    public async Task NullConditionalMemberAccess_ReportsErrorOnQuestionToken()
    {
        using ThreadCultureChange culture = new(null, CultureInfo.InvariantCulture);
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Text = Parent{|#0:?|}.Text;
                }
            }
            """);
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3008", DiagnosticSeverity.Error)
                .WithLocation(0)
                .WithMessage(NullConditionalMessage));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Invocations, element access, chained and parenthesized receivers, and accesses nested in object
    // initializers are each reported once per null-conditional operator, on that operator's question mark.
    [Theory]
    [InlineData("Parent{|WFO3008:?|}.SuspendLayout();")]
    [InlineData("Text = Parent{|WFO3008:?|}.ToString();")]
    [InlineData("Controls.Add(Controls{|WFO3008:?|}[0]);")]
    [InlineData("Text = Parent{|WFO3008:?|}.Parent{|WFO3008:?|}.Text;")]
    [InlineData("Text = Parent{|WFO3008:?|}.Controls{|WFO3008:?|}[0]{|WFO3008:?|}.Text;")]
    [InlineData("Text = (Parent){|WFO3008:?|}.Text;")]
    [InlineData("Text = (Parent{|WFO3008:?|}.Parent){|WFO3008:?|}.Text;")]
    [InlineData("Tag = Parent{|WFO3008:?|}.Controls.Count;")]
    [InlineData("Controls.Add(new Button { Text = Parent{|WFO3008:?|}.Text });")]
    public async Task NullConditionalForms_ReportOncePerOperator(string statement)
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

    // Ordinary member, invocation and element access, including the null-forgiving operator and casts,
    // remains supported in InitializeComponent and reports nothing.
    [Theory]
    [InlineData("Text = Parent.Text;")]
    [InlineData("Parent.SuspendLayout();")]
    [InlineData("Controls.Add(Controls[0]);")]
    [InlineData("Text = this.Parent.Parent.Text;")]
    [InlineData("Text = Parent!.Text;")]
    [InlineData("Text = ((Control)this).Parent.Text;")]
    [InlineData("Controls.Add(new Button { Text = Parent.Text });")]
    public async Task OrdinaryMemberAccess_NoDiagnostic(string statement)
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

    // Null-conditional access inside lambdas, anonymous methods and local functions is not reported again;
    // only the enclosing nested function is reported.
    [Fact]
    public async Task NullConditionalInNestedFunctions_ReportsOnlyNestedFunction()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    System.Action focusParent = () {|WFO3010:=>|} Parent?.Focus();
                    System.Func<string> getParentText = () {|WFO3010:=>|} Parent?.Text;
                    System.Action suspendParent = {|WFO3010:delegate|} { Parent?.SuspendLayout(); };
                    void {|WFO3000:ResumeParent|}() => Parent?.ResumeLayout();
                }
            }
            """);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // An expression-bodied InitializeComponent reports both the expression body and the null-conditional
    // operator inside it.
    [Fact]
    public async Task ExpressionBodiedInitializeComponent_ReportsNullConditional()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent() {|WFO3000:=>|} Parent{|WFO3008:?|}.SuspendLayout();
            }
            """);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Null-conditional access in the user partial, in other Designer members such as Dispose, and in a
    // hand-written InitializeComponent outside a Designer file is valid user code; in the same compilation
    // only the access inside the Designer InitializeComponent is reported.
    [Fact]
    public async Task NullConditionalOutsideInitializeComponent_NoDiagnostic()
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
                        Text = Parent?.Text;
                    }

                    private string GetParentText() => Parent?.Controls?[0]?.Text;
                }
                """),
            new AnalyzerTestSource(
                "Form2.cs",
                """
                using System.Windows.Forms;

                namespace Test;

                class Form2 : Form
                {
                    public Form2()
                    {
                        InitializeComponent();
                    }

                    private void InitializeComponent()
                    {
                        Text = Parent?.Text;
                    }
                }
                """),
            new AnalyzerTestSource(
                "Form1.Designer.cs",
                """
                namespace Test;

                partial class Form1
                {
                    private System.ComponentModel.IContainer components;

                    protected override void Dispose(bool disposing)
                    {
                        if (disposing)
                        {
                            components?.Dispose();
                        }

                        base.Dispose(disposing);
                    }

                    private void InitializeComponent()
                    {
                        Text = Parent{|WFO3008:?|}.Text;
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
