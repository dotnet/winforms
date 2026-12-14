// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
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
///  Exercises <see cref="IAccessible.accLocation"/> across a real COM boundary, using both a controlled native
///  server and the WinForms <see cref="AccessibleObject"/> server.
/// </summary>
public unsafe class AccessibleObjectLocationComTests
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

    private static Rectangle GetLocation(IAccessible client, object childId)
    {
        client.accLocation(out int left, out int top, out int width, out int height, childId);
        return new Rectangle(left, top, width, height);
    }

    /// <summary>
    ///  Calls accLocation through the native vtable with distinct nonzero values in the four out slots, so a
    ///  result of zero proves the server wrote it.
    /// </summary>
    private static (HRESULT Result, Rectangle Location) GetNativeLocation(AccessibleObject server, VARIANT childId)
    {
        using ComScope<UIA.IAccessible> native = ComHelpers.GetComScope<UIA.IAccessible>(server);
        int left = 0x11111111, top = 0x22222222, width = 0x33333333, height = 0x44444444;
        HRESULT hr = native.Value->accLocation(&left, &top, &width, &height, childId);
        return (hr, new Rectangle(left, top, width, height));
    }

    public static TheoryData<int, int, int, int> ScreenRectangles() => new()
    {
        // Empty rectangle at the screen origin.
        { 0, 0, 0, 0 },
        // Primary monitor.
        { 10, 20, 300, 400 },
        // Monitor to the left of the primary monitor.
        { -1920, 0, 1920, 1080 },
        // Monitor above and to the left of the primary monitor.
        { -1280, -1024, 1280, 1024 },
        // Monitor to the right of and partially above the primary monitor.
        { 3840, -360, 2560, 1440 },
        // Zero-size object on a negative monitor.
        { -5, -7, 0, 0 },
        // Extreme coordinates must not be clamped or sign-converted.
        { int.MinValue, int.MinValue, int.MaxValue, int.MaxValue },
        { int.MaxValue, -1, 1, 0 },
    };

    [WinFormsTheory]
    [MemberData(nameof(ScreenRectangles))]
    public void IAccessible_accLocation_ReturnsServerBoundsExactly(int left, int top, int width, int height)
    {
        // The four out values written by a native server reach the COM client unchanged, including negative
        // coordinates of monitors left of or above the primary monitor, zero sizes and extreme values.
        LocationServer server = new() { Location = new(left, top, width, height) };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Equal(new Rectangle(left, top, width, height), GetLocation(client, (int)PInvoke.CHILDID_SELF));
        Assert.Equal(1, server.LocationCalls);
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
    public void IAccessible_accLocation_PassesChildIdVariantToServer(string childId, int expectedType, int expectedValue)
    {
        // The child argument of a location request reaches the server as the expected VARIANT, so the server can
        // answer for the requested child, and the bounds for that child are returned.
        LocationServer server = new() { Location = new(-800, -600, 40, 30) };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Equal(new Rectangle(-800, -600, 40, 30), GetLocation(client, ToChildArgument(childId)));

        Assert.Equal(1, server.LocationCalls);
        Assert.Equal((VARENUM)expectedType, server.LastChildType);
        Assert.Equal(expectedValue, server.LastChildValue);
    }

    [WinFormsFact]
    public void IAccessible_accLocation_ServerReturnsSFalse_ReturnsBoundsWithoutError()
    {
        // S_FALSE is a success code, so a server that answers with it still delivers its four out values and the
        // client does not see an error.
        LocationServer server = new() { Location = new(-3, -4, 0, 0), LocationResult = HRESULT.S_FALSE };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Equal(new Rectangle(-3, -4, 0, 0), GetLocation(client, 5));
        Assert.Equal(1, server.LocationCalls);
        Assert.Equal(5, server.LastChildValue);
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
    public void IAccessible_accLocation_ServerFailure_ThrowsServerHResult(int hr, Type exceptionType)
    {
        // A server that has no location for the object, rejects the child or fails in any other way surfaces that
        // exact HRESULT to the client instead of a fabricated rectangle.
        LocationServer server = new() { Location = new(1, 2, 3, 4), LocationResult = (HRESULT)hr };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Exception exception = Assert.Throws(exceptionType, () => GetLocation(client, 7));
        Assert.Equal(hr, exception.HResult);
        Assert.Equal(1, server.LocationCalls);
        Assert.Equal(7, server.LastChildValue);
    }

    [WinFormsTheory]
    [InlineData("0")]
    [InlineData(Empty)]
    [InlineData(MissingMarker)]
    [InlineData(MissingAsInt)]
    [InlineData(ShortTwo)]
    public void AccessibleObject_ComClient_SelfIds_ReturnOwnBounds(string childId)
    {
        // Through COM, the WinForms server treats CHILDID_SELF, an empty argument, the "parameter not found"
        // marker (as an error VARIANT or a plain integer) and any child argument that is not an integer as a
        // request for itself: it reports its own bounds and never reads a child's bounds.
        LocationAccessibleObject child = new(new(10, 10, 5, 5));
        LocationAccessibleObject parent = new(new(-2560, -300, 800, 600), child, new LocationAccessibleObject(new(1, 1, 1, 1)));
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Assert.Equal(new Rectangle(-2560, -300, 800, 600), GetLocation(client, ToChildArgument(childId)));

        Assert.Equal(1, parent.BoundsCalls);
        Assert.Equal(0, child.BoundsCalls);
    }

    public static TheoryData<int, int, int, int> WinFormsServerRectangles() => new()
    {
        { -1920, -1080, 1920, 1080 },
        { -5, -7, 0, 0 },
        { 0, 0, 0, 0 },
        { int.MinValue, int.MinValue, 0, 0 },
        { int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue },
    };

    [WinFormsTheory]
    [MemberData(nameof(WinFormsServerRectangles))]
    public void AccessibleObject_ComClient_PreservesBoundsOfSelfAndChild(int left, int top, int width, int height)
    {
        // The WinForms server writes its own bounds and a child's bounds into the four out values unchanged, so a
        // COM client sees negative coordinates, zero sizes and extreme values exactly as the objects report them.
        Rectangle bounds = new(left, top, width, height);
        LocationAccessibleObject child = new(bounds);
        LocationAccessibleObject parent = new(bounds, child);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Assert.Equal(bounds, GetLocation(client, (int)PInvoke.CHILDID_SELF));
        Assert.Equal(bounds, GetLocation(client, 1));
        Assert.Equal(1, parent.BoundsCalls);
        Assert.Equal(1, child.BoundsCalls);
    }

    [WinFormsFact]
    public void AccessibleObject_ComClient_ChildIds_ReturnThatChildsBounds()
    {
        // Through COM, a one-based child ID addresses exactly that child of the WinForms server, so each child on
        // a different monitor reports its own bounds and the parent's bounds are never read.
        LocationAccessibleObject left = new(new(-1900, 100, 50, 20));
        LocationAccessibleObject above = new(new(200, -900, 0, 0));
        LocationAccessibleObject parent = new(new(0, 0, 10, 10), left, above);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Assert.Equal(new Rectangle(200, -900, 0, 0), GetLocation(client, 2));
        Assert.Equal(new Rectangle(-1900, 100, 50, 20), GetLocation(client, 1));

        // A native client may also tag the child ID as VT_INT rather than VT_I4.
        (HRESULT hr, Rectangle location) = GetNativeLocation(parent, new VARIANT { vt = VARENUM.VT_INT, data = new() { intVal = 2 } });
        Assert.Equal(HRESULT.S_OK, hr);
        Assert.Equal(new Rectangle(200, -900, 0, 0), location);

        Assert.Equal(1, left.BoundsCalls);
        Assert.Equal(2, above.BoundsCalls);
        Assert.Equal(0, parent.BoundsCalls);
    }

    [WinFormsTheory]
    [InlineData(3)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void AccessibleObject_ComClient_UnknownChildWithoutSystemObject_ReturnsEmptyBounds(int childId)
    {
        // A child ID that the WinForms server does not own, on a server that has no system accessible object to
        // fall back to, succeeds with an empty rectangle rather than another object's bounds or stale values.
        LocationAccessibleObject first = new(new(-10, -10, 5, 5));
        LocationAccessibleObject second = new(new(-20, -20, 5, 5));
        LocationAccessibleObject parent = new(new(-30, -30, 5, 5), first, second);

        (HRESULT hr, Rectangle location) = GetNativeLocation(parent, (VARIANT)childId);

        Assert.Equal(HRESULT.S_OK, hr);
        Assert.Equal(Rectangle.Empty, location);
        Assert.Equal(0, parent.BoundsCalls);
        Assert.Equal(0, first.BoundsCalls);
        Assert.Equal(0, second.BoundsCalls);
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
        nameof(InvalidOperationException) => new InvalidOperationException("Bounds are unavailable."),
        nameof(NotSupportedException) => new NotSupportedException("Bounds are not supported."),
        nameof(ServerDefinedException) => new ServerDefinedException(),
        _ => throw new ArgumentOutOfRangeException(nameof(exceptionType))
    };

    private sealed class ServerDefinedException : Exception
    {
        public ServerDefinedException() : base("Server-defined failure.") => HResult = ServerDefinedError;
    }

    [WinFormsTheory]
    [MemberData(nameof(CallbackExceptions))]
    public void AccessibleObject_ComClient_BoundsThrows_ReturnsExceptionHResult(string exceptionType, int expected)
    {
        // When a WinForms accessible object's bounds throw, the COM client receives the exception's HRESULT for
        // both the object itself and a child, rather than an empty or stale rectangle.
        LocationAccessibleObject child = new(new(1, 2, 3, 4)) { BoundsException = CreateCallbackException(exceptionType) };
        LocationAccessibleObject parent = new(new(5, 6, 7, 8), child) { BoundsException = CreateCallbackException(exceptionType) };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(parent);

        Exception selfException = Assert.ThrowsAny<Exception>(() => GetLocation(client, (int)PInvoke.CHILDID_SELF));
        Assert.Equal(expected, selfException.HResult);
        Exception childException = Assert.ThrowsAny<Exception>(() => GetLocation(client, 1));
        Assert.Equal(expected, childException.HResult);

        Assert.Equal(1, parent.BoundsCalls);
        Assert.Equal(1, child.BoundsCalls);
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AccessibleObject_NativeClient_NullOutPointer_ReturnsEPointerWithoutWriting(int nullIndex)
    {
        // A native client that passes a null pointer for any of the four out values gets E_POINTER, and the
        // server neither reads its bounds nor writes through the remaining pointers.
        LocationAccessibleObject accessibleObject = new(new(-1, -2, 3, 4));
        using ComScope<UIA.IAccessible> native = ComHelpers.GetComScope<UIA.IAccessible>(accessibleObject);

        const int Sentinel = 0x5A5A5A5A;
        int* values = stackalloc int[4] { Sentinel, Sentinel, Sentinel, Sentinel };
        int*[] pointers = [values, values + 1, values + 2, values + 3];
        pointers[nullIndex] = null;

        HRESULT hr = native.Value->accLocation(pointers[0], pointers[1], pointers[2], pointers[3], (VARIANT)(int)PInvoke.CHILDID_SELF);

        Assert.Equal(HRESULT.E_POINTER, hr);
        Assert.Equal(0, accessibleObject.BoundsCalls);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(Sentinel, values[i]);
        }
    }

    [WinFormsFact]
    public void AccessibleObject_ComClient_LateBound_ReturnsBoundsThroughByRefArguments()
    {
        // A late-bound client that resolves accLocation by name through IDispatch and passes the four out values
        // as by-reference integers receives the same negative, child-specific bounds as an early-bound client.
        LocationAccessibleObject child = new(new(-3000, -50, 0, 0));
        LocationAccessibleObject parent = new(new(-1024, -768, 1024, 768), child);
        using ComScope<IDispatch> dispatch = ComHelpers.GetComScope<IDispatch>(parent);
        int locationId = GetDispatchId(dispatch, "accLocation");

        Assert.Equal(new Rectangle(-1024, -768, 1024, 768), InvokeLocation(dispatch, locationId, (int)PInvoke.CHILDID_SELF));
        Assert.Equal(new Rectangle(-3000, -50, 0, 0), InvokeLocation(dispatch, locationId, 1));
        Assert.Equal(1, parent.BoundsCalls);
        Assert.Equal(1, child.BoundsCalls);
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

    private static Rectangle InvokeLocation(ComScope<IDispatch> dispatch, int id, int child)
    {
        int left = 0x11111111, top = 0x22222222, width = 0x33333333, height = 0x44444444;

        // IDispatch arguments are passed in reverse order.
        VARIANT* arguments = stackalloc VARIANT[5];
        arguments[0] = (VARIANT)child;
        arguments[1] = new() { vt = VARENUM.VT_I4 | VARENUM.VT_BYREF, data = new() { byref = &height } };
        arguments[2] = new() { vt = VARENUM.VT_I4 | VARENUM.VT_BYREF, data = new() { byref = &width } };
        arguments[3] = new() { vt = VARENUM.VT_I4 | VARENUM.VT_BYREF, data = new() { byref = &top } };
        arguments[4] = new() { vt = VARENUM.VT_I4 | VARENUM.VT_BYREF, data = new() { byref = &left } };
        DISPPARAMS parameters = new() { rgvarg = arguments, cArgs = 5 };

        using VARIANT result = default;
        HRESULT hr = dispatch.Value->Invoke(
            id,
            IID.NULL(),
            PInvokeCore.GetThreadLocale(),
            DISPATCH_FLAGS.DISPATCH_METHOD,
            &parameters,
            &result,
            null,
            null);

        Assert.Equal(HRESULT.S_OK, hr);
        Assert.Equal(VARENUM.VT_EMPTY, result.vt);
        return new Rectangle(left, top, width, height);
    }

    [WinFormsTheory]
    [InlineData(0, 0)]
    [InlineData(150, 60)]
    public void AccessibleObject_ComClient_SystemObject_ReportsScreenBoundsAndForwardsUnknownChild(int width, int height)
    {
        // A WinForms accessible object backed by the Windows standard accessible object of a window placed on a
        // monitor with negative coordinates reports the window's client area in screen coordinates, including a
        // zero-size area, and a child ID it does not own is forwarded to the standard object, whose E_INVALIDARG
        // rejection reaches the COM client unchanged.
        using Form form = new()
        {
            StartPosition = FormStartPosition.Manual,
            Location = new(-3000, -2000),
            Size = new(400, 300)
        };
        using Control control = new() { Location = new(20, 30), Size = new(width, height) };
        form.Controls.Add(control);
        Assert.NotEqual(0, form.Handle);
        Assert.NotEqual(0, control.Handle);
        Assert.Equal(form.HWND, PInvoke.GetParent(control));
        Assert.False(form.Visible);

        StandardBackedAccessibleObject accessibleObject = new();
        accessibleObject.UseStdAccessibleObjects(control.Handle);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(accessibleObject);

        Rectangle expected = control.RectangleToScreen(control.ClientRectangle);
        Assert.True(expected.X < 0);
        Assert.True(expected.Y < 0);
        Assert.Equal(new Size(width, height), expected.Size);

        Assert.Equal(expected, GetLocation(client, (int)PInvoke.CHILDID_SELF));

        Exception exception = Assert.Throws<ArgumentException>(() => GetLocation(client, 5));
        Assert.Equal((int)HRESULT.E_INVALIDARG, exception.HResult);
    }

    [WinFormsFact]
    public void AccessibleObject_ComClient_SystemObject_ForwardsUnknownChildToStandardObjectChild()
    {
        // A child ID that the WinForms object does not own is answered by the Windows standard accessible object,
        // so for a list box on a negative monitor the client receives the requested item's screen rectangle,
        // distinct from the list box itself.
        using Form form = new()
        {
            StartPosition = FormStartPosition.Manual,
            Location = new(-3000, -2000),
            Size = new(400, 300)
        };
        using ListBox listBox = new() { Location = new(10, 10), Size = new(200, 150), IntegralHeight = false };
        listBox.Items.AddRange("first", "second", "third");
        form.Controls.Add(listBox);
        Assert.NotEqual(0, form.Handle);
        Assert.NotEqual(0, listBox.Handle);
        Assert.Equal(form.HWND, PInvoke.GetParent(listBox));

        StandardBackedAccessibleObject accessibleObject = new();
        accessibleObject.UseStdAccessibleObjects(listBox.Handle);
        Assert.Null(accessibleObject.GetChild(1));
        using ComObjects com = new();
        IAccessible client = com.CreateClient(accessibleObject);

        Rectangle expected = listBox.RectangleToScreen(listBox.GetItemRectangle(1));
        Assert.True(expected.X < 0);
        Assert.True(expected.Y < 0);
        Assert.False(expected.IsEmpty);
        Assert.NotEqual(listBox.RectangleToScreen(listBox.ClientRectangle), expected);

        Assert.Equal(expected, GetLocation(client, 2));
    }

    [WinFormsFact]
    public void AccessibleObject_ComClient_NonClientObject_ForwardsToStandardWindowObject()
    {
        // A WinForms accessible object that represents the non-client area of a window ignores its own bounds and
        // reports the standard window object's rectangle, which for a window on a negative monitor is the
        // whole window, including its frame, in negative screen coordinates.
        using Form form = new()
        {
            StartPosition = FormStartPosition.Manual,
            Location = new(-2500, -1500),
            Size = new(320, 240)
        };
        Assert.NotEqual(0, form.Handle);

        LocationAccessibleObject accessibleObject = new(new(1, 2, 3, 4))
        {
            AccessibleObjectId = (int)OBJECT_IDENTIFIER.OBJID_WINDOW
        };
        accessibleObject.UseStdAccessibleObjects(form.Handle, (int)OBJECT_IDENTIFIER.OBJID_WINDOW);
        using ComObjects com = new();
        IAccessible client = com.CreateClient(accessibleObject);

        Assert.True(PInvokeCore.GetWindowRect(form, out RECT windowRect));
        Rectangle expected = windowRect;
        Assert.True(expected.X < 0);
        Assert.True(expected.Y < 0);

        Assert.Equal(expected, GetLocation(client, (int)PInvoke.CHILDID_SELF));
        Assert.Equal(0, accessibleObject.BoundsCalls);
    }

    [Fact]
    public void IAccessible_accLocation_MultithreadedApartmentClient()
    {
        // A client running in the multithreaded apartment receives the same negative and zero-size bounds and the
        // same error results from both a native server and the WinForms server.
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                Assert.Equal(ApartmentState.MTA, Thread.CurrentThread.GetApartmentState());
                using ComObjects com = new();

                LocationServer server = new() { Location = new(-1920, -1080, 0, 0) };
                IAccessible nativeClient = com.CreateClient(server);
                Assert.Equal(new Rectangle(-1920, -1080, 0, 0), GetLocation(nativeClient, 4));
                Assert.Equal(4, server.LastChildValue);

                LocationServer failing = new() { LocationResult = HRESULT.DISP_E_MEMBERNOTFOUND };
                IAccessible failingClient = com.CreateClient(failing);
                COMException exception = Assert.Throws<COMException>(() => GetLocation(failingClient, 0));
                Assert.Equal((int)HRESULT.DISP_E_MEMBERNOTFOUND, exception.HResult);

                LocationAccessibleObject child = new(new(-640, -480, 64, 48));
                LocationAccessibleObject parent = new(new(-1, -1, 0, 0), child);
                IAccessible managedClient = com.CreateClient(parent);
                Assert.Equal(new Rectangle(-1, -1, 0, 0), GetLocation(managedClient, (int)PInvoke.CHILDID_SELF));
                Assert.Equal(new Rectangle(-640, -480, 64, 48), GetLocation(managedClient, 1));
                Assert.Equal((HRESULT.S_OK, Rectangle.Empty), GetNativeLocation(parent, (VARIANT)2));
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
    ///  A WinForms accessible object with fixed bounds, optional children and an optional failure, which counts
    ///  how often its bounds are read.
    /// </summary>
    private class LocationAccessibleObject : AccessibleObject
    {
        private readonly Rectangle _bounds;
        private readonly AccessibleObject[] _children;

        public LocationAccessibleObject(Rectangle bounds, params AccessibleObject[] children)
        {
            _bounds = bounds;
            _children = children;
        }

        public Exception? BoundsException { get; init; }

        public int BoundsCalls { get; private set; }

        public override Rectangle Bounds
        {
            get
            {
                BoundsCalls++;
                return BoundsException is { } exception ? throw exception : _bounds;
            }
        }

        public override int GetChildCount() => _children.Length;

        public override AccessibleObject? GetChild(int index) => index >= 0 && index < _children.Length ? _children[index] : null;

        public new void UseStdAccessibleObjects(IntPtr handle, int objid) => base.UseStdAccessibleObjects(handle, objid);
    }

    /// <summary>
    ///  A WinForms accessible object that keeps the base class bounds, backed by the Windows standard accessible
    ///  object for a window.
    /// </summary>
    private class StandardBackedAccessibleObject : AccessibleObject
    {
        public new void UseStdAccessibleObjects(IntPtr handle) => base.UseStdAccessibleObjects(handle);
    }

    /// <summary>
    ///  A native IAccessible server whose location answers are fully controlled by the test.
    /// </summary>
    private class LocationServer :
        UIA.IAccessible.Interface,
        IDispatch.Interface,
        IManagedWrapper<UIA.IAccessible, IDispatch>
    {
        public Rectangle Location { get; init; }

        public HRESULT LocationResult { get; init; } = HRESULT.S_OK;

        public int LocationCalls { get; private set; }

        public VARENUM LastChildType { get; private set; }

        public int LastChildValue { get; private set; }

        HRESULT UIA.IAccessible.Interface.accLocation(int* pxLeft, int* pyTop, int* pcxWidth, int* pcyHeight, VARIANT varChild)
        {
            if (pxLeft is null || pyTop is null || pcxWidth is null || pcyHeight is null)
            {
                return HRESULT.E_POINTER;
            }

            LocationCalls++;
            LastChildType = varChild.vt;
            LastChildValue = varChild.vt switch
            {
                VARENUM.VT_I4 or VARENUM.VT_INT => varChild.data.intVal,
                VARENUM.VT_I2 => varChild.data.iVal,
                VARENUM.VT_ERROR => varChild.data.scode,
                _ => 0
            };

            if (LocationResult.Succeeded)
            {
                *pxLeft = Location.X;
                *pyTop = Location.Y;
                *pcxWidth = Location.Width;
                *pcyHeight = Location.Height;
            }

            return LocationResult;
        }

        HRESULT UIA.IAccessible.Interface.get_accDefaultAction(VARIANT varChild, BSTR* pszDefaultAction) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accDoDefaultAction(VARIANT varChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accParent(IDispatch** ppdispParent) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accChildCount(int* pcountChildren) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accChild(VARIANT varChild, IDispatch** ppdispChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accHitTest(int xLeft, int yTop, VARIANT* pvarChild) => HRESULT.E_NOTIMPL;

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
