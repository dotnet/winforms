// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.InteropServices;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using IAccessible = Accessibility.IAccessible;

namespace System.Windows.Forms.Tests.AccessibleObjects;

// These tests cover the IAccessible definition imported from the oleacc type library into Accessibility.dll.
// The interface is a pure COM interop wrapper: its identity, dispatch IDs, vtable order and marshaling
// metadata must match the native contract that MSAA clients and servers rely on.
public unsafe class IAccessibleInteropTests
{
    private const int FirstIAccessibleSlot = 7;

    // Scenario: the wrapper assembly and the interface keep the type library and interface identity that COM
    // clients use to find them. A changed GUID or interface kind would break QueryInterface and IDispatch callers.
    [Fact]
    public void IAccessible_TypeIdentity_MatchesOleaccTypeLibrary()
    {
        Type type = typeof(IAccessible);
        Assembly assembly = type.Assembly;

        assembly.GetName().Name.Should().Be("Accessibility");
        assembly.GetName().Version.Should().Be(new Version(4, 0, 0, 0));
        assembly.GetCustomAttribute<GuidAttribute>()!.Value.Should().Be("1EA4DBF0-3C3B-11CF-810C-00AA00389B71");
        assembly.GetCustomAttribute<ImportedFromTypeLibAttribute>()!.Value.Should().Be("Accessibility");
        TypeLibVersionAttribute typeLibVersion = assembly.GetCustomAttribute<TypeLibVersionAttribute>()!;
        (typeLibVersion.MajorVersion, typeLibVersion.MinorVersion).Should().Be((1, 1));

        type.FullName.Should().Be("Accessibility.IAccessible");
        type.IsInterface.Should().BeTrue();
        type.IsPublic.Should().BeTrue();
        type.IsImport.Should().BeTrue();
        type.GetInterfaces().Should().BeEmpty();
        type.GUID.Should().Be(new Guid("618736E0-3C3D-11CF-810C-00AA00389B71"));
        type.GetCustomAttribute<GuidAttribute>()!.Value.Should().Be("618736E0-3C3D-11CF-810C-00AA00389B71");

        // No InterfaceTypeAttribute means the runtime treats the interface as dual, so IAccessible members start
        // after the IUnknown and IDispatch slots.
        type.GetCustomAttribute<InterfaceTypeAttribute>().Should().BeNull();
        Marshal.GetStartComSlot(type).Should().Be(FirstIAccessibleSlot);
        Marshal.GetEndComSlot(type).Should().Be(FirstIAccessibleSlot + 20);
        type.GetCustomAttribute<TypeLibTypeAttribute>()!.Value.Should().Be(
            TypeLibTypeFlags.FHidden | TypeLibTypeFlags.FDual | TypeLibTypeFlags.FDispatchable);
    }

    // Scenario: the wrapper only describes the COM contract. It must not ship a managed IAccessible implementation
    // that could be mistaken for an accessibility provider.
    [Fact]
    public void IAccessible_WrapperAssembly_ContainsNoManagedImplementation()
    {
        Type[] implementations = typeof(IAccessible).Assembly.GetTypes()
            .Where(t => !t.IsInterface && typeof(IAccessible).IsAssignableFrom(t))
            .ToArray();

        implementations.Should().BeEmpty();
    }

    private static readonly (string Name, int DispId, Type ReturnType, UnmanagedType? ReturnMarshal, string Parameters)[] s_methods =
    [
        ("get_accParent", -5000, typeof(object), UnmanagedType.IDispatch, ""),
        ("get_accChildCount", -5001, typeof(int), null, ""),
        ("get_accChild", -5002, typeof(object), UnmanagedType.IDispatch, "in Object varChild:Struct"),
        ("get_accName", -5003, typeof(string), UnmanagedType.BStr, "in,opt Object varChild:Struct"),
        ("get_accValue", -5004, typeof(string), UnmanagedType.BStr, "in,opt Object varChild:Struct"),
        ("get_accDescription", -5005, typeof(string), UnmanagedType.BStr, "in,opt Object varChild:Struct"),
        ("get_accRole", -5006, typeof(object), UnmanagedType.Struct, "in,opt Object varChild:Struct"),
        ("get_accState", -5007, typeof(object), UnmanagedType.Struct, "in,opt Object varChild:Struct"),
        ("get_accHelp", -5008, typeof(string), UnmanagedType.BStr, "in,opt Object varChild:Struct"),
        ("get_accHelpTopic", -5009, typeof(int), null, "out String& pszHelpFile:BStr; in,opt Object varChild:Struct"),
        ("get_accKeyboardShortcut", -5010, typeof(string), UnmanagedType.BStr, "in,opt Object varChild:Struct"),
        ("get_accFocus", -5011, typeof(object), UnmanagedType.Struct, ""),
        ("get_accSelection", -5012, typeof(object), UnmanagedType.Struct, ""),
        ("get_accDefaultAction", -5013, typeof(string), UnmanagedType.BStr, "in,opt Object varChild:Struct"),
        ("accSelect", -5014, typeof(void), null, "in Int32 flagsSelect; in,opt Object varChild:Struct"),
        ("accLocation", -5015, typeof(void), null, "out Int32& pxLeft; out Int32& pyTop; out Int32& pcxWidth; out Int32& pcyHeight; in,opt Object varChild:Struct"),
        ("accNavigate", -5016, typeof(object), UnmanagedType.Struct, "in Int32 navDir; in,opt Object varStart:Struct"),
        ("accHitTest", -5017, typeof(object), UnmanagedType.Struct, "in Int32 xLeft; in Int32 yTop"),
        ("accDoDefaultAction", -5018, typeof(void), null, "in,opt Object varChild:Struct"),
        ("set_accName", -5003, typeof(void), null, "in,opt Object varChild:Struct; in String pszName:BStr"),
        ("set_accValue", -5004, typeof(void), null, "in,opt Object varChild:Struct; in String pszValue:BStr"),
    ];

    public static TheoryData<string, int, Type, UnmanagedType?, string> Methods
    {
        get
        {
            TheoryData<string, int, Type, UnmanagedType?, string> data = [];
            foreach (var (name, dispId, returnType, returnMarshal, parameters) in s_methods)
            {
                data.Add(name, dispId, returnType, returnMarshal, parameters);
            }

            return data;
        }
    }

    // Scenario: every IAccessible method keeps its MSAA dispatch ID, HRESULT-translating signature, optional VARIANT
    // child arguments and BSTR, VARIANT or IDispatch marshaling.
    [Theory]
    [MemberData(nameof(Methods))]
    public void IAccessible_Method_HasExpectedComMetadata(
        string name,
        int dispId,
        Type returnType,
        UnmanagedType? returnMarshal,
        string parameters)
    {
        MethodInfo method = typeof(IAccessible).GetMethod(name, BindingFlags.Public | BindingFlags.Instance)!;
        method.Should().NotBeNull();

        method.GetCustomAttribute<DispIdAttribute>()!.Value.Should().Be(dispId);
        method.GetCustomAttribute<TypeLibFuncAttribute>()!.Value.Should().Be(TypeLibFuncFlags.FHidden);
        method.IsSpecialName.Should().Be(name.StartsWith("get_", StringComparison.Ordinal) || name.StartsWith("set_", StringComparison.Ordinal));
        method.GetMethodImplementationFlags().Should().Be(MethodImplAttributes.Runtime | MethodImplAttributes.InternalCall);

        method.ReturnType.Should().Be(returnType);
        UnmanagedType? actualReturnMarshal = method.ReturnParameter.GetCustomAttribute<MarshalAsAttribute>()?.Value;
        actualReturnMarshal.Should().Be(returnMarshal);

        string.Join("; ", method.GetParameters().Select(Describe)).Should().Be(parameters);

        foreach (ParameterInfo parameter in method.GetParameters().Where(p => p.IsOptional))
        {
            // Type library optional parameters carry no managed default; COM supplies the missing argument.
            parameter.HasDefaultValue.Should().BeFalse();
        }
    }

    // Scenario: the interface exposes exactly the MSAA members in declaration order, with no extra or missing
    // methods. The runtime assigns vtable slots in this order, starting after the IDispatch slots.
    [Fact]
    public void IAccessible_Methods_AreExactlyTheMsaaMembersInVtableOrder()
    {
        string[] expected = s_methods.Select(m => m.Name).ToArray();

        typeof(IAccessible).GetMethods()
            .OrderBy(m => m.MetadataToken)
            .Select(m => m.Name)
            .Should().Equal(expected);
    }

    // Scenario: the indexed properties keep the dispatch IDs and accessors that late-bound callers use to read and
    // write MSAA properties.
    [Fact]
    public void IAccessible_Properties_HaveExpectedDispIdsAndAccessors()
    {
        string[] actual = typeof(IAccessible).GetProperties()
            .OrderBy(p => p.MetadataToken)
            .Select(p =>
                $"{p.Name}({string.Join(",", p.GetIndexParameters().Select(i => i.ParameterType.Name))}) "
                + $"{p.PropertyType.Name} @{p.GetCustomAttribute<DispIdAttribute>()!.Value}"
                + $"{(p.GetMethod is { } getter ? $" get={getter.Name}" : "")}"
                + $"{(p.SetMethod is { } setter ? $" set={setter.Name}" : "")}")
            .ToArray();

        actual.Should().Equal(
            "accParent() Object @-5000 get=get_accParent",
            "accChildCount() Int32 @-5001 get=get_accChildCount",
            "accChild(Object) Object @-5002 get=get_accChild",
            "accName(Object) String @-5003 get=get_accName set=set_accName",
            "accValue(Object) String @-5004 get=get_accValue set=set_accValue",
            "accDescription(Object) String @-5005 get=get_accDescription",
            "accRole(Object) Object @-5006 get=get_accRole",
            "accState(Object) Object @-5007 get=get_accState",
            "accHelp(Object) String @-5008 get=get_accHelp",
            "accHelpTopic(String&,Object) Int32 @-5009 get=get_accHelpTopic",
            "accKeyboardShortcut(Object) String @-5010 get=get_accKeyboardShortcut",
            "accFocus() Object @-5011 get=get_accFocus",
            "accSelection() Object @-5012 get=get_accSelection",
            "accDefaultAction(Object) String @-5013 get=get_accDefaultAction");
    }

    // Scenario: a native MSAA client calling a managed IAccessible through its COM vtable receives the dual
    // interface, the declared dispatch IDs, and correctly marshaled VARIANT, BSTR, IDispatch and HRESULT values.
    [Fact]
    public void IAccessible_ComCallableWrapper_MarshalsThroughNativeVtable()
    {
        RecordingAccessible parent = new();
        RecordingAccessible accessible = new() { Parent = parent };

        // Check the vtable layout before calling raw slots, so a metadata change fails an assertion instead of
        // passing mismatched arguments to the wrong method.
        typeof(IAccessible).GetCustomAttribute<InterfaceTypeAttribute>().Should().BeNull();
        foreach ((string calledMethod, int slot) in ((string, int)[])
            [
                ("get_accParent", 7), ("get_accChildCount", 8), ("get_accName", 10), ("get_accValue", 11),
                ("get_accRole", 13), ("get_accHelpTopic", 16), ("get_accFocus", 18), ("get_accSelection", 19),
                ("set_accName", 26)
            ])
        {
            AssertMethodAbi(calledMethod, slot);
        }

        nint pointer = Marshal.GetComInterfaceForObject(accessible, typeof(IAccessible));
        try
        {
            void** vtable = *(void***)pointer;

            // The IAccessible pointer is also an IDispatch pointer, and late-bound names resolve to MSAA DISPIDs.
            Guid iid = typeof(IAccessible).GUID;
            Marshal.QueryInterface(pointer, in iid, out nint queried).Should().Be(0);
            Marshal.Release(queried);
            IDispatch* dispatch = (IDispatch*)pointer;
            int nameDispId;
            fixed (char* name = "accName")
            {
                PWSTR names = name;
                dispatch->GetIDsOfNames(IID.NULL(), &names, 1, 0, &nameDispId).Should().Be(HRESULT.S_OK);
            }

            nameDispId.Should().Be(-5003);

            // VARIANT child in, BSTR out.
            BSTR childName = default;
            HRESULT nameResult = ((delegate* unmanaged[Stdcall]<nint, VARIANT, BSTR*, HRESULT>)vtable[10])(pointer, (VARIANT)3, &childName);
            string? childNameText = childName.ToStringAndFree();
            nameResult.Should().Be(HRESULT.S_OK);
            childNameText.Should().Be("Name 3");
            accessible.LastChild.Should().Be(3);

            // Plain [retval] long out.
            int childCount;
            ((delegate* unmanaged[Stdcall]<nint, int*, HRESULT>)vtable[8])(pointer, &childCount).Should().Be(HRESULT.S_OK);
            childCount.Should().Be(4);

            // VARIANT out without a child argument: an integer child ID and a null object (VT_EMPTY).
            VARIANT focus = default;
            // Start from a non-empty sentinel so the assertion proves the server wrote VT_EMPTY.
            VARIANT selection = (VARIANT)(-1);
            try
            {
                ((delegate* unmanaged[Stdcall]<nint, VARIANT*, HRESULT>)vtable[18])(pointer, &focus).Should().Be(HRESULT.S_OK);
                focus.vt.Should().Be(VARENUM.VT_I4);
                ((int)focus).Should().Be(5);

                ((delegate* unmanaged[Stdcall]<nint, VARIANT*, HRESULT>)vtable[19])(pointer, &selection).Should().Be(HRESULT.S_OK);
                selection.vt.Should().Be(VARENUM.VT_EMPTY);
            }
            finally
            {
                focus.Clear();
                selection.Clear();
            }

            // VARIANT child in, VARIANT out.
            VARIANT role = default;
            try
            {
                ((delegate* unmanaged[Stdcall]<nint, VARIANT, VARIANT*, HRESULT>)vtable[13])(pointer, (VARIANT)0, &role)
                    .Should().Be(HRESULT.S_OK);
                role.vt.Should().Be(VARENUM.VT_I4);
                ((int)role).Should().Be((int)AccessibleRole.PushButton);
                accessible.LastChild.Should().Be(0);
            }
            finally
            {
                role.Clear();
            }

            // IDispatch out: the native client receives a usable IDispatch pointer for the parent's COM wrapper.
            nint parentDispatch = 0;
            nint expectedParentDispatch = Marshal.GetIDispatchForObject(parent);
            try
            {
                ((delegate* unmanaged[Stdcall]<nint, nint*, HRESULT>)vtable[7])(pointer, &parentDispatch)
                    .Should().Be(HRESULT.S_OK);

                // The returned pointer must be the parent's IDispatch interface itself, not another interface such
                // as IUnknown, before it is safe to call IDispatch methods through it.
                parentDispatch.Should().Be(expectedParentDispatch);

                int roleDispId;
                fixed (char* name = "accRole")
                {
                    PWSTR names = name;
                    ((IDispatch*)parentDispatch)->GetIDsOfNames(IID.NULL(), &names, 1, 0, &roleDispId).Should().Be(HRESULT.S_OK);
                }

                roleDispId.Should().Be(-5006);
                Marshal.GetObjectForIUnknown(parentDispatch).Should().BeSameAs(parent);
            }
            finally
            {
                if (parentDispatch != 0)
                {
                    Marshal.Release(parentDispatch);
                }

                Marshal.Release(expectedParentDispatch);
            }

            // Out BSTR parameter followed by the [retval] help context.
            BSTR helpFile = default;
            int helpContext;
            HRESULT helpResult = ((delegate* unmanaged[Stdcall]<nint, BSTR*, VARIANT, int*, HRESULT>)vtable[16])(pointer, &helpFile, (VARIANT)1, &helpContext);
            string? helpFileText = helpFile.ToStringAndFree();
            helpResult.Should().Be(HRESULT.S_OK);
            helpFileText.Should().Be("help.chm");
            helpContext.Should().Be(42);
            accessible.LastChild.Should().Be(1);

            // VARIANT child and BSTR value in.
            using (BSTR newName = new("Renamed"))
            {
                ((delegate* unmanaged[Stdcall]<nint, VARIANT, BSTR, HRESULT>)vtable[26])(pointer, (VARIANT)2, newName)
                    .Should().Be(HRESULT.S_OK);
            }

            accessible.LastChild.Should().Be(2);
            accessible.LastSetName.Should().Be("Renamed");

            // A managed exception becomes its HRESULT (E_INVALIDARG for ArgumentException) for the native client.
            BSTR value = default;
            HRESULT valueResult = ((delegate* unmanaged[Stdcall]<nint, VARIANT, BSTR*, HRESULT>)vtable[11])(pointer, (VARIANT)99, &value);
            value.Dispose();
            valueResult.Should().Be(HRESULT.E_INVALIDARG);
            accessible.LastChild.Should().Be(99);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    private static void AssertMethodAbi(string name, int slot)
    {
        MethodInfo[] declared = [.. typeof(IAccessible).GetMethods().OrderBy(m => m.MetadataToken)];
        MethodInfo method = declared.Single(m => m.Name == name);
        var expected = s_methods.Single(m => m.Name == name);

        // Interop vtable slots follow metadata declaration order after the IUnknown and IDispatch slots.
        (Array.IndexOf(declared, method) + FirstIAccessibleSlot).Should().Be(slot);

        // Without PreserveSig the native signature returns an HRESULT and writes the managed result to [retval].
        method.GetMethodImplementationFlags().Should().Be(MethodImplAttributes.Runtime | MethodImplAttributes.InternalCall);
        method.ReturnType.Should().Be(expected.ReturnType);
        UnmanagedType? returnMarshal = method.ReturnParameter.GetCustomAttribute<MarshalAsAttribute>()?.Value;
        returnMarshal.Should().Be(expected.ReturnMarshal);
        string.Join("; ", method.GetParameters().Select(Describe)).Should().Be(expected.Parameters);
    }

    private static string Describe(ParameterInfo parameter)
    {
        List<string> flags = [];
        if (parameter.IsIn)
        {
            flags.Add("in");
        }

        if (parameter.IsOut)
        {
            flags.Add("out");
        }

        if (parameter.IsOptional)
        {
            flags.Add("opt");
        }

        string direction = string.Join(",", flags);
        string description = $"{direction} {parameter.ParameterType.Name} {parameter.Name}";
        MarshalAsAttribute? marshalAs = parameter.GetCustomAttribute<MarshalAsAttribute>();
        return marshalAs is null ? description : $"{description}:{marshalAs.Value}";
    }

    // COM-visible so that the runtime can hand out IDispatch for the parent, as MSAA requires.
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class RecordingAccessible : IAccessible
    {
        public object? Parent { get; init; }
        public object? LastChild { get; private set; }
        public string? LastSetName { get; private set; }

        public object? accParent => Parent;
        public int accChildCount => 4;
        public object? accFocus => 5;
        public object? accSelection => null;

        public object? get_accChild(object varChild) => null;

        public string get_accName(object varChild)
        {
            LastChild = varChild;
            return $"Name {varChild}";
        }

        public void set_accName(object varChild, string pszName)
        {
            LastChild = varChild;
            LastSetName = pszName;
        }

        public string get_accValue(object varChild)
        {
            LastChild = varChild;
            throw new ArgumentException("Invalid child.", nameof(varChild));
        }

        public void set_accValue(object varChild, string pszValue) { }
        public string? get_accDescription(object varChild) => null;

        public object get_accRole(object varChild)
        {
            LastChild = varChild;
            return (int)AccessibleRole.PushButton;
        }

        public object get_accState(object varChild) => 0;
        public string? get_accHelp(object varChild) => null;

        public int get_accHelpTopic(out string pszHelpFile, object varChild)
        {
            LastChild = varChild;
            pszHelpFile = "help.chm";
            return 42;
        }

        public string? get_accKeyboardShortcut(object varChild) => null;
        public string? get_accDefaultAction(object varChild) => null;
        public void accSelect(int flagsSelect, object varChild) { }

        public void accLocation(out int pxLeft, out int pyTop, out int pcxWidth, out int pcyHeight, object varChild)
            => pxLeft = pyTop = pcxWidth = pcyHeight = 0;

        public object? accNavigate(int navDir, object varStart) => null;
        public object? accHitTest(int xLeft, int yTop) => null;
        public void accDoDefaultAction(object varChild) { }
    }
}
