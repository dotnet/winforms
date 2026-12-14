// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.ComponentModel.Design.Tests;

public class ProjectTargetFrameworkAttributeTests
{
    [Theory]
    [StringWithNullData]
    public void ProjectTargetFrameworkAttribute_Ctor_String(string targetFrameworkMoniker)
    {
        ProjectTargetFrameworkAttribute attribute = new(targetFrameworkMoniker);
        Assert.Equal(targetFrameworkMoniker, attribute.TargetFrameworkMoniker);
    }

    // Target framework providers place this marker on reflection types; its declared targets and
    // single-use, inherited behavior must remain stable.
    [Fact]
    public void ProjectTargetFrameworkAttribute_AttributeUsage_TargetsClassInterfaceAndStruct()
    {
        AttributeUsageAttribute usage = (AttributeUsageAttribute)Attribute.GetCustomAttribute(typeof(ProjectTargetFrameworkAttribute), typeof(AttributeUsageAttribute));

        Assert.Equal(AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Struct, usage.ValidOn);
        Assert.False(usage.AllowMultiple);
        Assert.True(usage.Inherited);
    }
}
