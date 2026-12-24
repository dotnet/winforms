// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using Xunit;
using static System.Windows.Forms.Analyzers.ApplicationConfig;
using DrawingFontStyle = System.Drawing.FontStyle;

namespace System.Windows.Forms.Analyzers.Tests;

public class FontStyleTests
{
    [Fact]
    public void GetStandardValuesTest()
    {
        var values = Enum.GetValues(typeof(FontStyle));
        Assert.Equal(5, values.Length); // The values of Graphics unit: Regular, Bold, Italic, Underline, Strikeout.
    }

    [Theory]
    [InlineData("Bold", FontStyle.Bold)]
    [InlineData("Italic", FontStyle.Italic)]
    [InlineData("Regular", FontStyle.Regular)]
    [InlineData("Strikeout", FontStyle.Strikeout)]
    [InlineData("Underline", FontStyle.Underline)]
    internal void CanConvertFrom(string input, FontStyle expected)
    {
        FontStyle value = Enum.Parse<FontStyle>(input);
        Assert.Equal(expected, value);
    }

    // The generator keeps its own copy of FontStyle; it must stay a flags enum with the runtime names and values.
    [Fact]
    public void Members_match_runtime_FontStyle()
    {
        Assert.Equal(Enum.GetNames<DrawingFontStyle>(), Enum.GetNames<FontStyle>());
        Assert.Equal(
            Enum.GetValues<DrawingFontStyle>().Select(value => (int)value),
            Enum.GetValues<FontStyle>().Select(value => (int)value));
        Assert.Equal(Enum.GetUnderlyingType(typeof(DrawingFontStyle)), Enum.GetUnderlyingType(typeof(FontStyle)));
        Assert.NotNull(typeof(DrawingFontStyle).GetCustomAttribute<FlagsAttribute>());
        Assert.NotNull(typeof(FontStyle).GetCustomAttribute<FlagsAttribute>());
    }

    // Single and combined styles must format and emit a value that the runtime reads back as the same FontStyle.
    [Theory]
    [InlineData(FontStyle.Regular, DrawingFontStyle.Regular)]
    [InlineData(FontStyle.Bold, DrawingFontStyle.Bold)]
    [InlineData(FontStyle.Italic, DrawingFontStyle.Italic)]
    [InlineData(FontStyle.Underline, DrawingFontStyle.Underline)]
    [InlineData(FontStyle.Strikeout, DrawingFontStyle.Strikeout)]
    [InlineData(FontStyle.Bold | FontStyle.Italic, DrawingFontStyle.Bold | DrawingFontStyle.Italic)]
    [InlineData(FontStyle.Italic | FontStyle.Strikeout, DrawingFontStyle.Italic | DrawingFontStyle.Strikeout)]
    [InlineData(FontStyle.Underline | FontStyle.Strikeout, DrawingFontStyle.Underline | DrawingFontStyle.Strikeout)]
    [InlineData(
        FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout,
        DrawingFontStyle.Bold | DrawingFontStyle.Italic | DrawingFontStyle.Underline | DrawingFontStyle.Strikeout)]
    internal void Style_maps_to_runtime_FontStyle(FontStyle style, DrawingFontStyle expected)
    {
        Assert.Equal((int)expected, (int)style);
        Assert.Equal(expected.ToString(), style.ToString());
        Assert.Equal(expected, Enum.Parse<DrawingFontStyle>(style.ToString()));

        FontDescriptor descriptor = new("Arial", 10f, style, GraphicsUnit.Point);

        Assert.Equal(
            "new global::System.Drawing.Font(new global::System.Drawing.FontFamily(\"Arial\"), 10f, "
                + $"(global::System.Drawing.FontStyle){(int)expected}, (global::System.Drawing.GraphicsUnit)3)",
            descriptor.ToString());
    }

    // The helper is a private generator implementation type, not an extra public System.Drawing API.
    [Fact]
    public void FontStyle_is_generator_implementation_type()
    {
        Type helper = typeof(FontStyle);

        Assert.NotEqual(typeof(DrawingFontStyle), helper);
        Assert.Equal(typeof(ApplicationConfig), helper.DeclaringType);
        Assert.Equal("System.Windows.Forms.Analyzers", helper.Namespace);
        Assert.False(helper.IsVisible);
        Assert.DoesNotContain(helper.Assembly.GetExportedTypes(), type => type.Name == nameof(FontStyle));
    }
}
