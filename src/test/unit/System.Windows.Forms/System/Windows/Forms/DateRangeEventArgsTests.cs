// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class DateRangeEventArgsTests
{
    public static IEnumerable<TheoryDataRow<DateTime, DateTime>> Ctor_DateTime_DateTime_TestData()
    {
        yield return new(DateTime.MinValue, DateTime.MinValue);
        yield return new(new DateTime(10), new DateTime(0));
    }

    [Theory]
    [MemberData(nameof(Ctor_DateTime_DateTime_TestData))]
    public void Ctor_DateTime_DateTime(DateTime start, DateTime end)
    {
        DateRangeEventArgs e = new(start, end);
        Assert.Equal(start, e.Start);
        Assert.Equal(end, e.End);
    }
}
