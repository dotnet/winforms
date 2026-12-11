// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests calendar selection limits and events without displaying the calendar.
/// </summary>
public class MonthCalendarSelectionTests
{
    private static readonly DateTime s_firstDate = new(2024, 1, 30);
    private static readonly DateTime s_lastDate = new(2024, 2, 3);

    // Extending either endpoint by one day past the limit should move the opposite endpoint in both selections.
    [WinFormsFact]
    public void MonthCalendar_SelectionEndpoints_SetWithCustomLimit_UpdatesNativeRange()
    {
        using MonthCalendar calendar = new() { Visible = false, MaxSelectionCount = 4 };
        calendar.SetDate(s_lastDate);
        Assert.NotEqual(IntPtr.Zero, calendar.Handle);

        calendar.SelectionStart = s_firstDate;
        AssertSelectionAndNativeRange(calendar, s_firstDate, s_lastDate.AddDays(-1));

        calendar.SelectionEnd = s_lastDate;
        AssertSelectionAndNativeRange(calendar, s_firstDate.AddDays(1), s_lastDate);
    }

    // Lowering the maximum leaves the existing managed selection intact but limits the next range assignment.
    [WinFormsFact]
    public void MonthCalendar_MaxSelectionCount_Reduce_ConstrainsNextSelection()
    {
        using MonthCalendar calendar = new() { Visible = false };
        calendar.SetSelectionRange(s_firstDate, s_lastDate);
        Assert.NotEqual(IntPtr.Zero, calendar.Handle);
        AssertSelectionAndNativeRange(calendar, s_firstDate, s_lastDate);

        calendar.MaxSelectionCount = 1;
        Assert.Equal(1, (int)PInvokeCore.SendMessage(calendar, PInvoke.MCM_GETMAXSELCOUNT));
        AssertSelection(calendar, s_firstDate, s_lastDate);

        calendar.SelectionRange = new SelectionRange(s_firstDate, s_lastDate);
        AssertSelectionAndNativeRange(calendar, s_lastDate, s_lastDate);
    }

    // Tightening one limit clips just the endpoint that is now outside the allowable dates.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void MonthCalendar_DateLimit_Tighten_ClipsOnlyOutOfBoundsEndpoint(bool raiseMinimum)
    {
        using MonthCalendar calendar = new()
        {
            Visible = false,
            MinDate = s_firstDate.AddDays(-1),
            MaxDate = s_lastDate.AddDays(1),
            SelectionRange = new SelectionRange(s_firstDate, s_lastDate)
        };
        Assert.NotEqual(IntPtr.Zero, calendar.Handle);

        DateTime midpoint = new(2024, 2, 1);
        if (raiseMinimum)
        {
            calendar.MinDate = midpoint;
            AssertSelectionAndNativeRange(calendar, midpoint, s_lastDate);
        }
        else
        {
            calendar.MaxDate = midpoint;
            AssertSelectionAndNativeRange(calendar, s_firstDate, midpoint);
        }

        Span<SYSTEMTIME> bounds = stackalloc SYSTEMTIME[2];
        Assert.Equal(
            (int)(PInvoke.GDTR_MIN | PInvoke.GDTR_MAX),
            (int)PInvokeCore.SendMessage(calendar, PInvoke.MCM_GETRANGE, 0, ref bounds[0]));
        Assert.Equal(raiseMinimum ? midpoint : s_firstDate.AddDays(-1), ((DateTime)bounds[0]).Date);
        Assert.Equal(raiseMinimum ? s_lastDate.AddDays(1) : midpoint, ((DateTime)bounds[1]).Date);
    }

    // Programmatic selections accept both limits, raise only DateChanged, and do not notify for an unchanged range.
    [WinFormsFact]
    public void MonthCalendar_ProgrammaticSelection_AtLimits_RaisesDateChangedOnlyForChanges()
    {
        using MonthCalendar calendar = new() { Visible = false, MinDate = s_firstDate, MaxDate = s_lastDate };
        calendar.SetDate(new DateTime(2024, 2, 1));
        Assert.NotEqual(IntPtr.Zero, calendar.Handle);
        List<(object? Sender, DateTime Start, DateTime End, DateTime CurrentStart, DateTime CurrentEnd)> changes = [];
        int commits = 0;
        calendar.DateChanged += (sender, e) =>
            changes.Add((sender, e.Start, e.End, calendar.SelectionStart, calendar.SelectionEnd));
        calendar.DateSelected += (_, _) => commits++;

        calendar.SetSelectionRange(s_firstDate, s_lastDate);
        calendar.SetSelectionRange(s_firstDate, s_lastDate);
        AssertSelectionAndNativeRange(calendar, s_firstDate, s_lastDate);

        calendar.SetDate(s_lastDate);
        calendar.SetDate(s_lastDate);
        AssertSelectionAndNativeRange(calendar, s_lastDate, s_lastDate);

        calendar.SetDate(s_firstDate);
        AssertSelectionAndNativeRange(calendar, s_firstDate, s_firstDate);

        Assert.Collection(
            changes,
            change => Assert.Equal((calendar, s_firstDate, s_lastDate, s_firstDate, s_lastDate), change),
            change => Assert.Equal((calendar, s_lastDate, s_lastDate, s_lastDate, s_lastDate), change),
            change => Assert.Equal((calendar, s_firstDate, s_firstDate, s_firstDate, s_firstDate), change));
        Assert.Equal(0, commits);
    }

    // Reject a date just outside either configured limit without altering the current selection or raising an event.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void MonthCalendar_ProgrammaticSelection_OutsideLimits_LeavesSelectionUnchanged(bool belowMinimum)
    {
        using MonthCalendar calendar = new() { Visible = false, MinDate = s_firstDate, MaxDate = s_lastDate };
        calendar.SetSelectionRange(s_firstDate, s_lastDate);
        Assert.NotEqual(IntPtr.Zero, calendar.Handle);
        int notifications = 0;
        calendar.DateChanged += (_, _) => notifications++;
        calendar.DateSelected += (_, _) => notifications++;
        DateTime outside = belowMinimum ? s_firstDate.AddTicks(-1) : s_lastDate.AddTicks(1);

        Assert.Throws<ArgumentOutOfRangeException>("date", () => calendar.SetDate(outside));
        AssertSelectionAndNativeRange(calendar, s_firstDate, s_lastDate);

        Assert.Throws<ArgumentOutOfRangeException>("date1", () => calendar.SetSelectionRange(outside, s_lastDate));
        AssertSelectionAndNativeRange(calendar, s_firstDate, s_lastDate);

        Assert.Throws<ArgumentOutOfRangeException>("date2", () => calendar.SetSelectionRange(s_firstDate, outside));
        AssertSelectionAndNativeRange(calendar, s_firstDate, s_lastDate);
        Assert.Equal(0, notifications);
    }

    // A native change reports the new range; the subsequent commit reports the same range without another change.
    [WinFormsFact]
    public void MonthCalendar_ReflectedSelectionNotifications_RaiseDistinctEvents()
    {
        using MonthCalendar calendar = new()
        {
            Visible = false,
            MinDate = s_firstDate.AddHours(12),
            MaxDate = s_lastDate
        };
        calendar.SetDate(new DateTime(2024, 2, 1));
        Assert.NotEqual(IntPtr.Zero, calendar.Handle);
        List<(object? Sender, DateTime Start, DateTime End)> changes = [];
        List<(object? Sender, DateTime Start, DateTime End)> commits = [];
        calendar.DateChanged += (sender, e) => changes.Add((sender, e.Start, e.End));
        calendar.DateSelected += (sender, e) => commits.Add((sender, e.Start, e.End));

        // The native calendar reports dates, even when MinDate has a time of day.
        ReflectSelectionNotification(calendar, PInvoke.MCN_SELCHANGE, s_firstDate, s_lastDate);
        AssertSelection(calendar, s_firstDate, s_lastDate);
        Assert.Equal((calendar, s_firstDate, s_lastDate), Assert.Single(changes));
        Assert.Empty(commits);

        ReflectSelectionNotification(calendar, PInvoke.MCN_SELECT, s_firstDate, s_lastDate);
        AssertSelection(calendar, s_firstDate, s_lastDate);
        Assert.Single(changes);
        Assert.Equal((calendar, s_firstDate, s_lastDate), Assert.Single(commits));
    }

    // Both notifications restore the nearest limit, but only a commit reports DateSelected after the correction.
    [WinFormsTheory]
    [InlineData(PInvoke.MCN_SELCHANGE, true)]
    [InlineData(PInvoke.MCN_SELCHANGE, false)]
    [InlineData(PInvoke.MCN_SELECT, true)]
    [InlineData(PInvoke.MCN_SELECT, false)]
    public void MonthCalendar_ReflectedSelectionNotification_OutsideLimits_RestoresBoundary(uint notification, bool belowMinimum)
    {
        using MonthCalendar calendar = new() { Visible = false, MinDate = s_firstDate, MaxDate = s_lastDate };
        DateTime midpoint = new(2024, 2, 1);
        calendar.SetDate(midpoint);
        Assert.NotEqual(IntPtr.Zero, calendar.Handle);
        List<(DateTime Start, DateTime End)> changes = [];
        List<(DateTime Start, DateTime End)> selectionsAtCommit = [];
        calendar.DateChanged += (_, e) => changes.Add((e.Start, e.End));
        calendar.DateSelected += (_, _) => selectionsAtCommit.Add((calendar.SelectionStart, calendar.SelectionEnd));

        DateTime start = belowMinimum ? s_firstDate.AddDays(-1) : midpoint;
        DateTime end = belowMinimum ? midpoint : s_lastDate.AddDays(1);
        ReflectSelectionNotification(calendar, notification, start, end);

        DateTime boundary = belowMinimum ? s_firstDate : s_lastDate;
        AssertSelectionAndNativeRange(calendar, boundary, boundary);
        Assert.Contains((boundary, boundary), changes);
        if (notification == PInvoke.MCN_SELECT)
        {
            Assert.Equal((boundary, boundary), Assert.Single(selectionsAtCommit));
        }
        else
        {
            Assert.Empty(selectionsAtCommit);
        }
    }

    private static void ReflectSelectionNotification(MonthCalendar calendar, uint code, DateTime start, DateTime end)
    {
        NMSELCHANGE notification = new()
        {
            nmhdr = new NMHDR { hwndFrom = (HWND)calendar.Handle, code = code },
            stSelStart = (SYSTEMTIME)start,
            stSelEnd = (SYSTEMTIME)end
        };

        PInvokeCore.SendMessage(calendar, MessageId.WM_REFLECT_NOTIFY, 0, ref notification);
    }

    private static void AssertSelection(MonthCalendar calendar, DateTime start, DateTime end)
    {
        Assert.Equal(start, calendar.SelectionStart);
        Assert.Equal(end, calendar.SelectionEnd);
        SelectionRange range = calendar.SelectionRange;
        Assert.Equal(start, range.Start);
        Assert.Equal(end, range.End);
    }

    private static void AssertSelectionAndNativeRange(MonthCalendar calendar, DateTime start, DateTime end)
    {
        AssertSelection(calendar, start, end);
        Span<SYSTEMTIME> range = stackalloc SYSTEMTIME[2];
        Assert.NotEqual(default, PInvokeCore.SendMessage(calendar, PInvoke.MCM_GETSELRANGE, 0, ref range[0]));
        Assert.Equal(start, new DateTime(range[0].wYear, range[0].wMonth, range[0].wDay));
        Assert.Equal(end, new DateTime(range[1].wYear, range[1].wMonth, range[1].wDay));
    }
}
