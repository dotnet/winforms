// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.VisualBasic;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Verifies how <see cref="CollectionCodeDomSerializer"/> chooses between AddRange, Add, array creation and
///  resource fallback, and that item order, duplicates and null entries survive a CodeDOM round trip.
/// </summary>
public class CollectionCodeDomSerializerCollectionMethodTests
{
    [Fact]
    public void Serialize_AddRangeCollection_EmitsSingleAddRangeWithOrderedArray()
    {
        // A collection exposing both Add(string) and AddRange(string[]) must be written as one AddRange call whose
        // array keeps the original order, repeated values and null entries, and replaying it rebuilds the same list.
        CollectionOwner owner = new();
        owner.Items.Add("b");
        owner.Items.Add(null);
        owner.Items.Add("a");
        owner.Items.Add("b");

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.Items));

        CodeMethodInvokeExpression invoke = statements.Cast<CodeStatement>().Should().ContainSingle()
            .Which.Should().BeOfType<CodeExpressionStatement>()
            .Which.Expression.Should().BeOfType<CodeMethodInvokeExpression>().Subject;
        invoke.Method.MethodName.Should().Be(nameof(AddRangeCollection.AddRange));
        AssertTargetIsProperty(invoke.Method.TargetObject, nameof(CollectionOwner.Items));

        CodeArrayCreateExpression array = invoke.Parameters.Cast<CodeExpression>().Should().ContainSingle()
            .Which.Should().BeOfType<CodeArrayCreateExpression>().Subject;
        array.CreateType.BaseType.Should().Be(typeof(string).FullName);
        array.Initializers.Cast<CodeExpression>().Should().AllBeOfType<CodePrimitiveExpression>();
        PrimitiveValues(array.Initializers).Should().Equal(new object?[] { "b", null, "a", "b" });

        CollectionOwner restored = Deserialize(statements);
        restored.Items.ToArray().Should().Equal(new object?[] { "b", null, "a", "b" });
        restored.Items.AddRangeCallCount.Should().Be(1);
    }

    [Fact]
    public void Serialize_AllNullAddRangeCollection_EmitsAddRangeOfNulls()
    {
        // A collection holding only null entries gives no runtime type to match, so the serializer must still pick the
        // reference-typed AddRange and write every null, and replaying it restores the same number of null entries.
        CollectionOwner owner = new();
        owner.Items.Add(null);
        owner.Items.Add(null);

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.Items));

        CodeArrayCreateExpression array = GetSingleAddRangeArray(statements);
        array.CreateType.BaseType.Should().Be(typeof(string).FullName);
        PrimitiveValues(array.Initializers).Should().Equal(new object?[] { null, null });

        CollectionOwner restored = Deserialize(statements);
        restored.Items.ToArray().Should().Equal(new object?[] { null, null });
    }

    public static TheoryData<string> AddRangeIgnoredPropertyNames => new()
    {
        // AddRange is hidden from serialization.
        nameof(CollectionOwner.HiddenAddRangeItems),

        // AddRange inherits a hidden attribute from the virtual method it overrides.
        nameof(CollectionOwner.InheritedHiddenAddRangeItems),

        // AddRange accepts a sequence rather than an array (List<T>.AddRange(IEnumerable<T>)).
        nameof(CollectionOwner.ListItems)
    };

    [Theory]
    [MemberData(nameof(AddRangeIgnoredPropertyNames))]
    public void Serialize_AddRangeNotUsable_EmitsOneAddPerItemInOrder(string propertyName)
    {
        // When AddRange is hidden or does not take an array, the serializer must fall back to one Add call per item,
        // in the original order, including duplicates and null entries, and replaying the calls rebuilds the list.
        CollectionOwner owner = new();
        IList items = (IList)TypeDescriptor.GetProperties(owner)[propertyName]!.GetValue(owner)!;
        items.Add("x");
        items.Add(null);
        items.Add("y");
        items.Add("x");

        CodeStatementCollection statements = SerializeToStatements(owner, propertyName);

        statements.Count.Should().Be(4);
        List<object?> addedValues = [];
        foreach (CodeStatement statement in statements)
        {
            CodeMethodInvokeExpression invoke = statement.Should().BeOfType<CodeExpressionStatement>()
                .Which.Expression.Should().BeOfType<CodeMethodInvokeExpression>().Subject;
            invoke.Method.MethodName.Should().Be("Add");
            AssertTargetIsProperty(invoke.Method.TargetObject, propertyName);
            CodePrimitiveExpression argument = invoke.Parameters.Cast<CodeExpression>().Should().ContainSingle()
                .Which.Should().BeOfType<CodePrimitiveExpression>().Subject;
            addedValues.Add(argument.Value);
        }

        addedValues.Should().Equal(new object?[] { "x", null, "y", "x" });

        CollectionOwner restored = Deserialize(statements);
        IList restoredItems = (IList)TypeDescriptor.GetProperties(restored)[propertyName]!.GetValue(restored)!;
        restoredItems.Cast<object?>().Should().Equal(new object?[] { "x", null, "y", "x" });
    }

    [Fact]
    public void Serialize_AddRangeIncompatibleWithItems_FallsBackToAdd()
    {
        // A visible AddRange(string[]) cannot accept integer items, so the serializer must use the compatible Add(int)
        // once per item, keeping order and duplicates, and replaying the calls rebuilds the same collection.
        CollectionOwner owner = new();
        owner.IntegerItems.AddCore(5);
        owner.IntegerItems.AddCore(3);
        owner.IntegerItems.AddCore(5);

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.IntegerItems));

        statements.Count.Should().Be(3);
        List<object?> addedValues = [];
        foreach (CodeStatement statement in statements)
        {
            CodeMethodInvokeExpression invoke = statement.Should().BeOfType<CodeExpressionStatement>()
                .Which.Expression.Should().BeOfType<CodeMethodInvokeExpression>().Subject;
            invoke.Method.MethodName.Should().Be(nameof(IntegerAddCollection.Add));
            AssertTargetIsProperty(invoke.Method.TargetObject, nameof(CollectionOwner.IntegerItems));
            addedValues.Add(invoke.Parameters.Cast<CodeExpression>().Should().ContainSingle()
                .Which.Should().BeOfType<CodePrimitiveExpression>().Subject.Value);
        }

        addedValues.Should().Equal(5, 3, 5);

        CollectionOwner restored = Deserialize(statements);
        restored.IntegerItems.ToArray().Should().Equal(5, 3, 5);
        restored.IntegerItems.AddRangeCallCount.Should().Be(0);
    }

    public static TheoryData<string> ValueTypeOnlyPropertyNames => new()
    {
        // Add(int) takes the integer, but neither it nor AddRange(string[]) can take both entries.
        nameof(CollectionOwner.IntegerItems),

        // Add(int?) and AddRange(int?[]) take nullable value types, which are not used for null entries.
        nameof(CollectionOwner.NullableIntegerItems)
    };

    [Theory]
    [MemberData(nameof(ValueTypeOnlyPropertyNames))]
    public void Serialize_NullItemWithOnlyValueTypeMethods_EmitsNothing(string propertyName)
    {
        // A null entry is only written through reference-typed parameters, so when every method that could take the
        // integer entry is value typed, the non-serializable collection must produce no code instead of failing.
        CollectionOwner owner = new();
        TestCollection items = (TestCollection)TypeDescriptor.GetProperties(owner)[propertyName]!.GetValue(owner)!;
        items.AddCore(5);
        items.AddCore(null);

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            object? result = SerializeProperty(manager, owner, propertyName);

            result.Should().BeNull();
            manager.Errors.Count.Should().Be(0);
        }
    }

    [Fact]
    public void Serialize_NullItemWithValueTypeAndObjectAddRange_UsesObjectArray()
    {
        // AddRange(int[]) is the most specific match for the integers but cannot hold the null entry, so the serializer
        // must pick AddRange(object[]) and keep every entry, and replaying the call rebuilds the same collection.
        CollectionOwner owner = new();
        owner.ValueAndObjectAddRangeItems.AddCore(5);
        owner.ValueAndObjectAddRangeItems.AddCore(null);
        owner.ValueAndObjectAddRangeItems.AddCore(5);

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.ValueAndObjectAddRangeItems));

        CodeArrayCreateExpression array = GetSingleAddRangeArray(statements);
        array.CreateType.BaseType.Should().Be(typeof(object).FullName);
        PrimitiveValues(array.Initializers).Should().Equal(new object?[] { 5, null, 5 });

        CollectionOwner restored = Deserialize(statements);
        restored.ValueAndObjectAddRangeItems.ToArray().Should().Equal(new object?[] { 5, null, 5 });
        restored.ValueAndObjectAddRangeItems.LastAddRangeElementType.Should().Be(typeof(object));
    }

    public static TheoryData<string> NullUnsafeAddPropertyNames => new()
    {
        // Add(string) and Add(Uri) are both visible and both accept null.
        nameof(CollectionOwner.AmbiguousNullAddItems),

        // Add(object) is visible, but a hidden Add(string) also accepts null and is preferred for a bare null argument.
        nameof(CollectionOwner.HiddenStringAddItems),

        // Add(object) accepts null, but the reflection binder replays a bare null through Add(int) as zero.
        nameof(CollectionOwner.ValueAndObjectAddItems),

        // Add(object) is visible, but a hidden Add(string, int) with an optional argument is preferred for a bare null.
        nameof(CollectionOwner.OptionalArgumentAddItems),

        // Add(object) and a generic Add<T>(object) are equally applicable, so the reflection binder cannot choose.
        nameof(CollectionOwner.GenericAddItems),

        // Add(params object[]) receives a bare null as the whole argument array rather than as one item.
        nameof(CollectionOwner.ParamsAddItems),

        // Add(object) is visible, but a hidden Add(string, params ReadOnlySpan<int>) is preferred for a bare null.
        nameof(CollectionOwner.ParamsSpanAddItems),

        // Add(params IEnumerable<string>) receives a bare null as the whole collection rather than as one item.
        nameof(CollectionOwner.ParamsEnumerableAddItems),

        // Add(ref string) cannot take a null literal in generated code.
        nameof(CollectionOwner.ByRefAddItems)
    };

    [Theory]
    [MemberData(nameof(NullUnsafeAddPropertyNames))]
    public void Serialize_NullItemWithoutSafeAddOverload_EmitsNothing(string propertyName)
    {
        // A bare null argument must reach exactly one by-value Add overload as a single item. When it could select
        // another overload or fill a whole params collection, generated code or CodeDOM replay would change the
        // contents or fail, so the non-serializable collection must produce no code instead. Only null entries are
        // used because any of the Add overloads could otherwise take them.
        CollectionOwner owner = new();
        TestCollection items = (TestCollection)TypeDescriptor.GetProperties(owner)[propertyName]!.GetValue(owner)!;
        items.AddCore(null);
        items.AddCore(null);

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            object? result = SerializeProperty(manager, owner, propertyName);

            result.Should().BeNull();
            manager.Errors.Count.Should().Be(0);
        }
    }

    [Fact]
    public void Serialize_ParamsAddWithoutNulls_EmitsAddPerItem()
    {
        // Add(params object[]) is expanded from individual arguments, so non-null entries must each produce one Add
        // call in order, and replaying them restores the same entries including duplicates.
        CollectionOwner owner = new();
        owner.ParamsAddItems.AddCore("a");
        owner.ParamsAddItems.AddCore("b");
        owner.ParamsAddItems.AddCore("a");

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.ParamsAddItems));

        statements.Cast<CodeStatement>().Should().HaveCount(3).And.AllBeOfType<CodeExpressionStatement>();
        Deserialize(statements).ParamsAddItems.ToArray().Should().Equal("a", "b", "a");
    }

    [Fact]
    public void Serialize_AllNullItemsWithRectangularAddRange_EmitsAddOfNull()
    {
        // The serializer only creates single-dimensional arrays, so AddRange(string[,]) cannot take the null entry and
        // Add(string) must be used instead; replaying the call restores the null entry.
        CollectionOwner owner = new();
        owner.RectangularAddRangeItems.AddCore(null);

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.RectangularAddRangeItems));

        CodeMethodInvokeExpression invoke = statements.Cast<CodeStatement>().Should().ContainSingle()
            .Which.Should().BeOfType<CodeExpressionStatement>()
            .Which.Expression.Should().BeOfType<CodeMethodInvokeExpression>().Subject;
        invoke.Method.MethodName.Should().Be(nameof(RectangularAddRangeCollection.Add));

        Deserialize(statements).RectangularAddRangeItems.ToArray().Should().Equal(new object?[] { null });
    }

    [Fact]
    public void Serialize_AllNullItemsWithRequiredArrayAddOverload_EmitsAddOfNull()
    {
        // Add(string, object[]) needs two arguments, so it does not compete with Add(string) for a bare null; the null
        // entry must still be written through Add(string) and replaying the call restores it.
        CollectionOwner owner = new();
        owner.RequiredArrayAddItems.AddCore(null);

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.RequiredArrayAddItems));

        CodeMethodInvokeExpression invoke = statements.Cast<CodeStatement>().Should().ContainSingle()
            .Which.Should().BeOfType<CodeExpressionStatement>()
            .Which.Expression.Should().BeOfType<CodeMethodInvokeExpression>().Subject;
        invoke.Parameters.Cast<CodeExpression>().Should().ContainSingle()
            .Which.Should().BeOfType<CodePrimitiveExpression>().Which.Value.Should().BeNull();

        Deserialize(statements).RequiredArrayAddItems.ToArray().Should().Equal(new object?[] { null });
    }

    [Fact]
    public void Serialize_AllNullItemsWithOnlyGenericAddRange_EmitsNothing()
    {
        // AddRange<T>(T[]) has no concrete element type to write for null entries, so the non-serializable collection
        // must produce no code instead of an array of an unbound type parameter.
        CollectionOwner owner = new();
        owner.GenericAddRangeItems.AddCore(null);

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            object? result = SerializeProperty(manager, owner, nameof(CollectionOwner.GenericAddRangeItems));

            result.Should().BeNull();
            manager.Errors.Count.Should().Be(0);
        }
    }

    [Fact]
    public void Serialize_AllNullItemsWithArrayParameterAdd_EmitsAddOfNull()
    {
        // Add(int[]) takes an array as a single item, so a null item fits even though the array element type is a value
        // type; the serializer must emit Add(null) and replaying it restores the null entry.
        CollectionOwner owner = new();
        owner.ArrayAddItems.AddCore(null);

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.ArrayAddItems));

        CodeMethodInvokeExpression invoke = statements.Cast<CodeStatement>().Should().ContainSingle()
            .Which.Should().BeOfType<CodeExpressionStatement>()
            .Which.Expression.Should().BeOfType<CodeMethodInvokeExpression>().Subject;
        invoke.Method.MethodName.Should().Be(nameof(ArrayAddCollection.Add));
        invoke.Parameters.Cast<CodeExpression>().Should().ContainSingle()
            .Which.Should().BeOfType<CodePrimitiveExpression>().Which.Value.Should().BeNull();

        CollectionOwner restored = Deserialize(statements);
        restored.ArrayAddItems.ToArray().Should().Equal(new object?[] { null });
    }

    [Fact]
    public void Serialize_ArrayAndNullItemsWithArrayParameterAdd_RoundTripsBothEntries()
    {
        // Add(int[]) receives each array entry whole, so an array entry next to a null entry must produce one Add call
        // per entry and replaying them restores the same array contents followed by the null entry.
        CollectionOwner owner = new();
        owner.ArrayAddItems.AddCore(new[] { 5, 7 });
        owner.ArrayAddItems.AddCore(null);

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.ArrayAddItems));

        statements.Cast<CodeStatement>().Should().HaveCount(2).And.AllBeOfType<CodeExpressionStatement>();

        object?[] restored = Deserialize(statements).ArrayAddItems.ToArray();
        restored.Should().HaveCount(2);
        restored[0].Should().BeOfType<int[]>().Which.Should().Equal(5, 7);
        restored[1].Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Serialize_ScalarItemWithArrayParameterAdd_EmitsNothing(bool includeNull)
    {
        // An int entry is not an int[] argument, so Add(int[]) must not be chosen for it with or without null entries;
        // the non-serializable collection then produces no code.
        CollectionOwner owner = new();
        owner.ArrayAddItems.AddCore(5);
        if (includeNull)
        {
            owner.ArrayAddItems.AddCore(null);
        }

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            object? result = SerializeProperty(manager, owner, nameof(CollectionOwner.ArrayAddItems));

            result.Should().BeNull();
            manager.Errors.Count.Should().Be(0);
        }
    }

    [Fact]
    public void Serialize_TypedAddRangeOverloads_AllStrings_UsesMostDerivedElementType()
    {
        // With AddRange(object[]) and AddRange(string[]) available, values that are all strings or null must use the
        // most specific overload so the generated array is string[] and needs no casts.
        CollectionOwner owner = new();
        owner.OverloadItems.AddCore("one");
        owner.OverloadItems.AddCore(null);
        owner.OverloadItems.AddCore("one");

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.OverloadItems));

        CodeArrayCreateExpression array = GetSingleAddRangeArray(statements);
        array.CreateType.BaseType.Should().Be(typeof(string).FullName);
        array.Initializers.Cast<CodeExpression>().Should().AllBeOfType<CodePrimitiveExpression>();
        PrimitiveValues(array.Initializers).Should().Equal(new object?[] { "one", null, "one" });

        CollectionOwner restored = Deserialize(statements);
        restored.OverloadItems.ToArray().Should().Equal(new object?[] { "one", null, "one" });
        restored.OverloadItems.LastAddRangeElementType.Should().Be(typeof(string));
    }

    [Fact]
    public void Serialize_TypedAddRangeOverloads_MixedTypes_WidensToCommonElementType()
    {
        // When a later value does not fit the string overload, the serializer must widen to AddRange(object[]) while
        // keeping every value, including repeated and null ones, in the original order; null entries stay uncast.
        CollectionOwner owner = new();
        owner.OverloadItems.AddCore("one");
        owner.OverloadItems.AddCore(null);
        owner.OverloadItems.AddCore(7);
        owner.OverloadItems.AddCore("one");
        owner.OverloadItems.AddCore(7);

        CodeStatementCollection statements = SerializeToStatements(owner, nameof(CollectionOwner.OverloadItems));

        CodeArrayCreateExpression array = GetSingleAddRangeArray(statements);
        array.CreateType.BaseType.Should().Be(typeof(object).FullName);
        array.Initializers[1].Should().BeOfType<CodePrimitiveExpression>().Which.Value.Should().BeNull();
        PrimitiveValues(array.Initializers).Should().Equal(new object?[] { "one", null, 7, "one", 7 });

        CollectionOwner restored = Deserialize(statements);
        restored.OverloadItems.ToArray().Should().Equal(new object?[] { "one", null, 7, "one", 7 });
        restored.OverloadItems.LastAddRangeElementType.Should().Be(typeof(object));
    }

    [Fact]
    public void Serialize_EmptyAddRangeCollection_EmitsNothing()
    {
        // An empty collection has nothing to add, so no AddRange or Add statements may be produced.
        CollectionOwner owner = new();

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            object? result = SerializeProperty(manager, owner, nameof(CollectionOwner.Items));

            result.Should().BeNull();
            manager.Errors.Count.Should().Be(0);
        }
    }

    public static TheoryData<string> NoSerializableMethodPropertyNames => new()
    {
        // Both Add and AddRange are hidden from serialization.
        nameof(CollectionOwner.HiddenMethodsItems),

        // The only Add overload takes two arguments and there is no AddRange.
        nameof(CollectionOwner.TwoArgumentAddItems)
    };

    [Theory]
    [MemberData(nameof(NoSerializableMethodPropertyNames))]
    public void Serialize_NoUsableMethodAndNotSerializable_EmitsNothing(string propertyName)
    {
        // Without a usable Add/AddRange method and without [Serializable], the collection cannot be persisted, so the
        // serializer must produce no code instead of calling hidden or incompatible methods.
        CollectionOwner owner = new();
        TestCollection items = (TestCollection)TypeDescriptor.GetProperties(owner)[propertyName]!.GetValue(owner)!;
        items.AddCore("value");

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            object? result = SerializeProperty(manager, owner, propertyName);

            result.Should().BeNull();
            manager.Errors.Count.Should().Be(0);
        }
    }

    [Fact]
    public void Serialize_HiddenMethodsSerializableCollection_FallsBackToResource()
    {
        // A [Serializable] collection whose Add and AddRange are hidden must be persisted as a single resource entry,
        // and the generated code must read that entry back with a typed resource lookup instead of calling methods.
        CollectionOwner owner = new();
        owner.SerializableHiddenItems.AddCore("first");
        owner.SerializableHiddenItems.AddCore("second");
        owner.SerializableHiddenItems.AddCore("first");

        RecordingResourceService resourceService = new();
        ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resourceService);

        DesignerSerializationManager manager = new(services);
        CodeStatementCollection declarations = [];
        object? result;
        using (manager.CreateSession())
        {
            ((IDesignerSerializationManager)manager).SetName(owner, "OwnerRoot");
            result = SerializeProperty(manager, owner, nameof(CollectionOwner.SerializableHiddenItems), declarations);
            manager.Errors.Count.Should().Be(0);
        }

        CodeVariableDeclarationStatement declaration = declarations.Cast<CodeStatement>().Should().ContainSingle()
            .Which.Should().BeOfType<CodeVariableDeclarationStatement>().Subject;
        declaration.Type.BaseType.Should().Be(typeof(ComponentResourceManager).FullName);
        CodeObjectCreateExpression resourceManagerCreate = declaration.InitExpression.Should()
            .BeOfType<CodeObjectCreateExpression>().Subject;
        resourceManagerCreate.CreateType.BaseType.Should().Be(typeof(ComponentResourceManager).FullName);
        resourceManagerCreate.Parameters.Cast<CodeExpression>().Should().ContainSingle()
            .Which.Should().BeOfType<CodeTypeOfExpression>()
            .Which.Type.BaseType.Should().Be("OwnerRoot");

        CodeCastExpression cast = result.Should().BeOfType<CodeCastExpression>().Subject;
        cast.TargetType.BaseType.Should().Be(new CodeTypeReference(typeof(SerializableHiddenMethodsCollection)).BaseType);
        CodeMethodInvokeExpression getObject = cast.Expression.Should().BeOfType<CodeMethodInvokeExpression>().Subject;
        getObject.Method.MethodName.Should().Be("GetObject");
        getObject.Method.TargetObject.Should().BeOfType<CodeVariableReferenceExpression>()
            .Which.VariableName.Should().Be(declaration.Name);
        string resourceName = getObject.Parameters.Cast<CodeExpression>().Should().ContainSingle()
            .Which.Should().BeOfType<CodePrimitiveExpression>()
            .Which.Value.Should().BeOfType<string>().Subject;
        resourceName.Should().Be($"$this.{nameof(CollectionOwner.SerializableHiddenItems)}");

        resourceService.Resources.Should().ContainKey(resourceName);
        SerializableHiddenMethodsCollection stored = resourceService.Resources[resourceName]
            .Should().BeSameAs(owner.SerializableHiddenItems).And.BeOfType<SerializableHiddenMethodsCollection>().Subject;
        stored.ToArray().Should().Equal("first", "second", "first");
    }

    [Fact]
    public void Serialize_ArrayProperty_AssignsArrayCreationPreservingOrderDuplicatesAndNulls()
    {
        // An array-typed property must be written as an assignment of a new array of the element type that keeps the
        // original order, repeated values and null entries, and replaying it assigns an equal array.
        CollectionOwner owner = new() { Values = ["b", null, "a", "b"] };

        DesignerSerializationManager manager = new();
        object? result;
        using (manager.CreateSession())
        {
            result = SerializeProperty(manager, owner, nameof(CollectionOwner.Values));
            manager.Errors.Count.Should().Be(0);
        }

        CodeAssignStatement assign = result.Should().BeOfType<CodeAssignStatement>().Subject;
        AssertTargetIsProperty(assign.Left, nameof(CollectionOwner.Values));
        CodeArrayCreateExpression array = assign.Right.Should().BeOfType<CodeArrayCreateExpression>().Subject;
        array.CreateType.BaseType.Should().Be(typeof(string).FullName);
        array.Initializers.Cast<CodeExpression>().Should().AllBeOfType<CodePrimitiveExpression>();
        PrimitiveValues(array.Initializers).Should().Equal(new object?[] { "b", null, "a", "b" });

        CollectionOwner restored = Deserialize([assign]);
        restored.Values.Should().NotBeSameAs(owner.Values).And.Equal(new string?[] { "b", null, "a", "b" });
    }

    [Fact]
    public void Serialize_ObjectArrayProperty_CastsNonNullElementsToElementType()
    {
        // Elements whose runtime type differs from the array element type must be wrapped in a cast to that type,
        // while null entries stay uncast; replaying the code restores the values and their runtime types.
        CollectionOwner owner = new() { Objects = ["text", 42, null, 42] };

        DesignerSerializationManager manager = new();
        object? result;
        using (manager.CreateSession())
        {
            result = SerializeProperty(manager, owner, nameof(CollectionOwner.Objects));
            manager.Errors.Count.Should().Be(0);
        }

        CodeArrayCreateExpression array = result.Should().BeOfType<CodeAssignStatement>()
            .Which.Right.Should().BeOfType<CodeArrayCreateExpression>().Subject;
        array.CreateType.BaseType.Should().Be(typeof(object).FullName);
        array.Initializers.Count.Should().Be(4);
        array.Initializers[0].Should().BeOfType<CodeCastExpression>().Which.TargetType.BaseType.Should().Be(typeof(object).FullName);
        array.Initializers[1].Should().BeOfType<CodeCastExpression>();
        array.Initializers[2].Should().BeOfType<CodePrimitiveExpression>().Which.Value.Should().BeNull();
        array.Initializers[3].Should().BeOfType<CodeCastExpression>();
        PrimitiveValues(array.Initializers).Should().Equal(new object?[] { "text", 42, null, 42 });

        CollectionOwner restored = Deserialize([(CodeAssignStatement)result!]);
        restored.Objects.Should().Equal(new object?[] { "text", 42, null, 42 });
        restored.Objects![1].Should().BeOfType<int>();
    }

    [Fact]
    public void Serialize_EmptyArrayProperty_AssignsEmptyArray()
    {
        // An empty array is still assigned explicitly (unlike an empty Add-based collection), and replaying the code
        // produces a new empty array of the same element type.
        CollectionOwner owner = new() { Values = [] };

        DesignerSerializationManager manager = new();
        object? result;
        using (manager.CreateSession())
        {
            result = SerializeProperty(manager, owner, nameof(CollectionOwner.Values));
            manager.Errors.Count.Should().Be(0);
        }

        CodeArrayCreateExpression array = result.Should().BeOfType<CodeAssignStatement>()
            .Which.Right.Should().BeOfType<CodeArrayCreateExpression>().Subject;
        array.Initializers.Count.Should().Be(0);

        CollectionOwner restored = Deserialize([(CodeAssignStatement)result!]);
        restored.Values.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public void Serialize_ArrayWithoutPropertyContext_ReturnsArrayCreateExpression()
    {
        // Without a matching property context the serializer has no target to assign to, so an array must be returned
        // as a standalone array creation expression that evaluates back to an equal array.
        int[] value = [3, 1, 3];

        DesignerSerializationManager manager = new();
        CodeArrayCreateExpression array;
        using (manager.CreateSession())
        {
            array = new CollectionCodeDomSerializer().Serialize(manager, value)
                .Should().BeOfType<CodeArrayCreateExpression>().Subject;
            manager.Errors.Count.Should().Be(0);
        }

        array.CreateType.BaseType.Should().Be(typeof(int).FullName);
        PrimitiveValues(array.Initializers).Should().Equal(3, 1, 3);

        DesignerSerializationManager readManager = new();
        using (readManager.CreateSession())
        {
            new CollectionCodeDomSerializer().Deserialize(readManager, array).Should().BeOfType<int[]>()
                .Which.Should().Equal(3, 1, 3);
            readManager.Errors.Count.Should().Be(0);
        }
    }

    [Fact]
    public void Serialize_MultiDimensionalArray_ReportsErrorAndEmitsNothing()
    {
        // Only single-dimension arrays can be expressed as array creation code; other ranks must be reported as a
        // serialization error rather than silently producing wrong code.
        int[,] value = new int[2, 2];

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            object? result = new CollectionCodeDomSerializer().Serialize(manager, value);

            result.Should().BeNull();
            manager.Errors.Count.Should().Be(1);
            manager.Errors[0].Should().Be(string.Format(SR.SerializerInvalidArrayRank, "2"));
        }
    }

    [Fact]
    public void Serialize_GeneratedCSharp_CompilesAndRebuildsCollections()
    {
        // The statements produced for AddRange, per-item Add and array assignment must form valid C# that, when
        // compiled and executed against a fresh owner, rebuilds every collection with the same order, duplicates and
        // null entries.
        string body = GenerateCode(new CSharpCodeProvider(), SerializeGeneratedCodeScenario());
        string source = $$"""
            namespace GeneratedCollectionCode
            {
                public sealed class Rebuilder : global::{{GeneratedOwnerTypeName}}
                {
                    public void Apply()
                    {
            {{body}}
                    }
                }
            }
            """;

        CSharpCompilation compilation = CSharpCompilation.Create(
            assemblyName: $"GeneratedCollectionCode{Guid.NewGuid():N}",
            syntaxTrees: [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            references: GetCompilationReferences(),
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        RunGeneratedRebuilder(compilation, AssertGeneratedCodeScenarioRebuilt);
    }

    [Fact]
    public void Serialize_GeneratedVisualBasic_CompilesAndRebuildsCollections()
    {
        // The same CodeDOM must translate to Visual Basic with an AddRange over a typed array, one Add per item and an
        // array assignment where null entries become Nothing, and the generated code must compile and, when executed
        // against a fresh owner, rebuild every collection with the same order, duplicates and null entries.
        string body = GenerateCode(new VBCodeProvider(), SerializeGeneratedCodeScenario());

        body.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Should().Equal(
                "Me.Items.AddRange(New String() {\"i\", Nothing, \"i\"})",
                "Me.ListItems.Add(\"l1\")",
                "Me.ListItems.Add(Nothing)",
                "Me.ListItems.Add(\"l1\")",
                "Me.Values = New String() {\"v\", Nothing, \"v\"}");

        string source = $"""
            Namespace GeneratedCollectionCode
                Public NotInheritable Class Rebuilder
                    Inherits Global.{GeneratedOwnerTypeName}

                    Public Sub Apply()
            {body}
                    End Sub
                End Class
            End Namespace
            """;

        VisualBasicCompilation compilation = VisualBasicCompilation.Create(
            assemblyName: $"GeneratedCollectionCode{Guid.NewGuid():N}",
            syntaxTrees: [VisualBasicSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            references: GetCompilationReferences(),
            options: new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary, embedVbCoreRuntime: true));

        RunGeneratedRebuilder(compilation, AssertGeneratedCodeScenarioRebuilt);
    }

    [Theory]
    [InlineData(nameof(MethodAttributeSamples.NoAttribute), true)]
    [InlineData(nameof(MethodAttributeSamples.Visible), true)]
    [InlineData(nameof(MethodAttributeSamples.Content), true)]
    [InlineData(nameof(MethodAttributeSamples.Hidden), false)]
    public void MethodSupportsSerialization_ReflectsDesignerSerializationVisibility(string methodName, bool expected)
    {
        // Only a Hidden DesignerSerializationVisibility on a method excludes it from collection serialization.
        MethodInfo method = typeof(MethodAttributeSamples).GetMethod(methodName)!;

        new MethodSupportsSerializationAccessor().Check(method).Should().Be(expected);
    }

    [Fact]
    public void MethodSupportsSerialization_InheritsHiddenFromOverriddenMethod()
    {
        // An override without its own attribute still inherits Hidden from the virtual method it overrides.
        MethodInfo method = typeof(InheritedHiddenAddRangeCollection).GetMethod(nameof(InheritedHiddenAddRangeCollection.AddRange))!;

        new MethodSupportsSerializationAccessor().Check(method).Should().BeFalse();
    }

    [Fact]
    public void MethodSupportsSerialization_NullMethod_ThrowsArgumentNullException()
    {
        // The method argument is required.
        Action action = () => new MethodSupportsSerializationAccessor().Check(null!);

        action.Should().Throw<ArgumentNullException>().WithParameterName("method");
    }

    private static object? SerializeProperty(
        DesignerSerializationManager manager,
        CollectionOwner owner,
        string propertyName,
        CodeStatementCollection? statementContext = null)
    {
        IDesignerSerializationManager serializationManager = manager;
        PropertyDescriptor property = TypeDescriptor.GetProperties(owner)[propertyName]!;
        object value = property.GetValue(owner)!;
        CodePropertyReferenceExpression target = new(new CodeThisReferenceExpression(), propertyName);

        serializationManager.Context.Push(new RootContext(new CodeThisReferenceExpression(), owner));
        serializationManager.Context.Push(property);
        serializationManager.Context.Push(new ExpressionContext(target, property.PropertyType, owner, value));
        if (statementContext is not null)
        {
            serializationManager.Context.Push(statementContext);
        }

        try
        {
            return new CollectionCodeDomSerializer().Serialize(serializationManager, value);
        }
        finally
        {
            if (statementContext is not null)
            {
                serializationManager.Context.Pop();
            }

            serializationManager.Context.Pop();
            serializationManager.Context.Pop();
            serializationManager.Context.Pop();
        }
    }

    private static CodeStatementCollection SerializeToStatements(CollectionOwner owner, string propertyName)
    {
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            object? result = SerializeProperty(manager, owner, propertyName);
            manager.Errors.Count.Should().Be(0);

            return result.Should().BeOfType<CodeStatementCollection>().Subject;
        }
    }

    private static CodeStatement SerializeToStatement(CollectionOwner owner, string propertyName)
    {
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            object? result = SerializeProperty(manager, owner, propertyName);
            manager.Errors.Count.Should().Be(0);

            return result.Should().BeAssignableTo<CodeStatement>().Subject;
        }
    }

    private static CollectionOwner Deserialize(CodeStatementCollection statements)
    {
        CollectionOwner restored = new();
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            IDesignerSerializationManager serializationManager = manager;
            serializationManager.Context.Push(new RootContext(new CodeThisReferenceExpression(), restored));
            new CollectionCodeDomSerializer().Deserialize(serializationManager, statements);
            manager.Errors.Count.Should().Be(0);
        }

        return restored;
    }

    private static void AssertTargetIsProperty(CodeExpression expression, string propertyName)
    {
        CodePropertyReferenceExpression property = expression.Should().BeOfType<CodePropertyReferenceExpression>().Subject;
        property.PropertyName.Should().Be(propertyName);
        property.TargetObject.Should().BeOfType<CodeThisReferenceExpression>();
    }

    private static CodeArrayCreateExpression GetSingleAddRangeArray(CodeStatementCollection statements)
    {
        CodeMethodInvokeExpression invoke = statements.Cast<CodeStatement>().Should().ContainSingle()
            .Which.Should().BeOfType<CodeExpressionStatement>()
            .Which.Expression.Should().BeOfType<CodeMethodInvokeExpression>().Subject;
        invoke.Method.MethodName.Should().Be("AddRange");

        return invoke.Parameters.Cast<CodeExpression>().Should().ContainSingle()
            .Which.Should().BeOfType<CodeArrayCreateExpression>().Subject;
    }

    private static List<object?> PrimitiveValues(CodeExpressionCollection expressions)
    {
        List<object?> values = [];
        foreach (CodeExpression expression in expressions)
        {
            CodeExpression unwrapped = expression is CodeCastExpression cast ? cast.Expression : expression;
            values.Add(unwrapped.Should().BeOfType<CodePrimitiveExpression>().Subject.Value);
        }

        return values;
    }

    private static string GenerateCode(CodeDomProvider provider, CodeStatementCollection statements)
    {
        using StringWriter writer = new(CultureInfo.InvariantCulture);
        foreach (CodeStatement statement in statements)
        {
            provider.GenerateCodeFromStatement(statement, writer, new CodeGeneratorOptions());
        }

        return writer.ToString();
    }

    private static string GeneratedOwnerTypeName => typeof(CollectionOwner).FullName!.Replace('+', '.');

    /// <summary>
    ///  Serializes an AddRange collection, an Add-only list and an array, each holding a duplicate and a null entry.
    /// </summary>
    private static CodeStatementCollection SerializeGeneratedCodeScenario()
    {
        CollectionOwner owner = new() { Values = ["v", null, "v"] };
        owner.Items.Add("i");
        owner.Items.Add(null);
        owner.Items.Add("i");
        owner.ListItems.Add("l1");
        owner.ListItems.Add(null);
        owner.ListItems.Add("l1");

        CodeStatementCollection statements = [];
        statements.AddRange(SerializeToStatements(owner, nameof(CollectionOwner.Items)));
        statements.AddRange(SerializeToStatements(owner, nameof(CollectionOwner.ListItems)));
        statements.Add(SerializeToStatement(owner, nameof(CollectionOwner.Values)));

        return statements;
    }

    private static void AssertGeneratedCodeScenarioRebuilt(CollectionOwner rebuilt)
    {
        rebuilt.Items.ToArray().Should().Equal(new object?[] { "i", null, "i" });
        rebuilt.Items.AddRangeCallCount.Should().Be(1);
        rebuilt.ListItems.Should().Equal(new string?[] { "l1", null, "l1" });
        rebuilt.Values.Should().Equal(new string?[] { "v", null, "v" });
    }

    private static MetadataReference[] GetCompilationReferences() =>
    [
        .. AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => !assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
            .DistinctBy(assembly => assembly.FullName)
            .Select(assembly => MetadataReference.CreateFromFile(assembly.Location))
    ];

    /// <summary>
    ///  Compiles generated code into a collectible load context, runs its Rebuilder.Apply against a fresh owner and
    ///  verifies the result before unloading the context.
    /// </summary>
    private static void RunGeneratedRebuilder(Compilation compilation, Action<CollectionOwner> verify)
    {
        using MemoryStream stream = new();
        Microsoft.CodeAnalysis.Emit.EmitResult result = compilation.Emit(stream);
        result.Success.Should().BeTrue(string.Join(Environment.NewLine, result.Diagnostics));
        stream.Position = 0;

        AssemblyLoadContext context = new(name: null, isCollectible: true);
        try
        {
            Assembly assembly = context.LoadFromStream(stream);
            Type rebuilderType = assembly.GetType("GeneratedCollectionCode.Rebuilder", throwOnError: true)!;
            CollectionOwner rebuilt = (CollectionOwner)Activator.CreateInstance(rebuilderType)!;
            rebuilderType.GetMethod("Apply")!.Invoke(rebuilt, null);

            verify(rebuilt);
        }
        finally
        {
            context.Unload();
        }
    }

    /// <summary>
    ///  Owns one collection or array property per serialization shape under test.
    /// </summary>
    public class CollectionOwner
    {
        public AddRangeCollection Items { get; } = new();

        public HiddenAddRangeCollection HiddenAddRangeItems { get; } = new();

        public InheritedHiddenAddRangeCollection InheritedHiddenAddRangeItems { get; } = new();

        public List<string?> ListItems { get; } = [];

        public TypedOverloadCollection OverloadItems { get; } = new();

        public IntegerAddCollection IntegerItems { get; } = new();

        public NullableIntegerAddCollection NullableIntegerItems { get; } = new();

        public ValueAndObjectAddRangeCollection ValueAndObjectAddRangeItems { get; } = new();

        public ValueAndObjectAddCollection ValueAndObjectAddItems { get; } = new();

        public AmbiguousNullAddCollection AmbiguousNullAddItems { get; } = new();

        public HiddenStringAddCollection HiddenStringAddItems { get; } = new();

        public ArrayAddCollection ArrayAddItems { get; } = new();

        public OptionalArgumentAddCollection OptionalArgumentAddItems { get; } = new();

        public GenericAddCollection GenericAddItems { get; } = new();

        public ParamsAddCollection ParamsAddItems { get; } = new();

        public ParamsSpanAddCollection ParamsSpanAddItems { get; } = new();

        public ParamsEnumerableAddCollection ParamsEnumerableAddItems { get; } = new();

        public ByRefAddCollection ByRefAddItems { get; } = new();

        public RectangularAddRangeCollection RectangularAddRangeItems { get; } = new();

        public RequiredArrayAddCollection RequiredArrayAddItems { get; } = new();

        public GenericAddRangeCollection GenericAddRangeItems { get; } = new();

        public HiddenMethodsCollection HiddenMethodsItems { get; } = new();

        public TwoArgumentAddCollection TwoArgumentAddItems { get; } = new();

        public SerializableHiddenMethodsCollection SerializableHiddenItems { get; } = new();

        public string?[]? Values { get; set; }

        public object?[]? Objects { get; set; }
    }

    /// <summary>
    ///  Minimal non-generic collection without public Add or AddRange methods of its own.
    /// </summary>
    /// <remarks>
    ///  <para>
    ///   Marked serializable so the item storage of serializable derived fixtures can really be persisted.
    ///   The attribute is not inherited, so unmarked derived fixtures still report as not serializable.
    ///  </para>
    /// </remarks>
    [Serializable]
    public abstract class TestCollection : ICollection, IList
    {
        private readonly List<object?> _items = [];

        public int Count => _items.Count;

        bool ICollection.IsSynchronized => false;

        object ICollection.SyncRoot => this;

        bool IList.IsFixedSize => false;

        bool IList.IsReadOnly => false;

        object? IList.this[int index]
        {
            get => _items[index];
            set => _items[index] = value;
        }

        public void AddCore(object? item) => _items.Add(item);

        public object?[] ToArray() => [.. _items];

        public IEnumerator GetEnumerator() => _items.GetEnumerator();

        void ICollection.CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);

        int IList.Add(object? value)
        {
            _items.Add(value);

            return _items.Count - 1;
        }

        void IList.Clear() => _items.Clear();

        bool IList.Contains(object? value) => _items.Contains(value);

        int IList.IndexOf(object? value) => _items.IndexOf(value);

        void IList.Insert(int index, object? value) => _items.Insert(index, value);

        void IList.Remove(object? value) => _items.Remove(value);

        void IList.RemoveAt(int index) => _items.RemoveAt(index);
    }

    /// <summary>
    ///  Collection exposing serializable Add(string) and AddRange(string[]) methods.
    /// </summary>
    public sealed class AddRangeCollection : TestCollection
    {
        public int AddRangeCallCount { get; private set; }

        public void Add(string? item) => AddCore(item);

        public void AddRange(string?[] items)
        {
            AddRangeCallCount++;
            foreach (string? item in items)
            {
                AddCore(item);
            }
        }
    }

    /// <summary>
    ///  Collection whose AddRange is hidden from designer serialization.
    /// </summary>
    public sealed class HiddenAddRangeCollection : TestCollection
    {
        public void Add(string? item) => AddCore(item);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public void AddRange(string?[] items) => throw new InvalidOperationException("Hidden AddRange must not be used.");
    }

    /// <summary>
    ///  Base collection declaring a hidden virtual AddRange.
    /// </summary>
    public abstract class HiddenVirtualAddRangeCollection : TestCollection
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public virtual void AddRange(string?[] items) => throw new InvalidOperationException("Hidden AddRange must not be used.");
    }

    /// <summary>
    ///  Collection overriding a hidden AddRange without restating the attribute.
    /// </summary>
    public sealed class InheritedHiddenAddRangeCollection : HiddenVirtualAddRangeCollection
    {
        public void Add(string? item) => AddCore(item);

        public override void AddRange(string?[] items) => throw new InvalidOperationException("Hidden AddRange must not be used.");
    }

    /// <summary>
    ///  Collection whose visible AddRange accepts strings while Add accepts integers.
    /// </summary>
    public sealed class IntegerAddCollection : TestCollection
    {
        public int AddRangeCallCount { get; private set; }

        public void Add(int item) => AddCore(item);

        public void AddRange(string?[] items)
        {
            AddRangeCallCount++;
            foreach (string? item in items)
            {
                AddCore(item);
            }
        }
    }

    /// <summary>
    ///  Non-serializable collection whose Add and AddRange take nullable integers.
    /// </summary>
    public sealed class NullableIntegerAddCollection : TestCollection
    {
        public void Add(int? item) => AddCore(item);

        public void AddRange(int?[] items)
        {
            foreach (int? item in items)
            {
                AddCore(item);
            }
        }
    }

    /// <summary>
    ///  Collection with AddRange overloads for integer and object arrays.
    /// </summary>
    public sealed class ValueAndObjectAddRangeCollection : TestCollection
    {
        public Type? LastAddRangeElementType { get; private set; }

        public void AddRange(int[] items)
        {
            LastAddRangeElementType = typeof(int);
            foreach (int item in items)
            {
                AddCore(item);
            }
        }

        public void AddRange(object?[] items)
        {
            LastAddRangeElementType = typeof(object);
            foreach (object? item in items)
            {
                AddCore(item);
            }
        }
    }

    /// <summary>
    ///  Non-serializable collection with Add overloads for integers and objects.
    /// </summary>
    public sealed class ValueAndObjectAddCollection : TestCollection
    {
        public void Add(int item) => AddCore(item);

        public void Add(object? item) => AddCore(item);
    }

    /// <summary>
    ///  Non-serializable collection with two visible Add overloads that both accept null.
    /// </summary>
    public sealed class AmbiguousNullAddCollection : TestCollection
    {
        public void Add(string? item) => AddCore(item);

        public void Add(Uri? item) => AddCore(item);
    }

    /// <summary>
    ///  Non-serializable collection with a visible Add(object) and a hidden Add(string).
    /// </summary>
    public sealed class HiddenStringAddCollection : TestCollection
    {
        public void Add(object? item) => AddCore(item);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public void Add(string? item) => throw new InvalidOperationException("Hidden Add must not be used.");
    }

    /// <summary>
    ///  Collection whose only Add overload takes an integer array as one item.
    /// </summary>
    public sealed class ArrayAddCollection : TestCollection
    {
        public void Add(int[]? item) => AddCore(item);
    }

    /// <summary>
    ///  Non-serializable collection with a visible Add(object) and a hidden Add(string, int) with an optional argument.
    /// </summary>
    public sealed class OptionalArgumentAddCollection : TestCollection
    {
        public void Add(object? item) => AddCore(item);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public void Add(string? item, int flag = 0) => throw new InvalidOperationException("Hidden Add must not be used.");
    }

    /// <summary>
    ///  Non-serializable collection with Add(object) and a generic Add&lt;T&gt;(object).
    /// </summary>
    public sealed class GenericAddCollection : TestCollection
    {
        public void Add(object? item) => AddCore(item);

        public void Add<T>(object? item) => AddCore(item);
    }

    /// <summary>
    ///  Non-serializable collection whose only Add overload takes a params array.
    /// </summary>
    public sealed class ParamsAddCollection : TestCollection
    {
        public void Add(params object?[]? items)
        {
            foreach (object? item in items ?? [])
            {
                AddCore(item);
            }
        }
    }

    /// <summary>
    ///  Non-serializable collection with a visible Add(object) and a hidden Add(string, params ReadOnlySpan&lt;int&gt;).
    /// </summary>
    public sealed class ParamsSpanAddCollection : TestCollection
    {
        public void Add(object? item) => AddCore(item);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public void Add(string? item, params ReadOnlySpan<int> flags) => throw new InvalidOperationException("Hidden Add must not be used.");
    }

    /// <summary>
    ///  Non-serializable collection whose only Add overload takes a params collection.
    /// </summary>
    public sealed class ParamsEnumerableAddCollection : TestCollection
    {
        public void Add(params IEnumerable<string?> items)
        {
            foreach (string? item in items)
            {
                AddCore(item);
            }
        }
    }

    /// <summary>
    ///  Non-serializable collection whose only Add overload takes its item by reference.
    /// </summary>
    public sealed class ByRefAddCollection : TestCollection
    {
        public void Add(ref string? item) => AddCore(item);
    }

    /// <summary>
    ///  Non-serializable collection with Add(string) and a multidimensional AddRange(string[,]).
    /// </summary>
    public sealed class RectangularAddRangeCollection : TestCollection
    {
        public void Add(string? item) => AddCore(item);

        public void AddRange(string?[,] items)
        {
            foreach (string? item in items)
            {
                AddCore(item);
            }
        }
    }

    /// <summary>
    ///  Non-serializable collection with Add(string) and an Add(string, object[]) that requires its array argument.
    /// </summary>
    public sealed class RequiredArrayAddCollection : TestCollection
    {
        public void Add(string? item) => AddCore(item);

        public void Add(string? item, object[] metadata) => throw new InvalidOperationException("Two-argument Add must not be used.");
    }

    /// <summary>
    ///  Non-serializable collection whose only AddRange is generic.
    /// </summary>
    public sealed class GenericAddRangeCollection : TestCollection
    {
        public void AddRange<T>(T[] items)
        {
            foreach (T item in items)
            {
                AddCore(item);
            }
        }
    }

    /// <summary>
    ///  Collection with AddRange overloads for both object and string arrays.
    /// </summary>
    public sealed class TypedOverloadCollection : TestCollection
    {
        public Type? LastAddRangeElementType { get; private set; }

        public void AddRange(object?[] items)
        {
            LastAddRangeElementType = typeof(object);
            foreach (object? item in items)
            {
                AddCore(item);
            }
        }

        public void AddRange(string?[] items)
        {
            LastAddRangeElementType = typeof(string);
            foreach (string? item in items)
            {
                AddCore(item);
            }
        }
    }

    /// <summary>
    ///  Non-serializable collection whose Add and AddRange are both hidden.
    /// </summary>
    public sealed class HiddenMethodsCollection : TestCollection
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public void Add(string? item) => AddCore(item);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public void AddRange(string?[] items) => throw new InvalidOperationException("Hidden AddRange must not be used.");
    }

    /// <summary>
    ///  Non-serializable collection whose only Add overload takes two arguments.
    /// </summary>
    public sealed class TwoArgumentAddCollection : TestCollection
    {
        public void Add(string? key, string? value) => AddCore($"{key}={value}");
    }

    /// <summary>
    ///  Serializable collection whose Add and AddRange are both hidden, so only resource persistence remains.
    /// </summary>
    [Serializable]
    public sealed class SerializableHiddenMethodsCollection : TestCollection
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public void Add(string? item) => AddCore(item);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public void AddRange(string?[] items) => throw new InvalidOperationException("Hidden AddRange must not be used.");
    }

    /// <summary>
    ///  Methods carrying each designer serialization visibility.
    /// </summary>
    public sealed class MethodAttributeSamples
    {
        public void NoAttribute(object item) { }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public void Visible(object item) { }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public void Content(object item) { }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public void Hidden(object item) { }
    }

    /// <summary>
    ///  Exposes the protected <see cref="CollectionCodeDomSerializer"/> method visibility check.
    /// </summary>
    private sealed class MethodSupportsSerializationAccessor : CollectionCodeDomSerializer
    {
        public bool Check(MethodInfo method) => MethodSupportsSerialization(method);
    }

    /// <summary>
    ///  Resource service that records resources written during serialization.
    /// </summary>
    private sealed class RecordingResourceService : IResourceService
    {
        public Dictionary<string, object?> Resources { get; } = [];

        public IResourceReader GetResourceReader(CultureInfo info) => new EmptyResourceReader();

        public IResourceWriter GetResourceWriter(CultureInfo info) => new RecordingResourceWriter(Resources);

        /// <summary>
        ///  Resource reader with no entries.
        /// </summary>
        private sealed class EmptyResourceReader : IResourceReader
        {
            public void Close() { }

            public void Dispose() { }

            public IDictionaryEnumerator GetEnumerator() => new Hashtable().GetEnumerator();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        /// <summary>
        ///  Resource writer that stores entries in a shared dictionary.
        /// </summary>
        private sealed class RecordingResourceWriter(Dictionary<string, object?> resources) : IResourceWriter
        {
            public void AddResource(string name, string? value) => resources[name] = value;

            public void AddResource(string name, object? value) => resources[name] = value;

            public void AddResource(string name, byte[]? value) => resources[name] = value;

            public void Close() { }

            public void Dispose() { }

            public void Generate() { }
        }
    }
}
