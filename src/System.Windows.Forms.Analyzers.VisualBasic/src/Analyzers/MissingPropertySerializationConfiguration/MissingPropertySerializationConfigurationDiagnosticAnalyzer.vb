' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports System.ComponentModel
Imports System.Windows.Forms.Analyzers
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Diagnostics

Namespace Global.System.Windows.Forms.VisualBasic.Analyzers.MissingPropertySerializationConfiguration

    <DiagnosticAnalyzer(LanguageNames.VisualBasic)>
    Public Class MissingPropertySerializationConfigurationAnalyzer
        Inherits DiagnosticAnalyzer

        Public Overrides ReadOnly Property SupportedDiagnostics As ImmutableArray(Of DiagnosticDescriptor)
            Get
                Return ImmutableArray.Create(s_missingPropertySerializationConfiguration)
            End Get
        End Property

        Public Overrides Sub Initialize(context As AnalysisContext)
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None)
            context.EnableConcurrentExecution()
            context.RegisterSymbolAction(AddressOf AnalyzeSymbol, SymbolKind.Property)
        End Sub

        Private Shared Sub AnalyzeSymbol(context As SymbolAnalysisContext)

            ' We analyze only properties.
            Dim propertySymbol As IPropertySymbol = TryCast(context.Symbol, IPropertySymbol)
            If propertySymbol Is Nothing Then
                Return
            End If

            ' A property of System.ComponentModel.ISite we never flag.
            If propertySymbol.Type.Name = NameOf(ISite) AndAlso
               propertySymbol.Type.ContainingNamespace.ToString() = "System.ComponentModel" Then
                Return
            End If

            ' If the property is part of any interface named IComponent, we're out.
            If propertySymbol.ContainingType.Name = NameOf(IComponent) Then
                Return
            End If

            ' Does the property belong to a class which implements the System.ComponentModel.IComponent interface?
            If propertySymbol.ContainingType Is Nothing OrElse
               Not propertySymbol.ContainingType.AllInterfaces.Any(
                Function(i) i.Name = NameOf(IComponent) AndAlso
                          i.ContainingNamespace IsNot Nothing AndAlso
                          i.ContainingNamespace.ToString() = "System.ComponentModel") Then
                Return
            End If

            ' Skip static properties since they are not serialized by the designer
            If propertySymbol.IsStatic Then
                Return
            End If

            ' Is the property read/write, at least internal, and doesn't have a private setter?
            If propertySymbol.SetMethod Is Nothing OrElse
               propertySymbol.SetMethod.DeclaredAccessibility = Accessibility.Private OrElse
               propertySymbol.DeclaredAccessibility < Accessibility.Internal Then
                Return
            End If

            ' Skip overridden properties since the base property should already have the appropriate serialization configuration
            If propertySymbol.IsOverride Then
                Return
            End If

            ' Is the property attributed with DesignerSerializationVisibility or DefaultValue?
            If SerializationIntentFacts.HasSerializationAttribute(propertySymbol, context.Compilation) Then

                Return
            End If

            ' ShouldSerialize expresses serialization intent without requiring a Reset method.
            If Not SerializationIntentFacts.HasShouldSerializeMethod(propertySymbol) Then

                ' For ALL such other symbols, produce a diagnostic.
                Dim diagnostic As Diagnostic = Diagnostic.Create(
                    descriptor:=s_missingPropertySerializationConfiguration,
                    location:=propertySymbol.Locations(0),
                    propertySymbol.Name)

                context.ReportDiagnostic(diagnostic)
            End If
        End Sub
    End Class
End Namespace
