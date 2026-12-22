// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Controls.Tests;

public class RelatedImageListAttributeTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("MainImageList")]
    public void RelatedImageList_ReturnsConstructorValue(string? value) =>
        new RelatedImageListAttribute(value).RelatedImageList.Should().Be(value);

    // Image index editors read this hint from individual properties, so it must stay property-only,
    // single-use and inherited by overriding properties.
    [Fact]
    public void AttributeUsage_IsPropertyOnlySingleUseAndInherited()
    {
        AttributeUsageAttribute usage = (AttributeUsageAttribute)Attribute.GetCustomAttribute(typeof(RelatedImageListAttribute), typeof(AttributeUsageAttribute))!;

        usage.ValidOn.Should().Be(AttributeTargets.Property);
        usage.AllowMultiple.Should().BeFalse();
        usage.Inherited.Should().BeTrue();
    }
}
