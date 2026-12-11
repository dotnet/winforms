// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections;
using System.Drawing.Design;
using System.Reflection;
using System.Windows.Forms.TestUtilities;

namespace System.ComponentModel.Design.Tests;

public class ArrayEditorTests
{
    [Theory]
    [InlineData(typeof(string[]), typeof(string))]
    [InlineData(typeof(int[]), typeof(int))]
    public void ArrayEditor_Ctor_Type(Type type, Type expectedItemType)
    {
        SubArrayEditor editor = new(type);
        Assert.Equal(expectedItemType, editor.CollectionItemType);
        Assert.Same(editor.CollectionItemType, editor.CollectionItemType);
        Assert.Equal(type, editor.CollectionType);
        Assert.Null(editor.Context);
        Assert.Equal("net.ComponentModel.CollectionEditor", editor.HelpTopic);
        Assert.False(editor.IsDropDownResizable);
        Assert.Equal([expectedItemType], editor.NewItemTypes);
    }

    [Theory]
    [InlineData(typeof(object))]
    [InlineData(typeof(string))]
    [InlineData(typeof(IList<int>))]
    [InlineData(typeof(IList))]
    [InlineData(typeof(ClassWithItem))]
    [InlineData(typeof(ClassWithPrivateItem))]
    [InlineData(typeof(ClassWithStaticItem))]
    [InlineData(typeof(ClassWithItems))]
    [InlineData(typeof(ClassWithPrivateItems))]
    [InlineData(typeof(ClassWithStaticItems))]
    public void ArrayEditor_Ctor_Invalid_Type(Type type)
    {
        SubArrayEditor editor = new(type);
        Assert.Throws<InvalidOperationException>(() => editor.CollectionItemType);
    }

    [Fact]
    public void ArrayEditor_Ctor_NullType_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new SubArrayEditor(null));
    }

    public static IEnumerable<TheoryDataRow<object>> CanRemoveInstance_TestData()
    {
        yield return new("some string");
        yield return new(123);
        yield return new(null);
        yield return new(new Component());
    }

    [Theory]
    [MemberData(nameof(CanRemoveInstance_TestData))]
    public void ArrayEditor_CanRemoveInstance_Invoke_ReturnsExpected(object value)
    {
        SubArrayEditor editor = new(typeof(string[]));
        Assert.True(editor.CanRemoveInstance(value));
    }

    public static IEnumerable<TheoryDataRow<InheritanceAttribute, bool>> CanRemoveInstance_InheritanceAttribute_TestData()
    {
        yield return new(new InheritanceAttribute(InheritanceLevel.Inherited - 1), false);
        yield return new(new InheritanceAttribute(InheritanceLevel.Inherited), false);
        yield return new(new InheritanceAttribute(InheritanceLevel.InheritedReadOnly), false);
        yield return new(new InheritanceAttribute(InheritanceLevel.NotInherited), true);
        yield return new(new InheritanceAttribute(InheritanceLevel.NotInherited + 1), false);
    }

    [Theory]
    [MemberData(nameof(CanRemoveInstance_InheritanceAttribute_TestData))]
    public void ArrayEditor_CanRemoveInstance_InheritanceAttribute_ReturnsExpected(InheritanceAttribute attribute, bool expected)
    {
        using Component component = new();
        TypeDescriptor.AddAttributes(component, attribute);
        SubArrayEditor editor = new(typeof(string[]));
        Assert.Equal(expected, editor.CanRemoveInstance(component));
    }

    [Fact]
    public void ArrayEditor_CanSelectMultipleInstances_Invoke_ReturnsFalse()
    {
        SubArrayEditor editor = new(typeof(string[]));
        Assert.True(editor.CanSelectMultipleInstances());
    }

    public static IEnumerable<TheoryDataRow<Type, object, string>> GetDisplayText_TestData()
    {
        yield return new(typeof(int), null, string.Empty);
        yield return new(typeof(int), "", "String");
        yield return new(typeof(int), "value", "value");
        yield return new(typeof(int), 1, "1");
        yield return new(typeof(int), new ClassWithStringDefaultProperty { DefaultProperty = "CustomName" }, "ClassWithStringDefaultProperty");

        yield return new(typeof(ClassWithStringDefaultProperty), null, string.Empty);
        yield return new(typeof(ClassWithStringDefaultProperty), new ClassWithStringDefaultProperty { DefaultProperty = "CustomName" }, "CustomName");
        yield return new(typeof(ClassWithStringDefaultProperty), new ClassWithStringDefaultProperty { DefaultProperty = string.Empty }, "ClassWithStringDefaultProperty");
        yield return new(typeof(ClassWithStringDefaultProperty), new ClassWithStringDefaultProperty { DefaultProperty = null }, "ClassWithStringDefaultProperty");
        yield return new(typeof(ClassWithNonStringDefaultProperty), new ClassWithNonStringDefaultProperty { DefaultProperty = 1 }, "ClassWithNonStringDefaultProperty");
        yield return new(typeof(ClassWithNoSuchDefaultProperty), new ClassWithNoSuchDefaultProperty { DefaultProperty = "CustomName" }, "ClassWithNoSuchDefaultProperty");
        yield return new(typeof(List<ClassWithStringDefaultProperty>), new ClassWithStringDefaultProperty { DefaultProperty = "CustomName" }, "ClassWithStringDefaultProperty");
    }

    [Theory]
    [MemberData(nameof(GetDisplayText_TestData))]
    public void ArrayEditor_GetDisplayText_Invoke_ReturnsExpected(Type type, object value, string expected)
    {
        SubArrayEditor editor = new(type);
        Assert.Equal(expected, editor.GetDisplayText(value));
    }

    [Fact]
    public void ArrayEditor_GetDisplayText_ValueDoesNotMatchCollectionType_ThrowsTargetException()
    {
        SubArrayEditor editor = new(typeof(ClassWithStringDefaultProperty));
        TargetInvocationException ex = Assert.Throws<TargetInvocationException>(() => editor.GetDisplayText(new ClassWithNonStringDefaultProperty()));
        Assert.IsType<TargetException>(ex.InnerException);
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void ArrayEditor_GetEditStyle_Invoke_ReturnsModal(ITypeDescriptorContext context)
    {
        ArrayEditor editor = new(typeof(string[]));
        Assert.Equal(UITypeEditorEditStyle.Modal, editor.GetEditStyle(context));
    }

    public static IEnumerable<TheoryDataRow<object, object[]>> GetItems_TestData()
    {
        yield return new(null, Array.Empty<object>());
        yield return new(new(), Array.Empty<object>());
        yield return new(new int[] { 1, 2, 3 }, new object[] { 1, 2, 3, });
        yield return new(new string[] { "first", "second" }, new object[] { "first", "second" });
        yield return new(new ArrayList { 1, 2, 3 }, Array.Empty<object>());
    }

    [Theory]
    [MemberData(nameof(GetItems_TestData))]
    public void ArrayEditor_GetItems_Invoke_ReturnsExpected(object editValue, object[] expected)
    {
        // Editing starts with an independent object array, even for a covariant reference array.
        SubArrayEditor editor = new(typeof(string[]));
        object[] items = editor.GetItems(editValue);
        Assert.Equal(expected, items);
        Assert.IsType(expected.GetType(), items);
        Assert.NotSame(editValue, items);
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void ArrayEditor_GetPaintValueSupported_Invoke_ReturnsFalse(ITypeDescriptorContext context)
    {
        ArrayEditor editor = new(typeof(string[]));
        Assert.False(editor.GetPaintValueSupported(context));
    }

    // xUnit previously converted object[] expectations to int[] when binding these rows.
    public static IEnumerable<TheoryDataRow<int[], object[], int[]>> SetItems_Array_TestData()
    {
        yield return new(null, Array.Empty<object>(), Array.Empty<int>());
        yield return new(null, new object[] { 1, 2, 3 }, new int[] { 1, 2, 3 });
        yield return new(new int[] { 4, 5 }, new object[] { 1, 2, 3 }, new int[] { 1, 2, 3 });
        yield return new(new int[] { 4, 5, 6 }, new object[] { 1, 2, 3 }, new int[] { 1, 2, 3 });
        yield return new(new int[] { 4, 5, 6, 7 }, new object[] { 1, 2, 3 }, new int[] { 1, 2, 3 });
    }

    [Theory]
    [MemberData(nameof(SetItems_Array_TestData))]
    public void ArrayEditor_SetItems_InvokeArray_ReturnsCopy(int[] editValue, object[] value, int[] expected)
    {
        // Applying array items leaves the original array untouched, even when its length matches.
        SubArrayEditor editor = new(typeof(int[]));
        int[] originalItems = editValue?.ToArray();

        int[] result = Assert.IsType<int[]>(editor.SetItems(editValue, value));

        Assert.NotSame(editValue, result);
        Assert.Equal(expected, result);
        Assert.Equal(originalItems, editValue);
    }

    public static IEnumerable<TheoryDataRow<object, object[], object>> SetItems_NonArray_TestData()
    {
        object editValue = new();
        yield return new(editValue, null, editValue);
        yield return new(editValue, Array.Empty<object>(), editValue);
        yield return new(Array.Empty<object>(), null, null);
        yield return new(null, null, null);
    }

    [Theory]
    [MemberData(nameof(SetItems_NonArray_TestData))]
    public void ArrayEditor_SetItems_InvokeNonArrayValue_ReturnsExpected(object editValue, object[] value, object expected)
    {
        SubArrayEditor editor = new(typeof(int[]));
        Assert.Same(expected, editor.SetItems(editValue, value));
    }

    private class SubArrayEditor : ArrayEditor
    {
        public SubArrayEditor(Type type) : base(type)
        {
        }

        public new Type CollectionItemType => base.CollectionItemType;

        public new Type CollectionType => base.CollectionType;

        public new ITypeDescriptorContext Context => base.Context;

        public new string HelpTopic => base.HelpTopic;

        public new Type[] NewItemTypes => base.NewItemTypes;

        public new bool CanRemoveInstance(object value) => base.CanRemoveInstance(value);

        public new bool CanSelectMultipleInstances() => base.CanSelectMultipleInstances();

        public new string GetDisplayText(object value) => base.GetDisplayText(value);

        public new object[] GetItems(object editValue) => base.GetItems(editValue);

        public new object SetItems(object editValue, object[] value) => base.SetItems(editValue, value);
    }

    private class ClassWithItem
    {
        public int Item { get; set; }
    }

#pragma warning disable IDE0051 // Remove unused private members
#pragma warning disable CA1052 // Static holder types should be Static or NotInheritable
    private class ClassWithPrivateItem
    {
        private int Item { get; set; }
    }

    private class ClassWithStaticItem
    {
        public static int Item { get; set; }
    }

    private class ClassWithItems
    {
        public int Items { get; set; }
    }

    private class ClassWithPrivateItems
    {
        private int Items { get; set; }
    }

    private class ClassWithStaticItems
    {
        public static int Items { get; set; }
    }

    private class ClassWithStringName
    {
        public string Name { get; set; }

        public override string ToString() => nameof(ClassWithStringName);
    }

    private class ClassWithNonStringName
    {
        public int Name { get; set; }

        public override string ToString() => nameof(ClassWithNonStringName);
    }

    private class ClassWithNullToString
    {
        public int Name { get; set; }

        public override string ToString() => null;
    }

    [DefaultProperty(nameof(DefaultProperty))]
    private class ClassWithStringDefaultProperty
    {
        public string DefaultProperty { get; set; }

        public override string ToString() => nameof(ClassWithStringDefaultProperty);
    }

    [DefaultProperty(nameof(DefaultProperty))]
    private class ClassWithNonStringDefaultProperty
    {
        public int DefaultProperty { get; set; }

        public override string ToString() => nameof(ClassWithNonStringDefaultProperty);
    }

    [DefaultProperty("NoSuchProperty")]
    private class ClassWithNoSuchDefaultProperty
    {
        public string DefaultProperty { get; set; }

        public override string ToString() => nameof(ClassWithNoSuchDefaultProperty);
    }

#pragma warning restore IDE0051
#pragma warning restore CA1052
}
