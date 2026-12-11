// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.Reflection;
using System.Runtime.Serialization;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Tests the diagnostic information preserved by CodeDOM serialization errors.
/// </summary>
public class CodeDomSerializerErrorLocationTests
{
    private const string FailureMessage = "The component could not be loaded.";

    [StaFact]
    public void Constructors_WithManagerAndStatementContext_DoNotInferLocation()
    {
        // Passing a manager preserves the diagnostic but does not attach the active statement's location.
        using ServiceContainer services = new();
        DesignerSerializationManager manager = new(services);
        using IDisposable session = manager.CreateSession();
        ((IDesignerSerializationManager)manager).Context.Push(new CodeCommentStatement
        {
            LinePragma = new CodeLinePragma(fileName: "Widget.Designer.cs", lineNumber: 42)
        });
        InvalidOperationException cause = new(FailureMessage);

        CodeDomSerializerException fromMessage = new(FailureMessage, manager);
        CodeDomSerializerException fromException = new(cause, manager);

        Assert.Equal(FailureMessage, fromMessage.Message);
        Assert.Null(fromMessage.InnerException);
        Assert.Null(fromMessage.LinePragma);
        Assert.Equal(FailureMessage, fromException.Message);
        Assert.Same(cause, fromException.InnerException);
        Assert.Null(fromException.LinePragma);
    }

    [StaFact]
    public void Deserialize_UndeclaredName_ReportsStatementLocation()
    {
        // An unresolved reference is reported with its name and the location of the containing statement.
        using ServiceContainer services = new();
        DesignerSerializationManager manager = new(services);
        using IDisposable session = manager.CreateSession();
        const string MissingName = "missingComponent";
        const string FileName = "Widget.Designer.cs";
        const int LineNumber = 42;
        CodeLinePragma location = new(FileName, LineNumber);
        CodeStatementCollection statements =
        [
            new CodeExpressionStatement(new CodeVariableReferenceExpression(MissingName)) { LinePragma = location }
        ];

        new CodeDomSerializer().Deserialize(manager, statements);

        var error = Assert.IsType<CodeDomSerializerException>(Assert.Single(manager.Errors));
        Assert.Equal(string.Format(SR.SerializerUndeclaredName, MissingName), error.Message);
        Assert.Null(error.InnerException);
        Assert.NotNull(error.LinePragma);
        Assert.Same(location, error.LinePragma);
        Assert.Equal(FileName, error.LinePragma.FileName);
        Assert.Equal(LineNumber, error.LinePragma.LineNumber);
    }

    [StaTheory]
    [BoolData]
    public void Deserialize_ResolveNameThrows_ReportsMostSpecificLocation(bool alreadyLocated)
    {
        // A resolution failure gains the current source location only if it does not already carry one.
        using ServiceContainer services = new();
        DesignerSerializationManager manager = new(services);
        using IDisposable session = manager.CreateSession();
        const string StatementFile = "Widget.Designer.cs";
        const int StatementLine = 42;
        const string OriginalFile = "Components.Designer.cs";
        const int OriginalLine = 15;
        CodeLinePragma statementLocation = new(StatementFile, StatementLine);
        CodeLinePragma? originalLocation = alreadyLocated ? new CodeLinePragma(OriginalFile, OriginalLine) : null;
        InvalidOperationException cause = new(FailureMessage);
        Exception originalError = originalLocation is null ? cause : new CodeDomSerializerException(cause, originalLocation);
        ((IDesignerSerializationManager)manager).ResolveName += (_, _) => throw originalError;
        CodeStatementCollection statements =
        [
            new CodeExpressionStatement(new CodeVariableReferenceExpression("missingComponent"))
            {
                LinePragma = statementLocation
            }
        ];

        new CodeDomSerializer().Deserialize(manager, statements);

        var error = Assert.IsType<CodeDomSerializerException>(Assert.Single(manager.Errors));
        if (alreadyLocated)
        {
            Assert.Same(originalError, error);
        }

        Assert.Equal(FailureMessage, error.Message);
        Assert.Same(cause, error.InnerException);
        Assert.NotNull(error.LinePragma);
        Assert.Same(originalLocation ?? statementLocation, error.LinePragma);
        Assert.Equal(alreadyLocated ? OriginalFile : StatementFile, error.LinePragma.FileName);
        Assert.Equal(alreadyLocated ? OriginalLine : StatementLine, error.LinePragma.LineNumber);
    }

    [Fact]
    public void FormatterConstructor_IsNotAvailable()
    {
        // The legacy constructor is absent, so a formatter cannot reconstruct the exception from a payload.
        Assert.Null(typeof(CodeDomSerializerException).GetConstructor(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            binder: null,
            types: [typeof(SerializationInfo), typeof(StreamingContext)],
            modifiers: null));
    }
}
