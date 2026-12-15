// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

/// <summary>
///  Tests the public values used to select GDI+ clipping operations.
/// </summary>
public class CombineModeTests
{
    // Each named mode must retain the number passed to GDI+.
    [Theory]
    [InlineData(CombineMode.Replace, 0)]
    [InlineData(CombineMode.Intersect, 1)]
    [InlineData(CombineMode.Union, 2)]
    [InlineData(CombineMode.Xor, 3)]
    [InlineData(CombineMode.Exclude, 4)]
    [InlineData(CombineMode.Complement, 5)]
    public void CombineMode_Value_MatchesGdiPlus(CombineMode mode, int expected)
    {
        Assert.Equal(expected, (int)mode);
    }

    // The enum exposes only these six operation names, without aliases or flag combinations.
    [Fact]
    public void CombineMode_DeclaresOnlyStandaloneOperations()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(CombineMode)));
        Assert.Equal(
            ["Replace", "Intersect", "Union", "Xor", "Exclude", "Complement"],
            Enum.GetNames<CombineMode>());
        Assert.False(typeof(CombineMode).IsDefined(typeof(FlagsAttribute), inherit: false));
    }
}
