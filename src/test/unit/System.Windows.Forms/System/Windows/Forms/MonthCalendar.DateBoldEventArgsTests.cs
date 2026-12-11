// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Reflection;

namespace System.Windows.Forms.Tests;

public class MonthCalendar_DateBoldEventArgsTests
{
    public static readonly TheoryData<DateTime, int> s_dateBoldEventArgs_Constructor_InitializesPropertiesCorrectly_Data = new()
    {
        { new DateTime(2024, 2, 29, 12, 30, 0, DateTimeKind.Utc), 5 },
        { new DateTime(2024, 2, 28, 12, 30, 0, DateTimeKind.Local), 10 },
        { new DateTime(2024, 3, 1, 12, 30, 0, DateTimeKind.Unspecified), 0 },
        { DateTime.MinValue, -1 },
        { DateTime.MaxValue, int.MaxValue }
    };

    [WinFormsTheory]
    [MemberData(nameof(s_dateBoldEventArgs_Constructor_InitializesPropertiesCorrectly_Data))]
    public void DateBoldEventArgs_Constructor_InitializesPropertiesCorrectly(DateTime startDate, int size)
    {
        // The retained payload stores the supplied values without validation or allocating day state.
        DateBoldEventArgs eventArgs = new(startDate, size);

        eventArgs.StartDate.Should().Be(startDate);
        Assert.Equal(startDate.Kind, eventArgs.StartDate.Kind);
        eventArgs.Size.Should().Be(size);
        eventArgs.DaysToBold.Should().BeNull();
    }

    public static readonly TheoryData<int[]> s_daysToBold_GetSetWorksCorrectly_Data = new()
    {
        { new int[] {1, 2, 3, 4, 5} },
        { Array.Empty<int>() },
        { new int[] {-1, -2, -3} },
        { null }
    };

    [WinFormsTheory]
    [MemberData(nameof(s_daysToBold_GetSetWorksCorrectly_Data))]
    public void DateBoldEventArgs_DaysToBold_GetSetWorksCorrectly(int[] value)
    {
        // Day state is shared with the caller, including empty/null values, and can be replaced.
        DateBoldEventArgs eventArgs = new(DateTime.UtcNow, 5)
        {
            DaysToBold = value
        };

        eventArgs.DaysToBold.Should().Equal(value);
        Assert.Same(value, eventArgs.DaysToBold);
        if (value is { Length: > 0 })
        {
            int original = value[0];
            try
            {
                value[0] = 31;
                Assert.Equal(31, eventArgs.DaysToBold[0]);
                eventArgs.DaysToBold[0] = 7;
                Assert.Equal(7, value[0]);
            }
            finally
            {
                value[0] = original;
            }
        }

        int[] replacement = [42];
        eventArgs.DaysToBold = replacement;
        Assert.Same(replacement, eventArgs.DaysToBold);
        eventArgs.DaysToBold = null;
        Assert.Null(eventArgs.DaysToBold);
    }

    [Fact]
    public void DateBoldEventArgs_Constructor_IsInternal()
    {
        // The compatibility payload remains public but cannot be constructed through a public constructor.
        Assert.True(typeof(DateBoldEventArgs).IsPublic);
        Assert.Empty(typeof(DateBoldEventArgs).GetConstructors());
        var constructor = typeof(DateBoldEventArgs).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.ExactBinding,
            binder: null,
            [typeof(DateTime), typeof(int)],
            modifiers: null);
        Assert.NotNull(constructor);
        Assert.True(constructor.IsAssembly);
        Assert.Null(typeof(DateBoldEventArgs).GetProperty(nameof(DateBoldEventArgs.StartDate)).SetMethod);
        Assert.Null(typeof(DateBoldEventArgs).GetProperty(nameof(DateBoldEventArgs.Size)).SetMethod);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DateBoldEventHandler_Invoke_PreservesPayloadIdentity(bool nullSender)
    {
        // Direct delegate invocation forwards the exact sender/payload and exposes handler mutations to the caller.
        object sender = nullSender ? null : new object();
        DateBoldEventArgs eventArgs = new(new DateTime(2024, 2, 29), 1);
        int[] days = [1];
        int callCount = 0;
        DateBoldEventHandler handler = (actualSender, actualArgs) =>
        {
            Assert.Same(sender, actualSender);
            Assert.Same(eventArgs, actualArgs);
            actualArgs.DaysToBold = days;
            callCount++;
        };

        handler(sender, eventArgs);

        Assert.Equal(1, callCount);
        Assert.Same(days, eventArgs.DaysToBold);
    }
}
