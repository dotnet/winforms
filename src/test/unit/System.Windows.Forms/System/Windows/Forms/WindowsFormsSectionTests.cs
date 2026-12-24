// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies the retained configuration type remains a compile-compatibility skeleton.
/// </summary>
public class WindowsFormsSectionTests
{
    [Fact]
    public void WindowsFormsSection_Ctor_ThrowsNotImplementedException()
    {
        // Constructing the compatibility skeleton must not enable configuration support.
        Assert.Throws<NotImplementedException>(() => new WindowsFormsSection());
    }

    [Fact]
    public void WindowsFormsSection_JitDebugging_Get_ThrowsNotImplementedException()
    {
        // Bypass the throwing constructor to exercise the getter independently.
        var section = (WindowsFormsSection)RuntimeHelpers.GetUninitializedObject(typeof(WindowsFormsSection));

        Assert.Throws<NotImplementedException>(() => section.JitDebugging);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WindowsFormsSection_JitDebugging_Set_ThrowsNotImplementedException(bool value)
    {
        // Neither Boolean value may turn the retained setter into a configuration implementation.
        var section = (WindowsFormsSection)RuntimeHelpers.GetUninitializedObject(typeof(WindowsFormsSection));

        Assert.Throws<NotImplementedException>(() => section.JitDebugging = value);
    }

    [Fact]
    public void WindowsFormsSection_PublicSurface_RemainsCompatibilitySkeleton()
    {
        // The retained API is not a ConfigurationSection and carries no configuration or obsolete markers.
        Type sectionType = typeof(WindowsFormsSection);
        Assert.True(sectionType.IsPublic);
        Assert.True(sectionType.IsSealed);
        Assert.Equal(typeof(object), sectionType.BaseType);

        ConstructorInfo constructor = Assert.Single(sectionType.GetConstructors());
        Assert.Empty(constructor.GetParameters());
        PropertyInfo property = Assert.Single(sectionType.GetProperties());
        Assert.Equal(nameof(WindowsFormsSection.JitDebugging), property.Name);
        Assert.Equal(typeof(bool), property.PropertyType);
        Assert.NotNull(property.GetGetMethod());
        Assert.NotNull(property.GetSetMethod());
        Assert.False(property.IsDefined(typeof(BrowsableAttribute), inherit: false));
        Assert.False(property.IsDefined(typeof(EditorBrowsableAttribute), inherit: false));

        MemberInfo[] members = [sectionType, constructor, property, property.GetMethod!, property.SetMethod!];
        foreach (MemberInfo member in members)
        {
            Assert.False(member.IsDefined(typeof(ObsoleteAttribute), inherit: false));
            Assert.DoesNotContain(
                member.CustomAttributes,
                attribute => attribute.AttributeType.Namespace == "System.Configuration");
        }
    }
}
