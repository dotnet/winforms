' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Windows.Forms.Analyzers.Diagnostics
Imports System.Windows.Forms.VisualBasic.Analyzers.ImplementITypedDataObjectInAdditionToIDataObject
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Microsoft.CodeAnalysis.VisualBasic.Testing
Imports Xunit

<ForceGC()>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests hit OutOfMemoryException on x86 due to memory-mapped NuGet package extraction")>
Public NotInheritable Class ImplementITypedDataObjectTests

    Private Const DiagnosticId As String = DiagnosticIDs.ImplementITypedDataObject

    <Fact>
    Public Async Function UntypedInterface() As Task
        ' internal class UntypedInterface :IDataObject
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await RaiseTheWarning(input, New List(Of DiagnosticResult) From {
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(8, 18, 8, 18 + NameOf(UntypedInterface).Length) _
                .WithArguments(NameOf(UntypedInterface))
        })
    End Function

    <Fact>
    Public Async Function DerivedFromUntyped() As Task
        ' internal class DerivedFromUntyped : UntypedInterface
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await RaiseTheWarning(input, New List(Of DiagnosticResult) From {
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(8, 33, 8, 33 + NameOf(DerivedFromUntyped).Length) _
                .WithArguments(NameOf(DerivedFromUntyped)),
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(15, 18, 15, 18 + NameOf(UntypedInterface).Length) _
                .WithArguments(NameOf(UntypedInterface))
        })
    End Function

    <Fact>
    Public Async Function UntypedWithAlias() As Task
        ' internal class UntypedWithAlias : IManagedDataObject
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await RaiseTheWarning(input, New List(Of DiagnosticResult) From {
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(8, 18, 8, 18 + NameOf(UntypedWithAlias).Length) _
                .WithArguments(NameOf(UntypedWithAlias))
        })
    End Function

    <Fact>
    Public Async Function UntypedWithNamespace() As Task
        ' internal class UntypedWithNamespace :Forms.IDataObject
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await RaiseTheWarning(input, New List(Of DiagnosticResult) From {
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(8, 18, 8, 18 + NameOf(UntypedWithNamespace).Length) _
                .WithArguments(NameOf(UntypedWithNamespace))
        })
    End Function

    <Fact>
    Public Async Function UntypedUnimplemented() As Task
        ' internal class UntypedUnimplemented :IDataObject
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await RaiseTheWarning(input, New List(Of DiagnosticResult) From {
            DiagnosticResult.CompilerWarning(DiagnosticId) _
                .WithSpan(9, 18, 9, 18 + NameOf(UntypedUnimplemented).Length) _
                .WithArguments(NameOf(UntypedUnimplemented)),
            DiagnosticResult.CompilerError("BC30149").WithSpan(10, 20, 10, 31) _
                .WithArguments("Class", "UntypedUnimplemented", "Function GetData(format As String, autoConvert As Boolean) As Object", "IDataObject")
        })
    End Function

    <Fact>
    Public Async Function TypedInterface() As Task
        ' internal class TypedInterface :ITypedDataObject
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await NoWarning(input)
    End Function

    <Fact>
    Public Async Function TypedWithNamespace() As Task
        ' internal class TypedWithNamespace : Forms.ITypedDataObject
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await NoWarning(input)
    End Function

    <Fact>
    Public Async Function TypedWithAlias() As Task
        ' internal class TypedWithAlias : IManagedDataObject, System.Windows.Forms.IDataObject
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await NoWarning(input)
    End Function

    <Fact>
    Public Async Function TwoInterfaces() As Task
        ' internal class TwoInterfaces :IDataObject, ITypedDataObject
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await NoWarning(input)
    End Function

    <Fact>
    Public Async Function UnrelatedIDataObject() As Task
        ' Name collision, this analyzer is not applicable
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await NoWarning(input)
    End Function

    <Fact>
    Public Async Function InheritedFromTypedBase() As Task
        ' Classes that inherit ITypedDataObject from a typed base class
        ' are already typed, whether they rely on inheritance alone or re-list IDataObject themselves.
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await NoWarning(input)
    End Function

    <Fact>
    Public Async Function UntypedBaseDerivations() As Task
        ' The untyped base and a derived class that re-lists IDataObject both warn, while a derived
        ' class that adds ITypedDataObject on top of the untyped base is typed and does not warn.
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await RaiseTheWarning(input, New List(Of DiagnosticResult) From {
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(7, 18, 7, 18 + "RelistsIDataObject".Length) _
                .WithArguments("RelistsIDataObject"),
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(33, 18, 33, 18 + "UntypedBase".Length) _
                .WithArguments("UntypedBase")
        })
    End Function

    <Fact>
    Public Async Function InterfaceInheritance() As Task
        ' Interfaces are not reported. A class implementing an interface that inherits IDataObject warns,
        ' while a class implementing an interface that inherits ITypedDataObject does not.
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await RaiseTheWarning(input, New List(Of DiagnosticResult) From {
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(15, 18, 15, 18 + "ExtendedImplementation".Length) _
                .WithArguments("ExtendedImplementation")
        })
    End Function

    <Fact>
    Public Async Function QualifiedAndAliasedNames() As Task
        ' Outside the System.Windows.Forms namespace, Global qualification and a namespace alias resolve
        ' to the WinForms interfaces: the untyped classes warn and the typed class does not.
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await RaiseTheWarning(input, New List(Of DiagnosticResult) From {
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(8, 18, 8, 18 + "GlobalQualified".Length) _
                .WithArguments("GlobalQualified"),
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(56, 18, 56, 18 + "NamespaceAliasQualified".Length) _
                .WithArguments("NamespaceAliasQualified")
        })
    End Function

    <Fact>
    Public Async Function LookalikeInterfaces() As Task
        ' Interfaces named IDataObject and ITypedDataObject in a namespace that merely ends with
        ' System.Windows.Forms are not the WinForms interfaces: implementing the lookalike IDataObject does
        ' not warn, and a lookalike ITypedDataObject does not silence the warning for the real IDataObject.
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await RaiseTheWarning(input, New List(Of DiagnosticResult) From {
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(26, 18, 26, 18 + "RealWithLookalikeTyped".Length) _
                .WithArguments("RealWithLookalikeTyped")
        })
    End Function

    <Fact>
    Public Async Function PartialNestedAndGenericDeclarations() As Task
        ' Only the partial declaration that lists IDataObject is reported, not the partial declaration
        ' without an Implements or Inherits statement. Nested and generic classes are reported on their
        ' identifier only, and the containing class is not reported.
        Dim input As String = Await TestFileLoader.GetVBAnalyzerTestCodeAsync()
        Await RaiseTheWarning(input, New List(Of DiagnosticResult) From {
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(28, 26, 28, 26 + "PartialUntyped".Length) _
                .WithArguments("PartialUntyped"),
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(58, 22, 58, 22 + "NestedUntyped".Length) _
                .WithArguments("NestedUntyped"),
            DiagnosticResult.CompilerWarning(DiagnosticId).WithSpan(108, 18, 108, 18 + "GenericUntyped".Length) _
                .WithArguments("GenericUntyped")
        })
    End Function

    Private Shared Async Function RaiseTheWarning(input As String, diagnostics As List(Of DiagnosticResult)) As Task
        Dim context = CreateContext(input)
        context.TestState.ExpectedDiagnostics.AddRange(diagnostics)

        Await context.RunAsync().ConfigureAwait(False)
    End Function

    Private Shared Async Function NoWarning(input As String) As Task
        Await CreateContext(input).RunAsync().ConfigureAwait(False)
    End Function

    Private Shared Function CreateContext(input As String) As VisualBasicAnalyzerTest(Of ImplementITypedDataObjectInAdditionToIDataObjectAnalyzer, DefaultVerifier)
        Assert.NotNull(CurrentReferences.NetCoreAppReferences)
        Assert.NotNull(CurrentReferences.WinFormsRefPath)

        Dim testCase As New AnalyzerTestCase(
            CurrentReferences.NetCoreAppReferences,
            New AnalyzerTestSource("Test0.vb", input)) With
            {
                .OutputKind = OutputKind.DynamicallyLinkedLibrary
            }

        testCase.AdditionalReferences.Add(CurrentReferences.WinFormsRefPath)

        Return AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of ImplementITypedDataObjectInAdditionToIDataObjectAnalyzer)(testCase)
    End Function

End Class
