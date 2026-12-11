// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies metadata and aggregate contracts of retained compatibility enums.
/// </summary>
public class CompatibilityEnumTests
{
    [Theory]
    [InlineData(typeof(LinkState))]
    [InlineData(typeof(RichTextBoxWordPunctuations))]
    [InlineData(typeof(SecurityIDType))]
    [InlineData(typeof(StructFormat))]
    public void CompatibilityEnum_Metadata(Type enumType)
    {
        // Retained enums remain public Int32 enums, not Flags enums even when their values can be combined.
        enumType.IsPublic.Should().BeTrue();
        enumType.IsEnum.Should().BeTrue();
        Enum.GetUnderlyingType(enumType).Should().Be(typeof(int));
        enumType.IsDefined(typeof(FlagsAttribute), inherit: false).Should().BeFalse();
    }

    [Fact]
    public void RichTextBoxWordPunctuations_All_CombinesPunctuationTables()
    {
        // The aggregate includes every punctuation table without introducing additional bits.
        RichTextBoxWordPunctuations.All.Should().Be(
            RichTextBoxWordPunctuations.Level1
            | RichTextBoxWordPunctuations.Level2
            | RichTextBoxWordPunctuations.Custom);
    }
}
