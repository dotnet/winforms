// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

public class MonthCalendarBoldedDatesTests
{
    // A single-month calendar showing January 2022 with Sunday as the first day of the week displays
    // 12/26/2021 - 02/05/2022, so the native control receives day states for December, January and February.
    private static readonly DateTime s_selectedDate = new(2022, 1, 15);
    private static readonly DateTime s_displayStart = new(2021, 12, 26);
    private static readonly DateTime s_displayEnd = new(2022, 2, 5);
    private const int DisplayedMonthsCount = 3;

    private static uint Bit(int day) => 1U << (day - 1);

    [WinFormsFact]
    public void MonthCalendar_BoldedDates_SetWithHandle_SendsDayStatesForDisplayedDatesOnly()
    {
        // Scenario: assigning BoldedDates to a live calendar pushes one bitmask per displayed month to the native
        // control. Dates in the leading/trailing partial months are included; dates outside the display range are not.
        using DayStateCalendar calendar = CreateCalendar();

        calendar.BoldedDates =
        [
            new(2021, 12, 25),
            s_displayStart,
            new(2022, 1, 10),
            s_displayEnd,
            new(2022, 2, 6),
            new(2022, 3, 1)
        ];

        calendar.LastSentDayStates.Should().Equal(Bit(26), Bit(10), Bit(5));
        calendar.SentDayStatesCount.Should().Be(1);
        AssertSelectionUnchanged(calendar);

        calendar.BoldedDates = [];

        calendar.LastSentDayStates.Should().Equal(0U, 0U, 0U);
        calendar.SentDayStatesCount.Should().Be(2);
        AssertSelectionUnchanged(calendar);
    }

    [WinFormsFact]
    public void MonthCalendar_BoldedDates_WithTimeOfDay_BoldTheirDay()
    {
        // Scenario: one-time bolded dates that carry a time of day (for example DateTime.Now) bold their day
        // in both the pushed day states and the reply to a native day-state request, including the last displayed day.
        using DayStateCalendar calendar = CreateCalendar();

        calendar.BoldedDates = [new DateTime(2022, 1, 10, 9, 30, 0), s_displayEnd.AddHours(23)];

        calendar.LastSentDayStates.Should().Equal(0U, Bit(10), Bit(5));
        calendar.RequestDayStates().Should().Equal(0U, Bit(10), Bit(5));
    }

    [WinFormsFact]
    public void MonthCalendar_BoldedDates_SetNullWithHandle_ClearsNativeDayStates()
    {
        // Scenario: assigning null clears the bolded dates and the native day states.
        using DayStateCalendar calendar = CreateCalendar();
        calendar.BoldedDates = [new(2022, 1, 10)];

        calendar.BoldedDates = null!;

        calendar.BoldedDates.Should().BeEmpty();
        calendar.LastSentDayStates.Should().Equal(0U, 0U, 0U);
        AssertSelectionUnchanged(calendar);
    }

    [WinFormsFact]
    public void MonthCalendar_MonthlyBoldedDates_SetWithHandle_SendsDayOfMonthForEveryDisplayedMonth()
    {
        // Scenario: monthly bolded dates ignore month and year and bold that day in every displayed month,
        // but only when the day is actually visible in the leading/trailing partial months.
        using DayStateCalendar calendar = CreateCalendar();

        calendar.MonthlyBoldedDates = [new(1999, 7, 3), new(2030, 5, 31)];

        calendar.LastSentDayStates.Should().Equal(Bit(31), Bit(3) | Bit(31), Bit(3));
        AssertSelectionUnchanged(calendar);

        calendar.MonthlyBoldedDates = null!;

        calendar.MonthlyBoldedDates.Should().BeEmpty();
        calendar.LastSentDayStates.Should().Equal(0U, 0U, 0U);
    }

    [WinFormsFact]
    public void MonthCalendar_AnnuallyBoldedDates_SetWithHandle_SendsMonthAndDayRegardlessOfYear()
    {
        // Scenario: annually bolded dates match on month and day only; dates whose month/day is not displayed
        // (February 10th, March 1st) are not sent.
        using DayStateCalendar calendar = CreateCalendar();

        calendar.AnnuallyBoldedDates =
        [
            new(1999, 12, 27),
            new(2000, 1, 20),
            new(2000, 2, 10),
            new(2000, 3, 1)
        ];

        calendar.LastSentDayStates.Should().Equal(Bit(27), Bit(20), 0U);
        AssertSelectionUnchanged(calendar);

        calendar.AnnuallyBoldedDates = null!;

        calendar.AnnuallyBoldedDates.Should().BeEmpty();
        calendar.LastSentDayStates.Should().Equal(0U, 0U, 0U);
    }

    [WinFormsFact]
    public void MonthCalendar_AddBoldedDateMethods_WithHandle_DoNotUpdateNativeUntilUpdateBoldedDates()
    {
        // Scenario: Add*BoldedDate methods only change the stored lists; the native day states change
        // after UpdateBoldedDates, which combines one-time, monthly and annual dates.
        using DayStateCalendar calendar = CreateCalendar();

        calendar.AddBoldedDate(new(2022, 1, 10));
        calendar.AddMonthlyBoldedDate(new(2020, 6, 2));
        calendar.AddAnnuallyBoldedDate(new(2000, 12, 28));

        calendar.SentDayStatesCount.Should().Be(0);

        calendar.UpdateBoldedDates();

        calendar.SentDayStatesCount.Should().Be(1);
        calendar.LastSentDayStates.Should().Equal(Bit(28), Bit(2) | Bit(10), Bit(2));
        AssertSelectionUnchanged(calendar);
    }

    [WinFormsFact]
    public void MonthCalendar_RemoveBoldedDateMethods_WithHandle_UpdateNativeOnlyAfterUpdateBoldedDates()
    {
        // Scenario: Remove*BoldedDate methods only change the stored lists; UpdateBoldedDates then clears the
        // matching native day states. RemoveBoldedDate ignores the time of day and the recurring removals
        // match on month and day, ignoring the year.
        using DayStateCalendar calendar = CreateCalendar();
        calendar.BoldedDates = [new(2022, 1, 10), new(2022, 1, 11)];
        calendar.MonthlyBoldedDates = [new(2022, 1, 2)];
        calendar.AnnuallyBoldedDates = [new(2022, 12, 28)];
        calendar.LastSentDayStates.Should().Equal(Bit(28), Bit(2) | Bit(10) | Bit(11), Bit(2));
        int sentCount = calendar.SentDayStatesCount;

        calendar.RemoveBoldedDate(new DateTime(2022, 1, 10, 13, 45, 0));
        calendar.RemoveMonthlyBoldedDate(new DateTime(1990, 1, 2));
        calendar.RemoveAnnuallyBoldedDate(new DateTime(1990, 12, 28));

        calendar.SentDayStatesCount.Should().Be(sentCount);
        calendar.BoldedDates.Should().Equal(new DateTime(2022, 1, 11));
        calendar.MonthlyBoldedDates.Should().BeEmpty();
        calendar.AnnuallyBoldedDates.Should().BeEmpty();

        calendar.UpdateBoldedDates();

        calendar.LastSentDayStates.Should().Equal(0U, Bit(11), 0U);
        AssertSelectionUnchanged(calendar);
    }

    [WinFormsFact]
    public void MonthCalendar_RemoveBoldedDateMethods_NotFound_LeaveNativeDayStatesUnchanged()
    {
        // Scenario: removing dates that are not bolded is a no-op for both the stored lists and the native states.
        using DayStateCalendar calendar = CreateCalendar();
        calendar.BoldedDates = [new(2022, 1, 10)];
        calendar.MonthlyBoldedDates = [new(2022, 1, 3)];
        calendar.AnnuallyBoldedDates = [new(2022, 1, 20)];
        uint[] expected = [0U, Bit(3) | Bit(10) | Bit(20), Bit(3)];
        calendar.LastSentDayStates.Should().Equal(expected);

        calendar.RemoveBoldedDate(new(2021, 1, 10));
        calendar.RemoveMonthlyBoldedDate(new(2022, 1, 4));

        // Monthly removal matches month and day, so a date on the same day of another month is not removed
        // and day 3 must stay bolded.
        calendar.RemoveMonthlyBoldedDate(new(2022, 2, 3));
        calendar.RemoveAnnuallyBoldedDate(new(2022, 2, 20));
        calendar.UpdateBoldedDates();

        calendar.BoldedDates.Should().Equal(new DateTime(2022, 1, 10));
        calendar.MonthlyBoldedDates.Should().Equal(new DateTime(2022, 1, 3));
        calendar.AnnuallyBoldedDates.Should().Equal(new DateTime(2022, 1, 20));
        calendar.LastSentDayStates.Should().Equal(expected);

        // The request reply marks the monthly day in every requested month, including hidden days.
        calendar.RequestDayStates().Should().Equal(Bit(3), Bit(3) | Bit(10) | Bit(20), Bit(3));
    }

    [WinFormsFact]
    public void MonthCalendar_RemoveAllBoldedDateMethods_WithHandle_ClearNativeDayStatesAfterUpdate()
    {
        // Scenario: RemoveAll*BoldedDates clear each kind independently and the native control is cleared
        // only after UpdateBoldedDates.
        using DayStateCalendar calendar = CreateCalendar();
        calendar.BoldedDates = [new(2022, 1, 10)];
        calendar.MonthlyBoldedDates = [new(2022, 1, 3)];
        calendar.AnnuallyBoldedDates = [new(2022, 1, 20)];
        int sentCount = calendar.SentDayStatesCount;

        calendar.RemoveAllBoldedDates();
        calendar.SentDayStatesCount.Should().Be(sentCount);
        calendar.UpdateBoldedDates();
        calendar.SentDayStatesCount.Should().Be(sentCount + 1);
        calendar.LastSentDayStates.Should().Equal(0U, Bit(3) | Bit(20), Bit(3));

        calendar.RemoveAllMonthlyBoldedDates();
        calendar.SentDayStatesCount.Should().Be(sentCount + 1);
        calendar.UpdateBoldedDates();
        calendar.SentDayStatesCount.Should().Be(sentCount + 2);
        calendar.LastSentDayStates.Should().Equal(0U, Bit(20), 0U);

        calendar.RemoveAllAnnuallyBoldedDates();
        calendar.SentDayStatesCount.Should().Be(sentCount + 2);
        calendar.UpdateBoldedDates();
        calendar.SentDayStatesCount.Should().Be(sentCount + 3);
        calendar.LastSentDayStates.Should().Equal(0U, 0U, 0U);
        calendar.RequestDayStates().Should().Equal(0U, 0U, 0U);
        AssertSelectionUnchanged(calendar);
    }

    [WinFormsFact]
    public void MonthCalendar_RemoveRecurringBoldedDate_Duplicate_KeepsDayStateUntilLastCopyRemoved()
    {
        // Scenario: when the same monthly or annual day was added twice (monthly on different months), removing
        // one copy keeps the day bolded in both native paths; removing the remaining copy clears it.
        using DayStateCalendar calendar = CreateCalendar();
        calendar.AddMonthlyBoldedDate(new(2022, 1, 3));
        calendar.AddMonthlyBoldedDate(new(2022, 5, 3));
        calendar.AddAnnuallyBoldedDate(new(2000, 1, 20));
        calendar.AddAnnuallyBoldedDate(new(2010, 1, 20));

        calendar.RemoveMonthlyBoldedDate(new(2022, 1, 3));
        calendar.RemoveAnnuallyBoldedDate(new(2000, 1, 20));
        calendar.UpdateBoldedDates();

        calendar.MonthlyBoldedDates.Should().Equal(new DateTime(2022, 5, 3));
        calendar.AnnuallyBoldedDates.Should().Equal(new DateTime(2010, 1, 20));
        calendar.LastSentDayStates.Should().Equal(0U, Bit(3) | Bit(20), Bit(3));
        calendar.RequestDayStates().Should().Equal(Bit(3), Bit(3) | Bit(20), Bit(3));

        calendar.RemoveMonthlyBoldedDate(new(2022, 5, 3));
        calendar.RemoveAnnuallyBoldedDate(new(2010, 1, 20));
        calendar.UpdateBoldedDates();

        calendar.LastSentDayStates.Should().Equal(0U, 0U, 0U);
        calendar.RequestDayStates().Should().Equal(0U, 0U, 0U);
    }

    [WinFormsFact]
    public void MonthCalendar_DayStateRequest_ReturnsAllBoldedDateKinds()
    {
        // Scenario: when the native control requests day states (MCN_GETDAYSTATE), the reply combines
        // one-time dates inside the display range with annual and monthly dates for every requested month.
        using DayStateCalendar calendar = CreateCalendar();
        calendar.BoldedDates = [new(2021, 12, 31), new(2022, 1, 10), new(2022, 2, 6), new(2023, 1, 10)];
        calendar.MonthlyBoldedDates = [new(2022, 1, 15)];
        calendar.AnnuallyBoldedDates = [new(1990, 2, 14), new(1990, 12, 1)];

        uint[] dayStates = calendar.RequestDayStates();

        dayStates.Should().Equal(
            Bit(1) | Bit(15) | Bit(31),
            Bit(10) | Bit(15),
            Bit(14) | Bit(15));
        AssertSelectionUnchanged(calendar);
    }

    [WinFormsFact]
    public void MonthCalendar_BoldedDates_SetBeforeHandleCreated_AreReportedAfterHandleCreated()
    {
        // Scenario: bolded dates configured before the handle exists are not sent eagerly but are supplied to the
        // native control once it exists and requests day states.
        using DayStateCalendar calendar = new() { FirstDayOfWeek = Day.Sunday };
        calendar.SetDate(s_selectedDate);
        calendar.BoldedDates = [new(2022, 1, 10)];
        calendar.MonthlyBoldedDates = [new(2022, 1, 4)];
        calendar.AnnuallyBoldedDates = [new(2022, 12, 30)];
        calendar.AddBoldedDate(new(2022, 2, 1));
        calendar.UpdateBoldedDates();

        calendar.IsHandleCreated.Should().BeFalse();
        calendar.SentDayStatesCount.Should().Be(0);

        calendar.CreateControl();
        calendar.ResetRecordedDayStates();

        calendar.RequestDayStates().Should().Equal(Bit(4) | Bit(30), Bit(4) | Bit(10), Bit(1) | Bit(4));

        calendar.UpdateBoldedDates();
        calendar.LastSentDayStates.Should().Equal(Bit(30), Bit(4) | Bit(10), Bit(1) | Bit(4));
        AssertSelectionUnchanged(calendar);
    }

    [WinFormsFact]
    public void MonthCalendar_UpdateBoldedDates_OutsideMonthView_DoesNotSendDayStates()
    {
        // Scenario: in year/decade/century views there are no day cells, so UpdateBoldedDates does not send
        // day states; they are sent again once the month view is active.
        using DayStateCalendar calendar = CreateCalendar();
        calendar.AddBoldedDate(new(2022, 1, 10));
        calendar.TestAccessor.Dynamic._mcCurView = MONTH_CALDENDAR_MESSAGES_VIEW.MCMV_YEAR;

        calendar.UpdateBoldedDates();
        calendar.BoldedDates = [new(2022, 1, 12)];

        calendar.SentDayStatesCount.Should().Be(0);

        calendar.TestAccessor.Dynamic._mcCurView = MONTH_CALDENDAR_MESSAGES_VIEW.MCMV_MONTH;
        calendar.UpdateBoldedDates();

        calendar.LastSentDayStates.Should().Equal(0U, Bit(12), 0U);
    }

    [WinFormsFact]
    public void MonthCalendar_BoldedDates_SurviveHandleRecreation()
    {
        // Scenario: recreating the native window keeps every kind of bolded date and the selection.
        using DayStateCalendar calendar = CreateCalendar();
        calendar.BoldedDates = [new(2022, 1, 10)];
        calendar.MonthlyBoldedDates = [new(2022, 1, 4)];
        calendar.AnnuallyBoldedDates = [new(2022, 12, 30)];

        calendar.RecreateHandleForTest();
        calendar.ResetRecordedDayStates();

        calendar.RequestDayStates().Should().Equal(Bit(4) | Bit(30), Bit(4) | Bit(10), Bit(4));
        calendar.UpdateBoldedDates();
        calendar.LastSentDayStates.Should().Equal(Bit(30), Bit(4) | Bit(10), Bit(4));
        AssertSelectionUnchanged(calendar);
    }

    private static DayStateCalendar CreateCalendar()
    {
        DayStateCalendar calendar = new() { FirstDayOfWeek = Day.Sunday };
        try
        {
            calendar.SetDate(s_selectedDate);
            calendar.CreateControl();

            SelectionRange displayRange = calendar.GetDisplayRange(visible: false);
            displayRange.Start.Should().Be(s_displayStart);
            displayRange.End.Should().Be(s_displayEnd);

            calendar.ResetRecordedDayStates();
            return calendar;
        }
        catch
        {
            calendar.Dispose();
            throw;
        }
    }

    private static unsafe void AssertSelectionUnchanged(MonthCalendar calendar)
    {
        calendar.SelectionStart.Should().Be(s_selectedDate);
        calendar.SelectionEnd.Should().Be(s_selectedDate);

        Span<SYSTEMTIME> nativeRange = stackalloc SYSTEMTIME[2];
        ((int)PInvokeCore.SendMessage(calendar, PInvoke.MCM_GETSELRANGE, 0, ref nativeRange[0])).Should().NotBe(0);
        ((DateTime)nativeRange[0]).Date.Should().Be(s_selectedDate);
        ((DateTime)nativeRange[1]).Date.Should().Be(s_selectedDate);
    }

    private sealed class DayStateCalendar : MonthCalendar
    {
        private readonly List<uint[]> _sentDayStates = [];

        public int SentDayStatesCount => _sentDayStates.Count;

        public uint[] LastSentDayStates => _sentDayStates[^1];

        public void ResetRecordedDayStates() => _sentDayStates.Clear();

        public void RecreateHandleForTest() => RecreateHandle();

        /// <summary>
        ///  Simulates the native MCN_GETDAYSTATE request for the displayed months and returns the reply.
        /// </summary>
        public unsafe uint[] RequestDayStates()
        {
            uint[] dayStates = new uint[DisplayedMonthsCount];
            fixed (uint* pDayStates = dayStates)
            {
                NMDAYSTATE request = new()
                {
                    nmhdr = new NMHDR
                    {
                        hwndFrom = (HWND)Handle,
                        code = PInvoke.MCN_GETDAYSTATE
                    },
                    stStart = (SYSTEMTIME)s_displayStart,
                    cDayState = DisplayedMonthsCount,
                    prgDayState = pDayStates
                };

                PInvokeCore.SendMessage(this, MessageId.WM_REFLECT_NOTIFY, 0, ref request);
            }

            return dayStates;
        }

        protected override unsafe void WndProc(ref Message m)
        {
            if (m.Msg == (int)PInvoke.MCM_SETDAYSTATE)
            {
                _sentDayStates.Add(new ReadOnlySpan<uint>((uint*)m.LParam, (int)m.WParam).ToArray());
            }

            base.WndProc(ref m);
        }
    }
}
