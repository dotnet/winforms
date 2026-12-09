// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.InteropServices;
using Identity = Accessibility.IAccIdentity;
using NativeAccessible = Windows.Win32.UI.Accessibility.IAccessible;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Exercises opaque accessibility identity buffers across the imported COM interface.
/// </summary>
public unsafe class AccessibleIdentityStringInteropTests
{
    [Fact]
    public void IdentityInterface_Metadata_MatchesNativeContract()
    {
        // The imported signature uses an explicit address for BYTE**, with unsigned DWORD child and length.
        Type type = typeof(Identity);
        type.IsImport.Should().BeTrue();
        type.GUID.Should().Be(new Guid("7852B78D-1CFD-41C1-A615-9C0C85960B5F"));
        type.GetCustomAttribute<InterfaceTypeAttribute>()!.Value.Should().Be(ComInterfaceType.InterfaceIsIUnknown);
        Marshal.GetStartComSlot(type).Should().Be(3);
        Marshal.GetEndComSlot(type).Should().Be(3);
        MethodInfo method = Assert.Single(type.GetMethods());
        method.Name.Should().Be(nameof(Identity.GetIdentityString));
        method.ReturnType.Should().Be(typeof(void));
        method.GetMethodImplementationFlags().HasFlag(MethodImplAttributes.PreserveSig).Should().BeFalse();
        ParameterInfo[] parameters = method.GetParameters();
        parameters.Select(p => p.ParameterType).Should().Equal(typeof(uint), typeof(nint), typeof(uint).MakeByRefType());
        parameters.Select(p => p.IsIn).Should().Equal(true, false, false);
        parameters.Select(p => p.IsOut).Should().Equal(false, true, true);
        parameters.Should().OnlyContain(p => !p.IsOptional && p.GetCustomAttribute<MarshalAsAttribute>() == null);
    }

    [WinFormsTheory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(0x7fffffffu)]
    [InlineData(0x80000000u)]
    [InlineData(uint.MaxValue)]
    public void ManagedClient_NativeIdentity_ReturnsSameBytesAsNativeClient(uint child)
    {
        // A hidden standard accessible object returns the same opaque identity through the wrapper and native ABI.
        // Each allocation is copied before CoTaskMemFree; subsequent calls cannot invalidate the managed copy.
        using Button button = new();
        using ComScope<NativeAccessible> accessible = new(null);
        PInvoke.CreateStdAccessibleObject(
            (HWND)button.Handle,
            (int)OBJECT_IDENTIFIER.OBJID_CLIENT,
            IID.Get<NativeAccessible>(),
            accessible).ThrowOnFailure();

        object rcw = Marshal.GetObjectForIUnknown((nint)accessible.Value);
        try
        {
            Marshal.IsComObject(rcw).Should().BeTrue();
            var client = (Identity)rcw;
            nint native = Marshal.GetComInterfaceForObject(client, typeof(Identity));
            try
            {
                byte* nativeBuffer = null;
                uint nativeLength = 0;
                int result = GetIdentity(native, child, &nativeBuffer, &nativeLength);
                byte[] expected;
                try
                {
                    ((HRESULT)result).ThrowOnFailure();
                    ((nint)nativeBuffer).Should().NotBe(0);
                    nativeLength.Should().BeGreaterThan(0);
                    expected = CopyBuffer((nint)nativeBuffer, nativeLength);
                }
                finally
                {
                    Marshal.FreeCoTaskMem((nint)nativeBuffer);
                }

                nint managedBuffer = 0;
                uint managedLength = 0;
                byte[] actual;
                try
                {
                    client.GetIdentityString(child, (nint)(&managedBuffer), out managedLength);
                    managedBuffer.Should().NotBe(0);
                    managedLength.Should().Be(nativeLength);
                    actual = CopyBuffer(managedBuffer, managedLength);
                }
                finally
                {
                    Marshal.FreeCoTaskMem(managedBuffer);
                }

                actual.Should().Equal(expected);
            }
            finally
            {
                Marshal.Release(native);
            }
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }
    }

    [StaTheory]
    [InlineData(0u, 0)]
    [InlineData(1u, 1)]
    [InlineData(0x7fffffffu, 5)]
    [InlineData(0x80000000u, 257)]
    [InlineData(uint.MaxValue, 4096)]
    public void NativeClient_StaServer_CopiesUnsignedChildIdentity(uint child, int size)
    {
        // An STA server receives every child bit and returns an independently owned, length-delimited byte buffer.
        Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.STA);
        AssertNativeRoundTrip(child, size);
    }

    [Theory]
    [InlineData(0u, 0)]
    [InlineData(1u, 1)]
    [InlineData(0x7fffffffu, 5)]
    [InlineData(0x80000000u, 257)]
    [InlineData(uint.MaxValue, 4096)]
    public void NativeClient_MtaServer_CopiesUnsignedChildIdentity(uint child, int size)
    {
        // The same native pointer and UInt32 contract holds in the standard runner's MTA apartment.
        Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.MTA);
        AssertNativeRoundTrip(child, size);
    }

    public static TheoryData<int> FailureResults =>
    [
        (int)HRESULT.E_INVALIDARG,
        (int)HRESULT.E_NOTIMPL,
        (int)HRESULT.E_FAIL
    ];

    [Theory]
    [MemberData(nameof(FailureResults))]
    public void NativeClient_ServerFailure_ReturnsHResultWithoutBuffer(int result)
    {
        // Failed managed providers translate their exception to the native HRESULT without allocating identity data.
        IdentityServer server = new([]) { Result = result };
        nint native = Marshal.GetComInterfaceForObject(server, typeof(Identity));
        try
        {
            byte* buffer = null;
            uint length = uint.MaxValue;
            int actual = GetIdentity(native, uint.MaxValue, &buffer, &length);
            Exception? error = Marshal.GetExceptionForHR(actual);
            try
            {
                actual.Should().Be(result);
                error.Should().NotBeNull();
                error!.HResult.Should().Be(result);
                ((nint)buffer).Should().Be(0);
                length.Should().Be(0);
                server.LastChild.Should().Be(uint.MaxValue);
                server.Calls.Should().Be(1);
                server.LastAllocation.Should().Be(0);
            }
            finally
            {
                Marshal.FreeCoTaskMem((nint)buffer);
            }
        }
        finally
        {
            Marshal.Release(native);
        }
    }

    private static void AssertNativeRoundTrip(uint child, int size)
    {
        byte[] expected = Enumerable.Range(0, size).Select(i => (byte)(i % 256)).ToArray();
        IdentityServer server = new(expected);
        nint native = Marshal.GetComInterfaceForObject(server, typeof(Identity));
        try
        {
            byte[]? firstCopy = null;
            for (int call = 1; call <= 2; call++)
            {
                byte* buffer = null;
                uint length = uint.MaxValue;
                int result = GetIdentity(native, child, &buffer, &length);
                byte[] copy;
                try
                {
                    result.Should().Be(HRESULT.S_OK);
                    server.LastChild.Should().Be(child);
                    server.Calls.Should().Be(call);
                    length.Should().Be((uint)size);
                    ((nint)buffer).Should().NotBe(0).And.Be(server.LastAllocation);
                    copy = CopyBuffer((nint)buffer, length);
                }
                finally
                {
                    Marshal.FreeCoTaskMem((nint)buffer);
                }

                copy.Should().Equal(expected);
                firstCopy ??= copy;
                firstCopy.Should().Equal(expected);
            }
        }
        finally
        {
            Marshal.Release(native);
        }
    }

    private static int GetIdentity(nint instance, uint child, byte** buffer, uint* length)
    {
        void** vtable = *(void***)instance;
        var call = (delegate* unmanaged[Stdcall]<nint, uint, byte**, uint*, int>)vtable[3];
        return call(instance, child, buffer, length);
    }

    private static byte[] CopyBuffer(nint buffer, uint length)
    {
        byte[] copy = new byte[checked((int)length)];
        if (copy.Length > 0)
        {
            Marshal.Copy(buffer, copy, 0, copy.Length);
        }

        return copy;
    }

    /// <summary>
    ///  Supplies deterministic opaque bytes through the runtime's native IAccIdentity COM callable wrapper.
    /// </summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    private sealed class IdentityServer(byte[] data) : Identity
    {
        public uint LastChild { get; private set; }
        public int Calls { get; private set; }
        public nint LastAllocation { get; private set; }
        public int Result { get; init; }

        public void GetIdentityString(uint dwIDChild, nint ppIDString, out uint pdwIDStringLen)
        {
            LastChild = dwIDChild;
            Calls++;
            Marshal.WriteIntPtr(ppIDString, 0);
            pdwIDStringLen = 0;
            if (Result < 0)
            {
                // Ignore unrelated thread-local COM error info when constructing the configured failure.
                Marshal.ThrowExceptionForHR(Result, -1);
            }

            nint buffer = Marshal.AllocCoTaskMem(Math.Max(1, data.Length));
            Marshal.Copy(data, 0, buffer, data.Length);
            LastAllocation = buffer;
            pdwIDStringLen = (uint)data.Length;
            Marshal.WriteIntPtr(ppIDString, buffer);
        }
    }
}
