// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using System.Windows.Forms.Automation;
using Windows.Win32.UI.Accessibility;

namespace System.Windows.Forms.Primitives.Tests.Automation;

public class AutomationNotificationKindTests
{
    public static TheoryData<AutomationNotificationKind, int, int> DefinedValues_TestData() => new()
    {
        { AutomationNotificationKind.ItemAdded, 0, (int)NotificationKind.NotificationKind_ItemAdded },
        { AutomationNotificationKind.ItemRemoved, 1, (int)NotificationKind.NotificationKind_ItemRemoved },
        { AutomationNotificationKind.ActionCompleted, 2, (int)NotificationKind.NotificationKind_ActionCompleted },
        { AutomationNotificationKind.ActionAborted, 3, (int)NotificationKind.NotificationKind_ActionAborted },
        { AutomationNotificationKind.Other, 4, (int)NotificationKind.NotificationKind_Other }
    };

    [Theory]
    [MemberData(nameof(DefinedValues_TestData))]
    public void AutomationNotificationKind_DefinedValue_MatchesShippedValueAndNativeNotificationKind(
        AutomationNotificationKind kind,
        int expectedValue,
        int expectedNativeValue)
    {
        // Each public kind keeps its shipped numeric value and maps, through the same cast used when
        // raising the UIA Notification event, to the native NotificationKind with the matching name.
        Assert.Equal(expectedValue, (int)kind);
        Assert.Equal((NotificationKind)expectedNativeValue, (NotificationKind)kind);
        Assert.True(Enum.IsDefined((NotificationKind)kind));
        Assert.Equal($"NotificationKind_{kind}", ((NotificationKind)kind).ToString());
    }

    [Fact]
    public void AutomationNotificationKind_Members_MatchShippedSurfaceAndNativeEnum()
    {
        // The public enum declares exactly the five shipped kinds, in value order, and the native UIA
        // enum declares the same set, so neither side can gain or lose a member unnoticed.
        string[] expectedNames = ["ItemAdded", "ItemRemoved", "ActionCompleted", "ActionAborted", "Other"];
        int[] expectedValues = [0, 1, 2, 3, 4];

        Assert.Equal(expectedNames, Enum.GetNames<AutomationNotificationKind>());
        Assert.Equal(expectedValues, Enum.GetValues<AutomationNotificationKind>().Select(kind => (int)kind));
        Assert.Equal(
            expectedNames.Select(name => $"NotificationKind_{name}"),
            Enum.GetNames<NotificationKind>());
        Assert.Equal(expectedValues, Enum.GetValues<NotificationKind>().Select(kind => (int)kind));
    }

    [Fact]
    public void AutomationNotificationKind_UnderlyingType_MatchesNativeNotificationKind()
    {
        // The managed value is reinterpreted as the native 32-bit enum when the notification is raised,
        // so both enums must share the same underlying type and size on every architecture.
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(AutomationNotificationKind)));
        Assert.Equal(Enum.GetUnderlyingType(typeof(NotificationKind)), Enum.GetUnderlyingType(typeof(AutomationNotificationKind)));
        Assert.Equal(sizeof(int), Unsafe.SizeOf<AutomationNotificationKind>());
        Assert.Equal(Unsafe.SizeOf<NotificationKind>(), Unsafe.SizeOf<AutomationNotificationKind>());
    }
}
