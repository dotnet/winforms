// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Accessibility;
using Windows.Win32.System.Variant;
using UIA = Windows.Win32.UI.Accessibility;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Registers annotation callback servers through the <see cref="IAccPropServices"/> wrapper by identity string, and
///  observes the result as a native accessibility client of a system window.
/// </summary>
public unsafe class AccessibleIdentityPropServerTests
{
    // Property identifiers from oleacc.h.
    private static readonly Guid s_nameProperty = new("608D3DF8-8128-4AA7-A428-F55E49267291");
    private static readonly Guid s_descriptionProperty = new("4D48DFE4-BD3F-491F-A648-492D6F20C588");
    private static readonly Guid s_valueProperty = new("123FE443-211A-4615-9527-C45A7E93717A");

    private const uint ObjectIdClient = unchecked((uint)(int)OBJECT_IDENTIFIER.OBJID_CLIENT);
    private const int ComposeHwndIdentityStringSlot = 10;

    // Scenario: the identity-based registration members keep the COM signatures oleacc expects: a byte identity
    // string with its length, a property list passed by its first element with a separate count, the callback as a
    // COM interface pointer and the scope as a 32-bit enumeration in the expected vtable slots.
    [Fact]
    public void IAccPropServices_IdentityServerMembers_HaveExpectedComSignatures()
    {
        Type services = typeof(IAccPropServices);
        services.GUID.Should().Be(new Guid("6E26E776-04F0-495D-80E4-3330352E3169"));
        services.GetCustomAttribute<InterfaceTypeAttribute>()!.Value.Should().Be(ComInterfaceType.InterfaceIsIUnknown);

        MethodInfo setPropServer = services.GetMethod(nameof(IAccPropServices.SetPropServer))!;
        ComSlot(setPropServer).Should().Be(4);
        ParameterInfo[] parameters = setPropServer.GetParameters();
        parameters.Select(p => p.ParameterType).Should().Equal(
            typeof(byte).MakeByRefType(),
            typeof(uint),
            typeof(Guid).MakeByRefType(),
            typeof(int),
            typeof(IAccPropServer),
            typeof(AnnoScope));
        parameters.Should().OnlyContain(p => p.IsIn && !p.IsOut);
        parameters[4].GetCustomAttribute<MarshalAsAttribute>()!.Value.Should().Be(UnmanagedType.Interface);

        MethodInfo clearProps = services.GetMethod(nameof(IAccPropServices.ClearProps))!;
        ComSlot(clearProps).Should().Be(5);
        clearProps.GetParameters().Select(p => p.ParameterType).Should().Equal(
            typeof(byte).MakeByRefType(),
            typeof(uint),
            typeof(Guid).MakeByRefType(),
            typeof(int));

        Enum.GetUnderlyingType(typeof(AnnoScope)).Should().Be(typeof(int));
        ((int)AnnoScope.ANNO_THIS).Should().Be(0);
        ((int)AnnoScope.ANNO_CONTAINER).Should().Be(1);

        Type server = typeof(IAccPropServer);
        server.GUID.Should().Be(new Guid("76C0DBBB-15E0-4E7B-B61B-20EEEA2001E0"));
        server.GetCustomAttribute<InterfaceTypeAttribute>()!.Value.Should().Be(ComInterfaceType.InterfaceIsIUnknown);
        MethodInfo getPropValue = server.GetMethod(nameof(IAccPropServer.GetPropValue))!;
        ComSlot(getPropValue).Should().Be(3);
        ParameterInfo[] callbackParameters = getPropValue.GetParameters();
        callbackParameters.Select(p => p.ParameterType).Should().Equal(
            typeof(byte).MakeByRefType(),
            typeof(uint),
            typeof(Guid),
            typeof(object).MakeByRefType(),
            typeof(int).MakeByRefType());
        callbackParameters[3].IsOut.Should().BeTrue();
        callbackParameters[3].GetCustomAttribute<MarshalAsAttribute>()!.Value.Should().Be(UnmanagedType.Struct);
        callbackParameters[4].IsOut.Should().BeTrue();
    }

    // Methods of an imported IUnknown-based interface occupy vtable slots in declaration order after IUnknown.
    private static int ComSlot(MethodInfo method)
    {
        MethodInfo[] declared = method.DeclaringType!.GetMethods().OrderBy(m => m.MetadataToken).ToArray();
        return Marshal.GetStartComSlot(method.DeclaringType) + Array.IndexOf(declared, method);
    }

    // Scenario: a server registered for a window's identity string answers exactly the properties in its list. The
    // callback receives the same identity bytes and property GUID, its VARIANT reaches the client, and properties
    // outside the list are never routed to it. Clearing the list restores the window's own values.
    [WinFormsFact]
    public void SetPropServer_ThisScope_AnswersListedPropertiesUntilCleared()
    {
        using NativeTestWindow window = new("BUTTON", "Original");
        using AnnotationServices services = new();
        byte[] identity = services.ComposeHwndIdentity(window.Handle, ObjectIdClient, PInvoke.CHILDID_SELF);
        RecordingPropServer server = new();
        server.Values[s_nameProperty] = "Annotated name";
        server.Values[s_descriptionProperty] = "Annotated description";
        Guid[] properties = [s_nameProperty, s_descriptionProperty];

        using StandardClient existingClient = new(window.Handle);
        services.Services.SetPropServer(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length, server, AnnoScope.ANNO_THIS);
        try
        {
            existingClient.GetName(PInvoke.CHILDID_SELF).Should().Be("Annotated name");
            existingClient.GetDescription(PInvoke.CHILDID_SELF).Should().Be("Annotated description");
            existingClient.GetValue(PInvoke.CHILDID_SELF).Should().BeNull();

            server.Calls.Should().NotBeEmpty();
            server.Calls.Should().AllSatisfy(c => c.Identity.Should().Equal(identity));
            server.Calls.Select(c => c.Property).Should().Contain([s_nameProperty, s_descriptionProperty]);
            server.Calls.Select(c => c.Property).Should().NotContain(s_valueProperty);
        }
        finally
        {
            services.Services.ClearProps(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length);
        }

        // Both a client obtained before clearing and a new client see the window's own values without calling back.
        int callsBeforeClear = server.Calls.Count;
        existingClient.GetName(PInvoke.CHILDID_SELF).Should().Be("Original");
        existingClient.GetDescription(PInvoke.CHILDID_SELF).Should().NotBe("Annotated description");
        using (StandardClient client = new(window.Handle))
        {
            client.GetName(PInvoke.CHILDID_SELF).Should().Be("Original");
            client.GetDescription(PInvoke.CHILDID_SELF).Should().NotBe("Annotated description");
        }

        server.Calls.Should().HaveCount(callsBeforeClear);
    }

    // Scenario: one clear call removes every property in its list, even when each property was registered with a
    // different callback, so the count passed to ClearProps reaches oleacc intact.
    [WinFormsFact]
    public void ClearProps_PropertyList_ClearsEveryListedProperty()
    {
        using NativeTestWindow window = new("BUTTON", "Original");
        using AnnotationServices services = new();
        byte[] identity = services.ComposeHwndIdentity(window.Handle, ObjectIdClient, PInvoke.CHILDID_SELF);
        RecordingPropServer nameServer = new() { Values = { [s_nameProperty] = "Annotated name" } };
        RecordingPropServer descriptionServer = new() { Values = { [s_descriptionProperty] = "Annotated description" } };
        Guid[] nameOnly = [s_nameProperty];
        Guid[] descriptionOnly = [s_descriptionProperty];
        Guid[] properties = [s_nameProperty, s_descriptionProperty];

        services.Services.SetPropServer(ref identity[0], (uint)identity.Length, ref nameOnly[0], nameOnly.Length, nameServer, AnnoScope.ANNO_THIS);
        try
        {
            services.Services.SetPropServer(ref identity[0], (uint)identity.Length, ref descriptionOnly[0], descriptionOnly.Length, descriptionServer, AnnoScope.ANNO_THIS);

            using (StandardClient client = new(window.Handle))
            {
                client.GetName(PInvoke.CHILDID_SELF).Should().Be("Annotated name");
                client.GetDescription(PInvoke.CHILDID_SELF).Should().Be("Annotated description");
            }

            nameServer.Calls.Should().ContainSingle().Which.Property.Should().Be(s_nameProperty);
            descriptionServer.Calls.Should().ContainSingle().Which.Property.Should().Be(s_descriptionProperty);
        }
        finally
        {
            services.Services.ClearProps(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length);
        }

        using (StandardClient client = new(window.Handle))
        {
            client.GetName(PInvoke.CHILDID_SELF).Should().Be("Original");
            client.GetDescription(PInvoke.CHILDID_SELF).Should().NotBe("Annotated description");
        }

        nameServer.Calls.Should().ContainSingle();
        descriptionServer.Calls.Should().ContainSingle();
    }

    // Scenario: the count, not the array length, limits the registered properties, so a list passed with a smaller
    // count registers only its leading entries.
    [WinFormsFact]
    public void SetPropServer_CountSmallerThanList_RegistersOnlyLeadingProperties()
    {
        using NativeTestWindow window = new("BUTTON", "Original");
        using AnnotationServices services = new();
        byte[] identity = services.ComposeHwndIdentity(window.Handle, ObjectIdClient, PInvoke.CHILDID_SELF);
        RecordingPropServer server = new();
        server.Values[s_nameProperty] = "Annotated name";
        server.Values[s_descriptionProperty] = "Annotated description";
        Guid[] properties = [s_nameProperty, s_descriptionProperty];

        services.Services.SetPropServer(ref identity[0], (uint)identity.Length, ref properties[0], 1, server, AnnoScope.ANNO_THIS);
        try
        {
            using StandardClient client = new(window.Handle);
            client.GetName(PInvoke.CHILDID_SELF).Should().Be("Annotated name");
            client.GetDescription(PInvoke.CHILDID_SELF).Should().NotBe("Annotated description");
            server.Calls.Select(c => c.Property).Should().OnlyContain(p => p == s_nameProperty);
        }
        finally
        {
            services.Services.ClearProps(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length);
        }
    }

    // Scenario: a server that reports it has no value for a registered property lets the window's own value through,
    // so the has-property flag returned through the callback is honored.
    [WinFormsFact]
    public void SetPropServer_ServerDeclinesProperty_ClientSeesOriginalValue()
    {
        using NativeTestWindow window = new("BUTTON", "Original");
        using AnnotationServices services = new();
        byte[] identity = services.ComposeHwndIdentity(window.Handle, ObjectIdClient, PInvoke.CHILDID_SELF);
        RecordingPropServer server = new();
        Guid[] properties = [s_nameProperty];

        services.Services.SetPropServer(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length, server, AnnoScope.ANNO_THIS);
        try
        {
            using StandardClient client = new(window.Handle);
            client.GetName(PInvoke.CHILDID_SELF).Should().Be("Original");
            server.Calls.Should().ContainSingle().Which.Property.Should().Be(s_nameProperty);
        }
        finally
        {
            services.Services.ClearProps(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length);
        }
    }

    // Scenario: a container-scoped server annotates the registered element and every child below it, and each
    // callback receives the identity of the element it is asked about rather than the registered container.
    [WinFormsFact]
    public void SetPropServer_ContainerScope_AnswersForElementAndChildren()
    {
        using NativeTestWindow listBox = new("LISTBOX", string.Empty);
        listBox.AddListBoxItem("First");
        listBox.AddListBoxItem("Second");
        using AnnotationServices services = new();
        HWND hwnd = listBox.Handle;
        byte[] container = services.ComposeHwndIdentity(hwnd, ObjectIdClient, PInvoke.CHILDID_SELF);
        byte[] secondChild = services.ComposeHwndIdentity(hwnd, ObjectIdClient, 2);
        RecordingPropServer server = new();
        server.Values[s_nameProperty] = "Annotated";
        Guid[] properties = [s_nameProperty];

        services.Services.SetPropServer(ref container[0], (uint)container.Length, ref properties[0], properties.Length, server, AnnoScope.ANNO_CONTAINER);
        try
        {
            using StandardClient client = new(hwnd);
            client.GetName(2).Should().Be("Annotated");
            server.Calls.Should().ContainSingle().Which.Identity.Should().Equal(secondChild);

            client.GetName(PInvoke.CHILDID_SELF).Should().Be("Annotated");
            server.Calls.Should().HaveCount(2);
            server.Calls[1].Identity.Should().Equal(container);
        }
        finally
        {
            services.Services.ClearProps(ref container[0], (uint)container.Length, ref properties[0], properties.Length);
        }

        using StandardClient cleared = new(hwnd);
        cleared.GetName(2).Should().Be("Second");
        cleared.GetName(PInvoke.CHILDID_SELF).Should().NotBe("Annotated");
        server.Calls.Should().HaveCount(2);
    }

    // Scenario: a this-scoped server on the container answers for the container only; its children keep their own
    // values and the server is never asked about them.
    [WinFormsFact]
    public void SetPropServer_ThisScope_DoesNotAnswerForChildren()
    {
        using NativeTestWindow listBox = new("LISTBOX", string.Empty);
        listBox.AddListBoxItem("First");
        listBox.AddListBoxItem("Second");
        using AnnotationServices services = new();
        HWND hwnd = listBox.Handle;
        byte[] container = services.ComposeHwndIdentity(hwnd, ObjectIdClient, PInvoke.CHILDID_SELF);
        RecordingPropServer server = new();
        server.Values[s_nameProperty] = "Annotated container";
        Guid[] properties = [s_nameProperty];

        services.Services.SetPropServer(ref container[0], (uint)container.Length, ref properties[0], properties.Length, server, AnnoScope.ANNO_THIS);
        try
        {
            using StandardClient client = new(hwnd);
            client.GetName(PInvoke.CHILDID_SELF).Should().Be("Annotated container");
            server.Calls.Should().ContainSingle().Which.Identity.Should().Equal(container);
            client.GetName(1).Should().Be("First");
            client.GetName(2).Should().Be("Second");
            server.Calls.Should().ContainSingle();
        }
        finally
        {
            services.Services.ClearProps(ref container[0], (uint)container.Length, ref properties[0], properties.Length);
        }
    }

    // Scenario: the registration keeps the callback object alive after the caller drops every managed reference to it,
    // and clearing the registration releases it so it can be collected and is never called again.
    [WinFormsFact]
    public void SetPropServer_RetainsCallbackUntilCleared()
    {
        using NativeTestWindow window = new("BUTTON", "Original");
        using AnnotationServices services = new();
        byte[] identity = services.ComposeHwndIdentity(window.Handle, ObjectIdClient, PInvoke.CHILDID_SELF);
        Guid[] properties = [s_nameProperty];
        CallCounter counter = new();

        WeakReference serverReference = Register(services.Services, identity, properties, counter);
        try
        {
            Collect();
            serverReference.IsAlive.Should().BeTrue();

            using (StandardClient client = new(window.Handle))
            {
                client.GetName(PInvoke.CHILDID_SELF).Should().Be("Retained");
            }

            counter.Count.Should().Be(1);
        }
        finally
        {
            services.Services.ClearProps(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length);
        }

        Collect();
        serverReference.IsAlive.Should().BeFalse();

        using (StandardClient client = new(window.Handle))
        {
            client.GetName(PInvoke.CHILDID_SELF).Should().Be("Original");
        }

        counter.Count.Should().Be(1);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Register(IAccPropServices services, byte[] identity, Guid[] properties, CallCounter counter)
        {
            RecordingPropServer server = new() { Counter = counter };
            server.Values[s_nameProperty] = "Retained";
            services.SetPropServer(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length, server, AnnoScope.ANNO_THIS);
            return new WeakReference(server);
        }

        static void Collect()
        {
            for (int i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }
    }

    // Scenario: registration rejects a missing callback and an empty or negative property count with E_INVALIDARG,
    // and none of the rejected calls makes the callback answer for the element.
    [WinFormsFact]
    public void SetPropServer_InvalidArguments_ThrowsArgumentException()
    {
        using NativeTestWindow window = new("BUTTON", "Original");
        using AnnotationServices services = new();
        byte[] identity = services.ComposeHwndIdentity(window.Handle, ObjectIdClient, PInvoke.CHILDID_SELF);
        RecordingPropServer server = new() { Values = { [s_nameProperty] = "Annotated name" } };
        Guid[] properties = [s_nameProperty];

        Action nullServer = () => services.Services.SetPropServer(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length, null!, AnnoScope.ANNO_THIS);
        Action noProperties = () => services.Services.SetPropServer(ref identity[0], (uint)identity.Length, ref properties[0], 0, server, AnnoScope.ANNO_THIS);
        Action negativeCount = () => services.Services.SetPropServer(ref identity[0], (uint)identity.Length, ref properties[0], -1, server, AnnoScope.ANNO_THIS);
        Action clear = () => services.Services.ClearProps(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length);

        try
        {
            nullServer.Should().Throw<ArgumentException>().Which.HResult.Should().Be(HRESULT.E_INVALIDARG);
            noProperties.Should().Throw<ArgumentException>().Which.HResult.Should().Be(HRESULT.E_INVALIDARG);
            negativeCount.Should().Throw<ArgumentException>().Which.HResult.Should().Be(HRESULT.E_INVALIDARG);

            using StandardClient client = new(window.Handle);
            client.GetName(PInvoke.CHILDID_SELF).Should().Be("Original");
            server.Calls.Should().BeEmpty();
        }
        finally
        {
            // If a rejected call was unexpectedly accepted, remove it so a later window reusing this handle is unaffected.
            _ = Record.Exception(clear);
        }
    }

    // Scenario: a client and callback server running in the multithreaded apartment register, query and clear an
    // annotation for a window created on that thread with the same results as in a single-threaded apartment.
    [Fact]
    public void SetPropServer_MultithreadedApartment_AnswersUntilCleared()
    {
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.MTA);
                using NativeTestWindow window = new("BUTTON", "Original");
                using AnnotationServices services = new();
                byte[] identity = services.ComposeHwndIdentity(window.Handle, ObjectIdClient, PInvoke.CHILDID_SELF);
                RecordingPropServer server = new() { Values = { [s_nameProperty] = "Annotated name" } };
                Guid[] properties = [s_nameProperty];

                services.Services.SetPropServer(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length, server, AnnoScope.ANNO_THIS);
                try
                {
                    using StandardClient client = new(window.Handle);
                    client.GetName(PInvoke.CHILDID_SELF).Should().Be("Annotated name");
                    server.Calls.Should().ContainSingle().Which.Identity.Should().Equal(identity);
                }
                finally
                {
                    services.Services.ClearProps(ref identity[0], (uint)identity.Length, ref properties[0], properties.Length);
                }

                using StandardClient cleared = new(window.Handle);
                cleared.GetName(PInvoke.CHILDID_SELF).Should().Be("Original");
                server.Calls.Should().ContainSingle();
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

    /// <summary>
    ///  Owns an instance of the accessibility property service coclass and releases it on the creating thread.
    /// </summary>
    private sealed class AnnotationServices : IDisposable
    {
        public IAccPropServices Services { get; } = new CAccPropServicesClass();

        /// <summary>
        ///  Composes the identity string for a window element through the native vtable, because the imported
        ///  wrapper declares the returned buffer as a by-value pointer and cannot return it.
        /// </summary>
        public byte[] ComposeHwndIdentity(HWND hwnd, uint idObject, uint idChild)
        {
            nint native = Marshal.GetComInterfaceForObject(Services, typeof(IAccPropServices));
            try
            {
                var compose = (delegate* unmanaged[Stdcall]<nint, HWND, uint, uint, byte**, uint*, HRESULT>)(*(void***)native)[ComposeHwndIdentityStringSlot];
                byte* identity;
                uint length;
                compose(native, hwnd, idObject, idChild, &identity, &length).ThrowOnFailure();
                try
                {
                    return new ReadOnlySpan<byte>(identity, (int)length).ToArray();
                }
                finally
                {
                    Marshal.FreeCoTaskMem((nint)identity);
                }
            }
            finally
            {
                Marshal.Release(native);
            }
        }

        public void Dispose() => Marshal.FinalReleaseComObject(Services);
    }

    /// <summary>
    ///  The client accessible object oleacc returns for a window, used as the native accessibility client.
    /// </summary>
    private readonly struct StandardClient : IDisposable
    {
        private readonly UIA.IAccessible* _accessible;

        public StandardClient(HWND hwnd)
        {
            UIA.IAccessible* accessible;
            AccessibleObjectFromWindow(hwnd, ObjectIdClient, IID.Get<UIA.IAccessible>(), (void**)&accessible).ThrowOnFailure();
            _accessible = accessible;
        }

        public string? GetName(uint child)
        {
            using BSTR value = default;
            _accessible->get_accName((VARIANT)(int)child, &value).ThrowOnFailure();
            return value.IsNull ? null : value.ToString();
        }

        public string? GetDescription(uint child)
        {
            using BSTR value = default;
            _accessible->get_accDescription((VARIANT)(int)child, &value).ThrowOnFailure();
            return value.IsNull ? null : value.ToString();
        }

        public string? GetValue(uint child)
        {
            using BSTR value = default;
            HRESULT hr = _accessible->get_accValue((VARIANT)(int)child, &value);
            return hr.Succeeded && !value.IsNull ? value.ToString() : null;
        }

        public void Dispose() => _accessible->Release();

        // Annotations are applied by oleacc to objects it hands out to clients, so the client must go through it.
        [DllImport("oleacc.dll", ExactSpelling = true)]
        private static extern HRESULT AccessibleObjectFromWindow(HWND hwnd, uint dwId, Guid* riid, void** ppvObject);
    }

    /// <summary>
    ///  A hidden top-level window of a system class. Its client accessible object is the oleacc proxy, which applies
    ///  dynamic annotations, unlike a WinForms control that answers object requests with its own accessible object.
    /// </summary>
    private readonly struct NativeTestWindow : IDisposable
    {
        private const uint WS_POPUP = 0x80000000;
        private const uint LB_ADDSTRING = 0x0180;

        public NativeTestWindow(string className, string text)
        {
            Handle = CreateWindowExW(0, className, text, WS_POPUP, 0, 0, 100, 100, HWND.Null, 0, 0, 0);
            Handle.IsNull.Should().BeFalse();
        }

        public HWND Handle { get; }

        public void AddListBoxItem(string text) => ((int)SendMessageW(Handle, LB_ADDSTRING, 0, text)).Should().BeGreaterThanOrEqualTo(0);

        public void Dispose() => DestroyWindow(Handle);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern HWND CreateWindowExW(uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle, int x, int y, int nWidth, int nHeight, HWND hWndParent, nint hMenu, nint hInstance, nint lpParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern nint SendMessageW(HWND hWnd, uint msg, nint wParam, string lParam);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern BOOL DestroyWindow(HWND hWnd);
    }

    private sealed class CallCounter
    {
        public int Count;
    }

    /// <summary>
    ///  A managed annotation callback that records each request and answers from <see cref="Values"/>.
    /// </summary>
    private sealed class RecordingPropServer : IAccPropServer
    {
        public Dictionary<Guid, object> Values { get; } = [];

        public List<(byte[] Identity, Guid Property)> Calls { get; } = [];

        public CallCounter? Counter { get; init; }

        public void GetPropValue(ref byte pIDString, uint dwIDStringLen, Guid idProp, out object? pvarValue, out int pfHasProp)
        {
            Calls.Add((MemoryMarshal.CreateReadOnlySpan(ref pIDString, (int)dwIDStringLen).ToArray(), idProp));
            if (Counter is not null)
            {
                Counter.Count++;
            }

            pfHasProp = Values.TryGetValue(idProp, out object? value) ? 1 : 0;
            pvarValue = value;
        }
    }
}
