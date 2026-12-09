// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Reflection;
using Windows.Win32.UI.Accessibility;
using static System.Windows.Forms.ToolStripItem;

namespace System.Windows.Forms.Tests;

public class ToolStrip_ToolStripAccessibleObjectWrapperForItemsOnOverflowTests
{
    [WinFormsFact]
    public void ToolStripAccessibleObjectWrapperForItemsOnOverflow_Ctor_Default()
    {
        using ToolStripButton toolStripItem = new();

        Type type = typeof(ToolStrip)
            .GetNestedType("ToolStripAccessibleObjectWrapperForItemsOnOverflow", BindingFlags.Instance | BindingFlags.NonPublic);
        ToolStripItemAccessibleObject accessibleObject = (ToolStripItemAccessibleObject)Activator.CreateInstance(type, toolStripItem);

        Assert.Equal(toolStripItem, accessibleObject.Owner);
    }

    [WinFormsFact]
    public void ToolStripAccessibleObjectWrapperForItemsOnOverflow_ControlType_IsPane_IfAccessibleRoleIsDefault()
    {
        using ToolStrip toolStrip = new();
        using ToolStripButton toolStripItem = new();
        toolStrip.Items.Add(toolStripItem);
        toolStripItem.SetPlacement(ToolStripItemPlacement.Overflow);
        // AccessibleRole is not set = Default

        AccessibleObject accessibleObject = toolStrip.AccessibilityObject.GetChild(1);
        var actual = (UIA_CONTROLTYPE_ID)(int)accessibleObject.GetPropertyValue(UIA_PROPERTY_ID.UIA_ControlTypePropertyId);

        Assert.Equal(UIA_CONTROLTYPE_ID.UIA_ButtonControlTypeId, actual);
        Assert.False(toolStrip.IsHandleCreated);
    }

    [WinFormsFact]
    public void ToolStripAccessibleObjectWrapperForItemsOnOverflow_Role_IsPushButton_ByDefault()
    {
        using ToolStrip toolStrip = new();
        using ToolStripButton toolStripItem = new();
        toolStrip.Items.Add(toolStripItem);
        toolStripItem.SetPlacement(ToolStripItemPlacement.Overflow);
        // AccessibleRole is not set = Default

        AccessibleObject accessibleObject = toolStrip.AccessibilityObject.GetChild(1);
        AccessibleRole actual = accessibleObject.Role;

        Assert.Equal(AccessibleRole.PushButton, actual);
        Assert.False(toolStrip.IsHandleCreated);
    }

    public static IEnumerable<TheoryDataRow<AccessibleRole>> ToolStripAccessibleObjectWrapperForItemsOnOverflow_GetPropertyValue_ControlType_IsExpected_ForCustomRole_TestData()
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
    [MemberData(nameof(ToolStripAccessibleObjectWrapperForItemsOnOverflow_GetPropertyValue_ControlType_IsExpected_ForCustomRole_TestData))]
    public void ToolStripAccessibleObjectWrapperForItemsOnOverflow_GetPropertyValue_ControlType_IsExpected_ForCustomRole(AccessibleRole role)
    {
        using ToolStrip toolStrip = new();
        using ToolStripButton toolStripItem = new();
        toolStrip.Items.Add(toolStripItem);
        toolStripItem.SetPlacement(ToolStripItemPlacement.Overflow);
        toolStripItem.AccessibleRole = role;

        AccessibleObject accessibleObject = toolStrip.AccessibilityObject.GetChild(1);
        AccessibleRole actual = accessibleObject.Role;

        Assert.Equal(role, actual);
        Assert.False(toolStrip.IsHandleCreated);
    }

    [WinFormsFact]
    public void ToolStripAccessibleObjectWrapperForItemsOnOverflow_State_Includes_Offscreen_And_Invisible()
    {
        using ToolStripButton toolStripItem = new();

        Type wrapperType = typeof(ToolStrip)
            .GetNestedType("ToolStripAccessibleObjectWrapperForItemsOnOverflow", BindingFlags.Instance | BindingFlags.NonPublic);

        wrapperType.Should().NotBeNull("ToolStripAccessibleObjectWrapperForItemsOnOverflow nested type must exist on ToolStrip");

        ToolStripItemAccessibleObject accessibleObject =
            (ToolStripItemAccessibleObject)Activator.CreateInstance(wrapperType, toolStripItem);
        AccessibleStates state = accessibleObject.State;

        state.Should().HaveFlag(AccessibleStates.Offscreen);
        state.Should().HaveFlag(AccessibleStates.Invisible);
    }
}
