// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.CSharp.Analyzers.Designer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Tests how the C# InitializeComponent guardrail reports null-coalescing expressions.
/// </summary>
[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")]
public class InitializeComponentNullCoalescingTests
{
    private const string NullCoalescingDiagnosticId = "WFO3007";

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

    private static readonly ReferenceAssemblies s_referenceAssemblies = ReferenceAssemblies.Net.Net90.AddPackages(
        [new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]);

    // Each operator in a chained, parenthesized, or compound-assignment null-coalescing expression is reported
    // once as an error at its own operator token, with no conditional-expression or generic control-flow report.
    [Fact]
    public async Task InitializeComponent_ChainedNullCoalescing_ReportsErrorAtEachOperator()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Tag = Tag {|#0:??|} Name {|#1:??|} Text;
                    Tag = (Tag {|#2:??|} Name) {|#3:??|} this;
                    Tag {|#4:??=|} Parent {|#5:??|} (object)Name;
                }
            }
            """);

        for (int i = 0; i < 6; i++)
        {
            testCase.ExpectedDiagnostics.Add(NullCoalescingError(i));
        }

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // A single null-coalescing operator is reported exactly once as an error at the operator, whether it works on
    // nullable value types, is nested in an argument or object initializer, or falls back to a throw expression.
    [Theory]
    [InlineData("int? index = null; TabIndex = index {|#0:??|} 0;")]
    [InlineData("int? index = null; index {|#0:??=|} TabIndex;")]
    [InlineData("Controls.Add(Parent {|#0:??|} new Button());")]
    [InlineData("Controls.Add(new Button { Text = Name {|#0:??|} string.Empty });")]
    [InlineData("Text = (Tag as string) {|#0:??|} string.Empty;")]
    [InlineData("Tag = Tag {|#0:??|} throw new System.InvalidOperationException();")]
    public async Task InitializeComponent_NullCoalescingVariant_ReportsSingleError(string statement)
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
        testCase.ExpectedDiagnostics.Add(NullCoalescingError(0));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Null-coalescing in user code (including a form's InitializeComponent declared outside a designer file), in
    // other designer-file members, and in a non-component class's InitializeComponent is ordinary runtime code and
    // must not be reported.
    [Fact]
    public async Task NullCoalescingOutsideDesignerInitializeComponent_NoDiagnostic()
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
                        Text = Name ?? string.Empty;
                        Tag ??= this;
                    }
                }
                """),
            new AnalyzerTestSource(
                "Form1.Designer.cs",
                """
                using System.ComponentModel;
                using System.Windows.Forms;

                namespace Test;

                partial class Form1
                {
                    private IContainer components;

                    protected override void Dispose(bool disposing)
                    {
                        IContainer container = components ?? new Container();
                        container.Dispose();
                        base.Dispose(disposing);
                    }

                    private void InitializeComponent()
                    {
                        components = new Container();
                        Text = "Form1";
                    }
                }
                """),
            new AnalyzerTestSource(
                "Form2.cs",
                """
                using System.Windows.Forms;

                namespace Test;

                partial class Form2 : Form
                {
                    public Form2()
                    {
                        InitializeComponent();
                    }

                    private void InitializeComponent()
                    {
                        Tag ??= Name ?? (object)this;
                    }
                }
                """),
            new AnalyzerTestSource(
                "Model.cs",
                """
                namespace Test;

                partial class Model
                {
                }
                """),
            new AnalyzerTestSource(
                "Model.Designer.cs",
                """
                namespace Test;

                partial class Model
                {
                    private object _value;

                    private void InitializeComponent()
                    {
                        _value = _value ?? new object();
                        _value ??= new object();
                    }
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    private static DiagnosticResult NullCoalescingError(int markupLocation)
        => new DiagnosticResult(NullCoalescingDiagnosticId, DiagnosticSeverity.Error).WithLocation(markupLocation);

    private static AnalyzerTestCase CreateTestCase(string designerSource)
        => new(
            s_referenceAssemblies,
            new AnalyzerTestSource("Form1.cs", MainSource),
            new AnalyzerTestSource("Form1.Designer.cs", designerSource));
}
