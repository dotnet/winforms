// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using Windows.Win32.UI.Accessibility;
using static System.Windows.Forms.DateTimePicker;

namespace System.Windows.Forms.Tests;

public class DateTimePickerDropDownAndLayoutTests
{
    private static readonly DateTime s_value = new(2021, 6, 15, 10, 30, 0);

    public static TheoryData<RightToLeft, bool> DropDownLayoutData => new()
    {
        { RightToLeft.No, false },
        { RightToLeft.No, true },
        { RightToLeft.Yes, false },
        { RightToLeft.Yes, true }
    };

    // Scenario: the native control notifies that its calendar opened and later closed. DropDown and CloseUp must
    // bracket that interaction in order, the accessibility state must follow it, and neither notification may change
    // the selected value or check state. With mirroring on, opening must tolerate the calendar not being available.
    [WinFormsTheory]
    [MemberData(nameof(DropDownLayoutData))]
    public void DateTimePicker_DropDownAndCloseUpNotifications_BracketCalendarInteraction(
        RightToLeft rightToLeft,
        bool rightToLeftLayout)
    {
        using SubDateTimePicker control = new()
        {
            RightToLeft = rightToLeft,
            RightToLeftLayout = rightToLeftLayout,
            ShowCheckBox = true,
            Value = s_value,
            Checked = false
        };

        control.CreateControl();
        var accessibleObject = (DateTimePickerAccessibleObject)control.AccessibilityObject;
        List<string> events = [];
        control.DropDown += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            e.Should().BeSameAs(EventArgs.Empty);
            events.Add(nameof(control.DropDown));
        };

        control.CloseUp += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            e.Should().BeSameAs(EventArgs.Empty);
            events.Add(nameof(control.CloseUp));
        };

        accessibleObject.ExpandCollapseState.Should().Be(ExpandCollapseState.ExpandCollapseState_Collapsed);

        control.SendNotification(PInvoke.DTN_DROPDOWN);

        events.Should().Equal(nameof(control.DropDown));
        accessibleObject.ExpandCollapseState.Should().Be(ExpandCollapseState.ExpandCollapseState_Expanded);
        control.Value.Should().Be(s_value);
        control.Checked.Should().BeFalse();

        control.SendNotification(PInvoke.DTN_CLOSEUP);

        events.Should().Equal(nameof(control.DropDown), nameof(control.CloseUp));
        accessibleObject.ExpandCollapseState.Should().Be(ExpandCollapseState.ExpandCollapseState_Collapsed);
        control.Value.Should().Be(s_value);
        control.Checked.Should().BeFalse();
    }

    // Scenario: other notification codes reflected to the control must not be mistaken for the calendar opening or
    // closing.
    [WinFormsFact]
    public void DateTimePicker_UnrelatedNotification_DoesNotRaiseDropDownOrCloseUp()
    {
        using SubDateTimePicker control = new();
        control.CreateControl();
        int dropDownCount = 0;
        int closeUpCount = 0;
        control.DropDown += (sender, e) => dropDownCount++;
        control.CloseUp += (sender, e) => closeUpCount++;

        control.SendNotification(PInvoke.DTN_USERSTRING);
        control.SendNotification(PInvoke.NM_CLICK);

        dropDownCount.Should().Be(0);
        closeUpCount.Should().Be(0);
    }

    public static TheoryData<RightToLeft, bool, bool> MirroringStyleData => new()
    {
        { RightToLeft.No, false, false },
        { RightToLeft.No, true, false },
        { RightToLeft.Yes, false, false },
        { RightToLeft.Yes, true, true }
    };

    // Scenario: mirroring is requested only when the control is right-to-left and RightToLeftLayout is on. The
    // creation parameters and the native window must agree, and mirroring replaces the reading-order styles.
    [WinFormsTheory]
    [MemberData(nameof(MirroringStyleData))]
    public void DateTimePicker_RightToLeftLayout_MirrorsWindowOnlyWhenRightToLeft(
        RightToLeft rightToLeft,
        bool rightToLeftLayout,
        bool expectMirrored)
    {
        using SubDateTimePicker control = new()
        {
            RightToLeft = rightToLeft,
            RightToLeftLayout = rightToLeftLayout
        };

        WINDOW_EX_STYLE createExStyle = (WINDOW_EX_STYLE)control.CreateParams.ExStyle;
        createExStyle.HasFlag(WINDOW_EX_STYLE.WS_EX_LAYOUTRTL).Should().Be(expectMirrored);
        if (expectMirrored)
        {
            (createExStyle & (WINDOW_EX_STYLE.WS_EX_RTLREADING | WINDOW_EX_STYLE.WS_EX_RIGHT | WINDOW_EX_STYLE.WS_EX_LEFTSCROLLBAR))
                .Should().Be((WINDOW_EX_STYLE)0);
        }
        else if (rightToLeft == RightToLeft.Yes)
        {
            createExStyle.HasFlag(WINDOW_EX_STYLE.WS_EX_RTLREADING).Should().BeTrue();
        }

        control.CreateControl();

        GetNativeExStyle(control).HasFlag(WINDOW_EX_STYLE.WS_EX_LAYOUTRTL).Should().Be(expectMirrored);
    }

    // Scenario: a picker that inherits right-to-left from its parent is mirrored when RightToLeftLayout is on. When the
    // live parent switches direction, the picker's window is rebuilt to follow it without losing the value or check
    // state.
    [WinFormsTheory]
    [InlineData(RightToLeft.Yes, RightToLeft.No)]
    [InlineData(RightToLeft.No, RightToLeft.Yes)]
    public void DateTimePicker_RightToLeftLayout_InheritedRightToLeftChange_UpdatesMirroring(
        RightToLeft initialParentRightToLeft,
        RightToLeft changedParentRightToLeft)
    {
        using Control parent = new() { RightToLeft = initialParentRightToLeft };
        using SubDateTimePicker control = new()
        {
            RightToLeftLayout = true,
            ShowCheckBox = true,
            Value = s_value,
            Checked = false
        };

        parent.Controls.Add(control);

        control.RightToLeft.Should().Be(initialParentRightToLeft);
        ((WINDOW_EX_STYLE)control.CreateParams.ExStyle).HasFlag(WINDOW_EX_STYLE.WS_EX_LAYOUTRTL)
            .Should().Be(initialParentRightToLeft == RightToLeft.Yes);

        parent.CreateControl();
        control.CreateControl();
        GetNativeExStyle(control).HasFlag(WINDOW_EX_STYLE.WS_EX_LAYOUTRTL).Should().Be(initialParentRightToLeft == RightToLeft.Yes);
        int handleCreatedCount = 0;
        control.HandleCreated += (sender, e) => handleCreatedCount++;

        parent.RightToLeft = changedParentRightToLeft;

        control.RightToLeft.Should().Be(changedParentRightToLeft);
        handleCreatedCount.Should().BeGreaterThan(0);
        GetNativeExStyle(control).HasFlag(WINDOW_EX_STYLE.WS_EX_LAYOUTRTL).Should().Be(changedParentRightToLeft == RightToLeft.Yes);
        control.Value.Should().Be(s_value);
        control.Checked.Should().BeFalse();
    }

    public static TheoryData<RightToLeft, bool> LayoutToggleData => new()
    {
        { RightToLeft.Yes, true },
        { RightToLeft.Yes, false },
        { RightToLeft.No, true },
        { RightToLeft.No, false }
    };

    // Scenario: toggling RightToLeftLayout on a live right-to-left control rebuilds the native window so mirroring
    // takes effect, while a left-to-right control keeps its window. Either way the value and check state survive.
    [WinFormsTheory]
    [MemberData(nameof(LayoutToggleData))]
    public void DateTimePicker_RightToLeftLayout_ToggleWithHandle_PreservesValueAndCheckedState(
        RightToLeft rightToLeft,
        bool isChecked)
    {
        using SubDateTimePicker control = new()
        {
            RightToLeft = rightToLeft,
            ShowCheckBox = true,
            Value = s_value,
            Checked = isChecked
        };

        control.CreateControl();
        int handleCreatedCount = 0;
        int layoutChangedCount = 0;
        control.HandleCreated += (sender, e) => handleCreatedCount++;
        control.RightToLeftLayoutChanged += (sender, e) => layoutChangedCount++;
        int expectedRecreations = rightToLeft == RightToLeft.Yes ? 1 : 0;

        control.RightToLeftLayout = true;

        layoutChangedCount.Should().Be(1);
        handleCreatedCount.Should().Be(expectedRecreations);
        control.IsHandleCreated.Should().BeTrue();
        GetNativeExStyle(control).HasFlag(WINDOW_EX_STYLE.WS_EX_LAYOUTRTL).Should().Be(rightToLeft == RightToLeft.Yes);
        control.Value.Should().Be(s_value);
        control.Checked.Should().Be(isChecked);
        GetNativeTime(control, out SYSTEMTIME nativeTime).Should().Be(
            isChecked ? NMDATETIMECHANGE_FLAGS.GDT_VALID : NMDATETIMECHANGE_FLAGS.GDT_NONE);
        if (isChecked)
        {
            ToDateTime(nativeTime).Should().Be(s_value);
        }

        // Setting the same value again is a no-op.
        control.RightToLeftLayout = true;
        layoutChangedCount.Should().Be(1);
        handleCreatedCount.Should().Be(expectedRecreations);

        control.RightToLeftLayout = false;

        layoutChangedCount.Should().Be(2);
        handleCreatedCount.Should().Be(expectedRecreations * 2);
        GetNativeExStyle(control).HasFlag(WINDOW_EX_STYLE.WS_EX_LAYOUTRTL).Should().BeFalse();
        control.Value.Should().Be(s_value);
        control.Checked.Should().Be(isChecked);
    }

    public static TheoryData<string, uint> CalendarColorData => new()
    {
        { nameof(DateTimePicker.CalendarForeColor), PInvoke.MCSC_TEXT },
        { nameof(DateTimePicker.CalendarMonthBackground), PInvoke.MCSC_MONTHBK },
        { nameof(DateTimePicker.CalendarTitleBackColor), PInvoke.MCSC_TITLEBK },
        { nameof(DateTimePicker.CalendarTitleForeColor), PInvoke.MCSC_TITLETEXT },
        { nameof(DateTimePicker.CalendarTrailingForeColor), PInvoke.MCSC_TRAILINGTEXT }
    };

    // Scenario: a calendar color set before or after the native window exists reaches the native calendar and is
    // reapplied when the window is recreated, without disturbing the value or check state.
    [WinFormsTheory]
    [MemberData(nameof(CalendarColorData))]
    public void DateTimePicker_CalendarColor_AppliedToNativeCalendarAndSurvivesHandleRecreation(
        string propertyName,
        uint colorIndex)
    {
        PropertyDescriptor property = TypeDescriptor.GetProperties(typeof(DateTimePicker))[propertyName]!;
        using SubDateTimePicker control = new()
        {
            ShowCheckBox = true,
            Value = s_value,
            Checked = false
        };

        property.SetValue(control, Color.Red);
        control.CreateControl();

        GetNativeColor(control, colorIndex).Should().Be(ColorTranslator.ToWin32(Color.Red));

        property.SetValue(control, Color.Blue);

        property.GetValue(control).Should().Be(Color.Blue);
        GetNativeColor(control, colorIndex).Should().Be(ColorTranslator.ToWin32(Color.Blue));

        control.RecreateHandle();

        control.IsHandleCreated.Should().BeTrue();
        GetNativeColor(control, colorIndex).Should().Be(ColorTranslator.ToWin32(Color.Blue));
        control.Value.Should().Be(s_value);
        control.Checked.Should().BeFalse();
    }

    private static readonly string[] s_calendarColorProperties =
    [
        nameof(DateTimePicker.CalendarForeColor),
        nameof(DateTimePicker.CalendarMonthBackground),
        nameof(DateTimePicker.CalendarTitleBackColor),
        nameof(DateTimePicker.CalendarTitleForeColor),
        nameof(DateTimePicker.CalendarTrailingForeColor)
    ];

    public static TheoryData<string> CalendarResettablePropertyData => new(s_calendarColorProperties);

    // Scenario: resetting one calendar color in a designer restores that color to its default, stops it from being
    // serialized, and leaves every other calendar color unchanged.
    [WinFormsTheory]
    [MemberData(nameof(CalendarResettablePropertyData))]
    public void DateTimePicker_CalendarColor_ResetValue_RestoresOnlyThatColor(string propertyName)
    {
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(typeof(DateTimePicker));
        PropertyDescriptor property = properties[propertyName]!;
        using DateTimePicker control = new();
        Dictionary<string, object?> defaults = s_calendarColorProperties.ToDictionary(
            name => name,
            name => properties[name]!.GetValue(control));

        property.ShouldSerializeValue(control).Should().BeFalse();
        property.CanResetValue(control).Should().BeFalse();

        foreach (string name in defaults.Keys)
        {
            properties[name]!.SetValue(control, Color.Red);
        }

        property.ShouldSerializeValue(control).Should().BeTrue();
        property.CanResetValue(control).Should().BeTrue();

        property.ResetValue(control);

        property.GetValue(control).Should().Be(defaults[propertyName]);
        property.ShouldSerializeValue(control).Should().BeFalse();
        foreach (string name in defaults.Keys.Where(name => name != propertyName))
        {
            properties[name]!.GetValue(control).Should().Be(Color.Red, because: $"resetting {propertyName} must not change {name}");
        }
    }

    // Scenario: an explicit calendar font is sent to the native calendar, survives window recreation, and is not
    // replaced when the control font changes. Clearing it makes the calendar follow the control font again.
    [WinFormsFact]
    public void DateTimePicker_CalendarFont_AppliedToNativeCalendarAndFollowsControlFontWhenCleared()
    {
        using Font calendarFont = new("Times New Roman", 12f);
        using Font controlFont = new("Arial", 10f);
        using SubDateTimePicker control = new()
        {
            ShowCheckBox = true,
            Value = s_value,
            Checked = true,
            CalendarFont = calendarFont
        };

        control.CreateControl();

        GetNativeCalendarFont(control).Should().Be(GetFontIdentity(calendarFont));

        control.RecreateHandle();

        GetNativeCalendarFont(control).Should().Be(GetFontIdentity(calendarFont));
        control.Value.Should().Be(s_value);
        control.Checked.Should().BeTrue();

        control.Font = controlFont;

        control.CalendarFont.Should().BeSameAs(calendarFont);
        GetNativeCalendarFont(control).Should().Be(GetFontIdentity(calendarFont));

        control.CalendarFont = null;

        control.CalendarFont.Should().BeSameAs(controlFont);
        GetNativeCalendarFont(control).Should().Be(GetFontIdentity(controlFont));

        PropertyDescriptor property = TypeDescriptor.GetProperties(typeof(DateTimePicker))[nameof(DateTimePicker.CalendarFont)]!;
        property.ShouldSerializeValue(control).Should().BeFalse();
        control.CalendarFont = calendarFont;
        GetNativeCalendarFont(control).Should().Be(GetFontIdentity(calendarFont));
        property.ShouldSerializeValue(control).Should().BeTrue();
        property.ResetValue(control);
        control.CalendarFont.Should().BeSameAs(controlFont);
        GetNativeCalendarFont(control).Should().Be(GetFontIdentity(controlFont));
    }

    public static TheoryData<string> CalendarData => new()
    {
        nameof(GregorianCalendar),
        nameof(UmAlQuraCalendar),
        nameof(JapaneseCalendar)
    };

    // Scenario: the selectable range is limited to what both the control and the current culture's calendar
    // support. The extremes are accepted, anything beyond them is rejected, and the native control receives the same
    // limits, including an application-narrowed range, both on creation and after recreation.
    [WinFormsTheory]
    [MemberData(nameof(CalendarData))]
    public void DateTimePicker_RangeExtremes_UseCalendarSupportedLimitsInNativeControl(string calendarName)
    {
        Calendar calendar = calendarName switch
        {
            nameof(UmAlQuraCalendar) => new UmAlQuraCalendar(),
            nameof(JapaneseCalendar) => new JapaneseCalendar(),
            _ => new GregorianCalendar()
        };

        DateTime expectedMin = calendar.MinSupportedDateTime.Year < 1753 ? MinDateTime : calendar.MinSupportedDateTime;
        DateTime expectedMax = calendar.MaxSupportedDateTime.Year > MaxDateTime.Year ? MaxDateTime : calendar.MaxSupportedDateTime;

        using ThreadCultureChange culture = new(new CalendarCulture(calendar));
        using SubDateTimePicker control = new();

        MinimumDateTime.Should().Be(expectedMin);
        MaximumDateTime.Should().Be(expectedMax);
        control.MinDate.Should().Be(expectedMin);
        control.MaxDate.Should().Be(expectedMax);

        control.CreateControl();
        AssertNativeRange(control, expectedMin, expectedMax);

        Action setMinBelowLimit = () => control.MinDate = expectedMin.AddDays(-1);
        Action setMaxAboveLimit = () => control.MaxDate = expectedMax.AddDays(1);
        Action setValueBelowLimit = () => control.Value = expectedMin.AddDays(-1);
        setMinBelowLimit.Should().Throw<ArgumentOutOfRangeException>();
        setMaxAboveLimit.Should().Throw<ArgumentOutOfRangeException>();
        setValueBelowLimit.Should().Throw<ArgumentOutOfRangeException>();
        control.MinDate.Should().Be(expectedMin);
        control.MaxDate.Should().Be(expectedMax);

        control.MinDate = expectedMin.AddDays(1);
        control.MaxDate = expectedMax.AddDays(-1);
        AssertNativeRange(control, expectedMin.AddDays(1), expectedMax.AddDays(-1));

        control.RecreateHandle();

        control.IsHandleCreated.Should().BeTrue();
        AssertNativeRange(control, expectedMin.AddDays(1), expectedMax.AddDays(-1));

        control.MinDate = expectedMin;
        control.MaxDate = expectedMax;
        control.RecreateHandle();

        AssertNativeRange(control, expectedMin, expectedMax);
    }

    private static void AssertNativeRange(DateTimePicker control, DateTime expectedMin, DateTime expectedMax)
    {
        Span<SYSTEMTIME> range = stackalloc SYSTEMTIME[2];
        uint flags = (uint)PInvokeCore.SendMessage(control, PInvoke.DTM_GETRANGE, 0, ref range[0]);

        flags.Should().Be(PInvoke.GDTR_MIN | PInvoke.GDTR_MAX);
        ToDateTime(range[0]).Should().BeCloseTo(expectedMin, TimeSpan.FromMilliseconds(1));
        ToDateTime(range[1]).Should().BeCloseTo(expectedMax, TimeSpan.FromMilliseconds(1));
    }

    private static WINDOW_EX_STYLE GetNativeExStyle(DateTimePicker control) =>
        (WINDOW_EX_STYLE)PInvokeCore.GetWindowLong(control, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);

    private static int GetNativeColor(DateTimePicker control, uint colorIndex) =>
        (int)PInvokeCore.SendMessage(control, PInvoke.DTM_GETMCCOLOR, (WPARAM)colorIndex);

    private static (string Name, int Height) GetNativeCalendarFont(DateTimePicker control)
    {
        HFONT fontHandle = (HFONT)PInvokeCore.SendMessage(control, PInvoke.DTM_GETMCFONT);
        fontHandle.IsNull.Should().BeFalse();
        return GetFontIdentity(fontHandle);
    }

    private static (string Name, int Height) GetFontIdentity(Font font)
    {
        HFONT fontHandle = (HFONT)font.ToHfont();
        try
        {
            return GetFontIdentity(fontHandle);
        }
        finally
        {
            PInvokeCore.DeleteObject(fontHandle);
        }
    }

    private static (string Name, int Height) GetFontIdentity(HFONT fontHandle)
    {
        PInvokeCore.GetObject(fontHandle, out LOGFONTW logFont);
        using Font font = Font.FromHfont(fontHandle);
        return (font.Name, logFont.lfHeight);
    }

    private static NMDATETIMECHANGE_FLAGS GetNativeTime(DateTimePicker control, out SYSTEMTIME systemTime)
    {
        systemTime = default;
        return (NMDATETIMECHANGE_FLAGS)(int)PInvokeCore.SendMessage(control, PInvoke.DTM_GETSYSTEMTIME, 0, ref systemTime);
    }

    private static DateTime ToDateTime(SYSTEMTIME systemTime) => new(
        systemTime.wYear,
        systemTime.wMonth,
        systemTime.wDay,
        systemTime.wHour,
        systemTime.wMinute,
        systemTime.wSecond,
        systemTime.wMilliseconds);

    private sealed class CalendarCulture(Calendar calendar) : CultureInfo("en-US", useUserOverride: false)
    {
        public override Calendar Calendar => calendar;
    }

    private sealed class SubDateTimePicker : DateTimePicker
    {
        public new CreateParams CreateParams => base.CreateParams;

        public new void RecreateHandle() => base.RecreateHandle();

        public unsafe void SendNotification(uint code)
        {
            NMHDR header = new()
            {
                hwndFrom = (HWND)Handle,
                code = code
            };

            Message message = new()
            {
                HWnd = Handle,
                Msg = (int)MessageId.WM_REFLECT_NOTIFY,
                LParam = (nint)(&header)
            };

            WndProc(ref message);
        }
    }
}
