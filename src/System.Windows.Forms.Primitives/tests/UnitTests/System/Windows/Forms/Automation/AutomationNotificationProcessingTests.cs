// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.Automation;

namespace System.Windows.Forms.Primitives.Tests.Automation;

/// <summary>
///  Tests the native value mapping for <see cref="AutomationNotificationProcessing"/>.
/// </summary>
public class AutomationNotificationProcessingTests
{
    [Theory]
    [InlineData(AutomationNotificationProcessing.ImportantAll, 0)]
    [InlineData(AutomationNotificationProcessing.ImportantMostRecent, 1)]
    [InlineData(AutomationNotificationProcessing.All, 2)]
    [InlineData(AutomationNotificationProcessing.MostRecent, 3)]
    [InlineData(AutomationNotificationProcessing.CurrentThenMostRecent, 4)]
    public void AutomationNotificationProcessing_ValuesMatchNativeContract(AutomationNotificationProcessing value, int expected)
    {
        // WinForms passes these values directly to Windows UI Automation.
        Assert.Equal(expected, (int)value);
    }
}
