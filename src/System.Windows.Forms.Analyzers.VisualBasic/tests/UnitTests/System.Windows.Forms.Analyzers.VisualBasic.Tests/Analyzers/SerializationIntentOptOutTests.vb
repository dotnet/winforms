' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Windows.Forms.VisualBasic.Analyzers.MissingPropertySerializationConfiguration
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

''' <summary>
'''  Verifies explicit and convention-based property serialization intent.
''' </summary>
<ForceGC>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests hit OutOfMemoryException on x86 due to memory-mapped NuGet package extraction")>
Public NotInheritable Class SerializationIntentOptOutTests

    <Theory>
    <InlineData("<DefaultValue(GetType(String), Nothing)>", False)>
    <InlineData("<System.ComponentModel.DefaultValue(GetType(Integer), ""0"")>", False)>
    <InlineData("<DefaultAlias(0)>", False)>
    <InlineData("<DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>", False)>
    <InlineData("<DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)>", False)>
    <InlineData("<DesignerSerializationVisibility(DesignerSerializationVisibility.Content)>", False)>
    <InlineData("<VisibilityAlias(DesignerSerializationVisibility.Hidden)>", False)>
    <InlineData("<CustomDefaultValue>", False)>
    <InlineData("<Unrelated.DefaultValue>", True)>
    <InlineData("<Unrelated.DesignerSerializationVisibility>", True)>
    <InlineData("<Browsable(False)>", True)>
    <InlineData("<ReadOnlyAttribute(True)>", True)>
    Public Async Function PropertyAttributes(attributes As String, reportsDiagnostic As Boolean) As Task
        ' Only genuine serialization attributes (including a derived DefaultValue) express intent.
        Dim aliasImport As String = If(attributes.Contains("DefaultAlias"),
            "Imports DefaultAlias = System.ComponentModel.DefaultValueAttribute",
            If(attributes.Contains("VisibilityAlias"),
                "Imports VisibilityAlias = System.ComponentModel.DesignerSerializationVisibilityAttribute", ""))
        Dim source As String = $"
Imports System
Imports System.ComponentModel
{aliasImport}

Public Class Sample
    Inherits Component
    {attributes}
    Public Property {{|#0:Value|}} As Integer
End Class

Public NotInheritable Class CustomDefaultValueAttribute
    Inherits DefaultValueAttribute
    Public Sub New()
        MyBase.New(0)
    End Sub
End Class

Namespace Unrelated
    Public NotInheritable Class DefaultValueAttribute
        Inherits Attribute
    End Class
    Public NotInheritable Class DesignerSerializationVisibilityAttribute
        Inherits Attribute
    End Class
End Namespace
"

        Await VerifyAsync(source, reportsDiagnostic)
    End Function

    <Theory>
    <InlineData("Private Function ShouldSerializeValue() As Boolean
Return False
End Function", False)>
    <InlineData("Protected Function ShouldSerializeValue() As Boolean
Return True
End Function", False)>
    <InlineData("Friend Function ShouldSerializeValue() As Boolean
Return False
End Function", False)>
    <InlineData("Public Function ShouldSerializeValue() As Boolean
Return True
End Function", False)>
    <InlineData("Private Shared Function ShouldSerializeValue() As Boolean
Return False
End Function", False)>
    <InlineData("Private Declare Function ShouldSerializeValue Lib ""serialization-hooks"" () As Boolean", False)>
    <InlineData("Private Declare Function ShouldSerializeValue Lib ""serialization-hooks"" () As Integer", True)>
    <InlineData("Private Declare Function ShouldSerializeValue Lib ""serialization-hooks"" (value As Integer) As Boolean", True)>
    <InlineData("Private Function ShouldSerializeValue() As Boolean
Return False
End Function
Private Sub ResetValue()
End Sub", False)>
    <InlineData("Private Function ShouldSerializeValue(value As Integer) As Boolean
Return False
End Function
Private Function ShouldSerializeValue() As Boolean
Return True
End Function", False)>
    <InlineData("Private Function ShouldSerializeValue() As Boolean
Return True
End Function
Private Function ShouldSerializeValue(value As Integer) As Boolean
Return False
End Function", False)>
    <InlineData("Private Sub ResetValue()
End Sub", True)>
    <InlineData("Private Sub ShouldSerializeValue()
End Sub", True)>
    <InlineData("Private Function ShouldSerializeValue() As Integer
Return 0
End Function", True)>
    <InlineData("Private Function ShouldSerializeValue() As Object
Return False
End Function", True)>
    <InlineData("Private Function ShouldSerializeValue() As Boolean?
Return False
End Function", True)>
    <InlineData("Private Function ShouldSerializeValue(value As Integer) As Boolean
Return False
End Function", True)>
    <InlineData("Private Function ShouldSerializeValue(Optional value As Integer = 0) As Boolean
Return False
End Function", True)>
    <InlineData("Private Function ShouldSerializeValue(ParamArray values As Integer()) As Boolean
Return False
End Function", True)>
    <InlineData("Private Function ShouldSerializeValue(ByRef value As Integer) As Boolean
Return False
End Function", True)>
    <InlineData("Private Function ShouldSerializeValue(Of T)() As Boolean
Return False
End Function", True)>
    <InlineData("Private Function ShouldSerializeValue(Of T)() As Boolean
Return False
End Function
Private Function ShouldSerializeValue() As Boolean
Return False
End Function", True)>
    <InlineData("Private Function ShouldSerializeValue() As Boolean
Return False
End Function
Private Function ShouldSerializeValue(Of T)() As Boolean
Return False
End Function", True)>
    <InlineData("Private Function ShouldSerializeOther() As Boolean
Return False
End Function", True)>
    <InlineData("Private Function shouldSerializeValue() As Boolean
Return False
End Function", True)>
    <InlineData("Private Function shouldSerializeValue(value As Integer) As Boolean
Return False
End Function
Private Function ShouldSerializeValue() As Boolean
Return False
End Function", True)>
    <InlineData("Private Function ShouldSerializeValue(value As Integer) As Boolean
Return False
End Function
Private Function shouldSerializeValue() As Boolean
Return False
End Function", False)>
    Public Async Function ConventionSignatures(members As String, reportsDiagnostic As Boolean) As Task
        ' A callable parameterless Boolean convention suffices without Reset, regardless of overload order.
        ' Native declarations are compiled only; their library is never loaded.
        Dim source As String = $"
Public Class Sample
    Inherits System.ComponentModel.Component
    Public Property {{|#0:Value|}} As Integer
    {members}
End Class
"

        Await VerifyAsync(source, reportsDiagnostic)
    End Function

    <Theory>
    <InlineData("DefaultValueAttribute")>
    <InlineData("DesignerSerializationVisibilityAttribute")>
    Public Async Function FrameworkNamedLookalikeDoesNotConfigureSerialization(attributeName As String) As Task
        ' A lexically enclosing source attribute can shadow the framework type without a compiler conflict.
        Dim source As String = $"
Namespace System.ComponentModel
    Public Class {attributeName}
        Inherits Global.System.Attribute
        Public Class Sample
            Inherits Component
            <{attributeName}>
            Public Property {{|#0:Value|}} As Integer
        End Class
    End Class
End Namespace
"

        Await VerifyAsync(source, reportsDiagnostic:=True)
    End Function

    <Theory>
    <InlineData("Friend", "", True)>
    <InlineData("Friend", "Private Function ShouldSerializeValue() As Boolean
Return False
End Function", False)>
    <InlineData("Friend", "Private Function ShouldSerializeValue() As Integer
Return 0
End Function", True)>
    <InlineData("Private", "", False)>
    <InlineData("Private", "Private Function ShouldSerializeValue() As Integer
Return 0
End Function", False)>
    Public Async Function SetterAccessibility(setterModifier As String, members As String, reportsDiagnostic As Boolean) As Task
        ' A Friend setter still needs intent; a private setter is excluded even with an invalid convention.
        Dim source As String = $"
Public Class Sample
    Inherits System.ComponentModel.Component
    Public Property {{|#0:Value|}} As Integer
        Get
            Return 0
        End Get
        {setterModifier} Set(value As Integer)
        End Set
    End Property
    {members}
End Class
"

        Await VerifyAsync(source, reportsDiagnostic)
    End Function

    <Theory>
    <InlineData("Public", False)>
    <InlineData("Protected", False)>
    <InlineData("Friend", False)>
    <InlineData("Private", True)>
    <InlineData("Public Shared", True)>
    <InlineData("Protected Shared", True)>
    Public Async Function InheritedConvention(accessibility As String, reportsDiagnostic As Boolean) As Task
        ' Reflection finds inherited instance conventions, but not private or Shared base methods.
        Dim source As String = $"
Public Class Parent
    Inherits System.ComponentModel.Component
    {accessibility} Function ShouldSerializeValue() As Boolean
        Return False
    End Function
End Class

Public Class Sample
    Inherits Parent
    Public Property {{|#0:Value|}} As Integer
End Class
"

        Await VerifyAsync(source, reportsDiagnostic)
    End Function

    <Theory>
    <InlineData("Private Shadows Function ShouldSerializeValue() As Integer
Return 0
End Function", True)>
    <InlineData("Private Overloads Function ShouldSerializeValue(value As Integer) As Boolean
Return False
End Function", False)>
    Public Async Function DerivedOverloadsRespectBaseSignature(members As String, reportsDiagnostic As Boolean) As Task
        ' A wrong-returning zero-argument method hides the base convention; a parameter overload does not.
        Dim source As String = $"
Public Class Parent
    Inherits System.ComponentModel.Component
    Protected Function ShouldSerializeValue() As Boolean
        Return False
    End Function
End Class

Public Class Sample
    Inherits Parent
    Public Property {{|#0:Value|}} As Integer
    {members}
End Class
"

        Await VerifyAsync(source, reportsDiagnostic)
    End Function

    <Fact>
    Public Async Function DerivedConventionDoesNotConfigureBaseDeclaration() As Task
        ' A convention added only by a derived class cannot configure the base class's own instances.
        Const Source As String = "
Public Class Parent
    Inherits System.ComponentModel.Component
    Public Property {|#0:Value|} As Integer
End Class

Public Class Sample
    Inherits Parent
    Private Function ShouldSerializeValue() As Boolean
        Return False
    End Function
End Class
"

        Await VerifyAsync(Source, reportsDiagnostic:=True)
    End Function

    <Fact>
    Public Async Function InterfaceAttributeDoesNotConfigureImplementation() As Task
        ' An attribute on an interface declaration is not an attribute on its implementing property.
        Const Source As String = "
Public Interface IValue
    <System.ComponentModel.DefaultValue(0)>
    Property Value As Integer
End Interface

Public Class Sample
    Inherits System.ComponentModel.Component
    Implements IValue
    Public Property {|#0:Value|} As Integer Implements IValue.Value
End Class
"

        Await VerifyAsync(Source, reportsDiagnostic:=True)
    End Function

    <Theory>
    <InlineData("Other", True)>
    <InlineData("ShouldSerializeValue", False)>
    Public Async Function InterfaceConventionUsesImplementationName(methodName As String, reportsDiagnostic As Boolean) As Task
        ' Implements preserves the implementation name rather than the interface name for reflection lookup.
        Dim source As String = $"
Public Interface ISerialization
    Function ShouldSerializeValue() As Boolean
End Interface

Public Class Sample
    Inherits System.ComponentModel.Component
    Implements ISerialization
    Public Property {{|#0:Value|}} As Integer
    Private Function {methodName}() As Boolean Implements ISerialization.ShouldSerializeValue
        Return False
    End Function
End Class
"

        Await VerifyAsync(source, reportsDiagnostic)
    End Function

    <Theory>
    <InlineData("ShouldSerializeValue", True)>
    <InlineData("ShouldSerializevalue", False)>
    Public Async Function ConventionUsesEmittedPropertyName(methodName As String, reportsDiagnostic As Boolean) As Task
        ' Overloads can inherit property metadata casing from a differently shaped base property.
        Dim source As String = $"
Public Class Parent
    Inherits System.ComponentModel.Component
    <System.ComponentModel.DefaultValue(0)>
    Public Property value(index As Integer) As Integer
        Get
            Return 0
        End Get
        Set(value As Integer)
        End Set
    End Property
End Class

Public Class Sample
    Inherits Parent
    Public Overloads Property {{|#0:Value|}} As Integer
    Private Function {methodName}() As Boolean
        Return False
    End Function
End Class
"

        Await VerifyAsync(source, reportsDiagnostic)
    End Function

    Private Shared Async Function VerifyAsync(source As String, reportsDiagnostic As Boolean) As Task
        Dim testCase As New AnalyzerTestCase(
            ReferenceAssemblies.Net.Net90Windows,
            New AnalyzerTestSource("SerializationIntent.vb", source))

        If reportsDiagnostic Then
            testCase.ExpectedDiagnostics.Add(
                New DiagnosticResult("WFO1000", DiagnosticSeverity.Error).
                    WithLocation(0).
                    WithArguments("Value"))
        End If

        Dim context = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of MissingPropertySerializationConfigurationAnalyzer)(testCase)
        context.CompilerDiagnostics = CompilerDiagnostics.All
        context.SolutionTransforms.Add(
            Function(solution, projectId) solution.WithProjectParseOptions(
                projectId,
                VisualBasicParseOptions.Default.WithDocumentationMode(DocumentationMode.Parse)))

        Await context.RunAsync(TestContext.Current.CancellationToken)
    End Function
End Class
