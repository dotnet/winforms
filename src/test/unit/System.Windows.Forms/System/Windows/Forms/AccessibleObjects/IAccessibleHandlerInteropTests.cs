// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Windows.Win32.System.Com;
using IAccessible = Accessibility.IAccessible;
using IAccessibleHandler = Accessibility.IAccessibleHandler;

namespace System.Windows.Forms.Tests.AccessibleObjects;

// These tests cover the IAccessibleHandler definition imported from the oleacc type library into Accessibility.dll.
// oleacc declares AccessibleObjectFromID(long hwnd, long lObjectID, LPACCESSIBLE* pIAccessible), so the window
// handle is a 32-bit value on both x86 and x64. The tests pin that legacy ABI, the HRESULT translation in both
// marshaling directions and the ownership of the returned IAccessible reference.
public unsafe class IAccessibleHandlerInteropTests
{
    private const int AccessibleObjectFromIdSlot = 3;
    private const int OBJID_CLIENT = -4;
    private static readonly Guid s_iidHandler = new("03022430-ABC4-11D0-BDE2-00AA001A1953");
    private static readonly Guid s_iidAccessible = new("618736E0-3C3D-11CF-810C-00AA00389B71");
    private static readonly Guid s_iidUnknown = new("00000000-0000-0000-C000-000000000046");
    private static readonly Guid s_iidDispatch = new("00020400-0000-0000-C000-000000000046");

    // Scenario: the wrapper keeps the interface identity, IUnknown-based layout and type library flags that native
    // MSAA code uses to query and call the handler.
    [Fact]
    public void IAccessibleHandler_TypeIdentity_MatchesOleaccContract()
    {
        Type type = typeof(IAccessibleHandler);

        type.Assembly.Should().BeSameAs(typeof(IAccessible).Assembly);
        type.FullName.Should().Be("Accessibility.IAccessibleHandler");
        type.IsInterface.Should().BeTrue();
        type.IsPublic.Should().BeTrue();
        type.IsImport.Should().BeTrue();
        type.GetInterfaces().Should().BeEmpty();
        type.GUID.Should().Be(s_iidHandler);
        type.GetCustomAttribute<GuidAttribute>()!.Value.Should().Be("03022430-ABC4-11D0-BDE2-00AA001A1953");
        type.GetCustomAttribute<InterfaceTypeAttribute>()!.Value.Should().Be(ComInterfaceType.InterfaceIsIUnknown);
        type.GetCustomAttribute<TypeLibTypeAttribute>()!.Value.Should().Be(
            TypeLibTypeFlags.FHidden | TypeLibTypeFlags.FOleAutomation);

        // IUnknown-only interface: the single method occupies the first slot after QueryInterface, AddRef, Release.
        Marshal.GetStartComSlot(type).Should().Be(AccessibleObjectFromIdSlot);
        Marshal.GetEndComSlot(type).Should().Be(AccessibleObjectFromIdSlot);
        type.GetProperties().Should().BeEmpty();
        type.GetEvents().Should().BeEmpty();
        type.GetMethods().Select(m => m.Name).Should().Equal("AccessibleObjectFromID");
    }

    // Scenario: AccessibleObjectFromID keeps the generated legacy signature. The window handle and object ID are
    // 32-bit integers on every architecture rather than native-sized handles, the result is an [out] interface
    // pointer, and without PreserveSig the native HRESULT is translated to and from managed exceptions.
    [Fact]
    public void IAccessibleHandler_AccessibleObjectFromID_HasLegacyInt32Signature()
    {
        MethodInfo method = typeof(IAccessibleHandler).GetMethod(nameof(IAccessibleHandler.AccessibleObjectFromID))!;

        method.ReturnType.Should().Be(typeof(void));
        method.GetMethodImplementationFlags().Should().Be(MethodImplAttributes.Runtime | MethodImplAttributes.InternalCall);
        method.GetCustomAttribute<PreserveSigAttribute>().Should().BeNull();

        ParameterInfo[] parameters = method.GetParameters();
        parameters.Select(p => (p.Name, p.ParameterType, p.IsIn, p.IsOut)).Should().Equal(
            ("hwnd", typeof(int), true, false),
            ("lObjectID", typeof(int), true, false),
            ("pIAccessible", typeof(IAccessible).MakeByRefType(), false, true));

        // The width is fixed at four bytes, independent of the process pointer size.
        Marshal.SizeOf(parameters[0].ParameterType).Should().Be(sizeof(int));
        parameters[0].GetCustomAttribute<MarshalAsAttribute>().Should().BeNull();
        parameters[1].GetCustomAttribute<MarshalAsAttribute>().Should().BeNull();
        parameters[2].GetCustomAttribute<MarshalAsAttribute>()!.Value.Should().Be(UnmanagedType.Interface);
    }

    public static TheoryData<int, int> Int32Arguments => new()
    {
        { 0, 0 },
        { 0x0001_0ABC, OBJID_CLIENT },
        { unchecked((int)0x8000_1234), int.MaxValue },
        { -1, int.MinValue },
    };

    // Scenario: a native client calls a managed handler through its COM vtable with the native 32-bit arguments.
    // Boundary and sign-bit values reach the handler unchanged, the call succeeds with S_OK, and the caller receives
    // one owned reference to the IAccessible interface of the returned object.
    [Theory]
    [MemberData(nameof(Int32Arguments))]
    public void IAccessibleHandler_ComCallableWrapper_PassesInt32ArgumentsAndReturnsOwnedReference(int hwnd, int objectId)
    {
        AccessibleObject accessible = new();
        RecordingHandler handler = new() { Result = accessible };

        nint handlerPointer = Marshal.GetComInterfaceForObject(handler, typeof(IAccessibleHandler));
        nint expectedAccessible = Marshal.GetComInterfaceForObject(accessible, typeof(IAccessible));
        try
        {
            Marshal.QueryInterface(handlerPointer, in s_iidHandler, out nint queried).Should().Be(HRESULT.S_OK);
            Marshal.Release(queried);

            int baseline = AddRefCount(expectedAccessible);
            nint result = unchecked((nint)0xBAADF00D);
            CallAccessibleObjectFromId(handlerPointer, hwnd, objectId, &result).Should().Be(HRESULT.S_OK);
            int transferredCount = result == expectedAccessible ? AddRefCount(expectedAccessible) : baseline;
            try
            {
                handler.Calls.Should().Equal((hwnd, objectId));
                result.Should().Be(expectedAccessible);

                // Exactly one reference was transferred to the caller.
                transferredCount.Should().Be(baseline + 1);
            }
            finally
            {
                // Release only a reference that was actually transferred, so cleanup never consumes the fixture's own.
                if (result == expectedAccessible && transferredCount > baseline)
                {
                    Marshal.Release(result);
                }
            }

            // Releasing the transferred reference restores the original count.
            AddRefCount(expectedAccessible).Should().Be(baseline);
        }
        finally
        {
            Marshal.Release(expectedAccessible);
            Marshal.Release(handlerPointer);
        }
    }

    // Scenario: on 64-bit Windows each argument occupies a full register, but the native contract is a 32-bit
    // long. Garbage in the upper half of the register must be ignored rather than read as part of the handle.
    [Fact]
    public void IAccessibleHandler_ComCallableWrapper_ReadsOnlyLow32BitsOfArguments()
    {
        RecordingHandler handler = new();
        nint handlerPointer = Marshal.GetComInterfaceForObject(handler, typeof(IAccessibleHandler));
        try
        {
            nint result = unchecked((nint)0xBAADF00D);
            if (Environment.Is64BitProcess)
            {
                void** vtable = *(void***)handlerPointer;
                ((delegate* unmanaged[Stdcall]<nint, long, long, nint*, HRESULT>)vtable[AccessibleObjectFromIdSlot])(
                    handlerPointer,
                    unchecked((long)0xDEAD_BEEF_0001_0ABCUL),
                    unchecked((long)0x1234_5678_FFFF_FFFCUL),
                    &result).Should().Be(HRESULT.S_OK);
            }
            else
            {
                // On x86 the arguments are 4-byte stack slots; a wider signature would misalign the callee frame.
                CallAccessibleObjectFromId(handlerPointer, 0x0001_0ABC, OBJID_CLIENT, &result).Should().Be(HRESULT.S_OK);
            }

            handler.Calls.Should().Equal((0x0001_0ABC, OBJID_CLIENT));
            result.Should().Be(0);
        }
        finally
        {
            Marshal.Release(handlerPointer);
        }
    }

    // Scenario: a real window handle round-trips through the 32-bit parameter. Windows handles are 32-bit
    // significant, so a handler that sign-extends the value finds the original window and returns its accessible
    // object; an unknown window yields S_OK with a null interface pointer.
    [WinFormsFact]
    public void IAccessibleHandler_ComCallableWrapper_ResolvesRealWindowHandle()
    {
        using Control control = new();
        control.CreateControl();
        WindowHandler handler = new();
        nint handlerPointer = Marshal.GetComInterfaceForObject(handler, typeof(IAccessibleHandler));
        try
        {
            nint handle = control.Handle;
            ((nint)(int)handle).Should().Be(handle);

            nint result = 0;
            CallAccessibleObjectFromId(handlerPointer, (int)handle, OBJID_CLIENT, &result).Should().Be(HRESULT.S_OK);
            try
            {
                result.Should().NotBe(0);
                Marshal.GetObjectForIUnknown(result).Should().BeSameAs(control.AccessibilityObject);
            }
            finally
            {
                if (result != 0)
                {
                    Marshal.Release(result);
                }
            }

            nint missing = unchecked((nint)0xBAADF00D);
            CallAccessibleObjectFromId(handlerPointer, 0, OBJID_CLIENT, &missing).Should().Be(HRESULT.S_OK);
            missing.Should().Be(0);
        }
        finally
        {
            Marshal.Release(handlerPointer);
        }
    }

    public static TheoryData<Type, int> HandlerExceptions => new()
    {
        { typeof(ArgumentException), HRESULT.E_INVALIDARG },
        { typeof(InvalidCastException), HRESULT.E_NOINTERFACE },
        { typeof(UnauthorizedAccessException), HRESULT.E_ACCESSDENIED },
        { typeof(HandlerFailureException), unchecked((int)0x80040201) },
    };

    // Scenario: a managed handler that throws reports the exception's HRESULT and error details to the native caller
    // and does not hand out an interface pointer, so the caller has nothing to release.
    [Theory]
    [MemberData(nameof(HandlerExceptions))]
    public void IAccessibleHandler_ComCallableWrapper_TranslatesExceptionsToHResult(Type exceptionType, int expected)
    {
        Exception exception = exceptionType == typeof(HandlerFailureException)
            ? new HandlerFailureException(expected)
            : (Exception)Activator.CreateInstance(exceptionType)!;
        RecordingHandler handler = new() { Exception = exception };
        nint handlerPointer = Marshal.GetComInterfaceForObject(handler, typeof(IAccessibleHandler));
        try
        {
            nint result = unchecked((nint)0xBAADF00D);
            HRESULT hr = CallAccessibleObjectFromId(handlerPointer, 7, OBJID_CLIENT, &result);

            // Read the error details as a native client would. This also clears them from the reused test thread,
            // so a later HRESULT-to-exception conversion on this thread cannot pick them up.
            using ComScope<IErrorInfo> errorInfo = new(null);
            PInvoke.GetErrorInfo(0, errorInfo).Should().Be(HRESULT.S_OK);

            ((int)hr).Should().Be(expected);
            handler.Calls.Should().Equal((7, OBJID_CLIENT));
            result.Should().Be(0);

            errorInfo.IsNull.Should().BeFalse();
            using BSTR description = default;
            errorInfo.Value->GetDescription(&description).Should().Be(HRESULT.S_OK);
            description.ToString().Should().Be(exception.Message);
        }
        finally
        {
            Marshal.Release(handlerPointer);
        }
    }

    // Scenario: managed code in a multithreaded apartment calls a native handler through the interop wrapper. The
    // native method receives the 32-bit arguments unchanged. The returned object is wrapped from its IAccessible
    // interface pointer and stays callable. Repeated results share one wrapper, and each managed release returns
    // the reference it took, including the one transferred by the [out] parameter.
    [Theory]
    [MemberData(nameof(Int32Arguments))]
    public void IAccessibleHandler_RuntimeCallableWrapper_PassesInt32ArgumentsAndReleasesReturnedReference(int hwnd, int objectId)
        => RunInMta(() => VerifyRuntimeCallableWrapperInMta(hwnd, objectId));

    private static void VerifyRuntimeCallableWrapperInMta(int hwnd, int objectId)
    {
        Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.MTA);
        FakeComObject* native = FakeComObject.CreateHandler(HRESULT.S_OK, returnNull: false);
        FakeComObject* returned = native->Returned;
        try
        {
            IAccessibleHandler handler = (IAccessibleHandler)Marshal.GetUniqueObjectForIUnknown((nint)native);
            handler.AccessibleObjectFromID(hwnd, objectId, out IAccessible first);
            handler.AccessibleObjectFromID(hwnd, objectId, out IAccessible second);

            native->CallCount.Should().Be(2);
            native->LastHwnd.Should().Be(hwnd);
            native->LastObjectId.Should().Be(objectId);

            Marshal.IsComObject(first).Should().BeTrue();
            second.Should().BeSameAs(first);
            first.accChildCount.Should().Be(FakeComObject.ChildCount);
            returned->AccessibleCallCount.Should().Be(1);

            // Each [out] result added one count to the shared wrapper; releasing the first keeps the second usable.
            Marshal.ReleaseComObject(first).Should().Be(1);
            second.accChildCount.Should().Be(FakeComObject.ChildCount);
            returned->AccessibleCallCount.Should().Be(2);
            Marshal.ReleaseComObject(second).Should().Be(0);
            returned->RefCount.Should().Be(1);

            Marshal.ReleaseComObject(handler).Should().Be(0);
            native->RefCount.Should().Be(1);
        }
        finally
        {
            FakeComObject.ReleaseReference(native);
        }
    }

    // Scenario: the same ownership rules hold when the managed caller and native handler live in a
    // single-threaded apartment, as they do on a WinForms UI thread.
    [StaFact]
    public void IAccessibleHandler_RuntimeCallableWrapper_ReleasesReturnedReferenceInSta()
    {
        Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.STA);
        FakeComObject* native = FakeComObject.CreateHandler(HRESULT.S_OK, returnNull: false);
        FakeComObject* returned = native->Returned;
        try
        {
            IAccessibleHandler handler = (IAccessibleHandler)Marshal.GetUniqueObjectForIUnknown((nint)native);
            handler.AccessibleObjectFromID(0x0001_0ABC, OBJID_CLIENT, out IAccessible accessible);

            native->LastHwnd.Should().Be(0x0001_0ABC);
            native->LastObjectId.Should().Be(OBJID_CLIENT);
            accessible.accChildCount.Should().Be(FakeComObject.ChildCount);

            Marshal.ReleaseComObject(accessible).Should().Be(0);
            returned->RefCount.Should().Be(1);
            Marshal.ReleaseComObject(handler).Should().Be(0);
            native->RefCount.Should().Be(1);
        }
        finally
        {
            FakeComObject.ReleaseReference(native);
        }
    }

    // Scenario: success codes other than S_OK, and a successful call that produces no object, are not errors. The
    // managed caller gets the object or null without an exception, and no reference is leaked.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void IAccessibleHandler_RuntimeCallableWrapper_SuccessCodes_DoNotThrow(int hresult, bool returnsObject)
    {
        FakeComObject* native = FakeComObject.CreateHandler((HRESULT)hresult, returnNull: !returnsObject);
        FakeComObject* returned = native->Returned;
        try
        {
            IAccessibleHandler handler = (IAccessibleHandler)Marshal.GetUniqueObjectForIUnknown((nint)native);
            handler.AccessibleObjectFromID(1, OBJID_CLIENT, out IAccessible accessible);

            if (returnsObject)
            {
                accessible.accChildCount.Should().Be(FakeComObject.ChildCount);
                Marshal.ReleaseComObject(accessible).Should().Be(0);
            }
            else
            {
                accessible.Should().BeNull();
            }

            returned->RefCount.Should().Be(1);
            Marshal.ReleaseComObject(handler).Should().Be(0);
            native->RefCount.Should().Be(1);
        }
        finally
        {
            FakeComObject.ReleaseReference(native);
        }
    }

    public static TheoryData<int, Type> NativeFailures => new()
    {
        { HRESULT.E_INVALIDARG, typeof(ArgumentException) },
        { HRESULT.E_NOINTERFACE, typeof(InvalidCastException) },
        { HRESULT.E_ACCESSDENIED, typeof(UnauthorizedAccessException) },
        { HRESULT.E_OUTOFMEMORY, typeof(OutOfMemoryException) },
        { unchecked((int)0x80040201), typeof(COMException) },
    };

    // Scenario: a failure HRESULT from a native handler becomes the matching managed exception, carrying the
    // original HRESULT, and no IAccessible reference is leaked.
    [Theory]
    [MemberData(nameof(NativeFailures))]
    public void IAccessibleHandler_RuntimeCallableWrapper_TranslatesFailureHResults(int hresult, Type exceptionType)
    {
        FakeComObject* native = FakeComObject.CreateHandler((HRESULT)hresult, returnNull: false);
        FakeComObject* returned = native->Returned;
        try
        {
            IAccessibleHandler handler = (IAccessibleHandler)Marshal.GetUniqueObjectForIUnknown((nint)native);
            Action call = () => handler.AccessibleObjectFromID(2, OBJID_CLIENT, out _);

            Exception exception = call.Should().Throw<Exception>().Which;
            exception.GetType().Should().Be(exceptionType);
            exception.HResult.Should().Be(hresult);
            native->CallCount.Should().Be(1);
            returned->RefCount.Should().Be(1);

            Marshal.ReleaseComObject(handler).Should().Be(0);
            native->RefCount.Should().Be(1);
        }
        finally
        {
            FakeComObject.ReleaseReference(native);
        }
    }

    private static HRESULT CallAccessibleObjectFromId(nint handler, int hwnd, int objectId, nint* result)
    {
        void** vtable = *(void***)handler;
        return ((delegate* unmanaged[Stdcall]<nint, int, int, nint*, HRESULT>)vtable[AccessibleObjectFromIdSlot])(
            handler, hwnd, objectId, result);
    }

    private static void RunInMta(Action action)
    {
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        })
        {
            IsBackground = true
        };

        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            ExceptionDispatchInfo.Throw(failure);
        }
    }

    // Returns the reference count after an AddRef/Release pair, without changing it.
    private static int AddRefCount(nint pointer)
    {
        int count = Marshal.AddRef(pointer);
        Marshal.Release(pointer);
        return count;
    }

    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class RecordingHandler : IAccessibleHandler
    {
        public List<(int Hwnd, int ObjectId)> Calls { get; } = [];
        public IAccessible? Result { get; init; }
        public Exception? Exception { get; init; }

        public void AccessibleObjectFromID(int hwnd, int lObjectID, out IAccessible pIAccessible)
        {
            Calls.Add((hwnd, lObjectID));
            if (Exception is not null)
            {
                throw Exception;
            }

            pIAccessible = Result!;
        }
    }

    // A custom exception carrying an application-defined HRESULT.
    private sealed class HandlerFailureException : Exception
    {
        public HandlerFailureException() { }

        public HandlerFailureException(int hresult) : base("Handler failure.") => HResult = hresult;
    }

    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class WindowHandler : IAccessibleHandler
    {
        public void AccessibleObjectFromID(int hwnd, int lObjectID, out IAccessible pIAccessible)
        {
            // HWND values are sign-extended when widened back to a native handle.
            pIAccessible = lObjectID == OBJID_CLIENT && Control.FromHandle(hwnd) is { } control
                ? control.AccessibilityObject
                : null!;
        }
    }

    private static readonly void** s_handlerVtable = CreateIdentityVtable(handler: true);
    private static readonly void** s_unknownVtable = CreateIdentityVtable(handler: false);
    private static readonly void** s_accessibleVtable = CreateAccessibleVtable();

    // Vtables are allocated once for the process lifetime, as a native server's static vtables would be.
    private static void** CreateIdentityVtable(bool handler)
    {
        void** vtable = (void**)NativeMemory.AllocZeroed((nuint)(sizeof(void*) * 4));
        vtable[0] = (delegate* unmanaged[Stdcall]<FakeComObject*, Guid*, void**, HRESULT>)&QueryInterface;
        vtable[1] = (delegate* unmanaged[Stdcall]<FakeComObject*, uint>)&AddRef;
        vtable[2] = (delegate* unmanaged[Stdcall]<FakeComObject*, uint>)&Release;
        if (handler)
        {
            vtable[3] = (delegate* unmanaged[Stdcall]<FakeComObject*, int, int, AccessibleInterface**, HRESULT>)&AccessibleObjectFromID;
        }

        return vtable;
    }

    // IUnknown, IDispatch and the first two IAccessible slots; the wrapper only calls get_accChildCount.
    private static void** CreateAccessibleVtable()
    {
        void** vtable = (void**)NativeMemory.AllocZeroed((nuint)(sizeof(void*) * 9));
        vtable[0] = (delegate* unmanaged[Stdcall]<AccessibleInterface*, Guid*, void**, HRESULT>)&AccessibleQueryInterface;
        vtable[1] = (delegate* unmanaged[Stdcall]<AccessibleInterface*, uint>)&AccessibleAddRef;
        vtable[2] = (delegate* unmanaged[Stdcall]<AccessibleInterface*, uint>)&AccessibleRelease;
        vtable[3] = (delegate* unmanaged[Stdcall]<AccessibleInterface*, uint*, HRESULT>)&GetTypeInfoCount;
        vtable[4] = (delegate* unmanaged[Stdcall]<AccessibleInterface*, uint, uint, void**, HRESULT>)&GetTypeInfo;
        vtable[5] = (delegate* unmanaged[Stdcall]<AccessibleInterface*, Guid*, char**, uint, uint, int*, HRESULT>)&GetIDsOfNames;
        vtable[6] = (delegate* unmanaged[Stdcall]<AccessibleInterface*, int, Guid*, uint, ushort, void*, void*, void*, uint*, HRESULT>)&Invoke;
        vtable[7] = (delegate* unmanaged[Stdcall]<AccessibleInterface*, void**, HRESULT>)&GetAccParent;
        vtable[8] = (delegate* unmanaged[Stdcall]<AccessibleInterface*, int*, HRESULT>)&GetAccChildCount;
        return vtable;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static HRESULT QueryInterface(FakeComObject* @this, Guid* riid, void** ppv) => FakeComObject.Query(@this, riid, ppv);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AddRef(FakeComObject* @this) => (uint)Interlocked.Increment(ref @this->RefCount);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint Release(FakeComObject* @this) => (uint)FakeComObject.ReleaseReference(@this);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static HRESULT AccessibleObjectFromID(FakeComObject* @this, int hwnd, int objectId, AccessibleInterface** ppv)
    {
        Interlocked.Increment(ref @this->CallCount);
        @this->LastHwnd = hwnd;
        @this->LastObjectId = objectId;

        // COM rule: an [out] interface pointer is null on failure and AddRef'd for the caller on success. The
        // pointer handed out is the IAccessible interface, which is distinct from the object's IUnknown identity.
        if (@this->Result.Failed || @this->ReturnNull)
        {
            *ppv = null;
        }
        else
        {
            Interlocked.Increment(ref @this->Returned->RefCount);
            *ppv = &@this->Returned->Accessible;
        }

        return @this->Result;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static HRESULT AccessibleQueryInterface(AccessibleInterface* @this, Guid* riid, void** ppv)
        => FakeComObject.Query(@this->Owner, riid, ppv);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AccessibleAddRef(AccessibleInterface* @this) => (uint)Interlocked.Increment(ref @this->Owner->RefCount);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AccessibleRelease(AccessibleInterface* @this) => (uint)FakeComObject.ReleaseReference(@this->Owner);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static HRESULT GetTypeInfoCount(AccessibleInterface* @this, uint* pctinfo)
    {
        *pctinfo = 0;
        return HRESULT.S_OK;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static HRESULT GetTypeInfo(AccessibleInterface* @this, uint iTInfo, uint lcid, void** ppTInfo)
    {
        *ppTInfo = null;
        return HRESULT.E_NOTIMPL;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static HRESULT GetIDsOfNames(AccessibleInterface* @this, Guid* riid, char** names, uint count, uint lcid, int* dispIds)
        => HRESULT.E_NOTIMPL;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static HRESULT Invoke(
        AccessibleInterface* @this,
        int dispIdMember,
        Guid* riid,
        uint lcid,
        ushort flags,
        void* parameters,
        void* result,
        void* exceptionInfo,
        uint* argumentError)
        => HRESULT.E_NOTIMPL;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static HRESULT GetAccParent(AccessibleInterface* @this, void** ppdispParent)
    {
        *ppdispParent = null;
        return HRESULT.S_FALSE;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static HRESULT GetAccChildCount(AccessibleInterface* @this, int* pcountChildren)
    {
        Interlocked.Increment(ref @this->Owner->AccessibleCallCount);
        *pcountChildren = FakeComObject.ChildCount;
        return HRESULT.S_OK;
    }

    // The IAccessible interface of a native accessible object, separate from that object's IUnknown identity.
    [StructLayout(LayoutKind.Sequential)]
    private struct AccessibleInterface
    {
        public void** Vtable;
        public FakeComObject* Owner;
    }

    // A minimal native COM object. Its memory is freed when the last reference is released, so a runtime wrapper
    // that outlives a failed assertion never calls into freed memory and the object is not leaked.
    [StructLayout(LayoutKind.Sequential)]
    private struct FakeComObject
    {
        public const int ChildCount = 7;

        public void** Vtable;
        public int RefCount;
        public bool IsHandler;
        public int CallCount;
        public int LastHwnd;
        public int LastObjectId;
        public HRESULT Result;
        public bool ReturnNull;
        public int AccessibleCallCount;
        public FakeComObject* Returned;
        public AccessibleInterface Accessible;

        // Creates a handler holding the fixture's reference. The handler owns the accessible object it returns,
        // so releasing the handler's last reference also releases that object.
        public static FakeComObject* CreateHandler(HRESULT result, bool returnNull)
        {
            FakeComObject* accessible = Allocate(s_unknownVtable);
            accessible->Accessible.Vtable = s_accessibleVtable;
            accessible->Accessible.Owner = accessible;

            FakeComObject* handler = Allocate(s_handlerVtable);
            handler->IsHandler = true;
            handler->Result = result;
            handler->ReturnNull = returnNull;
            handler->Returned = accessible;
            return handler;
        }

        private static FakeComObject* Allocate(void** vtable)
        {
            FakeComObject* instance = (FakeComObject*)NativeMemory.AllocZeroed((nuint)sizeof(FakeComObject));
            instance->Vtable = vtable;
            instance->RefCount = 1;
            return instance;
        }

        public static HRESULT Query(FakeComObject* instance, Guid* riid, void** ppv)
        {
            if (*riid == s_iidUnknown || (instance->IsHandler && *riid == s_iidHandler))
            {
                *ppv = instance;
            }
            else if (!instance->IsHandler && (*riid == s_iidAccessible || *riid == s_iidDispatch))
            {
                *ppv = &instance->Accessible;
            }
            else
            {
                *ppv = null;
                return HRESULT.E_NOINTERFACE;
            }

            Interlocked.Increment(ref instance->RefCount);
            return HRESULT.S_OK;
        }

        public static int ReleaseReference(FakeComObject* instance)
        {
            int count = Interlocked.Decrement(ref instance->RefCount);
            if (count == 0)
            {
                if (instance->Returned is not null)
                {
                    ReleaseReference(instance->Returned);
                }

                NativeMemory.Free(instance);
            }

            return count;
        }
    }
}
