Imports System.Windows.Forms.VisualBasic.Analyzers.MissingPropertySerializationConfiguration
Imports System.Windows.Forms.VisualBasic.CodeFixes.AddDesignerSerializationVisibility
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Testing
Imports Xunit

<ForceGC()>
<SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests hit OutOfMemoryException on x86 due to memory-mapped NuGet package extraction")>
Public Class ControlPropertySerializationDiagnosticAnalyzerTest

    Private Const ProblematicCode As String =
"Imports System.Drawing
Imports System.Windows.Forms

Namespace VBControls

    Public Module Program
        Public Sub Main()
            Dim control As New ScalableControl()

            control.ScaleFactor = 1.5F
            control.ScaledSize = New SizeF(100, 100)
            control.ScaledLocation = New PointF(10, 10)
        End Sub
    End Module

    Public Class ScalableControl
        Inherits System.Windows.Forms.Control

        private _scaledSize as SizeF

        Public Property [|ScaleFactor|] As Single = 1.0F

        ''' <Summary>
        '''  Sets or gets the scaled size of some foo bar thing.
        ''' </Summary>
        <System.ComponentModel.Description(""Sets or gets the scaled size of some foo bar thing."")>
        Public Property [|ScaledSize|] As SizeF
            Get
                Return _scaledSize
            End Get
            Set(value As SizeF)
                _scaledSize = value
            End Set
        End Property

        ''' <Summary>
        '''  Sets or gets the scaled location of some foo bar thing.
        ''' </Summary>
        Public Property [|ScaledLocation|] As PointF
    End Class

End Namespace
"

    Private Const CorrectCode As String =
"Imports System.ComponentModel
Imports System.Drawing
Imports System.Windows.Forms

Namespace VBControls

    Public Module Program
        Public Sub Main()
            Dim control As New ScalableControl()

            control.ScaleFactor = 1.5F
            control.ScaledSize = New SizeF(100, 100)
            control.ScaledLocation = New PointF(10, 10)
        End Sub
    End Module

    Public Class ScalableControl
        Inherits System.Windows.Forms.Control

        private _scaledSize as SizeF

        <DefaultValue(1.0F)>
        Public Property ScaleFactor As Single = 1.0F

        ''' <Summary>
        '''  Sets or gets the scaled size of some foo bar thing.
        ''' </Summary>
        <System.ComponentModel.Description(""Sets or gets the scaled size of some foo bar thing."")>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property ScaledSize As SizeF
            Get
                Return _scaledSize
            End Get
            Set(value As SizeF)
                _scaledSize = value
            End Set
        End Property

        ''' <Summary>
        '''  Sets or gets the scaled location of some foo bar thing.
        ''' </Summary>
        Public Property ScaledLocation As PointF

        Private Function ShouldSerializeScaledLocation as Boolean
            Return False
        End Function
    End Class
End Namespace
"

    Private Const FixedCode As String =
"Imports System.Drawing
Imports System.Windows.Forms
Imports System.ComponentModel

Namespace VBControls

    Public Module Program
        Public Sub Main()
            Dim control As New ScalableControl()

            control.ScaleFactor = 1.5F
            control.ScaledSize = New SizeF(100, 100)
            control.ScaledLocation = New PointF(10, 10)
        End Sub
    End Module

    Public Class ScalableControl
        Inherits System.Windows.Forms.Control

        private _scaledSize as SizeF

        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property ScaleFactor As Single = 1.0F

        ''' <Summary>
        '''  Sets or gets the scaled size of some foo bar thing.
        ''' </Summary>
        <System.ComponentModel.Description(""Sets or gets the scaled size of some foo bar thing."")>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property ScaledSize As SizeF
            Get
                Return _scaledSize
            End Get
            Set(value As SizeF)
                _scaledSize = value
            End Set
        End Property

        ''' <Summary>
        '''  Sets or gets the scaled location of some foo bar thing.
        ''' </Summary>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property ScaledLocation As PointF
    End Class

End Namespace
"

    ' We are testing the analyzer with all versions of the .NET SDK from 6.0 on.
    Public Shared Iterator Function GetReferenceAssemblies() As IEnumerable(Of TheoryDataRow(Of ReferenceAssemblies))
        Yield New TheoryDataRow(Of ReferenceAssemblies)(ReferenceAssemblies.Net.Net60Windows)
        Yield New TheoryDataRow(Of ReferenceAssemblies)(ReferenceAssemblies.Net.Net70Windows)
        Yield New TheoryDataRow(Of ReferenceAssemblies)(ReferenceAssemblies.Net.Net80Windows)
        Yield New TheoryDataRow(Of ReferenceAssemblies)(ReferenceAssemblies.Net.Net90Windows)
    End Function

    <Theory>
    <MemberData(NameOf(GetReferenceAssemblies))>
    Public Async Function VB_MissingControlPropertySerializationConfigurationAnalyzer(referenceAssemblies As ReferenceAssemblies) As Task
        Dim testCase As New AnalyzerTestCase(
            referenceAssemblies,
            New AnalyzerTestSource("Test0.vb", ProblematicCode)) With
            {
                .OutputKind = OutputKind.WindowsApplication
            }

        Dim context = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of MissingPropertySerializationConfigurationAnalyzer)(testCase)

        Await context.RunAsync().ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Theory>
    <MemberData(NameOf(GetReferenceAssemblies))>
    Public Async Function VB_ControlPropertySerializationConfigurationAnalyzer(referenceAssemblies As ReferenceAssemblies) As Task
        Dim testCase As New AnalyzerTestCase(
            referenceAssemblies,
            New AnalyzerTestSource("Test0.vb", CorrectCode)) With
            {
                .OutputKind = OutputKind.WindowsApplication
            }

        Dim context = AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of MissingPropertySerializationConfigurationAnalyzer)(testCase)

        Await context.RunAsync().ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Theory>
    <MemberData(NameOf(GetReferenceAssemblies))>
    Public Async Function VB_AddDesignerSerializationVisibilityCodeFix(referenceAssemblies As ReferenceAssemblies) As Task
        ' Fix All adds the attribute to every flagged property in a single pass.
        Dim testCase As New AnalyzerTestCase(
            referenceAssemblies,
            New AnalyzerTestSource("Test0.vb", ProblematicCode)) With
            {
                .OutputKind = OutputKind.WindowsApplication,
                .NumberOfFixAllIterations = 1
            }

        testCase.FixedSources.Add(New AnalyzerTestSource("Test0.vb", FixedCode))

        Dim context = AnalyzerTestFactory.CreateVisualBasicCodeFixTest(
            Of MissingPropertySerializationConfigurationAnalyzer,
               AddDesignerSerializationVisibilityCodeFixProvider)(testCase)

        Await context.RunAsync().ConfigureAwait(continueOnCapturedContext:=True)
    End Function

    <Fact>
    Public Async Function VB_MissingPropertySerializationConfiguration_EffectiveComponentImplementations_ReportDiagnostic() As Task
        ' Writable properties without serialization intent are reported on classes that implement
        ' System.ComponentModel.IComponent directly, through the Component base class, or through an
        ' interface that inherits IComponent. Friend and Protected Friend properties are eligible too,
        ' while the ISite-typed Site implementation stays silent.
        Const source As String = "
Imports System
Imports System.ComponentModel

Namespace Components

    Public Class DirectComponent
        Implements IComponent

        Public Property Site As ISite Implements IComponent.Site

        Public Event Disposed As EventHandler Implements IComponent.Disposed

        Public Sub Dispose() Implements IDisposable.Dispose
        End Sub

        Public Property {|#0:DirectValue|} As Integer
    End Class

    Public Class DerivedComponent
        Inherits Component

        Public Property {|#1:DerivedValue|} As String
    End Class

    Public Interface IExtendedComponent
        Inherits IComponent
    End Interface

    Public Class IndirectComponent
        Implements IExtendedComponent

        Public Property Site As ISite Implements IComponent.Site

        Public Event Disposed As EventHandler Implements IComponent.Disposed

        Public Sub Dispose() Implements IDisposable.Dispose
        End Sub

        Friend Property {|#2:InternalValue|} As Integer

        Protected Friend Property {|#3:ProtectedInternalValue|} As Integer
    End Class
End Namespace
"

        Dim testCase As New AnalyzerTestCase(
            ReferenceAssemblies.Net.Net90,
            New AnalyzerTestSource("Components.vb", source))

        testCase.ExpectedDiagnostics.AddRange(
        {
            MissingSerializationConfiguration(0, "DirectValue"),
            MissingSerializationConfiguration(1, "DerivedValue"),
            MissingSerializationConfiguration(2, "InternalValue"),
            MissingSerializationConfiguration(3, "ProtectedInternalValue")
        })

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of MissingPropertySerializationConfigurationAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    <Fact>
    Public Async Function VB_MissingPropertySerializationConfiguration_FilteredProperties_ReportOnlyEligibleProperties() As Task
        ' Each component class contains one eligible marker property, so silence on its other properties
        ' comes from the analyzer's property filters: Shared, ReadOnly, Protected, Private, Private
        ' Protected, System.ComponentModel.ISite-typed, and Overrides properties. A property typed as an ISite
        ' from another namespace is still reported. Plain classes, classes implementing a lookalike
        ' IComponent from another namespace, and properties declared on an interface named IComponent
        ' are never reported.
        Const source As String = "
Imports System.ComponentModel

Namespace Components

    Public Class FilteredComponent
        Inherits Component

        Public Property {|#0:Marker|} As Integer

        Public Shared Property SharedValue As Integer

        Public ReadOnly Property ReadOnlyValue As Integer

        Protected Property ProtectedValue As Integer

        Private Property PrivateValue As Integer

        Private Protected Property PrivateProtectedValue As Integer

        Public Property HostSite As ISite

        Public Property {|#2:LookalikeSite|} As Lookalikes.ISite
    End Class

    Public Class BaseComponent
        Inherits Component

        <DefaultValue(0)>
        Public Overridable Property Amount As Integer
    End Class

    Public Class OverridingComponent
        Inherits BaseComponent

        Public Overrides Property Amount As Integer
            Get
                Return 0
            End Get
            Set(value As Integer)
            End Set
        End Property

        Public Property {|#1:OverridingMarker|} As Integer
    End Class

    Public Class PlainSettings
        Public Property Value As Integer
    End Class
End Namespace

Namespace Lookalikes

    Public Interface ISite
    End Interface

    Public Interface IComponent
        Property Value As Integer
    End Interface

    Public Class LookalikeComponent
        Implements IComponent

        Public Property Value As Integer Implements IComponent.Value
    End Class
End Namespace

Namespace Extensions

    Public Interface IComponent
        Inherits System.ComponentModel.IComponent

        Property ExtraValue As Integer
    End Interface
End Namespace
"

        Dim testCase As New AnalyzerTestCase(
            ReferenceAssemblies.Net.Net90,
            New AnalyzerTestSource("Components.vb", source))

        testCase.ExpectedDiagnostics.AddRange(
        {
            MissingSerializationConfiguration(0, "Marker"),
            MissingSerializationConfiguration(1, "OverridingMarker"),
            MissingSerializationConfiguration(2, "LookalikeSite")
        })

        Await AnalyzerTestFactory.CreateVisualBasicAnalyzerTest(
            Of MissingPropertySerializationConfigurationAnalyzer)(testCase).
            RunAsync(TestContext.Current.CancellationToken)
    End Function

    Private Shared Function MissingSerializationConfiguration(markupKey As Integer, propertyName As String) As DiagnosticResult
        Return New DiagnosticResult("WFO1000", DiagnosticSeverity.Error).
            WithLocation(markupKey).
            WithArguments(propertyName)
    End Function
End Class
