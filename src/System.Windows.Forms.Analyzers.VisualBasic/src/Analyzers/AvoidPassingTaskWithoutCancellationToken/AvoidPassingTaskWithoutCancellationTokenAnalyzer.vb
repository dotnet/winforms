' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Collections.Immutable
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Diagnostics
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace Global.System.Windows.Forms.VisualBasic.Analyzers.AvoidPassingTaskWithoutCancellationToken

    <DiagnosticAnalyzer(LanguageNames.VisualBasic)>
    Public Class AvoidPassingTaskWithoutCancellationTokenAnalyzer
        Inherits DiagnosticAnalyzer

        Private Const InvokeAsyncString As String = "InvokeAsync"
        Private Const TaskString As String = "Task"
        Private Const ValueTaskString As String = "ValueTask"

        Public Overrides ReadOnly Property SupportedDiagnostics As ImmutableArray(Of DiagnosticDescriptor)
            Get
                Return ImmutableArray.Create(s_avoidFuncReturningTaskWithoutCancellationToken)
            End Get
        End Property

        Public Overrides Sub Initialize(context As AnalysisContext)
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None)
            context.EnableConcurrentExecution()
            context.RegisterSyntaxNodeAction(AddressOf AnalyzeInvocation, SyntaxKind.InvocationExpression)
        End Sub

        Private Sub AnalyzeInvocation(context As SyntaxNodeAnalysisContext)
            Dim invocationExpr = DirectCast(context.Node, InvocationExpressionSyntax)
            Dim methodSymbol = TryCast(context.SemanticModel.GetSymbolInfo(invocationExpr).Symbol, IMethodSymbol)

            If methodSymbol Is Nothing OrElse methodSymbol.Name <> InvokeAsyncString OrElse methodSymbol.Parameters.Length <> 2 Then
                Return
            End If

            Dim funcParameter As IParameterSymbol = methodSymbol.Parameters(0)

            If Not (TypeOf funcParameter.Type Is INamedTypeSymbol) Then
                Return
            End If

            Dim funcType = DirectCast(funcParameter.Type, INamedTypeSymbol)

            ' Inherited calls still bind to Control's declaration, not to the receiver's derived type.
            If Not SymbolEqualityComparer.Default.Equals(
                    methodSymbol.ContainingType,
                    context.Compilation.GetTypeByMetadataName("System.Windows.Forms.Control")) OrElse
                Not SymbolEqualityComparer.Default.Equals(
                    funcType.OriginalDefinition,
                    context.Compilation.GetTypeByMetadataName("System.Func`1")) OrElse
                Not SymbolEqualityComparer.Default.Equals(
                    methodSymbol.Parameters(1).Type,
                    context.Compilation.GetTypeByMetadataName("System.Threading.CancellationToken")) Then
                Return
            End If

            If funcType.DelegateInvokeMethod?.ReturnType IsNot Nothing Then
                Dim returnType = TryCast(funcType.DelegateInvokeMethod.ReturnType, INamedTypeSymbol)

                If returnType IsNot Nothing AndAlso
                    (returnType.Name = TaskString OrElse returnType.Name = ValueTaskString) AndAlso
                    (SymbolEqualityComparer.Default.Equals(
                        returnType.OriginalDefinition,
                        context.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task")) OrElse
                    SymbolEqualityComparer.Default.Equals(
                        returnType.OriginalDefinition,
                        context.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task`1")) OrElse
                    SymbolEqualityComparer.Default.Equals(
                        returnType.OriginalDefinition,
                        context.Compilation.GetTypeByMetadataName("System.Threading.Tasks.ValueTask")) OrElse
                    SymbolEqualityComparer.Default.Equals(
                        returnType.OriginalDefinition,
                        context.Compilation.GetTypeByMetadataName("System.Threading.Tasks.ValueTask`1"))) Then
                    Dim diagnostic As Diagnostic = Diagnostic.Create(
                        s_avoidFuncReturningTaskWithoutCancellationToken,
                        invocationExpr.GetLocation())

                    context.ReportDiagnostic(diagnostic)
                End If
            End If
        End Sub
    End Class
End Namespace
