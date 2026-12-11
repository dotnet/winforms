// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Globalization;

namespace System.Windows.Forms.Tests;

public class MonthCalendar_SelectionRangeConverterTests
{
    private readonly SelectionRange _range = new(new DateTime(2022, 1, 1), new DateTime(2022, 12, 31));

    private readonly SelectionRangeConverter _converter;

    public MonthCalendar_SelectionRangeConverterTests()
    {
        _converter = new SelectionRangeConverter();
    }

    private static IDictionary CreatePropertyValues(object start, object end) => new Dictionary<string, object>
    {
        { "Start", start },
        { "End", end }
    };

    [WinFormsTheory]
    [InlineData(typeof(string), true)]
    [InlineData(typeof(DateTime), true)]
    [InlineData(typeof(int), false)]
    public void CanConvertFrom_ReturnsExpected(Type type, bool expected)
    {
        _converter.CanConvertFrom(null, type).Should().Be(expected);
    }

    [WinFormsTheory]
    [InlineData(typeof(InstanceDescriptor), true)]
    [InlineData(typeof(DateTime), true)]
    [InlineData(typeof(int), false)]
    public void CanConvertTo_ReturnsExpected(Type type, bool expected)
    {
        _converter.CanConvertTo(null, type).Should().Be(expected);
    }

    [WinFormsTheory]
    [InlineData("2022-01-01, 2022-12-31", "2022-01-01", "2022-12-31")]
    [InlineData("2022-01-01", "2022-01-01", "2022-01-01")]
    public void ConvertFromString_ReturnsCorrectSelectionRange(string value, string expectedStart, string expectedEnd)
    {
        if (!value.Contains(','))
        {
            // If not, append a comma and the same date to make it a range
            value += $", {value}";
        }

        SelectionRange range = (SelectionRange)_converter.ConvertFrom(null, CultureInfo.InvariantCulture, value);

        range.Start.Should().Be(DateTime.Parse(expectedStart));
        range.End.Should().Be(DateTime.Parse(expectedEnd));
    }

    [WinFormsFact]
    public void ConvertFromDateTime_ReturnsSelectionRangeWithSameStartAndEnd()
    {
        DateTime value = new(2022, 1, 1);
        SelectionRange range = (SelectionRange)_converter.ConvertFrom(null, CultureInfo.InvariantCulture, value);

        range.Start.Should().Be(value);
        range.End.Should().Be(value);
    }

    [WinFormsFact]
    public void ConvertFromInvalidString_ThrowsArgumentException()
    {
        string value = "invalid";
        Action act = () => _converter.ConvertFrom(null, CultureInfo.InvariantCulture, value);

        act.Should().Throw<ArgumentException>();
    }

    private static CultureInfo CreateSemicolonListSeparatorCulture()
    {
        CultureInfo culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.TextInfo.ListSeparator = ";";
        return culture;
    }

    public static IEnumerable<TheoryDataRow<DateTime, DateTime, string, string>> ConvertToString_RoundTrip_TestData()
    {
        yield return new(new DateTime(2022, 1, 1), new DateTime(2022, 12, 31), "2022-01-01, 2022-12-31", "01/01/2022; 12/31/2022");
        yield return new(new DateTime(2022, 6, 15), new DateTime(2022, 6, 15), "2022-06-15, 2022-06-15", "06/15/2022; 06/15/2022");
        yield return new(DateTime.MinValue, DateTime.MaxValue.Date, ", 9999-12-31", "; 12/31/9999");
    }

    [WinFormsTheory]
    [MemberData(nameof(ConvertToString_RoundTrip_TestData))]
    public void ConvertToString_RoundTripsWithCultureListSeparator(DateTime start, DateTime end, string invariantText, string semicolonText)
    {
        // The string form joins Start and End with the supplied culture's list separator and formats each
        // date for that culture; parsing the text with the same culture rebuilds the same bounds. For an unset
        // full-calendar range, the minimum start date is written as empty text and still parses back to the minimum.
        foreach ((CultureInfo culture, string expectedText) in new[] { (CultureInfo.InvariantCulture, invariantText), (CreateSemicolonListSeparatorCulture(), semicolonText) })
        {
            string text = _converter.ConvertTo(null, culture, new SelectionRange(start, end), typeof(string)).Should().BeOfType<string>().Subject;
            text.Should().Be(expectedText);

            SelectionRange result = _converter.ConvertFrom(null, culture, text).Should().BeOfType<SelectionRange>().Subject;
            result.Start.Should().Be(start);
            result.End.Should().Be(end);
        }
    }

    [WinFormsFact]
    public void ConvertFromString_ReversedDates_ReturnsNormalizedRange()
    {
        // Text listing the later date first is accepted and ordered like the two-date constructor, not rejected.
        SelectionRange range = (SelectionRange)_converter.ConvertFrom(null, CultureInfo.InvariantCulture, "2022-12-31, 2022-01-01");

        range.Start.Should().Be(new DateTime(2022, 1, 1));
        range.End.Should().Be(new DateTime(2022, 12, 31));
    }

    [WinFormsTheory]
    [InlineData("")]
    [InlineData("   ")]
    public void ConvertFromString_EmptyText_ReturnsTodayRange(string value)
    {
        // Empty or whitespace text means a single-day range for today, rather than the unset
        // full-calendar range or a parse error. The converter reads the clock for each bound, so the
        // conversion is repeated in the rare case that midnight passes while it runs.
        DateTime today;
        SelectionRange range;
        do
        {
            today = DateTime.Today;
            range = (SelectionRange)_converter.ConvertFrom(null, CultureInfo.InvariantCulture, value);
        }
        while (today != DateTime.Today);

        range.Start.Should().Be(today);
        range.End.Should().Be(today);
    }

    [WinFormsTheory]
    [InlineData("2022-01-01", false)]
    [InlineData("2022-01-01, 2022-06-01, 2022-12-31", false)]
    [InlineData("2022-01-01, 2022-12-31", true)]
    public void ConvertFromString_WrongPartCount_ThrowsArgumentExceptionWithCultureFormat(string value, bool useSemicolonCulture)
    {
        // Text must split into exactly two dates using the supplied culture's list separator, so a single date,
        // three dates, or comma-separated text under a semicolon culture is rejected; the error message shows the
        // expected format using that culture's separator.
        CultureInfo culture = useSemicolonCulture ? CreateSemicolonListSeparatorCulture() : CultureInfo.InvariantCulture;
        string separator = culture.TextInfo.ListSeparator;

        Action act = () => _converter.ConvertFrom(null, culture, value);

        act.Should().Throw<ArgumentException>().Which.Message.Should().Contain($"Start{separator} End");
    }

    [WinFormsFact]
    public void ConvertTo_InstanceDescriptor_DefaultRange_RecreatesFullCalendarRange()
    {
        // Designer code generated for an unset range passes both full-calendar bounds to the two-date
        // constructor, and invoking it rebuilds the same bounds.
        InstanceDescriptor descriptor = (InstanceDescriptor)_converter.ConvertTo(null, CultureInfo.InvariantCulture, new SelectionRange(), typeof(InstanceDescriptor));

        descriptor.Arguments.Cast<object>().Should().Equal(DateTime.MinValue, DateTime.MaxValue.Date);
        SelectionRange result = (SelectionRange)descriptor.Invoke();
        result.Start.Should().Be(DateTime.MinValue);
        result.End.Should().Be(DateTime.MaxValue.Date);
    }

    [WinFormsFact]
    public void CreateInstance_ReversedDatesWithTime_ReturnsOrderedDateOnlyRange()
    {
        // Property edits rebuild the range through the two-date constructor, so reversed bounds are swapped
        // and the time of day is dropped instead of being rejected.
        IDictionary propertyValues = CreatePropertyValues(new DateTime(2022, 12, 31, 18, 0, 0), new DateTime(2022, 1, 1, 6, 0, 0));

        SelectionRange range = (SelectionRange)_converter.CreateInstance(null, propertyValues);

        range.Start.Should().Be(new DateTime(2022, 1, 1));
        range.End.Should().Be(new DateTime(2022, 12, 31));
    }

    public static readonly TheoryData<string, Type, object> s_convertToData = new()
    {
        { "2022-01-01, 2022-12-31", typeof(string), "2022-01-01, 2022-12-31" },
        { "2022-01-01", typeof(DateTime), new DateTime(2022, 1, 1) },

        // Converting a multi-day range to DateTime yields its start, not its end.
        { "2022-01-01, 2022-12-31", typeof(DateTime), new DateTime(2022, 1, 1) },

        // Reversed bounds are ordered by the constructor before formatting.
        { "2022-12-31, 2022-01-01", typeof(string), "2022-01-01, 2022-12-31" }
    };

    [WinFormsTheory]
    [MemberData(nameof(s_convertToData))]
    public void ConvertTo_ReturnsExpected(string dateValue, Type targetType, object expected)
    {
        // Fixture dates are parsed with the invariant culture so they mean the same Gregorian dates on every machine.
        string[] dates = dateValue.Split(',');
        DateTime start = DateTime.Parse(dates[0], CultureInfo.InvariantCulture);
        DateTime end = dates.Length > 1 ? DateTime.Parse(dates[1], CultureInfo.InvariantCulture) : start;
        SelectionRange range = new(start, end);

        object result = _converter.ConvertTo(null, CultureInfo.InvariantCulture, range, targetType);

        result.Should().Be(expected);
    }

    [WinFormsFact]
    public void ConvertTo_InstanceDescriptor_ReturnsCorrectInstanceDescriptor()
    {
        InstanceDescriptor descriptor = (InstanceDescriptor)_converter.ConvertTo(null, CultureInfo.InvariantCulture, _range, typeof(InstanceDescriptor));
        SelectionRange result = (SelectionRange)descriptor.Invoke();

        result.Start.Should().Be(new DateTime(2022, 1, 1));
        result.End.Should().Be(new DateTime(2022, 12, 31));
    }

    [WinFormsFact]
    public void ConvertTo_UnsupportedType_ThrowsNotSupportedException()
    {
        Action act = () => _converter.ConvertTo(null, CultureInfo.InvariantCulture, _range, typeof(int));

        act.Should().Throw<NotSupportedException>();
    }

    public static readonly TheoryData<object, object> s_test_TheoryData = new()
    {
        { "invalid", new DateTime(2022, 12, 31) },
        { null, new DateTime(2022, 12, 31) },
        { new DateTime(2022, 1, 1), new DateTime(2022, 12, 31) }
    };

    [WinFormsTheory]
    [MemberData(nameof(s_test_TheoryData))]
    public void CreateInstance_InvalidStart_ReturnExcepted(object startDate, object endDate)
    {
        IDictionary propertyValues = CreatePropertyValues(startDate, endDate);
        Func<SelectionRange> func = () => (SelectionRange)_converter.CreateInstance(null, propertyValues);
        if (startDate is not DateTime startTime || endDate is not DateTime endTime)
        {
            func.Should().Throw<ArgumentException>();
        }
        else
        {
            SelectionRange range = func();
            range.Start.Should().Be(startTime);
            range.End.Should().Be(endTime);
        }
    }

    [WinFormsFact]
    public void GetCreateInstanceSupported_ReturnsTrue()
    {
        _converter.GetCreateInstanceSupported(context: null).Should().BeTrue();
    }

    [WinFormsFact]
    public void GetProperties_ReturnsCorrectProperties()
    {
        SelectionRange range = new SelectionRange(DateTime.Now, DateTime.Now.AddDays(1));
        PropertyDescriptorCollection props = _converter.GetProperties(null, range, null);

        props.Count.Should().Be(2);
        props[0].Name.Should().Be("Start");
        props[1].Name.Should().Be("End");
    }

    [WinFormsFact]
    public void GetPropertiesSupported_ReturnsTrue()
    {
        _converter.GetPropertiesSupported(context: null).Should().BeTrue();
    }
}
