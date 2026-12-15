// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

public class StringDigitSubstituteTests
{
    [Theory]
    [InlineData(StringDigitSubstitute.User, 0)]
    [InlineData(StringDigitSubstitute.None, 1)]
    [InlineData(StringDigitSubstitute.National, 2)]
    [InlineData(StringDigitSubstitute.Traditional, 3)]
    public void Values_HaveExpectedNumericAssignments(StringDigitSubstitute value, int expected)
    {
        // Each documented substitution mode retains its public numeric value.
        Assert.Equal(expected, (int)value);
    }

    [Fact]
    public void Values_HaveNoAliasesOrFlagsAttribute()
    {
        // The enum contains exactly the documented names and is not a flags enum.
        Assert.Equal(
            ["User", "None", "National", "Traditional"],
            Enum.GetNames<StringDigitSubstitute>());
        Assert.False(Attribute.IsDefined(typeof(StringDigitSubstitute), typeof(FlagsAttribute)));
    }
}
