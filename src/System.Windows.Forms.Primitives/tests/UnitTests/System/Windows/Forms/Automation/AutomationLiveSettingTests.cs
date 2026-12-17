// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Automation.Tests;

/// <summary>
///  Tests the values exposed to UI Automation for live-region priorities.
/// </summary>
public class AutomationLiveSettingTests
{
    [Theory]
    [InlineData(AutomationLiveSetting.Off, 0)]
    [InlineData(AutomationLiveSetting.Polite, 1)]
    [InlineData(AutomationLiveSetting.Assertive, 2)]
    public void AutomationLiveSetting_MatchesUiaValue(AutomationLiveSetting setting, int expected)
    {
        // Providers send these priorities to UI Automation as integers.
        Assert.Equal(expected, (int)setting);
    }
}
