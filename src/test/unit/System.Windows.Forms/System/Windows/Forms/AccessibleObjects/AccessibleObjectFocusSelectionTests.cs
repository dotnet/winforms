// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Accessibility;
using Windows.Win32.System.Com;
using Windows.Win32.System.Ole;
using Windows.Win32.System.Variant;
using UIA = Windows.Win32.UI.Accessibility;

namespace System.Windows.Forms.Tests.AccessibleObjects;

public unsafe class AccessibleObjectFocusSelectionTests
{
    private const int SelfResult = -1;
    private const int NoResult = -2;

    public static TheoryData<bool, AccessibleStates[], AccessibleStates, int> DefaultProviderLogic_TestData() => new()
    {
        // The first child carrying the requested state wins, even if a later child also carries it.
        { true, [AccessibleStates.None, AccessibleStates.Focused, AccessibleStates.Focused], AccessibleStates.Focused, 1 },
        { false, [AccessibleStates.None, AccessibleStates.Selected, AccessibleStates.Selected], AccessibleStates.Selected, 1 },

        // With no matching child, the provider reports itself when it carries the state.
        { true, [AccessibleStates.Selected], AccessibleStates.Focused, SelfResult },
        { false, [AccessibleStates.Focused], AccessibleStates.Selected, SelfResult },
        { true, [], AccessibleStates.Focused | AccessibleStates.Focusable, SelfResult },

        // A selected child is not focused, a focused child is not selected, and an empty provider has neither.
        { true, [AccessibleStates.Selected, AccessibleStates.Focusable], AccessibleStates.Selected, NoResult },
        { false, [AccessibleStates.Focused, AccessibleStates.Selectable], AccessibleStates.Focused, NoResult },
        { true, [], AccessibleStates.None, NoResult },
        { false, [], AccessibleStates.None, NoResult },
    };

    // Scenario: a provider with managed children decides focus and selection by scanning its own children,
    // and the native IAccessible result encodes that decision as CHILDID_SELF, an owned child IDispatch or VT_EMPTY.
    [WinFormsTheory]
    [MemberData(nameof(DefaultProviderLogic_TestData))]
    public void AccessibleObject_FocusAndSelection_DefaultProviderLogic_ReturnsExpectedVariant(
        bool focus,
        AccessibleStates[] childStates,
        AccessibleStates selfState,
        int expectedIndex)
    {
        StateAccessibleObject[] children = [.. childStates.Select(state => new StateAccessibleObject(state))];
        ParentAccessibleObject parent = new(selfState, children);
        AccessibleObject? expected = expectedIndex switch
        {
            SelfResult => parent,
            NoResult => null,
            _ => children[expectedIndex]
        };

        Assert.Same(expected, focus ? parent.GetFocused() : parent.GetSelected());

        using VARIANT result = GetNativeFocusOrSelection(parent, focus);
        switch (expectedIndex)
        {
            case SelfResult:
                Assert.Equal(VARENUM.VT_I4, result.vt);
                Assert.Equal((int)PInvoke.CHILDID_SELF, result.data.lVal);
                break;
            case NoResult:
                Assert.Equal(VARENUM.VT_EMPTY, result.vt);
                break;
            default:
                Assert.Equal(VARENUM.VT_DISPATCH, result.vt);
                Assert.Same(expected, ComHelpers.GetObjectForIUnknown((IUnknown*)result.data.pdispVal));
                break;
        }
    }

    // Scenario: when a provider reports a managed child, the native result hands the caller exactly one
    // reference to that child's IDispatch, which clearing the VARIANT releases.
    [WinFormsTheory]
    [BoolData]
    public void AccessibleObject_FocusAndSelection_NativeChildResult_TransfersOneReference(bool focus)
    {
        StateAccessibleObject child = new(focus ? AccessibleStates.Focused : AccessibleStates.Selected);
        ParentAccessibleObject parent = new(AccessibleStates.None, [child]);
        uint before = GetReferenceCount(child);

        VARIANT result = GetNativeFocusOrSelection(parent, focus);
        try
        {
            Assert.Equal(VARENUM.VT_DISPATCH, result.vt);
            Assert.Equal(before + 1, GetReferenceCount(child));
        }
        finally
        {
            result.Dispose();
        }

        Assert.Equal(before, GetReferenceCount(child));
    }

    // Scenario: the managed IAccessible adapter returns the focused or selected managed child itself
    // without leaving behind a native reference that would keep the child alive.
    [WinFormsTheory]
    [BoolData]
    public void AccessibleObject_FocusAndSelection_ManagedChildResult_ReleasesNativeReference(bool focus)
    {
        StateAccessibleObject child = new(focus ? AccessibleStates.Focused : AccessibleStates.Selected);
        ParentAccessibleObject parent = new(AccessibleStates.None, [child]);
        IAccessible accessible = parent;
        uint before = GetReferenceCount(child);

        object? result = focus ? accessible.accFocus : accessible.accSelection;

        Assert.Same(child, result);
        Assert.Equal(before, GetReferenceCount(child));
    }

    // Scenario: the native getters reject a null output pointer instead of writing through it.
    [WinFormsTheory]
    [BoolData]
    public void AccessibleObject_FocusAndSelection_NullOutputPointer_ReturnsPointerError(bool focus)
    {
        UIA.IAccessible.Interface accessible = new ParentAccessibleObject(AccessibleStates.Focused | AccessibleStates.Selected, []);

        HRESULT result = focus ? accessible.get_accFocus(null) : accessible.get_accSelection(null);

        Assert.Equal(HRESULT.E_POINTER, result);
    }

    // Scenario: a non-client (window frame) object does not consult the managed provider's focus or selection
    // logic, and without a system server it reports no focus or selection.
    [WinFormsTheory]
    [BoolData]
    public void AccessibleObject_FocusAndSelection_NonClientObject_SkipsProviderLogic(bool focus)
    {
        CountingAccessibleObject accessibleObject = new()
        {
            AccessibleObjectId = (int)OBJECT_IDENTIFIER.OBJID_WINDOW
        };

        using VARIANT nativeResult = GetNativeFocusOrSelection(accessibleObject, focus);
        IAccessible accessible = accessibleObject;
        object? managedResult = focus ? accessible.accFocus : accessible.accSelection;

        Assert.Equal(VARENUM.VT_EMPTY, nativeResult.vt);
        Assert.Null(managedResult);
        Assert.Equal(0, accessibleObject.GetFocusedCallCount);
        Assert.Equal(0, accessibleObject.GetSelectedCallCount);
    }

    // Scenario: when the provider has no selection of its own, the system list box server's answer is returned
    // unchanged: VT_EMPTY for no selection and a one-based VT_I4 child ID for a single selection.
    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(2)]
    public void AccessibleObject_GetAccSelection_SystemSingleSelection_PreservesServerVariant(int selectedIndex)
    {
        using ListBox listBox = new();
        listBox.Items.AddRange("First", "Second", "Third");
        listBox.CreateControl();
        listBox.SelectedIndex = selectedIndex;
        SystemSelectionAccessibleObject accessibleObject = new(listBox.Handle);

        using VARIANT result = default;
        HRESULT hr = ((UIA.IAccessible.Interface)accessibleObject).get_accSelection(&result);

        Assert.True(hr.Succeeded);
        if (selectedIndex < 0)
        {
            Assert.Equal(VARENUM.VT_EMPTY, result.vt);
        }
        else
        {
            Assert.Equal(VARENUM.VT_I4, result.vt);
            Assert.Equal(selectedIndex + 1, result.data.lVal);
        }

        Assert.Equal(1, accessibleObject.GetSelectedCallCount);
    }

    // Scenario: a multiple selection owned by the system list box server is returned as the server's
    // IEnumVARIANT, which enumerates the one-based child IDs of every selected item. The managed adapter's
    // enumerator stays usable after the adapter releases the native result.
    [WinFormsTheory]
    [BoolData]
    public void AccessibleObject_GetAccSelection_SystemMultipleSelection_ReturnsChildIdEnumerator(bool useManagedAdapter)
    {
        using ListBox listBox = new() { SelectionMode = SelectionMode.MultiExtended };
        listBox.Items.AddRange("First", "Second", "Third", "Fourth");
        listBox.CreateControl();
        listBox.SetSelected(1, true);
        listBox.SetSelected(3, true);
        SystemSelectionAccessibleObject accessibleObject = new(listBox.Handle);

        using ComScope<IEnumVARIANT> enumerator = new(null);
        if (useManagedAdapter)
        {
            object? selection = ((IAccessible)accessibleObject).accSelection;
            Assert.NotNull(selection);
            using var managedEnumerator = ComHelpers.TryGetComScope<IEnumVARIANT>(selection, out HRESULT queryResult);
            Assert.True(queryResult.Succeeded);
            Assert.True(managedEnumerator.Value->QueryInterface(IID.Get<IEnumVARIANT>(), enumerator).Succeeded);
        }
        else
        {
            using VARIANT result = default;
            Assert.True(((UIA.IAccessible.Interface)accessibleObject).get_accSelection(&result).Succeeded);
            Assert.Equal(VARENUM.VT_UNKNOWN, result.vt);
            Assert.True(result.data.punkVal is not null);
            Assert.True(result.data.punkVal->QueryInterface(IID.Get<IEnumVARIANT>(), enumerator).Succeeded);
        }

        VARIANT* items = stackalloc VARIANT[4];
        uint fetched = 0;
        HRESULT hr = enumerator.Value->Next(4, items, &fetched);
        try
        {
            Assert.Equal(HRESULT.S_FALSE, hr);
            Assert.Equal(2u, fetched);
            Assert.Equal(VARENUM.VT_I4, items[0].vt);
            Assert.Equal(2, items[0].data.lVal);
            Assert.Equal(VARENUM.VT_I4, items[1].vt);
            Assert.Equal(4, items[1].data.lVal);
        }
        finally
        {
            for (int i = 0; i < fetched; i++)
            {
                items[i].Dispose();
            }
        }

        Assert.Equal(1, accessibleObject.GetSelectedCallCount);
    }

    private static VARIANT GetNativeFocusOrSelection(AccessibleObject accessibleObject, bool focus)
    {
        UIA.IAccessible.Interface accessible = accessibleObject;
        VARIANT result = default;
        HRESULT hr = focus ? accessible.get_accFocus(&result) : accessible.get_accSelection(&result);
        Assert.Equal(HRESULT.S_OK, hr);
        return result;
    }

    private static uint GetReferenceCount(AccessibleObject accessibleObject)
    {
        using var unknown = ComHelpers.GetComScope<IUnknown>(accessibleObject);
        unknown.Value->AddRef();
        return unknown.Value->Release();
    }

    private class StateAccessibleObject(AccessibleStates state) : AccessibleObject
    {
        public override AccessibleStates State => state;
    }

    private sealed class ParentAccessibleObject(AccessibleStates state, AccessibleObject[] children)
        : StateAccessibleObject(state)
    {
        public override int GetChildCount() => children.Length;

        public override AccessibleObject? GetChild(int index) => index >= 0 && index < children.Length ? children[index] : null;
    }

    private sealed class CountingAccessibleObject : AccessibleObject
    {
        public int GetFocusedCallCount { get; private set; }

        public int GetSelectedCallCount { get; private set; }

        public override AccessibleObject? GetFocused()
        {
            GetFocusedCallCount++;
            return this;
        }

        public override AccessibleObject? GetSelected()
        {
            GetSelectedCallCount++;
            return this;
        }
    }

    // A provider that leaves selection to the system list box server it wraps.
    private sealed class SystemSelectionAccessibleObject : AccessibleObject
    {
        public SystemSelectionAccessibleObject(IntPtr handle) => UseStdAccessibleObjects(handle);

        public int GetSelectedCallCount { get; private set; }

        public override AccessibleObject? GetSelected()
        {
            GetSelectedCallCount++;
            return null;
        }
    }
}
