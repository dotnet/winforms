// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Windows.Forms.Tests;

public unsafe partial class NativeWindowArchitectureTests
{
    // WinForms selects native entry points and struct layouts by checking both
    // Environment.Is64BitProcess and RuntimeInformation.ProcessArchitecture == X86 in different places.
    // This verifies the runtime invariant those checks rely on: on every supported Windows
    // architecture both facts agree with the pointer size. It does not exercise a WinForms branch.
    [Fact]
    public void ProcessArchitecture_SupportedWindowsArchitecture_MatchesPointerSize()
    {
        Architecture architecture = RuntimeInformation.ProcessArchitecture;

        Assert.Contains(architecture, new[] { Architecture.X86, Architecture.X64, Architecture.Arm64 });
        Assert.Equal(nint.Size == 8, Environment.Is64BitProcess);
        Assert.Equal(!Environment.Is64BitProcess, architecture == Architecture.X86);
    }

    // A pointer-sized window value must survive a set/get round trip without truncation.
    // On 64-bit, the value uses the upper 32 bits and a low half with its sign bit set,
    // so calling the 32-bit GetWindowLong/SetWindowLong entry points would visibly corrupt it.
    [WinFormsFact]
    public void SetWindowLong_UserData_RoundTripsFullPointerSizedValue()
    {
        nint value = PointerSizedTestValue;

        NativeWindow window = new();
        window.CreateHandle(new CreateParams());
        try
        {
            Assert.Equal(0, PInvokeCore.SetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWLP_USERDATA, value));
            Assert.Equal(value, PInvokeCore.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWLP_USERDATA));

            Assert.Equal(value, PInvokeCore.SetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWLP_USERDATA, 0));
            Assert.Equal(0, PInvokeCore.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWLP_USERDATA));
        }
        finally
        {
            window.DestroyHandle();
        }
    }

    // WinForms registers its window classes with the process module handle. Reading that
    // class value back must return the module handle used at registration.
    [WinFormsFact]
    public void GetClassLong_WinFormsWindowClass_ReturnsProcessModuleHandle()
    {
        NativeWindow window = new();
        window.CreateHandle(new CreateParams());
        try
        {
            nint expected = PInvoke.GetModuleHandle(default(PCWSTR));

            Assert.NotEqual(0, expected);
            Assert.Equal(expected, PInvokeCore.GetClassLong(window.HWND, GET_CLASS_LONG_INDEX.GCLP_HMODULE));
        }
        finally
        {
            window.DestroyHandle();
        }
    }

    // A pointer-sized value stored in extra class memory must survive a set/get round trip.
    // The test controls the value, so on 64-bit its upper 32 bits are always nonzero and a
    // regression to the 32-bit GetClassLong/SetClassLong entry points cannot go unnoticed.
    // The private class and its message-only window are never shown and are removed afterwards.
    [WinFormsFact]
    public void SetClassLong_ExtraClassMemory_RoundTripsFullPointerSizedValue()
    {
        string className = $"WinFormsArchitectureTest.{Guid.NewGuid():N}";
        HINSTANCE module = (HINSTANCE)(nint)PInvoke.GetModuleHandle(default(PCWSTR));
        HWND hwnd = HWND.Null;

        fixed (char* name = className)
        {
            WNDCLASSW windowClass = new()
            {
                lpfnWndProc = &DefaultWindowProcedure,
                cbClsExtra = sizeof(nint),
                hInstance = module,
                lpszClassName = name
            };

            Assert.NotEqual(0, PInvoke.RegisterClass(in windowClass));
            try
            {
                hwnd = PInvoke.CreateWindowEx(
                    dwExStyle: default,
                    lpClassName: name,
                    lpWindowName: null,
                    dwStyle: default,
                    X: 0,
                    Y: 0,
                    nWidth: 0,
                    nHeight: 0,
                    hWndParent: HWND.HWND_MESSAGE,
                    hMenu: HMENU.Null,
                    hInstance: module,
                    lpParam: null);

                Assert.False(hwnd.IsNull);

                nint value = PointerSizedTestValue;
                GET_CLASS_LONG_INDEX firstExtraSlot = 0;

                Assert.Equal(0, PInvokeCore.SetClassLong(hwnd, firstExtraSlot, value));
                Assert.Equal(value, PInvokeCore.GetClassLong(hwnd, firstExtraSlot));
            }
            finally
            {
                if (!hwnd.IsNull)
                {
                    PInvoke.DestroyWindow(hwnd);
                }

                UnregisterClassW(name, (nint)module);
            }
        }
    }

    // Without a valid window, the bitness-specific helpers must report the documented
    // ERROR_INVALID_WINDOW_HANDLE failure instead of silently reading or writing a value.
    // The last error is cleared before each call so a stale error cannot satisfy the assertion.
    [WinFormsFact]
    public void GetWindowLong_SetWindowLong_GetClassLong_NullWindow_FailWithInvalidWindowHandle()
    {
        Marshal.SetLastPInvokeError(0);
        nint result = PInvokeCore.SetWindowLong(HWND.Null, WINDOW_LONG_PTR_INDEX.GWLP_USERDATA, 1);
        int error = Marshal.GetLastPInvokeError();
        Assert.Equal(0, result);
        Assert.Equal((int)WIN32_ERROR.ERROR_INVALID_WINDOW_HANDLE, error);

        Marshal.SetLastPInvokeError(0);
        result = PInvokeCore.GetWindowLong(HWND.Null, WINDOW_LONG_PTR_INDEX.GWLP_USERDATA);
        error = Marshal.GetLastPInvokeError();
        Assert.Equal(0, result);
        Assert.Equal((int)WIN32_ERROR.ERROR_INVALID_WINDOW_HANDLE, error);

        Marshal.SetLastPInvokeError(0);
        result = PInvokeCore.GetClassLong(HWND.Null, GET_CLASS_LONG_INDEX.GCLP_HMODULE);
        error = Marshal.GetLastPInvokeError();
        Assert.Equal(0, result);
        Assert.Equal((int)WIN32_ERROR.ERROR_INVALID_WINDOW_HANDLE, error);
    }

    private static nint PointerSizedTestValue => Environment.Is64BitProcess
        ? unchecked((nint)0x7123_4567_89AB_CDEF)
        : 0x7123_4567;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT DefaultWindowProcedure(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
        => PInvokeCore.DefWindowProc(hwnd, msg, wParam, lParam);

    [LibraryImport("user32.dll", EntryPoint = "UnregisterClassW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterClassW(char* className, nint module);
}
