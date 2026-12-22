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
///  Exercises accNavigate and accHitTest across a real COM boundary: a managed client calling a controlled
///  native server through the <see cref="IAccessible"/> interop wrapper, and a native client calling the
///  WinForms server through its IAccessible vtable.
/// </summary>
public unsafe class AccessibleNavigationHitTestComTests
{
    private const int ServerDefinedError = unchecked((int)0x80040201);

    // Keys for arguments and results that cannot be expressed directly as theory data.
    private const string Empty = "empty";
    private const string MissingMarker = "missing";
    private const string ShortTwo = "short 2";
    private const string StartText = "start text";
    private const string Self = "self";
    private const string Child = "child";
    private const string Object = "object";
    private const string NoResult = "none";
    private const string FalseNoResult = "S_FALSE none";

    private static readonly TimeSpan s_threadTimeout = TimeSpan.FromSeconds(30);

    private static object? ToStartArgument(string key) => key switch
    {
        Empty => null,
        MissingMarker => Missing.Value,
        ShortTwo => (short)2,
        StartText => StartText,
        _ => int.Parse(key, CultureInfo.InvariantCulture)
    };

    public static TheoryData<int, string, int, int> NavigationRequests => new()
    {
        { (int)AccessibleNavigation.Next, "0", (int)VARENUM.VT_I4, (int)PInvoke.CHILDID_SELF },
        { (int)AccessibleNavigation.FirstChild, "1", (int)VARENUM.VT_I4, 1 },
        { (int)AccessibleNavigation.LastChild, "-1", (int)VARENUM.VT_I4, -1 },
        { (int)AccessibleNavigation.Previous, ShortTwo, (int)VARENUM.VT_I2, 2 },
        { (int)AccessibleNavigation.Up, Empty, (int)VARENUM.VT_EMPTY, 0 },
        { (int)AccessibleNavigation.Down, MissingMarker, (int)VARENUM.VT_ERROR, (int)HRESULT.DISP_E_PARAMNOTFOUND },
        { (int)AccessibleNavigation.Up, StartText, (int)VARENUM.VT_BSTR, 0 },
        { (int)AccessibleNavigation.Left, "2", (int)VARENUM.VT_I4, 2 },
        { (int)AccessibleNavigation.Right, "0", (int)VARENUM.VT_I4, 0 },
        { 0, "0", (int)VARENUM.VT_I4, 0 },
        { -1, "3", (int)VARENUM.VT_I4, 3 },
        { int.MinValue, "0", (int)VARENUM.VT_I4, 0 },
        { int.MaxValue, int.MaxValue.ToString(CultureInfo.InvariantCulture), (int)VARENUM.VT_I4, int.MaxValue }
    };

    public static TheoryData<int, int> Points => new()
    {
        { 0, 0 },
        { 10, 20 },
        { -5, -7 },
        { int.MinValue, int.MaxValue },
        { int.MaxValue, int.MinValue }
    };

    public static TheoryData<string> ResultKinds => new() { Self, Child, Object, NoResult, FalseNoResult };

    public static TheoryData<int, Type> ServerFailures => new()
    {
        { (int)HRESULT.E_INVALIDARG, typeof(ArgumentException) },
        { (int)HRESULT.E_FAIL, typeof(COMException) },
        { ServerDefinedError, typeof(COMException) }
    };

    // A managed STA client sends the navigation direction and the start child VARIANT to the native server unchanged.
    [StaTheory]
    [MemberData(nameof(NavigationRequests))]
    public void ManagedClient_accNavigate_ForwardsDirectionAndStart_Sta(int navDir, string start, int expectedType, int expectedValue)
        => VerifyManagedNavigateRequest(navDir, start, expectedType, expectedValue);

    // A managed MTA client sends the same direction and start VARIANT unchanged.
    [Theory]
    [MemberData(nameof(NavigationRequests))]
    public void ManagedClient_accNavigate_ForwardsDirectionAndStart_Mta(int navDir, string start, int expectedType, int expectedValue)
        => RunInMta(() => VerifyManagedNavigateRequest(navDir, start, expectedType, expectedValue));

    // A managed STA client receives the server's navigation result as a child ID, an object or null.
    [StaTheory]
    [MemberData(nameof(ResultKinds))]
    public void ManagedClient_accNavigate_ReturnsServerResult_Sta(string kind)
        => VerifyManagedResult(kind, navigate: true);

    // A managed MTA client receives the same navigation result values.
    [Theory]
    [MemberData(nameof(ResultKinds))]
    public void ManagedClient_accNavigate_ReturnsServerResult_Mta(string kind)
        => RunInMta(() => VerifyManagedResult(kind, navigate: true));

    // A failing STA navigation surfaces the server's HRESULT instead of a fabricated result.
    [StaTheory]
    [MemberData(nameof(ServerFailures))]
    public void ManagedClient_accNavigate_ServerFailure_Throws_Sta(int hr, Type exceptionType)
        => VerifyManagedFailure(hr, exceptionType, navigate: true);

    // A failing MTA navigation surfaces the same HRESULT.
    [Theory]
    [MemberData(nameof(ServerFailures))]
    public void ManagedClient_accNavigate_ServerFailure_Throws_Mta(int hr, Type exceptionType)
        => RunInMta(() => VerifyManagedFailure(hr, exceptionType, navigate: true));

    // A managed STA client sends the screen point to the native server unchanged, including extreme coordinates.
    [StaTheory]
    [MemberData(nameof(Points))]
    public void ManagedClient_accHitTest_ForwardsPoint_Sta(int x, int y)
        => VerifyManagedHitTestRequest(x, y);

    // A managed MTA client sends the same screen point unchanged.
    [Theory]
    [MemberData(nameof(Points))]
    public void ManagedClient_accHitTest_ForwardsPoint_Mta(int x, int y)
        => RunInMta(() => VerifyManagedHitTestRequest(x, y));

    // A managed STA client receives the server's hit-test result as a child ID, an object or null.
    [StaTheory]
    [MemberData(nameof(ResultKinds))]
    public void ManagedClient_accHitTest_ReturnsServerResult_Sta(string kind)
        => VerifyManagedResult(kind, navigate: false);

    // A managed MTA client receives the same hit-test result values.
    [Theory]
    [MemberData(nameof(ResultKinds))]
    public void ManagedClient_accHitTest_ReturnsServerResult_Mta(string kind)
        => RunInMta(() => VerifyManagedResult(kind, navigate: false));

    // A failing STA hit test surfaces the server's HRESULT.
    [StaTheory]
    [MemberData(nameof(ServerFailures))]
    public void ManagedClient_accHitTest_ServerFailure_Throws_Sta(int hr, Type exceptionType)
        => VerifyManagedFailure(hr, exceptionType, navigate: false);

    // A failing MTA hit test surfaces the same HRESULT.
    [Theory]
    [MemberData(nameof(ServerFailures))]
    public void ManagedClient_accHitTest_ServerFailure_Throws_Mta(int hr, Type exceptionType)
        => RunInMta(() => VerifyManagedFailure(hr, exceptionType, navigate: false));

    // Each representation of "self" in the start VARIANT makes a native STA client navigate from the WinForms
    // object itself, with the direction passed through even when it is not a defined navigation value.
    [StaTheory]
    [MemberData(nameof(SelfStarts))]
    public void NativeClient_accNavigate_SelfStart_NavigatesFromObject_Sta(int startType, int startValue, int navDir)
        => VerifyNativeSelfNavigation(startType, startValue, navDir);

    // A native MTA client navigates from the WinForms object itself for the same start VARIANTs.
    [Theory]
    [MemberData(nameof(SelfStarts))]
    public void NativeClient_accNavigate_SelfStart_NavigatesFromObject_Mta(int startType, int startValue, int navDir)
        => RunInMta(() => VerifyNativeSelfNavigation(startType, startValue, navDir));

    public static TheoryData<int, int, int> SelfStarts => new()
    {
        { (int)VARENUM.VT_I4, (int)PInvoke.CHILDID_SELF, (int)AccessibleNavigation.Next },
        { (int)VARENUM.VT_EMPTY, 0, (int)AccessibleNavigation.Previous },
        { (int)VARENUM.VT_ERROR, (int)HRESULT.DISP_E_PARAMNOTFOUND, (int)AccessibleNavigation.FirstChild },
        { (int)VARENUM.VT_I4, (int)HRESULT.DISP_E_PARAMNOTFOUND, (int)AccessibleNavigation.LastChild },
        { (int)VARENUM.VT_I2, 1, (int)AccessibleNavigation.Up },
        { (int)VARENUM.VT_I4, (int)PInvoke.CHILDID_SELF, 0 },
        { (int)VARENUM.VT_I4, (int)PInvoke.CHILDID_SELF, -1 },
        { (int)VARENUM.VT_I4, (int)PInvoke.CHILDID_SELF, int.MaxValue }
    };

    // Each kind of WinForms navigation target reaches a native STA client as the matching VARIANT: CHILDID_SELF
    // for the object itself, an IDispatch for another object, or VT_EMPTY when there is no target.
    [StaTheory]
    [MemberData(nameof(NativeTargets))]
    public void NativeClient_accNavigate_Target_MarshalsAsChildIdObjectOrEmpty_Sta(string target, int startType)
        => VerifyNativeNavigationTarget(target, startType);

    // A native MTA client receives the same VARIANT for each navigation target.
    [Theory]
    [MemberData(nameof(NativeTargets))]
    public void NativeClient_accNavigate_Target_MarshalsAsChildIdObjectOrEmpty_Mta(string target, int startType)
        => RunInMta(() => VerifyNativeNavigationTarget(target, startType));

    public static TheoryData<string, int> NativeTargets => new()
    {
        { Self, (int)VARENUM.VT_I4 },
        { Object, (int)VARENUM.VT_I4 },
        { NoResult, (int)VARENUM.VT_I4 },
        { Self, (int)VARENUM.VT_EMPTY },
        { Object, (int)VARENUM.VT_EMPTY },
        { NoResult, (int)VARENUM.VT_EMPTY },
        { NoResult, (int)VARENUM.VT_ERROR },
        { NoResult, (int)VARENUM.VT_I2 },
        { NoResult, (int)VARENUM.VT_BSTR }
    };

    public static TheoryData<int, bool> SystemChildStarts => new()
    {
        { (int)VARENUM.VT_I4, true },
        { (int)VARENUM.VT_INT, true },
        { (int)VARENUM.VT_EMPTY, false },
        { (int)VARENUM.VT_ERROR, false },
        { (int)VARENUM.VT_I2, false },
        { (int)VARENUM.VT_BSTR, false }
    };

    // When the object itself has no navigation target, a native STA client starting from an integer CHILDID_SELF
    // gets the object's system-provided child, while other start types skip it and receive VT_EMPTY.
    [StaTheory]
    [MemberData(nameof(SystemChildStarts))]
    public void NativeClient_accNavigate_NoTarget_UsesSystemChildOnlyForIntegerSelf_Sta(int startType, bool usesSystemChild)
        => VerifyNativeSystemChildNavigation(startType, usesSystemChild);

    // A native MTA client gets the same system-provided child routing.
    [Theory]
    [MemberData(nameof(SystemChildStarts))]
    public void NativeClient_accNavigate_NoTarget_UsesSystemChildOnlyForIntegerSelf_Mta(int startType, bool usesSystemChild)
        => RunInMta(() => VerifyNativeSystemChildNavigation(startType, usesSystemChild));

    // A native STA client navigating from a one-based child ID navigates from that child, and the child's target
    // is marshaled relative to the queried object.
    [StaTheory]
    [MemberData(nameof(ChildStarts))]
    public void NativeClient_accNavigate_ChildStart_NavigatesFromChild_Sta(int childId, string target)
        => VerifyNativeChildNavigation(childId, target);

    // A native MTA client navigates from the same child.
    [Theory]
    [MemberData(nameof(ChildStarts))]
    public void NativeClient_accNavigate_ChildStart_NavigatesFromChild_Mta(int childId, string target)
        => RunInMta(() => VerifyNativeChildNavigation(childId, target));

    public static TheoryData<int, string> ChildStarts => new()
    {
        { 1, Object },
        { 2, Object },
        { 1, Self },
        { 2, NoResult }
    };

    // A native STA client asking to navigate from a child ID that does not exist gets an empty result, without the
    // object's own or system-provided navigation being used in its place.
    [StaTheory]
    [InlineData(3)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void NativeClient_accNavigate_UnknownChild_ReturnsEmpty_Sta(int childId)
        => VerifyNativeUnknownChild(childId);

    // A native MTA client gets the same empty result for a child ID that does not exist.
    [Theory]
    [InlineData(3)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void NativeClient_accNavigate_UnknownChild_ReturnsEmpty_Mta(int childId)
        => RunInMta(() => VerifyNativeUnknownChild(childId));

    // A native STA client passes the screen point to the WinForms hit test and receives CHILDID_SELF, an IDispatch
    // for another object, or VT_EMPTY for no object.
    [StaTheory]
    [MemberData(nameof(NativeHitTests))]
    public void NativeClient_accHitTest_MarshalsPointAndResult_Sta(string target, int x, int y)
        => VerifyNativeHitTest(target, x, y);

    // A native MTA client receives the same hit-test results.
    [Theory]
    [MemberData(nameof(NativeHitTests))]
    public void NativeClient_accHitTest_MarshalsPointAndResult_Mta(string target, int x, int y)
        => RunInMta(() => VerifyNativeHitTest(target, x, y));

    public static TheoryData<string, int, int> NativeHitTests => new()
    {
        { Self, 1, 2 },
        { Object, -3, -4 },
        { NoResult, int.MaxValue, int.MinValue },
        { Object, int.MinValue, int.MaxValue }
    };

    // A native STA client that passes no result pointer is rejected with E_POINTER before the WinForms object
    // is asked to navigate or hit test.
    [StaFact]
    public void NativeClient_NullResultPointer_ReturnsPointerError_Sta()
        => VerifyNullResultPointer();

    // A native MTA client that passes no result pointer is rejected in the same way.
    [Fact]
    public void NativeClient_NullResultPointer_ReturnsPointerError_Mta()
        => RunInMta(VerifyNullResultPointer);

    // A managed STA client using the interop wrapper against the WinForms server receives navigation and hit-test
    // results as an integer child ID, the target object or null.
    [StaTheory]
    [MemberData(nameof(ResultKindsForWinForms))]
    public void ManagedClient_WinFormsServer_ReturnsChildIdObjectOrNull_Sta(string target)
        => VerifyManagedClientWinFormsServer(target);

    // A managed MTA client receives the same results from the WinForms server.
    [Theory]
    [MemberData(nameof(ResultKindsForWinForms))]
    public void ManagedClient_WinFormsServer_ReturnsChildIdObjectOrNull_Mta(string target)
        => RunInMta(() => VerifyManagedClientWinFormsServer(target));

    public static TheoryData<string> ResultKindsForWinForms => new() { Self, Object, NoResult };

    // Calling the WinForms IAccessible members in process returns the target object without keeping an extra
    // COM reference to it, so repeated hit tests and navigation do not keep the target alive.
    [StaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void AccessibleObject_ManagedInterface_ObjectResult_ReleasesComReference(bool navigate)
    {
        ScriptedAccessibleObject target = new();
        ScriptedAccessibleObject accessible = new() { NavigateResult = target, HitTestResult = target };
        IAccessible iAccessible = accessible;

        using var targetUnknown = ComHelpers.GetComScope<IUnknown>(target);
        uint before = GetReferenceCount(targetUnknown);

        for (int i = 0; i < 3; i++)
        {
            object? result = navigate
                ? iAccessible.accNavigate((int)AccessibleNavigation.Next, (int)PInvoke.CHILDID_SELF)
                : iAccessible.accHitTest(1, 2);
            Assert.Same(target, result);
        }

        Assert.Equal(before, GetReferenceCount(targetUnknown));
    }

    private static void VerifyManagedNavigateRequest(int navDir, string start, int expectedType, int expectedValue)
    {
        ControlledServer server = new() { ResultChildId = 4 };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Equal(4, com.Track(client.accNavigate(navDir, ToStartArgument(start)!)));

        Assert.Equal(1, server.NavigateCalls);
        Assert.Equal(navDir, server.LastNavDir);
        Assert.Equal((VARENUM)expectedType, server.LastStartType);
        Assert.Equal(expectedValue, server.LastStartValue);
        Assert.Equal(expectedType == (int)VARENUM.VT_BSTR ? StartText : null, server.LastStartText);
    }

    private static void VerifyManagedHitTestRequest(int x, int y)
    {
        ControlledServer server = new() { ResultChildId = 2 };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Assert.Equal(2, com.Track(client.accHitTest(x, y)));

        Assert.Equal(1, server.HitTestCalls);
        Assert.Equal((x, y), (server.LastX, server.LastY));
    }

    private static void VerifyManagedResult(string kind, bool navigate)
    {
        ControlledServer other = new();
        ControlledServer server = new();
        switch (kind)
        {
            case Self:
                server.ResultChildId = (int)PInvoke.CHILDID_SELF;
                break;
            case Child:
                server.ResultChildId = 3;
                break;
            case Object:
                server.ResultObject = other;
                break;
            case FalseNoResult:
                server.Result = HRESULT.S_FALSE;
                break;
        }

        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        object? result = com.Track(navigate
            ? client.accNavigate((int)AccessibleNavigation.Next, (int)PInvoke.CHILDID_SELF)
            : client.accHitTest(5, 6));

        switch (kind)
        {
            case Self:
                Assert.Equal((int)PInvoke.CHILDID_SELF, Assert.IsType<int>(result));
                break;
            case Child:
                Assert.Equal(3, Assert.IsType<int>(result));
                break;
            case Object:
                Assert.NotNull(result);
                AssertSameComIdentity(other, result);
                break;
            default:
                Assert.Null(result);
                break;
        }

        Assert.Equal(navigate ? 1 : 0, server.NavigateCalls);
        Assert.Equal(navigate ? 0 : 1, server.HitTestCalls);
    }

    private static void VerifyManagedFailure(int hr, Type exceptionType, bool navigate)
    {
        ControlledServer server = new() { Result = (HRESULT)hr, ResultChildId = 1 };
        using ComObjects com = new();
        IAccessible client = com.CreateClient(server);

        Exception exception = Assert.Throws(exceptionType, () => com.Track(navigate
            ? client.accNavigate((int)AccessibleNavigation.Next, (int)PInvoke.CHILDID_SELF)
            : client.accHitTest(1, 1)));

        Assert.Equal(hr, exception.HResult);
    }

    private static void VerifyNativeSelfNavigation(int startType, int startValue, int navDir)
    {
        ScriptedAccessibleObject sibling = new();
        ScriptedAccessibleObject accessible = new() { NavigateResult = sibling };
        accessible.Items.Add(new ScriptedAccessibleObject());

        using var native = ComHelpers.GetComScope<UIA.IAccessible>(accessible);
        VARIANT result = default;
        try
        {
            Assert.Equal(HRESULT.S_OK, native.Value->accNavigate(navDir, CreateStart(startType, startValue), &result));
            AssertDispatch(sibling, result);
        }
        finally
        {
            result.Clear();
        }

        Assert.Equal([(AccessibleNavigation)navDir], accessible.NavigateCalls);
        Assert.Empty(((ScriptedAccessibleObject)accessible.Items[0]).NavigateCalls);
    }

    private static void VerifyNativeNavigationTarget(string target, int startType)
    {
        ScriptedAccessibleObject other = new();
        ScriptedAccessibleObject accessible = new();
        accessible.NavigateResult = target switch
        {
            Self => accessible,
            Object => other,
            _ => null
        };

        VARIANT start = CreateTypedSelfStart(startType);

        using var native = ComHelpers.GetComScope<UIA.IAccessible>(accessible);

        // Start from a non-empty sentinel so an empty result proves the server wrote VT_EMPTY.
        VARIANT result = (VARIANT)(-1);
        try
        {
            Assert.Equal(HRESULT.S_OK, native.Value->accNavigate((int)AccessibleNavigation.Down, start, &result));
            AssertTarget(target, other, result);
        }
        finally
        {
            result.Clear();
            start.Clear();
        }

        Assert.Equal([AccessibleNavigation.Down], accessible.NavigateCalls);
    }

    private static void VerifyNativeSystemChildNavigation(int startType, bool usesSystemChild)
    {
        ScriptedAccessibleObject systemChild = new();
        ScriptedAccessibleObject accessible = new() { SysChildResult = systemChild };
        VARIANT start = CreateTypedSelfStart(startType);

        using var native = ComHelpers.GetComScope<UIA.IAccessible>(accessible);
        VARIANT result = (VARIANT)(-1);
        try
        {
            Assert.Equal(HRESULT.S_OK, native.Value->accNavigate((int)AccessibleNavigation.Down, start, &result));
            if (usesSystemChild)
            {
                AssertDispatch(systemChild, result);
            }
            else
            {
                Assert.Equal(VARENUM.VT_EMPTY, result.vt);
            }
        }
        finally
        {
            result.Clear();
            start.Clear();
        }

        Assert.Equal([AccessibleNavigation.Down], accessible.NavigateCalls);
        AccessibleNavigation[] expectedSystemCalls = usesSystemChild ? [AccessibleNavigation.Down] : [];
        Assert.Equal(expectedSystemCalls, accessible.SysChildCalls);
    }

    private static void VerifyNativeChildNavigation(int childId, string target)
    {
        ScriptedAccessibleObject accessible = new();
        ScriptedAccessibleObject first = new();
        ScriptedAccessibleObject second = new();
        ScriptedAccessibleObject other = new();
        accessible.Items.Add(first);
        accessible.Items.Add(second);
        ScriptedAccessibleObject start = childId == 1 ? first : second;
        start.NavigateResult = target switch
        {
            Self => accessible,
            Object => other,
            _ => null
        };

        using var native = ComHelpers.GetComScope<UIA.IAccessible>(accessible);
        VARIANT result = (VARIANT)(-1);
        try
        {
            Assert.Equal(HRESULT.S_OK, native.Value->accNavigate((int)AccessibleNavigation.Right, (VARIANT)childId, &result));
            AssertTarget(target, other, result);
        }
        finally
        {
            result.Clear();
        }

        Assert.Empty(accessible.NavigateCalls);
        Assert.Equal([AccessibleNavigation.Right], start.NavigateCalls);
        Assert.Empty((start == first ? second : first).NavigateCalls);
    }

    private static void VerifyNativeUnknownChild(int childId)
    {
        ScriptedAccessibleObject accessible = new()
        {
            NavigateResult = new ScriptedAccessibleObject(),
            SysChildResult = new ScriptedAccessibleObject()
        };
        ScriptedAccessibleObject first = new();
        ScriptedAccessibleObject second = new();
        accessible.Items.Add(first);
        accessible.Items.Add(second);

        using var native = ComHelpers.GetComScope<UIA.IAccessible>(accessible);
        VARIANT result = (VARIANT)(-1);
        try
        {
            Assert.Equal(HRESULT.S_OK, native.Value->accNavigate((int)AccessibleNavigation.Next, (VARIANT)childId, &result));
            Assert.Equal(VARENUM.VT_EMPTY, result.vt);
        }
        finally
        {
            result.Clear();
        }

        Assert.Empty(accessible.NavigateCalls);
        Assert.Empty(first.NavigateCalls);
        Assert.Empty(second.NavigateCalls);
        Assert.Empty(accessible.SysChildCalls);
    }

    private static void VerifyNativeHitTest(string target, int x, int y)
    {
        ScriptedAccessibleObject other = new();
        ScriptedAccessibleObject accessible = new();
        accessible.HitTestResult = target switch
        {
            Self => accessible,
            Object => other,
            _ => null
        };

        using var native = ComHelpers.GetComScope<UIA.IAccessible>(accessible);
        VARIANT result = (VARIANT)(-1);
        try
        {
            Assert.Equal(HRESULT.S_OK, native.Value->accHitTest(x, y, &result));
            AssertTarget(target, other, result);
        }
        finally
        {
            result.Clear();
        }

        Assert.Equal([new Point(x, y)], accessible.HitTestCalls);
    }

    private static void VerifyNullResultPointer()
    {
        ScriptedAccessibleObject accessible = new() { NavigateResult = new ScriptedAccessibleObject() };
        accessible.HitTestResult = accessible;

        using var native = ComHelpers.GetComScope<UIA.IAccessible>(accessible);

        Assert.Equal(HRESULT.E_POINTER, native.Value->accNavigate((int)AccessibleNavigation.Next, (VARIANT)(int)PInvoke.CHILDID_SELF, null));
        Assert.Equal(HRESULT.E_POINTER, native.Value->accHitTest(1, 2, null));
        Assert.Empty(accessible.NavigateCalls);
        Assert.Empty(accessible.HitTestCalls);
    }

    private static void VerifyManagedClientWinFormsServer(string target)
    {
        ScriptedAccessibleObject other = new();
        ScriptedAccessibleObject accessible = new();
        accessible.NavigateResult = accessible.HitTestResult = target switch
        {
            Self => accessible,
            Object => other,
            _ => null
        };

        using ComObjects com = new();
        IAccessible client = com.CreateClient(accessible);

        object? navigated = com.Track(client.accNavigate((int)AccessibleNavigation.Next, Missing.Value));
        object? hit = com.Track(client.accHitTest(7, 8));

        foreach (object? result in new[] { navigated, hit })
        {
            switch (target)
            {
                case Self:
                    Assert.Equal((int)PInvoke.CHILDID_SELF, Assert.IsType<int>(result));
                    break;
                case Object:
                    Assert.NotNull(result);
                    AssertSameComIdentity(other, result);
                    break;
                default:
                    Assert.Null(result);
                    break;
            }
        }

        Assert.Equal([AccessibleNavigation.Next], accessible.NavigateCalls);
        Assert.Equal([new Point(7, 8)], accessible.HitTestCalls);
    }

    private static VARIANT CreateTypedSelfStart(int startType) => (VARENUM)startType switch
    {
        VARENUM.VT_I4 => (VARIANT)(int)PInvoke.CHILDID_SELF,
        VARENUM.VT_INT => new() { vt = VARENUM.VT_INT, data = new() { intVal = (int)PInvoke.CHILDID_SELF } },
        VARENUM.VT_ERROR => CreateStart(startType, (int)HRESULT.DISP_E_PARAMNOTFOUND),
        VARENUM.VT_I2 => CreateStart(startType, 0),
        VARENUM.VT_BSTR => (VARIANT)"start",
        _ => VARIANT.Empty
    };

    private static VARIANT CreateStart(int type, int value) => (VARENUM)type switch
    {
        VARENUM.VT_EMPTY => VARIANT.Empty,
        VARENUM.VT_I2 => new() { vt = VARENUM.VT_I2, data = new() { iVal = (short)value } },
        VARENUM.VT_ERROR => new() { vt = VARENUM.VT_ERROR, data = new() { scode = value } },
        _ => (VARIANT)value
    };

    private static void AssertTarget(string target, object other, VARIANT result)
    {
        switch (target)
        {
            case Self:
                Assert.Equal(VARENUM.VT_I4, result.vt);
                Assert.Equal((int)PInvoke.CHILDID_SELF, result.data.intVal);
                break;
            case Object:
                AssertDispatch(other, result);
                break;
            default:
                Assert.Equal(VARENUM.VT_EMPTY, result.vt);
                break;
        }
    }

    private static void AssertDispatch(object expected, VARIANT result)
    {
        Assert.Equal(VARENUM.VT_DISPATCH, result.vt);
        Assert.True(result.data.pdispVal is not null);

        // The returned pointer must be usable as IDispatch and identify the expected object.
        using var expectedDispatch = ComHelpers.GetComScope<IDispatch>(expected);
        Assert.Equal((nint)expectedDispatch.Value, (nint)result.data.pdispVal);
    }

    private static uint GetReferenceCount(ComScope<IUnknown> unknown)
    {
        unknown.Value->AddRef();
        return unknown.Value->Release();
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

    private static void RunInMta(Action action)
    {
        Exception? failure = null;
        // Background, so a hung COM call cannot keep the test host alive after the join times out.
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
        })
        {
            IsBackground = true
        };

        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        Assert.True(thread.Join(s_threadTimeout), "The MTA test thread did not finish.");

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

    /// <summary>
    ///  A WinForms accessible object whose navigation and hit-test answers are chosen by the test, so the tests
    ///  observe only how the answers are marshaled and not any control's navigation policy.
    /// </summary>
    private sealed class ScriptedAccessibleObject : AccessibleObject
    {
        public AccessibleObject? NavigateResult { get; set; }

        public AccessibleObject? HitTestResult { get; set; }

        public List<AccessibleObject> Items { get; } = [];

        public List<AccessibleNavigation> NavigateCalls { get; } = [];

        public List<Point> HitTestCalls { get; } = [];

        public override int GetChildCount() => Items.Count;

        public override AccessibleObject? GetChild(int index) => index >= 0 && index < Items.Count ? Items[index] : null;

        public override AccessibleObject? Navigate(AccessibleNavigation navdir)
        {
            NavigateCalls.Add(navdir);
            return NavigateResult;
        }

        public override AccessibleObject? HitTest(int x, int y)
        {
            HitTestCalls.Add(new Point(x, y));
            return HitTestResult;
        }

        public AccessibleObject? SysChildResult { get; set; }

        public List<AccessibleNavigation> SysChildCalls { get; } = [];

        internal override bool GetSysChild(AccessibleNavigation navdir, out AccessibleObject? accessibleObject)
        {
            SysChildCalls.Add(navdir);
            accessibleObject = SysChildResult;
            return accessibleObject is not null;
        }
    }

    /// <summary>
    ///  A native IAccessible server whose navigation and hit-test answers are fully controlled by the test.
    /// </summary>
    private sealed class ControlledServer :
        UIA.IAccessible.Interface,
        IDispatch.Interface,
        IManagedWrapper<UIA.IAccessible, IDispatch>
    {
        public HRESULT Result { get; set; } = HRESULT.S_OK;

        public int? ResultChildId { get; set; }

        public ControlledServer? ResultObject { get; set; }

        public int NavigateCalls { get; private set; }

        public int HitTestCalls { get; private set; }

        public int LastNavDir { get; private set; }

        public VARENUM LastStartType { get; private set; }

        public int LastStartValue { get; private set; }

        public string? LastStartText { get; private set; }

        public int LastX { get; private set; }

        public int LastY { get; private set; }

        HRESULT UIA.IAccessible.Interface.accNavigate(int navDir, VARIANT varStart, VARIANT* pvarEndUpAt)
        {
            if (pvarEndUpAt is null)
            {
                return HRESULT.E_POINTER;
            }

            NavigateCalls++;
            LastNavDir = navDir;
            LastStartType = varStart.vt;
            LastStartValue = varStart.vt switch
            {
                VARENUM.VT_I4 or VARENUM.VT_INT => varStart.data.intVal,
                VARENUM.VT_I2 => varStart.data.iVal,
                VARENUM.VT_ERROR => varStart.data.scode,
                _ => 0
            };
            LastStartText = varStart.vt == VARENUM.VT_BSTR ? varStart.data.bstrVal.ToString() : null;

            return WriteResult(pvarEndUpAt);
        }

        HRESULT UIA.IAccessible.Interface.accHitTest(int xLeft, int yTop, VARIANT* pvarChild)
        {
            if (pvarChild is null)
            {
                return HRESULT.E_POINTER;
            }

            HitTestCalls++;
            LastX = xLeft;
            LastY = yTop;
            return WriteResult(pvarChild);
        }

        private HRESULT WriteResult(VARIANT* result)
        {
            if (Result.Failed || Result == HRESULT.S_FALSE)
            {
                *result = VARIANT.Empty;
            }
            else if (ResultObject is not null)
            {
                *result = new VARIANT
                {
                    vt = VARENUM.VT_DISPATCH,
                    data = new() { pdispVal = ComHelpers.GetComPointer<IDispatch>(ResultObject) }
                };
            }
            else
            {
                *result = ResultChildId is { } childId ? (VARIANT)childId : VARIANT.Empty;
            }

            return Result;
        }

        HRESULT UIA.IAccessible.Interface.get_accParent(IDispatch** ppdispParent) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accChildCount(int* pcountChildren) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.get_accChild(VARIANT varChild, IDispatch** ppdispChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accDoDefaultAction(VARIANT varChild) => HRESULT.E_NOTIMPL;

        HRESULT UIA.IAccessible.Interface.accLocation(int* pxLeft, int* pyTop, int* pcxWidth, int* pcyHeight, VARIANT varChild) => HRESULT.E_NOTIMPL;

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

        HRESULT IDispatch.Interface.Invoke(int dispIdMember, Guid* riid, uint lcid, DISPATCH_FLAGS wFlags, DISPPARAMS* pDispParams, VARIANT* pVarResult, EXCEPINFO* pExcepInfo, uint* puArgErr) => HRESULT.E_NOTIMPL;
    }
}
