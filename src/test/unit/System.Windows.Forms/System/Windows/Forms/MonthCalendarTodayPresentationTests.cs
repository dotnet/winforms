// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

public class MonthCalendarTodayPresentationTests
{
    private static readonly DateTime s_selectionStart = new(2022, 1, 14);
    private static readonly DateTime s_selectionEnd = new(2022, 1, 16);

    public static TheoryData<DateTime> TodayDate_TestData() =>
    [
        new DateTime(2022, 1, 20),
        new DateTime(2021, 12, 31, 23, 59, 59),
        new DateTime(2022, 3, 1, 8, 30, 0)
    ];

    [WinFormsTheory]
    [MemberData(nameof(TodayDate_TestData))]
    public void MonthCalendar_TodayDate_SetWithHandle_UpdatesNativeTodayWithoutChangingSelection(DateTime value)
    {
        // Scenario: changing TodayDate on a live calendar moves the native "today" marker (date part only)
        // without changing the selection or the displayed months, even when today is outside the display range.
        using MonthCalendar calendar = CreateCalendar();
        SelectionRange displayRange = calendar.GetDisplayRange(visible: false);

        calendar.TodayDate = value;

        calendar.TodayDate.Should().Be(value.Date);
        calendar.TodayDateSet.Should().BeTrue();
        GetNativeToday(calendar).Should().Be(value.Date);
        AssertSelectionUnchanged(calendar);
        calendar.GetDisplayRange(visible: false).Should().BeEquivalentTo(displayRange);
    }

    [WinFormsFact]
    public void MonthCalendar_ResetTodayDate_WithHandle_RestoresNativeClockTodayWithoutChangingSelection()
    {
        // Scenario: resetting an explicit TodayDate returns the native control to the system clock date
        // and leaves the selection alone.
        using MonthCalendar calendar = CreateCalendar();
        calendar.TodayDate = new DateTime(2022, 1, 20);

        DateTime before = DateTime.Today;
        calendar.TestAccessor.Dynamic.ResetTodayDate();
        DateTime nativeToday = GetNativeToday(calendar);
        DateTime after = DateTime.Today;

        calendar.TodayDateSet.Should().BeFalse();
        nativeToday.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
        calendar.TodayDate.Should().Be(nativeToday);
        AssertSelectionUnchanged(calendar);
    }

    [WinFormsFact]
    public void MonthCalendar_TodayDate_SetBeforeHandleCreated_IsAppliedToNativeAndSurvivesRecreation()
    {
        // Scenario: a TodayDate set before the handle exists is applied when the native control is created and
        // reapplied when the handle is recreated; the selection is preserved across recreation.
        using RecreatingMonthCalendar calendar = new()
        {
            TodayDate = new DateTime(2022, 1, 5),
            FirstDayOfWeek = Day.Sunday
        };
        calendar.SetSelectionRange(s_selectionStart, s_selectionEnd);
        calendar.IsHandleCreated.Should().BeFalse();

        calendar.CreateControl();
        GetNativeToday(calendar).Should().Be(new DateTime(2022, 1, 5));

        calendar.Recreate();

        GetNativeToday(calendar).Should().Be(new DateTime(2022, 1, 5));
        AssertSelectionUnchanged(calendar);
    }

    [WinFormsTheory]
    [InlineData(nameof(MonthCalendar.ShowToday), false)]
    [InlineData(nameof(MonthCalendar.ShowToday), true)]
    [InlineData(nameof(MonthCalendar.ShowTodayCircle), false)]
    [InlineData(nameof(MonthCalendar.ShowTodayCircle), true)]
    [InlineData(nameof(MonthCalendar.ShowWeekNumbers), false)]
    [InlineData(nameof(MonthCalendar.ShowWeekNumbers), true)]
    public void MonthCalendar_PresentationStyle_SetWithHandle_UpdatesNativeStyleWithoutChangingSelection(
        string propertyName,
        bool initialValue)
    {
        // Scenario: toggling ShowToday, ShowTodayCircle or ShowWeekNumbers on a live calendar updates the
        // corresponding native MCS_* window style in place (no handle recreation) and keeps the selection,
        // TodayDate and the bolded dates intact.
        using MonthCalendar calendar = CreateCalendar();
        calendar.TodayDate = new DateTime(2022, 1, 20);
        calendar.BoldedDates = [new DateTime(2022, 1, 10)];
        SetPresentationProperty(calendar, propertyName, initialValue);
        uint style = GetPresentationStyle(propertyName);
        GetNativeStyleSet(calendar, style).Should().Be(StyleExpected(propertyName, initialValue));

        int createdCallCount = 0;
        calendar.HandleCreated += (sender, e) => createdCallCount++;
        int styleChangedCallCount = 0;
        calendar.StyleChanged += (sender, e) => styleChangedCallCount++;

        SetPresentationProperty(calendar, propertyName, !initialValue);

        GetPresentationProperty(calendar, propertyName).Should().Be(!initialValue);
        GetNativeStyleSet(calendar, style).Should().Be(StyleExpected(propertyName, !initialValue));
        styleChangedCallCount.Should().Be(1);
        createdCallCount.Should().Be(0);
        AssertSelectionUnchanged(calendar);
        GetNativeToday(calendar).Should().Be(new DateTime(2022, 1, 20));
        calendar.BoldedDates.Should().Equal(new DateTime(2022, 1, 10));

        // Setting the same value again is a no-op.
        SetPresentationProperty(calendar, propertyName, !initialValue);

        GetNativeStyleSet(calendar, style).Should().Be(StyleExpected(propertyName, !initialValue));
        styleChangedCallCount.Should().Be(1);
    }

    [WinFormsTheory]
    [InlineData(Day.Monday)]
    [InlineData(Day.Tuesday)]
    [InlineData(Day.Wednesday)]
    [InlineData(Day.Thursday)]
    [InlineData(Day.Friday)]
    [InlineData(Day.Saturday)]
    public void MonthCalendar_FirstDayOfWeek_SetWithHandle_UpdatesNativeWithoutChangingSelection(Day value)
    {
        // Scenario: changing FirstDayOfWeek on a live calendar sends the new first day to the native control
        // without recreating the handle and without changing the selection or TodayDate.
        using MonthCalendar calendar = CreateCalendar();
        calendar.TodayDate = new DateTime(2022, 1, 20);
        int createdCallCount = 0;
        calendar.HandleCreated += (sender, e) => createdCallCount++;

        calendar.FirstDayOfWeek = value;

        GetNativeFirstDayOfWeek(calendar).Should().Be((int)value);
        createdCallCount.Should().Be(0);
        AssertSelectionUnchanged(calendar);
        GetNativeToday(calendar).Should().Be(new DateTime(2022, 1, 20));
    }

    [WinFormsFact]
    public void MonthCalendar_FirstDayOfWeek_SetDefaultWithHandle_RecreatesWithLocaleDayAndKeepsState()
    {
        // Scenario: switching FirstDayOfWeek back to Default recreates the native control so it uses the locale's
        // first day; selection, TodayDate and bolded dates survive the recreation.
        using MonthCalendar calendar = CreateCalendar();
        calendar.TodayDate = new DateTime(2022, 1, 20);
        calendar.BoldedDates = [new DateTime(2022, 1, 10)];
        calendar.MonthlyBoldedDates = [new DateTime(2022, 1, 3)];
        calendar.AnnuallyBoldedDates = [new DateTime(2000, 1, 25)];
        int createdCallCount = 0;
        calendar.HandleCreated += (sender, e) => createdCallCount++;

        calendar.FirstDayOfWeek = Day.Default;

        createdCallCount.Should().Be(1);

        // With Day.Default the native control is initialized from the user's Windows locale, so the low word is that
        // locale's first day (0 = Monday) and the high word (first day differs from the locale) is zero.
        ((int)PInvokeCore.SendMessage(calendar, PInvoke.MCM_GETFIRSTDAYOFWEEK)).Should().Be(GetUserLocaleFirstDayOfWeek());
        AssertSelectionUnchanged(calendar);
        GetNativeToday(calendar).Should().Be(new DateTime(2022, 1, 20));
        calendar.BoldedDates.Should().Equal(new DateTime(2022, 1, 10));
        calendar.MonthlyBoldedDates.Should().Equal(new DateTime(2022, 1, 3));
        calendar.AnnuallyBoldedDates.Should().Equal(new DateTime(2000, 1, 25));
    }

    private static MonthCalendar CreateCalendar()
    {
        MonthCalendar calendar = new() { FirstDayOfWeek = Day.Sunday, MaxSelectionCount = 7 };
        try
        {
            calendar.SetSelectionRange(s_selectionStart, s_selectionEnd);
            calendar.CreateControl();
            AssertSelectionUnchanged(calendar);
            return calendar;
        }
        catch
        {
            calendar.Dispose();
            throw;
        }
    }

    private static void SetPresentationProperty(MonthCalendar calendar, string propertyName, bool value)
    {
        switch (propertyName)
        {
            case nameof(MonthCalendar.ShowToday):
                calendar.ShowToday = value;
                break;
            case nameof(MonthCalendar.ShowTodayCircle):
                calendar.ShowTodayCircle = value;
                break;
            case nameof(MonthCalendar.ShowWeekNumbers):
                calendar.ShowWeekNumbers = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(propertyName));
        }
    }

    private static bool GetPresentationProperty(MonthCalendar calendar, string propertyName) => propertyName switch
    {
        nameof(MonthCalendar.ShowToday) => calendar.ShowToday,
        nameof(MonthCalendar.ShowTodayCircle) => calendar.ShowTodayCircle,
        nameof(MonthCalendar.ShowWeekNumbers) => calendar.ShowWeekNumbers,
        _ => throw new ArgumentOutOfRangeException(nameof(propertyName))
    };

    private static uint GetPresentationStyle(string propertyName) => propertyName switch
    {
        nameof(MonthCalendar.ShowToday) => PInvoke.MCS_NOTODAY,
        nameof(MonthCalendar.ShowTodayCircle) => PInvoke.MCS_NOTODAYCIRCLE,
        nameof(MonthCalendar.ShowWeekNumbers) => PInvoke.MCS_WEEKNUMBERS,
        _ => throw new ArgumentOutOfRangeException(nameof(propertyName))
    };

    // ShowToday and ShowTodayCircle map to "NO" styles, so the style is set when the property is false.
    private static bool StyleExpected(string propertyName, bool value)
        => propertyName == nameof(MonthCalendar.ShowWeekNumbers) ? value : !value;

    private static bool GetNativeStyleSet(MonthCalendar calendar, uint style)
        => ((uint)PInvokeCore.GetWindowLong(calendar, WINDOW_LONG_PTR_INDEX.GWL_STYLE) & style) != 0;

    private static int GetNativeFirstDayOfWeek(MonthCalendar calendar)
        => (int)PInvokeCore.SendMessage(calendar, PInvoke.MCM_GETFIRSTDAYOFWEEK) & 0xFFFF;

    private static unsafe int GetUserLocaleFirstDayOfWeek()
    {
        // Read the native user locale rather than CultureInfo, which can differ (for example, invariant globalization).
        Span<char> buffer = stackalloc char[2];
        int result;
        fixed (char* pBuffer = buffer)
        {
            result = PInvoke.GetLocaleInfoEx(null, (uint)PInvoke.LCTYPE.IFIRSTDAYOFWEEK, pBuffer, buffer.Length);
        }

        result.Should().BeGreaterThan(0);
        return buffer[0] - '0';
    }

    private static DateTime GetNativeToday(MonthCalendar calendar)
    {
        SYSTEMTIME today = default;
        ((int)PInvokeCore.SendMessage(calendar, PInvoke.MCM_GETTODAY, 0, ref today)).Should().NotBe(0);
        return ((DateTime)today).Date;
    }

    private static void AssertSelectionUnchanged(MonthCalendar calendar)
    {
        calendar.SelectionStart.Should().Be(s_selectionStart);
        calendar.SelectionEnd.Should().Be(s_selectionEnd);

        Span<SYSTEMTIME> nativeRange = stackalloc SYSTEMTIME[2];
        ((int)PInvokeCore.SendMessage(calendar, PInvoke.MCM_GETSELRANGE, 0, ref nativeRange[0])).Should().NotBe(0);
        ((DateTime)nativeRange[0]).Date.Should().Be(s_selectionStart);
        ((DateTime)nativeRange[1]).Date.Should().Be(s_selectionEnd);
    }

    private sealed class RecreatingMonthCalendar : MonthCalendar
    {
        public void Recreate() => RecreateHandle();
    }
}
