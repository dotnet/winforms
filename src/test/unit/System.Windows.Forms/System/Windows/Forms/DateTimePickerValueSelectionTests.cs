// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

public class DateTimePickerValueSelectionTests
{
    private const uint FormatStyleMask = PInvoke.DTS_LONGDATEFORMAT | (PInvoke.DTS_TIMEFORMAT & ~PInvoke.DTS_UPDOWN);

    private static readonly DateTime s_rangeStart = new(2020, 1, 1);
    private static readonly DateTime s_rangeEnd = new(2020, 12, 31);
    private static readonly DateTime s_selected = new(2020, 6, 15, 14, 30, 0);

    [WinFormsTheory]
    [BoolData]
    public void DateTimePicker_Value_SetToCustomRangeBoundaries_IsAccepted(bool createHandle)
    {
        // A picker limited to 2020 accepts both the first and the last allowed day, inclusive.
        using DateTimePicker control = new() { MinDate = s_rangeStart, MaxDate = s_rangeEnd };
        if (createHandle)
        {
            control.CreateControl();
        }

        control.Value = s_rangeStart;
        control.Value.Should().Be(s_rangeStart);

        control.Value = s_rangeEnd;
        control.Value.Should().Be(s_rangeEnd);

        if (createHandle)
        {
            GetNativeTime(control, out DateTime nativeTime).Should().Be(NMDATETIMECHANGE_FLAGS.GDT_VALID);
            nativeTime.Should().Be(s_rangeEnd);
        }
    }

    [WinFormsTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void DateTimePicker_Value_SetOutsideCustomRange_ThrowsAndKeepsValue(bool belowMinimum, bool createHandle)
    {
        // Assigning a date just outside MinDate/MaxDate is rejected without changing the committed value.
        using DateTimePicker control = new() { MinDate = s_rangeStart, MaxDate = s_rangeEnd, Value = s_selected };
        if (createHandle)
        {
            control.CreateControl();
        }

        int valueChangedCount = 0;
        control.ValueChanged += (sender, e) => valueChangedCount++;
        DateTime outOfRange = belowMinimum ? s_rangeStart.AddTicks(-1) : s_rangeEnd.AddTicks(1);

        Action act = () => control.Value = outOfRange;

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("value");
        control.Value.Should().Be(s_selected);
        valueChangedCount.Should().Be(0);

        if (createHandle)
        {
            GetNativeTime(control, out DateTime nativeTime).Should().Be(NMDATETIMECHANGE_FLAGS.GDT_VALID);
            nativeTime.Should().Be(s_selected);
        }
    }

    [WinFormsTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void DateTimePicker_Range_MovedPastValue_ClampsValueAndRaisesValueChanged(bool moveMinimum, bool createHandle)
    {
        // Narrowing the range so the current date falls outside it pulls the value onto the new boundary.
        using DateTimePicker control = new() { Value = s_selected };
        if (createHandle)
        {
            control.CreateControl();
        }

        int valueChangedCount = 0;
        control.ValueChanged += (sender, e) => valueChangedCount++;
        DateTime boundary = moveMinimum ? s_selected.AddDays(10) : s_selected.AddDays(-10);

        if (moveMinimum)
        {
            control.MinDate = boundary;
        }
        else
        {
            control.MaxDate = boundary;
        }

        control.Value.Should().Be(boundary);
        valueChangedCount.Should().Be(1);

        if (createHandle)
        {
            GetNativeTime(control, out DateTime nativeTime).Should().Be(NMDATETIMECHANGE_FLAGS.GDT_VALID);
            nativeTime.Should().Be(boundary);
        }
    }

    [WinFormsTheory]
    [BoolData]
    public void DateTimePicker_Range_NarrowedAroundValue_KeepsValue(bool createHandle)
    {
        // Tightening the range while the current date stays inside it leaves the value untouched.
        using DateTimePicker control = new() { Value = s_selected };
        if (createHandle)
        {
            control.CreateControl();
        }

        int valueChangedCount = 0;
        control.ValueChanged += (sender, e) => valueChangedCount++;

        control.MinDate = s_rangeStart;
        control.MaxDate = s_rangeEnd;

        control.Value.Should().Be(s_selected);
        valueChangedCount.Should().Be(0);
    }

    [WinFormsTheory]
    [BoolData]
    public void DateTimePicker_Range_AppliedToNativeControl(bool setBeforeHandleCreated)
    {
        // The native control enforces the same MinDate/MaxDate whether they were set before or after it existed.
        using DateTimePicker control = new();
        if (setBeforeHandleCreated)
        {
            control.MinDate = s_rangeStart;
            control.MaxDate = s_rangeEnd;
            control.CreateControl();
        }
        else
        {
            control.CreateControl();
            GetNativeRange(control, out _, out DateTime defaultMax);

            // Each bound must reach the native control on its own, not only as a side effect of the other.
            control.MinDate = s_rangeStart;
            GetNativeRange(control, out DateTime minOnly, out DateTime maxOnly).Should().Be(PInvoke.GDTR_MIN | PInvoke.GDTR_MAX);
            minOnly.Should().Be(s_rangeStart);
            maxOnly.Should().Be(defaultMax);

            control.MaxDate = s_rangeEnd;
        }

        GetNativeRange(control, out DateTime min, out DateTime max).Should().Be(PInvoke.GDTR_MIN | PInvoke.GDTR_MAX);
        min.Should().Be(s_rangeStart);
        max.Should().Be(s_rangeEnd);
    }

    [WinFormsTheory]
    [InlineData(DateTimePickerFormat.Long, DateTimePickerFormat.Short, 0u)]
    [InlineData(DateTimePickerFormat.Long, DateTimePickerFormat.Time, PInvoke.DTS_TIMEFORMAT & ~PInvoke.DTS_UPDOWN)]
    [InlineData(DateTimePickerFormat.Long, DateTimePickerFormat.Custom, 0u)]
    [InlineData(DateTimePickerFormat.Short, DateTimePickerFormat.Long, PInvoke.DTS_LONGDATEFORMAT)]
    public void DateTimePicker_Format_SetWithHandle_UpdatesNativeStyleAndText(
        DateTimePickerFormat initialFormat,
        DateTimePickerFormat newFormat,
        uint expectedFormatStyle)
    {
        // Switching Format on a live picker recreates the native control with the matching format style,
        // keeps the selected value and displays it in the new format.
        const string Pattern = "yyyy/MM/dd HH:mm";
        using DateTimePicker control = new() { Format = initialFormat, CustomFormat = Pattern, Value = s_selected };
        control.CreateControl();

        control.Format = newFormat;

        control.IsHandleCreated.Should().BeTrue();
        (GetNativeStyle(control) & FormatStyleMask).Should().Be(expectedFormatStyle);
        control.Value.Should().Be(s_selected);
        control.Text.Should().Be(GetNativeText(newFormat, Pattern));

        if (newFormat == DateTimePickerFormat.Custom)
        {
            control.Text.Should().Be("2020/06/15 14:30");
        }
    }

    [WinFormsFact]
    public void DateTimePicker_CustomFormat_OnlyDisplayedWhileFormatIsCustom()
    {
        // A custom pattern is remembered but only shown while Format is Custom, including after handle recreation.
        string shortText = GetNativeText(DateTimePickerFormat.Short, customFormat: null);
        using DateTimePicker control = new() { Format = DateTimePickerFormat.Short, Value = s_selected };
        control.CreateControl();

        control.CustomFormat = "yyyy/MM/dd";
        control.Text.Should().Be(shortText);

        control.Format = DateTimePickerFormat.Custom;
        control.Text.Should().Be("2020/06/15");

        control.ShowUpDown = true;
        control.Text.Should().Be("2020/06/15");

        control.CustomFormat = "HH:mm";
        control.Text.Should().Be("14:30");

        control.Format = DateTimePickerFormat.Short;
        control.CustomFormat.Should().Be("HH:mm");
        control.Text.Should().Be(shortText);
        control.Value.Should().Be(s_selected);
    }

    [WinFormsTheory]
    [InlineData(DateTimePickerFormat.Long)]
    [InlineData(DateTimePickerFormat.Time)]
    public void DateTimePicker_ShowUpDown_SetWithHandle_TogglesNativeUpDown(DateTimePickerFormat format)
    {
        // Turning on ShowUpDown swaps the drop-down button for a native spin control without touching the value.
        using DateTimePicker control = new() { Format = format, Value = s_selected };
        control.CreateControl();
        uint formatStyle = GetNativeStyle(control) & FormatStyleMask;
        HasUpDownChild(control).Should().BeFalse();

        control.ShowUpDown = true;

        (GetNativeStyle(control) & PInvoke.DTS_UPDOWN).Should().Be(PInvoke.DTS_UPDOWN);
        (GetNativeStyle(control) & FormatStyleMask).Should().Be(formatStyle);
        HasUpDownChild(control).Should().BeTrue();
        control.Value.Should().Be(s_selected);

        control.ShowUpDown = false;

        (GetNativeStyle(control) & PInvoke.DTS_UPDOWN).Should().Be(0u);
        HasUpDownChild(control).Should().BeFalse();
        control.Value.Should().Be(s_selected);
    }

    [WinFormsFact]
    public void DateTimePicker_ShowCheckBox_SetWithHandle_TogglesNativeCheckBoxStyle()
    {
        // ShowCheckBox maps to the native "show none" style; toggling it keeps the selected value and checked state.
        using DateTimePicker control = new() { Value = s_selected };
        control.CreateControl();
        (GetNativeStyle(control) & PInvoke.DTS_SHOWNONE).Should().Be(0u);

        control.ShowCheckBox = true;

        (GetNativeStyle(control) & PInvoke.DTS_SHOWNONE).Should().Be(PInvoke.DTS_SHOWNONE);
        control.Checked.Should().BeTrue();
        control.Value.Should().Be(s_selected);

        control.ShowCheckBox = false;

        (GetNativeStyle(control) & PInvoke.DTS_SHOWNONE).Should().Be(0u);
        control.Value.Should().Be(s_selected);
    }

    [WinFormsFact]
    public void DateTimePicker_Checked_ClearedWithCheckBox_ShowsNoDateButKeepsValue()
    {
        // Unchecking the check box puts the native control into its "no date" state, yet Value still holds
        // the last date and is restored to the native control when it is checked again.
        using DateTimePicker control = new() { ShowCheckBox = true, Value = s_selected };
        control.CreateControl();
        int valueChangedCount = 0;
        control.ValueChanged += (sender, e) => valueChangedCount++;

        control.Checked = false;

        control.Checked.Should().BeFalse();
        GetNativeTime(control, out _).Should().Be(NMDATETIMECHANGE_FLAGS.GDT_NONE);
        control.Value.Should().Be(s_selected);

        control.Checked = true;

        control.Checked.Should().BeTrue();
        GetNativeTime(control, out DateTime nativeTime).Should().Be(NMDATETIMECHANGE_FLAGS.GDT_VALID);
        nativeTime.Should().Be(s_selected);
        control.Value.Should().Be(s_selected);
        valueChangedCount.Should().Be(0);
    }

    [WinFormsFact]
    public void DateTimePicker_Checked_ClearedBeforeHandleCreated_SurvivesCreationAndRecreation()
    {
        // An unchecked state chosen before the window exists is applied when it is created and kept when
        // the window is recreated for a style change, and the value is never lost.
        using DateTimePicker control = new() { ShowCheckBox = true, Value = s_selected, Checked = false };

        control.CreateControl();

        control.Checked.Should().BeFalse();
        GetNativeTime(control, out _).Should().Be(NMDATETIMECHANGE_FLAGS.GDT_NONE);
        control.Value.Should().Be(s_selected);

        int handleCreatedCount = 0;
        control.HandleCreated += (sender, e) => handleCreatedCount++;

        control.ShowUpDown = true;

        handleCreatedCount.Should().Be(1);
        control.Checked.Should().BeFalse();
        GetNativeTime(control, out _).Should().Be(NMDATETIMECHANGE_FLAGS.GDT_NONE);
        control.Value.Should().Be(s_selected);

        control.Checked = true;

        GetNativeTime(control, out DateTime nativeTime).Should().Be(NMDATETIMECHANGE_FLAGS.GDT_VALID);
        nativeTime.Should().Be(s_selected);
    }

    [WinFormsFact]
    public void DateTimePicker_Checked_ClearedWithoutCheckBox_KeepsNativeDateAndValue()
    {
        // Without a visible check box, Checked is tracked by the control but the native date stays displayed.
        using DateTimePicker control = new() { Value = s_selected };
        control.CreateControl();

        control.Checked = false;

        control.Checked.Should().BeFalse();
        GetNativeTime(control, out DateTime nativeTime).Should().Be(NMDATETIMECHANGE_FLAGS.GDT_VALID);
        nativeTime.Should().Be(s_selected);
        control.Value.Should().Be(s_selected);
    }

    [WinFormsFact]
    public void DateTimePicker_Value_SetSameValueAgain_DoesNotRaiseValueChanged()
    {
        // Re-assigning the committed value is not a change and must not notify listeners.
        using DateTimePicker control = new() { Value = s_selected };
        int valueChangedCount = 0;
        control.ValueChanged += (sender, e) => valueChangedCount++;

        control.Value = s_selected;
        valueChangedCount.Should().Be(0);

        control.Value = s_selected.AddMinutes(1);
        valueChangedCount.Should().Be(1);
        control.Value.Should().Be(s_selected.AddMinutes(1));
    }

    [WinFormsFact]
    public void DateTimePicker_NativeDateChange_CommitsValueAndRaisesValueChangedOnce()
    {
        // When the native control reports the user's first selection on an untouched picker, Value adopts it
        // and ValueChanged fires; a repeated report of the same date is not treated as another change.
        using SubDateTimePicker control = new();
        control.CreateControl();
        int valueChangedCount = 0;
        int textChangedCount = 0;
        control.ValueChanged += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            valueChangedCount++;
        };
        control.TextChanged += (sender, e) => textChangedCount++;
        DateTime committed = s_selected;
        control.Value.Should().NotBe(committed);

        control.SendDateTimeChange(NMDATETIMECHANGE_FLAGS.GDT_VALID, committed);

        control.Value.Should().Be(committed);
        control.Checked.Should().BeTrue();
        valueChangedCount.Should().Be(1);
        textChangedCount.Should().Be(1);

        control.SendDateTimeChange(NMDATETIMECHANGE_FLAGS.GDT_VALID, committed);

        valueChangedCount.Should().Be(1);
        textChangedCount.Should().Be(1);
    }

    [WinFormsFact]
    public void DateTimePicker_NativeUncheck_RaisesValueChangedButKeepsValue()
    {
        // When the user clears the native check box the picker reports a change, Checked turns off and
        // Value still holds the last date; re-checking with the same date reports another change.
        using SubDateTimePicker control = new() { ShowCheckBox = true, Value = s_selected };
        control.CreateControl();
        int valueChangedCount = 0;
        control.ValueChanged += (sender, e) => valueChangedCount++;

        SetNativeNone(control);
        control.SendDateTimeChange(NMDATETIMECHANGE_FLAGS.GDT_NONE, default);

        control.Checked.Should().BeFalse();
        control.Value.Should().Be(s_selected);
        valueChangedCount.Should().Be(1);

        SetNativeTime(control, s_selected);
        control.SendDateTimeChange(NMDATETIMECHANGE_FLAGS.GDT_VALID, s_selected);

        control.Checked.Should().BeTrue();
        control.Value.Should().Be(s_selected);
        valueChangedCount.Should().Be(2);
    }

    // Text shown by a fresh native picker created directly in the given format, so expectations follow the
    // Windows locale formatting rather than .NET culture formatting.
    private static string GetNativeText(DateTimePickerFormat format, string? customFormat)
    {
        using DateTimePicker reference = new() { Format = format, CustomFormat = customFormat, Value = s_selected };
        reference.CreateControl();
        return reference.Text;
    }

    private static uint GetNativeStyle(DateTimePicker control) =>
        (uint)PInvokeCore.GetWindowLong(control, WINDOW_LONG_PTR_INDEX.GWL_STYLE);

    private static NMDATETIMECHANGE_FLAGS GetNativeTime(DateTimePicker control, out DateTime value)
    {
        SYSTEMTIME systemTime = default;
        NMDATETIMECHANGE_FLAGS result = (NMDATETIMECHANGE_FLAGS)(int)PInvokeCore.SendMessage(control, PInvoke.DTM_GETSYSTEMTIME, 0, ref systemTime);
        value = result == NMDATETIMECHANGE_FLAGS.GDT_VALID ? (DateTime)systemTime : default;
        return result;
    }

    private static void SetNativeTime(DateTimePicker control, DateTime value)
    {
        SYSTEMTIME systemTime = (SYSTEMTIME)value;
        PInvokeCore.SendMessage(control, PInvoke.DTM_SETSYSTEMTIME, (WPARAM)(uint)NMDATETIMECHANGE_FLAGS.GDT_VALID, ref systemTime);
    }

    private static void SetNativeNone(DateTimePicker control) =>
        PInvokeCore.SendMessage(control, PInvoke.DTM_SETSYSTEMTIME, (WPARAM)(uint)NMDATETIMECHANGE_FLAGS.GDT_NONE);

    private static unsafe uint GetNativeRange(DateTimePicker control, out DateTime min, out DateTime max)
    {
        SYSTEMTIME* times = stackalloc SYSTEMTIME[2];
        uint flags = (uint)PInvokeCore.SendMessage(control, PInvoke.DTM_GETRANGE, 0, (LPARAM)times);
        min = (DateTime)times[0];
        max = (DateTime)times[1];
        return flags;
    }

    private static unsafe bool HasUpDownChild(DateTimePicker control)
    {
        Span<char> buffer = stackalloc char[PInvokeCore.MaxClassName];
        for (HWND child = PInvoke.GetWindow(control, GET_WINDOW_CMD.GW_CHILD);
            !child.IsNull;
            child = PInvoke.GetWindow(child, GET_WINDOW_CMD.GW_HWNDNEXT))
        {
            int length;
            fixed (char* lpClassName = buffer)
            {
                length = PInvoke.GetClassName(child, lpClassName, buffer.Length);
            }

            if (buffer[..length].SequenceEqual("msctls_updown32"))
            {
                return true;
            }
        }

        return false;
    }

    private class SubDateTimePicker : DateTimePicker
    {
        public unsafe void SendDateTimeChange(NMDATETIMECHANGE_FLAGS flags, DateTime value)
        {
            NMDATETIMECHANGE change = new()
            {
                nmhdr = new NMHDR { hwndFrom = HWND, code = PInvoke.DTN_DATETIMECHANGE },
                dwFlags = flags,
                st = flags == NMDATETIMECHANGE_FLAGS.GDT_VALID ? (SYSTEMTIME)value : default
            };

            Message message = new()
            {
                Msg = (int)MessageId.WM_REFLECT_NOTIFY,
                HWnd = HWND,
                LParam = (IntPtr)(&change)
            };

            WndProc(ref message);
        }
    }
}
