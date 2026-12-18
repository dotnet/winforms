// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.InteropServices;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using ManagedAccessible = Accessibility.IAccessible;
using NativeAccessible = Windows.Win32.UI.Accessibility.IAccessible;
using NativeAccessibleDispatch = Windows.Win32.UI.Accessibility.AccessibleDispatch;

namespace System.Windows.Forms.Tests.AccessibleObjects;

public unsafe class AccessibleNameValueInteropTests
{
    public static TheoryData<string> TextValues =>
    [
        string.Empty,
        "Plain name",
        "Caf\u00e9 \u00dcbersicht \u00f1",
        "\u540d\u524d \u0417\u043d\u0430\u0447\u0435\u043d\u0438\u0435 \u0627\u0644\u0627\u0633\u0645",
        "Clef \U0001D11E and emoji \U0001F600",
        "Before\0after",
        "  padded\t\r\n"
    ];

    [WinFormsTheory]
    [MemberData(nameof(TextValues))]
    public void ManagedClient_GetNameAndValue_ReturnsNativeStringsExactly(string text)
    {
        // A screen reader host using the interop interface must see the server's exact BSTR text, including
        // non-BMP characters and embedded nulls, for both the name and the value.
        using NativeNameValueServer server = new() { Name = text, Value = text + "|value" };
        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            client.get_accName(0).Should().Be(text);
            client.get_accValue(0).Should().Be(text + "|value");
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(TextValues))]
    public void ManagedClient_SetNameAndValue_DeliversExactNativeStrings(string text)
    {
        // Setting the name or value through the interop interface must hand the server a BSTR whose length and
        // characters match the caller's string exactly.
        using NativeNameValueServer server = new();
        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            client.set_accName(0, text);
            server.LastPut.Should().Be(text);
            server.LastPutMember.Should().Be("put_accName");
            server.LastPutWasNull.Should().BeFalse();

            client.set_accValue(0, text + "|value");
            server.LastPut.Should().Be(text + "|value");
            server.LastPutMember.Should().Be("put_accValue");
            server.LastPutWasNull.Should().BeFalse();
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }
    }

    [WinFormsFact]
    public void ManagedClient_NullAndEmptyStrings_PreserveDistinction()
    {
        // For both the name and the value, a null BSTR from the server is reported as null while an empty BSTR is
        // reported as an empty string; in the other direction, null and empty managed strings reach the server as
        // null and empty BSTRs.
        using NativeNameValueServer server = new() { Name = null, Value = null };
        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            client.get_accName(0).Should().BeNull();
            client.get_accValue(0).Should().BeNull();

            server.Name = string.Empty;
            server.Value = string.Empty;
            client.get_accName(0).Should().NotBeNull().And.BeEmpty();
            client.get_accValue(0).Should().NotBeNull().And.BeEmpty();

            client.set_accName(0, null);
            server.LastPutWasNull.Should().BeTrue();
            server.LastPut.Should().BeNull();
            server.LastPutMember.Should().Be("put_accName");

            client.set_accValue(0, null);
            server.LastPutWasNull.Should().BeTrue();
            server.LastPut.Should().BeNull();
            server.LastPutMember.Should().Be("put_accValue");

            client.set_accName(0, string.Empty);
            server.LastPutWasNull.Should().BeFalse();
            server.LastPut.Should().NotBeNull().And.BeEmpty();
            server.LastPutMember.Should().Be("put_accName");

            client.set_accValue(0, string.Empty);
            server.LastPutWasNull.Should().BeFalse();
            server.LastPut.Should().NotBeNull().And.BeEmpty();
            server.LastPutMember.Should().Be("put_accValue");

            server.CallCount.Should().Be(8);
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }
    }

    [WinFormsFact]
    public void ManagedClient_SuccessWithoutValue_ReturnsNullWithoutThrowing()
    {
        // Servers report "no name" or "no value" with S_FALSE and a null BSTR; that is a success code, so the
        // interop interface must return null rather than throw.
        using NativeNameValueServer server = new() { Name = null, Value = null, GetResult = HRESULT.S_FALSE };
        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            client.get_accName(0).Should().BeNull();
            client.get_accValue(0).Should().BeNull();
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }
    }

    public static TheoryData<bool, int> ChildIdentifiers => new()
    {
        { false, 0 },
        { false, 3 },
        { false, int.MaxValue },
        { false, -1 },
        { true, HRESULT.DISP_E_PARAMNOTFOUND }
    };

    [WinFormsTheory]
    [MemberData(nameof(ChildIdentifiers))]
    public void ManagedClient_ChildIdentifier_ReachesServerForEveryNameAndValueCall(bool omitted, int expectedValue)
    {
        // Each name/value accessor forwards the caller's child identifier as a VARIANT. Integers arrive as VT_I4
        // and leaving out the optional argument entirely sends VT_ERROR/DISP_E_PARAMNOTFOUND.
        VARENUM expectedType = omitted ? VARENUM.VT_ERROR : VARENUM.VT_I4;
        using NativeNameValueServer server = new() { Name = "name", Value = "value" };
        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            (omitted ? client.get_accName() : client.get_accName(expectedValue)).Should().Be("name");
            server.AssertLastChild(expectedType, expectedValue);

            (omitted ? client.get_accValue() : client.get_accValue(expectedValue)).Should().Be("value");
            server.AssertLastChild(expectedType, expectedValue);

            if (omitted)
            {
                client.set_accName(pszName: "new name");
            }
            else
            {
                client.set_accName(expectedValue, "new name");
            }

            server.AssertLastChild(expectedType, expectedValue);
            server.LastPut.Should().Be("new name");
            server.LastPutMember.Should().Be("put_accName");

            if (omitted)
            {
                client.set_accValue(pszValue: "new value");
            }
            else
            {
                client.set_accValue(expectedValue, "new value");
            }

            server.AssertLastChild(expectedType, expectedValue);
            server.LastPut.Should().Be("new value");
            server.LastPutMember.Should().Be("put_accValue");

            server.CallCount.Should().Be(4);
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }
    }

    public static TheoryData<int, Type> FailureResults => new()
    {
        { HRESULT.E_NOTIMPL, typeof(NotImplementedException) },
        { HRESULT.E_INVALIDARG, typeof(ArgumentException) },
        { HRESULT.DISP_E_MEMBERNOTFOUND, typeof(COMException) },
        { HRESULT.E_FAIL, typeof(COMException) }
    };

    [WinFormsTheory]
    [MemberData(nameof(FailureResults))]
    public void ManagedClient_ServerFailure_ThrowsMappedExceptionWithHResult(int result, Type exceptionType)
    {
        // Unsupported setters and invalid children are reported by the server as failure HRESULTs. The interop
        // interface must surface each as the runtime's standard exception carrying that exact HRESULT.
        using NativeNameValueServer server = new()
        {
            Name = "unused",
            Value = "unused",
            GetResult = (HRESULT)result,
            PutResult = (HRESULT)result
        };

        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            AssertThrows(() => client.get_accName(0));
            AssertThrows(() => client.get_accValue(0));
            AssertThrows(() => client.set_accName(0, "name"));
            server.LastPutMember.Should().Be("put_accName");
            AssertThrows(() => client.set_accValue(0, "value"));
            server.LastPutMember.Should().Be("put_accValue");
            server.CallCount.Should().Be(4);
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }

        void AssertThrows(Action action)
        {
            Exception exception = Assert.ThrowsAny<Exception>(action);
            exception.Should().BeOfType(exceptionType);
            exception.HResult.Should().Be(result);
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(TextValues))]
    public void NativeClient_GetNameAndValue_ReturnsManagedStringsExactly(string text)
    {
        // A native client calling a managed server through the interop interface must receive a BSTR holding the
        // managed string exactly, with the length prefix covering embedded nulls and surrogate pairs.
        ManagedNameValueServer server = new() { Name = text, Value = text + "|value" };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);

        using BSTR name = default;
        client.Value->get_accName((VARIANT)0, &name).Should().Be(HRESULT.S_OK);
        name.IsNull.Should().BeFalse();
        name.Length.Should().Be(text.Length);
        name.ToString().Should().Be(text);

        using BSTR value = default;
        client.Value->get_accValue((VARIANT)0, &value).Should().Be(HRESULT.S_OK);
        value.ToString().Should().Be(text + "|value");
    }

    [WinFormsTheory]
    [MemberData(nameof(TextValues))]
    public void NativeClient_SetNameAndValue_DeliversExactManagedStrings(string text)
    {
        // BSTRs passed by a native client to the managed setters must arrive as managed strings with identical
        // length and characters.
        ManagedNameValueServer server = new();
        using ComScope<NativeAccessible> client = CreateNativeClient(server);

        using BSTR name = new(text);
        client.Value->put_accName((VARIANT)0, name).Should().Be(HRESULT.S_OK);
        server.Name.Should().Be(text);

        using BSTR value = new(text + "|value");
        client.Value->put_accValue((VARIANT)0, value).Should().Be(HRESULT.S_OK);
        server.Value.Should().Be(text + "|value");
    }

    [WinFormsFact]
    public void NativeClient_NullAndEmptyStrings_PreserveDistinction()
    {
        // For both the name and the value, a managed null is returned to native callers as a null BSTR and an
        // empty string as an empty, non-null BSTR; null and empty BSTRs passed to the setters arrive as a managed
        // null and an empty string respectively.
        ManagedNameValueServer server = new() { Name = null, Value = null };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);

        using BSTR nullName = default;
        client.Value->get_accName((VARIANT)0, &nullName).Should().Be(HRESULT.S_OK);
        nullName.IsNull.Should().BeTrue();

        using BSTR nullValue = default;
        client.Value->get_accValue((VARIANT)0, &nullValue).Should().Be(HRESULT.S_OK);
        nullValue.IsNull.Should().BeTrue();

        server.Name = string.Empty;
        server.Value = string.Empty;

        using BSTR emptyName = default;
        client.Value->get_accName((VARIANT)0, &emptyName).Should().Be(HRESULT.S_OK);
        emptyName.IsNull.Should().BeFalse();
        emptyName.Length.Should().Be(0);

        using BSTR emptyValue = default;
        client.Value->get_accValue((VARIANT)0, &emptyValue).Should().Be(HRESULT.S_OK);
        emptyValue.IsNull.Should().BeFalse();
        emptyValue.Length.Should().Be(0);

        server.Name = "set";
        server.Value = "set";
        client.Value->put_accName((VARIANT)0, default).Should().Be(HRESULT.S_OK);
        server.Name.Should().BeNull();
        client.Value->put_accValue((VARIANT)0, default).Should().Be(HRESULT.S_OK);
        server.Value.Should().BeNull();

        using BSTR empty = new(string.Empty);
        empty.IsNull.Should().BeFalse();
        client.Value->put_accName((VARIANT)0, empty).Should().Be(HRESULT.S_OK);
        server.Name.Should().NotBeNull().And.BeEmpty();
        client.Value->put_accValue((VARIANT)0, empty).Should().Be(HRESULT.S_OK);
        server.Value.Should().NotBeNull().And.BeEmpty();

        server.CallCount.Should().Be(8);
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-1)]
    public void NativeClient_ChildIdentifier_ReachesManagedServerAsInteger(int childId)
    {
        // VT_I4 child identifiers from a native client must arrive at every managed name/value member as the same
        // boxed integer.
        ManagedNameValueServer server = new() { Name = "name", Value = "value" };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);

        using BSTR name = default;
        client.Value->get_accName((VARIANT)childId, &name).Should().Be(HRESULT.S_OK);
        server.LastChild.Should().Be(childId);

        using BSTR value = default;
        client.Value->get_accValue((VARIANT)childId, &value).Should().Be(HRESULT.S_OK);
        server.LastChild.Should().Be(childId);

        using BSTR newName = new("new name");
        client.Value->put_accName((VARIANT)childId, newName).Should().Be(HRESULT.S_OK);
        server.LastChild.Should().Be(childId);

        using BSTR newValue = new("new value");
        client.Value->put_accValue((VARIANT)childId, newValue).Should().Be(HRESULT.S_OK);
        server.LastChild.Should().Be(childId);

        server.CallCount.Should().Be(4);
    }

    [WinFormsFact]
    public void NativeClient_OmittedChildIdentifier_ReachesManagedServer()
    {
        // MSAA clients omit the optional child by passing VT_ERROR/DISP_E_PARAMNOTFOUND; every managed
        // name/value member must still be invoked and receive the runtime's representation of that VARIANT.
        ManagedNameValueServer server = new() { Name = "name", Value = "value" };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);
        VARIANT omitted = new() { vt = VARENUM.VT_ERROR };
        omitted.data.scode = HRESULT.DISP_E_PARAMNOTFOUND;

        using BSTR name = default;
        client.Value->get_accName(omitted, &name).Should().Be(HRESULT.S_OK);
        name.ToString().Should().Be("name");
        server.LastChild.Should().BeSameAs(Missing.Value);

        using BSTR value = default;
        client.Value->get_accValue(omitted, &value).Should().Be(HRESULT.S_OK);
        value.ToString().Should().Be("value");
        server.LastChild.Should().BeSameAs(Missing.Value);

        using BSTR newName = new("new name");
        client.Value->put_accName(omitted, newName).Should().Be(HRESULT.S_OK);
        server.LastChild.Should().BeSameAs(Missing.Value);
        server.Name.Should().Be("new name");

        using BSTR newValue = new("new value");
        client.Value->put_accValue(omitted, newValue).Should().Be(HRESULT.S_OK);
        server.LastChild.Should().BeSameAs(Missing.Value);
        server.Value.Should().Be("new value");

        server.CallCount.Should().Be(4);
    }

    public static TheoryData<string, int> ManagedFailures => new()
    {
        { nameof(NotImplementedException), HRESULT.E_NOTIMPL },
        { nameof(ArgumentException), HRESULT.E_INVALIDARG },
        { nameof(COMException), HRESULT.DISP_E_MEMBERNOTFOUND },
        { nameof(InvalidOperationException), unchecked((int)0x80131509) }
    };

    [WinFormsTheory]
    [MemberData(nameof(ManagedFailures))]
    public void NativeClient_ManagedServerThrows_ReturnsExceptionHResult(string exceptionType, int expected)
    {
        // A managed server that rejects a name/value request by throwing must report the exception's HRESULT to
        // native callers and leave getter output null.
        Exception exception = exceptionType switch
        {
            nameof(NotImplementedException) => new NotImplementedException(),
            nameof(ArgumentException) => new ArgumentException("Invalid child."),
            nameof(COMException) => Marshal.GetExceptionForHR(HRESULT.DISP_E_MEMBERNOTFOUND)!,
            _ => new InvalidOperationException()
        };
        ManagedNameValueServer server = new() { Failure = exception };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);

        using BSTR name = default;
        ((int)client.Value->get_accName((VARIANT)0, &name)).Should().Be(expected);
        name.IsNull.Should().BeTrue();

        using BSTR value = default;
        ((int)client.Value->get_accValue((VARIANT)0, &value)).Should().Be(expected);
        value.IsNull.Should().BeTrue();

        using BSTR text = new("text");
        ((int)client.Value->put_accName((VARIANT)0, text)).Should().Be(expected);
        ((int)client.Value->put_accValue((VARIANT)0, text)).Should().Be(expected);

        server.CallCount.Should().Be(4);
    }

    [Fact]
    public void BothDirections_OnMultithreadedApartment_RoundTripNameAndValue()
    {
        // The interop interface must marshal names, values and child identifiers identically when the client and
        // server live in the multithreaded apartment rather than a UI thread.
        Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.MTA);
        const string Text = "MTA \u540d\u524d \U0001F600\0end";

        using NativeNameValueServer nativeServer = new() { Name = Text, Value = null };
        ManagedAccessible managedClient = CreateManagedClient(nativeServer, out object rcw);
        try
        {
            managedClient.get_accName(2).Should().Be(Text);
            nativeServer.AssertLastChild(VARENUM.VT_I4, 2);
            managedClient.get_accValue(2).Should().BeNull();
            managedClient.set_accValue(2, Text);
            nativeServer.LastPut.Should().Be(Text);
            nativeServer.LastPutMember.Should().Be("put_accValue");
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }

        ManagedNameValueServer managedServer = new() { Name = Text, Value = null };
        using ComScope<NativeAccessible> nativeClient = CreateNativeClient(managedServer);
        using BSTR name = default;
        nativeClient.Value->get_accName((VARIANT)2, &name).Should().Be(HRESULT.S_OK);
        name.ToString().Should().Be(Text);
        managedServer.LastChild.Should().Be(2);

        using BSTR value = default;
        nativeClient.Value->get_accValue((VARIANT)2, &value).Should().Be(HRESULT.S_OK);
        value.IsNull.Should().BeTrue();

        using BSTR newValue = new(Text);
        nativeClient.Value->put_accValue((VARIANT)2, newValue).Should().Be(HRESULT.S_OK);
        managedServer.Value.Should().Be(Text);
    }

    private static ManagedAccessible CreateManagedClient(NativeNameValueServer server, out object rcw)
    {
        using var native = ComHelpers.GetComScope<NativeAccessible>(server);
        rcw = Marshal.GetObjectForIUnknown((nint)native.Value);

        // Ensure the calls cross a real COM boundary rather than unwrapping to the managed server.
        Marshal.IsComObject(rcw).Should().BeTrue();
        return (ManagedAccessible)rcw;
    }

    private static ComScope<NativeAccessible> CreateNativeClient(ManagedNameValueServer server) =>
        new((NativeAccessible*)Marshal.GetComInterfaceForObject(server, typeof(ManagedAccessible)));

    /// <summary>
    ///  Native <see cref="NativeAccessible"/> server that records the name/value arguments it receives.
    /// </summary>
    private sealed class NativeNameValueServer :
        NativeAccessibleDispatch,
        NativeAccessible.Interface,
        IManagedWrapper<NativeAccessible, IDispatch>
    {
        public string? Name { get; set; }
        public string? Value { get; set; }
        public HRESULT GetResult { get; set; } = HRESULT.S_OK;
        public HRESULT PutResult { get; set; } = HRESULT.S_OK;
        public string? LastPut { get; private set; }
        public string? LastPutMember { get; private set; }
        public bool LastPutWasNull { get; private set; }
        public int CallCount { get; private set; }
        private VARENUM _lastChildType;
        private int _lastChildValue;

        public void AssertLastChild(VARENUM type, int value)
        {
            _lastChildType.Should().Be(type);
            _lastChildValue.Should().Be(value);
        }

        private void RecordChild(VARIANT child)
        {
            CallCount++;
            _lastChildType = child.vt;
            _lastChildValue = child.vt switch
            {
                VARENUM.VT_I4 => child.data.lVal,
                VARENUM.VT_ERROR => child.data.scode,
                _ => int.MinValue
            };
        }

        private HRESULT Get(VARIANT child, string? text, BSTR* result)
        {
            if (result is null)
            {
                return HRESULT.E_POINTER;
            }

            RecordChild(child);
            *result = GetResult.Failed || text is null ? default : new BSTR(text);
            return GetResult;
        }

        private HRESULT Put(VARIANT child, BSTR text, string member)
        {
            LastPutMember = member;
            RecordChild(child);
            LastPutWasNull = text.IsNull;
            LastPut = text.ToString();
            return PutResult;
        }

        HRESULT NativeAccessible.Interface.get_accName(VARIANT varChild, BSTR* pszName) => Get(varChild, Name, pszName);
        HRESULT NativeAccessible.Interface.get_accValue(VARIANT varChild, BSTR* pszValue) => Get(varChild, Value, pszValue);
        HRESULT NativeAccessible.Interface.put_accName(VARIANT varChild, BSTR szName) => Put(varChild, szName, "put_accName");
        HRESULT NativeAccessible.Interface.put_accValue(VARIANT varChild, BSTR szValue) => Put(varChild, szValue, "put_accValue");

        HRESULT NativeAccessible.Interface.get_accParent(IDispatch** ppdispParent) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accChildCount(int* pcountChildren) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accChild(VARIANT varChild, IDispatch** ppdispChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accDescription(VARIANT varChild, BSTR* pszDescription) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accRole(VARIANT varChild, VARIANT* pvarRole) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accState(VARIANT varChild, VARIANT* pvarState) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accHelp(VARIANT varChild, BSTR* pszHelp) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accHelpTopic(BSTR* pszHelpFile, VARIANT varChild, int* pidTopic) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accKeyboardShortcut(VARIANT varChild, BSTR* pszKeyboardShortcut) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accFocus(VARIANT* pvarChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accSelection(VARIANT* pvarChildren) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accDefaultAction(VARIANT varChild, BSTR* pszDefaultAction) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.accSelect(int flagsSelect, VARIANT varChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.accLocation(int* pxLeft, int* pyTop, int* pcxWidth, int* pcyHeight, VARIANT varChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.accNavigate(int navDir, VARIANT varStart, VARIANT* pvarEndUpAt) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.accHitTest(int xLeft, int yTop, VARIANT* pvarChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.accDoDefaultAction(VARIANT varChild) => HRESULT.E_NOTIMPL;
    }

    /// <summary>
    ///  Managed <see cref="ManagedAccessible"/> server that records the name/value arguments it receives.
    /// </summary>
    public sealed class ManagedNameValueServer : ManagedAccessible
    {
        private string? _name;
        private string? _value;

        public string? Name { get => _name; set => _name = value; }
        public string? Value { get => _value; set => _value = value; }
        internal Exception? Failure { get; set; }
        internal object? LastChild { get; private set; }
        internal int CallCount { get; private set; }

        private void Record(object childId)
        {
            CallCount++;
            LastChild = childId;
            if (Failure is not null)
            {
                throw Failure;
            }
        }

        string? ManagedAccessible.get_accName(object childID)
        {
            Record(childID);
            return _name;
        }

        string? ManagedAccessible.get_accValue(object childID)
        {
            Record(childID);
            return _value;
        }

        void ManagedAccessible.set_accName(object childID, string newName)
        {
            Record(childID);
            _name = newName;
        }

        void ManagedAccessible.set_accValue(object childID, string newValue)
        {
            Record(childID);
            _value = newValue;
        }

        object ManagedAccessible.accParent => throw new NotImplementedException();
        int ManagedAccessible.accChildCount => throw new NotImplementedException();
        object ManagedAccessible.get_accChild(object childID) => throw new NotImplementedException();
        string ManagedAccessible.get_accDescription(object childID) => throw new NotImplementedException();
        object ManagedAccessible.get_accRole(object childID) => throw new NotImplementedException();
        object ManagedAccessible.get_accState(object childID) => throw new NotImplementedException();
        string ManagedAccessible.get_accHelp(object childID) => throw new NotImplementedException();
        int ManagedAccessible.get_accHelpTopic(out string pszHelpFile, object childID) => throw new NotImplementedException();
        string ManagedAccessible.get_accKeyboardShortcut(object childID) => throw new NotImplementedException();
        object ManagedAccessible.accFocus => throw new NotImplementedException();
        object ManagedAccessible.accSelection => throw new NotImplementedException();
        string ManagedAccessible.get_accDefaultAction(object childID) => throw new NotImplementedException();
        void ManagedAccessible.accSelect(int flagsSelect, object childID) => throw new NotImplementedException();
        void ManagedAccessible.accLocation(out int pxLeft, out int pyTop, out int pcxWidth, out int pcyHeight, object childID) => throw new NotImplementedException();
        object ManagedAccessible.accNavigate(int navDir, object childStart) => throw new NotImplementedException();
        object ManagedAccessible.accHitTest(int xLeft, int yTop) => throw new NotImplementedException();
        void ManagedAccessible.accDoDefaultAction(object childID) => throw new NotImplementedException();
    }
}
