// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class FlushIntentionTests
{
    [Fact]
    public void FlushIntention_Declaration_HasExactlyFlushAndSync()
    {
        // FlushIntention is a plain int enumeration (not a set of flags) whose only named members are
        // Flush and Sync, in ascending value order, with no aliases sharing a value.
        Type type = typeof(FlushIntention);
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(type));
        Assert.False(type.IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(["Flush", "Sync"], Enum.GetNames<FlushIntention>());
        Assert.Equal([FlushIntention.Flush, FlushIntention.Sync], Enum.GetValues<FlushIntention>());
    }

    [Theory]
    [InlineData(FlushIntention.Flush, 0, "Flush")]
    [InlineData(FlushIntention.Sync, 1, "Sync")]
    public void FlushIntention_Value_MatchesGdiPlusFlushIntention(FlushIntention intention, int expectedValue, string expectedName)
    {
        // Each member keeps the numeric value of the native GDI+ FlushIntention it is passed through as,
        // and formats as its own name.
        Assert.Equal(expectedValue, (int)intention);
        Assert.Equal(expectedName, intention.ToString());
        Assert.True(Enum.IsDefined(intention));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void FlushIntention_UndefinedValue_IsNotDefinedAndFormatsAsNumber(int value)
    {
        // Values outside the declared members are not defined and format as their numeric value rather
        // than as a member name (formatted the same way as the underlying int in the current culture).
        FlushIntention intention = (FlushIntention)value;
        Assert.False(Enum.IsDefined(intention));
        Assert.Equal(value.ToString(), intention.ToString());
    }
}
