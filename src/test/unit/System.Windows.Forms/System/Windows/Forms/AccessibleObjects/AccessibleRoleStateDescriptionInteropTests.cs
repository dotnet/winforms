// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using Windows.Win32.System.Com;
using Windows.Win32.System.Ole;
using Windows.Win32.System.Variant;
using UIA = Windows.Win32.UI.Accessibility;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Tests the native accessibility contract for roles, states, and descriptions.
/// </summary>
public class AccessibleRoleStateDescriptionInteropTests
{
    [StaTheory]
    [InlineData(false, 0x7f123456, "child role")]
    [InlineData(true, 0x7f123456, "child role")]
    [InlineData(false, "self role", -1234567)]
    [InlineData(true, "self role", -1234567)]
    [InlineData(false, null, null)]
    [InlineData(true, null, null)]
    [InlineData(false, "", null)]
    [InlineData(true, "", null)]
    [InlineData(false, null, "")]
    [InlineData(true, null, "")]
    [InlineData(false, 0, 0)]
    [InlineData(true, 0, 0)]
    public Task IAccessible_Role_PreservesNativeVariant(bool useMta, object? self, object? child)
    {
        // The imported interface preserves provider-supplied role variants for self and child.
        return RunInApartment(useMta, () =>
        {
            object?[] values = [self, child];
            using NativeProvider provider = new(values, [null, null], [null, null]);
            AssertNativeVariantTypes(provider, values, isRole: true);
            WithAccessibleClient(provider, accessible =>
            {
                AssertVariant(self, accessible.get_accRole(0));
                AssertVariant(child, accessible.get_accRole(1));
            });
        });
    }

    [StaTheory]
    [InlineData(false, unchecked((int)0x80000121), "child state")]
    [InlineData(true, unchecked((int)0x80000121), "child state")]
    [InlineData(false, "self state", 0x40000004)]
    [InlineData(true, "self state", 0x40000004)]
    [InlineData(false, null, null)]
    [InlineData(true, null, null)]
    [InlineData(false, "", null)]
    [InlineData(true, "", null)]
    [InlineData(false, null, "")]
    [InlineData(true, null, "")]
    [InlineData(false, 0, 0)]
    [InlineData(true, 0, 0)]
    public Task IAccessible_State_PreservesNativeVariant(bool useMta, object? self, object? child)
    {
        // The imported interface preserves provider-supplied state variants for self and child.
        return RunInApartment(useMta, () =>
        {
            object?[] values = [self, child];
            using NativeProvider provider = new([null, null], values, [null, null]);
            AssertNativeVariantTypes(provider, values, isRole: false);
            WithAccessibleClient(provider, accessible =>
            {
                AssertVariant(self, accessible.get_accState(0));
                AssertVariant(child, accessible.get_accState(1));
            });
        });
    }

    [StaTheory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    public Task IAccessible_MissingDescription_ReturnsNullForSFalse(bool useMta, int child)
    {
        // A missing self or child description returns S_FALSE and a null BSTR.
        return RunInApartment(useMta, () =>
        {
            string?[] descriptions = child == 0 ? [null, "child"] : ["self", null];
            using NativeProvider provider = new([null, null], [null, null], descriptions, returnSFalseForNullDescription: true);
            AssertNativeMissingDescription(provider, child);
            WithAccessibleClient(provider, accessible =>
            {
                Assert.Null(accessible.get_accDescription(child));
                Assert.Equal(descriptions[1 - child], accessible.get_accDescription(1 - child));
            });
        });
    }

    [StaTheory]
    [InlineData(false, null, "")]
    [InlineData(true, null, "")]
    [InlineData(false, "", null)]
    [InlineData(true, "", null)]
    [InlineData(false, "Root \u65e5\u672c \U0001F642\0end", "Child \u03a9 \U0001F680\0end")]
    [InlineData(true, "Root \u65e5\u672c \U0001F642\0end", "Child \u03a9 \U0001F680\0end")]
    public Task IAccessible_Description_PreservesBstr(bool useMta, string? self, string? child)
    {
        // Null, empty, Unicode, and embedded-null descriptions retain their BSTR contents.
        return RunInApartment(useMta, () =>
        {
            using NativeProvider provider = new([null, null], [null, null], [self, child]);
            WithAccessibleClient(provider, accessible =>
            {
                Assert.Equal(self, accessible.get_accDescription(0));
                Assert.Equal(child, accessible.get_accDescription(1));
            });
        });
    }

    [StaTheory]
    [InlineData(false, -1)]
    [InlineData(true, -1)]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    [InlineData(false, "invalid")]
    [InlineData(true, "invalid")]
    [InlineData(false, "invalid\0suffix")]
    [InlineData(true, "invalid\0suffix")]
    [InlineData(false, null)]
    [InlineData(true, null)]
    public Task IAccessible_InvalidChild_PropagatesProviderFailure(bool useMta, object? child)
    {
        // Invalid child variants preserve the provider's failure for all three properties.
        return RunInApartment(useMta, () =>
        {
            using NativeProvider provider = new([0, 1], [0, 1], ["self", "child"]);
            WithAccessibleClient(provider, accessible =>
            {
                AssertInvalidChild(provider, nameof(Accessibility.IAccessible.get_accRole), child, () => accessible.get_accRole(child));
                AssertInvalidChild(provider, nameof(Accessibility.IAccessible.get_accState), child, () => accessible.get_accState(child));
                AssertInvalidChild(provider, nameof(Accessibility.IAccessible.get_accDescription), child, () => accessible.get_accDescription(child));
            });
        });
    }

    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AccessibleObject_NativeClient_ReceivesSelfAndChildProperties(bool useMta)
    {
        // WinForms' managed provider exposes distinct self and child properties through its native vtable.
        return RunInApartment(useMta, VerifyWinFormsProvider);
    }

    [WinFormsTheory]
    [InlineData(0x7f123456, "child role", unchecked((int)0x80000121), "child state", "Root \u65e5\u672c \U0001F642\0end", "Child \u03a9 \U0001F680\0end")]
    [InlineData("self role", -1234567, "self state", 0x40000004, null, "")]
    [InlineData(null, null, null, null, "", null)]
    [InlineData("", null, "", null, "self", "child")]
    [InlineData(null, "", null, "", null, "")]
    public async Task IAccessible_CrossApartment_PreservesSelfAndChildProperties(
        object? selfRole,
        object? childRole,
        object? selfState,
        object? childState,
        string? selfDescription,
        string? childDescription)
    {
        // An MTA client receives variants, descriptions, and HRESULTs from an STA provider through a COM proxy.
        Assert.Equal(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
        int serverThreadId = Environment.CurrentManagedThreadId;
        using NativeProvider provider = new(
            [selfRole, childRole],
            [selfState, childState],
            [selfDescription, childDescription],
            returnSFalseForNullDescription: true);
        using AgileComPointer<UIA.IAccessible> agile = CreateAgileProvider(provider, out nint original);

        await Task.Run(
            () => VerifyCrossApartment(
                agile,
                original,
                selfRole,
                childRole,
                selfState,
                childState,
                selfDescription,
                childDescription),
            TestContext.Current.CancellationToken);

        Assert.True(provider.Calls.Count >= 4);
        AssertCall(provider.Calls[^4], nameof(Accessibility.IAccessible.get_accDescription), 1, serverThreadId);
        AssertCall(provider.Calls[^3], nameof(Accessibility.IAccessible.get_accRole), -1, serverThreadId);
        AssertCall(provider.Calls[^2], nameof(Accessibility.IAccessible.get_accState), -1, serverThreadId);
        AssertCall(provider.Calls[^1], nameof(Accessibility.IAccessible.get_accDescription), -1, serverThreadId);
    }

    private static Task RunInApartment(bool useMta, Action action)
    {
        Assert.Equal(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
        if (!useMta)
        {
            action();
            return Task.CompletedTask;
        }

        return Task.Run(() =>
        {
            Assert.Equal(ApartmentState.MTA, Thread.CurrentThread.GetApartmentState());
            action();
        }, TestContext.Current.CancellationToken);
    }

    private static unsafe void WithAccessibleClient(NativeProvider provider, Action<Accessibility.IAccessible> action)
    {
        using var native = ComHelpers.GetComScope<UIA.IAccessible>(provider);
        WithAccessibleClient(native.Value, action);
    }

    private static unsafe void WithAccessibleClient(UIA.IAccessible* native, Action<Accessibility.IAccessible> action)
    {
        object client = Marshal.GetObjectForIUnknown((nint)native);
        try
        {
            Assert.True(Marshal.IsComObject(client));
            action((Accessibility.IAccessible)client);
        }
        finally
        {
            if (Marshal.IsComObject(client))
            {
                Marshal.FinalReleaseComObject(client);
            }
        }
    }

    private static unsafe void AssertNativeVariantTypes(NativeProvider provider, object?[] values, bool isRole)
    {
        using var native = ComHelpers.GetComScope<UIA.IAccessible>(provider);
        AssertNativeVariantTypes(native.Value, values, isRole);
    }

    private static unsafe void AssertNativeVariantTypes(UIA.IAccessible* native, object?[] values, bool isRole)
    {
        for (int child = 0; child < values.Length; child++)
        {
            using VARIANT result = default;
            HRESULT hr = isRole
                ? native->get_accRole((VARIANT)child, &result)
                : native->get_accState((VARIANT)child, &result);
            Assert.Equal(HRESULT.S_OK, hr);
            Assert.Equal(ExpectedVariantType(values[child]), result.vt);
        }
    }

    private static unsafe void AssertNativeMissingDescription(NativeProvider provider, int child)
    {
        using var native = ComHelpers.GetComScope<UIA.IAccessible>(provider);
        AssertNativeMissingDescription(native.Value, child);
    }

    private static unsafe void AssertNativeMissingDescription(UIA.IAccessible* native, int child)
    {
        using BSTR result = default;
        Assert.Equal(HRESULT.S_FALSE, native->get_accDescription((VARIANT)child, &result));
        Assert.True(result.IsNull);
    }

    private static unsafe void AssertNativeInvalidChild(UIA.IAccessible* native)
    {
        using VARIANT role = default;
        using VARIANT state = default;
        using BSTR description = default;
        Assert.Equal(HRESULT.E_INVALIDARG, native->get_accRole((VARIANT)(-1), &role));
        Assert.Equal(VARENUM.VT_EMPTY, role.vt);
        Assert.Equal(HRESULT.E_INVALIDARG, native->get_accState((VARIANT)(-1), &state));
        Assert.Equal(VARENUM.VT_EMPTY, state.vt);
        Assert.Equal(HRESULT.E_INVALIDARG, native->get_accDescription((VARIANT)(-1), &description));
        Assert.True(description.IsNull);
    }

    private static unsafe AgileComPointer<UIA.IAccessible> CreateAgileProvider(NativeProvider provider, out nint original)
    {
        using var native = ComHelpers.GetComScope<UIA.IAccessible>(provider);
        original = (nint)native.Value;
        return new(native.Value, takeOwnership: false);
    }

    private static unsafe void VerifyCrossApartment(
        AgileComPointer<UIA.IAccessible> agile,
        nint original,
        object? selfRole,
        object? childRole,
        object? selfState,
        object? childState,
        string? selfDescription,
        string? childDescription)
    {
        Assert.Equal(ApartmentState.MTA, Thread.CurrentThread.GetApartmentState());
        using var native = agile.GetInterface();
        Assert.NotEqual(original, (nint)native.Value);
        AssertNativeVariantTypes(native.Value, [selfRole, childRole], isRole: true);
        AssertNativeVariantTypes(native.Value, [selfState, childState], isRole: false);
        if (selfDescription is null)
        {
            AssertNativeMissingDescription(native.Value, 0);
        }

        if (childDescription is null)
        {
            AssertNativeMissingDescription(native.Value, 1);
        }

        AssertNativeInvalidChild(native.Value);
        WithAccessibleClient(native.Value, accessible =>
        {
            AssertVariant(selfRole, accessible.get_accRole(0));
            AssertVariant(childRole, accessible.get_accRole(1));
            AssertVariant(selfState, accessible.get_accState(0));
            AssertVariant(childState, accessible.get_accState(1));
            Assert.Equal(selfDescription, accessible.get_accDescription(0));
            Assert.Equal(childDescription, accessible.get_accDescription(1));
            AssertInvalidChild(() => accessible.get_accRole(-1));
            AssertInvalidChild(() => accessible.get_accState(-1));
            AssertInvalidChild(() => accessible.get_accDescription(-1));
        });
    }

    private static VARENUM ExpectedVariantType(object? value)
        => value switch
        {
            null => VARENUM.VT_EMPTY,
            int => VARENUM.VT_I4,
            string => VARENUM.VT_BSTR,
            _ => throw new InvalidOperationException($"Unexpected test value type: {value.GetType()}")
        };

    private static void AssertVariant(object? expected, object? actual)
    {
        switch (expected)
        {
            case int integer:
                Assert.Equal(integer, Assert.IsType<int>(actual));
                break;
            case string text:
                Assert.Equal(text, Assert.IsType<string>(actual));
                break;
            case null:
                Assert.Null(actual);
                break;
            default:
                throw new InvalidOperationException($"Unexpected test value type: {expected.GetType()}");
        }
    }

    private static void AssertInvalidChild(Action action)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(action);
        Assert.Equal(HRESULT.E_INVALIDARG.Value, exception.HResult);
    }

    private static void AssertInvalidChild(NativeProvider provider, string member, object? child, Action action)
    {
        int previousCallCount = provider.Calls.Count;
        AssertInvalidChild(action);
        Assert.Equal(previousCallCount + 1, provider.Calls.Count);
        AssertCall(provider.Calls[^1], member, child, Environment.CurrentManagedThreadId);
    }

    private static void AssertCall(
        (string Member, VARENUM Type, object? Value, int ThreadId) call,
        string member,
        object? child,
        int threadId)
    {
        Assert.Equal(member, call.Member);
        Assert.Equal(ExpectedVariantType(child), call.Type);
        AssertVariant(child, call.Value);
        Assert.Equal(threadId, call.ThreadId);
    }

    private static unsafe void VerifyWinFormsProvider()
    {
        const int SelfRole = 0x7f123456;
        const int ChildRole = -1234567;
        const int SelfState = unchecked((int)0x80000121);
        const int ChildState = 0x40000004;
        const string SelfDescription = "Root \u65e5\u672c \U0001F642\0end";
        const string ChildDescription = "Child \u03a9 \U0001F680\0end";
        WinFormsProvider child = new(ChildRole, ChildState, ChildDescription);
        WinFormsProvider provider = new(SelfRole, SelfState, SelfDescription, child);

        using var native = ComHelpers.GetComScope<UIA.IAccessible>(provider);
        VerifyChild(native.Value, 0, SelfRole, SelfState, SelfDescription);
        VerifyChild(native.Value, 1, ChildRole, ChildState, ChildDescription);
    }

    private static unsafe void VerifyChild(
        UIA.IAccessible* accessible,
        int child,
        int expectedRole,
        int expectedState,
        string expectedDescription)
    {
        using VARIANT role = default;
        Assert.Equal(HRESULT.S_OK, accessible->get_accRole((VARIANT)child, &role));
        Assert.Equal(VARENUM.VT_I4, role.vt);
        Assert.Equal(expectedRole, (int)role);

        using VARIANT state = default;
        Assert.Equal(HRESULT.S_OK, accessible->get_accState((VARIANT)child, &state));
        Assert.Equal(VARENUM.VT_I4, state.vt);
        Assert.Equal(expectedState, (int)state);

        using BSTR description = default;
        Assert.Equal(HRESULT.S_OK, accessible->get_accDescription((VARIANT)child, &description));
        Assert.Equal(expectedDescription, description.ToString());
    }

    /// <summary>
    ///  Supplies distinct managed properties for the WinForms native accessibility adapter.
    /// </summary>
    private sealed class WinFormsProvider(int role, int state, string description, AccessibleObject? child = null) : AccessibleObject
    {
        public override AccessibleRole Role => (AccessibleRole)role;
        public override AccessibleStates State => (AccessibleStates)state;
        public override string Description => description;
        public override int GetChildCount() => child is null ? 0 : 1;
        public override AccessibleObject? GetChild(int index) => index == 0 ? child : null;
    }

    /// <summary>
    ///  Exposes configurable native variants and BSTRs through the standard accessibility COM wrapper.
    /// </summary>
    private sealed unsafe class NativeProvider(
        object?[] roles,
        object?[] states,
        string?[] descriptions,
        bool returnSFalseForNullDescription = false) :
        UIA.AccessibleDispatch,
        UIA.IAccessible.Interface,
        IManagedWrapper<UIA.IAccessible, IDispatch, IDispatchEx>
    {
        public List<(string Member, VARENUM Type, object? Value, int ThreadId)> Calls { get; } = [];

        HRESULT UIA.IAccessible.Interface.get_accRole(VARIANT child, VARIANT* role)
            => WriteVariant(child, role, roles, nameof(Accessibility.IAccessible.get_accRole));

        HRESULT UIA.IAccessible.Interface.get_accState(VARIANT child, VARIANT* state)
            => WriteVariant(child, state, states, nameof(Accessibility.IAccessible.get_accState));

        HRESULT UIA.IAccessible.Interface.get_accDescription(VARIANT child, BSTR* description)
        {
            ObserveChild(child, nameof(Accessibility.IAccessible.get_accDescription));
            if (description is null)
            {
                return HRESULT.E_POINTER;
            }

            *description = default;
            if (!TryGetChildIndex(child, out int index))
            {
                return HRESULT.E_INVALIDARG;
            }

            if (returnSFalseForNullDescription && descriptions[index] is null)
            {
                return HRESULT.S_FALSE;
            }

            *description = new BSTR(descriptions[index]);
            return HRESULT.S_OK;
        }

        private HRESULT WriteVariant(VARIANT child, VARIANT* result, object?[] values, string member)
        {
            ObserveChild(child, member);
            if (result is null)
            {
                return HRESULT.E_POINTER;
            }

            *result = default;
            if (!TryGetChildIndex(child, out int index))
            {
                return HRESULT.E_INVALIDARG;
            }

            *result = VARIANT.FromObject(values[index]);
            return HRESULT.S_OK;
        }

        private void ObserveChild(VARIANT child, string member)
        {
            object? value = child.vt == VARENUM.VT_BSTR ? child.data.bstrVal.ToString() : child.ToObject();
            Calls.Add((member, child.vt, value, Environment.CurrentManagedThreadId));
        }

        private static bool TryGetChildIndex(VARIANT child, out int index)
        {
            index = child.data.intVal;
            return child.vt is VARENUM.VT_I4 or VARENUM.VT_INT && index is 0 or 1;
        }

        HRESULT UIA.IAccessible.Interface.get_accParent(IDispatch** parent) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.get_accChildCount(int* count) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.get_accChild(VARIANT child, IDispatch** result) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.get_accName(VARIANT child, BSTR* name) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.get_accValue(VARIANT child, BSTR* value) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.get_accHelp(VARIANT child, BSTR* help) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.get_accHelpTopic(BSTR* file, VARIANT child, int* topic) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.get_accKeyboardShortcut(VARIANT child, BSTR* shortcut) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.get_accFocus(VARIANT* child) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.get_accSelection(VARIANT* children) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.get_accDefaultAction(VARIANT child, BSTR* action) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.accSelect(int flags, VARIANT child) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.accLocation(int* x, int* y, int* width, int* height, VARIANT child) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.accNavigate(int direction, VARIANT start, VARIANT* end) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.accHitTest(int x, int y, VARIANT* child) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.accDoDefaultAction(VARIANT child) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.put_accName(VARIANT child, BSTR name) => HRESULT.E_NOTIMPL;
        HRESULT UIA.IAccessible.Interface.put_accValue(VARIANT child, BSTR value) => HRESULT.E_NOTIMPL;
    }
}
