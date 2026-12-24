// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;

namespace System.Windows.Forms.Tests;

public class SelectionRangeTests
{
    [Fact]
    public void SelectionRange_Ctor_Default()
    {
        // An unset range spans the whole supported calendar using date-only bounds.
        SelectionRange range = new();

        Assert.Equal(DateTime.MinValue, range.Start);
        Assert.Equal(DateTime.MaxValue.Date, range.End);
        Assert.Equal(TimeSpan.Zero, range.End.TimeOfDay);
    }

    public static IEnumerable<TheoryDataRow<DateTime, DateTime, DateTime, DateTime>> Ctor_DateTime_DateTime_TestData()
    {
        yield return new(new DateTime(2022, 1, 1), new DateTime(2022, 12, 31), new DateTime(2022, 1, 1), new DateTime(2022, 12, 31));
        yield return new(new DateTime(2022, 12, 31), new DateTime(2022, 1, 1), new DateTime(2022, 1, 1), new DateTime(2022, 12, 31));
        yield return new(new DateTime(2022, 6, 15), new DateTime(2022, 6, 15), new DateTime(2022, 6, 15), new DateTime(2022, 6, 15));
        yield return new(new DateTime(2022, 1, 1, 13, 45, 0), new DateTime(2022, 1, 2, 8, 0, 0), new DateTime(2022, 1, 1), new DateTime(2022, 1, 2));
        yield return new(new DateTime(2022, 1, 1, 23, 0, 0), new DateTime(2022, 1, 1, 1, 0, 0), new DateTime(2022, 1, 1), new DateTime(2022, 1, 1));
        yield return new(DateTime.MaxValue, DateTime.MinValue, DateTime.MinValue, DateTime.MaxValue.Date);
    }

    [Theory]
    [MemberData(nameof(Ctor_DateTime_DateTime_TestData))]
    public void SelectionRange_Ctor_DateTime_DateTime(DateTime lower, DateTime upper, DateTime expectedStart, DateTime expectedEnd)
    {
        // The two-date constructor never rejects its input: reversed bounds are swapped
        // (the native calendar can report unordered ranges) and any time of day is dropped.
        SelectionRange range = new(lower, upper);

        Assert.Equal(expectedStart, range.Start);
        Assert.Equal(expectedEnd, range.End);
    }

    [Fact]
    public void SelectionRange_Ctor_SelectionRange_CopiesBoundsIndependently()
    {
        // The copy constructor snapshots both bounds exactly, including the unset full-calendar range and a
        // range inverted through the setters (it does not reorder like the two-date constructor), and later
        // changes to either instance do not affect the other.
        SelectionRange defaultCopy = new(new SelectionRange());
        Assert.Equal(DateTime.MinValue, defaultCopy.Start);
        Assert.Equal(DateTime.MaxValue.Date, defaultCopy.End);

        SelectionRange inverted = new() { Start = new DateTime(2022, 12, 31), End = new DateTime(2022, 1, 1) };
        SelectionRange invertedCopy = new(inverted);
        Assert.Equal(new DateTime(2022, 12, 31), invertedCopy.Start);
        Assert.Equal(new DateTime(2022, 1, 1), invertedCopy.End);

        SelectionRange original = new(new DateTime(2022, 1, 1), new DateTime(2022, 12, 31));
        SelectionRange copy = new(original);
        Assert.Equal(original.Start, copy.Start);
        Assert.Equal(original.End, copy.End);

        copy.Start = new DateTime(2023, 1, 1);
        original.End = new DateTime(2024, 1, 1);

        Assert.Equal(new DateTime(2022, 1, 1), original.Start);
        Assert.Equal(new DateTime(2022, 12, 31), copy.End);
    }

    [Fact]
    public void SelectionRange_StartEnd_Set_DropsTimeWithoutReordering()
    {
        // Unlike the two-date constructor, the property setters only remove the time of day.
        // They do not validate or swap the bounds, so a start after the end is kept as assigned.
        SelectionRange range = new(new DateTime(2022, 1, 1), new DateTime(2022, 1, 31))
        {
            Start = new DateTime(2022, 3, 1, 10, 30, 0),
            End = new DateTime(2022, 2, 1, 23, 59, 59)
        };

        Assert.Equal(new DateTime(2022, 3, 1), range.Start);
        Assert.Equal(new DateTime(2022, 2, 1), range.End);
    }

    [Fact]
    public void SelectionRange_ToString_FormatsBothBoundsWithCurrentCulture()
    {
        // ToString reports both bounds using the current culture's date and time patterns, so the
        // thread culture is pinned to custom patterns for an exact, machine-independent comparison.
        CultureInfo culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortDatePattern = "yyyy-MM-dd";
        culture.DateTimeFormat.LongTimePattern = "HH:mm";
        using ThreadCultureChange cultureChange = new(culture);

        Assert.Equal("SelectionRange: Start: 2022-01-02 00:00, End: 2022-12-31 00:00", new SelectionRange(new DateTime(2022, 12, 31), new DateTime(2022, 1, 2, 9, 15, 0)).ToString());
        Assert.Equal("SelectionRange: Start: 0001-01-01 00:00, End: 9999-12-31 00:00", new SelectionRange().ToString());
    }
}
