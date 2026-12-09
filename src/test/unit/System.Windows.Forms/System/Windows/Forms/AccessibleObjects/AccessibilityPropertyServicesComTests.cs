// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Accessibility;
using Windows.Win32.System.Com;
using IAccessible = Accessibility.IAccessible;

namespace System.Windows.Forms.Tests.AccessibleObjects;

// These tests cover the dynamic annotation property service imported from the oleacc type library into
// Accessibility.dll: the CAccPropServices coclass interface, its CAccPropServicesClass runtime callable wrapper and
// the IAccPropServices interface it forwards to. The members that take an HWND or HMENU are declared with a
// remotable handle passed by reference, which does not match the in-process native signature, so they are only
// checked through metadata and never invoked through the wrapper.
public unsafe class AccessibilityPropertyServicesComTests
{
    private const string CoClassGuid = "B5F8350B-0548-48B1-A6EE-88BD00B4A5E7";
    private const string InterfaceGuid = "6E26E776-04F0-495D-80E4-3330352E3169";
    private const int FirstMethodSlot = 3;
    private const uint ObjIdClient = 0xFFFFFFFC;
    private const uint ChildIdSelf = 0;
    private const string StaticText = "Static text";

    private static readonly Guid s_nameProperty = new("608D3DF8-8128-4AA7-A428-F55E49267291");
    private static readonly Guid s_descriptionProperty = new("4D48DFE4-BD3F-491F-A648-492D6F20C588");
    private static readonly Guid s_accessibleIid = new("618736E0-3C3D-11CF-810C-00AA00389B71");

    // Members in native vtable order and their expected parameter metadata.
    private static readonly (string Name, string Parameters)[] s_methods =
    [
        ("SetPropValue", "in Byte& pIDString; in UInt32 dwIDStringLen; in Guid idProp; in Object var:Struct"),
        ("SetPropServer", "in Byte& pIDString; in UInt32 dwIDStringLen; in Guid& paProps; in Int32 cProps; in IAccPropServer pServer:Interface; in AnnoScope AnnoScope"),
        ("ClearProps", "in Byte& pIDString; in UInt32 dwIDStringLen; in Guid& paProps; in Int32 cProps"),
        ("SetHwndProp", "in _RemotableHandle& hwnd=Accessibility.wireHWND; in UInt32 idObject; in UInt32 idChild; in Guid idProp; in Object var:Struct"),
        ("SetHwndPropStr", "in _RemotableHandle& hwnd=Accessibility.wireHWND; in UInt32 idObject; in UInt32 idChild; in Guid idProp; in String str:LPWStr"),
        ("SetHwndPropServer", "in _RemotableHandle& hwnd=Accessibility.wireHWND; in UInt32 idObject; in UInt32 idChild; in Guid& paProps; in Int32 cProps; in IAccPropServer pServer:Interface; in AnnoScope AnnoScope"),
        ("ClearHwndProps", "in _RemotableHandle& hwnd=Accessibility.wireHWND; in UInt32 idObject; in UInt32 idChild; in Guid& paProps; in Int32 cProps"),
        ("ComposeHwndIdentityString", "in _RemotableHandle& hwnd=Accessibility.wireHWND; in UInt32 idObject; in UInt32 idChild; out IntPtr ppIDString; out UInt32& pdwIDStringLen"),
        ("DecomposeHwndIdentityString", "in Byte& pIDString; in UInt32 dwIDStringLen; out IntPtr phwnd=Accessibility.wireHWND; out UInt32& pidObject; out UInt32& pidChild"),
        ("SetHmenuProp", "in _RemotableHandle& hmenu=Accessibility.wireHMENU; in UInt32 idChild; in Guid idProp; in Object var:Struct"),
        ("SetHmenuPropStr", "in _RemotableHandle& hmenu=Accessibility.wireHMENU; in UInt32 idChild; in Guid idProp; in String str:LPWStr"),
        ("SetHmenuPropServer", "in _RemotableHandle& hmenu=Accessibility.wireHMENU; in UInt32 idChild; in Guid& paProps; in Int32 cProps; in IAccPropServer pServer:Interface; in AnnoScope AnnoScope"),
        ("ClearHmenuProps", "in _RemotableHandle& hmenu=Accessibility.wireHMENU; in UInt32 idChild; in Guid& paProps; in Int32 cProps"),
        ("ComposeHmenuIdentityString", "in _RemotableHandle& hmenu=Accessibility.wireHMENU; in UInt32 idChild; out IntPtr ppIDString; out UInt32& pdwIDStringLen"),
        ("DecomposeHmenuIdentityString", "in Byte& pIDString; in UInt32 dwIDStringLen; out IntPtr phmenu=Accessibility.wireHMENU; out UInt32& pidChild"),
    ];

    public static TheoryData<string, int, string> Methods
    {
        get
        {
            TheoryData<string, int, string> data = [];
            for (int i = 0; i < s_methods.Length; i++)
            {
                data.Add(s_methods[i].Name, i, s_methods[i].Parameters);
            }

            return data;
        }
    }

    // Scenario: the coclass interface, the creatable class and the property service interface keep the COM
    // identities and type library flags that CoCreateInstance and QueryInterface rely on.
    [Fact]
    public void PropertyServices_TypeIdentity_MatchesOleaccTypeLibrary()
    {
        Type coClassInterface = typeof(CAccPropServices);
        Assert.True(coClassInterface.IsInterface);
        Assert.True(coClassInterface.IsPublic);
        Assert.True(coClassInterface.IsImport);
        Assert.Equal(new Guid(InterfaceGuid), coClassInterface.GUID);
        Assert.Same(typeof(CAccPropServicesClass), coClassInterface.GetCustomAttribute<CoClassAttribute>()!.CoClass);
        Assert.Equal([typeof(IAccPropServices)], coClassInterface.GetInterfaces());
        Assert.Empty(coClassInterface.GetMethods());

        Type serviceInterface = typeof(IAccPropServices);
        Assert.True(serviceInterface.IsInterface);
        Assert.True(serviceInterface.IsPublic);
        Assert.True(serviceInterface.IsImport);
        Assert.Equal(new Guid(InterfaceGuid), serviceInterface.GUID);
        Assert.Equal(ComInterfaceType.InterfaceIsIUnknown, serviceInterface.GetCustomAttribute<InterfaceTypeAttribute>()!.Value);
        Assert.NotNull(serviceInterface.GetCustomAttribute<ComConversionLossAttribute>());
        Assert.Empty(serviceInterface.GetInterfaces());
        Assert.Equal(FirstMethodSlot, Marshal.GetStartComSlot(serviceInterface));
        Assert.Equal(FirstMethodSlot + s_methods.Length - 1, Marshal.GetEndComSlot(serviceInterface));
        Assert.Equal(
            s_methods.Select(m => m.Name).Order(StringComparer.Ordinal),
            serviceInterface.GetMethods().Select(m => m.Name).Order(StringComparer.Ordinal));

        Type coClass = typeof(CAccPropServicesClass);
        Assert.True(coClass.IsClass);
        Assert.True(coClass.IsPublic);
        Assert.True(coClass.IsImport);
        Assert.False(coClass.IsSealed);
        Assert.False(coClass.IsAbstract);
        // The metadata base type is object; the runtime reports imported classes as deriving from __ComObject.
        Assert.Equal("System.__ComObject", coClass.BaseType!.FullName);
        Assert.Equal(new Guid(CoClassGuid), coClass.GUID);
        Assert.Equal(ClassInterfaceType.None, coClass.GetCustomAttribute<ClassInterfaceAttribute>()!.Value);
        Assert.Equal(TypeLibTypeFlags.FCanCreate, coClass.GetCustomAttribute<TypeLibTypeAttribute>()!.Value);
        Assert.NotNull(coClass.GetCustomAttribute<ComConversionLossAttribute>());
        Assert.Equal(
            new[] { typeof(CAccPropServices), typeof(IAccPropServices) }.OrderBy(t => t.Name),
            coClass.GetInterfaces().Where(t => t.Assembly == coClass.Assembly).OrderBy(t => t.Name));

        ConstructorInfo constructor = Assert.Single(coClass.GetConstructors());
        Assert.Empty(constructor.GetParameters());
        Assert.Equal(MethodImplAttributes.Runtime | MethodImplAttributes.InternalCall, constructor.GetMethodImplementationFlags());
    }

    // Scenario: the property server callback interface and the annotation scope enumeration used by the service
    // members keep the identity, vtable shape and native values that oleacc calls back with.
    [Fact]
    public void PropertyServices_CallbackContracts_MatchOleaccTypeLibrary()
    {
        Type server = typeof(IAccPropServer);
        Assert.True(server.IsInterface);
        Assert.True(server.IsPublic);
        Assert.True(server.IsImport);
        Assert.Equal(new Guid("76C0DBBB-15E0-4E7B-B61B-20EEEA2001E0"), server.GUID);
        Assert.Equal(ComInterfaceType.InterfaceIsIUnknown, server.GetCustomAttribute<InterfaceTypeAttribute>()!.Value);
        Assert.Empty(server.GetInterfaces());
        Assert.Equal(FirstMethodSlot, Marshal.GetStartComSlot(server));
        Assert.Equal(FirstMethodSlot, Marshal.GetEndComSlot(server));

        MethodInfo getPropValue = Assert.Single(server.GetMethods());
        Assert.Equal("GetPropValue", getPropValue.Name);
        Assert.True(getPropValue.IsAbstract);
        Assert.Same(typeof(void), getPropValue.ReturnType);
        Assert.Equal(MethodImplAttributes.Runtime | MethodImplAttributes.InternalCall, getPropValue.GetMethodImplementationFlags());
        Assert.Equal(
            "in Byte& pIDString; in UInt32 dwIDStringLen; in Guid idProp; out Object& pvarValue:Struct; out Int32& pfHasProp",
            Describe(getPropValue));

        Assert.Same(typeof(int), Enum.GetUnderlyingType(typeof(AnnoScope)));
        Assert.Equal(["ANNO_THIS", "ANNO_CONTAINER"], Enum.GetNames<AnnoScope>());
        Assert.Equal(0, (int)AnnoScope.ANNO_THIS);
        Assert.Equal(1, (int)AnnoScope.ANNO_CONTAINER);
    }

    // Scenario: each property service member keeps its vtable slot and native parameter shape, and the creatable
    // class forwards it through an identical runtime-implemented method mapped to the interface member.
    [Theory]
    [MemberData(nameof(Methods))]
    public void PropertyServices_Method_ForwardsThroughCoClass(string name, int index, string parameters)
    {
        MethodInfo interfaceMethod = typeof(IAccPropServices).GetMethod(name)!;
        Assert.NotNull(interfaceMethod);
        Assert.True(interfaceMethod.IsAbstract);
        Assert.True(interfaceMethod.IsVirtual);
        Assert.Same(typeof(void), interfaceMethod.ReturnType);
        Assert.Equal(MethodImplAttributes.Runtime | MethodImplAttributes.InternalCall, interfaceMethod.GetMethodImplementationFlags());
        // Methods of an imported interface occupy vtable slots in declaration order.
        MethodInfo[] declarationOrder = [.. typeof(IAccPropServices).GetMethods().OrderBy(m => m.MetadataToken)];
        Assert.Equal(index, Array.IndexOf(declarationOrder, interfaceMethod));
        Assert.Equal(parameters, Describe(interfaceMethod));

        InterfaceMapping map = typeof(CAccPropServicesClass).GetInterfaceMap(typeof(IAccPropServices));
        int mapIndex = Array.IndexOf(map.InterfaceMethods, interfaceMethod);
        Assert.True(mapIndex >= 0);
        MethodInfo classMethod = map.TargetMethods[mapIndex];

        Assert.Equal(name, classMethod.Name);
        Assert.Same(typeof(CAccPropServicesClass), classMethod.DeclaringType);
        Assert.True(classMethod.IsPublic);
        Assert.True(classMethod.IsVirtual);
        Assert.False(classMethod.IsAbstract);
        Assert.False(classMethod.IsFinal);
        Assert.Equal(MethodAttributes.NewSlot, classMethod.Attributes & MethodAttributes.VtableLayoutMask);
        Assert.Same(typeof(void), classMethod.ReturnType);
        Assert.Equal(MethodImplAttributes.Runtime | MethodImplAttributes.InternalCall, classMethod.GetMethodImplementationFlags());
        Assert.Equal(parameters, Describe(classMethod));
    }

    // Scenario: an STA client activates the registered native service through the coclass interface and by CLSID,
    // and the wrapper answers QueryInterface for the property service but not for unrelated interfaces.
    [WinFormsFact]
    public void PropertyServices_Activation_SingleThreadedApartment()
    {
        Assert.Equal(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
        AssertActivation();
    }

    // Scenario: an MTA client gets the same activation and QueryInterface results as an STA client.
    [Fact]
    public void PropertyServices_Activation_MultithreadedApartment()
    {
        RunInMultithreadedApartment(AssertActivation);
    }

    // Scenario: activating a class identifier that has no COM registration surfaces the explicit
    // "class not registered" error instead of returning an object.
    [Fact]
    public void PropertyServices_UnregisteredClass_ThrowsClassNotRegistered()
    {
        RunInMultithreadedApartment(() =>
        {
            Guid clsid = new("2B6C1A9E-5E62-4F5B-9B0B-3F7C66A1D0E4");
            Type unregistered = Type.GetTypeFromCLSID(clsid, throwOnError: true)!;
            COMException exception = Assert.Throws<COMException>(() => Activator.CreateInstance(unregistered));
            Assert.Equal((int)HRESULT.REGDB_E_CLASSNOTREG, exception.HResult);

            Guid iid = typeof(IAccPropServices).GUID;
            void* instance = (void*)1;
            HRESULT result = PInvokeCore.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, &instance);
            Assert.Equal(HRESULT.REGDB_E_CLASSNOTREG, result);
            Assert.True(instance is null);
        });
    }

    // Scenario: an identity string composed by the native service for a window decomposes through the wrapper
    // into the same window, object and child identifiers.
    [WinFormsFact]
    public void PropertyServices_DecomposeHwndIdentityString_RoundTripsNativeIdentity()
    {
        using StaticWindow window = new();
        IAccPropServices services = new CAccPropServices();
        try
        {
            byte[] identity = ComposeHwndIdentity(services, window.Handle, ObjIdClient, 7);

            nint hwnd = 0;
            services.DecomposeHwndIdentityString(ref identity[0], (uint)identity.Length, (nint)(&hwnd), out uint idObject, out uint idChild);

            Assert.Equal((nint)window.Handle, hwnd);
            Assert.Equal(ObjIdClient, idObject);
            Assert.Equal(7u, idChild);
        }
        finally
        {
            Marshal.ReleaseComObject(services);
        }
    }

    // Scenario: an identity string composed by the native service for a menu decomposes through the wrapper into
    // the same menu and child identifier, and a window identity is rejected as a menu identity.
    [WinFormsFact]
    public void PropertyServices_DecomposeHmenuIdentityString_RoundTripsNativeIdentity()
    {
        HMENU menu = PInvoke.CreateMenu();
        Assert.False(menu.IsNull);
        try
        {
            DecomposeHmenuIdentity(menu);
        }
        finally
        {
            PInvoke.DestroyMenu(menu);
        }
    }

    private static void DecomposeHmenuIdentity(HMENU menu)
    {
        using StaticWindow window = new();
        IAccPropServices services = new CAccPropServices();
        try
        {
            byte[] identity = ComposeHmenuIdentity(services, menu, 3);

            nint hmenu = 0;
            nint* hmenuPointer = &hmenu;
            services.DecomposeHmenuIdentityString(ref identity[0], (uint)identity.Length, (nint)hmenuPointer, out uint idChild);

            Assert.Equal((nint)menu, hmenu);
            Assert.Equal(3u, idChild);

            byte[] windowIdentity = ComposeHwndIdentity(services, window.Handle, ObjIdClient, ChildIdSelf);
            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => services.DecomposeHmenuIdentityString(ref windowIdentity[0], (uint)windowIdentity.Length, (nint)hmenuPointer, out _));
            Assert.Equal((int)HRESULT.E_INVALIDARG, exception.HResult);
        }
        finally
        {
            Marshal.ReleaseComObject(services);
        }
    }

    // Scenario: a truncated identity string is rejected by the window decomposition with an invalid argument error.
    [WinFormsFact]
    public void PropertyServices_DecomposeHwndIdentityString_TruncatedIdentity_ThrowsInvalidArgument()
    {
        using StaticWindow window = new();
        IAccPropServices services = new CAccPropServices();
        try
        {
            byte[] identity = ComposeHwndIdentity(services, window.Handle, ObjIdClient, ChildIdSelf);

            nint hwnd = 0;
            nint* hwndPointer = &hwnd;
            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => services.DecomposeHwndIdentityString(ref identity[0], 1, (nint)hwndPointer, out _, out _));
            Assert.Equal((int)HRESULT.E_INVALIDARG, exception.HResult);
        }
        finally
        {
            Marshal.ReleaseComObject(services);
        }
    }

    // Scenario: a property value set through the wrapper annotates the native window's accessible object, other
    // properties are unaffected, and clearing the property restores the original value.
    [WinFormsFact]
    public void PropertyServices_SetPropValueAndClearProps_AnnotateNativeAccessibleObject()
    {
        using StaticWindow window = new();
        IAccPropServices services = new CAccPropServices();
        IAccessible? accessible = null;
        try
        {
            byte[] identity = ComposeHwndIdentity(services, window.Handle, ObjIdClient, ChildIdSelf);
            accessible = window.GetClientAccessible();
            Assert.Equal(StaticText, accessible.get_accName(0));
            string? originalDescription = accessible.get_accDescription(0);

            services.SetPropValue(ref identity[0], (uint)identity.Length, s_nameProperty, "Annotated name");
            Assert.Equal("Annotated name", accessible.get_accName(0));

            services.SetPropValue(ref identity[0], (uint)identity.Length, s_descriptionProperty, "Annotated description");
            Assert.Equal("Annotated description", accessible.get_accDescription(0));

            Guid name = s_nameProperty;
            services.ClearProps(ref identity[0], (uint)identity.Length, ref name, 1);
            Assert.Equal(StaticText, accessible.get_accName(0));
            Assert.Equal("Annotated description", accessible.get_accDescription(0));

            // Reapply the name so clearing both properties at once has two active annotations to remove.
            services.SetPropValue(ref identity[0], (uint)identity.Length, s_nameProperty, "Annotated name");
            Assert.Equal("Annotated name", accessible.get_accName(0));

            Guid[] properties = [s_nameProperty, s_descriptionProperty];
            services.ClearProps(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length);
            Assert.Equal(StaticText, accessible.get_accName(0));
            Assert.Equal(originalDescription, accessible.get_accDescription(0));
        }
        finally
        {
            if (accessible is not null)
            {
                Marshal.ReleaseComObject(accessible);
            }

            Marshal.ReleaseComObject(services);
        }
    }

    // Scenario: a managed property server registered through the wrapper is called back with the window identity
    // and supplies the annotated value until its properties are cleared.
    [WinFormsFact]
    public void PropertyServices_SetPropServer_CallsBackManagedServer()
    {
        using StaticWindow window = new();
        IAccPropServices services = new CAccPropServices();
        IAccessible? accessible = null;
        try
        {
            byte[] identity = ComposeHwndIdentity(services, window.Handle, ObjIdClient, ChildIdSelf);
            accessible = window.GetClientAccessible();
            PropertyServer server = new() { Value = "Server name" };

            Guid name = s_nameProperty;
            services.SetPropServer(ref identity[0], (uint)identity.Length, ref name, 1, server, AnnoScope.ANNO_THIS);

            Assert.Equal("Server name", accessible.get_accName(0));
            Assert.True(server.Calls > 0);
            Assert.Equal(s_nameProperty, server.LastProperty);
            Assert.Equal(identity, server.LastIdentity);

            server.HasProperty = false;
            Assert.Equal(StaticText, accessible.get_accName(0));

            services.ClearProps(ref identity[0], (uint)identity.Length, ref name, 1);
            int calls = server.Calls;
            server.HasProperty = true;
            Assert.Equal(StaticText, accessible.get_accName(0));
            Assert.Equal(calls, server.Calls);
        }
        finally
        {
            if (accessible is not null)
            {
                Marshal.ReleaseComObject(accessible);
            }

            Marshal.ReleaseComObject(services);
        }
    }

    private static void AssertActivation()
    {
        object fromCoClass = new CAccPropServices();
        object? fromClsid = null;
        try
        {
            fromClsid = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(CoClassGuid), throwOnError: true)!)!;
            Assert.IsType<CAccPropServicesClass>(fromCoClass);
            Assert.True(Marshal.IsComObject(fromCoClass));
            Assert.IsAssignableFrom<IAccPropServices>(fromCoClass);
            Assert.True(Marshal.IsComObject(fromClsid));
            Assert.True(fromClsid is IAccPropServices);
            Assert.False(fromClsid is IAccessible);

            nint unknown = Marshal.GetIUnknownForObject(fromCoClass);
            try
            {
                Assert.Equal((int)HRESULT.S_OK, Marshal.QueryInterface(unknown, typeof(IAccPropServices).GUID, out nint services));
                Assert.NotEqual(0, services);
                Marshal.Release(services);

                Assert.Equal((int)HRESULT.E_NOINTERFACE, Marshal.QueryInterface(unknown, s_accessibleIid, out nint accessible));
                Assert.Equal(0, accessible);
            }
            finally
            {
                Marshal.Release(unknown);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(fromCoClass);
            if (fromClsid is not null)
            {
                Marshal.ReleaseComObject(fromClsid);
            }
        }
    }

    private static void RunInMultithreadedApartment(Action action)
    {
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                Assert.Equal(ApartmentState.MTA, Thread.CurrentThread.GetApartmentState());
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            ExceptionDispatchInfo.Throw(failure);
        }
    }

    // The wrapper's compose members take the handle by reference, so the identity strings are composed through
    // the native vtable with the handle passed by value as oleacc expects.
    private static byte[] ComposeHwndIdentity(IAccPropServices services, HWND hwnd, uint idObject, uint idChild)
    {
        nint pointer = Marshal.GetComInterfaceForObject(services, typeof(IAccPropServices));
        try
        {
            var compose = (delegate* unmanaged[Stdcall]<nint, HWND, uint, uint, byte**, uint*, HRESULT>)
                (*(void***)pointer)[FirstMethodSlot + 7];
            byte* identity;
            uint length;
            compose(pointer, hwnd, idObject, idChild, &identity, &length).ThrowOnFailure();
            return TakeIdentity(identity, length);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    private static byte[] ComposeHmenuIdentity(IAccPropServices services, HMENU hmenu, uint idChild)
    {
        nint pointer = Marshal.GetComInterfaceForObject(services, typeof(IAccPropServices));
        try
        {
            var compose = (delegate* unmanaged[Stdcall]<nint, HMENU, uint, byte**, uint*, HRESULT>)
                (*(void***)pointer)[FirstMethodSlot + 13];
            byte* identity;
            uint length;
            compose(pointer, hmenu, idChild, &identity, &length).ThrowOnFailure();
            return TakeIdentity(identity, length);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    private static byte[] TakeIdentity(byte* identity, uint length)
    {
        try
        {
            Assert.True(identity is not null);
            Assert.True(length > 0);
            return new ReadOnlySpan<byte>(identity, (int)length).ToArray();
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)identity);
        }
    }

    private static string Describe(MethodInfo method) =>
        string.Join("; ", method.GetParameters().Select(Describe));

    private static string Describe(ParameterInfo parameter)
    {
        string direction = (parameter.IsIn, parameter.IsOut) switch
        {
            (true, true) => "in,out",
            (true, false) => "in",
            (false, true) => "out",
            _ => "none"
        };

        string description = $"{direction} {parameter.ParameterType.Name} {parameter.Name}";
        if (parameter.GetCustomAttribute<MarshalAsAttribute>() is { } marshalAs)
        {
            description += $":{marshalAs.Value}";
        }

        if (parameter.GetCustomAttribute<ComAliasNameAttribute>() is { } alias)
        {
            description += $"={alias.Value}";
        }

        return description;
    }

    [DllImport("oleacc.dll")]
    private static extern HRESULT AccessibleObjectFromWindow(
        HWND hwnd,
        uint dwId,
        in Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out object? ppvObject);

    private sealed class StaticWindow : IDisposable
    {
        public StaticWindow()
        {
            Handle = PInvoke.CreateWindowEx(
                0,
                "STATIC",
                StaticText,
                WINDOW_STYLE.WS_POPUP,
                0,
                0,
                100,
                20,
                HWND.Null,
                HMENU.Null,
                HINSTANCE.Null,
                null);
            Assert.False(Handle.IsNull);
        }

        public HWND Handle { get; }

        public IAccessible GetClientAccessible()
        {
            AccessibleObjectFromWindow(Handle, ObjIdClient, s_accessibleIid, out object? accessible).ThrowOnFailure();
            return (IAccessible)accessible!;
        }

        public void Dispose() => PInvoke.DestroyWindow(Handle);
    }

    private sealed class PropertyServer : IAccPropServer
    {
        public string? Value { get; set; }
        public bool HasProperty { get; set; } = true;
        public int Calls { get; private set; }
        public Guid LastProperty { get; private set; }
        public byte[]? LastIdentity { get; private set; }

        public void GetPropValue(ref byte pIDString, uint dwIDStringLen, Guid idProp, out object? pvarValue, out int pfHasProp)
        {
            Calls++;
            LastProperty = idProp;
            LastIdentity = MemoryMarshal.CreateReadOnlySpan(ref pIDString, (int)dwIDStringLen).ToArray();
            pvarValue = HasProperty ? Value : null;
            pfHasProp = HasProperty ? 1 : 0;
        }
    }
}
