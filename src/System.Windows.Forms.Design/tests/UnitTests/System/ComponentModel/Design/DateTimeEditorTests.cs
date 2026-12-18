// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Windows.Forms.Design;
using Moq;

namespace System.ComponentModel.Design.Tests;

public class DateTimeEditorTests
{
    // A missing editor service leaves even null and incompatible inputs untouched.
    [WinFormsFact]
    public void EditValue_WithoutEditorService_ReturnsOriginalValue()
    {
        DateTimeEditor editor = new();
        using ServiceContainer provider = new();
        object?[] values = [null, new DateTime(2024, 2, 29), new object()];

        foreach (object? value in values)
        {
            Assert.Same(value, editor.EditValue(null, provider, value));
        }
    }

    // Dismissing an uncommitted calendar change preserves the original value and disposes the drop-down.
    [WinFormsFact]
    public void EditValue_WithoutSelection_ReturnsOriginalValue()
    {
        DateTimeEditor editor = new();
        Mock<IWindowsFormsEditorService> service = new(MockBehavior.Strict);
        Control? dropDown = null;
        service.Setup(s => s.DropDownControl(It.IsAny<Control>()))
            .Callback<Control>(control =>
            {
                dropDown = control;
                MonthCalendar calendar = Assert.IsAssignableFrom<MonthCalendar>(Assert.Single(control.Controls));
                calendar.SetDate(new DateTime(2030, 3, 10));
            });
        Mock<IServiceProvider> provider = CreateProvider(service.Object);
        object?[] values = [null, new DateTime(2024, 2, 29, 15, 30, 0), DateTime.MinValue];

        foreach (object? value in values)
        {
            Assert.Same(value, editor.EditValue(null, provider.Object, value));
            Assert.NotNull(dropDown);
            Assert.True(dropDown.IsDisposed);
        }

        service.Verify(s => s.DropDownControl(It.IsAny<Control>()), Times.Exactly(values.Length));
        service.Verify(s => s.CloseDropDown(), Times.Never());
    }

    // A selected date or Enter commits the calendar's selection and closes the drop-down, including from null.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EditValue_DateSelected_ReturnsSelectedDate(bool startWithNull, bool enter)
    {
        DateTimeEditor editor = new();
        DateTime selected = new(2025, 6, 18);
        object? original = startWithNull ? null : new DateTime(2024, 2, 29);
        Mock<IWindowsFormsEditorService> service = new(MockBehavior.Strict);
        service.Setup(s => s.CloseDropDown());
        service.Setup(s => s.DropDownControl(It.IsAny<Control>()))
            .Callback<Control>(control =>
            {
                MonthCalendar calendar = Assert.IsAssignableFrom<MonthCalendar>(Assert.Single(control.Controls));
                if (!startWithNull)
                {
                    Assert.Equal(original, calendar.SelectionStart);
                }

                calendar.SetDate(selected);
                service.Verify(s => s.CloseDropDown(), Times.Never());

                if (enter)
                {
                    MethodInfo isInputKey = calendar.GetType().GetMethod(
                        "IsInputKey", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    Assert.True((bool)isInputKey.Invoke(calendar, [Keys.Enter])!);
                    MethodInfo onKeyDown = typeof(Control).GetMethod(
                        "OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    onKeyDown.Invoke(calendar, [new KeyEventArgs(Keys.Enter)]);
                }
                else
                {
                    MethodInfo onDateSelected = typeof(MonthCalendar).GetMethod(
                        "OnDateSelected", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    onDateSelected.Invoke(calendar, [new DateRangeEventArgs(selected, selected)]);
                }
            });
        Mock<IServiceProvider> provider = CreateProvider(service.Object);

        Assert.Equal(selected, editor.EditValue(null, provider.Object, original));
        service.Verify(s => s.DropDownControl(It.IsAny<Control>()), Times.Once());
        service.Verify(s => s.CloseDropDown(), Times.Once());
    }

    // DateTime.MinValue displays today but remains unchanged if the drop-down is dismissed.
    [WinFormsFact]
    public void EditValue_MinValue_DisplaysTodayWithoutChangingValue()
    {
        DateTimeEditor editor = new();
        DateTime before = DateTime.Today;
        Mock<IWindowsFormsEditorService> service = new(MockBehavior.Strict);
        service.Setup(s => s.DropDownControl(It.IsAny<Control>()))
            .Callback<Control>(control =>
            {
                MonthCalendar calendar = Assert.IsAssignableFrom<MonthCalendar>(Assert.Single(control.Controls));
                Assert.InRange(calendar.SelectionStart, before, DateTime.Today);
            });
        Mock<IServiceProvider> provider = CreateProvider(service.Object);

        Assert.Equal(DateTime.MinValue, editor.EditValue(null, provider.Object, DateTime.MinValue));
        service.Verify(s => s.DropDownControl(It.IsAny<Control>()), Times.Once());
    }

    // An incompatible value is not converted when an editor service is present.
    [WinFormsFact]
    public void EditValue_NonDateTimeWithEditorService_ThrowsInvalidCast()
    {
        DateTimeEditor editor = new();
        Mock<IWindowsFormsEditorService> service = new(MockBehavior.Strict);
        Mock<IServiceProvider> provider = CreateProvider(service.Object);

        Assert.Throws<InvalidCastException>(() => editor.EditValue(null, provider.Object, "2024-02-29"));
        service.Verify(s => s.DropDownControl(It.IsAny<Control>()), Times.Never());
    }

    private static Mock<IServiceProvider> CreateProvider(IWindowsFormsEditorService service)
    {
        Mock<IServiceProvider> provider = new(MockBehavior.Strict);
        provider.Setup(p => p.GetService(typeof(IWindowsFormsEditorService))).Returns(service);
        return provider;
    }
}
