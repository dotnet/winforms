// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class DockingAttributeTests
{
    [Fact]
    public void DockingAttribute_Ctor_Default()
    {
        DockingAttribute attribute = new();
        Assert.Equal(DockingBehavior.Never, attribute.DockingBehavior);
        Assert.True(attribute.IsDefaultAttribute());
    }

    [Theory]
    [EnumData<DockingBehavior>]
    [InvalidEnumData<DockingBehavior>]
    public void DockingAttribute_Ctor_DockingBehavior(DockingBehavior dockingBehavior)
    {
        DockingAttribute attribute = new(dockingBehavior);
        Assert.Equal(dockingBehavior, attribute.DockingBehavior);
        Assert.Equal(dockingBehavior == DockingBehavior.Never, attribute.IsDefaultAttribute());
    }

    [Fact]
    public void DockingAttribute_Default_Get_ReturnsExpected()
    {
        DockingAttribute attribute = DockingAttribute.Default;
        Assert.Same(attribute, DockingAttribute.Default);
        Assert.Equal(DockingBehavior.Never, attribute.DockingBehavior);
        Assert.True(attribute.IsDefaultAttribute());
    }

    public static IEnumerable<TheoryDataRow<DockingAttribute, object, bool>> Equals_TestData()
    {
        DockingAttribute attribute = new(DockingBehavior.Ask);
        yield return new(attribute, attribute, true);
        yield return new(attribute, new DockingAttribute(DockingBehavior.Ask), true);
        yield return new(attribute, new DockingAttribute(DockingBehavior.Never), false);

        yield return new(attribute, new object(), false);
        yield return new(attribute, null, false);
    }

    [Theory]
    [MemberData(nameof(Equals_TestData))]
    public void DockingAttribute_Equals_Invoke_ReturnsExpected(DockingAttribute attribute, object other, bool expected)
    {
        Assert.Equal(expected, attribute.Equals(other));
        if (other is DockingAttribute)
        {
            Assert.Equal(expected, attribute.GetHashCode().Equals(other.GetHashCode()));
        }
    }

    // The designer reads docking hints from control classes, so the attribute must stay class-only,
    // single-use and inherited by derived controls.
    [Fact]
    public void DockingAttribute_AttributeUsage_IsClassOnlySingleUseAndInherited()
    {
        AttributeUsageAttribute usage = (AttributeUsageAttribute)Attribute.GetCustomAttribute(typeof(DockingAttribute), typeof(AttributeUsageAttribute));

        Assert.Equal(AttributeTargets.Class, usage.ValidOn);
        Assert.False(usage.AllowMultiple);
        Assert.True(usage.Inherited);
    }

    // In-box controls declare the docking hint the designer applies; derived controls inherit or override
    // the base hint, and controls without a declaration report the default (Never) through TypeDescriptor.
    [Theory]
    [InlineData(typeof(SplitContainer), DockingBehavior.AutoDock)]
    [InlineData(typeof(Panel), DockingBehavior.Ask)]
    [InlineData(typeof(TableLayoutPanel), DockingBehavior.Never)]
    [InlineData(typeof(SplitterPanel), DockingBehavior.Never)]
    [InlineData(typeof(DataGridView), DockingBehavior.Ask)]
    [InlineData(typeof(DerivedSplitContainer), DockingBehavior.AutoDock)]
    [InlineData(typeof(Button), DockingBehavior.Never)]
    public void DockingAttribute_TypeDescriptor_ReturnsDeclaredDockingBehavior(Type controlType, DockingBehavior expected)
    {
        DockingAttribute attribute = (DockingAttribute)TypeDescriptor.GetAttributes(controlType)[typeof(DockingAttribute)];

        Assert.Equal(expected, attribute.DockingBehavior);
    }

    public class DerivedSplitContainer : SplitContainer
    {
    }
}
