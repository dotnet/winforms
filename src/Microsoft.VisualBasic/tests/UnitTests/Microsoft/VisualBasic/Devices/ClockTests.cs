// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.VisualBasic.Devices.Tests;

public class ClockTests
{
    private static readonly TimeSpan s_backwardStepTolerance = TimeSpan.FromMilliseconds(100);

    [Fact]
    public void LocalTime()
    {
        Clock clock = new();

        // Check two local readings as instants so daylight-saving fall-back does not reverse the samples.
        for (int sample = 0; sample < 2; sample++)
        {
            DateTime before = DateTime.Now;
            DateTime actual = clock.LocalTime;
            DateTime after = DateTime.Now;

            Assert.Equal(DateTimeKind.Local, actual.Kind);

            // UTC conversion alone can hide a time in the spring-forward gap.
            Assert.False(TimeZoneInfo.Local.IsInvalidTime(actual));
            AssertTimeInSampleWindow(before.ToUniversalTime(), actual.ToUniversalTime(), after.ToUniversalTime());
        }
    }

    [Fact]
    public void GmtTime()
    {
        Clock clock = new();

        // Check that successive GMT readings match the UTC clock and carry the UTC kind.
        for (int sample = 0; sample < 2; sample++)
        {
            DateTime before = DateTime.UtcNow;
            DateTime actual = clock.GmtTime;
            DateTime after = DateTime.UtcNow;

            Assert.Equal(DateTimeKind.Utc, actual.Kind);
            AssertTimeInSampleWindow(before, actual, after);
        }
    }

    [Fact]
    public void TickCount()
    {
        Clock clock = new();

        // Compare offsets from the first environment sample so the interval can cross a rollover.
        int before = Environment.TickCount;
        int actual = clock.TickCount;
        int after = Environment.TickCount;

        uint actualOffset = unchecked((uint)(actual - before));
        uint window = unchecked((uint)(after - before));
        Assert.InRange(actualOffset, 0u, window);
    }

    private static void AssertTimeInSampleWindow(DateTime before, DateTime actual, DateTime after)
    {
        if (before <= after)
        {
            Assert.InRange(actual, before, after);
            return;
        }

        // A backward clock step reverses the bounds; allow for elapsed time on either side of the step.
        Assert.InRange(actual - after, -s_backwardStepTolerance, before - after + s_backwardStepTolerance);
    }
}
