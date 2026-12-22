// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

/// <summary>
///  Tests the public <see cref="QualityMode"/> declaration.
/// </summary>
public class QualityModeTests
{
    [Theory]
    [InlineData(QualityMode.Invalid, -1)]
    [InlineData(QualityMode.Default, 0)]
    [InlineData(QualityMode.Low, 1)]
    [InlineData(QualityMode.High, 2)]
    public void QualityMode_Values_HaveExpectedNumbers(QualityMode mode, int expected)
    {
        // Each named quality mode has a stable numeric value.
        Assert.Equal(expected, (int)mode);
    }

    [Fact]
    public void QualityMode_Declaration_HasExpectedShape()
    {
        // Quality modes are four named Int32 choices, not combinable flags.
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(QualityMode)));
        Assert.False(typeof(QualityMode).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(["Default", "High", "Invalid", "Low"], Enum.GetNames<QualityMode>().Order(StringComparer.Ordinal));
    }
}
