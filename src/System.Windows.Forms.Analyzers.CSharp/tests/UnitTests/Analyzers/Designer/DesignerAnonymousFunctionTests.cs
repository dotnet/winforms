// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.CSharp.Analyzers.Designer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Tests the C# designer diagnostic for anonymous functions.
/// </summary>
[ForceGC]
public sealed class DesignerAnonymousFunctionTests
{
    private const string DefaultUserSource =
        """
        using System.ComponentModel;

        partial class TestComponent : Component
        {
        }
        """;

    [Fact]
    public Task InitializeComponent_BlockLambdaAndAnonymousMethod_ReportNamedHandlerGuidance()
    {
        // A block lambda and a delegate with explicit parameters each need a named handler.
        const string designerSource =
            """
            using System;

            partial class TestComponent
            {
                private void InitializeComponent()
                {
                    Func<int, int> increment = value {|#0:=>|}
                    {
                        return value + 1;
                    };
                    _ = increment;

                    Disposed += {|#1:delegate|}(object sender, EventArgs e)
                    {
                    };
                }
            }
            """;

        return VerifyAsync(designerSource, [AnonymousFunctionAt(0), AnonymousFunctionAt(1)]);
    }

    [Fact]
    public Task InitializeComponent_NestedFunctions_ReportOnlyOutermostConstructs()
    {
        // Once the outer lambda or local function is reported, its body contributes no diagnostics.
        const string designerSource =
            """
            using System;

            partial class TestComponent
            {
                private void InitializeComponent()
                {
                    Disposed += (_, _) {|#0:=>|}
                    {
                        Func<int> getValue = () => 1;
                        _ = getValue();
                    };

                    void {|#1:Configure|}()
                    {
                        Disposed += delegate { };
                    }

                    Configure();
                }
            }
            """;

        return VerifyAsync(
            designerSource,
            [
                AnonymousFunctionAt(0),
                new DiagnosticResult("WFO3000", DiagnosticSeverity.Error).WithLocation(1).WithArguments("local function")
            ]);
    }

    [Fact]
    public Task InitializeComponent_NamedHandlerAndRuntimeAnonymousFunctions_NoDiagnostic()
    {
        // The designer can wire up a named handler, and the user partial can still use anonymous functions.
        const string designerSource =
            """
            partial class TestComponent
            {
                private void InitializeComponent()
                {
                    Disposed += OnComponentDisposed;
                }
            }
            """;

        const string userSource =
            """
            using System;
            using System.ComponentModel;

            partial class TestComponent : Component
            {
                public TestComponent()
                {
                    InitializeComponent();
                }

                private void OnComponentDisposed(object sender, EventArgs e)
                {
                    Func<int> getFirst = () => 1;
                    Func<int> getSecond = delegate { return 2; };
                    _ = getFirst() + getSecond();
                }
            }
            """;

        return VerifyAsync(designerSource, [], userSource);
    }

    private static DiagnosticResult AnonymousFunctionAt(int location)
        => new DiagnosticResult("WFO3010", DiagnosticSeverity.Error)
            .WithLocation(location)
            .WithMessage("CodeDOM cannot represent anonymous functions in InitializeComponent; use a named method in the user partial and a named-method event hookup");

    private static Task VerifyAsync(
        string designerSource,
        DiagnosticResult[] expectedDiagnostics,
        string userSource = DefaultUserSource)
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new("TestComponent.cs", userSource),
            new("TestComponent.Designer.cs", designerSource));
        testCase.ExpectedDiagnostics.AddRange(expectedDiagnostics);

        return AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }
}
