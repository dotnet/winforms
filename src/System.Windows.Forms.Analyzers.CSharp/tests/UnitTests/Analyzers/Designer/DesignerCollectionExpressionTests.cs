// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.CSharp.Analyzers.Designer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Tests collection-expression guardrails and supported collection syntax in designer code.
/// </summary>
[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")]
public class DesignerCollectionExpressionTests
{
    [Theory]
    [InlineData("int[] values = {|#0:[|}];", 1)]
    [InlineData("int[] values = {|#0:[|}.. System.Array.Empty<int>()];", 1)]
    [InlineData("int[] values = {|#0:[|}1, .. new int[] { 2 }, 3];", 1)]
    [InlineData("System.Collections.Generic.List<int> values = {|#0:[|}1, 2];", 1)]
    [InlineData("System.Span<int> values = {|#0:[|}1, 2];", 1)]
    [InlineData("int[][] values = {|#0:[|}{|#1:[|}], {|#2:[|}1]];", 3)]
    [InlineData("int[] values = {|#0:[|}.. new int[][] { {|#1:[|}1] }[0]];", 2)]
    public async Task CollectionExpression_ReportsEachOpeningBracket(string statement, int diagnosticCount)
    {
        // Empty, spread, target-typed and nested expressions each report once per opening bracket.
        AnalyzerTestCase testCase = CreateTestCase(
            $$"""
            private void InitializeComponent()
            {
                {{statement}}
                _ = values;
            }
            """);

        for (int i = 0; i < diagnosticCount; i++)
        {
            testCase.ExpectedDiagnostics.Add(
                new DiagnosticResult("WFO3004", DiagnosticSeverity.Error).WithLocation(i));
        }

        await RunAsync(testCase);
    }

    [Theory]
    [InlineData("public Widget() { int[] values = {|#0:[|}]; _ = values; }")]
    [InlineData("protected override void Dispose(bool disposing) { int[] values = {|#0:[|}]; _ = values; base.Dispose(disposing); }")]
    [InlineData("public Widget() { _ = _values; } private int[] _values = {|#0:[|}];")]
    public async Task CollectionExpression_OutsideInitializeComponent_ReportsDiagnostic(string member)
    {
        // The entire guarded declaration is checked, including constructors, Dispose and field initializers.
        AnalyzerTestCase testCase = CreateTestCase(
            $$"""
            private void InitializeComponent() { }
            {{member}}
            """);
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3004", DiagnosticSeverity.Error).WithLocation(0));

        await RunAsync(testCase);
    }

    [Theory]
    [InlineData("System.Func<int[]> factory = () => {|#0:[|}]; _ = factory;")]
    [InlineData("int[] CreateValues() => {|#0:[|}]; _ = CreateValues();")]
    public async Task CollectionExpression_InNestedFunction_ReportsDiagnostic(string statement)
    {
        // Nested functions are not separate types and must not hide expressions from the structure analyzer.
        AnalyzerTestCase testCase = CreateTestCase(
            $$"""
            private void InitializeComponent()
            {
                {{statement}}
            }
            """);
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3004", DiagnosticSeverity.Error).WithLocation(0));

        await RunAsync(testCase);
    }

    [Theory]
    [InlineData("int[] values = new int[] { 1, 2 }; _ = values;")]
    [InlineData("int[] values = new[] { 1, 2 }; _ = values;")]
    [InlineData("int[] values = { 1, 2 }; _ = values;")]
    [InlineData("int[] values = new int[2]; values[0] = 1;")]
    [InlineData("int[] values = System.Array.Empty<int>(); _ = values;")]
    [InlineData("System.Collections.Generic.List<int> values = new() { 1, 2 }; _ = values;")]
    [InlineData("System.Collections.Generic.List<int> values = new(); values.Add(1); values.AddRange(new[] { 2, 3 });")]
    [InlineData("Controls.AddRange(new System.Windows.Forms.Control[] { new System.Windows.Forms.Button() });")]
    public async Task TraditionalCollectionSyntax_NoDiagnostic(string statement)
    {
        // Conventional array syntax, element access and collection calls remain compiler-clean and legal.
        AnalyzerTestCase testCase = CreateTestCase(
            $$"""
            private void InitializeComponent()
            {
                {{statement}}
            }
            """);

        await RunAsync(testCase);
    }

    [Fact]
    public async Task CollectionExpression_InUserPartialOrSiblingType_NoDiagnostic()
    {
        // User code and unrelated sibling types remain outside the guarded declaration in the same compilation.
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90.AddPackages(
                [new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]),
            new AnalyzerTestSource("Widget.cs",
                """
                partial class Widget : System.Windows.Forms.Form
                {
                    public int[] CreateValues() => [];
                }
                """),
            new AnalyzerTestSource("Widget.Designer.cs",
                """
                partial class Widget
                {
                    private void InitializeComponent() { }
                }

                class Helper
                {
                    public int[] Values = [];
                }
                """));

        await RunAsync(testCase);
    }

    [Theory]
    [InlineData("class")]
    [InlineData("struct")]
    [InlineData("record")]
    public async Task CollectionExpression_InUnguardedNestedType_NoCollectionDiagnostic(string declaration)
    {
        // Nested type declarations are structural errors, but their unguarded bodies must not inherit WFO3004.
        AnalyzerTestCase testCase = CreateTestCase(
            $$"""
            private void InitializeComponent() { }
            {{declaration}} {|#0:Helper|}
            {
                public int[] CreateValues() => [];
            }
            """);
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3001", DiagnosticSeverity.Error)
                .WithLocation(0)
                .WithArguments("Helper"));

        await RunAsync(testCase);
    }

    [Theory]
    [InlineData("System.Object", "InitializeComponent", "Widget.Designer.cs", true)]
    [InlineData("System.Windows.Forms.Form", "Configure", "Widget.Designer.cs", true)]
    [InlineData("System.Windows.Forms.Form", "InitializeComponent", "Widget.cs", true)]
    [InlineData("System.Windows.Forms.Form", "InitializeComponent", "Widget.Designer.cs", false)]
    public async Task CollectionExpression_WithoutDesignerGuard_NoDiagnostic(
        string baseType,
        string methodName,
        string fileName,
        bool includeUserDeclaration)
    {
        // A designer filename alone is insufficient: component identity, initialization and split declarations are required.
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90.AddPackages(
                [new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]),
            new AnalyzerTestSource(fileName,
                $$"""
                partial class Widget : {{baseType}}
                {
                    private void {{methodName}}()
                    {
                        int[] values = [];
                        _ = values;
                    }
                }
                """));
        if (includeUserDeclaration)
        {
            testCase.Sources.Add(new AnalyzerTestSource("Widget.User.cs", "partial class Widget { }"));
        }

        await RunAsync(testCase);
    }

    [Fact]
    public async Task CollectionExpression_InitializeComponentOnlyInUserPartial_NoDiagnostic()
    {
        // Initialization in user code does not turn the other partial declaration into guarded designer code.
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90.AddPackages(
                [new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]),
            new AnalyzerTestSource("Widget.cs",
                """
                partial class Widget : System.Windows.Forms.Form
                {
                    private void InitializeComponent() { }
                }
                """),
            new AnalyzerTestSource("Widget.Designer.cs",
                """
                partial class Widget
                {
                    public Widget()
                    {
                        int[] values = [];
                        _ = values;
                    }
                }
                """));

        await RunAsync(testCase);
    }

    private static AnalyzerTestCase CreateTestCase(string members)
        => new(
            ReferenceAssemblies.Net.Net90.AddPackages(
                [new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]),
            new AnalyzerTestSource("Widget.cs", "partial class Widget : System.Windows.Forms.Form { }"),
            new AnalyzerTestSource("Widget.Designer.cs",
                $$"""
                partial class Widget
                {
                    {{members}}
                }
                """));

    private static async Task RunAsync(AnalyzerTestCase testCase)
    {
        var test = AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase);
        test.CompilerDiagnostics = CompilerDiagnostics.All;

        await test.RunAsync(TestContext.Current.CancellationToken);
    }
}
