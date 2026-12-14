// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections;
using System.Drawing.Design;
using System.Globalization;
using System.Resources;
using Microsoft.CSharp;
using Microsoft.VisualBasic;

namespace System.ComponentModel.Design.Serialization.Tests;

public class CollectionCodeDomSerializerInheritedDeltaTests
{
    private const string HostName = "host";

    public enum AbsoluteRequest
    {
        None,
        ClearCollectionsFalse,
        ClearCollectionsTrue,
        AbsoluteForAllMembers,
        AbsoluteForThisProperty,
        AbsoluteForOtherProperty
    }

    [WinFormsTheory]
    [InlineData(true, new[] { "c" })]
    [InlineData(false, new[] { "a", "b", "c" })]
    public void Serialize_CollectionProperty_EmitsOnlyItemsAddedAfterInheritance(bool inherited, string[] expectedNames)
    {
        // A collection inherited from a base form already contains the base items, so only items added in the
        // derived designer may be written. A collection that is not inherited must be written in full.
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            CollectionHost host = new();
            host.Items.Add(CreateNamed(table, "a"));
            host.Items.Add(CreateNamed(table, "b"));
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Items), host, inherited);
            host.Items.Add(CreateNamed(table, "c"));

            object? result = SerializeProperty(manager, host, property);

            CodeStatementCollection statements = result.Should().BeOfType<CodeStatementCollection>().Subject;
            statements.Count.Should().Be(1);
            GetAddRangeItemNames(statements[0], nameof(CollectionHost.Items)).Should().Equal(expectedNames);
            manager.Errors.Count.Should().Be(0);
        }
    }

    [WinFormsFact]
    public void Serialize_InheritedCollection_MatchesDuplicateOriginalsByCount()
    {
        // The inherited original holds the same component twice. Only the occurrences beyond the inherited count
        // are new, so a third copy is emitted along with the genuinely new item.
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            Component a = CreateNamed(table, "a");
            CollectionHost host = new();
            host.Items.Add(a);
            host.Items.Add(a);
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Items), host, inherited: true);
            host.Items.Add(a);
            host.Items.Add(CreateNamed(table, "b"));

            object? result = SerializeProperty(manager, host, property);

            CodeStatementCollection statements = result.Should().BeOfType<CodeStatementCollection>().Subject;
            statements.Count.Should().Be(1);
            GetAddRangeItemNames(statements[0], nameof(CollectionHost.Items)).Should().Equal("a", "b");
        }
    }

    [WinFormsFact]
    public void Serialize_InheritedCollection_KeepsCurrentOrderOfNewItemsAroundReorderedOriginals()
    {
        // The derived designer rebuilt the inherited collection in a different order, with new items placed both
        // before and between the inherited ones. Only the new items are written, in their current order.
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            Component a = CreateNamed(table, "a");
            Component b = CreateNamed(table, "b");
            CollectionHost host = new();
            host.Items.Add(a);
            host.Items.Add(b);
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Items), host, inherited: true);
            host.Items.Clear();
            host.Items.Add(CreateNamed(table, "c"));
            host.Items.Add(b);
            host.Items.Add(CreateNamed(table, "d"));
            host.Items.Add(a);

            object? result = SerializeProperty(manager, host, property);

            CodeStatementCollection statements = result.Should().BeOfType<CodeStatementCollection>().Subject;
            statements.Count.Should().Be(1);
            GetAddRangeItemNames(statements[0], nameof(CollectionHost.Items)).Should().Equal("c", "d");
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Serialize_InheritedCollection_Unchanged_EmitsNothingEvenWhenClearIsRequested(bool clearCollections)
    {
        // Nothing was added to the inherited collection, so there is nothing to write. A clear request must not
        // produce a lone Clear() either, because that would wipe the inherited items without re-adding them.
        DesignerSerializationManager manager = new()
        {
            PropertyProvider = new ClearCollectionsOptions { ClearCollections = clearCollections }
        };

        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            CollectionHost host = new();
            host.Items.Add(CreateNamed(table, "a"));
            host.Items.Add(CreateNamed(table, "b"));
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Items), host, inherited: true);

            object? result = SerializeProperty(manager, host, property);

            result.Should().BeNull();
            manager.Errors.Count.Should().Be(0);
        }
    }

    [WinFormsFact]
    public void Serialize_InheritedCollectionThatWasEmpty_EmitsEveryCurrentItem()
    {
        // When the base class left the collection empty there is no inherited original to subtract, so each item
        // added in the derived designer is written through the collection's Add method.
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            CollectionHost host = new();
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Names), host, inherited: true);
            property.SerializationVisibility.Should().Be(DesignerSerializationVisibility.Content);
            host.Names.Add("x");
            host.Names.Add("y");

            object? result = SerializeProperty(manager, host, property);

            CodeStatementCollection statements = result.Should().BeOfType<CodeStatementCollection>().Subject;
            statements.Count.Should().Be(2);
            GetAddArgument(statements[0], nameof(CollectionHost.Names)).Should().Be("x");
            GetAddArgument(statements[1], nameof(CollectionHost.Names)).Should().Be("y");
        }
    }

    [WinFormsFact]
    public void Serialize_InheritedArrayProperty_WritesTheWholeArray()
    {
        // An array cannot be appended to, so an inherited array property is always reassigned with every current
        // element rather than only the elements added after inheritance.
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            Component a = CreateNamed(table, "a");
            CollectionHost host = new() { Values = [a] };
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Values), host, inherited: true);
            host.Values = [a, CreateNamed(table, "b")];

            object? result = SerializeProperty(manager, host, property);

            CodeAssignStatement assign = result.Should().BeOfType<CodeAssignStatement>().Subject;
            AssertHostPropertyReference(assign.Left, nameof(CollectionHost.Values));
            CodeArrayCreateExpression arrayCreate = assign.Right.Should().BeOfType<CodeArrayCreateExpression>().Subject;
            arrayCreate.CreateType.BaseType.Should().Be(typeof(Component).FullName);
            GetFieldNames(arrayCreate.Initializers).Should().Equal("a", "b");
        }
    }

    [WinFormsTheory]
    [InlineData(AbsoluteRequest.None, false)]
    [InlineData(AbsoluteRequest.ClearCollectionsFalse, false)]
    [InlineData(AbsoluteRequest.ClearCollectionsTrue, true)]
    [InlineData(AbsoluteRequest.AbsoluteForAllMembers, true)]
    [InlineData(AbsoluteRequest.AbsoluteForThisProperty, true)]
    [InlineData(AbsoluteRequest.AbsoluteForOtherProperty, false)]
    public void Serialize_AbsoluteRequest_ClearsCollectionBeforeRebuildingIt(AbsoluteRequest request, bool expectClear)
    {
        // An absolute request (the ClearCollections manager option, or an absolute context for all members or for
        // this property) must rebuild the collection from scratch: Clear() first, then every item. An absolute
        // context bound to a different property, or no request at all, only adds the items.
        DesignerSerializationManager manager = new();
        if (request is AbsoluteRequest.ClearCollectionsFalse or AbsoluteRequest.ClearCollectionsTrue)
        {
            manager.PropertyProvider = new ClearCollectionsOptions { ClearCollections = request == AbsoluteRequest.ClearCollectionsTrue };
        }

        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            CollectionHost host = new();
            host.Items.Add(CreateNamed(table, "a"));
            host.Items.Add(CreateNamed(table, "b"));
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Items), host, inherited: false);

            SerializeAbsoluteContext? absolute = request switch
            {
                AbsoluteRequest.AbsoluteForAllMembers => new SerializeAbsoluteContext(),
                AbsoluteRequest.AbsoluteForThisProperty => new SerializeAbsoluteContext(property),
                AbsoluteRequest.AbsoluteForOtherProperty => new SerializeAbsoluteContext(GetProperty(nameof(CollectionHost.Names), host, inherited: false)),
                _ => null
            };

            object? result = SerializeProperty(manager, host, property, absolute: absolute);

            CodeStatementCollection statements = result.Should().BeOfType<CodeStatementCollection>().Subject;
            statements.Count.Should().Be(expectClear ? 2 : 1);
            if (expectClear)
            {
                AssertClear(statements[0], nameof(CollectionHost.Items));
            }

            GetAddRangeItemNames(statements[^1], nameof(CollectionHost.Items)).Should().Equal("a", "b");
        }
    }

    [WinFormsFact]
    public void Serialize_AbsoluteRequest_EmptyCollection_EmitsOnlyClear()
    {
        // Rebuilding an empty collection absolutely still has to remove whatever items the object starts with,
        // so a single Clear() is the complete output.
        DesignerSerializationManager manager = new()
        {
            PropertyProvider = new ClearCollectionsOptions { ClearCollections = true }
        };

        using (manager.CreateSession())
        {
            CollectionHost host = new();
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Items), host, inherited: false);

            object? result = SerializeProperty(manager, host, property);

            CodeStatementCollection statements = result.Should().BeOfType<CodeStatementCollection>().Subject;
            statements.Count.Should().Be(1);
            AssertClear(statements[0], nameof(CollectionHost.Items));
        }
    }

    [WinFormsTheory]
    [InlineData(nameof(CollectionHost.NonPublicClearItems))]
    [InlineData(nameof(CollectionHost.HiddenClearItems))]
    public void Serialize_AbsoluteRequest_CollectionWithoutSerializableClear_OnlyAddsItems(string propertyName)
    {
        // Clear() is only emitted when the collection exposes a public parameterless Clear method that is not
        // hidden from serialization; otherwise the generated code would not compile or would call a hidden member.
        DesignerSerializationManager manager = new()
        {
            PropertyProvider = new ClearCollectionsOptions { ClearCollections = true }
        };

        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            CollectionHost host = new();
            ComponentList list = (ComponentList)TypeDescriptor.GetProperties(host)[propertyName]!.GetValue(host)!;
            list.Add(CreateNamed(table, "a"));
            PropertyDescriptor property = GetProperty(propertyName, host, inherited: false);

            object? result = SerializeProperty(manager, host, property);

            CodeStatementCollection statements = result.Should().BeOfType<CodeStatementCollection>().Subject;
            statements.Count.Should().Be(1);
            GetAddRangeItemNames(statements[0], propertyName).Should().Equal("a");
        }
    }

    [WinFormsFact]
    public void Serialize_AbsoluteRequest_SingleStatementResult_IsPlacedAfterClear()
    {
        // A derived serializer may return a single statement instead of a statement collection. The absolute
        // clear must still come first, followed by that statement.
        DesignerSerializationManager manager = new()
        {
            PropertyProvider = new ClearCollectionsOptions { ClearCollections = true }
        };

        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            CollectionHost host = new();
            host.Items.Add(CreateNamed(table, "a"));
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Items), host, inherited: false);
            CodeExpressionStatement single = new(new CodeSnippetExpression("custom"));
            FixedResultSerializer serializer = new(single);

            object? result = SerializeProperty(manager, host, property, serializer);

            CodeStatementCollection statements = result.Should().BeOfType<CodeStatementCollection>().Subject;
            statements.Count.Should().Be(2);
            AssertClear(statements[0], nameof(CollectionHost.Items));
            statements[1].Should().BeSameAs(single);
        }
    }

    [WinFormsFact]
    public void Serialize_AbsoluteRequest_NonEmptyCollectionWithNoStatements_EmitsNothing()
    {
        // If a serializer produces no statements for a collection that still has items, emitting a lone Clear()
        // would wipe those items when the code runs, so the absolute request must produce no code at all.
        DesignerSerializationManager manager = new()
        {
            PropertyProvider = new ClearCollectionsOptions { ClearCollections = true }
        };

        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            CollectionHost host = new();
            host.Items.Add(CreateNamed(table, "a"));
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Items), host, inherited: false);

            object? result = SerializeProperty(manager, host, property, new FixedResultSerializer(new CodeStatementCollection()));

            result.Should().BeNull();
        }
    }

    [WinFormsFact]
    public void Serialize_AbsoluteRequest_GeneratesClearThenAddRangeInCSharpAndVisualBasic()
    {
        // The absolute rebuild must produce source that clears and then re-adds every item in both languages
        // the designer supports.
        DesignerSerializationManager manager = new()
        {
            PropertyProvider = new ClearCollectionsOptions { ClearCollections = true }
        };

        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            CollectionHost host = new();
            host.Items.Add(CreateNamed(table, "a"));
            host.Items.Add(CreateNamed(table, "b"));
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Items), host, inherited: false);

            CodeStatementCollection statements = SerializeProperty(manager, host, property)
                .Should().BeOfType<CodeStatementCollection>().Subject;

            using CSharpCodeProvider csharp = new();
            GenerateCode(csharp, statements).Should().Equal(
                "this.host.Items.Clear();",
                "this.host.Items.AddRange(new System.ComponentModel.Component[] { this.a, this.b});");

            using VBCodeProvider visualBasic = new();
            GenerateCode(visualBasic, statements).Should().Equal(
                "Me.host.Items.Clear",
                "Me.host.Items.AddRange(New System.ComponentModel.Component() {Me.a, Me.b})");
        }
    }

    [WinFormsFact]
    public void Serialize_MultiDimensionalArray_ReportsRankErrorAndEmitsNothing()
    {
        // Only single-dimensional arrays can be written as code. A two-dimensional array must be reported to the
        // user as a serialization error instead of being silently written as an incomplete array.
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            CollectionHost host = new() { Grid = new int[2, 2] };
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Grid), host, inherited: false);

            object? result = SerializeProperty(manager, host, property);

            result.Should().BeNull();
            manager.Errors.Cast<object>().Should().Equal(string.Format(SR.SerializerInvalidArrayRank, "2"));
        }
    }

    [WinFormsFact]
    public void Serialize_ArrayContainingPrivatelyInheritedComponent_EmitsNoPartialArray()
    {
        // A component inherited as read-only cannot be referenced from the derived class. Because an array is
        // written as a whole, the serializer must refuse the entire array rather than drop just that element.
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            ExpressionTable table = AppendExpressionTable(manager);
            Component readOnlyComponent = CreateNamed(table, "readOnly");
            CollectionHost host = new() { Values = [CreateNamed(table, "a"), readOnlyComponent] };
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Values), host, inherited: false);

            // Control: while every element is referenceable, the whole array is written.
            CodeAssignStatement control = SerializeProperty(manager, host, property).Should().BeOfType<CodeAssignStatement>().Subject;
            GetFieldNames(control.Right.Should().BeOfType<CodeArrayCreateExpression>().Subject.Initializers)
                .Should().Equal("a", "readOnly");

            TypeDescriptionProvider provider = TypeDescriptor.AddAttributes(readOnlyComponent, InheritanceAttribute.InheritedReadOnly);
            try
            {
                object? result = SerializeProperty(manager, host, property);

                result.Should().BeNull();
            }
            finally
            {
                TypeDescriptor.RemoveProvider(provider, readOnlyComponent);
            }
        }
    }

    [WinFormsFact]
    public void Serialize_SerializableCollectionWithoutAddMethods_PersistsItToResources()
    {
        // A collection with no Add or AddRange method cannot be rebuilt in code. When it is serializable the whole
        // collection is stored as a resource and read back from the resource manager, so no items are lost.
        RecordingResourceService resources = new();
        DesignerSerializationManager manager = new(resources);
        CollectionHost host = new();
        object? result;
        using (manager.CreateSession())
        {
            ((IDesignerSerializationManager)manager).SetName(host, HostName);
            PropertyDescriptor property = GetProperty(nameof(CollectionHost.Bag), host, inherited: false);

            result = SerializeProperty(manager, host, property);

            manager.Errors.Count.Should().Be(0);
        }

        CodeCastExpression cast = result.Should().BeOfType<CodeCastExpression>().Subject;
        cast.TargetType.BaseType.Should().Be(typeof(SerializableBag).FullName);
        CodeMethodInvokeExpression getObject = cast.Expression.Should().BeOfType<CodeMethodInvokeExpression>().Subject;
        getObject.Method.MethodName.Should().Be("GetObject");
        getObject.Method.TargetObject.Should().BeOfType<CodeVariableReferenceExpression>().Which.VariableName.Should().Be("resources");
        getObject.Parameters.Cast<CodeExpression>().Should().ContainSingle()
            .Which.Should().BeOfType<CodePrimitiveExpression>().Which.Value.Should().Be($"{HostName}.{nameof(CollectionHost.Bag)}");

        resources.Writer.Resources.Should().ContainSingle();
        resources.Writer.Resources[$"{HostName}.{nameof(CollectionHost.Bag)}"].Should().BeSameAs(host.Bag);
        resources.Writer.Closed.Should().BeTrue();
    }

    [WinFormsTheory]
    [InlineData(nameof(CollectionHost.WritableNames), true, true)]
    [InlineData(nameof(CollectionHost.WritableNames), false, false)]
    [InlineData(nameof(CollectionHost.WritableItems), true, false)]
    public void InheritedPropertyDescriptor_NonComponentCollectionWithItems_IsReadOnlyAndHiddenFromSerialization(
        string propertyName,
        bool addItem,
        bool expectReadOnly)
    {
        // An inherited collection that can only hold non-component values cannot express which items are new, so
        // once it has items the designer locks it and hides it from serialization instead of re-writing or losing
        // the inherited values. Empty collections and component collections stay editable and serializable.
        CollectionHost host = new();
        if (addItem)
        {
            if (propertyName == nameof(CollectionHost.WritableNames))
            {
                host.WritableNames.Add("inherited");
            }
            else
            {
                host.WritableItems.Add(new Component());
            }
        }

        TypeDescriptor.GetProperties(typeof(CollectionHost))[propertyName]!.IsReadOnly.Should().BeFalse();
        PropertyDescriptor property = GetProperty(propertyName, host, inherited: true);
        object value = property.GetValue(host)!;

        // The lock makes the otherwise writable property read-only, hides it from serialization, shows a
        // "Read-Only" display string and replaces the collection editor with a plain editor.
        property.IsReadOnly.Should().Be(expectReadOnly);
        property.SerializationVisibility.Should().Be(expectReadOnly
            ? DesignerSerializationVisibility.Hidden
            : DesignerSerializationVisibility.Content);
        object? display = property.Converter.ConvertTo(null, CultureInfo.InvariantCulture, value, typeof(string));
        object? editor = property.GetEditor(typeof(UITypeEditor));
        if (expectReadOnly)
        {
            display.Should().Be(SR.InheritanceServiceReadOnlyCollection);
            editor.Should().BeOfType<UITypeEditor>();
        }
        else
        {
            display.Should().NotBe(SR.InheritanceServiceReadOnlyCollection);
            (editor?.GetType()).Should().NotBe(typeof(UITypeEditor));
        }
    }

    private static PropertyDescriptor GetProperty(string name, CollectionHost host, bool inherited)
    {
        PropertyDescriptor property = TypeDescriptor.GetProperties(typeof(CollectionHost))[name]!;
        return inherited ? new InheritedPropertyDescriptor(property, host) : property;
    }

    private static ExpressionTable AppendExpressionTable(IDesignerSerializationManager manager)
    {
        ExpressionTable table = new();
        manager.Context.Append(table);
        return table;
    }

    private static Component CreateNamed(ExpressionTable table, string name)
    {
        Component component = new();
        table.SetExpression(component, new CodeFieldReferenceExpression(new CodeThisReferenceExpression(), name), isPreset: false);
        return component;
    }

    private static CodeExpression HostPropertyExpression(string propertyName) =>
        new CodePropertyReferenceExpression(
            new CodeFieldReferenceExpression(new CodeThisReferenceExpression(), HostName),
            propertyName);

    private static object? SerializeProperty(
        IDesignerSerializationManager manager,
        CollectionHost host,
        PropertyDescriptor property,
        CollectionCodeDomSerializer? serializer = null,
        SerializeAbsoluteContext? absolute = null)
    {
        object value = property.GetValue(host)!;
        ExpressionContext context = new(HostPropertyExpression(property.Name), property.PropertyType, host, value);

        manager.Context.Push(property);
        if (absolute is not null)
        {
            manager.Context.Push(absolute);
        }

        manager.Context.Push(context);
        try
        {
            return (serializer ?? CollectionCodeDomSerializer.Default).Serialize(manager, value);
        }
        finally
        {
            manager.Context.Pop().Should().BeSameAs(context);
            if (absolute is not null)
            {
                manager.Context.Pop().Should().BeSameAs(absolute);
            }

            manager.Context.Pop().Should().BeSameAs(property);
        }
    }

    private static void AssertHostPropertyReference(CodeExpression expression, string propertyName)
    {
        CodePropertyReferenceExpression propertyReference = expression.Should().BeOfType<CodePropertyReferenceExpression>().Subject;
        propertyReference.PropertyName.Should().Be(propertyName);
        CodeFieldReferenceExpression field = propertyReference.TargetObject.Should().BeOfType<CodeFieldReferenceExpression>().Subject;
        field.FieldName.Should().Be(HostName);
        field.TargetObject.Should().BeOfType<CodeThisReferenceExpression>();
    }

    private static CodeMethodInvokeExpression GetInvoke(CodeStatement statement, string propertyName, string methodName)
    {
        CodeMethodInvokeExpression invoke = statement.Should().BeOfType<CodeExpressionStatement>().Subject
            .Expression.Should().BeOfType<CodeMethodInvokeExpression>().Subject;
        invoke.Method.MethodName.Should().Be(methodName);
        AssertHostPropertyReference(invoke.Method.TargetObject, propertyName);
        return invoke;
    }

    private static void AssertClear(CodeStatement statement, string propertyName) =>
        GetInvoke(statement, propertyName, "Clear").Parameters.Count.Should().Be(0);

    private static object? GetAddArgument(CodeStatement statement, string propertyName) =>
        GetInvoke(statement, propertyName, "Add").Parameters.Cast<CodeExpression>().Should().ContainSingle()
            .Which.Should().BeOfType<CodePrimitiveExpression>().Subject.Value;

    private static string[] GetAddRangeItemNames(CodeStatement statement, string propertyName)
    {
        CodeArrayCreateExpression arrayCreate = GetInvoke(statement, propertyName, "AddRange")
            .Parameters.Cast<CodeExpression>().Should().ContainSingle()
            .Which.Should().BeOfType<CodeArrayCreateExpression>().Subject;
        arrayCreate.CreateType.BaseType.Should().Be(typeof(Component).FullName);
        return GetFieldNames(arrayCreate.Initializers);
    }

    private static string[] GetFieldNames(CodeExpressionCollection expressions) =>
        [.. expressions.Cast<CodeExpression>().Select(e =>
        {
            CodeFieldReferenceExpression field = e.Should().BeOfType<CodeFieldReferenceExpression>().Subject;
            field.TargetObject.Should().BeOfType<CodeThisReferenceExpression>();
            return field.FieldName;
        })];

    private static string[] GenerateCode(CodeDomProvider provider, CodeStatementCollection statements)
    {
        List<string> lines = [];
        foreach (CodeStatement statement in statements)
        {
            using StringWriter writer = new(CultureInfo.InvariantCulture);
            provider.GenerateCodeFromStatement(statement, writer, new CodeGeneratorOptions());
            lines.Add(string.Join(" ", writer.ToString().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim())));
        }

        return [.. lines];
    }

    public class ClearCollectionsOptions
    {
        public bool ClearCollections { get; set; }
    }

    public class CollectionHost : Component
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ComponentItemCollection Items { get; } = [];

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public StringItemCollection Names { get; } = [];

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public NonPublicClearItemCollection NonPublicClearItems { get; } = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public HiddenClearItemCollection HiddenClearItems { get; } = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public SerializableBag Bag { get; } = new("first", "second");

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public StringItemCollection WritableNames { get; set; } = [];

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ComponentItemCollection WritableItems { get; set; } = [];

        public Component[] Values { get; set; } = [];

        public int[,] Grid { get; set; } = new int[1, 1];
    }

    public class ComponentItemCollection : CollectionBase
    {
        public void Add(Component item) => List.Add(item);

        public void AddRange(Component[] items)
        {
            foreach (Component item in items)
            {
                Add(item);
            }
        }
    }

    public class StringItemCollection : CollectionBase
    {
        public void Add(string item) => List.Add(item);
    }

    public abstract class ComponentList : ICollection
    {
        private readonly List<Component> _items = [];

        protected List<Component> Items => _items;

        public int Count => _items.Count;

        public bool IsSynchronized => false;

        public object SyncRoot => this;

        public void Add(Component item) => _items.Add(item);

        public void AddRange(Component[] items) => _items.AddRange(items);

        public void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);

        public IEnumerator GetEnumerator() => _items.GetEnumerator();
    }

    public class NonPublicClearItemCollection : ComponentList
    {
        internal void Clear() => Items.Clear();
    }

    public class HiddenClearItemCollection : ComponentList
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public void Clear() => Items.Clear();
    }

    [Serializable]
    public class SerializableBag : ICollection
    {
        private readonly string[] _items;

        public SerializableBag(params string[] items) => _items = items;

        public int Count => _items.Length;

        public bool IsSynchronized => false;

        public object SyncRoot => this;

        public void CopyTo(Array array, int index) => _items.CopyTo(array, index);

        public IEnumerator GetEnumerator() => _items.GetEnumerator();
    }

    private sealed class FixedResultSerializer : CollectionCodeDomSerializer
    {
        private readonly object _result;

        public FixedResultSerializer(object result) => _result = result;

        protected override object? SerializeCollection(
            IDesignerSerializationManager manager,
            CodeExpression? targetExpression,
            Type targetType,
            ICollection originalCollection,
            ICollection valuesToSerialize) => _result;
    }

    private sealed class RecordingResourceService : IResourceService, IServiceProvider
    {
        public RecordingResourceWriter Writer { get; } = new();

        public IResourceReader? GetResourceReader(CultureInfo info) => null;

        public IResourceWriter GetResourceWriter(CultureInfo info) => Writer;

        public object? GetService(Type serviceType) => serviceType == typeof(IResourceService) ? this : null;
    }

    private sealed class RecordingResourceWriter : IResourceWriter
    {
        public Dictionary<string, object?> Resources { get; } = [];

        public bool Closed { get; private set; }

        public void AddResource(string name, byte[]? value) => Resources.Add(name, value);

        public void AddResource(string name, object? value) => Resources.Add(name, value);

        public void AddResource(string name, string? value) => Resources.Add(name, value);

        public void Close() => Closed = true;

        public void Dispose() => Closed = true;

        public void Generate()
        {
        }
    }
}
