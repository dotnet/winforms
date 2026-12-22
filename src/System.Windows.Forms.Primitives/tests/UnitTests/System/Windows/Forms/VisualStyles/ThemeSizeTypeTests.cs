// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.VisualStyles;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the numeric contract for themed part size queries.
/// </summary>
public class ThemeSizeTypeTests
{
    [Theory]
    [InlineData(ThemeSizeType.Minimum, 0)]
    [InlineData(ThemeSizeType.True, 1)]
    [InlineData(ThemeSizeType.Draw, 2)]
    public static void ThemeSizeType_MatchesShippedValue(ThemeSizeType sizeType, int expected)
    {
        // The renderer passes these numeric query values directly to Windows.
        Assert.Equal(expected, (int)sizeType);
    }
}
