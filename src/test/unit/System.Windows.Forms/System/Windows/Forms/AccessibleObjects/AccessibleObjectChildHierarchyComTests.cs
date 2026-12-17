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
///  Exercises the parent, child and child count members of the <see cref="IAccessible"/> interop
///  wrapper across a real COM boundary, using both a controlled native server and the WinForms server.
/// </summary>
public unsafe class AccessibleObjectChildHierarchyComTests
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
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    public void IAccessible_accChildCount_ReturnsServerCount(int count)
    {
        // A COM client asking for the child count receives exactly the count reported by the server.
        ControlledAccessibleServer server = new() { ChildCount = count };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Equal(count, client.accChildCount);
        Assert.Equal(1, server.ChildCountCalls);
    }

    [WinFormsTheory]
    [MemberData(nameof(ServerFailures))]
    public void IAccessible_accChildCount_ServerFailure_Throws(int hr, Type exceptionType)
    {
        // A failing child count request surfaces the server's HRESULT instead of a fabricated count.
        ControlledAccessibleServer server = new() { ChildCountResult = (HRESULT)hr };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Exception exception = Assert.Throws(exceptionType, () => client.accChildCount);
        Assert.Equal(hr, exception.HResult);
    }

    [WinFormsFact]
    public void IAccessible_accParent_ReturnsParentObject()
    {
        // The parent arrives as a COM object that is the server's parent and is itself navigable.
        ControlledAccessibleServer parent = new() { ChildCount = 3 };
        ControlledAccessibleServer server = new() { Parent = parent };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        object? result = com.Track(client.accParent);

        Assert.NotNull(result);
        Assert.True(Marshal.IsComObject(result));
        AssertSameComIdentity(parent, result);
        Assert.Equal(3, ((IAccessible)result).accChildCount);
    }

    [WinFormsFact]
    public void IAccessible_accParent_NoParent_ReturnsNull()
    {
        // A root server reports no parent with S_FALSE and a null parent; the client sees null rather than an error.
        ControlledAccessibleServer server = new() { ParentResult = HRESULT.S_FALSE };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Null(com.Track(client.accParent));
    }

    [WinFormsTheory]
    [MemberData(nameof(ServerFailures))]
    public void IAccessible_accParent_ServerFailure_Throws(int hr, Type exceptionType)
    {
        // A failing parent request surfaces the server's HRESULT.
        ControlledAccessibleServer server = new() { ParentResult = (HRESULT)hr };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Exception exception = Assert.Throws(exceptionType, () => com.Track(client.accParent));
        Assert.Equal(hr, exception.HResult);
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
    public void IAccessible_get_accChild_PassesChildIdVariantToServer(string childId, int expectedType, int expectedValue)
    {
        // The managed child argument is delivered to the server as the expected VARIANT: self, an explicit
        // child ID, an empty argument, or an explicit Missing.Value marker, which COM receives as the "parameter
        // not found" error that late-bound callers use for an omitted optional argument.
        ControlledAccessibleServer server = new();
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        com.Track(client.get_accChild(ToChildArgument(childId)));

        Assert.Equal(1, server.ChildCalls);
        Assert.Equal((VARENUM)expectedType, server.LastChildType);
        Assert.Equal(expectedValue, server.LastChildValue);
    }

    [WinFormsFact]
    public void IAccessible_get_accChild_Self_ReturnsServerObject()
    {
        // Asking for CHILDID_SELF returns the server's own object.
        ControlledAccessibleServer server = new();
        server.Children[(int)PInvoke.CHILDID_SELF] = server;
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        object? result = com.Track(client.get_accChild((int)PInvoke.CHILDID_SELF));

        Assert.NotNull(result);
        AssertSameComIdentity(server, result);
    }

    [WinFormsFact]
    public void IAccessible_get_accChild_FullChild_ReturnsChildObject()
    {
        // A child that is a full accessible object is returned as its own COM object for the matching child ID.
        ControlledAccessibleServer first = new() { ChildCount = 4 };
        ControlledAccessibleServer second = new() { ChildCount = 5 };
        ControlledAccessibleServer server = new() { ChildCount = 2 };
        server.Children[1] = first;
        server.Children[2] = second;
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        object? firstResult = com.Track(client.get_accChild(1));
        object? secondResult = com.Track(client.get_accChild(2));

        Assert.NotNull(firstResult);
        Assert.NotNull(secondResult);
        AssertSameComIdentity(first, firstResult);
        AssertSameComIdentity(second, secondResult);
        Assert.Equal(4, ((IAccessible)firstResult).accChildCount);
        Assert.Equal(5, ((IAccessible)secondResult).accChildCount);
    }

    [WinFormsFact]
    public void IAccessible_get_accChild_SimpleElement_ReturnsNullWhileFullChildReturnsObject()
    {
        // A simple element child has no object of its own: the server returns S_FALSE and the client keeps
        // addressing it through its parent with the child ID. A sibling that is a full object is still returned.
        ControlledAccessibleServer full = new() { ChildCount = 2 };
        ControlledAccessibleServer server = new() { ChildCount = 2, UnknownChildResult = HRESULT.E_INVALIDARG };
        server.SimpleChildren.Add(1);
        server.Children[2] = full;
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Null(com.Track(client.get_accChild(1)));
        object? fullResult = com.Track(client.get_accChild(2));
        Assert.NotNull(fullResult);
        AssertSameComIdentity(full, fullResult);
        Assert.Equal(2, server.ChildCalls);
    }

    [WinFormsTheory]
    [MemberData(nameof(ServerFailures))]
    public void IAccessible_get_accChild_InvalidChild_ThrowsServerError(int hr, Type exceptionType)
    {
        // An invalid child ID surfaces the error chosen by the server, including server-defined HRESULTs,
        // while a valid child ID on the same server still succeeds.
        ControlledAccessibleServer child = new();
        ControlledAccessibleServer server = new() { ChildCount = 1, UnknownChildResult = (HRESULT)hr };
        server.Children[1] = child;
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        object? validResult = com.Track(client.get_accChild(1));
        Assert.NotNull(validResult);
        AssertSameComIdentity(child, validResult);

        Exception exception = Assert.Throws(exceptionType, () => com.Track(client.get_accChild(5)));
        Assert.Equal(hr, exception.HResult);
        Assert.Equal(5, server.LastChildValue);
    }

    public static TheoryData<int, Type> ServerFailures() => new()
    {
        { (int)HRESULT.E_INVALIDARG, typeof(ArgumentException) },
        { (int)HRESULT.E_FAIL, typeof(COMException) },
        { ServerDefinedError, typeof(COMException) },
    };

    [WinFormsTheory]
    [InlineData("0")]
    [InlineData(Empty)]
    [InlineData(MissingMarker)]
    [InlineData(MissingAsInt)]
    public void AccessibleObject_ComClient_get_accChild_SelfIds_ReturnSelf(string childId)
    {
        // Through COM, the WinForms server treats CHILDID_SELF, an empty argument and the "parameter not found"
        // marker, whether it arrives as an error VARIANT or as a plain integer, as a request for itself.
        HierarchyAccessibleObject parent = new();
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        object? result = com.Track(client.get_accChild(ToChildArgument(childId)));

        Assert.NotNull(result);
        AssertSameComIdentity(parent, result);
    }

    [WinFormsFact]
    public void AccessibleObject_ComClient_ReturnsParentChildrenAndCount()
    {
        // Through COM, the WinForms server reports its child count, returns its children by one-based child ID,
        // returns null for IDs outside its children and reports each child's parent.
        HierarchyAccessibleObject parent = new();
        HierarchyAccessibleObject first = new() { Owner = parent };
        HierarchyAccessibleObject second = new() { Owner = parent };
        parent.Items.Add(first);
        parent.Items.Add(second);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Assert.Equal(2, client.accChildCount);

        object? firstResult = com.Track(client.get_accChild(1));
        object? secondResult = com.Track(client.get_accChild(2));
        Assert.NotNull(firstResult);
        Assert.NotNull(secondResult);
        AssertSameComIdentity(first, firstResult);
        AssertSameComIdentity(second, secondResult);

        Assert.Null(com.Track(client.get_accChild(3)));
        Assert.Null(com.Track(client.get_accChild(-1)));

        object? parentResult = com.Track(((IAccessible)secondResult).accParent);
        Assert.NotNull(parentResult);
        AssertSameComIdentity(parent, parentResult);
        Assert.Null(com.Track(client.accParent));
    }

    [Fact]
    public void IAccessible_ChildHierarchy_MultithreadedApartmentClient()
    {
        // A client running in the multithreaded apartment sees the same count, parent and child results.
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                Assert.Equal(ApartmentState.MTA, Thread.CurrentThread.GetApartmentState());
                ControlledAccessibleServer parent = new();
                ControlledAccessibleServer child = new() { ChildCount = 6 };
                ControlledAccessibleServer server = new() { ChildCount = 1, Parent = parent, UnknownChildResult = HRESULT.E_INVALIDARG };
                server.Children[1] = child;
                using ComObjects com = new();
                IAccessible client = com.CreateClient(server);

                Assert.Equal(1, client.accChildCount);
                object? parentResult = com.Track(client.accParent);
                Assert.NotNull(parentResult);
                AssertSameComIdentity(parent, parentResult);
                object? childResult = com.Track(client.get_accChild(1));
                Assert.NotNull(childResult);
                AssertSameComIdentity(child, childResult);
                Assert.Equal(6, ((IAccessible)childResult).accChildCount);
                Assert.Throws<ArgumentException>(() => com.Track(client.get_accChild(2)));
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
        private readonly HashSet<object> _objects = new(ReferenceEqualityComparer.Instance);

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
                Track(client);
                return (IAccessible)client;
            }
            finally
            {
                native->Release();
            }
        }

        public object? Track(object? value)
        {
            if (value is not null && Marshal.IsComObject(value))
            {
                _objects.Add(value);
            }

            return value;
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

    private static void AssertSameComIdentity(object expectedServer, object actual)
    {
        Assert.True(Marshal.IsComObject(actual));
        using var expected = ComHelpers.GetComScope<IUnknown>(expectedServer);
        nint actualUnknown = Marshal.GetIUnknownForObject(actual);
        try
        {
            Assert.Equal((nint)expected.Value, actualUnknown);
        }
        finally
        {
            Marshal.Release(actualUnknown);
        }
    }

    private class HierarchyAccessibleObject : AccessibleObject
    {
        public AccessibleObject? Owner { get; init; }

        public List<AccessibleObject> Items { get; } = [];

        public override AccessibleObject? Parent => Owner;

        public override int GetChildCount() => Items.Count;

        public override AccessibleObject? GetChild(int index) => index >= 0 && index < Items.Count ? Items[index] : null;
    }

    /// <summary>
    ///  A native IAccessible server whose parent, child and child count answers are fully controlled by the test.
    /// </summary>
    private class ControlledAccessibleServer :
        UIA.IAccessible.Interface,
        IDispatch.Interface,
        IManagedWrapper<UIA.IAccessible, IDispatch>
    {
        public int ChildCount { get; init; }

        public HRESULT ChildCountResult { get; init; } = HRESULT.S_OK;

        public ControlledAccessibleServer? Parent { get; init; }

        public HRESULT ParentResult { get; init; } = HRESULT.S_OK;

        public Dictionary<int, ControlledAccessibleServer> Children { get; } = [];

        public HashSet<int> SimpleChildren { get; } = [];

        public HRESULT UnknownChildResult { get; init; } = HRESULT.S_OK;

        public int ChildCountCalls { get; private set; }

        public int ChildCalls { get; private set; }

        public VARENUM LastChildType { get; private set; }

        public int LastChildValue { get; private set; }

        HRESULT UIA.IAccessible.Interface.get_accParent(IDispatch** ppdispParent)
        {
            if (ppdispParent is null)
            {
                return HRESULT.E_POINTER;
            }

            *ppdispParent = ParentResult.Succeeded && Parent is not null
                ? ComHelpers.GetComPointer<IDispatch>(Parent)
                : null;

            return ParentResult;
        }

        HRESULT UIA.IAccessible.Interface.get_accChildCount(int* pcountChildren)
        {
            if (pcountChildren is null)
            {
                return HRESULT.E_POINTER;
            }

            ChildCountCalls++;
            *pcountChildren = ChildCountResult.Succeeded ? ChildCount : 0;
            return ChildCountResult;
        }

        HRESULT UIA.IAccessible.Interface.get_accChild(VARIANT varChild, IDispatch** ppdispChild)
        {
            if (ppdispChild is null)
            {
                return HRESULT.E_POINTER;
            }

            ChildCalls++;
            LastChildType = varChild.vt;
            LastChildValue = varChild.vt switch
            {
                VARENUM.VT_I4 or VARENUM.VT_INT => varChild.data.intVal,
                VARENUM.VT_I2 => varChild.data.iVal,
                VARENUM.VT_ERROR => varChild.data.scode,
                _ => 0
            };

            *ppdispChild = null;
            if (varChild.vt is VARENUM.VT_I4 or VARENUM.VT_INT)
            {
                if (Children.TryGetValue(varChild.data.intVal, out ControlledAccessibleServer? child))
                {
                    *ppdispChild = ComHelpers.GetComPointer<IDispatch>(child);
                    return HRESULT.S_OK;
                }

                if (SimpleChildren.Contains(varChild.data.intVal))
                {
                    return HRESULT.S_FALSE;
                }
            }

            return UnknownChildResult;
        }

        HRESULT UIA.IAccessible.Interface.accDoDefaultAction(VARIANT varChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accHitTest(int xLeft, int yTop, VARIANT* pvarChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accLocation(int* pxLeft, int* pyTop, int* pcxWidth, int* pcyHeight, VARIANT varChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accNavigate(int navDir, VARIANT varStart, VARIANT* pvarEndUpAt) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accSelect(int flagsSelect, VARIANT varChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accDefaultAction(VARIANT varChild, BSTR* pszDefaultAction) => HRESULT.E_NOTIMPL;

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
