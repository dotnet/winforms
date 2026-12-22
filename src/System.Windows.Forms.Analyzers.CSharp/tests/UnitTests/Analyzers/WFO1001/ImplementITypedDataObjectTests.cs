// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.Analyzers.Diagnostics;
using System.Windows.Forms.CSharp.Analyzers.ImplementITypedDataObject;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests hit OutOfMemoryException on x86 due to memory-mapped NuGet package extraction")]
public sealed class ImplementITypedDataObjectTests
{
    private const string DiagnosticId = DiagnosticIDs.ImplementITypedDataObject;

    [Fact]
    public async Task UntypedInterface()
    {
        // internal class UntypedInterface :IDataObject
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await RaiseTheWarning(
            input,
            [
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(8, 16, 8, 16 + nameof(UntypedInterface).Length)
                    .WithArguments(nameof(UntypedInterface))
            ]);
    }

    [Fact]
    public async Task DerivedFromUntyped()
    {
        // internal class DerivedFromUntyped : UntypedInterface
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await RaiseTheWarning(
            input,
            [
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(8, 23, 8, 23 + nameof(DerivedFromUntyped).Length)
                    .WithArguments(nameof(DerivedFromUntyped)),
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(13, 16, 13, 16 + nameof(UntypedInterface).Length)
                    .WithArguments(nameof(UntypedInterface)),
            ]);
    }

    [Fact]
    public async Task UntypedWithAlias()
    {
        // internal class UntypedWithAlias : IManagedDataObject
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await RaiseTheWarning(
            input,
            [
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(8, 16, 8, 16 + nameof(UntypedWithAlias).Length)
                    .WithArguments(nameof(UntypedWithAlias))
            ]);
    }

    [Fact]
    public async Task UntypedWithNamespace()
    {
        // internal class UntypedWithNamespace :Forms.IDataObject
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await RaiseTheWarning(
            input,
            [
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(8, 16, 8, 16 + nameof(UntypedWithNamespace).Length)
                    .WithArguments(nameof(UntypedWithNamespace))
            ]);
    }

    [Fact]
    public async Task UntypedUnimplemented()
    {
        // internal class UntypedUnimplemented :IDataObject
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await RaiseTheWarning(input,
            [
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(8, 16, 8, 16 + nameof(UntypedUnimplemented).Length)
                    .WithArguments(nameof(UntypedUnimplemented)),
                DiagnosticResult.CompilerError("CS0535")
                    .WithSpan(8, 39, 8, 39 + "IDataObject".Length)
                    .WithArguments($"System.Windows.Forms.Analyzers.CSharp.Tests.{nameof(UntypedUnimplemented)}", "System.Windows.Forms.IDataObject.GetData(string, bool)"),
            ]);
    }

    [Fact]
    public async Task TypedInterface()
    {
        // internal class TypedInterface :ITypedDataObject
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await NoWarning(input);
    }

    [Fact]
    public async Task TypedWithNamespace()
    {
        // internal class TypedWithNamespace : Forms.ITypedDataObject
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await NoWarning(input);
    }

    [Fact]
    public async Task TypedWithAlias()
    {
        // internal class TypedWithAlias : IManagedDataObject, System.Windows.Forms.IDataObject
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await NoWarning(input);
    }

    [Fact]
    public async Task TwoInterfaces()
    {
        // internal class TwoInterfaces :IDataObject, ITypedDataObject
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await NoWarning(input);
    }

    [Fact]
    public async Task UnrelatedIDataObject()
    {
        // Name collision, this analyzer is not applicable
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await NoWarning(input);
    }

    [Fact]
    public async Task InheritedFromTypedBase()
    {
        // Classes that inherit ITypedDataObject from a typed base class
        // are already typed, whether they rely on inheritance alone or re-list IDataObject themselves.
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await NoWarning(input);
    }

    [Fact]
    public async Task UntypedBaseDerivations()
    {
        // The untyped base and a derived class that re-lists IDataObject both warn, while a derived
        // class that adds ITypedDataObject on top of the untyped base is typed and does not warn.
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await RaiseTheWarning(
            input,
            [
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(7, 16, 7, 16 + "RelistsIDataObject".Length)
                    .WithArguments("RelistsIDataObject"),
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(23, 16, 23, 16 + "UntypedBase".Length)
                    .WithArguments("UntypedBase"),
            ]);
    }

    [Fact]
    public async Task InterfaceInheritance()
    {
        // Interfaces are not reported. A class implementing an interface that extends IDataObject warns,
        // while a class implementing an interface that extends ITypedDataObject does not.
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await RaiseTheWarning(
            input,
            [
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(15, 16, 15, 16 + "ExtendedImplementation".Length)
                    .WithArguments("ExtendedImplementation"),
            ]);
    }

    [Fact]
    public async Task QualifiedAndAliasedNames()
    {
        // Outside the System.Windows.Forms namespace, global:: qualification and a namespace alias resolve
        // to the WinForms interfaces: the untyped classes warn and the typed class does not.
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await RaiseTheWarning(
            input,
            [
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(8, 16, 8, 16 + "GlobalQualified".Length)
                    .WithArguments("GlobalQualified"),
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(24, 16, 24, 16 + "NamespaceAliasQualified".Length)
                    .WithArguments("NamespaceAliasQualified"),
            ]);
    }

    [Fact]
    public async Task LookalikeInterfaces()
    {
        // Interfaces named IDataObject and ITypedDataObject in a namespace that merely ends with
        // System.Windows.Forms are not the WinForms interfaces: implementing the lookalike IDataObject does
        // not warn, and a lookalike ITypedDataObject does not silence the warning for the real IDataObject.
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await RaiseTheWarning(
            input,
            [
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(25, 20, 25, 20 + "RealWithLookalikeTyped".Length)
                    .WithArguments("RealWithLookalikeTyped"),
            ]);
    }

    [Fact]
    public async Task PartialNestedAndGenericDeclarations()
    {
        // Only the partial declaration that lists IDataObject is reported, not the partial declaration
        // without a base list. Nested and generic classes are reported on their identifier only, and the
        // containing class is not reported.
        string input = await TestFileLoader.GetCSAnalyzerTestCodeAsync();
        await RaiseTheWarning(
            input,
            [
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(15, 24, 15, 24 + "PartialUntyped".Length)
                    .WithArguments("PartialUntyped"),
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(27, 20, 27, 20 + "NestedUntyped".Length)
                    .WithArguments("NestedUntyped"),
                DiagnosticResult.CompilerWarning(DiagnosticId)
                    .WithSpan(44, 16, 44, 16 + "GenericUntyped".Length)
                    .WithArguments("GenericUntyped"),
            ]);
    }

    private static async Task RaiseTheWarning(string input, List<DiagnosticResult> diagnostics)
    {
        var context = CreateContext(input);
        context.TestState.ExpectedDiagnostics.AddRange(diagnostics);

        await context.RunAsync().ConfigureAwait(false);
    }

    private static async Task NoWarning(string input) => await CreateContext(input).RunAsync().ConfigureAwait(false);

    private static CSharpAnalyzerTest<ImplementITypedDataObjectAnalyzer, DefaultVerifier> CreateContext(string input)
    {
        Assert.NotNull(CurrentReferences.NetCoreAppReferences);
        Assert.True(File.Exists(CurrentReferences.WinFormsRefPath));

        AnalyzerTestCase testCase = new(
            CurrentReferences.NetCoreAppReferences,
            new AnalyzerTestSource("Test0.cs", input))
        {
            OutputKind = OutputKind.DynamicallyLinkedLibrary
        };

        testCase.AdditionalReferences.Add(CurrentReferences.WinFormsRefPath);

        return AnalyzerTestFactory.CreateCSharpAnalyzerTest
            <ImplementITypedDataObjectAnalyzer>(testCase);
    }
}
