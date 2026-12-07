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

public unsafe class AccessibleHelpShortcutInteropTests
{
    public static TheoryData<string> TextValues =>
    [
        string.Empty,
        "Press F1 for help",
        "Ctrl+Alt+\u00c4",
        "\u5e2e\u52a9 \u0421\u043f\u0440\u0430\u0432\u043a\u0430 \u0645\u0633\u0627\u0639\u062f\u0629",
        "Clef \U0001D11E and emoji \U0001F600",
        "Before\0after",
        "  padded\t\r\n"
    ];

    public static TheoryData<string?, int> HelpTopics => new()
    {
        { null, -1 },
        { string.Empty, 0 },
        { @"C:\Help\App.chm", 42 },
        { "\\\\server\\share\\\u5e2e\u52a9 \U0001F600\0.chm", int.MaxValue },
        { "legacy.hlp", int.MinValue }
    };

    [WinFormsTheory]
    [MemberData(nameof(TextValues))]
    public void ManagedClient_GetHelpAndKeyboardShortcut_ReturnsNativeStringsExactly(string text)
    {
        // A screen reader host using the interop interface must see the server's exact help and keyboard shortcut
        // BSTRs, including non-BMP characters and embedded nulls.
        using NativeHelpServer server = new() { Help = text, KeyboardShortcut = text + "|key" };
        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            client.get_accHelp(0).Should().Be(text);
            server.LastMember.Should().Be("get_accHelp");
            client.get_accKeyboardShortcut(0).Should().Be(text + "|key");
            server.LastMember.Should().Be("get_accKeyboardShortcut");
            server.CallCount.Should().Be(2);
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(HelpTopics))]
    public void ManagedClient_GetHelpTopic_ReturnsNativeFileAndTopic(string? helpFile, int topic)
    {
        // The help topic call returns the topic as its result and the help file through an out BSTR. Both must
        // reach the managed caller unchanged, with a null file staying null and an empty file staying empty.
        using NativeHelpServer server = new() { HelpFile = helpFile, HelpTopic = topic };
        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            client.get_accHelpTopic(out string file, 0).Should().Be(topic);
            file.Should().Be(helpFile);
            server.LastMember.Should().Be("get_accHelpTopic");
            server.CallCount.Should().Be(1);
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }
    }

    [WinFormsFact]
    public void ManagedClient_NullAndEmptyHelpAndShortcut_PreserveDistinction()
    {
        // A null BSTR from the server is reported as null while an empty BSTR is reported as an empty string, for
        // both the help text and the keyboard shortcut.
        using NativeHelpServer server = new() { Help = null, KeyboardShortcut = null };
        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            client.get_accHelp(0).Should().BeNull();
            client.get_accKeyboardShortcut(0).Should().BeNull();

            server.Help = string.Empty;
            server.KeyboardShortcut = string.Empty;
            client.get_accHelp(0).Should().NotBeNull().And.BeEmpty();
            client.get_accKeyboardShortcut(0).Should().NotBeNull().And.BeEmpty();

            server.CallCount.Should().Be(4);
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }
    }

    [WinFormsFact]
    public void ManagedClient_SuccessWithoutHelp_ReturnsNullWithoutThrowing()
    {
        // Servers report missing help, help topics and shortcuts with S_FALSE and null BSTRs. S_FALSE is a success
        // code, so the interop interface must return the server's outputs instead of throwing.
        using NativeHelpServer server = new()
        {
            Help = null,
            KeyboardShortcut = null,
            HelpFile = null,
            HelpTopic = -1,
            Result = HRESULT.S_FALSE
        };

        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            client.get_accHelp(0).Should().BeNull();
            client.get_accKeyboardShortcut(0).Should().BeNull();
            client.get_accHelpTopic(out string file, 0).Should().Be(-1);
            file.Should().BeNull();
            server.CallCount.Should().Be(3);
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
    public void ManagedClient_ChildIdentifier_ReachesServerForEveryHelpCall(bool omitted, int expectedValue)
    {
        // Each help accessor forwards the caller's child identifier as a VARIANT. Integers arrive as VT_I4 and
        // leaving out the optional argument entirely sends VT_ERROR/DISP_E_PARAMNOTFOUND.
        VARENUM expectedType = omitted ? VARENUM.VT_ERROR : VARENUM.VT_I4;
        using NativeHelpServer server = new() { Help = "help", KeyboardShortcut = "Alt+H", HelpFile = "app.chm", HelpTopic = 7 };
        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            (omitted ? client.get_accHelp() : client.get_accHelp(expectedValue)).Should().Be("help");
            server.AssertLastChild(expectedType, expectedValue);

            (omitted ? client.get_accKeyboardShortcut() : client.get_accKeyboardShortcut(expectedValue)).Should().Be("Alt+H");
            server.AssertLastChild(expectedType, expectedValue);

            string file;
            (omitted ? client.get_accHelpTopic(out file) : client.get_accHelpTopic(out file, expectedValue)).Should().Be(7);
            file.Should().Be("app.chm");
            server.AssertLastChild(expectedType, expectedValue);

            server.CallCount.Should().Be(3);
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
        // Servers without help support or with an invalid child report failure HRESULTs. The interop interface must
        // surface each as the runtime's standard exception carrying that exact HRESULT.
        using NativeHelpServer server = new()
        {
            Help = "unused",
            KeyboardShortcut = "unused",
            HelpFile = "unused",
            HelpTopic = 1,
            Result = (HRESULT)result
        };

        ManagedAccessible client = CreateManagedClient(server, out object rcw);
        try
        {
            AssertThrows(() => client.get_accHelp(0));
            server.LastMember.Should().Be("get_accHelp");
            AssertThrows(() => client.get_accKeyboardShortcut(0));
            server.LastMember.Should().Be("get_accKeyboardShortcut");
            AssertThrows(() => client.get_accHelpTopic(out _, 0));
            server.LastMember.Should().Be("get_accHelpTopic");
            server.CallCount.Should().Be(3);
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
    public void NativeClient_GetHelpAndKeyboardShortcut_ReturnsManagedStringsExactly(string text)
    {
        // A native client calling a managed server through the interop interface must receive BSTRs holding the
        // managed help and shortcut strings exactly, with the length prefix covering embedded nulls and surrogates.
        ManagedHelpServer server = new() { Help = text, KeyboardShortcut = text + "|key" };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);

        GetHelp(client, (VARIANT)0, out string? help).Should().Be(HRESULT.S_OK);
        help.Should().Be(text);

        GetKeyboardShortcut(client, (VARIANT)0, out string? shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().Be(text + "|key");

        server.CallCount.Should().Be(2);
    }

    [WinFormsTheory]
    [MemberData(nameof(HelpTopics))]
    public void NativeClient_GetHelpTopic_ReturnsManagedFileAndTopic(string? helpFile, int topic)
    {
        // A native client must receive the managed help topic through the retval pointer and the managed help file
        // as a BSTR; a null file becomes a null BSTR and an empty file becomes an empty, non-null BSTR.
        ManagedHelpServer server = new() { HelpFile = helpFile, HelpTopic = topic };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);

        GetHelpTopic(client, (VARIANT)0, out string? file, out int result).Should().Be(HRESULT.S_OK);
        result.Should().Be(topic);
        file.Should().Be(helpFile);
        server.CallCount.Should().Be(1);
    }

    [WinFormsFact]
    public void NativeClient_NullAndEmptyHelpAndShortcut_PreserveDistinction()
    {
        // A managed null is returned to native callers as a null BSTR and an empty string as an empty, non-null
        // BSTR, for both the help text and the keyboard shortcut.
        ManagedHelpServer server = new() { Help = null, KeyboardShortcut = null };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);

        GetHelp(client, (VARIANT)0, out string? help).Should().Be(HRESULT.S_OK);
        help.Should().BeNull();
        GetKeyboardShortcut(client, (VARIANT)0, out string? shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().BeNull();

        server.Help = string.Empty;
        server.KeyboardShortcut = string.Empty;

        GetHelp(client, (VARIANT)0, out help).Should().Be(HRESULT.S_OK);
        help.Should().NotBeNull().And.BeEmpty();
        GetKeyboardShortcut(client, (VARIANT)0, out shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().NotBeNull().And.BeEmpty();

        server.CallCount.Should().Be(4);
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-1)]
    public void NativeClient_ChildIdentifier_ReachesManagedServerAsInteger(int childId)
    {
        // VT_I4 child identifiers from a native client must arrive at every managed help member as the same boxed
        // integer.
        ManagedHelpServer server = new() { Help = "help", KeyboardShortcut = "Alt+H", HelpFile = "app.chm", HelpTopic = 7 };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);

        GetHelp(client, (VARIANT)childId, out string? help).Should().Be(HRESULT.S_OK);
        help.Should().Be("help");
        server.LastChild.Should().Be(childId);

        GetKeyboardShortcut(client, (VARIANT)childId, out string? shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().Be("Alt+H");
        server.LastChild.Should().Be(childId);

        GetHelpTopic(client, (VARIANT)childId, out string? file, out int topic).Should().Be(HRESULT.S_OK);
        file.Should().Be("app.chm");
        topic.Should().Be(7);
        server.LastChild.Should().Be(childId);

        server.CallCount.Should().Be(3);
    }

    [WinFormsFact]
    public void NativeClient_OmittedChildIdentifier_ReachesManagedServer()
    {
        // MSAA clients omit the optional child by passing VT_ERROR/DISP_E_PARAMNOTFOUND; every managed help member
        // must still be invoked and receive the runtime's representation of that VARIANT.
        ManagedHelpServer server = new() { Help = "help", KeyboardShortcut = "Alt+H", HelpFile = "app.chm", HelpTopic = 7 };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);
        VARIANT omitted = new() { vt = VARENUM.VT_ERROR };
        omitted.data.scode = HRESULT.DISP_E_PARAMNOTFOUND;

        GetHelp(client, omitted, out string? help).Should().Be(HRESULT.S_OK);
        help.Should().Be("help");
        server.LastChild.Should().BeSameAs(Missing.Value);

        GetKeyboardShortcut(client, omitted, out string? shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().Be("Alt+H");
        server.LastChild.Should().BeSameAs(Missing.Value);

        GetHelpTopic(client, omitted, out string? file, out int topic).Should().Be(HRESULT.S_OK);
        file.Should().Be("app.chm");
        topic.Should().Be(7);
        server.LastChild.Should().BeSameAs(Missing.Value);

        server.CallCount.Should().Be(3);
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
        // A managed server that rejects a help request by throwing must report the exception's HRESULT to native
        // callers and clear the help, shortcut and help file outputs rather than leave stale pointers in them.
        Exception exception = exceptionType switch
        {
            nameof(NotImplementedException) => new NotImplementedException(),
            nameof(ArgumentException) => new ArgumentException("Invalid child."),
            nameof(COMException) => Marshal.GetExceptionForHR(HRESULT.DISP_E_MEMBERNOTFOUND)!,
            _ => new InvalidOperationException()
        };
        ManagedHelpServer server = new() { Failure = exception };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);

        ((int)GetHelp(client, (VARIANT)0, out string? help)).Should().Be(expected);
        help.Should().BeNull();

        ((int)GetKeyboardShortcut(client, (VARIANT)0, out string? shortcut)).Should().Be(expected);
        shortcut.Should().BeNull();

        ((int)GetHelpTopic(client, (VARIANT)0, out string? file, out _)).Should().Be(expected);
        file.Should().BeNull();

        server.CallCount.Should().Be(3);
    }

    [WinFormsFact]
    public void NativeClient_NullOutputPointers_AreRejectedOrIgnoredSafely()
    {
        // A native client that passes null output pointers to a managed server must not crash the server or receive
        // an unrelated failure. For a null return-value pointer the COM callable wrapper either rejects the call with
        // E_POINTER without running the managed member, or runs it and discards the result; a null help file pointer
        // is always rejected.
        ManagedHelpServer server = new() { Help = "help", KeyboardShortcut = "Alt+H", HelpFile = "app.chm", HelpTopic = 7 };
        using ComScope<NativeAccessible> client = CreateNativeClient(server);
        NativeAccessible* accessible = client;

        AssertRejectedOrIgnored(server, () => accessible->get_accHelp((VARIANT)0, null));
        AssertRejectedOrIgnored(server, () => accessible->get_accKeyboardShortcut((VARIANT)0, null));

        // The help file is an explicit output rather than the return value, so a null pointer must be rejected.
        int calls = server.CallCount;
        int topic = 0;
        accessible->get_accHelpTopic(null, (VARIANT)0, &topic).Should().Be(HRESULT.E_POINTER);
        server.CallCount.Should().Be(calls);

        using BSTR sentinel = new("unwritten");
        BSTR file = sentinel;
        HRESULT hr = accessible->get_accHelpTopic(&file, (VARIANT)0, null);
        string? helpFile = file.Value == sentinel.Value ? "unwritten" : file.ToNullableStringAndFree();
        if (hr.Succeeded)
        {
            hr.Should().Be(HRESULT.S_OK);
            helpFile.Should().Be("app.chm");
            server.CallCount.Should().Be(calls + 1);
        }
        else
        {
            hr.Should().Be(HRESULT.E_POINTER);
            helpFile.Should().BeOneOf("unwritten", null);
            server.CallCount.Should().Be(calls);
        }

        static void AssertRejectedOrIgnored(ManagedHelpServer server, Func<HRESULT> call)
        {
            int calls = server.CallCount;
            HRESULT hr = call();
            if (hr.Succeeded)
            {
                hr.Should().Be(HRESULT.S_OK);
                server.CallCount.Should().Be(calls + 1);
            }
            else
            {
                hr.Should().Be(HRESULT.E_POINTER);
                server.CallCount.Should().Be(calls);
            }
        }
    }

    [Fact]
    public void BothDirections_OnMultithreadedApartment_RoundTripHelpAndShortcut()
    {
        // The interop interface must marshal help text, help topics, shortcuts and child identifiers identically
        // when the client and server live in the multithreaded apartment rather than a UI thread.
        Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.MTA);
        const string Text = "MTA \u5e2e\u52a9 \U0001F600\0end";
        const string Shortcut = "Ctrl+\u00c4 \U0001F600";

        using NativeHelpServer nativeServer = new() { Help = Text, KeyboardShortcut = Shortcut, HelpFile = Text, HelpTopic = 9 };
        ManagedAccessible managedClient = CreateManagedClient(nativeServer, out object rcw);
        try
        {
            managedClient.get_accHelp(2).Should().Be(Text);
            nativeServer.AssertLastChild(VARENUM.VT_I4, 2);
            managedClient.get_accKeyboardShortcut(2).Should().Be(Shortcut);
            nativeServer.AssertLastChild(VARENUM.VT_I4, 2);
            managedClient.get_accHelpTopic(out string file, 2).Should().Be(9);
            file.Should().Be(Text);
            nativeServer.AssertLastChild(VARENUM.VT_I4, 2);

            nativeServer.KeyboardShortcut = null;
            managedClient.get_accKeyboardShortcut(2).Should().BeNull();
        }
        finally
        {
            Marshal.FinalReleaseComObject(rcw);
        }

        ManagedHelpServer managedServer = new() { Help = Text, KeyboardShortcut = Shortcut, HelpFile = Text, HelpTopic = 9 };
        using ComScope<NativeAccessible> nativeClient = CreateNativeClient(managedServer);

        GetHelp(nativeClient, (VARIANT)2, out string? help).Should().Be(HRESULT.S_OK);
        help.Should().Be(Text);
        managedServer.LastChild.Should().Be(2);

        GetKeyboardShortcut(nativeClient, (VARIANT)2, out string? shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().Be(Shortcut);
        managedServer.LastChild.Should().Be(2);

        GetHelpTopic(nativeClient, (VARIANT)2, out string? helpFile, out int topic).Should().Be(HRESULT.S_OK);
        helpFile.Should().Be(Text);
        topic.Should().Be(9);
        managedServer.LastChild.Should().Be(2);

        managedServer.KeyboardShortcut = null;
        GetKeyboardShortcut(nativeClient, (VARIANT)2, out shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().BeNull();
    }

    [WinFormsTheory]
    [MemberData(nameof(TextValues))]
    public void AccessibleObject_NativeClient_ReturnsOverriddenHelpTopicAndShortcut(string text)
    {
        // A WinForms accessible object queried through its native interface must hand screen readers the help text,
        // help topic, help file and keyboard shortcut supplied by its overrides, with exact BSTR lengths.
        HelpAccessibleObject accessible = new()
        {
            HelpText = text,
            Shortcut = text + "|key",
            HelpFile = text + ".chm",
            HelpTopic = 17
        };

        using ComScope<NativeAccessible> client = ComHelpers.GetComScope<NativeAccessible>(accessible);
        VARIANT self = (VARIANT)(int)PInvoke.CHILDID_SELF;

        GetHelp(client, self, out string? help).Should().Be(HRESULT.S_OK);
        help.Should().Be(text);

        GetKeyboardShortcut(client, self, out string? shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().Be(text + "|key");

        GetHelpTopic(client, self, out string? file, out int topic).Should().Be(HRESULT.S_OK);
        file.Should().Be(text + ".chm");
        topic.Should().Be(17);
    }

    [WinFormsFact]
    public void AccessibleObject_NativeClient_MissingHelpReturnsNullBstrs()
    {
        // When a WinForms accessible object has no help, shortcut or help file, native clients must receive null
        // BSTRs (not empty strings) together with the overridden "no topic" value.
        HelpAccessibleObject accessible = new() { HelpText = null, Shortcut = null, HelpFile = null, HelpTopic = -1 };
        using ComScope<NativeAccessible> client = ComHelpers.GetComScope<NativeAccessible>(accessible);
        VARIANT self = (VARIANT)(int)PInvoke.CHILDID_SELF;

        GetHelp(client, self, out string? help).Should().Be(HRESULT.S_OK);
        help.Should().BeNull();

        GetKeyboardShortcut(client, self, out string? shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().BeNull();

        GetHelpTopic(client, self, out string? file, out int topic).Should().Be(HRESULT.S_OK);
        file.Should().BeNull();
        topic.Should().Be(-1);
    }

    [WinFormsFact]
    public void AccessibleObject_NativeClient_ChildIdentifierReturnsChildHelp()
    {
        // A native client asking a WinForms accessible object about a one-based child identifier must receive that
        // child's help, shortcut and help topic rather than the parent's.
        AssertChildHelpReturnedThroughNativeInterface();
    }

    [Fact]
    public void AccessibleObject_NativeClient_OnMultithreadedApartment_ReturnsSelfAndChildHelp()
    {
        // A WinForms accessible object queried by a native client on a multithreaded apartment thread must return
        // the same help text, shortcut and help topic for itself and for its children as on a UI thread.
        Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.MTA);
        const string Text = "MTA \u5e2e\u52a9 \U0001F600\0end";
        HelpAccessibleObject accessible = new() { HelpText = Text, Shortcut = "Alt+\u00c4", HelpFile = Text + ".chm", HelpTopic = 21 };
        using ComScope<NativeAccessible> client = ComHelpers.GetComScope<NativeAccessible>(accessible);
        VARIANT self = (VARIANT)(int)PInvoke.CHILDID_SELF;

        GetHelp(client, self, out string? help).Should().Be(HRESULT.S_OK);
        help.Should().Be(Text);
        GetKeyboardShortcut(client, self, out string? shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().Be("Alt+\u00c4");
        GetHelpTopic(client, self, out string? file, out int topic).Should().Be(HRESULT.S_OK);
        file.Should().Be(Text + ".chm");
        topic.Should().Be(21);

        AssertChildHelpReturnedThroughNativeInterface();
    }

    [WinFormsFact]
    public void AccessibleObject_NativeClient_NullOutPointer_ReturnsEPointerBeforeQueryingOverrides()
    {
        // Native clients that pass a null output pointer must get E_POINTER from a WinForms accessible object for
        // the help text, help topic and keyboard shortcut, without the object evaluating its help overrides.
        HelpAccessibleObject accessible = new() { HelpText = "help", Shortcut = "Alt+H", HelpFile = "app.chm", HelpTopic = 7 };
        using ComScope<NativeAccessible> client = ComHelpers.GetComScope<NativeAccessible>(accessible);
        VARIANT self = (VARIANT)(int)PInvoke.CHILDID_SELF;
        NativeAccessible* native = client;

        client.Value->get_accHelp(self, null).Should().Be(HRESULT.E_POINTER);
        client.Value->get_accKeyboardShortcut(self, null).Should().Be(HRESULT.E_POINTER);

        int topic = 0;
        client.Value->get_accHelpTopic(null, self, &topic).Should().Be(HRESULT.E_POINTER);
        topic.Should().Be(0);

        AssertHelpFileUntouched(file => native->get_accHelpTopic(file, self, null)).Should().Be(HRESULT.E_POINTER);

        accessible.HelpCalls.Should().Be(0);
        accessible.ShortcutCalls.Should().Be(0);
        accessible.HelpTopicCalls.Should().Be(0);
    }

    private static void AssertChildHelpReturnedThroughNativeInterface()
    {
        HelpAccessibleObject child = new() { HelpText = "child help", Shortcut = "Alt+C", HelpFile = "child.chm", HelpTopic = 3 };
        HelpAccessibleObject parent = new()
        {
            HelpText = "parent help",
            Shortcut = "Alt+P",
            HelpFile = "parent.chm",
            HelpTopic = 1,
            Child = child
        };

        using ComScope<NativeAccessible> client = ComHelpers.GetComScope<NativeAccessible>(parent);

        GetHelp(client, (VARIANT)1, out string? help).Should().Be(HRESULT.S_OK);
        help.Should().Be("child help");

        GetKeyboardShortcut(client, (VARIANT)1, out string? shortcut).Should().Be(HRESULT.S_OK);
        shortcut.Should().Be("Alt+C");

        GetHelpTopic(client, (VARIANT)1, out string? file, out int topic).Should().Be(HRESULT.S_OK);
        file.Should().Be("child.chm");
        topic.Should().Be(3);

        parent.HelpCalls.Should().Be(0);
        parent.ShortcutCalls.Should().Be(0);
        parent.HelpTopicCalls.Should().Be(0);
        child.HelpCalls.Should().Be(1);
        child.ShortcutCalls.Should().Be(1);
        child.HelpTopicCalls.Should().Be(1);
    }

    private delegate HRESULT BstrGetter(BSTR* result);

    private const int UnwrittenTopic = unchecked((int)0xBAADF00D);

    private static HRESULT GetHelp(NativeAccessible* accessible, VARIANT child, out string? text) =>
        InvokeWithSentinel(result => accessible->get_accHelp(child, result), out text);

    private static HRESULT GetKeyboardShortcut(NativeAccessible* accessible, VARIANT child, out string? text) =>
        InvokeWithSentinel(result => accessible->get_accKeyboardShortcut(child, result), out text);

    private static HRESULT GetHelpTopic(NativeAccessible* accessible, VARIANT child, out string? file, out int topic)
    {
        int value = UnwrittenTopic;
        HRESULT hr = InvokeWithSentinel(
            result =>
            {
                int written = UnwrittenTopic;
                HRESULT callResult = accessible->get_accHelpTopic(result, child, &written);
                value = written;
                return callResult;
            },
            out file);

        topic = value;
        return hr;
    }

    /// <summary>
    ///  Calls <paramref name="getter"/> with its output BSTR pre-set to a test-owned, non-null sentinel so that a
    ///  callee which never writes the output is detected, then converts and frees whatever the callee wrote.
    /// </summary>
    private static HRESULT InvokeWithSentinel(BstrGetter getter, out string? text)
    {
        using BSTR sentinel = new("unwritten");
        BSTR result = sentinel;
        HRESULT hr = getter(&result);
        bool written = result.Value != sentinel.Value;
        text = written ? result.ToNullableStringAndFree() : null;
        written.Should().BeTrue("the callee must always write its output BSTR");
        return hr;
    }

    /// <summary>
    ///  Calls <paramref name="getter"/> with a sentinel help file BSTR and verifies the callee left it untouched.
    /// </summary>
    private static HRESULT AssertHelpFileUntouched(BstrGetter getter)
    {
        using BSTR sentinel = new("unwritten");
        BSTR file = sentinel;
        HRESULT hr = getter(&file);
        bool untouched = file.Value == sentinel.Value;
        if (!untouched)
        {
            file.Dispose();
        }

        untouched.Should().BeTrue("a call rejected for a null topic pointer must not write the help file");
        return hr;
    }

    private static ManagedAccessible CreateManagedClient(NativeHelpServer server, out object rcw)
    {
        using var native = ComHelpers.GetComScope<NativeAccessible>(server);
        rcw = Marshal.GetObjectForIUnknown((nint)native.Value);

        // Ensure the calls cross a real COM boundary rather than unwrapping to the managed server.
        Marshal.IsComObject(rcw).Should().BeTrue();
        return (ManagedAccessible)rcw;
    }

    private static ComScope<NativeAccessible> CreateNativeClient(ManagedHelpServer server) =>
        new((NativeAccessible*)Marshal.GetComInterfaceForObject(server, typeof(ManagedAccessible)));

    /// <summary>
    ///  WinForms accessible object whose help, help topic and keyboard shortcut come from settable values.
    /// </summary>
    private sealed class HelpAccessibleObject : AccessibleObject
    {
        public string? HelpText { get; set; }
        public string? Shortcut { get; set; }
        public string? HelpFile { get; set; }
        public int HelpTopic { get; set; }
        public AccessibleObject? Child { get; set; }
        public int HelpCalls { get; private set; }
        public int ShortcutCalls { get; private set; }
        public int HelpTopicCalls { get; private set; }

        public override string? Help
        {
            get
            {
                HelpCalls++;
                return HelpText;
            }
        }

        public override string? KeyboardShortcut
        {
            get
            {
                ShortcutCalls++;
                return Shortcut;
            }
        }

        public override int GetChildCount() => Child is null ? 0 : 1;
        public override AccessibleObject? GetChild(int index) => index == 0 ? Child : null;

        public override int GetHelpTopic(out string? fileName)
        {
            HelpTopicCalls++;
            fileName = HelpFile;
            return HelpTopic;
        }
    }

    /// <summary>
    ///  Native <see cref="NativeAccessible"/> server that records the help arguments it receives.
    /// </summary>
    private sealed class NativeHelpServer :
        NativeAccessibleDispatch,
        NativeAccessible.Interface,
        IManagedWrapper<NativeAccessible, IDispatch>
    {
        public string? Help { get; set; }
        public string? KeyboardShortcut { get; set; }
        public string? HelpFile { get; set; }
        public int HelpTopic { get; set; }
        public HRESULT Result { get; set; } = HRESULT.S_OK;
        public string? LastMember { get; private set; }
        public int CallCount { get; private set; }
        private VARENUM _lastChildType;
        private int _lastChildValue;

        public void AssertLastChild(VARENUM type, int value)
        {
            _lastChildType.Should().Be(type);
            _lastChildValue.Should().Be(value);
        }

        private void Record(VARIANT child, string member)
        {
            CallCount++;
            LastMember = member;
            _lastChildType = child.vt;
            _lastChildValue = child.vt switch
            {
                VARENUM.VT_I4 => child.data.lVal,
                VARENUM.VT_ERROR => child.data.scode,
                _ => int.MinValue
            };
        }

        private HRESULT Get(VARIANT child, string? text, BSTR* result, string member)
        {
            if (result is null)
            {
                return HRESULT.E_POINTER;
            }

            Record(child, member);
            *result = Result.Failed || text is null ? default : new BSTR(text);
            return Result;
        }

        HRESULT NativeAccessible.Interface.get_accHelp(VARIANT varChild, BSTR* pszHelp)
            => Get(varChild, Help, pszHelp, "get_accHelp");

        HRESULT NativeAccessible.Interface.get_accKeyboardShortcut(VARIANT varChild, BSTR* pszKeyboardShortcut)
            => Get(varChild, KeyboardShortcut, pszKeyboardShortcut, "get_accKeyboardShortcut");

        HRESULT NativeAccessible.Interface.get_accHelpTopic(BSTR* pszHelpFile, VARIANT varChild, int* pidTopic)
        {
            if (pszHelpFile is null || pidTopic is null)
            {
                return HRESULT.E_POINTER;
            }

            Record(varChild, "get_accHelpTopic");
            if (Result.Failed)
            {
                *pszHelpFile = default;
                return Result;
            }

            *pszHelpFile = HelpFile is null ? default : new BSTR(HelpFile);
            *pidTopic = HelpTopic;
            return Result;
        }

        HRESULT NativeAccessible.Interface.get_accParent(IDispatch** ppdispParent) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accChildCount(int* pcountChildren) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accChild(VARIANT varChild, IDispatch** ppdispChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accName(VARIANT varChild, BSTR* pszName) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accValue(VARIANT varChild, BSTR* pszValue) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accDescription(VARIANT varChild, BSTR* pszDescription) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accRole(VARIANT varChild, VARIANT* pvarRole) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accState(VARIANT varChild, VARIANT* pvarState) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accFocus(VARIANT* pvarChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accSelection(VARIANT* pvarChildren) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.get_accDefaultAction(VARIANT varChild, BSTR* pszDefaultAction) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.accSelect(int flagsSelect, VARIANT varChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.accLocation(int* pxLeft, int* pyTop, int* pcxWidth, int* pcyHeight, VARIANT varChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.accNavigate(int navDir, VARIANT varStart, VARIANT* pvarEndUpAt) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.accHitTest(int xLeft, int yTop, VARIANT* pvarChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.accDoDefaultAction(VARIANT varChild) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.put_accName(VARIANT varChild, BSTR szName) => HRESULT.E_NOTIMPL;
        HRESULT NativeAccessible.Interface.put_accValue(VARIANT varChild, BSTR szValue) => HRESULT.E_NOTIMPL;
    }

    /// <summary>
    ///  Managed <see cref="ManagedAccessible"/> server that records the help arguments it receives.
    /// </summary>
    public sealed class ManagedHelpServer : ManagedAccessible
    {
        public string? Help { get; set; }
        public string? KeyboardShortcut { get; set; }
        public string? HelpFile { get; set; }
        public int HelpTopic { get; set; }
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

        string? ManagedAccessible.get_accHelp(object childID)
        {
            Record(childID);
            return Help;
        }

        string? ManagedAccessible.get_accKeyboardShortcut(object childID)
        {
            Record(childID);
            return KeyboardShortcut;
        }

        int ManagedAccessible.get_accHelpTopic(out string? pszHelpFile, object childID)
        {
            pszHelpFile = null;
            Record(childID);
            pszHelpFile = HelpFile;
            return HelpTopic;
        }

        object ManagedAccessible.accParent => throw new NotImplementedException();
        int ManagedAccessible.accChildCount => throw new NotImplementedException();
        object ManagedAccessible.get_accChild(object childID) => throw new NotImplementedException();
        string ManagedAccessible.get_accName(object childID) => throw new NotImplementedException();
        string ManagedAccessible.get_accValue(object childID) => throw new NotImplementedException();
        string ManagedAccessible.get_accDescription(object childID) => throw new NotImplementedException();
        object ManagedAccessible.get_accRole(object childID) => throw new NotImplementedException();
        object ManagedAccessible.get_accState(object childID) => throw new NotImplementedException();
        object ManagedAccessible.accFocus => throw new NotImplementedException();
        object ManagedAccessible.accSelection => throw new NotImplementedException();
        string ManagedAccessible.get_accDefaultAction(object childID) => throw new NotImplementedException();
        void ManagedAccessible.accSelect(int flagsSelect, object childID) => throw new NotImplementedException();
        void ManagedAccessible.accLocation(out int pxLeft, out int pyTop, out int pcxWidth, out int pcyHeight, object childID) => throw new NotImplementedException();
        object ManagedAccessible.accNavigate(int navDir, object childStart) => throw new NotImplementedException();
        object ManagedAccessible.accHitTest(int xLeft, int yTop) => throw new NotImplementedException();
        void ManagedAccessible.accDoDefaultAction(object childID) => throw new NotImplementedException();
        void ManagedAccessible.set_accName(object childID, string newName) => throw new NotImplementedException();
        void ManagedAccessible.set_accValue(object childID, string newValue) => throw new NotImplementedException();
    }
}
