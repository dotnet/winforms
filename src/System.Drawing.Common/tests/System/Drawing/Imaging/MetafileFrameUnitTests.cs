// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the numeric identity of metafile frame units.
/// </summary>
public class MetafileFrameUnitTests
{
    // Each named unit retains its independently specified numeric value.
    [Theory]
    [InlineData(MetafileFrameUnit.Pixel, 2)]
    [InlineData(MetafileFrameUnit.Point, 3)]
    [InlineData(MetafileFrameUnit.Inch, 4)]
    [InlineData(MetafileFrameUnit.Document, 5)]
    [InlineData(MetafileFrameUnit.Millimeter, 6)]
    [InlineData(MetafileFrameUnit.GdiCompatible, 7)]
    public void Values_MatchNumericAssignments(MetafileFrameUnit unit, int expected)
    {
        Assert.Equal(expected, (int)unit);
    }

    // Shared frame and graphics units retain the same enum assignments.
    [Theory]
    [InlineData(MetafileFrameUnit.Pixel, GraphicsUnit.Pixel)]
    [InlineData(MetafileFrameUnit.Point, GraphicsUnit.Point)]
    [InlineData(MetafileFrameUnit.Inch, GraphicsUnit.Inch)]
    [InlineData(MetafileFrameUnit.Document, GraphicsUnit.Document)]
    [InlineData(MetafileFrameUnit.Millimeter, GraphicsUnit.Millimeter)]
    public void Values_MatchGraphicsUnitAssignments(MetafileFrameUnit unit, GraphicsUnit graphicsUnit)
    {
        Assert.Equal((int)graphicsUnit, (int)unit);
    }
}
