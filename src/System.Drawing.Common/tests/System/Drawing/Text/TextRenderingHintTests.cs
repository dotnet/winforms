// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Text.Tests;

/// <summary>
///  Tests the public declaration of <see cref="TextRenderingHint"/>.
/// </summary>
public class TextRenderingHintTests
{
    // Each named rendering mode keeps its published name and numeric value.
    [Theory]
    [InlineData(TextRenderingHint.SystemDefault, "SystemDefault", 0)]
    [InlineData(TextRenderingHint.SingleBitPerPixelGridFit, "SingleBitPerPixelGridFit", 1)]
    [InlineData(TextRenderingHint.SingleBitPerPixel, "SingleBitPerPixel", 2)]
    [InlineData(TextRenderingHint.AntiAliasGridFit, "AntiAliasGridFit", 3)]
    [InlineData(TextRenderingHint.AntiAlias, "AntiAlias", 4)]
    [InlineData(TextRenderingHint.ClearTypeGridFit, "ClearTypeGridFit", 5)]
    public void NamedValue_MatchesPublishedContract(TextRenderingHint hint, string expectedName, int expectedValue)
    {
        Assert.Equal(expectedName, Enum.GetName(hint));
        Assert.Equal(expectedValue, (int)hint);
    }

    // The six distinct modes form a public int-backed enum with no extra names or flags semantics.
    [Fact]
    public void Declaration_HasExpectedShape()
    {
        Type enumType = typeof(TextRenderingHint);

        Assert.True(enumType.IsPublic);
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(enumType));
        Assert.False(enumType.IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(6, Enum.GetNames<TextRenderingHint>().Length);
    }
}
