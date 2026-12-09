// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;

namespace System.ComponentModel.Design.Serialization.Tests;

public class CodeDomSerializerDeserializationHooksTests
{
    public static TheoryData<string, CodeExpression, object?> EvaluatedExpressions => new()
    {
        { "primitive", new CodePrimitiveExpression(42), 42 },
        { "null primitive", new CodePrimitiveExpression(null), null },
        { "cast", new CodeCastExpression(typeof(long), new CodePrimitiveExpression(42)), 42L },
        { "typeof array", new CodeTypeOfExpression(new CodeTypeReference(typeof(int[]))), typeof(int[]) },
        { "static field", new CodeFieldReferenceExpression(new CodeTypeReferenceExpression(typeof(int)), nameof(int.MaxValue)), int.MaxValue },
        {
            "static property",
            new CodePropertyReferenceExpression(new CodeTypeReferenceExpression(typeof(CultureInfo)), nameof(CultureInfo.InvariantCulture)),
            CultureInfo.InvariantCulture
        },
        {
            "static method",
            new CodeMethodInvokeExpression(new CodeTypeReferenceExpression(typeof(Math)), nameof(Math.Max), new CodePrimitiveExpression(3), new CodePrimitiveExpression(7)),
            7
        },
        {
            "enum bitwise or",
            new CodeBinaryOperatorExpression(
                new CodeFieldReferenceExpression(new CodeTypeReferenceExpression(typeof(AttributeTargets)), nameof(AttributeTargets.Class)),
                CodeBinaryOperatorType.BitwiseOr,
                new CodeFieldReferenceExpression(new CodeTypeReferenceExpression(typeof(AttributeTargets)), nameof(AttributeTargets.Method))),
            AttributeTargets.Class | AttributeTargets.Method
        },
        {
            "bitwise and",
            new CodeBinaryOperatorExpression(new CodePrimitiveExpression(0x0F), CodeBinaryOperatorType.BitwiseAnd, new CodePrimitiveExpression(0x05)),
            5
        },
        {
            "string concatenation",
            new CodeBinaryOperatorExpression(new CodePrimitiveExpression("ab"), CodeBinaryOperatorType.Add, new CodePrimitiveExpression('c')),
            "abc"
        },
        {
            "boolean or",
            new CodeBinaryOperatorExpression(new CodePrimitiveExpression(false), CodeBinaryOperatorType.BooleanOr, new CodePrimitiveExpression(true)),
            true
        },
        {
            "boolean and",
            new CodeBinaryOperatorExpression(new CodePrimitiveExpression(true), CodeBinaryOperatorType.BooleanAnd, new CodePrimitiveExpression(false)),
            false
        },
        {
            "value equality",
            new CodeBinaryOperatorExpression(new CodePrimitiveExpression(5), CodeBinaryOperatorType.ValueEquality, new CodePrimitiveExpression(5)),
            true
        },
        {
            // Relational comparisons are deliberately not executed at design time and evaluate to false.
            "relational comparison",
            new CodeBinaryOperatorExpression(new CodePrimitiveExpression(1), CodeBinaryOperatorType.LessThan, new CodePrimitiveExpression(2)),
            false
        },
        {
            // A non-convertible operand leaves the left operand as the result.
            "non-convertible operand",
            new CodeBinaryOperatorExpression(new CodeTypeOfExpression(typeof(int)), CodeBinaryOperatorType.BitwiseOr, new CodePrimitiveExpression(1)),
            typeof(int)
        },
        {
            "array initializers",
            new CodeArrayCreateExpression(typeof(long), new CodePrimitiveExpression(1), new CodePrimitiveExpression(2L)),
            new long[] { 1, 2 }
        },
        { "array size expression", new CodeArrayCreateExpression(typeof(string), new CodePrimitiveExpression(2)), new string[2] },
        { "array size", new CodeArrayCreateExpression(typeof(int), 3), new int[3] },
        {
            "array indexer",
            new CodeArrayIndexerExpression(
                new CodeArrayCreateExpression(typeof(int), new CodePrimitiveExpression(4), new CodePrimitiveExpression(5)),
                new CodePrimitiveExpression(1)),
            5
        },
        {
            // An index that cannot be evaluated to an integer yields null rather than an exception.
            "array indexer with unresolved index",
            new CodeArrayIndexerExpression(
                new CodeArrayCreateExpression(typeof(int), new CodePrimitiveExpression(4)),
                new CodeMethodReferenceExpression(null, "Index")),
            null
        },
        { "direction", new CodeDirectionExpression(FieldDirection.Ref, new CodePrimitiveExpression("value")), "value" },
        { "parameter declaration", new CodeParameterDeclarationExpression(typeof(int), "x"), typeof(int) },
        { "snippet", new CodeSnippetExpression("1 + 1"), null },
        {
            // An object creation whose argument cannot be evaluated is not attempted.
            "object creation with unresolved argument",
            new CodeObjectCreateExpression(typeof(HookTarget), new CodeMethodReferenceExpression(null, "Argument")),
            null
        }
    };

    // Scenario: a derived serializer evaluates every supported stateless CodeDOM expression form into its runtime value,
    // and documents the forms that are intentionally not executed at design time.
    [Theory]
    [MemberData(nameof(EvaluatedExpressions))]
    public void DeserializeExpression_SupportedForms_ReturnEvaluatedValue(string description, CodeExpression expression, object? expected)
    {
        using HookEnvironment environment = new();

        object? result = environment.Serializer.InvokeDeserializeExpression(environment.Manager, name: null, expression);

        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering(), description);
        if (expected is not null)
        {
            result.Should().BeOfType(expected.GetType());
        }

        environment.Errors.Count.Should().Be(0);
    }

    public static TheoryData<CodeExpression> UnevaluatedExpressions => new()
    {
        new CodeEventReferenceExpression(new CodeThisReferenceExpression(), "Click"),
        new CodeMethodReferenceExpression(new CodeThisReferenceExpression(), "OnClick"),
        new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "OnClick"),
        new CodeMethodInvokeExpression(new CodeTypeReferenceExpression(typeof(Math)), nameof(Math.Abs), new CodeMethodReferenceExpression(null, "Argument"))
    };

    // Scenario: expression forms that cannot be simplified (event, method and delegate references, or invocations with
    // unresolved arguments) are handed back to the caller unchanged so a derived serializer can recognize them.
    [Theory]
    [MemberData(nameof(UnevaluatedExpressions))]
    public void DeserializeExpression_UnsimplifiableForms_ReturnSameExpression(CodeExpression expression)
    {
        using HookEnvironment environment = new();

        environment.Serializer.InvokeDeserializeExpression(environment.Manager, name: null, expression).Should().BeSameAs(expression);
        environment.Errors.Count.Should().Be(0);
    }

    public static TheoryData<CodeExpression, string> FailingExpressions => new()
    {
        { new CodeObjectCreateExpression("Missing.CreatedType"), "Missing.CreatedType" },
        { new CodeTypeOfExpression("Missing.TypeOfType"), "Missing.TypeOfType" },
        { new CodeArrayCreateExpression("Missing.ElementType", 1), "Missing.ElementType" },
        { new CodeVariableReferenceExpression("missingVariable"), "missingVariable" },
        { new CodeArgumentReferenceExpression("missingArgument"), "missingArgument" },
        { new CodeFieldReferenceExpression(new CodeThisReferenceExpression(), "missingField"), "missingField" },
        { new CodeFieldReferenceExpression(new CodeMethodReferenceExpression(null, "Target"), "UnreachableField"), "UnreachableField" },
        { new CodePropertyReferenceExpression(new CodeVariableReferenceExpression("target"), "MissingProperty"), "MissingProperty" }
    };

    // Scenario: unresolvable types, names and members are reported as CodeDomSerializerException with a help link
    // instead of silently producing a value.
    [Theory]
    [MemberData(nameof(FailingExpressions))]
    public void DeserializeExpression_UnresolvableReference_ThrowsCodeDomSerializerException(CodeExpression expression, string identifier)
    {
        using HookEnvironment environment = new();
        environment.AddRoot();
        environment.AddNamedTarget();

        Action action = () => environment.Serializer.InvokeDeserializeExpression(environment.Manager, name: null, expression);

        CodeDomSerializerException exception = action.Should().Throw<CodeDomSerializerException>().Which;
        exception.Message.Should().Contain(identifier);
        exception.HelpLink.Should().NotBeNullOrEmpty();
        exception.LinePragma.Should().BeNull();
    }

    // Scenario: object graph expressions resolve the root, named instances, fields, properties (including protected
    // properties reached through "this"), indexers and instance methods, and notify the host change service.
    [Fact]
    public void DeserializeExpression_ObjectGraphForms_ResolveAgainstRootAndNamedInstances()
    {
        using HookEnvironment environment = new();
        HookRoot root = environment.AddRoot();
        HookTarget target = environment.AddNamedTarget();
        target.Text = "text";
        target.Field = 11;
        RecordingChangeService changeService = new();
        environment.Services.AddService<IComponentChangeService>(changeService);
        HookSerializer serializer = environment.Serializer;
        IDesignerSerializationManager manager = environment.Manager;
        CodeVariableReferenceExpression targetReference = new("target");

        serializer.InvokeDeserializeExpression(manager, null, new CodeThisReferenceExpression()).Should().BeSameAs(root);
        serializer.InvokeDeserializeExpression(manager, null, new CodeBaseReferenceExpression()).Should().BeSameAs(root);
        serializer.InvokeDeserializeExpression(manager, null, new CodeFieldReferenceExpression(new CodeThisReferenceExpression(), "target")).Should().BeSameAs(target);
        serializer.InvokeDeserializeExpression(manager, null, new CodePropertyReferenceExpression(new CodeThisReferenceExpression(), "Secret")).Should().Be("protected value");
        serializer.InvokeDeserializeExpression(manager, null, new CodePropertyReferenceExpression(targetReference, nameof(HookTarget.Text))).Should().Be("text");
        serializer.InvokeDeserializeExpression(manager, null, new CodeFieldReferenceExpression(targetReference, nameof(HookTarget.Field))).Should().Be(11);
        serializer.InvokeDeserializeExpression(manager, null, new CodeFieldReferenceExpression(targetReference, nameof(HookTarget.Text))).Should().Be("text");
        serializer.InvokeDeserializeExpression(manager, null, new CodeIndexerExpression(targetReference, new CodePrimitiveExpression(3))).Should().Be("item3");
        serializer.InvokeDeserializeExpression(manager, null, new CodeIndexerExpression(targetReference, new CodeMethodReferenceExpression(null, "Index"))).Should().BeNull();
        changeService.Events.Should().BeEmpty();

        serializer.InvokeDeserializeExpression(
            manager,
            null,
            new CodeMethodInvokeExpression(targetReference, nameof(HookTarget.Describe), new CodePrimitiveExpression("x"))).Should().Be("text:x");

        changeService.Events.Should().Equal("changing:target", "changed:target");
        environment.Errors.Count.Should().Be(0);
    }

    // Scenario: a method that is only reachable through an explicit interface implementation is invoked when the
    // target is cast to that interface, and remains an error without the cast.
    [Fact]
    public void DeserializeExpression_ExplicitInterfaceMethod_RequiresInterfaceCast()
    {
        using HookEnvironment environment = new();
        environment.AddNamedTarget();
        CodeMethodInvokeExpression viaCast = new(
            new CodeCastExpression(typeof(IHookContract), new CodeVariableReferenceExpression("target")),
            nameof(IHookContract.Contract));
        CodeMethodInvokeExpression withoutCast = new(new CodeVariableReferenceExpression("target"), nameof(IHookContract.Contract));

        environment.Serializer.InvokeDeserializeExpression(environment.Manager, null, viaCast).Should().Be("contract");

        Action action = () => environment.Serializer.InvokeDeserializeExpression(environment.Manager, null, withoutCast);
        action.Should().Throw<MissingMethodException>();
    }

    // Scenario: a delegate invocation executes the delegate but the expression itself is returned because the
    // invocation result is not part of the deserialized value.
    [Fact]
    public void DeserializeExpression_DelegateInvoke_InvokesDelegateAndReturnsExpression()
    {
        using HookEnvironment environment = new();
        HookTarget target = environment.AddNamedTarget();
        List<object?> invocations = [];
        target.Callback = value => invocations.Add(value);
        CodeDelegateInvokeExpression expression = new(
            new CodeFieldReferenceExpression(new CodeVariableReferenceExpression("target"), nameof(HookTarget.Callback)),
            new CodePrimitiveExpression("payload"));

        environment.Serializer.InvokeDeserializeExpression(environment.Manager, null, expression).Should().BeSameAs(expression);

        invocations.Should().Equal("payload");
    }

    // Scenario: without a root context, "this" falls back to the host's root component. With no host it stays
    // unsimplified, and a host without a root component is reported with the line pragma of the current statement.
    [Fact]
    public void DeserializeExpression_ThisReference_UsesHostRootComponentOrReportsLinePragma()
    {
        using HookEnvironment environment = new();
        CodeLinePragma pragma = new("Form1.Designer.cs", 12);
        CodeExpressionStatement statement = new(new CodeThisReferenceExpression()) { LinePragma = pragma };
        environment.Manager.Context.Push(statement);
        try
        {
            CodeThisReferenceExpression withoutHost = new();
            environment.Serializer.InvokeDeserializeExpression(environment.Manager, null, withoutHost).Should().BeSameAs(withoutHost);

            RootOnlyDesignerHost host = new(rootComponent: null);
            environment.Services.AddService<IDesignerHost>(host);
            Action action = () => environment.Serializer.InvokeDeserializeExpression(environment.Manager, null, new CodeThisReferenceExpression());
            action.Should().Throw<CodeDomSerializerException>().Which.LinePragma.Should().BeSameAs(pragma);

            Component hostRoot = new();
            host.Root = hostRoot;
            environment.Serializer.InvokeDeserializeExpression(environment.Manager, null, new CodeThisReferenceExpression()).Should().BeSameAs(hostRoot);
        }
        finally
        {
            environment.Manager.Context.Pop();
        }
    }

    // Scenario: an overridden DeserializeInstance receives the resolved type, evaluated arguments, requested name and
    // container flag, and can substitute the instance that the rest of the graph is applied to.
    [Fact]
    public void DeserializeInstance_Override_ReceivesCreationRequestAndCanSubstituteInstance()
    {
        using HookEnvironment environment = new();
        HookTarget substitute = new();
        HookSerializer serializer = environment.Serializer;
        IDesignerSerializationManager manager = environment.Manager;
        serializer.InstanceFactory = (factoryManager, type, name) =>
        {
            if (type != typeof(HookTarget))
            {
                return null;
            }

            factoryManager.SetName(substitute, name!);
            return substitute;
        };

        CodeVariableDeclarationStatement declaration = new(
            typeof(HookTarget),
            "created",
            new CodeObjectCreateExpression(typeof(HookTarget), new CodePrimitiveExpression("seed")));

        serializer.InvokeDeserializeStatement(manager, declaration);
        serializer.InvokeDeserializeStatement(manager, new CodeAssignStatement(
            new CodePropertyReferenceExpression(new CodeVariableReferenceExpression("created"), nameof(HookTarget.Text)),
            new CodePrimitiveExpression("applied")));
        object? unnamed = serializer.InvokeDeserializeExpression(manager, null, new CodeObjectCreateExpression(typeof(StringBuilderLike), new CodePrimitiveExpression(2)));

        environment.Errors.Count.Should().Be(0);
        manager.GetInstance("created").Should().BeSameAs(substitute);
        substitute.Text.Should().Be("applied");
        unnamed.Should().BeOfType<StringBuilderLike>().Which.Capacity.Should().Be(2);
        serializer.Requests.Should().HaveCount(2);
        serializer.Requests[0].Type.Should().Be(typeof(HookTarget));
        serializer.Requests[0].Parameters.Should().Equal("seed");
        serializer.Requests[0].Name.Should().Be("created");
        serializer.Requests[0].AddToContainer.Should().BeTrue();
        serializer.Requests[0].CurrentContext.Should().BeSameAs(declaration);
        serializer.Requests[1].Type.Should().Be(typeof(StringBuilderLike));
        serializer.Requests[1].Parameters.Should().Equal(2);
        serializer.Requests[1].Name.Should().BeNull();
        serializer.Requests[1].AddToContainer.Should().BeFalse();
        serializer.Requests[1].CurrentContext.Should().BeNull();
    }

    // Scenario: the default DeserializeInstance delegates to the serialization manager, which records the name and adds
    // components to its container only when asked to, and rejects null arguments.
    [Fact]
    public void DeserializeInstance_Default_DelegatesToManagerAndValidatesArguments()
    {
        using Container container = new();
        using HookEnvironment environment = new(container);
        HookSerializer serializer = environment.Serializer;

        object instance = serializer.InvokeBaseDeserializeInstance(environment.Manager, typeof(StringBuilderLike), [5], "builder", addToContainer: false);
        object contained = serializer.InvokeBaseDeserializeInstance(environment.Manager, typeof(Component), null, "contained", addToContainer: true);
        object detached = serializer.InvokeBaseDeserializeInstance(environment.Manager, typeof(Component), null, "detached", addToContainer: false);

        instance.Should().BeOfType<StringBuilderLike>().Which.Capacity.Should().Be(5);
        environment.Manager.GetInstance("builder").Should().BeSameAs(instance);
        container.Components["contained"].Should().BeSameAs(contained);
        container.Components["detached"].Should().BeNull();
        environment.Manager.GetInstance("detached").Should().BeSameAs(detached);
        container.Components.Count.Should().Be(1);
        ((Action)(() => serializer.InvokeBaseDeserializeInstance(null!, typeof(HookTarget), null, null, false))).Should().Throw<ArgumentNullException>().WithParameterName("manager");
        ((Action)(() => serializer.InvokeBaseDeserializeInstance(environment.Manager, null!, null, null, false))).Should().Throw<ArgumentNullException>().WithParameterName("type");
    }

    // Scenario: assignment, declaration, comment, expression, return and labeled statements are interpreted and applied
    // to the deserialized object graph, and the statement is removed from the context stack afterwards.
    [Fact]
    public void DeserializeStatement_SupportedStatementForms_ApplyToObjectGraph()
    {
        using HookEnvironment environment = new();
        HookTarget target = environment.AddNamedTarget();
        HookSerializer serializer = environment.Serializer;
        IDesignerSerializationManager manager = environment.Manager;
        CodeVariableReferenceExpression targetReference = new("target");
        CodeVariableReferenceExpression valuesReference = new("values");

        CodeStatement[] statements =
        [
            new CodeCommentStatement("ignored"),
            new CodeAssignStatement(new CodePropertyReferenceExpression(targetReference, nameof(HookTarget.Text)), new CodePrimitiveExpression("assigned")),
            new CodeAssignStatement(new CodePropertyReferenceExpression(targetReference, nameof(HookTarget.Number)), new CodePrimitiveExpression(5L)),
            new CodeAssignStatement(new CodeFieldReferenceExpression(targetReference, nameof(HookTarget.Field)), new CodePrimitiveExpression((short)7)),
            new CodeAssignStatement(new CodeFieldReferenceExpression(targetReference, nameof(HookTarget.Label)), new CodePrimitiveExpression("via field syntax")),
            new CodeExpressionStatement(new CodeMethodInvokeExpression(targetReference, nameof(HookTarget.Add), new CodePrimitiveExpression(2))),
            new CodeMethodReturnStatement(new CodeMethodInvokeExpression(targetReference, nameof(HookTarget.Add), new CodePrimitiveExpression(3))),
            new CodeLabeledStatement("label", new CodeExpressionStatement(new CodeMethodInvokeExpression(targetReference, nameof(HookTarget.Add), new CodePrimitiveExpression(4)))),
            new CodeVariableDeclarationStatement(typeof(int[]), "values", new CodeArrayCreateExpression(typeof(int), 3)),
            new CodeAssignStatement(new CodeArrayIndexerExpression(valuesReference, new CodePrimitiveExpression(1)), new CodePrimitiveExpression(9)),
            new CodeAssignStatement(new CodeVariableReferenceExpression("alias"), new CodePropertyReferenceExpression(targetReference, nameof(HookTarget.Child))),
            new CodeVariableDeclarationStatement(typeof(int), "uninitialized")
        ];

        foreach (CodeStatement statement in statements)
        {
            serializer.InvokeDeserializeStatement(manager, statement);
            manager.Context.Current.Should().BeNull();
        }

        environment.Errors.Count.Should().Be(0);
        target.Text.Should().Be("assigned");
        target.Number.Should().Be(5 + 2 + 3 + 4);
        target.Field.Should().Be(7);
        target.Label.Should().Be("via field syntax");
        manager.GetInstance("values").Should().BeOfType<int[]>().Which.Should().Equal(0, 9, 0);
        manager.GetInstance("alias").Should().BeSameAs(target.Child);
        manager.GetInstance("uninitialized").Should().BeNull();
    }

    // Scenario: event attach and detach statements bound to the root are routed through the host event binding
    // service, while handlers on other objects are ignored.
    [Fact]
    public void DeserializeStatement_EventStatements_UseEventBindingService()
    {
        using HookEnvironment environment = new();
        environment.AddRoot();
        HookTarget target = environment.AddNamedTarget();
        environment.AddNamedTarget("other");
        RecordingEventBindingService eventBinding = new();
        environment.Services.AddService<IEventBindingService>(eventBinding);
        HookSerializer serializer = environment.Serializer;
        IDesignerSerializationManager manager = environment.Manager;
        CodeEventReferenceExpression changedEvent = new(new CodeVariableReferenceExpression("target"), nameof(HookTarget.Changed));

        serializer.InvokeDeserializeStatement(manager, new CodeAttachEventStatement(
            changedEvent,
            new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "OnDelegateCreate")));
        serializer.InvokeDeserializeStatement(manager, new CodeAttachEventStatement(
            changedEvent,
            new CodeObjectCreateExpression(typeof(EventHandler), new CodeMethodReferenceExpression(new CodeThisReferenceExpression(), "OnObjectCreate"))));
        serializer.InvokeDeserializeStatement(manager, new CodeExpressionStatement(new CodeMethodInvokeExpression(
            new CodeVariableReferenceExpression("target"),
            "add_Changed",
            new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "OnAddAccessor"))));
        serializer.InvokeDeserializeStatement(manager, new CodeAttachEventStatement(
            changedEvent,
            new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeVariableReferenceExpression("other"), "OnOther")));
        serializer.InvokeDeserializeStatement(manager, new CodeRemoveEventStatement(
            changedEvent,
            new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeVariableReferenceExpression("other"), "OnAddAccessor")));
        serializer.InvokeDeserializeStatement(manager, new CodeRemoveEventStatement(
            changedEvent,
            new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "OnAddAccessor")));

        environment.Errors.Count.Should().Be(0);
        eventBinding.Assignments.Should().Equal(
            (target, nameof(HookTarget.Changed), "OnDelegateCreate"),
            (target, nameof(HookTarget.Changed), "OnObjectCreate"),
            (target, nameof(HookTarget.Changed), "OnAddAccessor"),
            (target, nameof(HookTarget.Changed), null));
    }

    // Scenario: failures inside a statement are not thrown; they are reported to the manager, unwrapped from reflection
    // invocation and annotated with the statement's line pragma when one is available.
    [Fact]
    public void DeserializeStatement_Failures_AreReportedWithLinePragma()
    {
        using HookEnvironment environment = new();
        environment.AddRoot();
        environment.AddNamedTarget();
        environment.Services.AddService<IEventBindingService>(new RecordingEventBindingService());
        HookSerializer serializer = environment.Serializer;
        IDesignerSerializationManager manager = environment.Manager;
        CodeVariableReferenceExpression targetReference = new("target");
        CodeLinePragma missingPropertyPragma = new("Form1.Designer.cs", 20);
        CodeLinePragma throwingSetterPragma = new("Form1.Designer.cs", 21);
        CodeLinePragma missingEventPragma = new("Form1.Designer.cs", 22);
        object? contextBefore = manager.Context.Current;

        serializer.InvokeDeserializeStatement(manager, new CodeAssignStatement(
            new CodePropertyReferenceExpression(targetReference, "Missing"), new CodePrimitiveExpression(1)) { LinePragma = missingPropertyPragma });
        serializer.InvokeDeserializeStatement(manager, new CodeAssignStatement(
            new CodePropertyReferenceExpression(targetReference, nameof(HookTarget.Faulty)), new CodePrimitiveExpression("x")) { LinePragma = throwingSetterPragma });
        serializer.InvokeDeserializeStatement(manager, new CodeAssignStatement(
            new CodePropertyReferenceExpression(targetReference, nameof(HookTarget.Faulty)), new CodePrimitiveExpression("y")));
        serializer.InvokeDeserializeStatement(manager, new CodeAssignStatement(
            new CodeFieldReferenceExpression(targetReference, "MissingField"), new CodePrimitiveExpression(1)));
        serializer.InvokeDeserializeStatement(manager, new CodeAttachEventStatement(
            new CodeEventReferenceExpression(targetReference, "MissingEvent"),
            new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "Handler")) { LinePragma = missingEventPragma });

        IList errors = environment.Errors;
        errors.Count.Should().Be(5);

        CodeDomSerializerException missingProperty = errors[0].Should().BeOfType<CodeDomSerializerException>().Which;
        missingProperty.Message.Should().Contain("Missing");
        missingProperty.LinePragma.Should().BeSameAs(missingPropertyPragma);

        CodeDomSerializerException wrappedSetter = errors[1].Should().BeOfType<CodeDomSerializerException>().Which;
        wrappedSetter.LinePragma.Should().BeSameAs(throwingSetterPragma);
        wrappedSetter.InnerException.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("x");

        errors[2].Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("y");
        errors[3].Should().BeOfType<CodeDomSerializerException>().Which.Message.Should().Contain("MissingField");

        CodeDomSerializerException missingEvent = errors[4].Should().BeOfType<CodeDomSerializerException>().Which;
        missingEvent.Message.Should().Contain("MissingEvent");
        missingEvent.LinePragma.Should().BeSameAs(missingEventPragma);
        manager.Context.Current.Should().BeSameAs(contextBefore);
    }

    // Scenario: a checkout cancellation raised while a statement changes a component is not reported as a statement
    // error; it propagates to the caller, the change is not applied and the statement context is still unwound.
    [Fact]
    public void DeserializeStatement_CheckoutException_Propagates()
    {
        using HookEnvironment environment = new();
        HookTarget target = environment.AddNamedTarget();
        RecordingChangeService changeService = new() { ThrowOnChanging = CheckoutException.Canceled };
        environment.Services.AddService<IComponentChangeService>(changeService);
        IDesignerSerializationManager manager = environment.Manager;
        object? contextBefore = manager.Context.Current;
        CodeExpressionStatement statement = new(new CodeMethodInvokeExpression(
            new CodeVariableReferenceExpression("target"), nameof(HookTarget.Add), new CodePrimitiveExpression(5)))
        {
            LinePragma = new CodeLinePragma("Form1.Designer.cs", 40)
        };

        Action deserialize = () => environment.Serializer.InvokeDeserializeStatement(manager, statement);

        deserialize.Should().Throw<CheckoutException>().Which.Should().BeSameAs(CheckoutException.Canceled);
        target.Number.Should().Be(0);
        changeService.Events.Should().BeEmpty();
        environment.Errors.Count.Should().Be(0);
        manager.Context.Current.Should().BeSameAs(contextBefore);
    }

    // Scenario: DeserializeStatementToInstance returns the object produced by field assignments, variable assignments and
    // initialized declarations using the member name, and only executes other statements.
    [Fact]
    public void DeserializeStatementToInstance_ReturnsNamedInstanceForCreationStatements()
    {
        using HookEnvironment environment = new();
        environment.AddRoot();
        HookTarget target = environment.AddNamedTarget();
        HookSerializer serializer = environment.Serializer;
        IDesignerSerializationManager manager = environment.Manager;

        object? fromField = serializer.InvokeDeserializeStatementToInstance(manager, new CodeAssignStatement(
            new CodeFieldReferenceExpression(new CodeThisReferenceExpression(), "fieldTarget"), new CodeObjectCreateExpression(typeof(HookTarget))));
        object? fromVariable = serializer.InvokeDeserializeStatementToInstance(manager, new CodeAssignStatement(
            new CodeVariableReferenceExpression("variableTarget"), new CodeObjectCreateExpression(typeof(HookTarget))));
        object? fromDeclaration = serializer.InvokeDeserializeStatementToInstance(manager, new CodeVariableDeclarationStatement(
            typeof(HookTarget), "declaredTarget", new CodeObjectCreateExpression(typeof(HookTarget))));
        object? fromUninitialized = serializer.InvokeDeserializeStatementToInstance(manager, new CodeVariableDeclarationStatement(typeof(HookTarget), "empty"));
        object? fromPropertyAssign = serializer.InvokeDeserializeStatementToInstance(manager, new CodeAssignStatement(
            new CodePropertyReferenceExpression(new CodeVariableReferenceExpression("target"), nameof(HookTarget.Text)), new CodePrimitiveExpression("set")));
        object? fromExpression = serializer.InvokeDeserializeStatementToInstance(manager, new CodeExpressionStatement(
            new CodeMethodInvokeExpression(new CodeVariableReferenceExpression("target"), nameof(HookTarget.Add), new CodePrimitiveExpression(6))));

        fromField.Should().BeOfType<HookTarget>().And.BeSameAs(manager.GetInstance("fieldTarget"));
        fromVariable.Should().BeOfType<HookTarget>().And.BeSameAs(manager.GetInstance("variableTarget"));
        fromDeclaration.Should().BeOfType<HookTarget>().And.BeSameAs(manager.GetInstance("declaredTarget"));
        fromUninitialized.Should().BeNull();
        fromPropertyAssign.Should().BeNull();
        fromExpression.Should().BeNull();
        target.Text.Should().Be("set");
        target.Number.Should().Be(6);
        serializer.Requests.Select(request => request.Name).Should().Equal("fieldTarget", "variableTarget", "declaredTarget");
        environment.Errors.Count.Should().Be(0);
    }

    // Scenario: resource and metadata entries keyed by "$this" or the instance name are applied to properties that match
    // the attribute filter; unmatched names, properties or filters are skipped and setter failures are reported.
    [Fact]
    public void DeserializePropertiesFromResources_AppliesMatchingEntriesForFilter()
    {
        using HookEnvironment environment = new();
        HookRoot root = environment.AddRoot();
        HookTarget target = environment.AddNamedTarget();
        environment.Services.AddService<IResourceService>(new InMemoryResourceService(
            resources: new Dictionary<string, object>
            {
                ["$this.Title"] = "root title",
                ["target.Text"] = "from resources",
                ["target.Number"] = 12,
                ["target.Faulty"] = "resource failure",
                ["target.Missing"] = "ignored",
                ["other.Text"] = "ignored",
                ["NoSeparator"] = "ignored"
            },
            metadata: new Dictionary<string, object>
            {
                ["target.DesignFlag"] = true
            }));
        HookSerializer serializer = environment.Serializer;
        IDesignerSerializationManager manager = environment.Manager;

        serializer.InvokeDeserializePropertiesFromResources(manager, target, [DesignOnlyAttribute.Yes]);

        target.DesignFlag.Should().BeTrue();
        target.Text.Should().BeNull();
        target.Number.Should().Be(0);
        environment.Errors.Count.Should().Be(0);

        serializer.InvokeDeserializePropertiesFromResources(manager, target, [DesignOnlyAttribute.No]);
        serializer.InvokeDeserializePropertiesFromResources(manager, root, [DesignOnlyAttribute.No]);
        serializer.InvokeDeserializePropertiesFromResources(manager, new HookTarget(), [DesignOnlyAttribute.No]);

        target.Text.Should().Be("from resources");
        target.Number.Should().Be(12);
        root.Title.Should().Be("root title");
        environment.Errors.Count.Should().Be(1);
        environment.Errors[0].Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("resource failure");
    }

    // Scenario: when the resource service supplies a plain reader without metadata, the invariant resource entries are
    // still read and applied according to the attribute filter.
    [Fact]
    public void DeserializePropertiesFromResources_PlainReader_AppliesInvariantEntries()
    {
        using HookEnvironment environment = new();
        HookTarget target = environment.AddNamedTarget();
        environment.Services.AddService<IResourceService>(new PlainResourceService(new Dictionary<string, object>
        {
            ["target.Text"] = "plain",
            ["target.DesignFlag"] = true
        }));
        HookSerializer serializer = environment.Serializer;

        serializer.InvokeDeserializePropertiesFromResources(environment.Manager, target, [DesignOnlyAttribute.Yes]);

        target.DesignFlag.Should().BeTrue();
        target.Text.Should().BeNull();

        serializer.InvokeDeserializePropertiesFromResources(environment.Manager, target, [DesignOnlyAttribute.No]);

        target.Text.Should().Be("plain");
        environment.Errors.Count.Should().Be(0);
    }

    // Scenario: without a resource service no resource entries exist, so no property is changed.
    [Fact]
    public void DeserializePropertiesFromResources_WithoutResourceService_LeavesInstanceUnchanged()
    {
        using HookEnvironment environment = new();
        HookTarget target = environment.AddNamedTarget();

        environment.Serializer.InvokeDeserializePropertiesFromResources(environment.Manager, target, null);

        target.Text.Should().BeNull();
        target.DesignFlag.Should().BeFalse();
        environment.Errors.Count.Should().Be(0);
    }

    // Scenario: without a name creation service, unique names are fabricated from the lowercase type name with a
    // numeric suffix that skips names already in use; existing names are returned unchanged.
    [Fact]
    public void GetUniqueName_WithoutNameCreationService_FabricatesCollisionFreeName()
    {
        using HookEnvironment environment = new();
        IDesignerSerializationManager manager = environment.Manager;
        HookSerializer serializer = environment.Serializer;
        manager.SetName(new HookTarget(), "hooktarget1");
        HookTarget first = new();
        HookTarget second = new();

        string firstName = serializer.InvokeGetUniqueName(manager, first);
        string secondName = serializer.InvokeGetUniqueName(manager, second);

        firstName.Should().Be("hooktarget2");
        secondName.Should().Be("hooktarget3");
        manager.GetName(first).Should().Be("hooktarget2");
        serializer.InvokeGetUniqueName(manager, first).Should().Be("hooktarget2");
        manager.GetInstance("hooktarget3").Should().BeSameAs(second);
        ((Action)(() => serializer.InvokeGetUniqueName(null!, first))).Should().Throw<ArgumentNullException>().WithParameterName("manager");
        ((Action)(() => serializer.InvokeGetUniqueName(manager, null!))).Should().Throw<ArgumentNullException>().WithParameterName("value");
    }

    // Scenario: names reserved as local names by entries in the serialization component cache are skipped, and the
    // generated name is recorded as a local name of the cache entry currently being serialized.
    [Fact]
    public void GetUniqueName_ComponentCacheLocalNames_AreSkippedAndRecorded()
    {
        using HookEnvironment environment = new();
        IDesignerSerializationManager manager = environment.Manager;
        using ComponentCache cache = new(manager);
        using Component owner = new();
        ComponentCache.Entry reserved = new();
        reserved.AddLocalName("hooktarget1");
        cache[owner] = reserved;
        ComponentCache.Entry current = new();
        HookTarget value = new();

        manager.Context.Push(cache);
        manager.Context.Push(current);
        try
        {
            environment.Serializer.InvokeGetUniqueName(manager, value).Should().Be("hooktarget2");
        }
        finally
        {
            manager.Context.Pop();
            manager.Context.Pop();
        }

        manager.GetInstance("hooktarget2").Should().BeSameAs(value);
        current.LocalNames.Should().Equal("hooktarget2");
        reserved.LocalNames.Should().Equal("hooktarget1");
    }

    // Scenario: with a name creation service, the base name comes from the service, which receives the target
    // framework reflection type of the value.
    [Fact]
    public void GetUniqueName_WithNameCreationService_UsesServiceBaseNameAndReflectionType()
    {
        using HookEnvironment environment = new();
        RecordingNameCreationService nameService = new("point");
        environment.Services.AddService<INameCreationService>(nameService);
        environment.Services.AddService<TypeDescriptionProviderService>(new TargetFrameworkProviderService());
        IDesignerSerializationManager manager = environment.Manager;
        manager.SetName(new object(), "point1");
        object value = default(HookPoint);

        environment.Serializer.InvokeGetUniqueName(manager, value).Should().Be("point2");

        nameService.RequestedTypes.Should().Equal(typeof(TargetHookPoint));
        manager.GetInstance("point2").Should().BeSameAs(value);
    }

    // Scenario: for value types, the reflection, property, event and attribute helpers consult the host's target
    // framework provider; reference types and hosts without the service use the runtime type descriptor.
    [Fact]
    public void ReflectionHelpers_ValueTypes_UseTargetFrameworkProvider()
    {
        using HookEnvironment environment = new();
        TargetFrameworkProviderService providerService = new();
        environment.Services.AddService<TypeDescriptionProviderService>(providerService);
        IDesignerSerializationManager manager = environment.Manager;
        HookPoint point = default;
        HookTarget target = new();
        Attribute[] propertyFilter = [BrowsableAttribute.No];
        Attribute[] eventFilter = [BrowsableAttribute.Yes];

        HookSerializer.GetReflectionType(manager, point).Should().Be(typeof(TargetHookPoint));
        HookSerializer.GetProperties(manager, point, null).Cast<PropertyDescriptor>().Select(p => p.Name).Should().Equal(nameof(HookPoint.X));
        HookSerializer.GetProperties(manager, point, propertyFilter).Cast<PropertyDescriptor>().Select(p => p.Name).Should().Equal(nameof(HookPoint.Y));
        HookSerializer.GetEvents(manager, point, null).Count.Should().Be(0);
        HookSerializer.GetEvents(manager, point, eventFilter).Cast<EventDescriptor>().Select(e => e.Name).Should().Equal(nameof(HookPoint.Moved));
        HookSerializer.GetAttributes(manager, point)[typeof(DescriptionAttribute)].Should().Be(new DescriptionAttribute("target framework"));
        providerService.Provider.PropertyFilters.Should().ContainSingle().Which.Should().BeSameAs(propertyFilter);
        providerService.Provider.EventFilters.Should().ContainSingle().Which.Should().BeSameAs(eventFilter);
        providerService.RequestedInstances.Should().NotBeEmpty().And.AllBeOfType<HookPoint>();
        providerService.RequestedInstances.Clear();

        HookSerializer.GetReflectionType(manager, target).Should().Be(typeof(HookTarget));
        HookSerializer.GetProperties(manager, target, null)[nameof(HookTarget.Text)].Should().NotBeNull();
        HookSerializer.GetEvents(manager, target, null)[nameof(HookTarget.Changed)].Should().NotBeNull();
        HookSerializer.GetAttributes(manager, target)[typeof(DescriptionAttribute)].Should().Be(new DescriptionAttribute("runtime"));
        providerService.RequestedInstances.Should().BeEmpty();
    }

    // Scenario: without a target framework provider the helpers fall back to the runtime type descriptor, including
    // attribute filtering.
    [Fact]
    public void ReflectionHelpers_WithoutProviderService_UseRuntimeTypeDescriptor()
    {
        using HookEnvironment environment = new();
        IDesignerSerializationManager manager = environment.Manager;
        HookPoint point = default;

        HookSerializer.GetReflectionType(manager, point).Should().Be(typeof(HookPoint));
        HookSerializer.GetProperties(manager, point, null).Cast<PropertyDescriptor>().Select(p => p.Name).Should().BeEquivalentTo([nameof(HookPoint.X), nameof(HookPoint.Y)]);
        HookSerializer.GetProperties(manager, point, [BrowsableAttribute.No]).Cast<PropertyDescriptor>().Select(p => p.Name).Should().Equal(nameof(HookPoint.Y));
        HookSerializer.GetEvents(manager, point, null).Cast<EventDescriptor>().Select(e => e.Name).Should().Equal(nameof(HookPoint.Moved));
        HookSerializer.GetEvents(manager, point, [BrowsableAttribute.No]).Count.Should().Be(0);
        HookSerializer.GetAttributes(manager, point)[typeof(DescriptionAttribute)].Should().Be(new DescriptionAttribute("runtime point"));
    }

    // Scenario: a value type that the target framework does not support is an observable serializer error carrying the
    // current statement's line pragma, and such types cannot be created from CodeDOM.
    [Fact]
    public void ReflectionHelpers_UnsupportedTargetFrameworkType_ThrowsCodeDomSerializerException()
    {
        using HookEnvironment environment = new();
        environment.Services.AddService<TypeDescriptionProviderService>(new TargetFrameworkProviderService());
        IDesignerSerializationManager manager = environment.Manager;
        UnsupportedHookPoint unsupported = default;
        CodeLinePragma pragma = new("Form1.Designer.cs", 30);
        manager.Context.Push(new CodeExpressionStatement { LinePragma = pragma });
        try
        {
            Action[] actions =
            [
                () => HookSerializer.GetReflectionType(manager, unsupported),
                () => HookSerializer.GetProperties(manager, unsupported, null),
                () => HookSerializer.GetEvents(manager, unsupported, null),
                () => HookSerializer.GetAttributes(manager, unsupported)
            ];

            foreach (Action action in actions)
            {
                CodeDomSerializerException exception = action.Should().Throw<CodeDomSerializerException>().Which;
                exception.Message.Should().Contain(typeof(UnsupportedHookPoint).FullName);
                exception.LinePragma.Should().BeSameAs(pragma);
            }

            Action create = () => environment.Serializer.InvokeDeserializeExpression(manager, null, new CodeObjectCreateExpression(typeof(UnsupportedHookPoint)));
            create.Should().Throw<CodeDomSerializerException>().Which.Message.Should().Contain(nameof(UnsupportedHookPoint));
            environment.Serializer.Requests.Should().BeEmpty();
        }
        finally
        {
            manager.Context.Pop();
        }
    }

    private sealed class HookEnvironment : IDisposable
    {
        private readonly DesignerSerializationManager _manager;
        private readonly IDisposable _session;

        public HookEnvironment(IContainer? container = null)
        {
            Services.AddService<ITypeResolutionService>(new TestTypeResolutionService());
            _manager = new DesignerSerializationManager(Services) { Container = container };
            _session = _manager.CreateSession();
        }

        public ServiceContainer Services { get; } = new();

        public HookSerializer Serializer { get; } = new();

        public IDesignerSerializationManager Manager => _manager;

        public IList Errors => _manager.Errors;

        public HookRoot AddRoot()
        {
            HookRoot root = new();
            Manager.Context.Push(new RootContext(new CodeThisReferenceExpression(), root));
            return root;
        }

        public HookTarget AddNamedTarget(string name = "target")
        {
            HookTarget target = new();
            Manager.SetName(target, name);
            return target;
        }

        public void Dispose()
        {
            _session.Dispose();
            Services.Dispose();
        }
    }

    private sealed record CreationRequest(Type Type, object?[]? Parameters, string? Name, bool AddToContainer, object? CurrentContext);

    private sealed class HookSerializer : CodeDomSerializer
    {
        public List<CreationRequest> Requests { get; } = [];

        public Func<IDesignerSerializationManager, Type, string?, object?>? InstanceFactory { get; set; }

        protected override object DeserializeInstance(IDesignerSerializationManager manager, Type type, object?[]? parameters, string? name, bool addToContainer)
        {
            Requests.Add(new CreationRequest(type, parameters, name, addToContainer, manager.Context.Current));
            return InstanceFactory?.Invoke(manager, type, name) ?? base.DeserializeInstance(manager, type, parameters, name, addToContainer);
        }

        public object InvokeBaseDeserializeInstance(IDesignerSerializationManager manager, Type type, object?[]? parameters, string? name, bool addToContainer)
            => base.DeserializeInstance(manager, type, parameters, name, addToContainer);

        public object? InvokeDeserializeExpression(IDesignerSerializationManager manager, string? name, CodeExpression expression)
            => DeserializeExpression(manager, name, expression);

        public void InvokeDeserializeStatement(IDesignerSerializationManager manager, CodeStatement statement)
            => DeserializeStatement(manager, statement);

        public object? InvokeDeserializeStatementToInstance(IDesignerSerializationManager manager, CodeStatement statement)
            => DeserializeStatementToInstance(manager, statement);

        public void InvokeDeserializePropertiesFromResources(IDesignerSerializationManager manager, object value, Attribute[]? filter)
            => DeserializePropertiesFromResources(manager, value, filter);

        public string InvokeGetUniqueName(IDesignerSerializationManager manager, object value)
            => GetUniqueName(manager, value);

        public static Type GetReflectionType(IDesignerSerializationManager manager, object instance)
            => GetReflectionTypeHelper(manager, instance);

        public static PropertyDescriptorCollection GetProperties(IDesignerSerializationManager manager, object instance, Attribute[]? attributes)
            => GetPropertiesHelper(manager, instance, attributes);

        public static EventDescriptorCollection GetEvents(IDesignerSerializationManager manager, object instance, Attribute[]? attributes)
            => GetEventsHelper(manager, instance, attributes);

        public static AttributeCollection GetAttributes(IDesignerSerializationManager manager, object instance)
            => GetAttributesHelper(manager, instance);
    }

    public interface IHookContract
    {
        string Contract();
    }

    [Description("runtime")]
    public class HookTarget : IHookContract
    {
#pragma warning disable CA1051 // Field references are part of the deserialized expression forms.
        public int Field;

        public Action<object?>? Callback;
#pragma warning restore CA1051

        public event EventHandler? Changed;

        public string? Text { get; set; }

        public string? Label { get; set; }

        public int Number { get; set; }

        public ChildTarget Child { get; } = new();

        [DesignOnly(true)]
        public bool DesignFlag { get; set; }

        public string? Faulty
        {
            get => null;
            set => throw new InvalidOperationException(value);
        }

        public string this[int index] => $"item{index}";

        public void Add(int value) => Number += value;

        public string Describe(string suffix) => $"{Text}:{suffix}";

        string IHookContract.Contract() => "contract";

        public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
    }

    public class ChildTarget
    {
    }

    public class HookRoot
    {
        public string? Title { get; set; }

        protected string Secret => "protected value";
    }

    public class StringBuilderLike
    {
        public StringBuilderLike(int capacity) => Capacity = capacity;

        public int Capacity { get; }
    }

    [Description("runtime point")]
    public struct HookPoint
    {
        public event EventHandler? Moved;

        public int X { get; set; }

        [Browsable(false)]
        public int Y { get; set; }

        public readonly void RaiseMoved() => Moved?.Invoke(this, EventArgs.Empty);
    }

    public struct TargetHookPoint
    {
    }

    public struct UnsupportedHookPoint
    {
    }

    private sealed class TargetFrameworkProviderService : TypeDescriptionProviderService
    {
        public TargetFrameworkProvider Provider { get; } = new();

        public List<object> RequestedInstances { get; } = [];

        public override TypeDescriptionProvider GetProvider(object instance)
        {
            RequestedInstances.Add(instance);
            return Provider;
        }

        public override TypeDescriptionProvider GetProvider(Type type) => Provider;
    }

    private sealed class TargetFrameworkProvider : TypeDescriptionProvider
    {
        public List<Attribute[]?> PropertyFilters { get; } = [];

        public List<Attribute[]?> EventFilters { get; } = [];

        public override bool IsSupportedType(Type type) => type != typeof(UnsupportedHookPoint);

        public override Type GetReflectionType(Type objectType, object? instance)
            => objectType == typeof(HookPoint) ? typeof(TargetHookPoint) : objectType;

        public override ICustomTypeDescriptor? GetTypeDescriptor(Type objectType, object? instance)
            => objectType == typeof(HookPoint) ? new TargetHookPointDescriptor(this) : TypeDescriptor.GetProvider(objectType).GetTypeDescriptor(objectType, instance);
    }

    private sealed class TargetHookPointDescriptor(TargetFrameworkProvider provider) : CustomTypeDescriptor
    {
        private static readonly PropertyDescriptorCollection s_runtimeProperties = TypeDescriptor.GetProperties(typeof(HookPoint));

        public override PropertyDescriptorCollection GetProperties()
            => new([s_runtimeProperties[nameof(HookPoint.X)]!]);

        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes)
        {
            provider.PropertyFilters.Add(attributes);
            return new([s_runtimeProperties[nameof(HookPoint.Y)]!]);
        }

        public override EventDescriptorCollection GetEvents() => new([]);

        public override EventDescriptorCollection GetEvents(Attribute[]? attributes)
        {
            provider.EventFilters.Add(attributes);
            return TypeDescriptor.GetEvents(typeof(HookPoint));
        }

        public override AttributeCollection GetAttributes() => new(new DescriptionAttribute("target framework"));
    }

    private sealed class TestTypeResolutionService : ITypeResolutionService
    {
        public Assembly? GetAssembly(AssemblyName name) => null;

        public Assembly? GetAssembly(AssemblyName name, bool throwOnError) => null;

        public string? GetPathOfAssembly(AssemblyName name) => null;

        public Type? GetType(string name) => GetType(name, throwOnError: false, ignoreCase: false);

        public Type? GetType(string name, bool throwOnError) => GetType(name, throwOnError, ignoreCase: false);

        public Type? GetType(string name, bool throwOnError, bool ignoreCase)
            => Type.GetType(name) ?? typeof(CodeDomSerializerDeserializationHooksTests).Assembly.GetType(name);

        public void ReferenceAssembly(AssemblyName name)
        {
        }
    }

    private sealed class RecordingChangeService : IComponentChangeService
    {
        public List<string> Events { get; } = [];

        public event ComponentEventHandler? ComponentAdded { add { } remove { } }

        public event ComponentEventHandler? ComponentAdding { add { } remove { } }

        public event ComponentChangedEventHandler? ComponentChanged { add { } remove { } }

        public event ComponentChangingEventHandler? ComponentChanging { add { } remove { } }

        public event ComponentEventHandler? ComponentRemoved { add { } remove { } }

        public event ComponentEventHandler? ComponentRemoving { add { } remove { } }

        public event ComponentRenameEventHandler? ComponentRename { add { } remove { } }

        public void OnComponentChanged(object component, MemberDescriptor? member, object? oldValue, object? newValue)
            => Events.Add($"changed:{Describe(component)}");

        public void OnComponentChanging(object component, MemberDescriptor? member)
        {
            if (ThrowOnChanging is not null)
            {
                throw ThrowOnChanging;
            }

            Events.Add($"changing:{Describe(component)}");
        }

        public Exception? ThrowOnChanging { get; set; }

        private static string Describe(object component) => component is HookTarget ? "target" : component.GetType().Name;
    }

    private sealed class RecordingEventBindingService : IEventBindingService
    {
        public List<(object Component, string EventName, string? Handler)> Assignments { get; } = [];

        public PropertyDescriptor GetEventProperty(EventDescriptor e) => new EventHandlerPropertyDescriptor(e, Assignments);

        public string CreateUniqueMethodName(IComponent component, EventDescriptor e) => throw new NotSupportedException();

        public ICollection GetCompatibleMethods(EventDescriptor e) => throw new NotSupportedException();

        public EventDescriptor? GetEvent(PropertyDescriptor property) => throw new NotSupportedException();

        public PropertyDescriptorCollection GetEventProperties(EventDescriptorCollection events) => throw new NotSupportedException();

        public bool ShowCode() => throw new NotSupportedException();

        public bool ShowCode(int lineNumber) => throw new NotSupportedException();

        public bool ShowCode(IComponent component, EventDescriptor e) => throw new NotSupportedException();
    }

    private sealed class EventHandlerPropertyDescriptor : PropertyDescriptor
    {
        private readonly EventDescriptor _event;
        private readonly List<(object Component, string EventName, string? Handler)> _assignments;

        public EventHandlerPropertyDescriptor(EventDescriptor eventDescriptor, List<(object Component, string EventName, string? Handler)> assignments)
            : base(eventDescriptor.Name, [])
        {
            _event = eventDescriptor;
            _assignments = assignments;
        }

        public override Type ComponentType => _event.ComponentType;

        public override bool IsReadOnly => false;

        public override Type PropertyType => typeof(string);

        public override bool CanResetValue(object component) => false;

        public override object? GetValue(object? component) => null;

        public override void ResetValue(object component)
        {
        }

        public override void SetValue(object? component, object? value)
            => _assignments.Add((component!, _event.Name, (string?)value));

        public override bool ShouldSerializeValue(object component) => false;
    }

    private sealed class RecordingNameCreationService(string baseName) : INameCreationService
    {
        public List<Type> RequestedTypes { get; } = [];

        public string CreateName(IContainer? container, Type dataType)
        {
            RequestedTypes.Add(dataType);
            return baseName;
        }

        public bool IsValidName(string name) => true;

        public void ValidateName(string name)
        {
        }
    }

    private sealed class RootOnlyDesignerHost(IComponent? rootComponent) : IDesignerHost
    {
        public IComponent? Root { get; set; } = rootComponent;

        public IComponent RootComponent => Root!;

        public bool Loading => false;

        public bool InTransaction => false;

        public IContainer Container => throw new NotSupportedException();

        public string RootComponentClassName => throw new NotSupportedException();

        public string TransactionDescription => throw new NotSupportedException();

        public event EventHandler? Activated { add { } remove { } }

        public event EventHandler? Deactivated { add { } remove { } }

        public event EventHandler? LoadComplete { add { } remove { } }

        public event DesignerTransactionCloseEventHandler? TransactionClosed { add { } remove { } }

        public event DesignerTransactionCloseEventHandler? TransactionClosing { add { } remove { } }

        public event EventHandler? TransactionOpened { add { } remove { } }

        public event EventHandler? TransactionOpening { add { } remove { } }

        public void Activate() => throw new NotSupportedException();

        public IComponent CreateComponent(Type componentClass) => throw new NotSupportedException();

        public IComponent CreateComponent(Type componentClass, string name) => throw new NotSupportedException();

        public DesignerTransaction CreateTransaction() => throw new NotSupportedException();

        public DesignerTransaction CreateTransaction(string description) => throw new NotSupportedException();

        public void DestroyComponent(IComponent component) => throw new NotSupportedException();

        public IDesigner? GetDesigner(IComponent component) => throw new NotSupportedException();

        public Type? GetType(string typeName) => throw new NotSupportedException();

        public void AddService(Type serviceType, object serviceInstance) => throw new NotSupportedException();

        public void AddService(Type serviceType, object serviceInstance, bool promote) => throw new NotSupportedException();

        public void AddService(Type serviceType, ServiceCreatorCallback callback) => throw new NotSupportedException();

        public void AddService(Type serviceType, ServiceCreatorCallback callback, bool promote) => throw new NotSupportedException();

        public void RemoveService(Type serviceType) => throw new NotSupportedException();

        public void RemoveService(Type serviceType, bool promote) => throw new NotSupportedException();

        public object? GetService(Type serviceType) => null;
    }

    private sealed class InMemoryResourceService(Dictionary<string, object> resources, Dictionary<string, object> metadata) : IResourceService
    {
        public IResourceReader? GetResourceReader(CultureInfo info)
        {
            if (!info.Equals(CultureInfo.InvariantCulture))
            {
                return null;
            }

            using StringWriter writer = new();
            using (ResXResourceWriter resx = new(writer))
            {
                foreach (KeyValuePair<string, object> resource in resources)
                {
                    resx.AddResource(resource.Key, resource.Value);
                }

                foreach (KeyValuePair<string, object> entry in metadata)
                {
                    resx.AddMetadata(entry.Key, entry.Value);
                }
            }

            return new ResXResourceReader(new StringReader(writer.ToString()));
        }

        public IResourceWriter GetResourceWriter(CultureInfo info) => throw new NotSupportedException();
    }

    private sealed class PlainResourceService(Dictionary<string, object> resources) : IResourceService
    {
        public IResourceReader? GetResourceReader(CultureInfo info)
            => info.Equals(CultureInfo.InvariantCulture) ? new DictionaryResourceReader(resources) : null;

        public IResourceWriter GetResourceWriter(CultureInfo info) => throw new NotSupportedException();
    }

    private sealed class DictionaryResourceReader(Dictionary<string, object> resources) : IResourceReader
    {
        public IDictionaryEnumerator GetEnumerator() => new Hashtable(resources).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public void Close()
        {
        }

        public void Dispose()
        {
        }
    }
}
