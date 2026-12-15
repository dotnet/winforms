// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;
using Windows.Win32.UI.Accessibility;
using static System.Windows.Forms.MonthCalendar;

namespace System.Windows.Forms.Tests.AccessibleObjects;

public class MonthCalendar_MonthCalendarAccessibleObjectTests
{
    [WinFormsFact]
    public void MonthCalendarAccessibleObject_ctor_ThrowsException_IfOwnerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new MonthCalendarAccessibleObject(null));
    }

    [WinFormsTheory]
    [InlineData("Test name", (int)UIA_CONTROLTYPE_ID.UIA_CalendarControlTypeId)]
    [InlineData(null, (int)UIA_CONTROLTYPE_ID.UIA_CalendarControlTypeId)]
    public void MonthCalendarAccessibleObject_ControlType_IsExpected_IfAccessibleRoleIsDefault(string name, int expected)
    {
        // UIA is less accessible than the test
        // so we have to use "int" type here for "expected" argument
        using MonthCalendar monthCalendar = new()
        {
            AccessibleName = name
        };
        // AccessibleRole is not set = Default

        int actual = (int)monthCalendar.AccessibilityObject.GetPropertyValue(UIA_PROPERTY_ID.UIA_ControlTypePropertyId);

        Assert.Equal(expected, actual);
        Assert.False(monthCalendar.IsHandleCreated);
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_Role_IsExpected_ByDefault()
    {
        using MonthCalendar monthCalendar = new();
        // AccessibleRole is not set = Default

        AccessibleRole actual = monthCalendar.AccessibilityObject.Role;

        Assert.Equal(AccessibleRole.Table, actual);
        Assert.False(monthCalendar.IsHandleCreated);
    }

    public static IEnumerable<TheoryDataRow<AccessibleRole>> MonthCalendarAccessibleObject_GetPropertyValue_ControlType_IsExpected_ForCustomRole_TestData()
    {
        Array roles = Enum.GetValues(typeof(AccessibleRole));

        foreach (AccessibleRole role in roles)
        {
            if (role == AccessibleRole.Default)
            {
                continue; // The test checks custom roles
            }

            yield return new(role);
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(MonthCalendarAccessibleObject_GetPropertyValue_ControlType_IsExpected_ForCustomRole_TestData))]
    public void MonthCalendarAccessibleObject_GetPropertyValue_ControlType_IsExpected_ForCustomRole(AccessibleRole role)
    {
        using MonthCalendar monthCalendar = new();
        monthCalendar.AccessibleRole = role;

        var actual = (UIA_CONTROLTYPE_ID)(int)monthCalendar.AccessibilityObject.GetPropertyValue(UIA_PROPERTY_ID.UIA_ControlTypePropertyId);
        UIA_CONTROLTYPE_ID expected = AccessibleRoleControlTypeMap.GetControlType(role);

        Assert.Equal(expected, actual);
        Assert.False(monthCalendar.IsHandleCreated);
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_GetPropertyValue_ReturnsExpected()
    {
        using MonthCalendar monthCalendar = new();
        DateTime dt = new(2000, 1, 1);
        monthCalendar.SetDate(dt);

        Assert.Equal(dt.ToLongDateString(), ((BSTR)monthCalendar.AccessibilityObject.GetPropertyValue(UIA_PROPERTY_ID.UIA_ValueValuePropertyId)).ToStringAndFree());
        Assert.Equal(AccessibleStates.None, (AccessibleStates)(int)monthCalendar.AccessibilityObject.GetPropertyValue(UIA_PROPERTY_ID.UIA_LegacyIAccessibleStatePropertyId));
        Assert.False(monthCalendar.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void MonthCalendarAccessibleObject_ShowToday_IsExpected(bool showToday)
    {
        using MonthCalendar monthCalendar = new();
        monthCalendar.ShowToday = showToday;
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        Assert.Equal(showToday, accessibleObject.ShowToday);
        Assert.False(monthCalendar.IsHandleCreated);
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_TodayDate_IsToday()
    {
        using MonthCalendar monthCalendar = new();
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        Assert.Equal(DateTime.Today, accessibleObject.TodayDate);
        Assert.False(monthCalendar.IsHandleCreated);
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_ColumnCount_IsMinusOne_IfHandleIsNotCreated()
    {
        using MonthCalendar monthCalendar = new();
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        Assert.False(monthCalendar.IsHandleCreated);
        Assert.Equal(-1, accessibleObject.ColumnCount);
    }

    public static IEnumerable<TheoryDataRow<DateTime>> MonthCalendarAccessibleObject_Date_ReturnsExpected_TestData()
    {
        yield return new(new DateTime(2000, 1, 1));
        yield return new(DateTime.Today);
    }

    [WinFormsTheory]
    [MemberData(nameof(MonthCalendarAccessibleObject_Date_ReturnsExpected_TestData))]
    public void MonthCalendarAccessibleObject_MinDate_IsExpected(DateTime minDate)
    {
        using MonthCalendar monthCalendar = new();
        monthCalendar.MinDate = minDate;
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        Assert.Equal(DateTimePicker.EffectiveMinDate(minDate), accessibleObject.MinDate);
        Assert.False(monthCalendar.IsHandleCreated);
    }

    [WinFormsTheory]
    [MemberData(nameof(MonthCalendarAccessibleObject_Date_ReturnsExpected_TestData))]
    public void MonthCalendarAccessibleObject_MaxDate_IsExpected(DateTime maxDate)
    {
        using MonthCalendar monthCalendar = new();
        monthCalendar.MaxDate = maxDate;
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        Assert.Equal(DateTimePicker.EffectiveMaxDate(maxDate), accessibleObject.MaxDate);
        Assert.False(monthCalendar.IsHandleCreated);
    }

    public static IEnumerable<TheoryDataRow<Day, DayOfWeek>> MonthCalendarAccessibleObject_CastDayToDayOfWeek_ReturnsExpected_TestData()
    {
        yield return new(Day.Monday, DayOfWeek.Monday);
        yield return new(Day.Tuesday, DayOfWeek.Tuesday);
        yield return new(Day.Wednesday, DayOfWeek.Wednesday);
        yield return new(Day.Thursday, DayOfWeek.Thursday);
        yield return new(Day.Friday, DayOfWeek.Friday);
        yield return new(Day.Saturday, DayOfWeek.Saturday);
        yield return new(Day.Sunday, DayOfWeek.Sunday);
        yield return new(Day.Default, DayOfWeek.Sunday);
    }

    [WinFormsTheory]
    [MemberData(nameof(MonthCalendarAccessibleObject_CastDayToDayOfWeek_ReturnsExpected_TestData))]
    public void MonthCalendarAccessibleObject_CastDayToDayOfWeek_IsExpected(Day day, DayOfWeek expected)
    {
        using MonthCalendar monthCalendar = new();
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        DayOfWeek actual = accessibleObject.TestAccessor.Dynamic.CastDayToDayOfWeek(day);

        Assert.Equal(expected, actual);
        Assert.False(monthCalendar.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void MonthCalendarAccessibleObject_GetDisplayRange_IsNull_IfHandleIsNotCreated(bool visible)
    {
        using MonthCalendar monthCalendar = new();
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        Assert.False(monthCalendar.IsHandleCreated);
        Assert.Null(accessibleObject.GetDisplayRange(visible));
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void MonthCalendarAccessibleObject_GetDisplayRange_IsExpected(bool visible)
    {
        using MonthCalendar monthCalendar = new();
        monthCalendar.CreateControl();
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        SelectionRange expected = monthCalendar.GetDisplayRange(visible);
        SelectionRange actual = accessibleObject.GetDisplayRange(visible);

        Assert.NotNull(actual);
        Assert.Equal(expected.Start, actual.Start);
        Assert.Equal(expected.End, actual.End);
        Assert.True(monthCalendar.IsHandleCreated);
    }

    [WinFormsTheory]
    [BoolData]
    [UseDefaultXunitCulture]
    public void MonthCalendarAccessibleObject_ElementProviderFromPoint_ReturnsDateCellAfterViewChanges(bool mirrored)
    {
        // Traverse the live grid before and after changing views, then hit the same cells by screen position.
        using MonthCalendar calendar = new()
        {
            FirstDayOfWeek = Day.Monday,
            RightToLeft = mirrored ? RightToLeft.Yes : RightToLeft.No,
            RightToLeftLayout = mirrored,
            Location = new(100, 80),
            ShowWeekNumbers = true
        };

        DateTime date = new(2021, 6, 16);
        calendar.SetDate(date);
        calendar.CreateControl();
        var root = (MonthCalendarAccessibleObject)calendar.AccessibilityObject;

        AssertMonthCell();
        AssertDateCell(MONTH_CALDENDAR_MESSAGES_VIEW.MCMV_YEAR, new(2021, 11, 1), new(2021, 11, 30), "November 2021");
        AssertDateCell(MONTH_CALDENDAR_MESSAGES_VIEW.MCMV_DECADE, new(2029, 1, 1), new(2029, 12, 31), "2029");
        AssertDateCell(MONTH_CALDENDAR_MESSAGES_VIEW.MCMV_CENTURY, new(2090, 1, 1), new(2099, 12, 31), "2090 - 2099");

        SetView(MONTH_CALDENDAR_MESSAGES_VIEW.MCMV_MONTH);
        var restoredPane = Assert.IsType<CalendarAccessibleObject>(root.GetItem(0, 0));
        CalendarBodyAccessibleObject restoredBody = restoredPane.CalendarBodyAccessibleObject;
        var restoredFirstRow = Assert.IsType<CalendarRowAccessibleObject>(restoredBody.FragmentNavigate(NavigateDirection.NavigateDirection_FirstChild));
        Assert.Equal(-1, restoredFirstRow.Row);
        var restoredCell = Assert.IsType<CalendarCellAccessibleObject>(restoredBody.GetItem(2, 2));
        Assert.Same(restoredCell, HitTestAtCenter(root, GetNativePartBounds(calendar, MCGRIDINFO_PART.MCGIP_CALENDARCELL, 2, 2)));

        // Returning to month view can keep the date reached in the larger view.
        calendar.SetDate(date);
        AssertMonthCell();

        void AssertDateCell(MONTH_CALDENDAR_MESSAGES_VIEW view, DateTime start, DateTime end, string name)
        {
            const int Row = 2;
            const int Column = 2;
            SetView(view);

            Assert.Equal(view, root.CalendarView);
            var pane = Assert.IsType<CalendarAccessibleObject>(root.GetItem(0, 0));
            var body = Assert.IsType<CalendarBodyAccessibleObject>(pane.FragmentNavigate(NavigateDirection.NavigateDirection_LastChild));
            var row = Assert.IsType<CalendarRowAccessibleObject>(body.FragmentNavigate(NavigateDirection.NavigateDirection_FirstChild));
            int firstRow = view == MONTH_CALDENDAR_MESSAGES_VIEW.MCMV_MONTH ? -1 : 0;
            Assert.Equal(firstRow, row.Row);

            for (int i = firstRow; i < Row; i++)
            {
                row = Assert.IsType<CalendarRowAccessibleObject>(row.FragmentNavigate(NavigateDirection.NavigateDirection_NextSibling));
            }

            var cell = Assert.IsAssignableFrom<CalendarCellAccessibleObject>(row.FragmentNavigate(NavigateDirection.NavigateDirection_FirstChild));
            if (view == MONTH_CALDENDAR_MESSAGES_VIEW.MCMV_MONTH)
            {
                Assert.IsType<CalendarWeekNumberCellAccessibleObject>(cell);
                cell = Assert.IsType<CalendarCellAccessibleObject>(cell.FragmentNavigate(NavigateDirection.NavigateDirection_NextSibling));
            }
            else
            {
                Assert.IsType<CalendarCellAccessibleObject>(cell);
                Assert.Null(body.GetColumnHeaders());
                Assert.Null(body.GetRowHeaders());
            }

            Assert.Equal(0, cell.Column);
            for (int column = 0; column < Column; column++)
            {
                cell = Assert.IsType<CalendarCellAccessibleObject>(cell.FragmentNavigate(NavigateDirection.NavigateDirection_NextSibling));
            }

            Assert.Same(cell, body.GetItem(Row, Column));

            SelectionRange range = Assert.IsType<SelectionRange>(cell.DateRange);
            Assert.Equal(start, range.Start.Date);
            Assert.Equal(end, range.End.Date);
            Assert.Equal(name, cell.Name);

            Rectangle bounds = GetNativePartBounds(calendar, MCGRIDINFO_PART.MCGIP_CALENDARCELL, Row, Column);
            Assert.Equal(bounds, cell.Bounds);
            Assert.True(body.Bounds.Contains(bounds));
            Assert.Same(cell, HitTestAtCenter(root, bounds));
        }

        void AssertMonthCell()
            => AssertDateCell(MONTH_CALDENDAR_MESSAGES_VIEW.MCMV_MONTH, date, date, "Wednesday, June 16, 2021");

        void SetView(MONTH_CALDENDAR_MESSAGES_VIEW view)
        {
            if (root.CalendarView != view)
            {
                Assert.NotEqual(0, (nint)PInvokeCore.SendMessage(calendar, PInvoke.MCM_SETCURRENTVIEW, 0, (nint)view));
                // The control refreshes the display range during paint outside month view.
                PInvokeCore.SendMessage(calendar, PInvokeCore.WM_PAINT);
            }
        }
    }

    [WinFormsTheory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [UseDefaultXunitCulture]
    public void MonthCalendarAccessibleObject_ElementProviderFromPoint_ReturnsMonthPartsAfterMirroring(bool showWeekNumbers, bool showToday)
    {
        // Mirroring moves the navigation buttons, but each still resolves to the same named action.
        // Week numbers and the Today link are exposed only when requested.
        DateTime today = new(2021, 6, 16);
        using MonthCalendar calendar = new()
        {
            FirstDayOfWeek = Day.Monday,
            RightToLeft = RightToLeft.Yes,
            Location = new(100, 80),
            ShowToday = showToday,
            ShowWeekNumbers = showWeekNumbers,
            TodayDate = today
        };

        calendar.SetDate(today);
        calendar.CreateControl();

        AssertMonthParts(mirrored: false);
        calendar.RightToLeftLayout = true;
        AssertMonthParts(mirrored: true);

        void AssertMonthParts(bool mirrored)
        {
            var root = Assert.IsType<MonthCalendarAccessibleObject>(calendar.AccessibilityObject);
            Rectangle windowBounds = GetNativeWindowBounds(calendar);
            var previous = Assert.IsType<CalendarPreviousButtonAccessibleObject>(root.FragmentNavigate(NavigateDirection.NavigateDirection_FirstChild));
            var next = Assert.IsType<CalendarNextButtonAccessibleObject>(previous.FragmentNavigate(NavigateDirection.NavigateDirection_NextSibling));
            Rectangle previousBounds = AssertPart(previous, MCGRIDINFO_PART.MCGIP_PREV, SR.MonthCalendarPreviousButtonAccessibleName);
            Rectangle nextBounds = AssertPart(next, MCGRIDINFO_PART.MCGIP_NEXT, SR.MonthCalendarNextButtonAccessibleName);
            Assert.True(mirrored ? nextBounds.Right <= previousBounds.Left : previousBounds.Right <= nextBounds.Left);

            var pane = Assert.IsType<CalendarAccessibleObject>(next.FragmentNavigate(NavigateDirection.NavigateDirection_NextSibling));
            var header = Assert.IsType<CalendarHeaderAccessibleObject>(pane.FragmentNavigate(NavigateDirection.NavigateDirection_FirstChild));
            AssertPart(header, MCGRIDINFO_PART.MCGIP_CALENDARHEADER, pane.Name);

            var body = Assert.IsType<CalendarBodyAccessibleObject>(pane.FragmentNavigate(NavigateDirection.NavigateDirection_LastChild));
            const int June14WeekRow = 2;
            if (showWeekNumbers)
            {
                var weekNumber = Assert.IsType<CalendarWeekNumberCellAccessibleObject>(body.GetItem(June14WeekRow, -1));
                Assert.Same(weekNumber, body.GetRowHeaders()[June14WeekRow]);
                Rectangle weekBounds = AssertPart(
                    weekNumber,
                    MCGRIDINFO_PART.MCGIP_CALENDARCELL,
                    string.Format(SR.MonthCalendarWeekNumberDescription, 25),
                    June14WeekRow,
                    -1);

                var monday = Assert.IsType<CalendarCellAccessibleObject>(weekNumber.FragmentNavigate(NavigateDirection.NavigateDirection_NextSibling));
                Assert.Equal(new DateTime(2021, 6, 14), monday.DateRange.Start.Date);
                Assert.True(mirrored ? monday.Bounds.Right <= weekBounds.Left : weekBounds.Right <= monday.Bounds.Left);
            }
            else
            {
                Assert.Null(body.GetItem(June14WeekRow, -1));
                Assert.Null(body.GetRowHeaders());
            }

            if (showToday)
            {
                var todayLink = Assert.IsType<CalendarTodayLinkAccessibleObject>(root.FragmentNavigate(NavigateDirection.NavigateDirection_LastChild));
                AssertPart(todayLink, MCGRIDINFO_PART.MCGIP_FOOTER, string.Format(SR.MonthCalendarTodayButtonAccessibleName, today.ToShortDateString()));
            }
            else
            {
                Assert.Same(pane, root.FragmentNavigate(NavigateDirection.NavigateDirection_LastChild));
            }

            Assert.Same(root, root.ElementProviderFromPoint(windowBounds.Left - 1, windowBounds.Top - 1));

            Rectangle AssertPart(AccessibleObject part, MCGRIDINFO_PART nativePart, string expectedName, int row = 0, int column = 0)
            {
                Rectangle bounds = GetNativePartBounds(calendar, nativePart, row, column);
                Assert.Equal(bounds, part.Bounds);
                Assert.True(windowBounds.Contains(bounds), $"{nativePart} bounds {bounds} are outside the calendar window {windowBounds}.");
                Assert.Equal(expectedName, part.Name);
                Assert.Same(part, HitTestAtCenter(root, bounds));

                return bounds;
            }
        }
    }

    private static unsafe Rectangle GetNativePartBounds(MonthCalendar calendar, MCGRIDINFO_PART part, int row, int column)
    {
        MCGRIDINFO gridInfo = new()
        {
            cbSize = (uint)sizeof(MCGRIDINFO),
            dwPart = part,
            dwFlags = MCGRIDINFO_FLAGS.MCGIF_RECT,
            iRow = row,
            iCol = column
        };

        Assert.NotEqual(0, (nint)PInvokeCore.SendMessage(calendar, PInvoke.MCM_GETCALENDARGRIDINFO, 0, ref gridInfo));
        Rectangle bounds = calendar.RectangleToScreen(gridInfo.rc);
        Assert.True(bounds.Width > 0 && bounds.Height > 0);

        return bounds;
    }

    private static IRawElementProviderFragment.Interface HitTestAtCenter(MonthCalendarAccessibleObject root, Rectangle bounds)
        => root.ElementProviderFromPoint(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);

    private static Rectangle GetNativeWindowBounds(MonthCalendar calendar)
    {
        Assert.True(PInvokeCore.GetWindowRect(calendar.HWND, out RECT bounds));

        return bounds;
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_FragmentNavigate_Parent_Returns_Expected()
    {
        using MonthCalendar monthCalendar = new();
        MonthCalendarAccessibleObject accessibleObject = new(monthCalendar);

        Assert.Null(accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_Parent));
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_FragmentNavigate_Sibling_Returns_Expected()
    {
        using MonthCalendar monthCalendar = new();
        MonthCalendarAccessibleObject accessibleObject = new(monthCalendar);

        Assert.Null(accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_PreviousSibling));
        Assert.Null(accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_NextSibling));
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_FragmentNavigate_FirstChild_Returns_Expected()
    {
        using MonthCalendar monthCalendar = new();
        MonthCalendarAccessibleObject accessibleObject = new(monthCalendar);

        AccessibleObject previousButton = accessibleObject.PreviousButtonAccessibleObject;

        Assert.Equal(previousButton, accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_FirstChild));
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_FragmentNavigate_LastChild_Returns_Expected()
    {
        using MonthCalendar monthCalendar = new();
        MonthCalendarAccessibleObject accessibleObject = new(monthCalendar);

        AccessibleObject todayLink = accessibleObject.TodayLinkAccessibleObject;

        Assert.Equal(todayLink, accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_LastChild));
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_FragmentNavigate_LastChild_Returns_Expected_IfTodayLinkHidden()
    {
        using MonthCalendar monthCalendar = new() { ShowToday = false };
        MonthCalendarAccessibleObject accessibleObject = new(monthCalendar);

        AccessibleObject lastCalendar = accessibleObject.CalendarsAccessibleObjects?.Last?.Value;

        Assert.Equal(lastCalendar, accessibleObject.FragmentNavigate(NavigateDirection.NavigateDirection_LastChild));
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_TodayDate_ReturnsOwnerTodayDate_IfOwnerIsNotNull()
    {
        using MonthCalendar monthCalendar = new();
        DateTime expectedTodayDate = new(2023, 1, 1);
        monthCalendar.TodayDate = expectedTodayDate;
        var accessibleObject = new MonthCalendarAccessibleObject(monthCalendar);

        accessibleObject.TodayDate.Should().Be(expectedTodayDate);
    }

    [WinFormsTheory]
    [BoolData]
    public void MonthCalendarAccessibleObject_ShowWeekNumbers_IsExpected(bool showWeekNumbers)
    {
        using MonthCalendar monthCalendar = new();
        monthCalendar.ShowWeekNumbers = showWeekNumbers;
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        accessibleObject.ShowWeekNumbers.Should().Be(showWeekNumbers);
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_FirstDayOfWeek_ReturnsExpected()
    {
        using MonthCalendar monthCalendar = new();
        monthCalendar.FirstDayOfWeek = Day.Monday;
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        accessibleObject.FirstDayOfWeek.Should().Be(DayOfWeek.Monday);
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_Constructor_InitializesPropertiesCorrectly()
    {
        using MonthCalendar monthCalendar = new();
        MonthCalendarAccessibleObject accessibleObject = new(monthCalendar);

        accessibleObject.GetColumnHeaders().Should().BeNull();
        accessibleObject.RowCount.Should().Be(0);
        accessibleObject.CalendarsAccessibleObjects.Should().BeNull();
        monthCalendar.IsHandleCreated.Should().BeFalse();
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_GetFocus_ReturnsFocusedCell()
    {
        using MonthCalendar monthCalendar = new();
        monthCalendar.CreateControl();
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        DateTime focusedDate = new(2023, 10, 1);
        monthCalendar.SetDate(focusedDate);

        var focusedCell = accessibleObject.FocusedCell;
        var focus = accessibleObject.GetFocus();

        focus.Should().Be(focusedCell);
        monthCalendar.IsHandleCreated.Should().BeTrue();
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_GetFocus_ReturnsNull_IfNoFocusedCell()
    {
        using MonthCalendar monthCalendar = new();

        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;
        var focus = accessibleObject.GetFocus();

        focus.Should().BeNull();
    }

    [WinFormsFact]
    public void CanGetHelpInternal_ShouldBeFalse()
    {
        using MonthCalendar monthCalendar = new();
        MonthCalendarAccessibleObject accessibleObject = new(monthCalendar);

        accessibleObject.CanGetHelpInternal.Should().BeFalse();
        monthCalendar.IsHandleCreated.Should().BeFalse();
    }

    [WinFormsTheory]
    [BoolData]
    public void MonthCalendarAccessibleObject_IsEnabled_ReturnsExpected(bool enabled)
    {
        using MonthCalendar monthCalendar = new();
        monthCalendar.Enabled = enabled;
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        accessibleObject.IsEnabled.Should().Be(enabled);
    }

    [WinFormsTheory]
    [BoolData]
    public void MonthCalendarAccessibleObject_RowOrColumnMajor_ReturnsExpected(bool createControl)
    {
        using MonthCalendar monthCalendar = new();
        if (createControl)
        {
            monthCalendar.CreateControl();
        }

        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        accessibleObject.RowOrColumnMajor.Should().Be(RowOrColumnMajor.RowOrColumnMajor_RowMajor);
        monthCalendar.IsHandleCreated.Should().Be(createControl);
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_SelectionRange_ReturnsExpected_IfHandleIsCreated()
    {
        // A multiday selection exposes both endpoints and collapses to one date when reset.
        using MonthCalendar monthCalendar = new() { FirstDayOfWeek = Day.Monday };
        DateTime start = new(2021, 6, 16);
        DateTime end = new(2021, 6, 19);
        monthCalendar.SetSelectionRange(start, end);
        monthCalendar.CreateControl();
        var accessibleObject = (MonthCalendarAccessibleObject)monthCalendar.AccessibilityObject;

        Assert.Equal(start, accessibleObject.SelectionRange.Start);
        Assert.Equal(end, accessibleObject.SelectionRange.End);
        Assert.Equal($"{start:D} - {end:D}", GetAccessibleValue());
        AssertCellSelection(1, start.AddDays(-1), selected: false);
        AssertCellSelection(2, start, selected: true);
        AssertCellSelection(5, end, selected: true);

        monthCalendar.SetDate(end);

        Assert.Equal(end, accessibleObject.SelectionRange.Start);
        Assert.Equal(end, accessibleObject.SelectionRange.End);
        Assert.Equal(end.ToLongDateString(), GetAccessibleValue());
        AssertCellSelection(2, start, selected: false);
        AssertCellSelection(5, end, selected: true);
        Assert.True(monthCalendar.IsHandleCreated);

        string GetAccessibleValue()
            => ((BSTR)accessibleObject.GetPropertyValue(UIA_PROPERTY_ID.UIA_ValueValuePropertyId)).ToStringAndFree();

        void AssertCellSelection(int column, DateTime date, bool selected)
        {
            var pane = Assert.IsType<CalendarAccessibleObject>(accessibleObject.GetItem(0, 0));
            var cell = Assert.IsType<CalendarCellAccessibleObject>(pane.CalendarBodyAccessibleObject.GetItem(2, column));
            Assert.Equal(date, cell.DateRange.Start.Date);
            Assert.Equal(selected, (cell.State & AccessibleStates.Selected) != 0);
        }
    }

    [WinFormsFact]
    public void MonthCalendarAccessibleObject_FocusedCell_Validation_WhenOwnerHasFocusedDate()
    {
        using MonthCalendar calendar = new();
        calendar.CreateControl();
        MonthCalendarAccessibleObject accessibleObject = new(calendar);

        calendar.SetDate(DateTime.Today);
        var focusedCellAfterSetDate = accessibleObject.FocusedCell;
        focusedCellAfterSetDate.Should().NotBeNull();
        focusedCellAfterSetDate.DateRange.Start.Date.Should().Be(DateTime.Today);

        var focusedCellAfterSecondCall = accessibleObject.FocusedCell;
        focusedCellAfterSetDate.Should().BeSameAs(focusedCellAfterSecondCall);
    }
}
