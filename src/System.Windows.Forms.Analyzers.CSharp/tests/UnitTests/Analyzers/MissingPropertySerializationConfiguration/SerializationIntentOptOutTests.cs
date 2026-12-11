// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.CSharp.Analyzers.MissingPropertySerializationConfiguration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Verifies explicit and convention-based property serialization intent.
/// </summary>
[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests hit OutOfMemoryException on x86 due to memory-mapped NuGet package extraction")]
public sealed class SerializationIntentOptOutTests
{
    [Theory]
    [InlineData("[DefaultValue(null)]", false)]
    [InlineData("[System.ComponentModel.DefaultValue(typeof(int), \"0\")]", false)]
    [InlineData("[DefaultAlias(0)]", false)]
    [InlineData("[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]", false)]
    [InlineData("[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]", false)]
    [InlineData("[DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]", false)]
    [InlineData("[VisibilityAlias(DesignerSerializationVisibility.Hidden)]", false)]
    [InlineData("[CustomDefaultValue]", false)]
    [InlineData("[Unrelated.DefaultValue]", true)]
    [InlineData("[Unrelated.DesignerSerializationVisibility]", true)]
    [InlineData("[Browsable(false)]", true)]
    [InlineData("[ReadOnly(true)]", true)]
    public async Task PropertyAttributes(string attributes, bool reportsDiagnostic)
    {
        // Only genuine serialization attributes (including a derived DefaultValue) express intent.
        string alias = attributes.Contains("DefaultAlias")
            ? "using DefaultAlias = System.ComponentModel.DefaultValueAttribute;"
            : attributes.Contains("VisibilityAlias")
                ? "using VisibilityAlias = System.ComponentModel.DesignerSerializationVisibilityAttribute;"
                : "";
        string source = $$"""
            using System;
            using System.ComponentModel;
            {{alias}}

            public class Sample : Component
            {
                {{attributes}}
                public int {|#0:Value|} { get; set; }
            }

            public sealed class CustomDefaultValueAttribute : DefaultValueAttribute
            {
                public CustomDefaultValueAttribute() : base(0) { }
            }

            namespace Unrelated
            {
                public sealed class DefaultValueAttribute : Attribute { }
                public sealed class DesignerSerializationVisibilityAttribute : Attribute { }
            }
            """;

        await VerifyAsync(source, reportsDiagnostic);
    }

    [Theory]
    [InlineData("private bool ShouldSerializeValue() => false;", false)]
    [InlineData("protected bool ShouldSerializeValue() => true;", false)]
    [InlineData("internal bool ShouldSerializeValue() => false;", false)]
    [InlineData("public bool ShouldSerializeValue() => true;", false)]
    [InlineData("private static bool ShouldSerializeValue() => false;", false)]
    [InlineData("[System.Runtime.InteropServices.DllImport(\"serialization-hooks\")] private static extern bool ShouldSerializeValue();", false)]
    [InlineData("private bool ShouldSerializeValue() => false; private void ResetValue() { }", false)]
    [InlineData("private bool ShouldSerializeValue(int value) => false; private bool ShouldSerializeValue() => true;", false)]
    [InlineData("private bool ShouldSerializeValue() => true; private bool ShouldSerializeValue(int value) => false;", false)]
    [InlineData("private void ResetValue() { }", true)]
    [InlineData("private void ShouldSerializeValue() { }", true)]
    [InlineData("private int ShouldSerializeValue() => 0;", true)]
    [InlineData("private object ShouldSerializeValue() => false;", true)]
    [InlineData("private bool? ShouldSerializeValue() => false;", true)]
    [InlineData("private bool ShouldSerializeValue(int value) => false;", true)]
    [InlineData("private bool ShouldSerializeValue(int value = 0) => false;", true)]
    [InlineData("private bool ShouldSerializeValue(params int[] values) => false;", true)]
    [InlineData("private bool ShouldSerializeValue(ref int value) => false;", true)]
    [InlineData("private bool ShouldSerializeValue<T>() => false;", true)]
    [InlineData("private bool ShouldSerializeValue(__arglist) => false;", true)]
    [InlineData("private bool _value; private ref bool ShouldSerializeValue() => ref _value;", true)]
    [InlineData("private bool _value; private ref readonly bool ShouldSerializeValue() => ref _value;", true)]
    [InlineData("private bool ShouldSerializeValue<T>() => false; private bool ShouldSerializeValue() => false;", true)]
    [InlineData("private bool ShouldSerializeValue() => false; private bool ShouldSerializeValue<T>() => false;", true)]
    [InlineData("private bool ShouldSerializeOther() => false;", true)]
    [InlineData("private bool shouldSerializeValue() => false;", true)]
    public async Task ConventionSignatures(string members, bool reportsDiagnostic)
    {
        // A callable parameterless Boolean convention suffices without Reset, regardless of overload order.
        // Native declarations are compiled only; their library is never loaded.
        string source = $$"""
            public class Sample : System.ComponentModel.Component
            {
                public int {|#0:Value|} { get; set; }
                {{members}}
            }
            """;

        await VerifyAsync(source, reportsDiagnostic);
    }

    [Theory]
    [InlineData("internal", "", true)]
    [InlineData("internal", "private bool ShouldSerializeValue() => false;", false)]
    [InlineData("internal", "private int ShouldSerializeValue() => 0;", true)]
    [InlineData("private", "", false)]
    [InlineData("private", "private int ShouldSerializeValue() => 0;", false)]
    public async Task SetterAccessibility(string setterAccessibility, string members, bool reportsDiagnostic)
    {
        // An internal setter still needs intent; a private setter is excluded even with an invalid convention.
        string source = $$"""
            public class Sample : System.ComponentModel.Component
            {
                public int {|#0:Value|} { get; {{setterAccessibility}} set; }
                {{members}}
            }
            """;

        await VerifyAsync(source, reportsDiagnostic);
    }

    [Theory]
    [InlineData("public", false)]
    [InlineData("protected", false)]
    [InlineData("internal", false)]
    [InlineData("private", true)]
    [InlineData("public static", true)]
    [InlineData("protected static", true)]
    public async Task InheritedConvention(string accessibility, bool reportsDiagnostic)
    {
        // Reflection finds inherited instance conventions, but not private or static base methods.
        string source = $$"""
            public class Parent : System.ComponentModel.Component
            {
                {{accessibility}} bool ShouldSerializeValue() => false;
            }

            public class Sample : Parent
            {
                public int {|#0:Value|} { get; set; }
            }
            """;

        await VerifyAsync(source, reportsDiagnostic);
    }

    [Theory]
    [InlineData("private new int ShouldSerializeValue() => 0;", true)]
    [InlineData("private bool ShouldSerializeValue(int value) => false;", false)]
    public async Task DerivedOverloadsRespectBaseSignature(string members, bool reportsDiagnostic)
    {
        // A wrong-returning zero-argument method hides the base convention; a parameter overload does not.
        string source = $$"""
            public class Parent : System.ComponentModel.Component
            {
                protected bool ShouldSerializeValue() => false;
            }

            public class Sample : Parent
            {
                public int {|#0:Value|} { get; set; }
                {{members}}
            }
            """;

        await VerifyAsync(source, reportsDiagnostic);
    }

    [Fact]
    public async Task DerivedConventionDoesNotConfigureBaseDeclaration()
    {
        // A convention added only by a derived class cannot configure the base class's own instances.
        const string Source = """
            public class Parent : System.ComponentModel.Component
            {
                public int {|#0:Value|} { get; set; }
            }

            public class Sample : Parent
            {
                private bool ShouldSerializeValue() => false;
            }
            """;

        await VerifyAsync(Source, reportsDiagnostic: true);
    }

    [Fact]
    public async Task InterfaceAttributeDoesNotConfigureImplementation()
    {
        // An attribute on an interface declaration is not an attribute on its implementing property.
        const string Source = """
            public interface IValue
            {
                [System.ComponentModel.DefaultValue(0)]
                int Value { get; set; }
            }

            public class Sample : System.ComponentModel.Component, IValue
            {
                public int {|#0:Value|} { get; set; }
            }
            """;

        await VerifyAsync(Source, reportsDiagnostic: true);
    }

    [Fact]
    public async Task ExplicitInterfaceConventionDoesNotConfigurePublicProperty()
    {
        // An explicitly implemented interface method has a qualified name, not the property's convention name.
        const string Source = """
            public interface ISerialization
            {
                bool ShouldSerializeValue();
            }

            public class Sample : System.ComponentModel.Component, ISerialization
            {
                public int {|#0:Value|} { get; set; }
                bool ISerialization.ShouldSerializeValue() => false;
            }
            """;

        await VerifyAsync(Source, reportsDiagnostic: true);
    }

    [Fact]
    public async Task ImplicitInterfaceConventionConfiguresPublicProperty()
    {
        // An implicit interface implementation retains the ordinary reflection convention name.
        const string Source = """
            public interface ISerialization
            {
                bool ShouldSerializeValue();
            }

            public class Sample : System.ComponentModel.Component, ISerialization
            {
                public int {|#0:Value|} { get; set; }
                public bool ShouldSerializeValue() => false;
            }
            """;

        await VerifyAsync(Source, reportsDiagnostic: false);
    }

    [Theory]
    [InlineData("lookalike::System.ComponentModel.DesignerSerializationVisibility", true)]
    [InlineData("framework::System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)", false)]
    public async Task ReferencedAttributeIdentity(string attribute, bool reportsDiagnostic)
    {
        // A referenced lookalike must neither express intent nor displace the genuine framework attribute.
        string alias = attribute.StartsWith("lookalike", StringComparison.Ordinal) ? "lookalike" : "framework";
        string source = $$"""
            extern alias {{alias}};
            public class Sample : System.ComponentModel.Component
            {
                [{{attribute}}]
                public int {|#0:Value|} { get; set; }
            }
            """;
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90Windows,
            new AnalyzerTestSource("SerializationIntent.cs", source));
        if (reportsDiagnostic)
        {
            testCase.ExpectedDiagnostics.Add(
                new DiagnosticResult("WFO1000", DiagnosticSeverity.Error)
                    .WithLocation(0)
                    .WithArguments("Value"));
        }

        var context = AnalyzerTestFactory.CreateCSharpAnalyzerTest
            <MissingPropertySerializationConfigurationAnalyzer>(testCase);
        context.CompilerDiagnostics = CompilerDiagnostics.All;
        context.TestState.DocumentationMode = DocumentationMode.Parse;
        CSharpCompilation dependency = CSharpCompilation.Create(
            "Lookalike",
            [CSharpSyntaxTree.ParseText("""
                namespace System.ComponentModel
                {
                    public sealed class DesignerSerializationVisibilityAttribute : System.Attribute { }
                }
                """, cancellationToken: TestContext.Current.CancellationToken)],
            await ReferenceAssemblies.Net.Net90Windows.ResolveAsync(
                LanguageNames.CSharp, TestContext.Current.CancellationToken),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.Empty(dependency.GetDiagnostics(TestContext.Current.CancellationToken));
        MetadataReference reference = dependency.ToMetadataReference(aliases: ["global", "lookalike"]);
        context.SolutionTransforms.Add((solution, projectId) =>
        {
            Project project = solution.GetProject(projectId)!;
            return solution.WithProjectMetadataReferences(projectId,
            [
                reference,
                .. project.MetadataReferences.Select(r => r is PortableExecutableReference pe
                    && pe.FilePath is string path
                    && path.EndsWith("System.ComponentModel.Primitives.dll", StringComparison.OrdinalIgnoreCase)
                        ? r.WithAliases(["global", "framework"])
                        : r)
            ]);
        });

        await context.RunAsync(TestContext.Current.CancellationToken);
    }

    private static async Task VerifyAsync(string source, bool reportsDiagnostic)
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90Windows,
            new AnalyzerTestSource("SerializationIntent.cs", source));

        if (reportsDiagnostic)
        {
            testCase.ExpectedDiagnostics.Add(
                new DiagnosticResult("WFO1000", DiagnosticSeverity.Error)
                    .WithLocation(0)
                    .WithArguments("Value"));
        }

        var context = AnalyzerTestFactory.CreateCSharpAnalyzerTest
            <MissingPropertySerializationConfigurationAnalyzer>(testCase);
        context.CompilerDiagnostics = CompilerDiagnostics.All;
        context.SolutionTransforms.Add((solution, projectId) => solution.WithProjectParseOptions(
            projectId,
            CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Parse)));

        await context.RunAsync(TestContext.Current.CancellationToken);
    }
}
