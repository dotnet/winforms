// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;

namespace System.Windows.Forms.Design.Tests;

// NB: doesn't require thread affinity
public class ToolStripItemDesignerAvailabilityAttributeTests
{
    [Fact]
    public void ToolStripItemDesignerAvailabilityAttribute_Ctor_Default()
    {
        ToolStripItemDesignerAvailabilityAttribute attribute = new();
        Assert.Equal(ToolStripItemDesignerAvailability.None, attribute.ItemAdditionVisibility);
        Assert.True(attribute.IsDefaultAttribute());
    }

    [Theory]
    [EnumData<ToolStripItemDesignerAvailability>]
    [InvalidEnumData<ToolStripItemDesignerAvailability>]
    public void ToolStripItemDesignerAvailabilityAttribute_Ctor_ToolStripItemDesignerAvailability(ToolStripItemDesignerAvailability visibility)
    {
        ToolStripItemDesignerAvailabilityAttribute attribute = new(visibility);
        Assert.Equal(visibility, attribute.ItemAdditionVisibility);

        // Only the None availability matches the shared default instance.
        Assert.Equal(visibility == ToolStripItemDesignerAvailability.None, attribute.IsDefaultAttribute());
    }

    [Fact]
    public void ToolStripItemDesignerAvailabilityAttribute_Default_Get_ReturnsExpected()
    {
        ToolStripItemDesignerAvailabilityAttribute attribute = ToolStripItemDesignerAvailabilityAttribute.Default;
        Assert.Same(attribute, ToolStripItemDesignerAvailabilityAttribute.Default);
        Assert.Equal(ToolStripItemDesignerAvailability.None, attribute.ItemAdditionVisibility);
        Assert.True(attribute.IsDefaultAttribute());
    }

    public static IEnumerable<TheoryDataRow<ToolStripItemDesignerAvailabilityAttribute, bool>> IsDefaultAttribute_TestData()
    {
        yield return new(new ToolStripItemDesignerAvailabilityAttribute(), true);
        yield return new(new ToolStripItemDesignerAvailabilityAttribute(ToolStripItemDesignerAvailability.All), false);
    }

    [Theory]
    [MemberData(nameof(IsDefaultAttribute_TestData))]
    public void ToolStripItemDesignerAvailabilityAttribute_IsDefaultAttribute_Invoke_ReturnsExpected(ToolStripItemDesignerAvailabilityAttribute attribute, bool expected)
    {
        Assert.Equal(expected, attribute.IsDefaultAttribute());
    }

    public static IEnumerable<TheoryDataRow<ToolStripItemDesignerAvailabilityAttribute, object, bool>> Equals_TestData()
    {
        ToolStripItemDesignerAvailabilityAttribute attribute = new(ToolStripItemDesignerAvailability.All);
        yield return new(attribute, attribute, true);
        yield return new(attribute, new ToolStripItemDesignerAvailabilityAttribute(ToolStripItemDesignerAvailability.All), true);
        yield return new(attribute, new ToolStripItemDesignerAvailabilityAttribute(ToolStripItemDesignerAvailability.None), false);

        yield return new(attribute, new object(), false);
        yield return new(attribute, null, false);
    }

    [Theory]
    [MemberData(nameof(Equals_TestData))]
    public void ToolStripItemDesignerAvailabilityAttribute_Equals_Invoke_ReturnsExpected(ToolStripItemDesignerAvailabilityAttribute attribute, object obj, bool expected)
    {
        // Equal attributes must also produce equal hash codes.
        if (expected && obj is ToolStripItemDesignerAvailabilityAttribute other)
        {
            Assert.Equal(attribute.GetHashCode(), other.GetHashCode());
        }

        Assert.Equal(expected, attribute.Equals(obj));
    }

    // The ToolStrip designer reads availability from item classes, so the attribute must stay class-only,
    // single-use and inherited by derived item types.
    [Fact]
    public void ToolStripItemDesignerAvailabilityAttribute_AttributeUsage_IsClassOnlySingleUseAndInherited()
    {
        AttributeUsageAttribute usage = (AttributeUsageAttribute)Attribute.GetCustomAttribute(typeof(ToolStripItemDesignerAvailabilityAttribute), typeof(AttributeUsageAttribute));

        Assert.Equal(AttributeTargets.Class, usage.ValidOn);
        Assert.False(usage.AllowMultiple);
        Assert.True(usage.Inherited);
    }

    // In-box items declare which strip kinds may offer them; an item without its own declaration reports
    // the default (None) through TypeDescriptor.
    [Theory]
    [InlineData(typeof(ToolStripButton), true, ToolStripItemDesignerAvailability.ToolStrip)]
    [InlineData(typeof(ToolStripMenuItem), true, ToolStripItemDesignerAvailability.MenuStrip | ToolStripItemDesignerAvailability.ContextMenuStrip)]
    [InlineData(typeof(ToolStripStatusLabel), true, ToolStripItemDesignerAvailability.StatusStrip)]
    [InlineData(typeof(ToolStripSeparator), true, ToolStripItemDesignerAvailability.ToolStrip | ToolStripItemDesignerAvailability.ContextMenuStrip)]
    [InlineData(typeof(ToolStripSplitButton), true, ToolStripItemDesignerAvailability.ToolStrip | ToolStripItemDesignerAvailability.StatusStrip)]
    [InlineData(typeof(ToolStripOverflowButton), true, ToolStripItemDesignerAvailability.None)]
    [InlineData(typeof(ToolStripControlHost), false, ToolStripItemDesignerAvailability.None)]
    public void ToolStripItemDesignerAvailabilityAttribute_TypeDescriptor_ReturnsDeclaredAvailability(Type itemType, bool declared, ToolStripItemDesignerAvailability expected)
    {
        ToolStripItemDesignerAvailabilityAttribute attribute = (ToolStripItemDesignerAvailabilityAttribute)TypeDescriptor.GetAttributes(itemType)[typeof(ToolStripItemDesignerAvailabilityAttribute)];
        Assert.Equal(expected, attribute.ItemAdditionVisibility);

        // Distinguish an explicit declaration from the TypeDescriptor default fallback.
        ToolStripItemDesignerAvailabilityAttribute declaredAttribute = (ToolStripItemDesignerAvailabilityAttribute)Attribute.GetCustomAttribute(itemType, typeof(ToolStripItemDesignerAvailabilityAttribute), inherit: false);
        Assert.Equal(declared, declaredAttribute is not null);
        if (declared)
        {
            Assert.Equal(expected, declaredAttribute.ItemAdditionVisibility);
        }
    }
}
