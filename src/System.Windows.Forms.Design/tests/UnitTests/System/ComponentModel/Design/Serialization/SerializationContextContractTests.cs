// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Tests how root and expression contexts are validated and scoped.
/// </summary>
public class SerializationContextContractTests
{
    [StaTheory]
    [InlineData("expression")]
    [InlineData("expressionType")]
    [InlineData("owner")]
    public void ExpressionContext_WithoutPreset_RejectsNullRequiredArgument(string parameterName)
    {
        // Omitting the preset does not make any of the required arguments optional.
        CodeExpression expression = new CodeVariableReferenceExpression("item");
        Type expressionType = typeof(Component);
        object owner = new();

        Assert.Throws<ArgumentNullException>(parameterName, () => new ExpressionContext(
            parameterName == "expression" ? null! : expression,
            parameterName == "expressionType" ? null! : expressionType,
            parameterName == "owner" ? null! : owner));
    }

    [StaFact]
    public void ContextStack_AppendAndPush_PreserveDepthAndNearestType()
    {
        // An appended root stays below nested expressions, which shadow each other by type.
        ContextStack stack = new();
        object owner = new();
        RootContext root = new(new CodeThisReferenceExpression(), owner);
        ExpressionContext outer = new(new CodeFieldReferenceExpression(root.Expression, "item"), typeof(Component), owner);
        ExpressionContext inner = new(new CodeVariableReferenceExpression("item"), typeof(Component), owner);

        stack.Push(outer);
        stack.Push(inner);
        stack.Append(root);

        Assert.Same(inner, stack.Current);
        Assert.Same(inner, stack[0]);
        Assert.Same(outer, stack[1]);
        Assert.Same(root, stack[2]);
        Assert.Null(stack[3]);
        Assert.Same(inner, stack[typeof(ExpressionContext)]);
        Assert.Same(root, stack[typeof(RootContext)]);
        Assert.Same(inner, stack[typeof(object)]);
        Assert.Null(stack[typeof(CodeExpression)]);

        Assert.Same(inner, stack.Pop());
        Assert.Same(outer, stack[typeof(ExpressionContext)]);
        Assert.Same(outer, stack.Pop());
        Assert.Null(stack[typeof(ExpressionContext)]);
        Assert.Same(root, stack.Current);
        Assert.Same(root, stack.Pop());
        Assert.Null(stack.Current);
    }

    [StaFact]
    public void ContextStack_EmptyAndInvalidOperations_RespectBoundaries()
    {
        // Empty lookups return null, but invalid arguments are rejected even on an empty stack.
        ContextStack stack = new();

        Assert.Null(stack.Current);
        Assert.Null(stack.Pop());
        Assert.Null(stack[0]);
        Assert.Null(stack[typeof(RootContext)]);
        Assert.Throws<ArgumentOutOfRangeException>("level", () => stack[-1]);
        Assert.Throws<ArgumentNullException>("type", () => stack[null!]);
        Assert.Throws<ArgumentNullException>("context", () => stack.Push(null!));
        Assert.Throws<ArgumentNullException>("context", () => stack.Append(null!));

        RootContext root = new(new CodeThisReferenceExpression(), new object());
        stack.Append(root);
        Assert.Same(root, stack.Pop());
        Assert.Null(stack.Pop());
    }

    [StaFact]
    public void CreateSession_AfterUnbalancedContexts_ResetsTypedAndDepthLookups()
    {
        // Ending a session with contexts still on its stack must not expose them in the next session.
        using ServiceContainer services = new();
        using Component rootComponent = new();
        DesignerSerializationManager manager = new(services);
        IDesignerSerializationManager serializationManager = manager;
        RootContext root = new(new CodeThisReferenceExpression(), rootComponent);
        ExpressionContext expression = new(
            new CodeFieldReferenceExpression(root.Expression, "item"),
            typeof(Component),
            rootComponent);

        using (manager.CreateSession())
        {
            ContextStack stack = serializationManager.Context;
            stack.Push(expression);
            stack.Append(root);

            Assert.Same(expression, stack[typeof(ExpressionContext)]);
            Assert.Same(root, stack[typeof(RootContext)]);
        }

        using (manager.CreateSession())
        {
            ContextStack stack = serializationManager.Context;
            Assert.Null(stack[typeof(ExpressionContext)]);
            Assert.Null(stack[typeof(RootContext)]);

            RootContext nextRoot = new(new CodeThisReferenceExpression(), rootComponent);
            stack.Append(nextRoot);
            Assert.Same(nextRoot, stack[0]);
            Assert.Null(stack[1]);
        }
    }
}
