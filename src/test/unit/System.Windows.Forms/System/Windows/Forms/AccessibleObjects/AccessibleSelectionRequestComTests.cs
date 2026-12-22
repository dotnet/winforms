// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.InteropServices;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using ManagedAccessible = Accessibility.IAccessible;
using NativeAccessibility = Windows.Win32.UI.Accessibility;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Tests selection requests across the managed and native accessibility interfaces.
/// </summary>
public unsafe class AccessibleSelectionRequestComTests
{
    private const int ChildId = 7;
    private const int DispatchIdAccSelect = -5014;
    private const int UnknownSelectionFlag = 0x20;
    private const int ParameterNotFound = unchecked((int)0x80020004);
    private const int RejectedSelection = unchecked((int)0x80040201);

    private static readonly TimeSpan s_threadTimeout = TimeSpan.FromSeconds(30);
    private static readonly PropertyInfo s_systemAccessibleProperty = typeof(AccessibleObject)
        .GetProperty(nameof(AccessibleObject.SystemIAccessible), BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingMemberException(typeof(AccessibleObject).FullName, nameof(AccessibleObject.SystemIAccessible));

    // AccessibleObject has no public disposal hook for its type-information-owning adapter.
    private static readonly FieldInfo s_dispatchAdapterField = typeof(AccessibleObject)
        .GetField("_dispatchAdapter", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingFieldException(typeof(AccessibleObject).FullName, "_dispatchAdapter");

    public static TheoryData<int> SelectionFlags => new()
    {
        (int)AccessibleSelection.None,
        (int)AccessibleSelection.TakeFocus,
        (int)AccessibleSelection.TakeSelection,
        (int)AccessibleSelection.ExtendSelection,
        (int)AccessibleSelection.AddSelection,
        (int)AccessibleSelection.RemoveSelection,
        (int)(AccessibleSelection.TakeFocus | AccessibleSelection.TakeSelection),
        (int)(AccessibleSelection.TakeSelection | AccessibleSelection.ExtendSelection),
        (int)(AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection),
        UnknownSelectionFlag,
        int.MinValue,
        int.MaxValue,
        -1
    };

    public static TheoryData<object?, int> ChildValues => new()
    {
        { null, (int)VARENUM.VT_EMPTY },
        { typeof(DBNull), (int)VARENUM.VT_NULL },
        { 0, (int)VARENUM.VT_I4 },
        { 1, (int)VARENUM.VT_I4 },
        { -1, (int)VARENUM.VT_I4 },
        { int.MinValue, (int)VARENUM.VT_I4 },
        { int.MaxValue, (int)VARENUM.VT_I4 },
        { (short)-7, (int)VARENUM.VT_I2 },
        { (sbyte)-8, (int)VARENUM.VT_I1 },
        { (byte)8, (int)VARENUM.VT_UI1 },
        { (ushort)9, (int)VARENUM.VT_UI2 },
        { 4294967295U, (int)VARENUM.VT_UI4 },
        { 4294967296L, (int)VARENUM.VT_I8 },
        { 4294967296UL, (int)VARENUM.VT_UI8 },
        { string.Empty, (int)VARENUM.VT_BSTR },
        { "child \u03a9", (int)VARENUM.VT_BSTR },
        { "child\0suffix", (int)VARENUM.VT_BSTR },
        { true, (int)VARENUM.VT_BOOL },
        { false, (int)VARENUM.VT_BOOL },
        { 1.25f, (int)VARENUM.VT_R4 },
        { 1.25, (int)VARENUM.VT_R8 },
        { 1.0000000000000002, (int)VARENUM.VT_R8 },
        { 12.5m, (int)VARENUM.VT_DECIMAL },
        { new DateTime(2024, 1, 2), (int)VARENUM.VT_DATE }
    };

    public static TheoryData<int, object?> NativeRequests => new()
    {
        { 0, null },
        { (int)AccessibleSelection.TakeFocus, 0 },
        { (int)(AccessibleSelection.TakeFocus | AccessibleSelection.TakeSelection), 1 },
        { (int)(AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection), -1 },
        { UnknownSelectionFlag, int.MaxValue },
        { int.MinValue, (short)-7 },
        { (int)AccessibleSelection.TakeFocus, string.Empty },
        { int.MaxValue, "child \u03a9" },
        { (int)AccessibleSelection.TakeFocus, "child\0suffix" },
        { -1, true },
        { (int)AccessibleSelection.TakeSelection, typeof(DBNull) },
        { UnknownSelectionFlag, (sbyte)-8 },
        { UnknownSelectionFlag, (byte)8 },
        { UnknownSelectionFlag, (ushort)9 },
        { UnknownSelectionFlag, 4294967295U },
        { UnknownSelectionFlag, -4294967296L },
        { UnknownSelectionFlag, 4294967296UL },
        { UnknownSelectionFlag, false },
        { UnknownSelectionFlag, 1.25f },
        { UnknownSelectionFlag, 1.0000000000000002 },
        { UnknownSelectionFlag, 12.5m },
        { UnknownSelectionFlag, new DateTime(2024, 1, 2) }
    };

    // A managed STA client forwards every selection bit to the native provider, including unsupported combinations.
    [StaTheory]
    [MemberData(nameof(SelectionFlags))]
    public void ManagedClient_ForwardsFlags_Sta(int flags)
        => VerifyManagedFlags(flags, ApartmentState.STA);

    // A managed MTA client forwards the same flags without interpreting or rejecting them.
    [Theory]
    [MemberData(nameof(SelectionFlags))]
    public void ManagedClient_ForwardsFlags_Mta(int flags)
        => RunInMta(() => VerifyManagedFlags(flags, ApartmentState.MTA));

    // A managed STA client preserves the VARIANT type and value of an explicit child argument.
    [StaTheory]
    [MemberData(nameof(ChildValues))]
    public void ManagedClient_ForwardsChildVariant_Sta(object? child, int expectedType)
        => VerifyManagedChild(child, expectedType, ApartmentState.STA);

    // A managed MTA client preserves the same child VARIANT types and values.
    [Theory]
    [MemberData(nameof(ChildValues))]
    public void ManagedClient_ForwardsChildVariant_Mta(object? child, int expectedType)
        => RunInMta(() => VerifyManagedChild(child, expectedType, ApartmentState.MTA));

    // Omitting the optional child sends the COM missing-parameter VARIANT to an STA provider.
    [StaFact]
    public void ManagedClient_OmittedChild_Sta()
        => VerifyOmittedChild(ApartmentState.STA);

    // Omitting the optional child sends the same COM missing-parameter VARIANT in an MTA.
    [Fact]
    public void ManagedClient_OmittedChild_Mta()
        => RunInMta(() => VerifyOmittedChild(ApartmentState.MTA));

    // An STA provider receives an explicit error VARIANT even when the child is not a valid selection target.
    [StaFact]
    public void ManagedClient_ErrorChild_Sta()
        => VerifyErrorChild(ApartmentState.STA);

    // An MTA provider receives the same explicit error VARIANT without wrapper validation.
    [Fact]
    public void ManagedClient_ErrorChild_Mta()
        => RunInMta(() => VerifyErrorChild(ApartmentState.MTA));

    // A COM interface passed as an STA child remains an IDispatch VARIANT referring to the original object.
    [StaFact]
    public void ManagedClient_DispatchChild_Sta()
        => VerifyComChild(ApartmentState.STA, unknown: false);

    // A COM interface passed as an MTA child keeps the same type and identity.
    [Fact]
    public void ManagedClient_DispatchChild_Mta()
        => RunInMta(() => VerifyComChild(ApartmentState.MTA, unknown: false));

    // An STA provider receives an explicitly unknown COM interface with its identity intact.
    [StaFact]
    public void ManagedClient_UnknownChild_Sta()
        => VerifyComChild(ApartmentState.STA, unknown: true);

    // An MTA provider receives the same unknown interface without conversion to IDispatch.
    [Fact]
    public void ManagedClient_UnknownChild_Mta()
        => RunInMta(() => VerifyComChild(ApartmentState.MTA, unknown: true));

    // An STA native provider can reject contradictory selection flags.
    [StaFact]
    public void ManagedClient_ProviderFailure_Sta()
        => VerifyProviderFailure(ApartmentState.STA);

    // An MTA provider's selection failure reaches the managed client unchanged.
    [Fact]
    public void ManagedClient_ProviderFailure_Mta()
        => RunInMta(() => VerifyProviderFailure(ApartmentState.MTA));

    // An STA provider may return a successful nonzero HRESULT for a selection request.
    [StaFact]
    public void ManagedClient_ProviderSuccessFalse_Sta()
        => VerifyProviderSuccessFalse(ApartmentState.STA);

    // An MTA provider may also return a successful nonzero HRESULT.
    [Fact]
    public void ManagedClient_ProviderSuccessFalse_Mta()
        => RunInMta(() => VerifyProviderSuccessFalse(ApartmentState.MTA));

    // A native STA client sends selection bits and child VARIANTs to a managed accessibility provider.
    [StaTheory]
    [MemberData(nameof(NativeRequests))]
    public void NativeClient_ForwardsRequests_Sta(int flags, object? child)
        => VerifyNativeRequest(flags, child, ApartmentState.STA);

    // A native MTA client preserves those request arguments across the same COM interface.
    [Theory]
    [MemberData(nameof(NativeRequests))]
    public void NativeClient_ForwardsRequests_Mta(int flags, object? child)
        => RunInMta(() => VerifyNativeRequest(flags, child, ApartmentState.MTA));

    // An STA native client distinguishes the missing-child VARIANT from an integer with the same bits.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeClient_MissingChild_Sta(bool missing)
        => VerifyNativeMissingChild(missing, ApartmentState.STA);

    // An MTA native client preserves the same distinction for the optional child.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeClient_MissingChild_Mta(bool missing)
        => RunInMta(() => VerifyNativeMissingChild(missing, ApartmentState.MTA));

    // A native STA client preserves COM child identity when calling a managed provider.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeClient_ManagedProvider_ComChild_Sta(bool unknown)
        => VerifyManagedProviderComChild(unknown, ApartmentState.STA);

    // A native MTA client preserves the same COM child identities.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeClient_ManagedProvider_ComChild_Mta(bool unknown)
        => RunInMta(() => VerifyManagedProviderComChild(unknown, ApartmentState.MTA));

    // A native STA automation client invokes a managed provider with an explicit or omitted child.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDispatchClient_ManagedProvider_Sta(bool omitted)
        => VerifyManagedProviderDispatch(omitted, ApartmentState.STA);

    // A native MTA automation client forwards the same request to a managed provider.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDispatchClient_ManagedProvider_Mta(bool omitted)
        => RunInMta(() => VerifyManagedProviderDispatch(omitted, ApartmentState.MTA));

    // A native STA automation client invokes a test provider through WinForms dispatch by the selection DISPID.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDispatchClient_NativeProvider_Sta(bool omitted)
        => VerifyNativeProviderDispatch(omitted, ApartmentState.STA);

    // A native MTA automation client forwards an explicit or omitted child through WinForms dispatch.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDispatchClient_NativeProvider_Mta(bool omitted)
        => RunInMta(() => VerifyNativeProviderDispatch(omitted, ApartmentState.MTA));

    // An exception from the managed STA provider becomes its HRESULT for a native client.
    [StaFact]
    public void NativeClient_ProviderFailure_Sta()
        => VerifyNativeProviderFailure(ApartmentState.STA);

    // An exception from the managed MTA provider becomes the same HRESULT for a native client.
    [Fact]
    public void NativeClient_ProviderFailure_Mta()
        => RunInMta(() => VerifyNativeProviderFailure(ApartmentState.MTA));

    // A native STA client sends every selection bit through the real WinForms accessible object.
    [StaTheory]
    [MemberData(nameof(SelectionFlags))]
    public void NativeClient_AccessibleObject_ForwardsFlags_Sta(int flags)
        => VerifyAccessibleObjectFlags(flags, ApartmentState.STA);

    // The real WinForms accessible object forwards the same flags in an MTA.
    [Theory]
    [MemberData(nameof(SelectionFlags))]
    public void NativeClient_AccessibleObject_ForwardsFlags_Mta(int flags)
        => RunInMta(() => VerifyAccessibleObjectFlags(flags, ApartmentState.MTA));

    // A native STA client can use the supported representations of the accessible object itself.
    [StaTheory]
    [InlineData((int)VARENUM.VT_EMPTY, 0)]
    [InlineData((int)VARENUM.VT_I4, 0)]
    [InlineData((int)VARENUM.VT_ERROR, ParameterNotFound)]
    [InlineData((int)VARENUM.VT_I4, ParameterNotFound)]
    public void NativeClient_AccessibleObject_SelfChild_Sta(int childType, int childValue)
        => VerifyAccessibleObjectSelf(childType, childValue, ApartmentState.STA);

    // An MTA native client reaches the same accessible object for each self representation.
    [Theory]
    [InlineData((int)VARENUM.VT_EMPTY, 0)]
    [InlineData((int)VARENUM.VT_I4, 0)]
    [InlineData((int)VARENUM.VT_ERROR, ParameterNotFound)]
    [InlineData((int)VARENUM.VT_I4, ParameterNotFound)]
    public void NativeClient_AccessibleObject_SelfChild_Mta(int childType, int childValue)
        => RunInMta(() => VerifyAccessibleObjectSelf(childType, childValue, ApartmentState.MTA));

    // A native STA selection request reaches the specified managed child without changing its flags.
    [StaFact]
    public void NativeClient_AccessibleObject_ChildSelection_Sta()
        => VerifyAccessibleObjectChild(ApartmentState.STA);

    // An MTA selection request reaches that child with the same flags.
    [Fact]
    public void NativeClient_AccessibleObject_ChildSelection_Mta()
        => RunInMta(() => VerifyAccessibleObjectChild(ApartmentState.MTA));

    // The default client object returns success after forwarding flags, even when its STA provider rejects them.
    [StaTheory]
    [InlineData(false, UnknownSelectionFlag)]
    [InlineData(true, UnknownSelectionFlag)]
    [InlineData(false, int.MinValue)]
    [InlineData(true, int.MinValue)]
    [InlineData(false, -1)]
    [InlineData(true, -1)]
    [InlineData(false, int.MaxValue)]
    [InlineData(true, int.MaxValue)]
    public void NativeClient_AccessibleObject_DefaultSelectionReturnsSuccess_Sta(bool reject, int flags)
        => VerifyDefaultClientSelection(reject, flags, ApartmentState.STA);

    // The default client object has the same legacy HRESULT behavior on an MTA.
    [Theory]
    [InlineData(false, UnknownSelectionFlag)]
    [InlineData(true, UnknownSelectionFlag)]
    [InlineData(false, int.MinValue)]
    [InlineData(true, int.MinValue)]
    [InlineData(false, -1)]
    [InlineData(true, -1)]
    [InlineData(false, int.MaxValue)]
    [InlineData(true, int.MaxValue)]
    public void NativeClient_AccessibleObject_DefaultSelectionReturnsSuccess_Mta(bool reject, int flags)
        => RunInMta(() => VerifyDefaultClientSelection(reject, flags, ApartmentState.MTA));

    // An STA client treats a by-reference child ID as self instead of selecting the indexed child.
    [StaFact]
    public void NativeClient_AccessibleObject_ByRefChildSelectsSelf_Sta()
        => VerifyAccessibleObjectByRefChild(ApartmentState.STA);

    // An MTA client observes the same legacy handling of a by-reference child ID.
    [Fact]
    public void NativeClient_AccessibleObject_ByRefChildSelectsSelf_Mta()
        => RunInMta(() => VerifyAccessibleObjectByRefChild(ApartmentState.MTA));

    // A client object forwards an unknown child to its provider, or reports that no provider exists.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeClient_AccessibleObject_UnknownChild_Sta(bool hasProvider)
        => VerifyUnknownClientChild(hasProvider, ApartmentState.STA);

    // An MTA client observes the same fallback behavior for an unknown child.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeClient_AccessibleObject_UnknownChild_Mta(bool hasProvider)
        => RunInMta(() => VerifyUnknownClientChild(hasProvider, ApartmentState.MTA));

    // A non-client WinForms wrapper forwards native STA requests to its underlying provider.
    [StaTheory]
    [MemberData(nameof(NativeRequests))]
    public void NativeClient_NonClientWrapper_ForwardsRequests_Sta(int flags, object? child)
        => VerifyNonClientWrapperRequest(flags, child, ApartmentState.STA);

    // The non-client wrapper forwards native MTA requests without interpreting their VARIANTs.
    [Theory]
    [MemberData(nameof(NativeRequests))]
    public void NativeClient_NonClientWrapper_ForwardsRequests_Mta(int flags, object? child)
        => RunInMta(() => VerifyNonClientWrapperRequest(flags, child, ApartmentState.MTA));

    // A managed COM client's omitted child crosses the non-client wrapper as a missing-parameter VARIANT.
    [StaFact]
    public void ManagedClient_NonClientWrapper_OmittedChild_Sta()
        => VerifyNonClientWrapperOmittedChild(ApartmentState.STA);

    // A managed COM client's omitted child crosses the non-client wrapper in an MTA.
    [Fact]
    public void ManagedClient_NonClientWrapper_OmittedChild_Mta()
        => RunInMta(() => VerifyNonClientWrapperOmittedChild(ApartmentState.MTA));

    // Direct managed calls preserve an integer child but normalize omission to VT_EMPTY on an STA.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ManagedInterface_NonClientWrapper_Child_Sta(bool omitted)
        => VerifyManagedInterfaceChild(omitted, ApartmentState.STA);

    // Direct managed calls use the same legacy child conversion on an MTA.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ManagedInterface_NonClientWrapper_Child_Mta(bool omitted)
        => RunInMta(() => VerifyManagedInterfaceChild(omitted, ApartmentState.MTA));

    // A non-client wrapper preserves a native by-reference child VARIANT on an STA.
    [StaFact]
    public void NativeClient_NonClientWrapper_ByRefChild_Sta()
        => VerifyNonClientWrapperByRefChild(ApartmentState.STA);

    // The non-client wrapper preserves the same by-reference VARIANT on an MTA.
    [Fact]
    public void NativeClient_NonClientWrapper_ByRefChild_Mta()
        => RunInMta(() => VerifyNonClientWrapperByRefChild(ApartmentState.MTA));

    // A non-client STA wrapper preserves the type and identity of a native COM child.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeClient_NonClientWrapper_ComChild_Sta(bool unknown)
        => VerifyNonClientWrapperComChild(unknown, ApartmentState.STA);

    // A non-client MTA wrapper preserves the same COM child type and identity.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeClient_NonClientWrapper_ComChild_Mta(bool unknown)
        => RunInMta(() => VerifyNonClientWrapperComChild(unknown, ApartmentState.MTA));

    // A non-client STA wrapper returns its underlying provider's selection failure.
    [StaFact]
    public void NativeClient_NonClientWrapper_ProviderFailure_Sta()
        => VerifyNonClientWrapperFailure(ApartmentState.STA);

    // A non-client MTA wrapper returns the same provider-defined failure.
    [Fact]
    public void NativeClient_NonClientWrapper_ProviderFailure_Mta()
        => RunInMta(() => VerifyNonClientWrapperFailure(ApartmentState.MTA));

    // A WinForms provider's STA selection exception is returned as its original HRESULT.
    [StaFact]
    public void NativeClient_AccessibleObject_ProviderException_Sta()
        => VerifyAccessibleObjectException(ApartmentState.STA);

    // The WinForms COM wrapper returns the same provider-defined failure in an MTA.
    [Fact]
    public void NativeClient_AccessibleObject_ProviderException_Mta()
        => RunInMta(() => VerifyAccessibleObjectException(ApartmentState.MTA));

    // A managed STA provider's COMException keeps its provider-defined HRESULT.
    [StaFact]
    public void NativeClient_ManagedProvider_ComException_Sta()
        => VerifyManagedProviderComException(ApartmentState.STA);

    // A managed MTA provider's COMException keeps its provider-defined HRESULT.
    [Fact]
    public void NativeClient_ManagedProvider_ComException_Mta()
        => RunInMta(() => VerifyManagedProviderComException(ApartmentState.MTA));

    // An STA automation client receives a native provider's selection failure and its HRESULT.
    [StaFact]
    public void NativeDispatchClient_ProviderFailure_Sta()
        => VerifyNativeDispatchProviderFailure(ApartmentState.STA);

    // An MTA automation client receives the same provider-defined failure.
    [Fact]
    public void NativeDispatchClient_ProviderFailure_Mta()
        => RunInMta(() => VerifyNativeDispatchProviderFailure(ApartmentState.MTA));

    // Native STA automation forwards unusual selection flags to the real WinForms provider.
    [StaTheory]
    [InlineData(false, UnknownSelectionFlag)]
    [InlineData(true, int.MinValue)]
    [InlineData(false, -1)]
    [InlineData(true, (int)(AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection))]
    public void NativeDispatchClient_AccessibleObject_ForwardsFlags_Sta(bool omitted, int flags)
        => VerifyAccessibleObjectDispatch(omitted, flags, ApartmentState.STA);

    // Native MTA automation forwards the same selection flags to the real WinForms provider.
    [Theory]
    [InlineData(false, UnknownSelectionFlag)]
    [InlineData(true, int.MinValue)]
    [InlineData(false, -1)]
    [InlineData(true, (int)(AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection))]
    public void NativeDispatchClient_AccessibleObject_ForwardsFlags_Mta(bool omitted, int flags)
        => RunInMta(() => VerifyAccessibleObjectDispatch(omitted, flags, ApartmentState.MTA));

    // An STA automation client can select a managed child through the WinForms provider.
    [StaFact]
    public void NativeDispatchClient_AccessibleObject_ChildSelection_Sta()
        => VerifyAccessibleObjectDispatchChild(ApartmentState.STA);

    // An MTA automation client can select the same managed child.
    [Fact]
    public void NativeDispatchClient_AccessibleObject_ChildSelection_Mta()
        => RunInMta(() => VerifyAccessibleObjectDispatchChild(ApartmentState.MTA));

    // An STA automation client treats a COM child as self on the default client object.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDispatchClient_AccessibleObject_ComChildSelectsSelf_Sta(bool unknown)
        => VerifyAccessibleObjectDispatchComChild(unknown, ApartmentState.STA);

    // An MTA automation client treats the same COM child types as self.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDispatchClient_AccessibleObject_ComChildSelectsSelf_Mta(bool unknown)
        => RunInMta(() => VerifyAccessibleObjectDispatchComChild(unknown, ApartmentState.MTA));

    // An STA automation client preserves a COM child through the non-client WinForms wrapper.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDispatchClient_NonClientWrapper_ComChild_Sta(bool unknown)
        => VerifyNonClientWrapperDispatchComChild(unknown, ApartmentState.STA);

    // An MTA automation client preserves the same COM child type and identity through the wrapper.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDispatchClient_NonClientWrapper_ComChild_Mta(bool unknown)
        => RunInMta(() => VerifyNonClientWrapperDispatchComChild(unknown, ApartmentState.MTA));

    // An STA automation client preserves the type and identity of a COM child argument.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDispatchClient_ComChild_Sta(bool unknown)
        => VerifyDispatchComChild(unknown, ApartmentState.STA);

    // An MTA automation client preserves the same COM child identity and VARIANT type.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeDispatchClient_ComChild_Mta(bool unknown)
        => RunInMta(() => VerifyDispatchComChild(unknown, ApartmentState.MTA));

    // A native MTA client preserves an explicit or missing child through an STA non-client COM proxy.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task NativeClient_NonClientWrapper_CrossApartment(bool reject, bool missing)
    {
        StaSelectionServer server = await GetStaSelectionServerAsync(reject);
        Task<(HRESULT result, nint proxy)> call;
        try
        {
            call = StartInMta(() =>
            {
                try
                {
                    return InvokeCrossApartmentSelection(server.Accessible, missing);
                }
                finally
                {
                    server.Release();
                }
            });
        }
        catch
        {
            server.Release();
            server.Release();
            throw;
        }

        try
        {
            (HRESULT result, nint proxy) = await call.WaitAsync(s_threadTimeout, TestContext.Current.CancellationToken);

            Assert.NotEqual(server.OriginalPointer, proxy);
            Assert.Equal(reject ? (HRESULT)RejectedSelection : HRESULT.S_OK, result);
            Assert.Equal(1, server.Provider.CallCount);
            Assert.Equal(UnknownSelectionFlag, server.Provider.LastFlags);
            Assert.Equal(missing ? VARENUM.VT_ERROR : VARENUM.VT_I4, server.Provider.LastChildType);
            Assert.Equal(missing ? ParameterNotFound : ChildId, Assert.IsType<int>(server.Provider.LastChild));
        }
        finally
        {
            server.Release();
            if (call.IsCompleted)
            {
                // Cleanup stays bounded even if test cancellation has been signaled.
                await server.Stopped.WaitAsync(s_threadTimeout);
            }
        }
    }

    // A stalled STA provider cannot block the timeout or be stopped while the worker still owns it.
    [WinFormsFact]
    public async Task NativeClient_NonClientWrapper_StalledProviderDoesNotBlockTimeout()
    {
        StaSelectionServer server = await GetStaSelectionServerAsync(reject: false);
        TaskCompletionSource<bool> entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        server.Provider.BeforeSelect = () =>
        {
            entered.SetResult(true);
            if (!release.Task.Wait(s_threadTimeout))
            {
                throw new TimeoutException("The selection provider was not released.");
            }
        };

        Task<(HRESULT result, nint proxy)> call;
        try
        {
            call = StartInMta(() =>
            {
                try
                {
                    return InvokeCrossApartmentSelection(server.Accessible, missing: false);
                }
                finally
                {
                    server.Release();
                }
            });
        }
        catch
        {
            server.Release();
            server.Release();
            throw;
        }

        bool callerReleased = false;
        HRESULT result;
        try
        {
            await entered.Task.WaitAsync(s_threadTimeout, TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<TimeoutException>(
                async () => await call.WaitAsync(TimeSpan.FromMilliseconds(250), TestContext.Current.CancellationToken));
            server.Release();
            callerReleased = true;
            Assert.False(server.StopRequested);
        }
        finally
        {
            if (!callerReleased)
            {
                server.Release();
            }

            release.TrySetResult(true);
            // Cleanup stays bounded even if test cancellation has been signaled.
            result = (await call.WaitAsync(s_threadTimeout)).result;
            await server.Stopped.WaitAsync(s_threadTimeout);
        }

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, server.Provider.CallCount);
        Assert.True(server.StopRequested);
    }

    private static void RunInMta(Action action)
    {
        Task<bool> call = StartInMta(() =>
        {
            action();
            return true;
        });
        call.WaitAsync(s_threadTimeout, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
    }

    private static Task<T> StartInMta<T>(Func<T> action)
    {
        TaskCompletionSource<T> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread thread = new(() =>
        {
            try
            {
                completion.SetResult(action());
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        })
        {
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        return completion.Task;
    }

    private static object? ResolveChildValue(object? value)
        => value is Type type && type == typeof(DBNull) ? DBNull.Value : value;

    private static void ThrowSelectionException(int error)
    {
#pragma warning disable CA2201 // Simulate a COM provider's HRESULT-bearing exception.
        throw new COMException("Selection rejected by provider.", error);
#pragma warning restore CA2201
    }

    private static void VerifyAccessibleObjectFlags(int flags, ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingAccessibleObject provider = new();
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        using VARIANT child = (VARIANT)0;

        HRESULT result = native.Value->accSelect(flags, child);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(flags, provider.LastFlags);
    }

    private static void VerifyAccessibleObjectSelf(int childType, int childValue, ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingAccessibleObject provider = new();
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        using VARIANT child = new()
        {
            vt = (VARENUM)childType,
            data = new() { intVal = childValue }
        };

        HRESULT result = native.Value->accSelect(UnknownSelectionFlag, child);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
    }

    private static void VerifyAccessibleObjectChild(ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingAccessibleObject child = new();
        using RecordingAccessibleObject provider = new() { Child = child };
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        using VARIANT childId = (VARIANT)1;
        int flags = (int)(AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection);

        HRESULT result = native.Value->accSelect(flags, childId);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(0, provider.CallCount);
        Assert.Equal(1, child.CallCount);
        Assert.Equal(flags, child.LastFlags);
    }

    private static void VerifyDefaultClientSelection(bool reject, int flags, ApartmentState apartment)
    {
        WithUnderlyingProvider(apartment, new DefaultAccessibleObject(), (provider, wrapper) =>
        {
            provider.Result = reject ? (HRESULT)RejectedSelection : HRESULT.S_OK;
            using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(wrapper);
            using VARIANT child = (VARIANT)0;

            HRESULT result = native.Value->accSelect(flags, child);

            Assert.Equal(HRESULT.S_OK, result);
            Assert.Equal(1, provider.CallCount);
            Assert.Equal(flags, provider.LastFlags);
            Assert.Equal(VARENUM.VT_I4, provider.LastChildType);
            Assert.Equal(0, Assert.IsType<int>(provider.LastChild));
        });
    }

    private static void VerifyAccessibleObjectByRefChild(ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingAccessibleObject child = new();
        using RecordingAccessibleObject provider = new() { Child = child };
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        int childId = 1;
        using VARIANT childVariant = new()
        {
            vt = VARENUM.VT_I4 | VARENUM.VT_BYREF,
            data = new() { byref = &childId }
        };

        HRESULT result = native.Value->accSelect(UnknownSelectionFlag, childVariant);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
        Assert.Equal(0, child.CallCount);
    }

    private static void VerifyUnknownClientChild(bool hasProvider, ApartmentState apartment)
    {
        if (hasProvider)
        {
            WithUnderlyingProvider(apartment, new RecordingAccessibleObject(), (provider, wrapper) =>
            {
                using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(wrapper);
                using VARIANT child = (VARIANT)ChildId;

                HRESULT result = native.Value->accSelect(UnknownSelectionFlag, child);

                Assert.Equal(HRESULT.S_OK, result);
                Assert.Equal(0, wrapper.CallCount);
                Assert.Equal(1, provider.CallCount);
                Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
                Assert.Equal(VARENUM.VT_I4, provider.LastChildType);
                Assert.Equal(ChildId, Assert.IsType<int>(provider.LastChild));
            });
        }
        else
        {
            Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());
            using RecordingAccessibleObject wrapper = new();
            using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(wrapper);
            using VARIANT child = (VARIANT)ChildId;

            HRESULT result = native.Value->accSelect(UnknownSelectionFlag, child);

            Assert.Equal(HRESULT.E_NOINTERFACE, result);
            Assert.Equal(0, wrapper.CallCount);
        }
    }

    private static void WithNonClientWrapper(
        ApartmentState apartment,
        Action<RecordingNativeProvider, RecordingAccessibleObject> exercise)
        => WithUnderlyingProvider(
            apartment,
            new RecordingAccessibleObject { AccessibleObjectId = (int)OBJECT_IDENTIFIER.OBJID_WINDOW },
            exercise);

    private static void WithUnderlyingProvider<T>(
        ApartmentState apartment,
        T wrapper,
        Action<RecordingNativeProvider, T> exercise)
        where T : AccessibleObject, IDisposable
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using T ownedWrapper = wrapper;
        using RecordingNativeProvider provider = new();
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        using AgileComPointer<NativeAccessibility.IAccessible> agile = new(native.Value, takeOwnership: false);
        // Inject the provider without creating a native window.
        s_systemAccessibleProperty.SetValue(ownedWrapper, agile);
        try
        {
            exercise(provider, ownedWrapper);
        }
        finally
        {
            s_systemAccessibleProperty.SetValue(ownedWrapper, null);
        }
    }

    private static void VerifyNonClientWrapperRequest(int flags, object? child, ApartmentState apartment)
    {
        child = ResolveChildValue(child);
        WithNonClientWrapper(apartment, (provider, wrapper) =>
        {
            using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(wrapper);
            using VARIANT childVariant = VARIANT.FromObject(child);

            HRESULT result = native.Value->accSelect(flags, childVariant);

            Assert.Equal(HRESULT.S_OK, result);
            Assert.Equal(1, provider.CallCount);
            Assert.Equal(flags, provider.LastFlags);
            Assert.Equal(childVariant.vt, provider.LastChildType);
            Assert.Equal(child?.GetType(), provider.LastChild?.GetType());
            Assert.Equal(child, provider.LastChild);
            if (childVariant.vt == VARENUM.VT_BOOL)
            {
                Assert.Equal(childVariant.data.boolVal, provider.LastBoolean);
            }
        });
    }

    private static void VerifyNonClientWrapperOmittedChild(ApartmentState apartment)
    {
        WithNonClientWrapper(apartment, (provider, wrapper) =>
        {
            using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(wrapper);
            object client = Marshal.GetUniqueObjectForIUnknown((nint)native.Value);
            try
            {
                ((ManagedAccessible)client).accSelect(UnknownSelectionFlag);

                Assert.Equal(1, provider.CallCount);
                Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
                Assert.Equal(VARENUM.VT_ERROR, provider.LastChildType);
                Assert.Equal(ParameterNotFound, Assert.IsType<int>(provider.LastChild));
            }
            finally
            {
                Marshal.FinalReleaseComObject(client);
            }
        });
    }

    private static void VerifyManagedInterfaceChild(bool omitted, ApartmentState apartment)
    {
        WithNonClientWrapper(apartment, (provider, wrapper) =>
        {
            ManagedAccessible client = wrapper;
            if (omitted)
            {
                client.accSelect(UnknownSelectionFlag);
            }
            else
            {
                client.accSelect(UnknownSelectionFlag, ChildId);
            }

            Assert.Equal(1, provider.CallCount);
            Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
            Assert.Equal(omitted ? VARENUM.VT_EMPTY : VARENUM.VT_I4, provider.LastChildType);
            if (omitted)
            {
                Assert.Null(provider.LastChild);
            }
            else
            {
                Assert.Equal(ChildId, Assert.IsType<int>(provider.LastChild));
            }
        });
    }

    private static void VerifyNonClientWrapperByRefChild(ApartmentState apartment)
    {
        WithNonClientWrapper(apartment, (provider, wrapper) =>
        {
            using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(wrapper);
            int childValue = ChildId;
            using VARIANT child = new()
            {
                vt = VARENUM.VT_I4 | VARENUM.VT_BYREF,
                data = new() { byref = &childValue }
            };

            HRESULT result = native.Value->accSelect(UnknownSelectionFlag, child);

            Assert.Equal(HRESULT.S_OK, result);
            Assert.Equal(1, provider.CallCount);
            Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
            Assert.Equal(VARENUM.VT_I4 | VARENUM.VT_BYREF, provider.LastChildType);
            Assert.Equal((nint)(&childValue), provider.LastChildReference);
            Assert.Equal(ChildId, Assert.IsType<int>(provider.LastChild));
        });
    }

    private static void VerifyNonClientWrapperFailure(ApartmentState apartment)
    {
        WithNonClientWrapper(apartment, (provider, wrapper) =>
        {
            provider.Result = (HRESULT)RejectedSelection;
            using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(wrapper);
            using VARIANT child = (VARIANT)ChildId;
            int flags = (int)(AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection);

            HRESULT result = native.Value->accSelect(flags, child);

            Assert.Equal(RejectedSelection, (int)result);
            Assert.Equal(1, provider.CallCount);
            Assert.Equal(flags, provider.LastFlags);
            Assert.Equal(VARENUM.VT_I4, provider.LastChildType);
            Assert.Equal(ChildId, Assert.IsType<int>(provider.LastChild));
        });
    }

    private static void VerifyNonClientWrapperComChild(bool unknown, ApartmentState apartment)
    {
        WithNonClientWrapper(apartment, (provider, wrapper) =>
        {
            using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(wrapper);
            using RecordingNativeProvider child = new();
            using var childNative = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(child);
            using var childIdentity = childNative.Query<IUnknown>();
            using var childDispatch = childNative.Query<IDispatch>();
            VARIANT childVariant = CreateBorrowedComChild(unknown, childIdentity.Value, childDispatch.Value);

            HRESULT result = native.Value->accSelect(UnknownSelectionFlag, childVariant);

            Assert.Equal(HRESULT.S_OK, result);
            Assert.Equal(1, provider.CallCount);
            Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
            Assert.Equal(unknown ? VARENUM.VT_UNKNOWN : VARENUM.VT_DISPATCH, provider.LastChildType);
            Assert.Equal((nint)childIdentity.Value, provider.LastChildIdentity);
            Assert.Same(child, provider.LastChild);
        });
    }

    private static void VerifyAccessibleObjectException(ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingAccessibleObject provider = new() { FailureHResult = RejectedSelection };
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        using VARIANT child = (VARIANT)0;

        HRESULT result = native.Value->accSelect(UnknownSelectionFlag, child);

        Assert.Equal(RejectedSelection, (int)result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
    }

    private static void VerifyManagedProviderComException(ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        RecordingManagedProvider provider = new() { FailureHResult = RejectedSelection };
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        using VARIANT child = (VARIANT)ChildId;

        HRESULT result = native.Value->accSelect(UnknownSelectionFlag, child);

        Assert.Equal(RejectedSelection, (int)result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
        Assert.Equal(ChildId, Assert.IsType<int>(provider.LastChild));
    }

    private static void VerifyAccessibleObjectDispatch(bool omitted, int flags, ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingAccessibleObject provider = new();
        using var dispatch = ComHelpers.GetComScope<IDispatch>(provider);

        HRESULT result = InvokeDispatchSelection(dispatch.Value, DispatchIdAccSelect, omitted, flags, childId: 0);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(flags, provider.LastFlags);
    }

    private static void VerifyAccessibleObjectDispatchChild(ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingAccessibleObject child = new();
        using RecordingAccessibleObject provider = new() { Child = child };
        using var dispatch = ComHelpers.GetComScope<IDispatch>(provider);

        HRESULT result = InvokeDispatchSelection(dispatch.Value, DispatchIdAccSelect, omitted: false, UnknownSelectionFlag, childId: 1);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(0, provider.CallCount);
        Assert.Equal(1, child.CallCount);
        Assert.Equal(UnknownSelectionFlag, child.LastFlags);
    }

    private static void VerifyAccessibleObjectDispatchComChild(bool unknown, ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingAccessibleObject provider = new();
        using var dispatch = ComHelpers.GetComScope<IDispatch>(provider);
        using RecordingNativeProvider child = new();
        using var childNative = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(child);
        using var childIdentity = childNative.Query<IUnknown>();
        using var childDispatch = childNative.Query<IDispatch>();
        VARIANT childVariant = CreateBorrowedComChild(unknown, childIdentity.Value, childDispatch.Value);

        HRESULT result = InvokeDispatchSelection(dispatch.Value, DispatchIdAccSelect, omitted: false, UnknownSelectionFlag, childVariant);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
        Assert.Equal(0, child.CallCount);
    }

    private static void VerifyNonClientWrapperDispatchComChild(bool unknown, ApartmentState apartment)
    {
        WithNonClientWrapper(apartment, (provider, wrapper) =>
        {
            using var dispatch = ComHelpers.GetComScope<IDispatch>(wrapper);
            using RecordingNativeProvider child = new();
            using var childNative = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(child);
            using var childIdentity = childNative.Query<IUnknown>();
            using var childDispatch = childNative.Query<IDispatch>();
            VARIANT childVariant = CreateBorrowedComChild(unknown, childIdentity.Value, childDispatch.Value);

            HRESULT result = InvokeDispatchSelection(dispatch.Value, DispatchIdAccSelect, omitted: false, UnknownSelectionFlag, childVariant);

            Assert.Equal(HRESULT.S_OK, result);
            Assert.Equal(1, provider.CallCount);
            Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
            Assert.Equal(unknown ? VARENUM.VT_UNKNOWN : VARENUM.VT_DISPATCH, provider.LastChildType);
            Assert.Equal((nint)childIdentity.Value, provider.LastChildIdentity);
            Assert.Same(child, provider.LastChild);
        });
    }

    private static void VerifyNativeDispatchProviderFailure(ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingNativeProvider provider = new() { Result = (HRESULT)RejectedSelection };
        using var dispatch = ComHelpers.GetComScope<IDispatch>(provider);
        EXCEPINFO exception = default;
        try
        {
            HRESULT result = InvokeDispatchSelection(
                dispatch.Value,
                DispatchIdAccSelect,
                omitted: false,
                UnknownSelectionFlag,
                (VARIANT)ChildId,
                &exception);

            Assert.Equal(HRESULT.DISP_E_EXCEPTION, result);
            Assert.Equal(RejectedSelection, exception.scode);
            Assert.Equal(1, provider.CallCount);
            Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
            Assert.Equal(ChildId, Assert.IsType<int>(provider.LastChild));
        }
        finally
        {
            exception.bstrSource.Dispose();
            exception.bstrDescription.Dispose();
            exception.bstrHelpFile.Dispose();
        }
    }

    private static void VerifyDispatchComChild(bool unknown, ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingNativeProvider provider = new();
        using var dispatch = ComHelpers.GetComScope<IDispatch>(provider);
        using RecordingNativeProvider child = new();
        using var childNative = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(child);
        using var childIdentity = childNative.Query<IUnknown>();
        using var childDispatch = childNative.Query<IDispatch>();
        VARIANT childVariant = CreateBorrowedComChild(unknown, childIdentity.Value, childDispatch.Value);

        HRESULT result = InvokeDispatchSelection(dispatch.Value, DispatchIdAccSelect, omitted: false, UnknownSelectionFlag, childVariant);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
        Assert.Equal(unknown ? VARENUM.VT_UNKNOWN : VARENUM.VT_DISPATCH, provider.LastChildType);
        Assert.Equal((nint)childIdentity.Value, provider.LastChildIdentity);
        Assert.Same(child, provider.LastChild);
    }

    private static VARIANT CreateBorrowedComChild(bool unknown, IUnknown* identity, IDispatch* dispatch)
    {
        // The returned VARIANT borrows the caller's scoped COM pointer.
        VARIANT childVariant = default;
        if (unknown)
        {
            childVariant.vt = VARENUM.VT_UNKNOWN;
            childVariant.data.punkVal = identity;
        }
        else
        {
            childVariant.vt = VARENUM.VT_DISPATCH;
            childVariant.data.pdispVal = dispatch;
        }

        return childVariant;
    }

    private static async Task<StaSelectionServer> GetStaSelectionServerAsync(bool reject)
    {
        Task<StaSelectionServer> startup = StartStaSelectionServer(reject);
        try
        {
            return await startup.WaitAsync(s_threadTimeout, TestContext.Current.CancellationToken);
        }
        catch
        {
            _ = startup.ContinueWith(
                static task =>
                {
                    if (task.IsCompletedSuccessfully)
                    {
                        task.Result.Stop();
                    }
                    else
                    {
                        _ = task.Exception;
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            throw;
        }
    }

    private static Task<StaSelectionServer> StartStaSelectionServer(bool reject)
    {
        TaskCompletionSource<StaSelectionServer> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread thread = new(() =>
        {
            try
            {
                Assert.Equal(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
                using RecordingNativeProvider provider = new() { Result = reject ? (HRESULT)RejectedSelection : HRESULT.S_OK };
                using var nativeProvider = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
                using AgileComPointer<NativeAccessibility.IAccessible> underlying = new(nativeProvider.Value, takeOwnership: false);
                using RecordingAccessibleObject wrapper = new() { AccessibleObjectId = (int)OBJECT_IDENTIFIER.OBJID_WINDOW };
                s_systemAccessibleProperty.SetValue(wrapper, underlying);
                try
                {
                    using AgileComPointer<NativeAccessibility.IAccessible> accessible = CreateAgileAccessible(wrapper, out nint original);
                    using ApplicationContext application = new();
                    using WindowsFormsSynchronizationContext context = new();
                    ready.SetResult(new(provider, accessible, original, context, application, stopped.Task));
                    Application.Run(application);
                }
                finally
                {
                    s_systemAccessibleProperty.SetValue(wrapper, null);
                }
            }
            catch (Exception exception)
            {
                if (!ready.TrySetException(exception))
                {
                    stopped.TrySetException(exception);
                }

                return;
            }

            stopped.TrySetResult(true);
        })
        {
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task;
    }

    private static AgileComPointer<NativeAccessibility.IAccessible> CreateAgileAccessible(
        RecordingAccessibleObject provider,
        out nint original)
    {
        Assert.Equal(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        original = (nint)native.Value;
        return new AgileComPointer<NativeAccessibility.IAccessible>(native.Value, takeOwnership: false);
    }

    private static (HRESULT result, nint proxy) InvokeCrossApartmentSelection(
        AgileComPointer<NativeAccessibility.IAccessible> agile,
        bool missing)
    {
        Assert.Equal(ApartmentState.MTA, Thread.CurrentThread.GetApartmentState());
        using var native = agile.GetInterface();
        using VARIANT child = missing
            ? new VARIANT { vt = VARENUM.VT_ERROR, data = new() { intVal = ParameterNotFound } }
            : (VARIANT)ChildId;
        return (native.Value->accSelect(UnknownSelectionFlag, child), (nint)native.Value);
    }

    private static void VerifyManagedFlags(int flags, ApartmentState apartment)
    {
        WithManagedClient(apartment, (provider, client) =>
        {
            client.accSelect(flags, ChildId);

            Assert.Equal(1, provider.CallCount);
            Assert.Equal(flags, provider.LastFlags);
            Assert.Equal(VARENUM.VT_I4, provider.LastChildType);
            Assert.Equal(ChildId, Assert.IsType<int>(provider.LastChild));
        });
    }

    private static void VerifyManagedChild(object? child, int expectedType, ApartmentState apartment)
    {
        child = ResolveChildValue(child);
        WithManagedClient(apartment, (provider, client) =>
        {
            client.accSelect((int)AccessibleSelection.AddSelection, child!);

            Assert.Equal(1, provider.CallCount);
            Assert.Equal((int)AccessibleSelection.AddSelection, provider.LastFlags);
            Assert.Equal((VARENUM)expectedType, provider.LastChildType);
            Assert.Equal(child?.GetType(), provider.LastChild?.GetType());
            Assert.Equal(child, provider.LastChild);
            if (child is bool value)
            {
                Assert.Equal(value ? VARIANT_BOOL.VARIANT_TRUE : VARIANT_BOOL.VARIANT_FALSE, provider.LastBoolean);
            }
        });
    }

    private static void VerifyOmittedChild(ApartmentState apartment)
    {
        WithManagedClient(apartment, (provider, client) =>
        {
            client.accSelect((int)AccessibleSelection.TakeFocus);

            Assert.Equal(1, provider.CallCount);
            Assert.Equal((int)AccessibleSelection.TakeFocus, provider.LastFlags);
            Assert.Equal(VARENUM.VT_ERROR, provider.LastChildType);
            Assert.Equal(ParameterNotFound, Assert.IsType<int>(provider.LastChild));
        });
    }

    private static void VerifyErrorChild(ApartmentState apartment)
    {
        WithManagedClient(apartment, (provider, client) =>
        {
            client.accSelect(UnknownSelectionFlag, new ErrorWrapper(RejectedSelection));

            Assert.Equal(1, provider.CallCount);
            Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
            Assert.Equal(VARENUM.VT_ERROR, provider.LastChildType);
            Assert.Equal(RejectedSelection, Assert.IsType<int>(provider.LastChild));
        });
    }

    private static void VerifyComChild(ApartmentState apartment, bool unknown)
    {
        WithManagedClient(apartment, (provider, client) =>
        {
            using RecordingNativeProvider child = new();
            using var childNative = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(child);
            using var childIdentity = childNative.Query<IUnknown>();
            object childClient = Marshal.GetUniqueObjectForIUnknown((nint)childNative.Value);
            try
            {
                client.accSelect(UnknownSelectionFlag, unknown ? new UnknownWrapper(childClient) : childClient);

                Assert.Equal(1, provider.CallCount);
                Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
                Assert.Equal(unknown ? VARENUM.VT_UNKNOWN : VARENUM.VT_DISPATCH, provider.LastChildType);
                Assert.Equal((nint)childIdentity.Value, provider.LastChildIdentity);
                Assert.Same(child, provider.LastChild);
            }
            finally
            {
                Marshal.FinalReleaseComObject(childClient);
            }
        });
    }

    private static void VerifyProviderFailure(ApartmentState apartment)
    {
        WithManagedClient(apartment, (provider, client) =>
        {
            provider.Result = (HRESULT)RejectedSelection;
            int flags = (int)(AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection);

            COMException exception = Assert.Throws<COMException>(() => client.accSelect(flags, -1));

            Assert.Equal(RejectedSelection, exception.HResult);
            Assert.Equal(1, provider.CallCount);
            Assert.Equal(flags, provider.LastFlags);
            Assert.Equal(VARENUM.VT_I4, provider.LastChildType);
            Assert.Equal(-1, Assert.IsType<int>(provider.LastChild));
        });
    }

    private static void VerifyProviderSuccessFalse(ApartmentState apartment)
    {
        WithManagedClient(apartment, (provider, client) =>
        {
            provider.Result = HRESULT.S_FALSE;
            client.accSelect(UnknownSelectionFlag, ChildId);

            Assert.Equal(1, provider.CallCount);
            Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
            Assert.Equal(VARENUM.VT_I4, provider.LastChildType);
            Assert.Equal(ChildId, Assert.IsType<int>(provider.LastChild));
        });
    }

    private static void WithManagedClient(
        ApartmentState apartment,
        Action<RecordingNativeProvider, ManagedAccessible> exercise)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingNativeProvider provider = new();
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        object clientObject = Marshal.GetUniqueObjectForIUnknown((nint)native.Value);
        try
        {
            Assert.True(Marshal.IsComObject(clientObject));
            exercise(provider, (ManagedAccessible)clientObject);
        }
        finally
        {
            if (Marshal.IsComObject(clientObject))
            {
                Marshal.FinalReleaseComObject(clientObject);
            }
        }
    }

    private static void VerifyNativeRequest(int flags, object? child, ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        child = ResolveChildValue(child);
        RecordingManagedProvider provider = new();
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        using VARIANT childVariant = VARIANT.FromObject(child);

        HRESULT result = native.Value->accSelect(flags, childVariant);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(flags, provider.LastFlags);
        Assert.Equal(child?.GetType(), provider.LastChild?.GetType());
        Assert.Equal(child, provider.LastChild);
    }

    private static void VerifyNativeMissingChild(bool missing, ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        RecordingManagedProvider provider = new();
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        using VARIANT child = new()
        {
            vt = missing ? VARENUM.VT_ERROR : VARENUM.VT_I4,
            data = new() { intVal = ParameterNotFound }
        };

        HRESULT result = native.Value->accSelect(UnknownSelectionFlag, child);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
        if (missing)
        {
            Assert.Same(Type.Missing, provider.LastChild);
        }
        else
        {
            Assert.Equal(ParameterNotFound, Assert.IsType<int>(provider.LastChild));
        }
    }

    private static void VerifyManagedProviderComChild(bool unknown, ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        RecordingManagedProvider provider = new();
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        using RecordingNativeProvider child = new();
        using var childNative = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(child);
        using var childIdentity = childNative.Query<IUnknown>();
        using var childDispatch = childNative.Query<IDispatch>();
        VARIANT childVariant = CreateBorrowedComChild(unknown, childIdentity.Value, childDispatch.Value);

        HRESULT result = native.Value->accSelect(UnknownSelectionFlag, childVariant);
        object? received = provider.LastChild;
        try
        {
            Assert.Equal(HRESULT.S_OK, result);
            Assert.Equal(1, provider.CallCount);
            Assert.Equal(UnknownSelectionFlag, provider.LastFlags);
            Assert.NotNull(received);
            using var receivedIdentity = ComHelpers.GetComScope<IUnknown>(received);
            Assert.Equal((nint)childIdentity.Value, (nint)receivedIdentity.Value);
        }
        finally
        {
            if (received is not null && Marshal.IsComObject(received))
            {
                Marshal.FinalReleaseComObject(received);
            }
        }
    }

    private static void VerifyManagedProviderDispatch(bool omitted, ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        RecordingManagedProvider provider = new();
        using var dispatch = ComHelpers.GetComScope<IDispatch>(provider);
        Assert.Equal(HRESULT.S_OK, dispatch.Value->GetIDOfName("accSelect", out int dispatchId));
        Assert.Equal(DispatchIdAccSelect, dispatchId);

        int flags = (int)(AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection);
        HRESULT result = InvokeDispatchSelection(dispatch.Value, dispatchId, omitted, flags);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(flags, provider.LastFlags);
        if (omitted)
        {
            Assert.Same(Type.Missing, provider.LastChild);
        }
        else
        {
            Assert.Equal(ChildId, Assert.IsType<int>(provider.LastChild));
        }
    }

    private static void VerifyNativeProviderDispatch(bool omitted, ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        using RecordingNativeProvider provider = new();
        using var dispatch = ComHelpers.GetComScope<IDispatch>(provider);
        int flags = (int)(AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection);

        HRESULT result = InvokeDispatchSelection(dispatch.Value, DispatchIdAccSelect, omitted, flags);

        Assert.Equal(HRESULT.S_OK, result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(flags, provider.LastFlags);
        Assert.Equal(omitted ? VARENUM.VT_ERROR : VARENUM.VT_I4, provider.LastChildType);
        Assert.Equal(omitted ? ParameterNotFound : ChildId, Assert.IsType<int>(provider.LastChild));
    }

    private static HRESULT InvokeDispatchSelection(
        IDispatch* dispatch,
        int dispatchId,
        bool omitted,
        int flags,
        int childId = ChildId)
        => InvokeDispatchSelection(dispatch, dispatchId, omitted, flags, (VARIANT)childId);

    private static HRESULT InvokeDispatchSelection(
        IDispatch* dispatch,
        int dispatchId,
        bool omitted,
        int flags,
        VARIANT child,
        EXCEPINFO* exception = null)
    {
        VARIANT* arguments = stackalloc VARIANT[2];
        arguments[0] = omitted ? (VARIANT)flags : child;
        arguments[1] = (VARIANT)flags;
        DISPPARAMS parameters = new()
        {
            rgvarg = arguments,
            cArgs = omitted ? 1u : 2u
        };
        Guid interfaceId = Guid.Empty;
        uint argumentError = 0;

        return dispatch->Invoke(
            dispatchId,
            &interfaceId,
            0,
            DISPATCH_FLAGS.DISPATCH_METHOD,
            &parameters,
            null,
            exception,
            &argumentError);
    }

    private static void VerifyNativeProviderFailure(ApartmentState apartment)
    {
        Assert.Equal(apartment, Thread.CurrentThread.GetApartmentState());

        RecordingManagedProvider provider = new() { Reject = true };
        using var native = ComHelpers.GetComScope<NativeAccessibility.IAccessible>(provider);
        using VARIANT child = (VARIANT)ChildId;
        int flags = (int)(AccessibleSelection.AddSelection | AccessibleSelection.RemoveSelection);

        HRESULT result = native.Value->accSelect(flags, child);

        Assert.Equal((int)HRESULT.E_INVALIDARG, (int)result);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(flags, provider.LastFlags);
        Assert.Equal(ChildId, Assert.IsType<int>(provider.LastChild));
    }

    /// <summary>
    ///  Holds a non-client selection provider running on a separate STA message loop.
    /// </summary>
    private sealed class StaSelectionServer(
        RecordingNativeProvider provider,
        AgileComPointer<NativeAccessibility.IAccessible> accessible,
        nint originalPointer,
        WindowsFormsSynchronizationContext context,
        ApplicationContext application,
        Task stopped)
    {
        private int _owners = 2;
        private int _stopRequested;

        public RecordingNativeProvider Provider { get; } = provider;
        public AgileComPointer<NativeAccessibility.IAccessible> Accessible { get; } = accessible;
        public nint OriginalPointer { get; } = originalPointer;
        public Task Stopped { get; } = stopped;
        public bool StopRequested => Volatile.Read(ref _stopRequested) != 0;

        public void Stop()
        {
            Volatile.Write(ref _stopRequested, 1);
            context.Post(static state => ((ApplicationContext)state!).ExitThread(), application);
        }

        public void Release()
        {
            // Both the test and the MTA call must finish before the STA disposes the provider.
            if (Interlocked.Decrement(ref _owners) == 0)
            {
                Stop();
            }
        }
    }

    /// <summary>
    ///  Records the native arguments supplied by the managed COM client.
    /// </summary>
    private sealed class RecordingNativeProvider :
        NativeAccessibility.AccessibleDispatch,
        NativeAccessibility.IAccessible.Interface,
        IManagedWrapper<NativeAccessibility.IAccessible, IDispatch>
    {
        public int CallCount { get; private set; }
        public int LastFlags { get; private set; }
        public VARENUM LastChildType { get; private set; }
        public object? LastChild { get; private set; }
        public nint LastChildIdentity { get; private set; }
        public nint LastChildReference { get; private set; }
        public VARIANT_BOOL LastBoolean { get; private set; } = (VARIANT_BOOL)1;
        public HRESULT Result { get; set; } = HRESULT.S_OK;
        public Action? BeforeSelect { get; set; }

        HRESULT NativeAccessibility.IAccessible.Interface.accSelect(int flagsSelect, VARIANT varChild)
        {
            BeforeSelect?.Invoke();
            CallCount++;
            LastFlags = flagsSelect;
            LastChildType = varChild.vt;
            if ((varChild.vt & VARENUM.VT_BYREF) != 0)
            {
                LastChildReference = (nint)varChild.data.byref;
            }
            else if (varChild.vt is VARENUM.VT_DISPATCH or VARENUM.VT_UNKNOWN)
            {
                IUnknown* child = varChild.vt == VARENUM.VT_DISPATCH
                    ? (IUnknown*)varChild.data.pdispVal
                    : varChild.data.punkVal;
                using var identity = ComScope<IUnknown>.QueryFrom(child);
                LastChildIdentity = (nint)identity.Value;
            }
            else if (varChild.vt == VARENUM.VT_BOOL)
            {
                LastBoolean = varChild.data.boolVal;
            }

            // BSTRs can contain embedded NULs, so decode using their stored length.
            LastChild = varChild.vt == VARENUM.VT_BSTR
                ? Marshal.PtrToStringBSTR((nint)varChild.data.bstrVal.Value)
                : varChild.ToObject();
            return Result;
        }

        HRESULT NativeAccessibility.IAccessible.Interface.get_accParent(IDispatch** value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accChildCount(int* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accChild(VARIANT child, IDispatch** value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accName(VARIANT child, BSTR* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accValue(VARIANT child, BSTR* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accDescription(VARIANT child, BSTR* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accRole(VARIANT child, VARIANT* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accState(VARIANT child, VARIANT* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accHelp(VARIANT child, BSTR* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accHelpTopic(BSTR* file, VARIANT child, int* topic) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accKeyboardShortcut(VARIANT child, BSTR* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accFocus(VARIANT* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accSelection(VARIANT* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.get_accDefaultAction(VARIANT child, BSTR* value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.accLocation(int* left, int* top, int* width, int* height, VARIANT child) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.accNavigate(int direction, VARIANT start, VARIANT* end) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.accHitTest(int x, int y, VARIANT* child) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.accDoDefaultAction(VARIANT child) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.put_accName(VARIANT child, BSTR value) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessibility.IAccessible.Interface.put_accValue(VARIANT child, BSTR value) => HRESULT.E_NOTIMPL;
    }

    /// <summary>
    ///  Records selection requests received by the WinForms accessible object.
    /// </summary>
    private sealed class RecordingAccessibleObject : AccessibleObject, IDisposable
    {
        public int CallCount { get; private set; }
        public int LastFlags { get; private set; }
        public int? FailureHResult { get; init; }
        public RecordingAccessibleObject? Child { get; init; }

        public override void Select(AccessibleSelection flags)
        {
            CallCount++;
            LastFlags = (int)flags;
            if (FailureHResult is int error)
            {
                ThrowSelectionException(error);
            }
        }

        public override int GetChildCount() => Child is null ? 0 : 1;

        public override AccessibleObject? GetChild(int index)
            => index == 0 ? Child : null;

        public void Dispose()
            => ((IDisposable)s_dispatchAdapterField.GetValue(this)!).Dispose();
    }

    /// <summary>
    ///  Uses the default WinForms selection implementation with a controlled native provider.
    /// </summary>
    private sealed class DefaultAccessibleObject : AccessibleObject, IDisposable
    {
        public void Dispose()
            => ((IDisposable)s_dispatchAdapterField.GetValue(this)!).Dispose();
    }

    /// <summary>
    ///  Records managed selection calls made through a native COM client.
    /// </summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class RecordingManagedProvider : ManagedAccessible
    {
        public int CallCount { get; private set; }
        public int LastFlags { get; private set; }
        public object? LastChild { get; private set; }
        public bool Reject { get; init; }
        public int? FailureHResult { get; init; }

        public void accSelect(int flagsSelect, object varChild)
        {
            CallCount++;
            LastFlags = flagsSelect;
            LastChild = varChild;
            if (FailureHResult is int error)
            {
                ThrowSelectionException(error);
            }

            if (Reject)
            {
                throw new ArgumentException("Selection rejected by provider.");
            }
        }

        public object? accParent => throw new NotImplementedException();
        public int accChildCount => throw new NotImplementedException();
        public object? accFocus => throw new NotImplementedException();
        public object? accSelection => throw new NotImplementedException();
        public object? get_accChild(object varChild) => throw new NotImplementedException();
        public string? get_accName(object varChild) => throw new NotImplementedException();
        public void set_accName(object varChild, string pszName) => throw new NotImplementedException();
        public string? get_accValue(object varChild) => throw new NotImplementedException();
        public void set_accValue(object varChild, string pszValue) => throw new NotImplementedException();
        public string? get_accDescription(object varChild) => throw new NotImplementedException();
        public object? get_accRole(object varChild) => throw new NotImplementedException();
        public object? get_accState(object varChild) => throw new NotImplementedException();
        public string? get_accHelp(object varChild) => throw new NotImplementedException();
        public int get_accHelpTopic(out string pszHelpFile, object varChild) => throw new NotImplementedException();
        public string? get_accKeyboardShortcut(object varChild) => throw new NotImplementedException();
        public string? get_accDefaultAction(object varChild) => throw new NotImplementedException();
        public void accLocation(out int pxLeft, out int pyTop, out int pcxWidth, out int pcyHeight, object varChild)
            => throw new NotImplementedException();
        public object? accNavigate(int navDir, object varStart) => throw new NotImplementedException();
        public object? accHitTest(int xLeft, int yTop) => throw new NotImplementedException();
        public void accDoDefaultAction(object varChild) => throw new NotImplementedException();
    }
}
