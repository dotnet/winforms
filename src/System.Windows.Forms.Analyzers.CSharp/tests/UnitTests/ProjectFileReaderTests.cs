// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Immutable;
using System.Globalization;
using System.Windows.Forms.Analyzers.Diagnostics;
using System.Windows.Forms.CSharp.Analyzers.Diagnostics;
using System.Windows.Forms.CSharp.Generators.ApplicationConfiguration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using static System.Windows.Forms.Analyzers.ApplicationConfig;

namespace System.Windows.Forms.Analyzers.Tests;

public class ProjectFileReaderTests
{
    // The font converter always splits on the invariant culture list separator, regardless of the build machine culture.
    public static readonly char s_separator = CultureInfo.InvariantCulture.TextInfo.ListSeparator[0];
    private static readonly dynamic s_static = typeof(ProjectFileReader).TestAccessor.Dynamic;
    private readonly ITestOutputHelper _output;

    private static bool TryReadBool(AnalyzerConfigOptionsProvider configOptions, string propertyName, bool defaultValue, out bool value, out Diagnostic? diagnostic)
        => (bool)s_static.TryReadBool(configOptions, propertyName, defaultValue, out value, out diagnostic);

    private static bool TryReadFont(AnalyzerConfigOptionsProvider configOptions, out FontDescriptor? font, out Diagnostic? diagnostic)
        => (bool)s_static.TryReadFont(configOptions, out font, out diagnostic);

    private static bool TryReadHighDpiMode(AnalyzerConfigOptionsProvider configOptions, out HighDpiMode highDpiMode, out Diagnostic? diagnostic)
        => (bool)s_static.TryReadHighDpiMode(configOptions, out highDpiMode, out diagnostic);

    public ProjectFileReaderTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Theory]
    [InlineData("a")]
    [InlineData("@")]
    [InlineData("yes")]
    [InlineData("no")]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("-1")]
    public void ProjectFileReader_TryReadBool_value_invalid(string value)
    {
        Dictionary<string, string> properties = new()
        {
            { $"build_property.myvalue", value }
        };
        CompilerAnalyzerConfigOptions configOptions = new(properties.ToImmutableDictionary());
        CompilerAnalyzerConfigOptionsProvider provider = new(ImmutableDictionary<object, AnalyzerConfigOptions>.Empty, configOptions);

        bool result = TryReadBool(provider, "myvalue", defaultValue: false, out bool returnedValue, out Diagnostic? diagnostic);

        Assert.False(result);
        Assert.False(returnedValue);
        Assert.NotNull(diagnostic);
        Assert.Equal(CSharpDiagnosticDescriptors.s_propertyCantBeSetToValue, diagnostic!.Descriptor);
        _output.WriteLine(diagnostic.ToString());
    }

    [Theory]
    [InlineData("", true)] // default value
    [InlineData("false", false)]
    [InlineData("true", true)]
    [InlineData("False", false)]
    [InlineData("True", true)]
    [InlineData("FALSE", false)]
    [InlineData("TRUE", true)]
    public void ProjectFileReader_TryReadBool_value_valid(string value, bool expected)
    {
        Dictionary<string, string> properties = new()
        {
            { $"build_property.myvalue", value }
        };
        CompilerAnalyzerConfigOptions configOptions = new(properties.ToImmutableDictionary());
        CompilerAnalyzerConfigOptionsProvider provider = new(ImmutableDictionary<object, AnalyzerConfigOptions>.Empty, configOptions);

        bool result = TryReadBool(provider, "myvalue", defaultValue: true, out bool returnedValue, out Diagnostic? diagnostic);

        Assert.True(result);
        Assert.Equal(expected, returnedValue);
        Assert.Null(diagnostic);
    }

    public static TheoryData<string> ExceptionFontConverterData()
       => new()
       {
           // ArgumentException
           { $"Courier New{s_separator} 11 px{s_separator} type=Bold{s_separator} Italic" },
           { $"Courier New{s_separator} {s_separator} Style=Bold" },
           { $"Courier New{s_separator} 11{s_separator} Style=" },
           { $"Courier New{s_separator} 11{s_separator} Style=RandomEnum" },
           { $"Arial{s_separator} 10{s_separator} style=bold{s_separator}" },
           { $"Arial{s_separator} 10{s_separator} style=null" },
           { $"Arial{s_separator} 10{s_separator} style=abc#" },
           { $"Arial{s_separator} 10{s_separator} style=##" },
           { $"Arial{s_separator} 10display{s_separator} style=bold" },
           { $"Arial{s_separator} 10style{s_separator} style=bold" },

           // Unit tokens are case sensitive and limited to the known GraphicsUnit abbreviations.
           { $"Arial{s_separator} 11PX" },
           { $"Arial{s_separator} 11 em" },

           // The size is parsed with the invariant culture, so a comma decimal separator is rejected.
           { $"Arial{s_separator} 8{s_separator}25pt" },

           // InvalidEnumArgumentException
           { $"Arial{s_separator} 10{s_separator} style=56" },
           { $"Arial{s_separator} 10{s_separator} style=-1" },
       };

    // A malformed font descriptor or an out-of-range style must fail the read with an error diagnostic that
    // names the property, echoes the raw value and carries the parser's reason.
    [Theory]
    [MemberData(nameof(ExceptionFontConverterData))]
    public void ProjectFileReader_TryReadFont_value_invalid(string font)
    {
        Dictionary<string, string> properties = new()
        {
            { $"build_property.{PropertyNameCSharp.DefaultFont}", font }
        };
        CompilerAnalyzerConfigOptions configOptions = new(properties.ToImmutableDictionary());
        CompilerAnalyzerConfigOptionsProvider provider = new(ImmutableDictionary<object, AnalyzerConfigOptions>.Empty, configOptions);

        bool result = TryReadFont(provider, out FontDescriptor? returnedValue, out Diagnostic? diagnostic);

        Assert.False(result);
        Assert.Null(returnedValue);
        Assert.NotNull(diagnostic);
        Assert.Equal(CSharpDiagnosticDescriptors.s_propertyCantBeSetToValueWithReason, diagnostic!.Descriptor);
        Assert.Equal(DiagnosticIDs.PropertyCantBeSetToValue, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(Location.None, diagnostic.Location);

        string reason = Assert.ThrowsAny<ArgumentException>(() => ProjectFileReader.FontConverter.ConvertFrom(font)).Message;
        Assert.Equal(
            $"ArgumentException: Project property '{PropertyNameCSharp.DefaultFont}' cannot be set to '{font}'. Reason: {reason}.",
            diagnostic.GetMessage(CultureInfo.InvariantCulture));
        _output.WriteLine(diagnostic.ToString());
    }

    private static string FontExpression(string fontFamilyName, string size, int style, int unit)
        => $"new global::System.Drawing.Font(new global::System.Drawing.FontFamily(\"{fontFamilyName}\"), {size}f, " +
           $"(global::System.Drawing.FontStyle){style}, (global::System.Drawing.GraphicsUnit){unit})";

    public static TheoryData<string, string> TestConvertFormData()
        => new()
        {
            { "Courier New", FontExpression("Courier New", "9", (int)FontStyle.Regular, (int)GraphicsUnit.Point) },
            { $"Arial{s_separator} 11px", FontExpression("Arial", "11", (int)FontStyle.Regular, (int)GraphicsUnit.Pixel) },
            { $"Courier New{s_separator} style=Bold", FontExpression("Courier New", "9", (int)FontStyle.Bold, (int)GraphicsUnit.Point) },
            { $"Courier New{s_separator} 11 px{s_separator} style=Regular, Italic", FontExpression("Courier New", "11", (int)FontStyle.Italic, (int)GraphicsUnit.Pixel) },
            { $"arIAL{s_separator} 10{s_separator} style=bold", FontExpression("arIAL", "10", (int)FontStyle.Bold, (int)GraphicsUnit.Point) },
            { $"Arial{s_separator}", FontExpression("Arial", "9", (int)FontStyle.Regular, (int)GraphicsUnit.Point) },
            {
                $"{s_separator} 10{s_separator} style=bold",
                "new global::System.Drawing.Font(global::System.Windows.Forms.Control.DefaultFont.FontFamily, 10f, " +
                "(global::System.Drawing.FontStyle)1, (global::System.Drawing.GraphicsUnit)3)"
            },

            // NOTE: in .NET runtime these tests will result in FontName='', but the implementation relies on GDI+, which we don't have...
            { $"11px{s_separator} Style=Bold", FontExpression("11px", "9", (int)FontStyle.Bold, (int)GraphicsUnit.Point) },
            { $"11px", FontExpression("11px", "9", (int)FontStyle.Regular, (int)GraphicsUnit.Point) },
            { $"Style=Bold", FontExpression("StyleBold", "9", (int)FontStyle.Regular, (int)GraphicsUnit.Point) },

            // Every supported unit abbreviation maps to its GraphicsUnit, and fractional sizes keep their invariant text.
            { $"Segoe UI{s_separator} 8.25pt", FontExpression("Segoe UI", "8.25", (int)FontStyle.Regular, (int)GraphicsUnit.Point) },
            { $"Segoe UI{s_separator} 1.5in", FontExpression("Segoe UI", "1.5", (int)FontStyle.Regular, (int)GraphicsUnit.Inch) },
            { $"Segoe UI{s_separator} 12doc", FontExpression("Segoe UI", "12", (int)FontStyle.Regular, (int)GraphicsUnit.Document) },
            { $"Segoe UI{s_separator} 3.5mm", FontExpression("Segoe UI", "3.5", (int)FontStyle.Regular, (int)GraphicsUnit.Millimeter) },
            { $"Segoe UI{s_separator} 10world", FontExpression("Segoe UI", "10", (int)FontStyle.Regular, (int)GraphicsUnit.World) },
            {
                $"Segoe UI{s_separator} 10 px{s_separator} style=Bold{s_separator} Italic{s_separator} Underline{s_separator} Strikeout",
                FontExpression("Segoe UI", "10", (int)(FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout), (int)GraphicsUnit.Pixel)
            },

            // Quotes, backslashes and other punctuation are stripped from the name so it stays a valid generated string literal.
            { $"Font \"Quoted\" Name{s_separator} 10", FontExpression("Font Quoted Name", "10", (int)FontStyle.Regular, (int)GraphicsUnit.Point) },
            { $"C:\\Fonts\\Arial{{0}}{s_separator} 10", FontExpression("CFontsArial0", "10", (int)FontStyle.Regular, (int)GraphicsUnit.Point) },

            // Letters from any script and underscores are preserved.
            { $"\u30E1\u30A4\u30EA\u30AA{s_separator} 10", FontExpression("\u30E1\u30A4\u30EA\u30AA", "10", (int)FontStyle.Regular, (int)GraphicsUnit.Point) },
            { $"Segoe_UI{s_separator} 10", FontExpression("Segoe_UI", "10", (int)FontStyle.Regular, (int)GraphicsUnit.Point) },
        };

    // A valid font descriptor must parse without a diagnostic and produce the exact Font construction expression that the
    // generator emits, including the sanitized family name and invariant numeric text.
    [Theory]
    [MemberData(nameof(TestConvertFormData))]
    public void ProjectFileReader_TryReadFont_value_valid(string font, string expectedExpression)
    {
        Dictionary<string, string> properties = new()
        {
            { $"build_property.{PropertyNameCSharp.DefaultFont}", font }
        };
        CompilerAnalyzerConfigOptions configOptions = new(properties.ToImmutableDictionary());
        CompilerAnalyzerConfigOptionsProvider provider = new(ImmutableDictionary<object, AnalyzerConfigOptions>.Empty, configOptions);

        bool result = TryReadFont(provider, out FontDescriptor? returnedValue, out Diagnostic? diagnostic);

        Assert.True(result);
        Assert.Null(diagnostic);
        Assert.NotNull(returnedValue);
        Assert.Equal(expectedExpression, returnedValue.ToString());
    }

    // An empty or whitespace-only property means "use the default font", so nothing is parsed or reported.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ProjectFileReader_TryReadFont_value_empty(string font)
    {
        Dictionary<string, string> properties = new()
        {
            { $"build_property.{PropertyNameCSharp.DefaultFont}", font }
        };
        CompilerAnalyzerConfigOptions configOptions = new(properties.ToImmutableDictionary());
        CompilerAnalyzerConfigOptionsProvider provider = new(ImmutableDictionary<object, AnalyzerConfigOptions>.Empty, configOptions);

        bool result = TryReadFont(provider, out FontDescriptor? returnedValue, out Diagnostic? diagnostic);

        Assert.True(result);
        Assert.Null(returnedValue);
        Assert.Null(diagnostic);
    }

    // Fractional sizes are parsed and emitted with the invariant culture, whatever the build machine culture is.
    [Theory]
    [InlineData("ar-SA")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    public void ProjectFileReader_TryReadFont_fractional_size_is_culture_invariant(string cultureName)
    {
        Dictionary<string, string> properties = new()
        {
            { $"build_property.{PropertyNameCSharp.DefaultFont}", $"Microsoft Sans Serif{s_separator} 8.25pt" }
        };
        CompilerAnalyzerConfigOptions configOptions = new(properties.ToImmutableDictionary());
        CompilerAnalyzerConfigOptionsProvider provider = new(ImmutableDictionary<object, AnalyzerConfigOptions>.Empty, configOptions);

        using (new ThreadCultureChange(cultureName))
        {
            bool result = TryReadFont(provider, out FontDescriptor? returnedValue, out Diagnostic? diagnostic);

            Assert.True(result);
            Assert.Null(diagnostic);
            Assert.NotNull(returnedValue);
            Assert.Equal(
                FontExpression("Microsoft Sans Serif", "8.25", (int)FontStyle.Regular, (int)GraphicsUnit.Point),
                returnedValue.ToString());
        }
    }

    [Theory]
    [InlineData("@")]
    [InlineData("yes")]
    [InlineData("no")]
    [InlineData("System")]
    [InlineData("10")]
    [InlineData("-1")]
    public void ProjectFileReader_TryReadHighDpiMode_value_invalid(string value)
    {
        Dictionary<string, string> properties = new()
        {
            { $"build_property.{PropertyNameCSharp.HighDpiMode}", value }
        };
        CompilerAnalyzerConfigOptions configOptions = new(properties.ToImmutableDictionary());
        CompilerAnalyzerConfigOptionsProvider provider = new(ImmutableDictionary<object, AnalyzerConfigOptions>.Empty, configOptions);

        bool result = TryReadHighDpiMode(provider, out HighDpiMode returnedValue, out Diagnostic? diagnostic);

        Assert.False(result);
        Assert.Equal(PropertyDefaultValue.DpiMode, returnedValue);
        Assert.NotNull(diagnostic);
        Assert.Equal(CSharpDiagnosticDescriptors.s_propertyCantBeSetToValue, diagnostic!.Descriptor);
        _output.WriteLine(diagnostic.ToString());
    }

    [Theory]
    [EnumData<HighDpiMode>]
    public void ProjectFileReader_TryReadHighDpiMode_value_valid(HighDpiMode value)
    {
        Dictionary<string, string> properties = new()
        {
            { $"build_property.{PropertyNameCSharp.HighDpiMode}", value.ToString() }
        };
        CompilerAnalyzerConfigOptions configOptions = new(properties.ToImmutableDictionary());
        CompilerAnalyzerConfigOptionsProvider provider = new(ImmutableDictionary<object, AnalyzerConfigOptions>.Empty, configOptions);

        bool result = TryReadHighDpiMode(provider, out HighDpiMode returnedValue, out Diagnostic? diagnostic);

        Assert.True(result);
        Assert.Equal(value, returnedValue);
        Assert.Null(diagnostic);
    }

    [Theory]
    [EnumData<HighDpiMode>]
    public void ProjectFileReader_TryReadHighDpiMode_value_asint_valid(HighDpiMode value)
    {
        Dictionary<string, string> properties = new()
        {
            { $"build_property.{PropertyNameCSharp.HighDpiMode}", ((int)value).ToString() }
        };
        CompilerAnalyzerConfigOptions configOptions = new(properties.ToImmutableDictionary());
        CompilerAnalyzerConfigOptionsProvider provider = new(ImmutableDictionary<object, AnalyzerConfigOptions>.Empty, configOptions);

        bool result = TryReadHighDpiMode(provider, out HighDpiMode returnedValue, out Diagnostic? diagnostic);

        Assert.True(result);
        Assert.Equal(value, returnedValue);
        Assert.Null(diagnostic);
    }
}
