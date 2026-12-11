// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

public class DataGridViewColumnDesignTimeVisibleAttributeTests
{
    private readonly DataGridViewColumnDesignTimeVisibleAttribute _defaultAttribute = new();

    [WinFormsTheory]
    [BoolData]
    public void Ctor_Bool_SetsVisible(bool visible)
    {
        DataGridViewColumnDesignTimeVisibleAttribute attribute = new(visible);
        attribute.Visible.Should().Be(visible);
    }

    [WinFormsFact]
    public void Ctor_Default_VisibleIsFalse()
    {
        _defaultAttribute.Visible.Should().BeFalse();
    }

    [WinFormsTheory]
    [BoolData]
    public void YesNo_ReturnsExpectedAttributeWithVisible(bool visible)
    {
        DataGridViewColumnDesignTimeVisibleAttribute attribute = visible ? DataGridViewColumnDesignTimeVisibleAttribute.Yes : DataGridViewColumnDesignTimeVisibleAttribute.No;
        attribute.Visible.Should().Be(visible);
    }

    [WinFormsFact]
    public void Default_ReturnsYes()
    {
        DataGridViewColumnDesignTimeVisibleAttribute.Default.Should().BeSameAs(DataGridViewColumnDesignTimeVisibleAttribute.Yes);
    }

    [WinFormsFact]
    public void Equals_SameInstance_ReturnsTrue()
    {
        _defaultAttribute.Equals(_defaultAttribute).Should().BeTrue();
    }

    [WinFormsTheory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, false, true)]
    public void Equals_DifferentInstances_ReturnsExpected(bool value1, bool value2, bool equals)
    {
        DataGridViewColumnDesignTimeVisibleAttribute attribute1 = new(value1);
        DataGridViewColumnDesignTimeVisibleAttribute attribute2 = new(value2);
        attribute1.Equals(attribute2).Should().Be(equals);
    }

    [WinFormsTheory]
    [BoolData]
    public void GetHashCode_ReturnsExpected(bool visible)
    {
        DataGridViewColumnDesignTimeVisibleAttribute attribute = new(visible);
        int expectedHashCode = HashCode.Combine(typeof(DataGridViewColumnDesignTimeVisibleAttribute), visible);
        attribute.GetHashCode().Should().Be(expectedHashCode);
    }

    [WinFormsTheory]
    [BoolData]
    public void IsDefaultAttribute_ReturnsExpected(bool visible)
    {
        DataGridViewColumnDesignTimeVisibleAttribute attribute = new(visible);
        bool expected = visible;
        attribute.IsDefaultAttribute().Should().Be(expected);
    }

    // Equality is limited to attributes of the same type; null and unrelated objects never match.
    [WinFormsFact]
    public void Equals_NullOrOtherType_ReturnsFalse()
    {
        DataGridViewColumnDesignTimeVisibleAttribute attribute = new(true);

        attribute.Equals(new object()).Should().BeFalse();
        attribute.Equals(true).Should().BeFalse();
        attribute.Equals(null).Should().BeFalse();
    }

    // The column type editors read this hint from column classes, so it must stay class-only,
    // single-use and inherited by derived column types.
    [WinFormsFact]
    public void AttributeUsage_IsClassOnlySingleUseAndInherited()
    {
        AttributeUsageAttribute usage = (AttributeUsageAttribute)Attribute.GetCustomAttribute(typeof(DataGridViewColumnDesignTimeVisibleAttribute), typeof(AttributeUsageAttribute))!;

        usage.ValidOn.Should().Be(AttributeTargets.Class);
        usage.AllowMultiple.Should().BeFalse();
        usage.Inherited.Should().BeTrue();
    }
}
