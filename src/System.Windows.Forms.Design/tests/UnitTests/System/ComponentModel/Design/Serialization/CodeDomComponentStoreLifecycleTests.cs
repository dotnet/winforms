// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.Collections;
using System.Runtime.Serialization;
using CodeDomComponentSerializationState = System.ComponentModel.Design.Serialization.CodeDomComponentSerializationService.CodeDomComponentSerializationState;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Verifies that whole-object serialization captures independent in-memory snapshots.
/// </summary>
public class CodeDomComponentStoreLifecycleTests
{
    [StaFact]
    public void CreateStore_InterleavedStores_CaptureIndependentSnapshots()
    {
        // Closing one store captures each component once and leaves the other store open, even when component names overlap.
        using BinaryFormatterScope formatterScope = new(enable: true);
        using Container firstContainer = new();
        using Container secondContainer = new();
        const string SharedName = "shared";
        const string AdditionalName = "additional";
        const string FirstNote = "first note";
        const string SecondNote = "second note";
        const string AdditionalNote = "additional note";
        StoredComponent first = new() { Value = 1 };
        StoredComponent second = new() { Value = 2, DesignNote = SecondNote };
        StoredComponent additional = new() { Value = 3, DesignNote = AdditionalNote };
        firstContainer.Add(first, SharedName);
        secondContainer.Add(second, SharedName);
        secondContainer.Add(additional, AdditionalName);

        CodeDomComponentSerializationService service = new();
        using SerializationStore firstStore = service.CreateStore();
        using SerializationStore secondStore = service.CreateStore();
        Assert.NotSame(firstStore, secondStore);
        service.Serialize(firstStore, first);
        service.SerializeAbsolute(secondStore, second);
        service.Serialize(firstStore, first);

        first.Value = 4;
        first.DesignNote = FirstNote;
        firstStore.Close();

        first.Value = 5;
        first.DesignNote = "changed after close";
        firstStore.Close();
        service.Serialize(secondStore, additional);
        secondStore.Close();

        AssertSnapshot(service, firstStore, (SharedName, first, 4, FirstNote, Absolute: false));
        AssertSnapshot(
            service,
            secondStore,
            (SharedName, second, 2, SecondNote, Absolute: true),
            (AdditionalName, additional, 3, AdditionalNote, Absolute: false));
    }

    [StaFact]
    public void Close_ReportedSerializationError_IsCapturedWithoutReplayingSerializer()
    {
        // A serializer can report a recoverable error without throwing; repeat Close must keep it without running the serializer again.
        using ServiceContainer services = new();
        DesignerSerializationManager hostManager = new(services);
        services.AddService(typeof(IDesignerSerializationManager), hostManager);
        InvalidOperationException error = new("Component could not serialize an optional property.");
        ErrorReportingSerializer serializer = new(error);
        ((IDesignerSerializationManager)hostManager).AddSerializationProvider(new SerializerProvider(serializer));

        const string ComponentName = "component";
        CodeDomComponentSerializationService service = new(services);
        using Container container = new();
        StoredComponent component = new();
        container.Add(component, ComponentName);
        using SerializationStore store = service.CreateStore();

        service.Serialize(store, component);
        Assert.Empty(store.Errors);
        Assert.Equal(0, serializer.SerializationCount);

        store.Close();
        AssertErrorSnapshot();

        store.Close();
        AssertErrorSnapshot();

        void AssertErrorSnapshot()
        {
            Assert.Same(error, Assert.Single(store.Errors));
            Assert.Equal(1, serializer.SerializationCount);

            SerializationInfo info = GetSerializationInfo(store);
            Assert.Equal([ComponentName], GetNames(info));
            var state = Assert.Single(GetState(info));
            Assert.Equal(ComponentName, state.Key);
            var creation = Assert.IsType<CodeObjectCreateExpression>(state.Value.Code);
            Assert.Equal(typeof(StoredComponent).FullName, creation.CreateType.BaseType);
        }
    }

    private static void AssertSnapshot(
        CodeDomComponentSerializationService service,
        SerializationStore store,
        params (string Name, StoredComponent Source, int Value, string DesignNote, bool Absolute)[] expected)
    {
        Assert.Empty(store.Errors);
        SerializationInfo info = GetSerializationInfo(store);
        Dictionary<string, CodeDomComponentSerializationState> state = GetState(info);
        var resources = Assert.IsType<Hashtable>(info.GetValue("Resources", typeof(Hashtable)));

        Assert.Equal(expected.Select(component => component.Name), GetNames(info));
        Assert.Equal(expected.Length, state.Count);
        Assert.Equal(expected.Length, resources.Count);
        foreach (var (name, _, value, designNote, absolute) in expected)
        {
            var statements = Assert.IsType<CodeStatementCollection>(state[name].Code);
            var declaration = Assert.Single(statements.OfType<CodeVariableDeclarationStatement>());
            Assert.Equal(name, declaration.Name);
            Assert.Equal(typeof(StoredComponent).FullName, declaration.Type.BaseType);
            var assignments = statements.OfType<CodeAssignStatement>();
            Assert.DoesNotContain(assignments, statement =>
                statement.Left is CodePropertyReferenceExpression { PropertyName: nameof(StoredComponent.DesignNote) });
            var valueAssignment = Assert.Single(assignments, statement =>
                statement.Left is CodePropertyReferenceExpression { PropertyName: nameof(StoredComponent.Value) } property
                && IsVariable(property.TargetObject, name));

            var literal = Assert.IsType<CodePrimitiveExpression>(valueAssignment.Right);
            Assert.Equal(value, Assert.IsType<int>(literal.Value));
            Assert.Equal(designNote, Assert.IsType<string>(resources[$"{name}.{nameof(StoredComponent.DesignNote)}"]));

            var clearCalls = statements.OfType<CodeExpressionStatement>().Where(statement =>
                statement.Expression is CodeMethodInvokeExpression { Method.MethodName: nameof(List<string>.Clear) } invoke
                && invoke.Method.TargetObject is CodePropertyReferenceExpression { PropertyName: nameof(StoredComponent.Items) } items
                && IsVariable(items.TargetObject, name));

            if (absolute)
            {
                Assert.Single(clearCalls);
            }
            else
            {
                Assert.Empty(clearCalls);
            }
        }

        // Check the restored data separately: the existing deserializer can report an invalid cast after creating the instance.
        ICollection restored = service.Deserialize(store);
        Assert.Equal(expected.Length, restored.Count);
        int index = 0;
        foreach (object value in restored)
        {
            using var component = Assert.IsType<StoredComponent>(value);
            Assert.DoesNotContain(expected, item => ReferenceEquals(item.Source, component));
            var (_, _, expectedValue, expectedNote, _) = expected[index++];
            Assert.Equal(expectedValue, component.Value);
            Assert.Equal(expectedNote, component.DesignNote);
        }
    }

    private static SerializationInfo GetSerializationInfo(SerializationStore store)
    {
        SerializationInfo info = new(store.GetType(), new FormatterConverter());
        Assert.IsAssignableFrom<ISerializable>(store).GetObjectData(info, default);
        return info;
    }

    private static bool IsVariable(CodeExpression expression, string name)
        => expression is CodeVariableReferenceExpression variable && variable.VariableName == name;

    private static List<string> GetNames(SerializationInfo info)
        => Assert.IsType<List<string>>(info.GetValue("Names", typeof(List<string>)));

    private static Dictionary<string, CodeDomComponentSerializationState> GetState(SerializationInfo info)
        => Assert.IsType<Dictionary<string, CodeDomComponentSerializationState>>(
            info.GetValue("State", typeof(Dictionary<string, CodeDomComponentSerializationState>)));

    /// <summary>
    ///  Supplies properties for ordinary assignments, design-time resources, and absolute-only collection resets.
    /// </summary>
    public sealed class StoredComponent : Component
    {
        public int Value { get; set; }

        [DesignOnly(true)]
        public string? DesignNote { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public List<string> Items { get; } = [];

        private bool ShouldSerializeItems() => Items.Count > 0;
    }

    /// <summary>
    ///  Returns the test serializer only for the component under test.
    /// </summary>
    private sealed class SerializerProvider(CodeDomSerializer serializer) : IDesignerSerializationProvider
    {
        public object? GetSerializer(
            IDesignerSerializationManager manager,
            object? currentSerializer,
            Type? objectType,
            Type serializerType)
            => objectType == typeof(StoredComponent) && serializerType == typeof(CodeDomSerializer) ? serializer : null;
    }

    /// <summary>
    ///  Reports a diagnostic and records how often the store asks it to serialize.
    /// </summary>
    private sealed class ErrorReportingSerializer(Exception error) : CodeDomSerializer
    {
        public int SerializationCount { get; private set; }

        /// <inheritdoc/>
        public override object Serialize(IDesignerSerializationManager manager, object value)
        {
            SerializationCount++;
            manager.ReportError(error);

            return new CodeObjectCreateExpression(typeof(StoredComponent));
        }
    }
}
