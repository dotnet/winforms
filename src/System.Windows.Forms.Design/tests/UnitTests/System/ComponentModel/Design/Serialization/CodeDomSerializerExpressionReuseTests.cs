// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.Collections;
using System.Reflection;
using System.Runtime.Serialization;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Tests how CodeDOM serializers reuse expressions already associated with an instance, so that repeated and
///  circular references neither serialize nor deserialize the same object twice.
/// </summary>
public class CodeDomSerializerExpressionReuseTests
{
    // Scenario: once an expression is associated with an object, every lookup for that same object returns the
    // same expression and the object counts as serialized. The table is keyed by identity, so an equal but
    // distinct object is not treated as already serialized.
    [Fact]
    public void SetExpression_SameInstance_IsReusedByIdentity()
    {
        DesignerSerializationManager serializationManager = new();
        using IDisposable session = serializationManager.CreateSession();
        IDesignerSerializationManager manager = serializationManager;
        ExpressionProbe probe = new();
        EqualByLabel value = new("same");
        EqualByLabel equalValue = new("same");
        CodeVariableReferenceExpression expression = new("value1");

        Assert.Equal(value, equalValue);
        Assert.False(probe.IsSerializedProbe(manager, value));

        probe.SetExpressionProbe(manager, value, expression);

        Assert.Same(expression, probe.GetExpressionProbe(manager, value));
        Assert.Same(expression, probe.GetExpressionProbe(manager, value));
        Assert.True(probe.IsSerializedProbe(manager, value));
        Assert.False(probe.IsSerializedProbe(manager, value, honorPreset: true));

        Assert.Null(probe.GetExpressionProbe(manager, equalValue));
        Assert.False(probe.IsSerializedProbe(manager, equalValue));
    }

    // Scenario: associating a new expression with an object replaces the previous one, including whether it is
    // a preset expression. Only preset expressions satisfy the preset-honoring serialized check.
    [Fact]
    public void SetExpression_SameInstanceTwice_ReplacesExpressionAndPresetState()
    {
        DesignerSerializationManager serializationManager = new();
        using IDisposable session = serializationManager.CreateSession();
        IDesignerSerializationManager manager = serializationManager;
        ExpressionProbe probe = new();
        object value = new();
        CodeVariableReferenceExpression first = new("first");
        CodePropertyReferenceExpression preset = new(new CodeThisReferenceExpression(), "Preset");
        CodeVariableReferenceExpression last = new("last");

        probe.SetExpressionProbe(manager, value, first);
        probe.SetExpressionProbe(manager, value, preset, isPreset: true);

        Assert.Same(preset, probe.GetExpressionProbe(manager, value));
        Assert.True(probe.IsSerializedProbe(manager, value));
        Assert.True(probe.IsSerializedProbe(manager, value, honorPreset: true));

        probe.SetExpressionProbe(manager, value, last);

        Assert.Same(last, probe.GetExpressionProbe(manager, value));
        Assert.True(probe.IsSerializedProbe(manager, value));
        Assert.False(probe.IsSerializedProbe(manager, value, honorPreset: true));
    }

    // Scenario: expressions are tracked per serialization session. A new session starts with no associations, so
    // objects serialized earlier are serialized again rather than referring to stale expressions.
    [Fact]
    public void SetExpression_NewSession_DoesNotReusePreviousExpression()
    {
        DesignerSerializationManager manager = new();
        ExpressionProbe probe = new();
        object value = new();

        using (manager.CreateSession())
        {
            probe.SetExpressionProbe(manager, value, new CodeVariableReferenceExpression("value1"));
            Assert.True(probe.IsSerializedProbe(manager, value));
        }

        using IDisposable session = manager.CreateSession();

        Assert.False(probe.IsSerializedProbe(manager, value));
        Assert.Null(probe.GetExpressionProbe(manager, value));
    }

    // Scenario: the root object and the value preset by the current expression context both have expressions
    // without being serialized. Lookups return those expressions only for the exact same instance, and an
    // explicitly associated expression takes precedence over either of them.
    [Fact]
    public void GetExpression_RootAndPresetContexts_ReuseContextExpressionsForSameInstance()
    {
        DesignerSerializationManager serializationManager = new();
        using IDisposable session = serializationManager.CreateSession();
        IDesignerSerializationManager manager = serializationManager;
        ExpressionProbe probe = new();
        EqualByLabel root = new("root");
        EqualByLabel preset = new("preset");
        CodeThisReferenceExpression rootExpression = new();
        CodePropertyReferenceExpression presetExpression = new(rootExpression, "Preset");

        manager.Context.Push(new RootContext(rootExpression, root));
        manager.Context.Push(new ExpressionContext(presetExpression, typeof(EqualByLabel), root, preset));
        try
        {
            Assert.Same(rootExpression, probe.GetExpressionProbe(manager, root));
            Assert.Same(presetExpression, probe.GetExpressionProbe(manager, preset));
            Assert.Null(probe.GetExpressionProbe(manager, new EqualByLabel("root")));
            Assert.Null(probe.GetExpressionProbe(manager, new EqualByLabel("preset")));

            // Context expressions alone do not mark an object as serialized.
            Assert.False(probe.IsSerializedProbe(manager, root));
            Assert.False(probe.IsSerializedProbe(manager, preset));

            CodeVariableReferenceExpression rootOverride = new("rootOverride");
            CodeVariableReferenceExpression presetOverride = new("presetOverride");
            probe.SetExpressionProbe(manager, root, rootOverride);
            probe.SetExpressionProbe(manager, preset, presetOverride);

            Assert.Same(rootOverride, probe.GetExpressionProbe(manager, root));
            Assert.Same(presetOverride, probe.GetExpressionProbe(manager, preset));
        }
        finally
        {
            manager.Context.Pop();
            manager.Context.Pop();
        }
    }

    // Scenario: serializing the same object twice must reuse the first result. The object's serializer runs
    // once, its creation statements are emitted once, and both calls return the same reference expression.
    [Fact]
    public void SerializeToExpression_SameValueTwice_SerializesOnce()
    {
        DesignerSerializationManager serializationManager = new();
        CountingNodeSerializer nodeSerializer = new();
        using IDisposable session = serializationManager.CreateSession();
        IDesignerSerializationManager manager = serializationManager;
        manager.AddSerializationProvider(new NodeSerializerProvider(nodeSerializer));
        ExpressionProbe probe = new();
        Node node = new() { Label = "A" };
        CodeStatementCollection statements = [];

        manager.Context.Push(statements);
        try
        {
            CodeExpression? first = probe.SerializeToExpressionProbe(manager, node);
            CodeExpression? second = probe.SerializeToExpressionProbe(manager, node);

            CodeVariableReferenceExpression reference = Assert.IsType<CodeVariableReferenceExpression>(first);
            Assert.Same(first, second);
            Assert.Equal("node1", reference.VariableName);
            Assert.Equal(1, nodeSerializer.SerializeCount);
        }
        finally
        {
            manager.Context.Pop();
        }

        CodeVariableDeclarationStatement declaration = Assert.Single(statements.OfType<CodeVariableDeclarationStatement>());
        Assert.Equal("node1", declaration.Name);
        AssertCreates<Node>(declaration);
        Assert.Single(statements.OfType<CodeAssignStatement>(), s => IsPropertyAssign(s, "node1", nameof(Node.Label)));
        Assert.Empty(serializationManager.Errors);
    }

    // Scenario: a content property's object already exists on its owner, so it is serialized through the
    // preset property expression instead of being created again. Its members are assigned through that
    // expression and the object is recorded as preset.
    [Fact]
    public void SerializeToExpression_ContentPropertyValue_ReusesPresetExpression()
    {
        DesignerSerializationManager serializationManager = new();
        using IDisposable session = serializationManager.CreateSession();
        IDesignerSerializationManager manager = serializationManager;
        ExpressionProbe probe = new();
        SettingsOwner owner = new();
        owner.Settings.Label = "configured";
        CodeStatementCollection statements = [];

        manager.Context.Push(statements);
        try
        {
            CodeVariableReferenceExpression ownerReference =
                Assert.IsType<CodeVariableReferenceExpression>(probe.SerializeToExpressionProbe(manager, owner));

            CodePropertyReferenceExpression settingsExpression =
                Assert.IsType<CodePropertyReferenceExpression>(probe.GetExpressionProbe(manager, owner.Settings));
            Assert.Equal(nameof(SettingsOwner.Settings), settingsExpression.PropertyName);
            Assert.Same(ownerReference, settingsExpression.TargetObject);
            Assert.True(probe.IsSerializedProbe(manager, owner.Settings, honorPreset: true));
            Assert.Null(manager.GetName(owner.Settings));
        }
        finally
        {
            manager.Context.Pop();
        }

        CodeVariableDeclarationStatement declaration = Assert.Single(statements.OfType<CodeVariableDeclarationStatement>());
        Assert.Equal(typeof(SettingsOwner).FullName, declaration.Type.BaseType);
        AssertCreates<SettingsOwner>(declaration);

        CodeAssignStatement labelAssign = Assert.Single(statements.OfType<CodeAssignStatement>());
        CodePropertyReferenceExpression labelProperty = Assert.IsType<CodePropertyReferenceExpression>(labelAssign.Left);
        Assert.Equal(nameof(Settings.Label), labelProperty.PropertyName);
        CodePropertyReferenceExpression settingsProperty = Assert.IsType<CodePropertyReferenceExpression>(labelProperty.TargetObject);
        Assert.Equal(nameof(SettingsOwner.Settings), settingsProperty.PropertyName);
        Assert.Equal(declaration.Name, Assert.IsType<CodeVariableReferenceExpression>(settingsProperty.TargetObject).VariableName);
        Assert.Equal("configured", Assert.IsType<CodePrimitiveExpression>(labelAssign.Right).Value);
        Assert.Empty(serializationManager.Errors);
    }

    // Scenario: two content properties expose the same object. The first property visited registers its preset
    // expression and serializes the object's members; the second reuses that expression instead of serializing
    // the shared object again.
    [Fact]
    public void SerializeToExpression_SharedContentValue_SerializesMembersOnce()
    {
        DesignerSerializationManager serializationManager = new();
        using IDisposable session = serializationManager.CreateSession();
        IDesignerSerializationManager manager = serializationManager;
        ExpressionProbe probe = new();
        SharedSettingsOwner owner = new();
        owner.Primary.Label = "shared";
        CodeStatementCollection statements = [];

        Assert.Same(owner.Primary, owner.Secondary);

        manager.Context.Push(statements);
        CodePropertyReferenceExpression settingsExpression;
        try
        {
            Assert.IsType<CodeVariableReferenceExpression>(probe.SerializeToExpressionProbe(manager, owner));
            settingsExpression = Assert.IsType<CodePropertyReferenceExpression>(probe.GetExpressionProbe(manager, owner.Primary));
            Assert.True(probe.IsSerializedProbe(manager, owner.Primary, honorPreset: true));
        }
        finally
        {
            manager.Context.Pop();
        }

        Assert.Contains(settingsExpression.PropertyName, new[] { nameof(SharedSettingsOwner.Primary), nameof(SharedSettingsOwner.Secondary) });
        AssertCreates<SharedSettingsOwner>(Assert.Single(statements.OfType<CodeVariableDeclarationStatement>()));

        CodeAssignStatement labelAssign = Assert.Single(statements.OfType<CodeAssignStatement>());
        CodePropertyReferenceExpression labelProperty = Assert.IsType<CodePropertyReferenceExpression>(labelAssign.Left);
        Assert.Equal(nameof(Settings.Label), labelProperty.PropertyName);
        Assert.Same(settingsExpression, labelProperty.TargetObject);
        Assert.Equal("shared", Assert.IsType<CodePrimitiveExpression>(labelAssign.Right).Value);
        Assert.Empty(serializationManager.Errors);
    }

    // Scenario: two objects that reference each other form a cycle. Serialization must terminate, declare each
    // object exactly once, and express each back reference with the other object's existing variable.
    [Fact]
    public void SerializeToExpression_MutualReferences_DeclaresEachObjectOnce()
    {
        DesignerSerializationManager serializationManager = new();
        using IDisposable session = serializationManager.CreateSession();
        IDesignerSerializationManager manager = serializationManager;
        ExpressionProbe probe = new();
        Node first = new() { Label = "A" };
        Node second = new() { Label = "B", Peer = first };
        first.Peer = second;
        CodeStatementCollection statements = [];

        manager.Context.Push(statements);
        try
        {
            CodeVariableReferenceExpression firstReference =
                Assert.IsType<CodeVariableReferenceExpression>(probe.SerializeToExpressionProbe(manager, first));
            CodeVariableReferenceExpression secondReference =
                Assert.IsType<CodeVariableReferenceExpression>(probe.GetExpressionProbe(manager, second));

            Assert.NotEqual(firstReference.VariableName, secondReference.VariableName);
            Assert.Same(firstReference, probe.SerializeToExpressionProbe(manager, first));
            Assert.Same(secondReference, probe.SerializeToExpressionProbe(manager, second));

            Assert.Equal(
                [firstReference.VariableName, secondReference.VariableName],
                statements.OfType<CodeVariableDeclarationStatement>().Select(d => d.Name).Order());
            Assert.All(statements.OfType<CodeVariableDeclarationStatement>(), AssertCreates<Node>);

            CodeAssignStatement firstPeer = Assert.Single(
                statements.OfType<CodeAssignStatement>(),
                s => IsPropertyAssign(s, firstReference.VariableName, nameof(Node.Peer)));
            Assert.Equal(secondReference.VariableName, Assert.IsType<CodeVariableReferenceExpression>(firstPeer.Right).VariableName);

            CodeAssignStatement secondPeer = Assert.Single(
                statements.OfType<CodeAssignStatement>(),
                s => IsPropertyAssign(s, secondReference.VariableName, nameof(Node.Peer)));
            Assert.Equal(firstReference.VariableName, Assert.IsType<CodeVariableReferenceExpression>(secondPeer.Right).VariableName);
        }
        finally
        {
            manager.Context.Pop();
        }

        Assert.Empty(serializationManager.Errors);
    }

    // Scenario: an object that references itself is the smallest cycle. It is declared once and the
    // self reference is assigned from its own variable.
    [Fact]
    public void SerializeToExpression_SelfReference_DeclaresObjectOnce()
    {
        DesignerSerializationManager serializationManager = new();
        using IDisposable session = serializationManager.CreateSession();
        IDesignerSerializationManager manager = serializationManager;
        ExpressionProbe probe = new();
        Node node = new() { Label = "self" };
        node.Peer = node;
        CodeStatementCollection statements = [];

        manager.Context.Push(statements);
        try
        {
            CodeVariableReferenceExpression reference =
                Assert.IsType<CodeVariableReferenceExpression>(probe.SerializeToExpressionProbe(manager, node));

            CodeVariableDeclarationStatement declaration = Assert.Single(statements.OfType<CodeVariableDeclarationStatement>());
            Assert.Equal(reference.VariableName, declaration.Name);
            AssertCreates<Node>(declaration);
            CodeAssignStatement peerAssign = Assert.Single(
                statements.OfType<CodeAssignStatement>(),
                s => IsPropertyAssign(s, reference.VariableName, nameof(Node.Peer)));
            Assert.Equal(reference.VariableName, Assert.IsType<CodeVariableReferenceExpression>(peerAssign.Right).VariableName);
        }
        finally
        {
            manager.Context.Pop();
        }

        Assert.Empty(serializationManager.Errors);
    }

    // Scenario: generated code can reference components before their creation statements, reference each
    // other in a cycle, reference themselves and reference the root repeatedly. Loading it must create each
    // component exactly once and wire every reference to that single instance.
    [Fact]
    public void TypeCodeDomSerializer_Deserialize_CircularAndRepeatedReferences_CreatesEachComponentOnce()
    {
        CodeTypeDeclaration declaration = CreateRootDeclaration(
            "first",
            "second",
            Create("first"),
            Assign("first", nameof(PeerComponent.Peer), Field("second")),
            Assign("first", nameof(PeerComponent.Backup), Field("second")),
            Assign("first", nameof(PeerComponent.Owner), new CodeThisReferenceExpression()),
            Create("second"),
            Assign("second", nameof(PeerComponent.Peer), Field("first")),
            Assign("second", nameof(PeerComponent.Backup), Field("second")),
            Assign("second", nameof(PeerComponent.Owner), new CodeThisReferenceExpression()));

        (RootComponent root, Container container, IList errors, List<PeerComponent> created) = Deserialize(declaration);

        Assert.Empty(errors);
        Assert.Equal(3, container.Components.Count);
        PeerComponent first = Assert.IsType<PeerComponent>(container.Components["first"]);
        PeerComponent second = Assert.IsType<PeerComponent>(container.Components["second"]);
        Assert.Same(root, container.Components[nameof(RootComponent)]);
        Assert.Equal([first, second], created);

        Assert.Same(second, first.Peer);
        Assert.Same(second, first.Backup);
        Assert.Same(root, first.Owner);
        Assert.Same(first, second.Peer);
        Assert.Same(second, second.Backup);
        Assert.Same(root, second.Owner);
    }

    // Scenario: a component declared twice must not be created twice. The second creation is reported as a
    // duplicate declaration and later references keep using the first instance.
    [Fact]
    public void TypeCodeDomSerializer_Deserialize_DuplicateCreation_ReportsErrorAndKeepsFirstInstance()
    {
        CodeTypeDeclaration declaration = CreateRootDeclaration(
            "first",
            "second",
            Create("first"),
            Create("second"),
            Create("first"),
            Assign("second", nameof(PeerComponent.Peer), Field("first")));

        (_, Container container, IList errors, List<PeerComponent> created) = Deserialize(declaration);

        SerializationException error = Assert.IsType<SerializationException>(Assert.Single(errors));
        Assert.Equal(string.Format(SR.SerializationManagerDuplicateComponentDecl, "first"), error.Message);
        Assert.Equal(3, container.Components.Count);
        PeerComponent first = Assert.IsType<PeerComponent>(container.Components["first"]);
        PeerComponent second = Assert.IsType<PeerComponent>(container.Components["second"]);
        Assert.Equal([first, second], created);
        Assert.Same(first, second.Peer);
    }

    private static void AssertCreates<T>(CodeVariableDeclarationStatement declaration)
    {
        CodeObjectCreateExpression creation = Assert.IsType<CodeObjectCreateExpression>(declaration.InitExpression);
        Assert.Equal(typeof(T).FullName, creation.CreateType.BaseType);
        Assert.Empty(creation.Parameters);
    }

    private static bool IsPropertyAssign(CodeAssignStatement statement, string variableName, string propertyName) =>
        statement.Left is CodePropertyReferenceExpression { TargetObject: CodeVariableReferenceExpression target } property
            && target.VariableName == variableName
            && property.PropertyName == propertyName;

    private static CodeFieldReferenceExpression Field(string name) => new(new CodeThisReferenceExpression(), name);

    private static CodeAssignStatement Create(string name) =>
        new(Field(name), new CodeObjectCreateExpression(typeof(PeerComponent)));

    private static CodeAssignStatement Assign(string name, string propertyName, CodeExpression value) =>
        new(new CodePropertyReferenceExpression(Field(name), propertyName), value);

    private static CodeTypeDeclaration CreateRootDeclaration(string firstField, string secondField, params CodeStatement[] statements)
    {
        CodeTypeDeclaration declaration = new(nameof(RootComponent));
        declaration.BaseTypes.Add(typeof(RootComponent));
        declaration.Members.Add(new CodeMemberField(typeof(PeerComponent), firstField));
        declaration.Members.Add(new CodeMemberField(typeof(PeerComponent), secondField));
        CodeConstructor constructor = new();
        constructor.Statements.AddRange(statements);
        declaration.Members.Add(constructor);
        return declaration;
    }

    private static (RootComponent Root, Container Container, IList Errors, List<PeerComponent> Created) Deserialize(CodeTypeDeclaration declaration)
    {
        ServiceContainer services = new();
        services.AddService<ITypeResolutionService>(new TestTypeResolutionService());
        Container container = new();
        DesignerSerializationManager manager = new(services) { Container = container };
        List<PeerComponent> created = [];
        PeerComponent.s_created = created;

        try
        {
            using (manager.CreateSession())
            {
                RootComponent root = Assert.IsType<RootComponent>(new TypeCodeDomSerializer().Deserialize(manager, declaration));
                return (root, container, manager.Errors.Cast<object>().ToList(), created);
            }
        }
        finally
        {
            PeerComponent.s_created = null;
        }
    }

    private sealed class ExpressionProbe : CodeDomSerializer
    {
        public CodeExpression? GetExpressionProbe(IDesignerSerializationManager manager, object value) =>
            GetExpression(manager, value);

        public void SetExpressionProbe(IDesignerSerializationManager manager, object value, CodeExpression expression, bool isPreset = false) =>
            SetExpression(manager, value, expression, isPreset);

        public bool IsSerializedProbe(IDesignerSerializationManager manager, object value, bool honorPreset = false) =>
            IsSerialized(manager, value, honorPreset);

        public CodeExpression? SerializeToExpressionProbe(IDesignerSerializationManager manager, object value) =>
            SerializeToExpression(manager, value);
    }

    private sealed class CountingNodeSerializer : CodeDomSerializer
    {
        public int SerializeCount { get; private set; }

        public override object? Serialize(IDesignerSerializationManager manager, object value)
        {
            SerializeCount++;
            return base.Serialize(manager, value);
        }
    }

    private sealed class NodeSerializerProvider(CodeDomSerializer serializer) : IDesignerSerializationProvider
    {
        public object? GetSerializer(IDesignerSerializationManager manager, object? currentSerializer, Type? objectType, Type serializerType) =>
            objectType == typeof(Node) && serializerType == typeof(CodeDomSerializer) ? serializer : null;
    }

    private sealed class TestTypeResolutionService : ITypeResolutionService
    {
        public Assembly? GetAssembly(AssemblyName name) => null;

        public Assembly? GetAssembly(AssemblyName name, bool throwOnError) => null;

        public string? GetPathOfAssembly(AssemblyName name) => null;

        public Type? GetType(string name) => GetType(name, throwOnError: false, ignoreCase: false);

        public Type? GetType(string name, bool throwOnError) => GetType(name, throwOnError, ignoreCase: false);

        public Type? GetType(string name, bool throwOnError, bool ignoreCase) =>
            Type.GetType(name, throwOnError: false, ignoreCase)
                ?? typeof(CodeDomSerializerExpressionReuseTests).Assembly.GetType(name, throwOnError, ignoreCase);

        public void ReferenceAssembly(AssemblyName name)
        {
        }
    }

    private sealed class EqualByLabel(string label)
    {
        public string Label { get; } = label;

        public override bool Equals(object? obj) => obj is EqualByLabel other && other.Label == Label;

        public override int GetHashCode() => Label.GetHashCode();
    }

    public class Node
    {
        [DefaultValue(null)]
        public string? Label { get; set; }

        [DefaultValue(null)]
        public Node? Peer { get; set; }
    }

    public class Settings
    {
        [DefaultValue(null)]
        public string? Label { get; set; }
    }

    public class SettingsOwner
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public Settings Settings { get; } = new();
    }

    public class SharedSettingsOwner
    {
        private readonly Settings _settings = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public Settings Primary => _settings;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public Settings Secondary => _settings;
    }

    public class RootComponent : Component
    {
    }

    public class PeerComponent : Component
    {
        // Records constructions on the deserializing thread so tests can prove an instance was never created.
        [ThreadStatic]
        internal static List<PeerComponent>? s_created;

        public PeerComponent() => s_created?.Add(this);
        [DefaultValue(null)]
        public PeerComponent? Peer { get; set; }

        [DefaultValue(null)]
        public PeerComponent? Backup { get; set; }

        [DefaultValue(null)]
        public RootComponent? Owner { get; set; }
    }
}
