// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.InteropServices;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using IAccPropServer = Accessibility.IAccPropServer;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Tests the native ABI of the imported accessibility property callback.
/// </summary>
public unsafe class AccessiblePropertyCallbackInteropTests
{
    private const int GetPropValueSlot = 3;
    private const int FullWidthTrue = 0x01000000;

    [StaTheory]
    [InlineData("Name\0Suffix \u00e9", (int)VARENUM.VT_BSTR, FullWidthTrue, 4)]
    [InlineData(-123456789, (int)VARENUM.VT_I4, 1, 1)]
    [InlineData(null, (int)VARENUM.VT_EMPTY, 0, 4)]
    public void GetPropValue_ReturnsNativeVariantAndHasProperty(
        object? value, int variantType, int expectedHasProperty, int identityLength)
    {
        // A native client receives a typed value and the full BOOL, or S_OK with VT_EMPTY and FALSE when absent.
        VARIANT property = (VARIANT)int.MaxValue;
        int hasProperty = -1;
        try
        {
            RecordingPropertyServer server = new(value, expectedHasProperty);
            InvokeCallback(server, identityLength, ref property, ref hasProperty).Should().Be(HRESULT.S_OK);

            property.vt.Should().Be((VARENUM)variantType);
            object? actualValue = property.vt == VARENUM.VT_BSTR
                ? Marshal.PtrToStringBSTR((nint)property.data.bstrVal.Value)
                : property.ToObject();
            actualValue.Should().Be(value);
            hasProperty.Should().Be(expectedHasProperty);
        }
        finally
        {
            property.Clear();
        }
    }

    [StaTheory]
    [InlineData(unchecked((int)0x80070005))] // E_ACCESSDENIED
    [InlineData(unchecked((int)0x80004005))] // E_FAIL
    public void GetPropValue_ThrowingCallback_ReturnsExactFailure(int errorCode)
    {
        // An exceptional callback returns its actual native HRESULT rather than S_OK with no override.
        VARIANT property = default;
        int hasProperty = 0;
        try
        {
            RecordingPropertyServer server = new(value: null, hasProperty: 0, errorCode: errorCode);
            HRESULT result = InvokeCallback(server, 4, ref property, ref hasProperty);
            ((int)result).Should().Be(errorCode);
        }
        finally
        {
            property.Clear();
        }
    }

    private static HRESULT InvokeCallback(
        RecordingPropertyServer server, int identityLength, ref VARIANT property, ref int hasProperty)
    {
        // Verify the imported layout before calling the raw vtable slot.
        Type callbackType = typeof(IAccPropServer);
        callbackType.GUID.Should().Be(new Guid("76C0DBBB-15E0-4E7B-B61B-20EEEA2001E0"));
        Marshal.GetStartComSlot(callbackType).Should().Be(GetPropValueSlot);
        MethodInfo method = callbackType.GetMethods().Single();
        method.Name.Should().Be(nameof(IAccPropServer.GetPropValue));
        method.ReturnType.Should().Be(typeof(void));
        method.GetMethodImplementationFlags().Should().Be(MethodImplAttributes.Runtime | MethodImplAttributes.InternalCall);
        method.GetParameters().Select(parameter => (parameter.ParameterType, parameter.IsOut)).Should().Equal(
            (typeof(byte).MakeByRefType(), false),
            (typeof(uint), false),
            (typeof(Guid), false),
            (typeof(object).MakeByRefType(), true),
            (typeof(int).MakeByRefType(), true));
        UnmanagedType? propertyMarshaling = method.GetParameters()[3].GetCustomAttribute<MarshalAsAttribute>()?.Value;
        propertyMarshaling.Should().Be(UnmanagedType.Struct);

        byte[] identity = [0xD2, 0x00, 0x89, 0xFF, 0x2A];
        Guid propertyId = new("3D39F8C2-7A65-4B1E-85D3-710AF9246CBB");
        nint callback = Marshal.GetComInterfaceForObject(server, callbackType);
        HRESULT result;
        try
        {
            void** vtable = *(void***)callback;
            fixed (byte* identityPointer = identity)
            fixed (VARIANT* propertyPointer = &property)
            fixed (int* hasPropertyPointer = &hasProperty)
            {
                var getPropValue = (delegate* unmanaged[Stdcall]<nint, byte*, uint, Guid, VARIANT*, int*, HRESULT>)
                    vtable[GetPropValueSlot];
                result = getPropValue(callback, identityPointer, (uint)identityLength, propertyId, propertyPointer, hasPropertyPointer);
            }

            if (result.Failed)
            {
                // Consume the thread's COM error info before leaving the test apartment.
                using ComScope<IErrorInfo> errorInfo = new(null);
                _ = PInvoke.GetErrorInfo(0, errorInfo);
            }
        }
        finally
        {
            Marshal.Release(callback);
        }

        server.CallCount.Should().Be(1);
        server.IdentityLength.Should().Be((uint)identityLength);
        server.Identity.Should().Equal(identity[..identityLength]);
        server.PropertyId.Should().Be(propertyId);

        return result;
    }

    /// <summary>
    ///  Records inputs delivered through the runtime's COM-callable wrapper.
    /// </summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class RecordingPropertyServer(object? value, int hasProperty, int errorCode = 0) : IAccPropServer
    {
        public int CallCount { get; private set; }
        public uint IdentityLength { get; private set; }
        public byte[]? Identity { get; private set; }
        public Guid PropertyId { get; private set; }

        void IAccPropServer.GetPropValue(ref byte identity, uint identityLength, Guid propertyId, out object property, out int found)
        {
            CallCount++;
            IdentityLength = identityLength;
            // Bound the read by the client's allocation even if the marshaled length is wrong.
            if (identityLength is 1 or 4)
            {
                Identity = MemoryMarshal.CreateReadOnlySpan(ref identity, (int)identityLength).ToArray();
            }

            PropertyId = propertyId;
            if (errorCode != 0)
            {
                throw new PropertyCallbackException(errorCode);
            }

            property = value!;
            found = hasProperty;
        }
    }

    /// <summary>
    ///  Supplies the HRESULT that the callback exposes to its native caller.
    /// </summary>
    private sealed class PropertyCallbackException(int errorCode)
        : ExternalException("Annotation callback failed.", errorCode);
}
