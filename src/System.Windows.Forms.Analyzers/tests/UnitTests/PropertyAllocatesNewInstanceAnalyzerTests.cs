// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Tests warnings for properties that construct a new object on every access.
/// </summary>
public class PropertyAllocatesNewInstanceAnalyzerTests
{
    [Fact]
    public async Task CSharp_MultipleReturns_ReportOncePerProperty()
    {
        // Different allocation kinds share one warning, without suppressing other property symbols.
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.cs",
                """
                class Example
                {
                    public object {|#0:Value|}
                    {
                        get
                        {
                            if (System.DateTime.Now.Ticks > 0) return new object();
                            if (System.DateTime.Now.Ticks < 0) return new object[1];
                            return new { Item = 1 };
                        }
                    }
                    public object {|#1:Other|} => new object();
                }
                class Another
                {
                    public object {|#2:Value|} => new object();
                }
                """));
        testCase.ExpectedDiagnostics.AddRange(
        [
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("Value"),
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(1).WithArguments("Other"),
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(2).WithArguments("Value")
        ]);

        var test = AnalyzerTestFactory.CreateCSharpAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase);
        test.CompilerDiagnostics = CompilerDiagnostics.All;
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task VisualBasic_MultipleReturns_ReportOncePerProperty()
    {
        // Deduplication is per property, including identically named properties on different types.
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.vb",
                """
                Class Example
                    Public ReadOnly Property {|#0:Value|} As Object
                        Get
                            If System.DateTime.Now.Ticks > 0 Then Return New Object()
                            If System.DateTime.Now.Ticks < 0 Then Return New Object(0) {}
                            Return New With {.Item = 1}
                        End Get
                    End Property
                    Public ReadOnly Property {|#1:Other|} As Object
                        Get
                            Return New Object()
                        End Get
                    End Property
                End Class
                Class Another
                    Public ReadOnly Property {|#2:Value|} As Object
                        Get
                            Return New Object()
                        End Get
                    End Property
                End Class
                """));
        testCase.ExpectedDiagnostics.AddRange(
        [
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("Value"),
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(1).WithArguments("Other"),
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(2).WithArguments("Value")
        ]);

        var test = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase);
        test.CompilerDiagnostics = CompilerDiagnostics.All;
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CSharp_AssignmentsIndexersAndAnonymousReturns_NoDiagnostic()
    {
        // Only direct getter returns warn, not assignments, indexers, boxed values or delegate bodies.
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.cs",
                """
                class Example
                {
                    private object _cached;
                    public object Cached
                    {
                        get
                        {
                            if (_cached == null) _cached = new object();
                            return _cached;
                        }
                        set { _cached = new object(); }
                    }
                    public object Local
                    {
                        get
                        {
                            object value = new object();
                            return value;
                        }
                    }
                    public object this[int index]
                    {
                        get { return new object(); }
                        set { _cached = new object(); }
                    }
                    public object Boxed => new System.DateTime(2020, 1, 1);
                    public System.Func<object> Factory => delegate { return new object(); };
                    public object {|#0:Direct|} => new object();
                    public object {|#1:Mixed|}
                    {
                        get
                        {
                            object value = new object();
                            if (System.DateTime.Now.Ticks > 0) return new object();
                            return value;
                        }
                    }
                }
                """));
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("Direct"));
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(1).WithArguments("Mixed"));

        var test = AnalyzerTestFactory.CreateCSharpAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase);
        test.CompilerDiagnostics = CompilerDiagnostics.All;
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task VisualBasic_AssignmentsIndexersAndAnonymousReturns_NoDiagnostic()
    {
        // Lazy caching and local assignments are excluded alongside default properties and multiline lambdas.
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.vb",
                """
                Class Example
                    Private _cached As Object
                    Public Property Cached As Object
                        Get
                            If _cached Is Nothing Then _cached = New Object()
                            Return _cached
                        End Get
                        Set(value As Object)
                            _cached = New Object()
                        End Set
                    End Property
                    Public ReadOnly Property Local As Object
                        Get
                            Dim value As Object = New Object()
                            Return value
                        End Get
                    End Property
                    Default Public Property Item(index As Integer) As Object
                        Get
                            Return New Object()
                        End Get
                        Set(value As Object)
                            _cached = New Object()
                        End Set
                    End Property
                    Public ReadOnly Property Boxed As Object
                        Get
                            Return New System.DateTime(2020, 1, 1)
                        End Get
                    End Property
                    Public ReadOnly Property Factory As System.Func(Of Object)
                        Get
                            Return Function()
                                       Return New Object()
                                   End Function
                        End Get
                    End Property
                    Public ReadOnly Property {|#0:Direct|} As Object
                        Get
                            Return New Object()
                        End Get
                    End Property
                    Public ReadOnly Property {|#1:Mixed|} As Object
                        Get
                            Dim value As Object = New Object()
                            If System.DateTime.Now.Ticks > 0 Then Return New Object()
                            Return value
                        End Get
                    End Property
                End Class
                """));
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("Direct"));
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(1).WithArguments("Mixed"));

        var test = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase);
        test.CompilerDiagnostics = CompilerDiagnostics.All;
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("Example.Designer.vb", "")]
    [InlineData("Example.vb", "' <auto-generated/>\r\n")]
    public async Task VisualBasic_GeneratedSource_OnlyUserCodeReportsWarning(string path, string header)
    {
        // Both generated-file conventions suppress a direct allocation while ordinary VB still warns.
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource(path,
                header + """
                Class Generated
                    Public ReadOnly Property Value As Object
                        Get
                            Return New Object()
                        End Get
                    End Property
                End Class
                """),
            new AnalyzerTestSource("UserCode.vb",
                """
                Class UserCode
                    Public ReadOnly Property {|#0:Value|} As Object
                        Get
                            Return New Object()
                        End Get
                    End Property
                End Class
                """));
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO2000", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("Value"));

        var test = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase);
        test.CompilerDiagnostics = CompilerDiagnostics.All;
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("new object[1]")]
    [InlineData("new[] { new object() }")]
    [InlineData("new { Value = new object() }")]
    public async Task CSharp_ArrayAndAnonymousObjectCreation_ReportsWarning(string creation)
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.cs",
                $$"""
                class Example
                {
                    public object {|WFO2000:ExpressionBodied|} => {{creation}};
                    public object {|WFO2000:Getter|}
                    {
                        get
                        {
                            if (System.DateTime.Now.Ticks > 0) return {{creation}};
                            return (object)({{creation}});
                        }
                    }
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("New Object(0) {}")]
    [InlineData("{New Object()}")]
    [InlineData("New With {.Value = New Object()}")]
    public async Task VisualBasic_ArrayAndAnonymousObjectCreation_ReportsWarning(string creation)
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.vb",
                $$"""
                Class Example
                    Public ReadOnly Property {|WFO2000:Value|} As Object
                        Get
                            If System.DateTime.Now.Ticks > 0 Then Return {{creation}}
                            Return CType(({{creation}}), Object)
                        End Get
                    End Property
                End Class
                """));

        await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("new object[1]")]
    [InlineData("new[] { new object() }")]
    [InlineData("new { Value = new object() }")]
    public async Task CSharp_ArrayAndAnonymousObjectCreation_ExcludedContexts_NoDiagnostic(string creation)
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.cs",
                $$"""
                class Example
                {
                    private readonly object _cached = {{creation}};
                    public object Cached => _cached;
                    public object Initialized { get; } = {{creation}};
                    public object this[int index] => {{creation}};
                    public System.Func<object> Factory => () => {{creation}};
                    public object LocalFunction
                    {
                        get
                        {
                            object Create() { return {{creation}}; }
                            return Create();
                        }
                    }
                    public object Create() => {{creation}};
                }
                """),
            new AnalyzerTestSource("Generated.Designer.cs",
                $$"""class Generated { public object Value => {{creation}}; }"""));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("New Object(0) {}")]
    [InlineData("{New Object()}")]
    [InlineData("New With {.Value = New Object()}")]
    public async Task VisualBasic_ArrayAndAnonymousObjectCreation_ExcludedContexts_NoDiagnostic(string creation)
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.vb",
                $$"""
                Class Example
                    Private ReadOnly _cached As Object = {{creation}}
                    Public ReadOnly Property Cached As Object
                        Get
                            Return _cached
                        End Get
                    End Property
                    Public ReadOnly Property Initialized As Object = {{creation}}
                    Default Public ReadOnly Property Item(index As Integer) As Object
                        Get
                            Return {{creation}}
                        End Get
                    End Property
                    Public ReadOnly Property Factory As System.Func(Of Object)
                        Get
                            Return Function() {{creation}}
                        End Get
                    End Property
                    Public Function Create() As Object
                        Return {{creation}}
                    End Function
                End Class
                """),
            new AnalyzerTestSource("Generated.Designer.vb",
                $$"""
                Class Generated
                    Public ReadOnly Property Value As Object
                        Get
                            Return {{creation}}
                        End Get
                    End Property
                End Class
                """));

        await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CSharp_ValueTypesAndNestedReturns_NoDiagnostic()
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.cs",
                """
                using System;
                class Example
                {
                    public DateTime Value => new DateTime(2020, 1, 1);
                    public Func<object> Factory => static () => new object();
                    public object Cached
                    {
                        get
                        {
                            object Create() { return new object(); }
                            return this;
                        }
                    }
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task VisualBasic_ValueTypesAndNestedReturns_NoDiagnostic()
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.vb",
                """
                Imports System
                Class Example
                    Public ReadOnly Property Value As DateTime
                        Get
                            Return New DateTime(2020, 1, 1)
                        End Get
                    End Property
                    Public ReadOnly Property Factory As Func(Of Object)
                        Get
                            Return Function() New Object()
                        End Get
                    End Property
                End Class
                """));

        await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CSharp_DirectObjectCreation_ReportsWarning()
    {
        const string source =
            """
            class Example
            {
                private readonly object _cached = new();

                public object {|WFO2000:ExpressionBodied|} => new object();
                public object {|WFO2000:Parenthesized|} => (new object());
                public object {|WFO2000:ConditionalPath|}
                {
                    get
                    {
                        if (System.DateTime.Now.Ticks > 0) return new object();
                        return _cached;
                    }
                }

                public object {|WFO2000:Getter|}
                {
                    get
                    {
                        return new object();
                    }
                }

                public object Cached => _cached;

                public object Initialized { get; } = new object();

                public object Create() => new object();
            }
            """;

        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.cs", source));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(
            testCase).RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task VisualBasic_DirectObjectCreation_ReportsWarning()
    {
        const string source =
            """
            Imports System
            Class Example
                Private ReadOnly _cached As Object = New Object()

                Public ReadOnly Property {|WFO2000:Value|} As Object
                    Get
                        Return New Object()
                    End Get
                End Property

                Public ReadOnly Property {|WFO2000:Parenthesized|} As Object
                    Get
                        Return (New Object())
                    End Get
                End Property

                Public ReadOnly Property {|WFO2000:ConditionalPath|} As Object
                    Get
                        If DateTime.Now.Ticks > 0 Then Return New Object()
                        Return _cached
                    End Get
                End Property

                Public ReadOnly Property Cached As Object
                    Get
                        Return _cached
                    End Get
                End Property

                Public ReadOnly Property Initialized As Object = New Object()

                Public Function Create() As Object
                    Return New Object()
                End Function
            End Class
            """;

        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.vb", source));

        await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(
            testCase).RunAsync(TestContext.Current.CancellationToken);
    }

    // A new instance returned through interface upcasts, 'as' casts, or chained casts is
    // still a fresh allocation per access, so each getter shape warns once.
    [Theory]
    [InlineData("new List<int>()")]
    [InlineData("(IEnumerable<int>)new List<int>()")]
    [InlineData("new List<int>() as IEnumerable<int>")]
    [InlineData("(IEnumerable<int>)(object)(new List<int>())")]
    public async Task CSharp_ReferenceConversionOfDirectCreation_ReportsWarning(string expression)
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.cs",
                $$"""
                using System.Collections.Generic;
                class Example
                {
                    public IEnumerable<int> {|WFO2000:ExpressionBodied|} => {{expression}};
                    public static IEnumerable<int> {|WFO2000:StaticGetter|}
                    {
                        get { return {{expression}}; }
                    }
                    public IEnumerable<int> {|WFO2000:ReadWrite|}
                    {
                        get => {{expression}};
                        set { }
                    }
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Target-typed 'new()' still allocates on every access, whether returned from an
    // expression body, a block getter, or a cast that supplies the target type.
    [Fact]
    public async Task CSharp_TargetTypedObjectCreation_ReportsWarning()
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.cs",
                """
                using System.Collections.Generic;
                class Example
                {
                    public List<int> {|WFO2000:ExpressionBodied|} => new();
                    public List<int> {|WFO2000:Getter|}
                    {
                        get { return new(); }
                    }
                    public object {|WFO2000:Cast|} => (List<int>)new();
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // A new instance returned through widening interface conversions, DirectCast, TryCast, or
    // nested CType/CObj with parentheses still warns for shared and read-write getters.
    [Theory]
    [InlineData("New List(Of Integer)()")]
    [InlineData("DirectCast(New List(Of Integer)(), IEnumerable(Of Integer))")]
    [InlineData("TryCast(New List(Of Integer)(), IEnumerable(Of Integer))")]
    [InlineData("CType(CObj((New List(Of Integer)())), IEnumerable(Of Integer))")]
    public async Task VisualBasic_ReferenceConversionOfDirectCreation_ReportsWarning(string expression)
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.vb",
                $$"""
                Imports System.Collections.Generic
                Class Example
                    Public ReadOnly Property {|WFO2000:Value|} As IEnumerable(Of Integer)
                        Get
                            Return {{expression}}
                        End Get
                    End Property
                    Public Shared ReadOnly Property {|WFO2000:SharedValue|} As IEnumerable(Of Integer)
                        Get
                            Return {{expression}}
                        End Get
                    End Property
                    Public Property {|WFO2000:ReadWrite|} As IEnumerable(Of Integer)
                        Get
                            Return {{expression}}
                        End Get
                        Set(value As IEnumerable(Of Integer))
                        End Set
                    End Property
                End Class
                """));

        await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CSharp_UserDefinedConversion_NoDiagnostic()
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource("Example.cs",
                """
                class Result { }
                class Source
                {
                    private static readonly Result s_cached = new Result();
                    public static implicit operator Result(Source source) => s_cached;
                }
                class Example { public Result Value => new Source(); }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("Example.Designer.cs", "")]
    [InlineData("Example.cs", "// <auto-generated/>\r\n")]
    public async Task CSharp_GeneratedSource_NoDiagnostic(string path, string header)
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90,
            new AnalyzerTestSource(path, header + "class Example { public object Value => new object(); }"));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<PropertyAllocatesNewInstanceAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }
}
