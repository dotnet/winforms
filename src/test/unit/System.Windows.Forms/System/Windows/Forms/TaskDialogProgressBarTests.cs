// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the managed configuration of an unbound task-dialog progress bar.
/// </summary>
public class TaskDialogProgressBarTests
{
    // Scenario: A standalone progress bar starts in normal mode with a 0-to-100 range and position zero.
    [Fact]
    public static void TaskDialogProgressBar_Ctor_DefaultConfiguration()
    {
        TaskDialogProgressBar progressBar = new();

        Assert.Equal((TaskDialogProgressBarState.Normal, 0, 100, 0, 0), GetConfiguration(progressBar));
        Assert.Null(progressBar.BoundPage);
    }

    // Scenario: The range endpoints and position each store both unsigned 16-bit limits independently.
    [Theory]
    [InlineData(0)]
    [InlineData((int)ushort.MaxValue)]
    public static void TaskDialogProgressBar_NumericProperties_AcceptEndpoints(int endpoint)
    {
        TaskDialogProgressBar progressBar = new() { Minimum = 10, Maximum = 90, Value = 40 };

        progressBar.Value = endpoint;
        Assert.Equal((10, 90, endpoint), (progressBar.Minimum, progressBar.Maximum, progressBar.Value));

        progressBar.Minimum = endpoint;
        Assert.Equal((endpoint, 90, endpoint), (progressBar.Minimum, progressBar.Maximum, progressBar.Value));

        progressBar.Maximum = endpoint;
        Assert.Equal((endpoint, endpoint, endpoint), (progressBar.Minimum, progressBar.Maximum, progressBar.Value));
    }

    // Scenario: Moving either range endpoint past the position or the other endpoint does not clamp either one.
    [Fact]
    public static void TaskDialogProgressBar_RangeEndpoints_StoreIndependently()
    {
        TaskDialogProgressBar progressBar = new() { Minimum = 10, Maximum = 90, Value = 40 };

        progressBar.Minimum = 50;
        Assert.Equal((50, 90, 40), (progressBar.Minimum, progressBar.Maximum, progressBar.Value));

        progressBar.Minimum = 10;
        progressBar.Minimum = 95;
        Assert.Equal((95, 90, 40), (progressBar.Minimum, progressBar.Maximum, progressBar.Value));

        progressBar.Minimum = 10;
        progressBar.Maximum = 30;
        Assert.Equal((10, 30, 40), (progressBar.Minimum, progressBar.Maximum, progressBar.Value));

        progressBar.Maximum = 90;
        progressBar.Maximum = 5;
        Assert.Equal((10, 5, 40), (progressBar.Minimum, progressBar.Maximum, progressBar.Value));
    }

    // Scenario: Range endpoints and position outside the unsigned 16-bit range are rejected without changing configuration.
    [Theory]
    [InlineData(-1)]
    [InlineData(ushort.MaxValue + 1)]
    public static void TaskDialogProgressBar_NumericProperties_RejectOutOfBounds(int invalidValue)
    {
        TaskDialogProgressBar progressBar = new(TaskDialogProgressBarState.Paused)
        {
            Minimum = 10,
            Maximum = 90,
            Value = 40,
            MarqueeSpeed = 25
        };

        var before = GetConfiguration(progressBar);

        Assert.Throws<ArgumentOutOfRangeException>("value", () => progressBar.Minimum = invalidValue);
        Assert.Equal(before, GetConfiguration(progressBar));

        Assert.Throws<ArgumentOutOfRangeException>("value", () => progressBar.Maximum = invalidValue);
        Assert.Equal(before, GetConfiguration(progressBar));

        Assert.Throws<ArgumentOutOfRangeException>("value", () => progressBar.Value = invalidValue);
        Assert.Equal(before, GetConfiguration(progressBar));
    }

    // Scenario: Every defined state can be supplied at construction and selected later while unbound.
    [Theory]
    [InlineData(TaskDialogProgressBarState.Normal)]
    [InlineData(TaskDialogProgressBarState.Paused)]
    [InlineData(TaskDialogProgressBarState.Error)]
    [InlineData(TaskDialogProgressBarState.Marquee)]
    [InlineData(TaskDialogProgressBarState.MarqueePaused)]
    [InlineData(TaskDialogProgressBarState.None)]
    public static void TaskDialogProgressBar_State_AcceptsDefinedStates(TaskDialogProgressBarState state)
    {
        TaskDialogProgressBar progressBar = new(state);
        Assert.Equal(state, progressBar.State);

        TaskDialogProgressBarState previousState = state == TaskDialogProgressBarState.Normal
            ? TaskDialogProgressBarState.Marquee
            : TaskDialogProgressBarState.Normal;
        progressBar.State = previousState;
        Assert.Equal(previousState, progressBar.State);

        progressBar.State = state;
        Assert.Equal(state, progressBar.State);
    }

    // Scenario: Undefined states cannot construct a bar or change an existing bar's configuration.
    [Theory]
    [InlineData((TaskDialogProgressBarState)(-1))]
    [InlineData((TaskDialogProgressBarState)6)]
    public static void TaskDialogProgressBar_State_RejectsUndefinedStates(TaskDialogProgressBarState state)
    {
        Assert.Throws<InvalidEnumArgumentException>(() => new TaskDialogProgressBar(state));

        TaskDialogProgressBar progressBar = new(TaskDialogProgressBarState.Paused)
        {
            Minimum = 10,
            Maximum = 90,
            Value = 40,
            MarqueeSpeed = 25
        };

        var before = GetConfiguration(progressBar);

        Assert.Throws<InvalidEnumArgumentException>("value", () => progressBar.State = state);
        Assert.Equal(before, GetConfiguration(progressBar));
    }

    // Scenario: Switching modes preserves configuration, including range and position changes made in marquee mode.
    [Theory]
    [InlineData(TaskDialogProgressBarState.Normal, TaskDialogProgressBarState.Marquee, TaskDialogProgressBarState.Paused, 60)]
    [InlineData(TaskDialogProgressBarState.Error, TaskDialogProgressBarState.MarqueePaused, TaskDialogProgressBarState.Normal, 85)]
    public static void TaskDialogProgressBar_State_SwitchingModesRetainsConfiguration(
        TaskDialogProgressBarState initialState,
        TaskDialogProgressBarState marqueeState,
        TaskDialogProgressBarState finalState,
        int valueSetInMarquee)
    {
        TaskDialogProgressBar progressBar = new(initialState)
        {
            Minimum = 10,
            Maximum = 90,
            Value = 40,
            MarqueeSpeed = 25
        };

        Assert.Equal((initialState, 10, 90, 40, 25), GetConfiguration(progressBar));

        progressBar.State = marqueeState;
        Assert.Equal((marqueeState, 10, 90, 40, 25), GetConfiguration(progressBar));

        progressBar.Minimum = 20;
        progressBar.Maximum = 80;
        progressBar.Value = valueSetInMarquee;
        progressBar.MarqueeSpeed = 50;
        Assert.Equal((marqueeState, 20, 80, valueSetInMarquee, 50), GetConfiguration(progressBar));

        TaskDialogProgressBarState otherMarqueeState = marqueeState == TaskDialogProgressBarState.Marquee
            ? TaskDialogProgressBarState.MarqueePaused
            : TaskDialogProgressBarState.Marquee;
        progressBar.State = otherMarqueeState;
        Assert.Equal((otherMarqueeState, 20, 80, valueSetInMarquee, 50), GetConfiguration(progressBar));

        progressBar.State = finalState;
        Assert.Equal((finalState, 20, 80, valueSetInMarquee, 50), GetConfiguration(progressBar));
    }

    private static (TaskDialogProgressBarState State, int Minimum, int Maximum, int Value, int MarqueeSpeed) GetConfiguration(
        TaskDialogProgressBar progressBar)
        => (progressBar.State, progressBar.Minimum, progressBar.Maximum, progressBar.Value, progressBar.MarqueeSpeed);
}
