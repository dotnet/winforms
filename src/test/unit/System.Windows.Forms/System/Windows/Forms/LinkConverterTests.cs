// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel.Design.Serialization;
using System.Globalization;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class LinkConverterTests
{
    [Theory]
    [CommonMemberData(typeof(CommonTestHelper), nameof(CommonTestHelper.GetConvertFromTheoryData))]
    [InlineData(typeof(LinkLabel.Link), false)]
    [InlineData(typeof(string), true)]
    public void LinkConverter_CanConvertFrom_Invoke_ReturnsExpected(Type sourceType, bool expected)
    {
        LinkConverter converter = new();
        Assert.Equal(expected, converter.CanConvertFrom(sourceType));
    }

    public static IEnumerable<TheoryDataRow<string, object>> ConvertFrom_TestData()
    {
        yield return new("1,2", new LinkLabel.Link(1, 2));
        yield return new("  1 , 1", new LinkLabel.Link(1, 1));
        yield return new("-1,-2", new LinkLabel.Link(-1, -2));
        yield return new("   ", null);
        yield return new(" \t\r\n ", null);
        yield return new(string.Empty, null);
    }

    // Blank text of any whitespace kind converts to null, while two separated integers
    // (including negative values and padded components) construct a link with that range.
    // The current culture is pinned to a comma separator for the overloads that use it.
    [Theory]
    [MemberData(nameof(ConvertFrom_TestData))]
    public void LinkConverter_ConvertFrom_String_ReturnsExpected(string value, object expected)
    {
        using ThreadCultureChange cultureChange = new(CultureInfo.InvariantCulture);
        LinkConverter converter = new();
        AssertEqualLink(expected, converter.ConvertFrom(value));
        AssertEqualLink(expected, converter.ConvertFrom(null, null, value));
        AssertEqualLink(expected, converter.ConvertFrom(null, CultureInfo.InvariantCulture, value));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public void LinkConverter_ConvertFrom_InvalidValue_ThrowsNotSupportedException(object value)
    {
        LinkConverter converter = new();
        Assert.Throws<NotSupportedException>(() => converter.ConvertFrom(value));
    }

    // Text that does not contain exactly two parsable integers (wrong arity, non-numeric
    // or fractional components, or an empty component) is rejected rather than producing a link.
    // The current culture is pinned to a comma separator so each row fails for its intended reason.
    [Theory]
    [InlineData("1")]
    [InlineData("1,2,3")]
    [InlineData("a,2")]
    [InlineData("1,b")]
    [InlineData("1.5,2")]
    [InlineData("1,")]
    public void LinkConverter_ConvertFrom_InvalidString_ThrowsArgumentException(string value)
    {
        using ThreadCultureChange cultureChange = new(CultureInfo.InvariantCulture);
        LinkConverter converter = new();
        Assert.Throws<ArgumentException>(() => converter.ConvertFrom(value));
        Assert.Throws<ArgumentException>(() => converter.ConvertFrom(null, CultureInfo.InvariantCulture, value));
    }

    // A culture whose list separator is not a comma splits link text on its own separator,
    // both when parsing and when formatting, so a designer value round-trips in that culture.
    // The ambient culture is pinned to a comma separator, so this proves the supplied culture wins.
    [Fact]
    public void LinkConverter_ConvertFromAndTo_CustomListSeparator_UsesCultureSeparator()
    {
        using ThreadCultureChange cultureChange = new(CultureInfo.InvariantCulture);
        CultureInfo culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.TextInfo.ListSeparator = ";";
        LinkConverter converter = new();

        LinkLabel.Link link = Assert.IsType<LinkLabel.Link>(converter.ConvertFrom(null, culture, " 3 ; 4 "));
        Assert.Equal(3, link.Start);
        Assert.Equal(4, link.Length);
        Assert.Null(link.LinkData);

        string text = Assert.IsType<string>(converter.ConvertTo(null, culture, new LinkLabel.Link(3, 4), typeof(string)));
        Assert.Equal("3; 4", text);

        LinkLabel.Link roundTripped = Assert.IsType<LinkLabel.Link>(converter.ConvertFrom(null, culture, text));
        Assert.Equal(3, roundTripped.Start);
        Assert.Equal(4, roundTripped.Length);

        // A comma is not a separator in this culture, so comma-separated text is malformed.
        Assert.Throws<ArgumentException>(() => converter.ConvertFrom(null, culture, "3,4"));
    }

    [Theory]
    [InlineData(typeof(string), true)]
    [InlineData(typeof(InstanceDescriptor), true)]
    [InlineData(typeof(LinkLabel.Link), false)]
    [InlineData(typeof(int), false)]
    [InlineData(null, false)]
    public void LinkConverter_CanConvertTo_Invoke_ReturnsExpected(Type destinationType, bool expected)
    {
        LinkConverter converter = new();
        Assert.Equal(expected, converter.CanConvertTo(destinationType));
    }

    // Formatting joins start and length with the culture's list separator; the current culture is
    // pinned to a comma separator for the overloads that use it.
    [Fact]
    public void LinkConverter_ConvertTo_String_ReturnsExpected()
    {
        using ThreadCultureChange cultureChange = new(CultureInfo.InvariantCulture);
        LinkConverter converter = new();
        Assert.Equal("1, 2", converter.ConvertTo(new LinkLabel.Link(1, 2), typeof(string)));
        Assert.Equal("1, 2", converter.ConvertTo(null, null, new LinkLabel.Link(1, 2), typeof(string)));
        Assert.Equal("1, 2", converter.ConvertTo(null, CultureInfo.InvariantCulture, new LinkLabel.Link(1, 2), typeof(string)));
    }

    // A link without a payload serializes through the two-argument constructor, and invoking
    // the descriptor recreates a link with the same range and no payload.
    [Fact]
    public void LinkConverter_ConvertTo_InstanceDescriptor_ReturnsExpected()
    {
        LinkConverter converter = new();
        InstanceDescriptor descriptor = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(new LinkLabel.Link(1, 2), typeof(InstanceDescriptor)));
        Assert.Equal(typeof(LinkLabel.Link).GetConstructor([typeof(int), typeof(int)]), descriptor.MemberInfo);
        Assert.Equal(new object[] { 1, 2 }, descriptor.Arguments);
        Assert.True(descriptor.IsComplete);

        LinkLabel.Link recreated = Assert.IsType<LinkLabel.Link>(descriptor.Invoke());
        Assert.Equal(1, recreated.Start);
        Assert.Equal(2, recreated.Length);
        Assert.Null(recreated.LinkData);
    }

    // A link with a payload serializes through the three-argument constructor, and invoking
    // the descriptor recreates a link with the same range and the very same payload instance.
    [Fact]
    public void LinkConverter_ConvertTo_InstanceDescriptorWithLinkData_ReturnsExpected()
    {
        LinkConverter converter = new();
        InstanceDescriptor descriptor = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(new LinkLabel.Link(1, 2, "linkData"), typeof(InstanceDescriptor)));
        Assert.Equal(typeof(LinkLabel.Link).GetConstructor([typeof(int), typeof(int), typeof(object)]), descriptor.MemberInfo);
        Assert.Equal(new object[] { 1, 2, "linkData" }, descriptor.Arguments);
        Assert.True(descriptor.IsComplete);

        object payload = new();
        descriptor = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(new LinkLabel.Link(5, 7, payload), typeof(InstanceDescriptor)));
        LinkLabel.Link recreated = Assert.IsType<LinkLabel.Link>(descriptor.Invoke());
        Assert.Equal(5, recreated.Start);
        Assert.Equal(7, recreated.Length);
        Assert.Same(payload, recreated.LinkData);
    }

    [Fact]
    public void LinkConverter_ConvertTo_NullDestinationType_ThrowsArgumentNullException()
    {
        LinkConverter converter = new();
        Assert.Throws<ArgumentNullException>("destinationType", () => converter.ConvertTo(new object(), null));
    }

    [Fact]
    public void LinkConverter_ConvertTo_ValueNotLink_ThrowsNotSupportedException()
    {
        LinkConverter converter = new();
        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(1, typeof(InstanceDescriptor)));
    }

    [Theory]
    [InlineData(typeof(LinkLabel.Link))]
    [InlineData(typeof(int))]
    public void LinkConverter_ConvertTo_InvalidDestinationType_ThrowsNotSupportedException(Type destinationType)
    {
        LinkConverter converter = new();
        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(new LinkLabel.Link(), destinationType));
    }

    [Fact]
    public void LinkConverter_GetCreateInstanceSupported_Invoke_ReturnsFalse()
    {
        LinkConverter converter = new();
        Assert.False(converter.GetCreateInstanceSupported());
    }

    [Fact]
    public void LinkConverter_GetPropertiesSupported_Invoke_ReturnsFalse()
    {
        LinkConverter converter = new();
        Assert.False(converter.GetPropertiesSupported());
    }

    private static void AssertEqualLink(object expected, object actual)
    {
        if (expected is LinkLabel.Link expectedLink && actual is LinkLabel.Link actualLink)
        {
            Assert.Equal(expectedLink.Description, actualLink.Description);
            Assert.Equal(expectedLink.Enabled, actualLink.Enabled);
            Assert.Equal(expectedLink.Length, actualLink.Length);
            Assert.Equal(expectedLink.LinkData, actualLink.LinkData);
            Assert.Equal(expectedLink.Name, actualLink.Name);
            Assert.Equal(expectedLink.Start, actualLink.Start);
            Assert.Equal(expectedLink.Tag, actualLink.Tag);
            Assert.Equal(expectedLink.Visited, actualLink.Visited);
        }
        else
        {
            Assert.Equal(expected, actual);
        }
    }
}
