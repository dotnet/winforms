// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.CSharp.Analyzers.Designer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Tests the C# WinForms Designer guardrail for <see langword="nameof"/> expressions in <c>InitializeComponent</c>.
/// </summary>
[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")]
public class InitializeComponentNameOfAnalyzerTests
{
    private static readonly ReferenceAssemblies s_referenceAssemblies =
        ReferenceAssemblies.Net.Net90.AddPackages([new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]);

    private const string NameOfMessage =
        "CodeDOM cannot represent nameof in InitializeComponent; replace it with the serialized string literal";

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

    // A single nameof operation in InitializeComponent reports exactly one warning on the nameof keyword,
    // and the message tells the user to replace it with the serialized string literal.
    [Fact]
    public async Task NameOf_ReportsLiteralGuidanceOnKeyword()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Text = {|#0:nameof|}(Text);
                }
            }
            """);
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3005", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithMessage(NameOfMessage));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Every supported nameof operand shape is reported on its own nameof keyword, once per operation,
    // including constant locals and nameof nested inside other initializer expressions.
    [Theory]
    [InlineData("Text = {|WFO3005:nameof|}(Controls.Count);")]
    [InlineData("Text = {|WFO3005:nameof|}(System.Windows.Forms.Button);")]
    [InlineData("Text = {|WFO3005:nameof|}(System.Collections.Generic.List<int>);")]
    [InlineData("Text = {|WFO3005:nameof|}(InitializeComponent);")]
    [InlineData("const string name = {|WFO3005:nameof|}(Text);")]
    [InlineData("Text = {|WFO3005:nameof|}(Form1) + {|WFO3005:nameof|}(Text);")]
    [InlineData("Controls.Add(new Button { Name = {|WFO3005:nameof|}(Button) });")]
    public async Task NameOfOperation_ReportsOncePerOperation(string statement)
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

    // When a user-code member named nameof is in scope, the same nameof(Text) syntax that is reported
    // above binds to an ordinary invocation instead of the nameof operator and must not be reported.
    // Qualified and verbatim calls to such members are ordinary invocations as well.
    [Theory]
    [InlineData("private string nameof(string value) => value;", "Text = nameof(Text);")]
    [InlineData("private readonly System.Func<string, string> nameof = static value => value;", "Text = nameof(Text);")]
    [InlineData("private string nameof(string value) => value;", "Text = this.nameof(Text);")]
    [InlineData("private string nameof(string value) => value;", "Text = @nameof(Text);")]
    [InlineData("private static string nameof(string value) => value;", "Text = Form1.nameof(Text);")]
    [InlineData("", "Text = Helpers.nameof(Text);")]
    public async Task UserMemberNamedNameOf_OrdinaryInvocation_NoDiagnostic(string member, string statement)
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
        testCase.Sources.Add(new AnalyzerTestSource(
            "Members.cs",
            $$"""
            namespace Test;

            partial class Form1
            {
                {{member}}
            }

            static class Helpers
            {
                public static string nameof(string value) => value;
            }
            """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // A field or property named nameof cannot be invoked, so nameof(Text) is still the nameof operator
    // and is reported, unlike the invocable members above.
    [Theory]
    [InlineData("private string nameof = \"\";")]
    [InlineData("private int nameof => 0;")]
    public async Task NonInvocableMemberNamedNameOf_StillReportsOperator(string member)
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Text = {|WFO3005:nameof|}(Text);
                }
            }
            """);
        testCase.Sources.Add(new AnalyzerTestSource(
            "Members.cs",
            $$"""
            namespace Test;

            partial class Form1
            {
                {{member}}
            }
            """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // A static method named nameof imported with "using static" also turns nameof(Text) into an
    // ordinary invocation, so it is not reported.
    [Fact]
    public async Task UsingStaticMethodNamedNameOf_OrdinaryInvocation_NoDiagnostic()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            using static Test.Helpers;

            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Text = nameof(Text);
                }
            }
            """);
        testCase.Sources.Add(new AnalyzerTestSource(
            "Helpers.cs",
            """
            namespace Test;

            static class Helpers
            {
                public static string nameof(string value) => value;
            }
            """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // The replacements recommended by the diagnostic, a string literal or a call into user code,
    // are accepted in InitializeComponent.
    [Fact]
    public async Task LiteralAndUserCodeReplacements_NoDiagnostic()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            using System.Windows.Forms;

            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    button1 = new Button();
                    button1.Name = "button1";
                    Text = GetTitle();
                    Controls.Add(button1);
                }

                private Button button1;
            }
            """);
        testCase.Sources.Add(new AnalyzerTestSource(
            "Title.cs",
            """
            namespace Test;

            partial class Form1
            {
                private string GetTitle() => nameof(Form1);
            }
            """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // nameof is only reported inside the designer-generated InitializeComponent. Other members of the
    // Designer file and InitializeComponent overloads that the designer does not own are ignored.
    [Theory]
    [InlineData("private string Describe() => nameof(Text);")]
    [InlineData("private void InitializeComponent(int value) { Text = nameof(value); }")]
    [InlineData("private static void InitializeComponent(string value) { _ = nameof(value); }")]
    [InlineData("private readonly string title = nameof(Form1);")]
    public async Task NameOfOutsideDesignerInitializeComponent_NoDiagnostic(string member)
    {
        AnalyzerTestCase testCase = CreateTestCase(
            $$"""
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                }

                {{member}}
            }
            """);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // An InitializeComponent outside a Designer file, or in a Designer-named file of a type that is not
    // a component, is not designer-generated code and its nameof is not reported.
    [Theory]
    [InlineData("Form1.cs", "System.Windows.Forms.Form")]
    [InlineData("Form1.Designer.cs", "object")]
    public async Task NameOfOutsideDesignerPair_NoDiagnostic(string designerPath, string baseType)
    {
        AnalyzerTestCase testCase = new(
            s_referenceAssemblies,
            new AnalyzerTestSource(
                "Form1.User.cs",
                $$"""
                namespace Test;

                partial class Form1 : {{baseType}}
                {
                }
                """),
            new AnalyzerTestSource(
                designerPath,
                """
                namespace Test;

                partial class Form1
                {
                    private void InitializeComponent()
                    {
                        string text = nameof(Form1);
                    }
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // A component declared only in a Designer file has no user partial, so it is not a designer pair
    // and its nameof is not reported.
    [Fact]
    public async Task NameOfInDesignerFileWithoutUserPartial_NoDiagnostic()
    {
        AnalyzerTestCase testCase = new(
            s_referenceAssemblies,
            new AnalyzerTestSource(
                "Form1.Designer.cs",
                """
                namespace Test;

                partial class Form1 : System.Windows.Forms.Form
                {
                    private void InitializeComponent()
                    {
                        Text = nameof(Text);
                    }
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // nameof inside a lambda or local function is not reported separately; only the enclosing nested
    // function is reported, so one unsupported construct does not produce duplicate diagnostics.
    [Theory]
    [InlineData("System.Func<string> title = () {|WFO3010:=>|} nameof(Text);")]
    [InlineData("System.Func<string> title = {|WFO3010:delegate|} { return nameof(Text); };")]
    [InlineData("string {|WFO3000:Title|}() => nameof(Text);")]
    public async Task NameOfInsideNestedFunction_ReportsOnlyNestedFunction(string statement)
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

    // An expression-bodied InitializeComponent reports both the unsupported expression body and the
    // nameof operation it contains.
    [Fact]
    public async Task ExpressionBodiedInitializeComponent_ReportsBodyAndNameOf()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent() {|WFO3000:=>|} Text = {|WFO3005:nameof|}(Text);
            }
            """);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // The nameof diagnostic honors analyzer configuration: it can be lowered to a suggestion or disabled.
    [Theory]
    [InlineData("suggestion", DiagnosticSeverity.Info)]
    [InlineData("none", null)]
    public async Task NameOf_SeverityFromAnalyzerConfig(string configuredSeverity, DiagnosticSeverity? expectedSeverity)
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Text = {|#0:nameof|}(Text);
                }
            }
            """);
        testCase.AnalyzerConfigFiles.Add(
            (
                "/.globalconfig",
                $"""
                is_global = true

                dotnet_diagnostic.WFO3005.severity = {configuredSeverity}
                """));

        if (expectedSeverity is { } severity)
        {
            testCase.ExpectedDiagnostics.Add(
                new DiagnosticResult("WFO3005", severity)
                    .WithLocation(0)
                    .WithMessage(NameOfMessage));
        }

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    private static AnalyzerTestCase CreateTestCase(string designerSource)
        => new(
            s_referenceAssemblies,
            new AnalyzerTestSource("Form1.cs", MainSource),
            new AnalyzerTestSource("Form1.Designer.cs", designerSource));
}
