// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using Xunit;
using static System.Windows.Forms.Analyzers.ApplicationConfig;
using DrawingGraphicsUnit = System.Drawing.GraphicsUnit;

namespace System.Windows.Forms.Analyzers.Tests;

// Copied from https://github.com/dotnet/runtime/blob/00ee1c18715723e62484c9bc8a14f517455fc3b3/src/libraries/System.Drawing.Common/tests/System/Drawing/FontConverterTests.cs#L203
public class GraphicsUnitTests
{
    [Fact]
    public void GetStandardValuesTest()
    {
        var values = Enum.GetValues<GraphicsUnit>();
        Assert.Equal(7, values.Length); // The values of Graphics unit: World, Display, Pixel, Point, Inch, Document, Millimeter.
    }

    [Theory]
    [InlineData("Display", GraphicsUnit.Display)]
    [InlineData("Document", GraphicsUnit.Document)]
    [InlineData("Inch", GraphicsUnit.Inch)]
    [InlineData("Millimeter", GraphicsUnit.Millimeter)]
    [InlineData("Pixel", GraphicsUnit.Pixel)]
    [InlineData("Point", GraphicsUnit.Point)]
    [InlineData("World", GraphicsUnit.World)]
    internal void CanConvertFrom(string input, GraphicsUnit expected)
    {
        GraphicsUnit value = Enum.Parse<GraphicsUnit>(input);
        Assert.Equal(expected, value);
    }

    // The generator keeps its own copy of GraphicsUnit; it must stay a non-flags enum with the runtime names and values.
    [Fact]
    public void Members_match_runtime_GraphicsUnit()
    {
        Assert.Equal(Enum.GetNames<DrawingGraphicsUnit>(), Enum.GetNames<GraphicsUnit>());
        Assert.Equal(
            Enum.GetValues<DrawingGraphicsUnit>().Select(value => (int)value),
            Enum.GetValues<GraphicsUnit>().Select(value => (int)value));
        Assert.Equal(Enum.GetUnderlyingType(typeof(DrawingGraphicsUnit)), Enum.GetUnderlyingType(typeof(GraphicsUnit)));
        Assert.Null(typeof(DrawingGraphicsUnit).GetCustomAttribute<FlagsAttribute>());
        Assert.Null(typeof(GraphicsUnit).GetCustomAttribute<FlagsAttribute>());
    }

    // Each unit must format and emit a value that the runtime reads back as the same GraphicsUnit.
    [Theory]
    [InlineData(GraphicsUnit.World, DrawingGraphicsUnit.World)]
    [InlineData(GraphicsUnit.Display, DrawingGraphicsUnit.Display)]
    [InlineData(GraphicsUnit.Pixel, DrawingGraphicsUnit.Pixel)]
    [InlineData(GraphicsUnit.Point, DrawingGraphicsUnit.Point)]
    [InlineData(GraphicsUnit.Inch, DrawingGraphicsUnit.Inch)]
    [InlineData(GraphicsUnit.Document, DrawingGraphicsUnit.Document)]
    [InlineData(GraphicsUnit.Millimeter, DrawingGraphicsUnit.Millimeter)]
    internal void Unit_maps_to_runtime_GraphicsUnit(GraphicsUnit unit, DrawingGraphicsUnit expected)
    {
        Assert.Equal((int)expected, (int)unit);
        Assert.Equal(expected.ToString(), unit.ToString());
        Assert.Equal(expected, Enum.Parse<DrawingGraphicsUnit>(unit.ToString()));

        FontDescriptor descriptor = new("Arial", 10f, FontStyle.Regular, unit);

        Assert.Equal(
            "new global::System.Drawing.Font(new global::System.Drawing.FontFamily(\"Arial\"), 10f, "
                + $"(global::System.Drawing.FontStyle)0, (global::System.Drawing.GraphicsUnit){(int)expected})",
            descriptor.ToString());
    }

    // The helper is a private generator implementation type, not an extra public System.Drawing API.
    [Fact]
    public void GraphicsUnit_is_generator_implementation_type()
    {
        Type helper = typeof(GraphicsUnit);

        Assert.NotEqual(typeof(DrawingGraphicsUnit), helper);
        Assert.Equal(typeof(ApplicationConfig), helper.DeclaringType);
        Assert.Equal("System.Windows.Forms.Analyzers", helper.Namespace);
        Assert.False(helper.IsVisible);
        Assert.DoesNotContain(helper.Assembly.GetExportedTypes(), type => type.Name == nameof(GraphicsUnit));
    }
}
