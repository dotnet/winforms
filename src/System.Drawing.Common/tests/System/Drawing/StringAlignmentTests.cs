// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Drawing.Tests;

/// <summary>
///  Tests the StringAlignment enum contract and its validation by StringFormat.
/// </summary>
public class StringAlignmentTests
{
    // Each named value retains its independent public numeric assignment.
    [Theory]
    [InlineData(StringAlignment.Near, "Near", 0)]
    [InlineData(StringAlignment.Center, "Center", 1)]
    [InlineData(StringAlignment.Far, "Far", 2)]
    public void NamedValue_HasExpectedNameAndNumber(StringAlignment alignment, string name, int number)
    {
        Assert.Equal(name, Enum.GetName(alignment));
        Assert.Equal(number, (int)alignment);
    }

    // The enum has exactly three names, no aliases and no flags semantics.
    [Fact]
    public void Enum_HasExpectedShape()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(StringAlignment)));
        Assert.False(Attribute.IsDefined(typeof(StringAlignment), typeof(FlagsAttribute)));
        Assert.Equal(new[] { "Near", "Center", "Far" }, Enum.GetNames<StringAlignment>());
        Assert.Equal(new[] { 0, 1, 2 }, Array.ConvertAll(Enum.GetValues<StringAlignment>(), value => (int)value));
    }

    // Changing either alignment leaves the other alignment unchanged.
    [Fact]
    public void StringFormat_Alignments_AreIndependent()
    {
        using StringFormat format = new() { Alignment = StringAlignment.Far };

        format.LineAlignment = StringAlignment.Center;
        Assert.Equal(StringAlignment.Far, format.Alignment);

        format.Alignment = StringAlignment.Near;
        Assert.Equal(StringAlignment.Center, format.LineAlignment);
    }

    // Invalid assignments are rejected precisely without changing either alignment.
    [Theory]
    [InlineData(false, -1)]
    [InlineData(false, 3)]
    [InlineData(false, int.MinValue)]
    [InlineData(false, int.MaxValue)]
    [InlineData(true, -1)]
    [InlineData(true, 3)]
    [InlineData(true, int.MinValue)]
    [InlineData(true, int.MaxValue)]
    public void StringFormat_InvalidAlignment_ThrowsAndPreservesState(bool lineAlignment, int value)
    {
        using StringFormat format = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far };

        Assert.Throws<InvalidEnumArgumentException>("value", () =>
        {
            if (lineAlignment)
            {
                format.LineAlignment = (StringAlignment)value;
            }
            else
            {
                format.Alignment = (StringAlignment)value;
            }
        });

        Assert.Equal(StringAlignment.Center, format.Alignment);
        Assert.Equal(StringAlignment.Far, format.LineAlignment);
    }

    // Range validation precedes native access even after the format is disposed.
    [Theory]
    [InlineData(false, -1)]
    [InlineData(false, 3)]
    [InlineData(true, -1)]
    [InlineData(true, 3)]
    public void StringFormat_InvalidAlignmentAfterDispose_ThrowsInvalidEnumArgument(bool lineAlignment, int value)
    {
        StringFormat format = new();
        format.Dispose();

        Assert.Throws<InvalidEnumArgumentException>("value", () =>
        {
            if (lineAlignment)
            {
                format.LineAlignment = (StringAlignment)value;
            }
            else
            {
                format.Alignment = (StringAlignment)value;
            }
        });
    }
}
