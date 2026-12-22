// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Immutable;
using System.Windows.Forms.CSharp.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace System.Windows.Forms.CSharp.Analyzers.AvoidPassingTaskWithoutCancellationToken;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class AvoidPassingTaskWithoutCancellationTokenAnalyzer : DiagnosticAnalyzer
{
    private const string InvokeAsyncString = "InvokeAsync";
    private const string TaskString = "Task";
    private const string ValueTaskString = "ValueTask";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
        => [CSharpDiagnosticDescriptors.s_avoidPassingFuncReturningTaskWithoutCancellationToken];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocationExpr = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocationExpr).Symbol is not IMethodSymbol methodSymbol
            || methodSymbol.Name != InvokeAsyncString
            || methodSymbol.Parameters.Length != 2)
        {
            return;
        }

        IParameterSymbol funcParameter = methodSymbol.Parameters[0];

        // Inherited calls still bind to Control's declaration, not to the receiver's derived type.
        if (!SymbolEqualityComparer.Default.Equals(
                methodSymbol.ContainingType,
                context.Compilation.GetTypeByMetadataName("System.Windows.Forms.Control"))
            || funcParameter.Type is not INamedTypeSymbol funcType
            || !SymbolEqualityComparer.Default.Equals(
                funcType.OriginalDefinition,
                context.Compilation.GetTypeByMetadataName("System.Func`1"))
            || !SymbolEqualityComparer.Default.Equals(
                methodSymbol.Parameters[1].Type,
                context.Compilation.GetTypeByMetadataName("System.Threading.CancellationToken")))
        {
            return;
        }

        if (funcType.DelegateInvokeMethod?.ReturnType is INamedTypeSymbol returnType
            && returnType.Name is TaskString or ValueTaskString
            && (SymbolEqualityComparer.Default.Equals(
                    returnType.OriginalDefinition,
                    context.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task"))
                || SymbolEqualityComparer.Default.Equals(
                    returnType.OriginalDefinition,
                    context.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task`1"))
                || SymbolEqualityComparer.Default.Equals(
                    returnType.OriginalDefinition,
                    context.Compilation.GetTypeByMetadataName("System.Threading.Tasks.ValueTask"))
                || SymbolEqualityComparer.Default.Equals(
                    returnType.OriginalDefinition,
                    context.Compilation.GetTypeByMetadataName("System.Threading.Tasks.ValueTask`1"))))
        {
            Diagnostic diagnostic = Diagnostic.Create(
                CSharpDiagnosticDescriptors.s_avoidPassingFuncReturningTaskWithoutCancellationToken,
                invocationExpr.GetLocation());

            context.ReportDiagnostic(diagnostic);
        }
    }
}
