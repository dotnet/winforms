// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using IAccessible = Accessibility.IAccessible;
using UIA = Windows.Win32.UI.Accessibility;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Exercises the default action members of <see cref="IAccessible"/> across a real COM boundary, using both a
///  controlled native server and the WinForms <see cref="AccessibleObject"/> server.
/// </summary>
public unsafe class AccessibleObjectDefaultActionComTests
{
    private const int ServerDefinedError = unchecked((int)0x80040201);

    // Keys for child arguments that cannot be expressed directly as theory data.
    private const string Empty = "empty";
    private const string MissingMarker = "missing";
    private const string MissingAsInt = "missing as int";
    private const string ShortTwo = "short 2";

    private static object ToChildArgument(string key) => key switch
    {
        Empty => null!,
        MissingMarker => Missing.Value,
        MissingAsInt => (int)HRESULT.DISP_E_PARAMNOTFOUND,
        ShortTwo => (short)2,
        _ => int.Parse(key, CultureInfo.InvariantCulture)
    };

    [WinFormsTheory]
    [InlineData("Press")]
    [InlineData("")]
    [InlineData("Öffnen \u2713 \U0001F600")]
    [InlineData("Line one\r\nline two\0tail")]
    [InlineData(null)]
    public void IAccessible_get_accDefaultAction_ReturnsServerStringExactly(string? action)
    {
        // The action name reported by a native server reaches the COM client unchanged, including empty text,
        // non-ASCII text, embedded line breaks and embedded nulls, and a null BSTR arrives as null rather than "".
        ControlledAccessibleServer server = new() { DefaultAction = action };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Equal(action, client.get_accDefaultAction((int)PInvoke.CHILDID_SELF));
        Assert.Equal(1, server.DefaultActionCalls);
    }

    [WinFormsFact]
    public void IAccessible_get_accDefaultAction_ServerReportsNoAction_ReturnsNull()
    {
        // A server without a default action may answer S_FALSE with no string; the client sees null, not an error.
        ControlledAccessibleServer server = new() { DefaultAction = null, DefaultActionResult = HRESULT.S_FALSE };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Null(client.get_accDefaultAction((int)PInvoke.CHILDID_SELF));
        Assert.Equal(1, server.DefaultActionCalls);
    }

    public static TheoryData<string, int, int> ChildIdArguments() => new()
    {
        { "0", (int)VARENUM.VT_I4, (int)PInvoke.CHILDID_SELF },
        { "1", (int)VARENUM.VT_I4, 1 },
        { "42", (int)VARENUM.VT_I4, 42 },
        { "-1", (int)VARENUM.VT_I4, -1 },
        { ShortTwo, (int)VARENUM.VT_I2, 2 },
        { Empty, (int)VARENUM.VT_EMPTY, 0 },
        { MissingMarker, (int)VARENUM.VT_ERROR, (int)HRESULT.DISP_E_PARAMNOTFOUND },
    };

    [WinFormsTheory]
    [MemberData(nameof(ChildIdArguments))]
    public void IAccessible_get_accDefaultAction_PassesChildIdVariantToServer(string childId, int expectedType, int expectedValue)
    {
        // The child argument of an action name request reaches the server as the expected VARIANT, so the server
        // can answer for the requested child, and the answer for that child is returned.
        ControlledAccessibleServer server = new() { DefaultAction = "Select" };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Equal("Select", client.get_accDefaultAction(ToChildArgument(childId)));

        Assert.Equal(1, server.DefaultActionCalls);
        Assert.Equal((VARENUM)expectedType, server.LastChildType);
        Assert.Equal(expectedValue, server.LastChildValue);
    }

    [WinFormsTheory]
    [MemberData(nameof(ChildIdArguments))]
    public void IAccessible_accDoDefaultAction_PassesChildIdVariantToServer(string childId, int expectedType, int expectedValue)
    {
        // Performing the default action calls the server exactly once with the requested child as the expected
        // VARIANT, so the action is carried out on that child only.
        ControlledAccessibleServer server = new();
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        client.accDoDefaultAction(ToChildArgument(childId));

        Assert.Equal(1, server.DoDefaultActionCalls);
        Assert.Equal(0, server.DefaultActionCalls);
        Assert.Equal((VARENUM)expectedType, server.LastChildType);
        Assert.Equal(expectedValue, server.LastChildValue);
    }

    public static TheoryData<int, Type> ServerFailures() => new()
    {
        { (int)HRESULT.DISP_E_MEMBERNOTFOUND, typeof(COMException) },
        { (int)HRESULT.E_INVALIDARG, typeof(ArgumentException) },
        { (int)HRESULT.E_NOTIMPL, typeof(NotImplementedException) },
        { (int)HRESULT.E_FAIL, typeof(COMException) },
        { ServerDefinedError, typeof(COMException) },
    };

    [WinFormsTheory]
    [MemberData(nameof(ServerFailures))]
    public void IAccessible_get_accDefaultAction_ServerFailure_ThrowsServerHResult(int hr, Type exceptionType)
    {
        // A server that has no action for the object (DISP_E_MEMBERNOTFOUND), rejects the child (E_INVALIDARG)
        // or fails in any other way surfaces that exact HRESULT to the client instead of a fabricated name.
        ControlledAccessibleServer server = new() { DefaultAction = "Ignored", DefaultActionResult = (HRESULT)hr };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Exception exception = Assert.Throws(exceptionType, () => client.get_accDefaultAction(7));
        Assert.Equal(hr, exception.HResult);
        Assert.Equal(7, server.LastChildValue);
    }

    [WinFormsTheory]
    [MemberData(nameof(ServerFailures))]
    public void IAccessible_accDoDefaultAction_ServerFailure_ThrowsServerHResult(int hr, Type exceptionType)
    {
        // A server that cannot perform the action, rejects the child or fails in any other way surfaces that
        // exact HRESULT to the client.
        ControlledAccessibleServer server = new() { DoDefaultActionResult = (HRESULT)hr };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Exception exception = Assert.Throws(exceptionType, () => client.accDoDefaultAction(7));
        Assert.Equal(hr, exception.HResult);
        Assert.Equal(1, server.DoDefaultActionCalls);
        Assert.Equal(7, server.LastChildValue);
    }

    [WinFormsTheory]
    [InlineData("0")]
    [InlineData(Empty)]
    [InlineData(MissingMarker)]
    [InlineData(MissingAsInt)]
    [InlineData(ShortTwo)]
    public void AccessibleObject_ComClient_SelfIds_UseOwnDefaultAction(string childId)
    {
        // Through COM, the WinForms server treats CHILDID_SELF, an empty argument, the "parameter not found"
        // marker (as an error VARIANT or a plain integer) and any child argument that is not an integer as a
        // request for itself: it reports its own action name and performs its own action, never a child's.
        DefaultActionAccessibleObject child = new("Child action");
        DefaultActionAccessibleObject parent = new("Parent action", child, new DefaultActionAccessibleObject("Second"));
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Assert.Equal("Parent action", client.get_accDefaultAction(ToChildArgument(childId)));
        client.accDoDefaultAction(ToChildArgument(childId));

        Assert.Equal(1, parent.DefaultActionCalls);
        Assert.Equal(1, parent.DoDefaultActionCalls);
        Assert.Equal(0, child.DefaultActionCalls);
        Assert.Equal(0, child.DoDefaultActionCalls);
    }

    [WinFormsFact]
    public void AccessibleObject_ComClient_ChildIds_UseThatChildsDefaultAction()
    {
        // Through COM, a one-based child ID addresses exactly that child of the WinForms server: the client gets
        // the child's action name and invoking the action runs only that child's action.
        DefaultActionAccessibleObject first = new("Expand");
        DefaultActionAccessibleObject second = new("Collapse");
        DefaultActionAccessibleObject parent = new("Parent action", first, second);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Assert.Equal("Expand", client.get_accDefaultAction(1));
        Assert.Equal("Collapse", client.get_accDefaultAction(2));

        client.accDoDefaultAction(2);
        Assert.Equal(0, first.DoDefaultActionCalls);
        Assert.Equal(1, second.DoDefaultActionCalls);

        client.accDoDefaultAction(1);
        Assert.Equal(1, first.DoDefaultActionCalls);
        Assert.Equal(1, second.DoDefaultActionCalls);
        Assert.Equal(0, parent.DoDefaultActionCalls);
        Assert.Equal(0, parent.DefaultActionCalls);
    }

    [WinFormsTheory]
    [InlineData("")]
    [InlineData(null)]
    public void AccessibleObject_ComClient_EmptyOrNullActionName_PreservesDistinction(string? action)
    {
        // Through COM, an empty action name stays empty and a missing action name stays null, for both the
        // server itself and its children.
        DefaultActionAccessibleObject child = new(action);
        DefaultActionAccessibleObject parent = new(action, child);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Assert.Equal(action, client.get_accDefaultAction((int)PInvoke.CHILDID_SELF));
        Assert.Equal(action, client.get_accDefaultAction(1));
    }

    [WinFormsTheory]
    [InlineData(3)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void AccessibleObject_ComClient_UnknownChildWithoutSystemObject_PreservesComErrorBehavior(int childId)
    {
        // A child ID that the WinForms server does not own, on a server that has no system accessible object to
        // fall back to, reports no action name, and a request to perform the action fails with E_NOINTERFACE
        // instead of silently succeeding or running another object's action.
        DefaultActionAccessibleObject first = new("First");
        DefaultActionAccessibleObject second = new("Second");
        DefaultActionAccessibleObject parent = new("Parent action", first, second);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Assert.Null(client.get_accDefaultAction(childId));

        Exception exception = Assert.Throws<InvalidCastException>(() => client.accDoDefaultAction(childId));
        Assert.Equal((int)HRESULT.E_NOINTERFACE, exception.HResult);

        Assert.Equal(0, parent.DefaultActionCalls + parent.DoDefaultActionCalls);
        Assert.Equal(0, first.DefaultActionCalls + first.DoDefaultActionCalls);
        Assert.Equal(0, second.DefaultActionCalls + second.DoDefaultActionCalls);
    }

    // COR_E_INVALIDOPERATION and COR_E_NOTSUPPORTED, the HRESULTs of the corresponding .NET exceptions.
    private const int InvalidOperationHResult = unchecked((int)0x80131509);
    private const int NotSupportedHResult = unchecked((int)0x80131515);

    public static TheoryData<string, int> CallbackExceptions() => new()
    {
        { nameof(InvalidOperationException), InvalidOperationHResult },
        { nameof(NotSupportedException), NotSupportedHResult },
        { nameof(ServerDefinedException), ServerDefinedError },
    };

    private static Exception CreateCallbackException(string exceptionType) => exceptionType switch
    {
        nameof(InvalidOperationException) => new InvalidOperationException("Action failed."),
        nameof(NotSupportedException) => new NotSupportedException("Action is not supported."),
        nameof(ServerDefinedException) => new ServerDefinedException(),
        _ => throw new ArgumentOutOfRangeException(nameof(exceptionType))
    };

    private sealed class ServerDefinedException : Exception
    {
        public ServerDefinedException() : base("Server-defined failure.") => HResult = ServerDefinedError;
    }

    [WinFormsTheory]
    [MemberData(nameof(CallbackExceptions))]
    public void AccessibleObject_ComClient_DoDefaultActionThrows_ReturnsExceptionHResult(string exceptionType, int expected)
    {
        // When a WinForms accessible object's action throws, the COM client receives the exception's HRESULT
        // for both the object itself and a child, rather than a success code or a crash of the server.
        DefaultActionAccessibleObject child = new("Child") { DoDefaultActionException = CreateCallbackException(exceptionType) };
        DefaultActionAccessibleObject parent = new("Parent", child) { DoDefaultActionException = CreateCallbackException(exceptionType) };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Exception selfException = Assert.ThrowsAny<Exception>(() => client.accDoDefaultAction((int)PInvoke.CHILDID_SELF));
        Assert.Equal(expected, selfException.HResult);
        Exception childException = Assert.ThrowsAny<Exception>(() => client.accDoDefaultAction(1));
        Assert.Equal(expected, childException.HResult);

        Assert.Equal(1, parent.DoDefaultActionCalls);
        Assert.Equal(1, child.DoDefaultActionCalls);
    }

    [WinFormsTheory]
    [MemberData(nameof(CallbackExceptions))]
    public void AccessibleObject_ComClient_DefaultActionThrows_ReturnsExceptionHResult(string exceptionType, int expected)
    {
        // When a WinForms accessible object's action name throws, the COM client receives the exception's
        // HRESULT for both the object itself and a child, rather than an empty or stale name.
        DefaultActionAccessibleObject child = new("Child") { DefaultActionException = CreateCallbackException(exceptionType) };
        DefaultActionAccessibleObject parent = new("Parent", child) { DefaultActionException = CreateCallbackException(exceptionType) };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Exception selfException = Assert.ThrowsAny<Exception>(() => client.get_accDefaultAction((int)PInvoke.CHILDID_SELF));
        Assert.Equal(expected, selfException.HResult);
        Exception childException = Assert.ThrowsAny<Exception>(() => client.get_accDefaultAction(1));
        Assert.Equal(expected, childException.HResult);

        Assert.Equal(1, parent.DefaultActionCalls);
        Assert.Equal(1, child.DefaultActionCalls);
    }

    [WinFormsFact]
    public void AccessibleObject_ComClient_LateBound_UsesChildSpecificDefaultAction()
    {
        // A late-bound client that resolves the members by name through IDispatch gets the same child-specific
        // action names and runs the same child-specific actions as an early-bound client.
        DefaultActionAccessibleObject first = new("Expand");
        DefaultActionAccessibleObject second = new("Collapse");
        DefaultActionAccessibleObject parent = new("Parent action", first, second);
        using ComScope<IDispatch> dispatch = ComHelpers.GetComScope<IDispatch>(parent);

        int getId = GetDispatchId(dispatch, "accDefaultAction");
        int doId = GetDispatchId(dispatch, "accDoDefaultAction");
        Assert.NotEqual(getId, doId);

        Assert.Equal("Parent action", InvokeDispatch(dispatch, getId, DISPATCH_FLAGS.DISPATCH_PROPERTYGET, (int)PInvoke.CHILDID_SELF));
        Assert.Equal("Collapse", InvokeDispatch(dispatch, getId, DISPATCH_FLAGS.DISPATCH_PROPERTYGET, 2));
        Assert.Equal(1, parent.DefaultActionCalls);
        Assert.Equal(0, first.DefaultActionCalls);
        Assert.Equal(1, second.DefaultActionCalls);

        Assert.Null(InvokeDispatch(dispatch, doId, DISPATCH_FLAGS.DISPATCH_METHOD, 1));
        Assert.Equal(1, first.DoDefaultActionCalls);
        Assert.Equal(0, second.DoDefaultActionCalls);
        Assert.Equal(0, parent.DoDefaultActionCalls);
    }

    private static int GetDispatchId(ComScope<IDispatch> dispatch, string name)
    {
        int id;
        fixed (char* n = name)
        {
            PWSTR pName = n;
            dispatch.Value->GetIDsOfNames(IID.NULL(), &pName, 1, PInvokeCore.GetThreadLocale(), &id).ThrowOnFailure();
        }

        return id;
    }

    [WinFormsTheory]
    [MemberData(nameof(CallbackExceptions))]
    public void AccessibleObject_ComClient_LateBound_CallbackThrows_ReportsExceptionHResult(string exceptionType, int expected)
    {
        // When a WinForms accessible object's action name or action throws, a late-bound client gets
        // DISP_E_EXCEPTION with the exception's HRESULT in the exception information, for both the object itself
        // and a child, rather than a success code or an empty name.
        DefaultActionAccessibleObject child = new("Child")
        {
            DefaultActionException = CreateCallbackException(exceptionType),
            DoDefaultActionException = CreateCallbackException(exceptionType)
        };

        DefaultActionAccessibleObject parent = new("Parent", child)
        {
            DefaultActionException = CreateCallbackException(exceptionType),
            DoDefaultActionException = CreateCallbackException(exceptionType)
        };

        using ComScope<IDispatch> dispatch = ComHelpers.GetComScope<IDispatch>(parent);
        int getId = GetDispatchId(dispatch, "accDefaultAction");
        int doId = GetDispatchId(dispatch, "accDoDefaultAction");

        foreach (int childId in new[] { (int)PInvoke.CHILDID_SELF, 1 })
        {
            Assert.Equal(
                (HRESULT.DISP_E_EXCEPTION, expected),
                InvokeDispatchFailure(dispatch, getId, DISPATCH_FLAGS.DISPATCH_PROPERTYGET, childId));
            Assert.Equal(
                (HRESULT.DISP_E_EXCEPTION, expected),
                InvokeDispatchFailure(dispatch, doId, DISPATCH_FLAGS.DISPATCH_METHOD, childId));
        }

        Assert.Equal(1, parent.DefaultActionCalls);
        Assert.Equal(1, parent.DoDefaultActionCalls);
        Assert.Equal(1, child.DefaultActionCalls);
        Assert.Equal(1, child.DoDefaultActionCalls);
    }

    [WinFormsFact]
    public void AccessibleObject_ComClient_LateBound_UnknownChildWithoutSystemObject_PreservesComErrorBehavior()
    {
        // Through IDispatch, a child ID that the WinForms server does not own reports no action name, and a
        // request to perform the action fails with DISP_E_EXCEPTION carrying E_NOINTERFACE, without running
        // another object's action.
        DefaultActionAccessibleObject first = new("First");
        DefaultActionAccessibleObject parent = new("Parent action", first);
        using ComScope<IDispatch> dispatch = ComHelpers.GetComScope<IDispatch>(parent);
        int getId = GetDispatchId(dispatch, "accDefaultAction");
        int doId = GetDispatchId(dispatch, "accDoDefaultAction");

        Assert.Null(InvokeDispatch(dispatch, getId, DISPATCH_FLAGS.DISPATCH_PROPERTYGET, 2));
        Assert.Equal(
            (HRESULT.DISP_E_EXCEPTION, (int)HRESULT.E_NOINTERFACE),
            InvokeDispatchFailure(dispatch, doId, DISPATCH_FLAGS.DISPATCH_METHOD, 2));

        Assert.Equal(0, parent.DefaultActionCalls + parent.DoDefaultActionCalls);
        Assert.Equal(0, first.DefaultActionCalls + first.DoDefaultActionCalls);
    }

    private static object? InvokeDispatch(ComScope<IDispatch> dispatch, int id, DISPATCH_FLAGS flags, int child)
    {
        VARIANT argument = (VARIANT)child;
        DISPPARAMS parameters = new() { rgvarg = &argument, cArgs = 1 };
        using VARIANT result = default;
        HRESULT hr = dispatch.Value->Invoke(id, IID.NULL(), PInvokeCore.GetThreadLocale(), flags, &parameters, &result, null, null);
        Assert.Equal(HRESULT.S_OK, hr);
        return result.ToObject();
    }

    private static (HRESULT Result, int ExceptionCode) InvokeDispatchFailure(
        ComScope<IDispatch> dispatch,
        int id,
        DISPATCH_FLAGS flags,
        int child)
    {
        VARIANT argument = (VARIANT)child;
        DISPPARAMS parameters = new() { rgvarg = &argument, cArgs = 1 };
        using VARIANT result = default;
        EXCEPINFO exceptionInfo = default;
        try
        {
            HRESULT hr = dispatch.Value->Invoke(
                id,
                IID.NULL(),
                PInvokeCore.GetThreadLocale(),
                flags,
                &parameters,
                &result,
                &exceptionInfo,
                null);

            return (hr, exceptionInfo.scode);
        }
        finally
        {
            exceptionInfo.bstrSource.Dispose();
            exceptionInfo.bstrDescription.Dispose();
            exceptionInfo.bstrHelpFile.Dispose();
        }
    }

    [WinFormsFact]
    public void AccessibleObject_ComClient_SystemObject_ForwardsUnknownChildAndKeepsOwnAction()
    {
        // A WinForms accessible object backed by the Windows standard accessible object still handles its own
        // default action, while a child ID it does not own is forwarded to the standard object, whose
        // E_INVALIDARG rejection reaches the COM client unchanged.
        using Control control = new();
        StandardBackedAccessibleObject accessibleObject = new("Activate");
        accessibleObject.UseStdAccessibleObjects(control.Handle);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(accessibleObject);

        Assert.Equal("Activate", client.get_accDefaultAction((int)PInvoke.CHILDID_SELF));
        client.accDoDefaultAction((int)PInvoke.CHILDID_SELF);
        Assert.Equal(1, accessibleObject.DoDefaultActionCalls);

        Exception exception = Assert.Throws<ArgumentException>(() => client.accDoDefaultAction(5));
        Assert.Equal((int)HRESULT.E_INVALIDARG, exception.HResult);
        Assert.Equal(1, accessibleObject.DoDefaultActionCalls);
    }

    [WinFormsFact]
    public void AccessibleObject_SystemObjectWithoutAction_BaseMembersReportNoActionWithoutThrowing()
    {
        // The base default action members fall back to the Windows standard accessible object. For a plain
        // window, which has no default action, the name is null and performing the action is a silent no-op,
        // both directly and through a COM client.
        using Control control = new();
        StandardBackedAccessibleObject accessibleObject = new(action: null, useBaseMembers: true);
        accessibleObject.UseStdAccessibleObjects(control.Handle);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(accessibleObject);

        Assert.Null(accessibleObject.DefaultAction);
        accessibleObject.DoDefaultAction();

        Assert.Null(client.get_accDefaultAction((int)PInvoke.CHILDID_SELF));
        client.accDoDefaultAction((int)PInvoke.CHILDID_SELF);
    }

    [WinFormsFact]
    public void AccessibleObject_SystemObjectWithAction_BaseMembersForwardToStandardObject()
    {
        // The base default action members of a WinForms accessible object backed by the Windows standard
        // accessible object of a push button report the standard object's action name through COM, and performing
        // the action through COM presses the button exactly once.
        using Button button = new() { Text = "Press me" };
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        StandardBackedAccessibleObject accessibleObject = new(action: null, useBaseMembers: true);
        accessibleObject.UseStdAccessibleObjects(button.Handle);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(accessibleObject);

        // The expected name is read straight from the standard object, so the test does not depend on the UI language.
        using ComScope<UIA.IAccessible> standard = new(null);
        PInvoke.CreateStdAccessibleObject(
            (HWND)button.Handle,
            (int)OBJECT_IDENTIFIER.OBJID_CLIENT,
            IID.Get<UIA.IAccessible>(),
            standard).ThrowOnFailure();
        using BSTR expected = default;
        standard.Value->get_accDefaultAction((VARIANT)(int)PInvoke.CHILDID_SELF, &expected).ThrowOnFailure();
        Assert.False(string.IsNullOrEmpty(expected.ToString()));

        Assert.Equal(expected.ToString(), client.get_accDefaultAction((int)PInvoke.CHILDID_SELF));

        client.accDoDefaultAction((int)PInvoke.CHILDID_SELF);
        Application.DoEvents();
        Assert.Equal(1, accessibleObject.DoDefaultActionCalls);
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void IAccessible_DefaultAction_MultithreadedApartmentClient()
    {
        // A client running in the multithreaded apartment sees the same action names, child-specific invocation
        // and error results from both a native server and the WinForms server.
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                Assert.Equal(ApartmentState.MTA, Thread.CurrentThread.GetApartmentState());
                using ComObjects com = new();

                ControlledAccessibleServer server = new() { DefaultAction = "Press" };
                IAccessible nativeClient = com.CreateClient(server);
                Assert.Equal("Press", nativeClient.get_accDefaultAction(4));
                nativeClient.accDoDefaultAction(4);
                Assert.Equal(1, server.DoDefaultActionCalls);
                Assert.Equal(4, server.LastChildValue);

                ControlledAccessibleServer failing = new() { DoDefaultActionResult = HRESULT.DISP_E_MEMBERNOTFOUND };
                IAccessible failingClient = com.CreateClient(failing);
                COMException exception = Assert.Throws<COMException>(() => failingClient.accDoDefaultAction(0));
                Assert.Equal((int)HRESULT.DISP_E_MEMBERNOTFOUND, exception.HResult);

                DefaultActionAccessibleObject child = new("Child action");
                DefaultActionAccessibleObject parent = new("Parent action", child);
                IAccessible managedClient = com.CreateClient(parent);
                Assert.Equal("Child action", managedClient.get_accDefaultAction(1));
                managedClient.accDoDefaultAction(1);
                Assert.Equal(1, child.DoDefaultActionCalls);
                Assert.Equal(0, parent.DoDefaultActionCalls);
                Assert.Throws<InvalidCastException>(() => managedClient.accDoDefaultAction(2));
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
    ///  Owns the runtime callable wrappers created by a test and releases them on the creating thread when
    ///  disposed, so server lifetime does not depend on finalization.
    /// </summary>
    private sealed class ComObjects : IDisposable
    {
        private readonly List<object> _objects = [];

        /// <summary>
        ///  Creates a built-in runtime callable wrapper for <paramref name="server"/>'s native IAccessible so
        ///  calls go through the interop wrapper and the COM vtable rather than directly to the managed object.
        /// </summary>
        public IAccessible CreateClient(object server)
        {
            UIA.IAccessible* native = ComHelpers.GetComPointer<UIA.IAccessible>(server);
            try
            {
                object client = Marshal.GetObjectForIUnknown((nint)native);
                Assert.True(Marshal.IsComObject(client));
                _objects.Add(client);
                return (IAccessible)client;
            }
            finally
            {
                native->Release();
            }
        }

        public void Dispose()
        {
            foreach (object value in _objects)
            {
                Marshal.FinalReleaseComObject(value);
            }

            _objects.Clear();
        }
    }

    /// <summary>
    ///  A WinForms accessible object with a fixed action name, optional children and optional failures, which
    ///  counts how often its action name is read and its action is performed.
    /// </summary>
    private class DefaultActionAccessibleObject : AccessibleObject
    {
        private readonly string? _action;
        private readonly AccessibleObject[] _children;

        public DefaultActionAccessibleObject(string? action, params AccessibleObject[] children)
        {
            _action = action;
            _children = children;
        }

        public Exception? DefaultActionException { get; init; }

        public Exception? DoDefaultActionException { get; init; }

        public int DefaultActionCalls { get; private set; }

        public int DoDefaultActionCalls { get; private set; }

        public override string? DefaultAction
        {
            get
            {
                DefaultActionCalls++;
                return DefaultActionException is { } exception ? throw exception : _action;
            }
        }

        public override void DoDefaultAction()
        {
            DoDefaultActionCalls++;
            if (DoDefaultActionException is { } exception)
            {
                throw exception;
            }
        }

        public override int GetChildCount() => _children.Length;

        public override AccessibleObject? GetChild(int index) => index >= 0 && index < _children.Length ? _children[index] : null;
    }

    /// <summary>
    ///  A WinForms accessible object backed by the Windows standard accessible object for a window, which either
    ///  supplies its own action or keeps the base class behavior.
    /// </summary>
    private class StandardBackedAccessibleObject : AccessibleObject
    {
        private readonly string? _action;
        private readonly bool _useBaseMembers;

        public StandardBackedAccessibleObject(string? action, bool useBaseMembers = false)
        {
            _action = action;
            _useBaseMembers = useBaseMembers;
        }

        public int DoDefaultActionCalls { get; private set; }

        public override string? DefaultAction => _useBaseMembers ? base.DefaultAction : _action;

        public override void DoDefaultAction()
        {
            DoDefaultActionCalls++;
            if (_useBaseMembers)
            {
                base.DoDefaultAction();
            }
        }

        public new void UseStdAccessibleObjects(IntPtr handle) => base.UseStdAccessibleObjects(handle);
    }

    /// <summary>
    ///  A native IAccessible server whose default action answers are fully controlled by the test.
    /// </summary>
    private class ControlledAccessibleServer :
        UIA.IAccessible.Interface,
        IDispatch.Interface,
        IManagedWrapper<UIA.IAccessible, IDispatch>
    {
        public string? DefaultAction { get; init; }

        public HRESULT DefaultActionResult { get; init; } = HRESULT.S_OK;

        public HRESULT DoDefaultActionResult { get; init; } = HRESULT.S_OK;

        public int DefaultActionCalls { get; private set; }

        public int DoDefaultActionCalls { get; private set; }

        public VARENUM LastChildType { get; private set; }

        public int LastChildValue { get; private set; }

        private void RecordChild(VARIANT varChild)
        {
            LastChildType = varChild.vt;
            LastChildValue = varChild.vt switch
            {
                VARENUM.VT_I4 or VARENUM.VT_INT => varChild.data.intVal,
                VARENUM.VT_I2 => varChild.data.iVal,
                VARENUM.VT_ERROR => varChild.data.scode,
                _ => 0
            };
        }

        HRESULT UIA.IAccessible.Interface.get_accDefaultAction(VARIANT varChild, BSTR* pszDefaultAction)
        {
            if (pszDefaultAction is null)
            {
                return HRESULT.E_POINTER;
            }

            DefaultActionCalls++;
            RecordChild(varChild);
            *pszDefaultAction = DefaultActionResult == HRESULT.S_OK ? new(DefaultAction) : default;
            return DefaultActionResult;
        }

        HRESULT UIA.IAccessible.Interface.accDoDefaultAction(VARIANT varChild)
        {
            DoDefaultActionCalls++;
            RecordChild(varChild);
            return DoDefaultActionResult;
        }

        HRESULT UIA.IAccessible.Interface.get_accParent(IDispatch** ppdispParent) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accChildCount(int* pcountChildren) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accChild(VARIANT varChild, IDispatch** ppdispChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accHitTest(int xLeft, int yTop, VARIANT* pvarChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accLocation(int* pxLeft, int* pyTop, int* pcxWidth, int* pcyHeight, VARIANT varChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accNavigate(int navDir, VARIANT varStart, VARIANT* pvarEndUpAt) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accSelect(int flagsSelect, VARIANT varChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accDescription(VARIANT varChild, BSTR* pszDescription) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accFocus(VARIANT* pvarChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accHelp(VARIANT varChild, BSTR* pszHelp) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accHelpTopic(BSTR* pszHelpFile, VARIANT varChild, int* pidTopic) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accKeyboardShortcut(VARIANT varChild, BSTR* pszKeyboardShortcut) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accName(VARIANT varChild, BSTR* pszName) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accRole(VARIANT varChild, VARIANT* pvarRole) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accSelection(VARIANT* pvarChildren) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accState(VARIANT varChild, VARIANT* pvarState) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accValue(VARIANT varChild, BSTR* pszValue) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.put_accName(VARIANT varChild, BSTR szName) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.put_accValue(VARIANT varChild, BSTR szValue) => HRESULT.E_NOTIMPL;

        HRESULT IDispatch.Interface.GetTypeInfoCount(uint* pctinfo) => HRESULT.E_NOTIMPL;

        HRESULT IDispatch.Interface.GetTypeInfo(uint iTInfo, uint lcid, ITypeInfo** ppTInfo) => HRESULT.E_NOTIMPL;

        HRESULT IDispatch.Interface.GetIDsOfNames(Guid* riid, PWSTR* rgszNames, uint cNames, uint lcid, int* rgDispId) => HRESULT.E_NOTIMPL;

        HRESULT IDispatch.Interface.Invoke(
            int dispIdMember,
            Guid* riid,
            uint lcid,
            DISPATCH_FLAGS dwFlags,
            DISPPARAMS* pDispParams,
            VARIANT* pVarResult,
            EXCEPINFO* pExcepInfo,
            uint* pArgErr) => HRESULT.E_NOTIMPL;
    }
}
