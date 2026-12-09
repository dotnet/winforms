// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using Microsoft.CSharp;
using Microsoft.VisualBasic;
using Moq;

namespace System.ComponentModel.Design.Serialization.Tests;

public class CodeDomAbsoluteDeltaSerializationTests
{
    [WinFormsTheory]
    [InlineData(0, false)]
    [InlineData(7, true)]
    public void CodeDomSerializer_SerializeMember_SimpleProperty_EmitsOnlyNonDefaultValue(int count, bool expectAssignment)
    {
        // Delta member serialization writes a simple property only when it differs from its DefaultValue.
        using Container container = new();
        Widget widget = new() { Count = count };
        container.Add(widget, "widget");

        string[] lines = SerializeMember(widget, nameof(Widget.Count), absolute: false);

        if (expectAssignment)
        {
            Assert.Equal(["widget.Count = 7;"], lines);
        }
        else
        {
            Assert.Empty(lines);
        }
    }

    [WinFormsFact]
    public void CodeDomSerializer_SerializeMemberAbsolute_DefaultSimpleProperty_EmitsNoAssignment()
    {
        // The absolute context only forces content members; a plain property at its default value still produces
        // no code (the serialization store records it as a default to reset instead).
        using Container container = new();
        Widget widget = new();
        container.Add(widget, "widget");

        Assert.Empty(SerializeMember(widget, nameof(Widget.Count), absolute: true));
        Assert.Empty(SerializeMember(widget, nameof(Widget.Caption), absolute: true));
    }

    [WinFormsFact]
    public void CodeDomSerializer_SerializeMemberAbsolute_NonDefaultSimpleProperty_EmitsSameAssignmentAsDelta()
    {
        // For a modified simple property, absolute and delta member serialization produce the same assignment.
        using Container container = new();
        Widget widget = new() { Caption = "Changed" };
        container.Add(widget, "widget");

        string[] delta = SerializeMember(widget, nameof(Widget.Caption), absolute: false);
        string[] absolute = SerializeMember(widget, nameof(Widget.Caption), absolute: true);

        Assert.Equal(["widget.Caption = \"Changed\";"], delta);
        Assert.Equal(delta, absolute);
    }

    [WinFormsFact]
    public void CodeDomSerializer_SerializeMember_EmptyContentCollection_EmitsNothingButAbsoluteEmitsClear()
    {
        // An empty content collection is unmodified, so delta serialization omits it, while member-absolute
        // serialization must emit Clear() so an existing instance is reset to the empty state.
        using Container container = new();
        Widget widget = new();
        container.Add(widget, "widget");

        Assert.Empty(SerializeMember(widget, nameof(Widget.Items), absolute: false));
        Assert.Equal(["widget.Items.Clear();"], SerializeMember(widget, nameof(Widget.Items), absolute: true));
    }

    [WinFormsFact]
    public void CodeDomSerializer_SerializeMember_PopulatedContentCollection_AbsoluteClearsBeforeAdding()
    {
        // A populated content collection is serialized in both modes; only the absolute form clears the existing
        // contents first, and it emits exactly the same add statements after the Clear() call.
        using Container container = new();
        Widget widget = new();
        widget.Items.Add("a");
        widget.Items.Add("b");
        container.Add(widget, "widget");

        string[] delta = SerializeMember(widget, nameof(Widget.Items), absolute: false);
        string[] absolute = SerializeMember(widget, nameof(Widget.Items), absolute: true);

        Assert.NotEmpty(delta);
        Assert.DoesNotContain("widget.Items.Clear();", delta);
        int first = Array.FindIndex(delta, line => line.Contains("\"a\"", StringComparison.Ordinal));
        int second = Array.FindIndex(delta, line => line.Contains("\"b\"", StringComparison.Ordinal));
        Assert.True(first >= 0 && second >= 0 && first <= second, string.Join(Environment.NewLine, delta));
        if (first == second)
        {
            string line = delta[first];
            Assert.True(line.IndexOf("\"a\"", StringComparison.Ordinal) < line.IndexOf("\"b\"", StringComparison.Ordinal), line);
        }

        Assert.Equal(["widget.Items.Clear();", .. delta], absolute);
    }

    [WinFormsFact]
    public void CodeDomSerializer_SerializeMemberAbsolute_EmptyContentCollection_RendersClearInVisualBasic()
    {
        // The absolute Clear() statement is a language-neutral CodeDOM invocation that also renders as Visual Basic.
        using Container container = new();
        Widget widget = new();
        container.Add(widget, "widget");

        CodeStatementCollection statements = SerializeMemberStatements(widget, nameof(Widget.Items), absolute: true);

        CodeExpressionStatement statement = Assert.IsType<CodeExpressionStatement>(Assert.Single(statements));
        CodeMethodInvokeExpression invoke = Assert.IsType<CodeMethodInvokeExpression>(statement.Expression);
        Assert.Equal("Clear", invoke.Method.MethodName);
        Assert.Empty(invoke.Parameters);
        CodePropertyReferenceExpression target = Assert.IsType<CodePropertyReferenceExpression>(invoke.Method.TargetObject);
        Assert.Equal(nameof(Widget.Items), target.PropertyName);

        using VBCodeProvider provider = new();
        Assert.Equal(["widget.Items.Clear"], Render(provider, statements));
    }

    [WinFormsFact]
    public void CodeDomSerializer_SerializeAndSerializeAbsolute_DifferOnlyByUnmodifiedContentMembers()
    {
        // Whole-object delta serialization omits unmodified members. Whole-object absolute serialization adds a
        // Clear() for every unmodified content collection, but still omits default simple properties.
        using Container container = new();
        Widget widget = new() { Count = 7 };
        container.Add(widget, "widget");

        string[] delta = SerializeObject(widget, absolute: false);
        string[] absolute = SerializeObject(widget, absolute: true);

        Assert.Contains("widget.Count = 7;", delta);
        Assert.DoesNotContain(delta, line => line.StartsWith("widget.Caption", StringComparison.Ordinal));
        Assert.DoesNotContain(delta, line => line.StartsWith("widget.Items", StringComparison.Ordinal));
        Assert.DoesNotContain(delta, line => line.StartsWith("widget.Tags", StringComparison.Ordinal));

        Assert.Contains("widget.Count = 7;", absolute);
        Assert.Contains("widget.Items.Clear();", absolute);
        Assert.Contains("widget.Tags.Clear();", absolute);
        Assert.DoesNotContain(absolute, line => line.StartsWith("widget.Caption", StringComparison.Ordinal));
        Assert.Equal(delta.Length + 2, absolute.Length);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CodeDomSerializer_SerializeMember_UnsupportedMemberDescriptor_ThrowsNotSupportedException(bool absolute)
    {
        // Only properties and events can be serialized; any other MemberDescriptor kind must throw instead of
        // silently producing empty code, and the absolute path must still pop its context.
        using Container container = new();
        Widget widget = new();
        container.Add(widget, "widget");
        CustomMemberDescriptor member = new("Custom");

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            IDesignerSerializationManager serializationManager = manager;
            CodeDomSerializer serializer = GetSerializer(serializationManager);

            NotSupportedException exception = Assert.Throws<NotSupportedException>(() => absolute
                ? serializer.SerializeMemberAbsolute(serializationManager, widget, member)
                : serializer.SerializeMember(serializationManager, widget, member));

            Assert.Contains(typeof(CustomMemberDescriptor).FullName!, exception.Message, StringComparison.Ordinal);
            Assert.Null(serializationManager.Context[typeof(MemberDescriptor)]);
            Assert.Null(serializationManager.Context[typeof(SerializeAbsoluteContext)]);
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CodeDomSerializer_SerializeMember_EventWithoutBindingService_ReturnsEmptyStatements(bool absolute)
    {
        // Events are a supported member kind: without an event binding service there is nothing to write, so the
        // call succeeds with an empty statement collection rather than throwing.
        using Container container = new();
        Widget widget = new();
        container.Add(widget, "widget");
        EventDescriptor changed = TypeDescriptor.GetEvents(widget)[nameof(Widget.Changed)]!;

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            IDesignerSerializationManager serializationManager = manager;
            CodeDomSerializer serializer = GetSerializer(serializationManager);

            CodeStatementCollection statements = absolute
                ? serializer.SerializeMemberAbsolute(serializationManager, widget, changed)
                : serializer.SerializeMember(serializationManager, widget, changed);

            Assert.Empty(statements);
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CodeDomSerializer_SerializeMember_BoundEvent_EmitsAttachStatement(bool absolute)
    {
        // With an event binding service reporting a handler, both member serialization paths emit the same
        // event attach statement targeting the component's event and naming the bound handler.
        using Container container = new();
        Widget widget = new();
        container.Add(widget, "widget");
        EventDescriptor changed = TypeDescriptor.GetEvents(widget)[nameof(Widget.Changed)]!;

        Mock<PropertyDescriptor> handlerProperty = new(MockBehavior.Strict, "Changed", Array.Empty<Attribute>());
        handlerProperty.Setup(p => p.GetValue(widget)).Returns("widget_Changed");
        Mock<IEventBindingService> eventBindings = new(MockBehavior.Strict);
        eventBindings.Setup(s => s.GetEventProperty(changed)).Returns(handlerProperty.Object);
        Mock<IServiceProvider> services = new();
        services.Setup(p => p.GetService(typeof(IEventBindingService))).Returns(eventBindings.Object);

        DesignerSerializationManager manager = new(services.Object);
        using (manager.CreateSession())
        {
            IDesignerSerializationManager serializationManager = manager;
            CodeDomSerializer serializer = GetSerializer(serializationManager);

            CodeStatementCollection statements = absolute
                ? serializer.SerializeMemberAbsolute(serializationManager, widget, changed)
                : serializer.SerializeMember(serializationManager, widget, changed);

            Assert.Empty(manager.Errors);
            CodeAttachEventStatement attach = Assert.IsType<CodeAttachEventStatement>(Assert.Single(statements));
            Assert.Equal(nameof(Widget.Changed), attach.Event.EventName);
            CodeDelegateCreateExpression handler = Assert.IsType<CodeDelegateCreateExpression>(attach.Listener);
            Assert.Equal("widget_Changed", handler.MethodName);
            Assert.IsType<CodeThisReferenceExpression>(handler.TargetObject);

            using CSharpCodeProvider provider = new();
            Assert.Equal(
                ["widget.Changed += new System.EventHandler(this.widget_Changed);"],
                Render(provider, statements));
            Assert.Null(serializationManager.Context[typeof(SerializeAbsoluteContext)]);
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CodeDomSerializer_SerializeMember_NullArguments_ThrowArgumentNullException(bool absolute)
    {
        // Both member serialization entry points validate the manager, owning object and member.
        CodeDomSerializer serializer = new();
        Widget widget = new();
        PropertyDescriptor count = TypeDescriptor.GetProperties(widget)[nameof(Widget.Count)]!;
        DesignerSerializationManager manager = new();

        Assert.Throws<ArgumentNullException>("manager", () => Invoke(null!, widget, count));
        Assert.Throws<ArgumentNullException>("owningObject", () => Invoke(manager, null!, count));
        Assert.Throws<ArgumentNullException>("member", () => Invoke(manager, widget, null!));

        CodeStatementCollection Invoke(IDesignerSerializationManager m, object o, MemberDescriptor d) => absolute
            ? serializer.SerializeMemberAbsolute(m, o, d)
            : serializer.SerializeMember(m, o, d);
    }

    [WinFormsFact]
    public void CodeDomSerializer_SerializeAbsoluteAndSerializeMemberAbsolute_PushScopedAbsoluteContext()
    {
        // SerializeAbsolute exposes an all-members absolute context to Serialize, SerializeMemberAbsolute exposes a
        // context bound to the requested member to SerializeMember, and both remove the context afterwards.
        Widget widget = new();
        PropertyDescriptor items = TypeDescriptor.GetProperties(widget)[nameof(Widget.Items)]!;
        PropertyDescriptor tags = TypeDescriptor.GetProperties(widget)[nameof(Widget.Tags)]!;
        ContextCapturingSerializer serializer = new();

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            IDesignerSerializationManager serializationManager = manager;

            serializer.SerializeAbsolute(serializationManager, widget);
            Assert.NotNull(serializer.Captured);
            Assert.Null(serializer.Captured.Member);
            Assert.True(serializer.Captured.ShouldSerialize(items));
            Assert.True(serializer.Captured.ShouldSerialize(tags));
            Assert.Null(serializationManager.Context[typeof(SerializeAbsoluteContext)]);

            serializer.Captured = null;
            serializer.SerializeMemberAbsolute(serializationManager, widget, items);
            Assert.NotNull(serializer.Captured);
            Assert.Same(items, serializer.Captured.Member);
            Assert.True(serializer.Captured.ShouldSerialize(items));
            Assert.False(serializer.Captured.ShouldSerialize(tags));
            Assert.Null(serializationManager.Context[typeof(SerializeAbsoluteContext)]);

            serializer.Captured = null;
            serializer.Serialize(serializationManager, widget);
            serializer.SerializeMember(serializationManager, widget, items);
            Assert.Null(serializer.Captured);
        }
    }

    [WinFormsTheory]
    [InlineData(false, new string[0], new[] { "stale" })]
    [InlineData(true, new string[0], new string[0])]
    [InlineData(false, new[] { "a", "b" }, new[] { "stale", "a", "b" })]
    [InlineData(true, new[] { "a", "b" }, new[] { "a", "b" })]
    public void CodeDomComponentSerializationService_DeserializeTo_ContentCollection_AbsoluteReplacesDeltaAppends(
        bool absolute,
        string[] sourceItems,
        string[] expectedItems)
    {
        // Applying a stored content collection to an existing component: delta data only adds the source items to
        // the existing contents, while member-absolute data clears the existing contents first. Source items keep
        // their original order in both modes.
        CodeDomComponentSerializationService service = new();
        SerializationStore store = service.CreateStore();

        using (Container sourceContainer = new())
        {
            Widget source = new();
            source.Items.AddRange(sourceItems);
            sourceContainer.Add(source, "widget");
            PropertyDescriptor items = TypeDescriptor.GetProperties(source)[nameof(Widget.Items)]!;

            if (absolute)
            {
                service.SerializeMemberAbsolute(store, source, items);
            }
            else
            {
                service.SerializeMember(store, source, items);
            }

            store.Close();
        }

        Assert.Empty(store.Errors);

        using Container targetContainer = new();
        Widget target = new();
        target.Items.Add("stale");
        targetContainer.Add(target, "widget");

        service.DeserializeTo(store, targetContainer, validateRecycledTypes: true, applyDefaults: true);

        Assert.Equal(expectedItems, target.Items);
        Assert.Same(target, Assert.Single(targetContainer.Components.Cast<IComponent>()));
    }

    [WinFormsTheory]
    [InlineData(false, true, 0)]
    [InlineData(true, true, 0)]
    [InlineData(false, false, 3)]
    [InlineData(true, false, 3)]
    public void CodeDomComponentSerializationService_DeserializeTo_DefaultSimpleMember_ResetsExistingValue(
        bool absolute,
        bool applyDefaults,
        int expectedCount)
    {
        // A simple property stored at its default value produces no code in either mode, but the store records it
        // as a default. Applying the store resets a modified existing component back to the default only when
        // defaults are applied; otherwise the existing value is kept.
        CodeDomComponentSerializationService service = new();
        SerializationStore store = service.CreateStore();

        using (Container sourceContainer = new())
        {
            Widget source = new();
            sourceContainer.Add(source, "widget");
            PropertyDescriptor count = TypeDescriptor.GetProperties(source)[nameof(Widget.Count)]!;

            if (absolute)
            {
                service.SerializeMemberAbsolute(store, source, count);
            }
            else
            {
                service.SerializeMember(store, source, count);
            }

            store.Close();
        }

        Assert.Empty(store.Errors);

        using Container targetContainer = new();
        Widget target = new() { Count = 3, Caption = "Kept" };
        targetContainer.Add(target, "widget");

        service.DeserializeTo(store, targetContainer, validateRecycledTypes: true, applyDefaults);

        Assert.Equal(expectedCount, target.Count);
        Assert.Equal("Kept", target.Caption);
    }

    private static CodeDomSerializer GetSerializer(IDesignerSerializationManager manager)
        => Assert.IsAssignableFrom<CodeDomSerializer>(manager.GetSerializer(typeof(Widget), typeof(CodeDomSerializer)));

    private static CodeStatementCollection SerializeMemberStatements(Widget widget, string memberName, bool absolute)
    {
        PropertyDescriptor property = TypeDescriptor.GetProperties(widget)[memberName]!;
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            IDesignerSerializationManager serializationManager = manager;
            CodeDomSerializer serializer = GetSerializer(serializationManager);

            CodeStatementCollection statements = absolute
                ? serializer.SerializeMemberAbsolute(serializationManager, widget, property)
                : serializer.SerializeMember(serializationManager, widget, property);

            Assert.Null(serializationManager.Context[typeof(MemberDescriptor)]);
            Assert.Empty(manager.Errors);
            return statements;
        }
    }

    private static string[] SerializeMember(Widget widget, string memberName, bool absolute)
    {
        using CSharpCodeProvider provider = new();
        return Render(provider, SerializeMemberStatements(widget, memberName, absolute));
    }

    private static string[] SerializeObject(Widget widget, bool absolute)
    {
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            IDesignerSerializationManager serializationManager = manager;
            CodeDomSerializer serializer = GetSerializer(serializationManager);

            object? result = absolute
                ? serializer.SerializeAbsolute(serializationManager, widget)
                : serializer.Serialize(serializationManager, widget);

            Assert.Null(serializationManager.Context[typeof(SerializeAbsoluteContext)]);
            Assert.Empty(manager.Errors);
            using CSharpCodeProvider provider = new();
            return Render(provider, Assert.IsType<CodeStatementCollection>(result));
        }
    }

    private static string[] Render(CodeDomProvider provider, CodeStatementCollection statements)
    {
        List<string> lines = [];
        foreach (CodeStatement statement in statements)
        {
            using StringWriter writer = new();
            provider.GenerateCodeFromStatement(statement, writer, new CodeGeneratorOptions());
            lines.AddRange(writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        return [.. lines.Where(line => !line.StartsWith("//", StringComparison.Ordinal) && !line.StartsWith('\''))];
    }

    private sealed class ContextCapturingSerializer : CodeDomSerializer
    {
        public SerializeAbsoluteContext? Captured { get; set; }

        public override object? Serialize(IDesignerSerializationManager manager, object value)
        {
            Captured = manager.Context[typeof(SerializeAbsoluteContext)] as SerializeAbsoluteContext;
            return null;
        }

        public override CodeStatementCollection SerializeMember(IDesignerSerializationManager manager, object owningObject, MemberDescriptor member)
        {
            Captured = manager.Context[typeof(SerializeAbsoluteContext)] as SerializeAbsoluteContext;
            return [];
        }
    }

    private sealed class CustomMemberDescriptor(string name) : MemberDescriptor(name)
    {
    }

    private sealed class Widget : Component
    {
        [DefaultValue(0)]
        public int Count { get; set; }

        [DefaultValue("Default")]
        public string Caption { get; set; } = "Default";

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public List<string> Items { get; } = [];

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public List<string> Tags { get; } = [];

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        private bool ShouldSerializeItems() => Items.Count > 0;

        private bool ShouldSerializeTags() => Tags.Count > 0;
    }
}
