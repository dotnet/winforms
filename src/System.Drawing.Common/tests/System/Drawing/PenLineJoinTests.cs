// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace System.Drawing.Tests;

/// <summary>
///  Tests the line join values consumed by pens.
/// </summary>
public class PenLineJoinTests
{
    // The enum has exactly these names and is not a flags enum.
    [Fact]
    public void LineJoin_Names_AreNotFlags()
    {
        Assert.Equal(["Miter", "Bevel", "Round", "MiterClipped"], Enum.GetNames<LineJoin>());
        Assert.False(Attribute.IsDefined(typeof(LineJoin), typeof(FlagsAttribute)));
    }

    // Each named join has a stable numeric value, and a numeric assignment survives cloning.
    [Theory]
    [InlineData(LineJoin.Miter, 0)]
    [InlineData(LineJoin.Bevel, 1)]
    [InlineData(LineJoin.Round, 2)]
    [InlineData(LineJoin.MiterClipped, 3)]
    public void LineJoin_NumericValue_SurvivesPenClone(LineJoin join, int numericValue)
    {
        Assert.Equal(numericValue, (int)join);

        using Pen pen = new(Color.Red) { LineJoin = join == LineJoin.Bevel ? LineJoin.Round : LineJoin.Bevel };
        pen.LineJoin = (LineJoin)numericValue;
        using Pen clone = Assert.IsType<Pen>(pen.Clone());
        Assert.Equal(join, pen.LineJoin);
        Assert.Equal(join, clone.LineJoin);
    }

    // Out-of-range joins are rejected without changing the existing join.
    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void LineJoin_InvalidValue_ThrowsAndPreservesPreviousValue(int value)
    {
        using Pen pen = new(Color.Red) { LineJoin = LineJoin.Round };

        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => pen.LineJoin = (LineJoin)value);
        Assert.Equal(LineJoin.Round, pen.LineJoin);
    }
}
