// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Globalization;

namespace System.Windows.Forms.Tests;

public class TreeViewImageKeyConverterTests
{
    private readonly TreeViewImageKeyConverter _converter = new();

    [Theory]
    [InlineData("en-US", null)]
    [InlineData("en-US", "")]
    [InlineData("fr-FR", null)]
    [InlineData("fr-FR", "")]
    public void ConvertTo_EmptyKey_UsesDefaultResource(string uiCulture, string value)
    {
        // Empty keys display the default resource, including neutral-resource fallback in developer builds.
        using ThreadCultureChange culture = new(CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo(uiCulture));

        _converter.ConvertTo(null, CultureInfo.GetCultureInfo("tr-TR"), value, typeof(string))
            .Should().Be(SR.toStringDefault);
    }

    [Fact]
    public void ConvertTo_NullDestination_Throws()
    {
        // Destination validation applies even when the value would otherwise use the default label.
        Assert.Throws<ArgumentNullException>("destinationType", () => _converter.ConvertTo(null, null, "", null));
    }

    [WinFormsTheory]
    [InlineData(null, "(default)")]
    [InlineData("", "(default)")]
    [InlineData("non-empty", "non-empty")]
    public void TreeViewImageKeyConverter_ConvertTo_StringDestinationType_ReturnsExpected(string value, string expected)
    {
        object result = _converter.ConvertTo(context: null, culture: null, value: value, destinationType: typeof(string));
        result.Should().Be(expected);
    }
}
