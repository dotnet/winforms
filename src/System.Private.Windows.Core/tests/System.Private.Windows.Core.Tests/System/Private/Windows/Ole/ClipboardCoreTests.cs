// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.WindowsAndMessaging;

using ClipboardCore = System.Private.Windows.Ole.ClipboardCore<System.Private.Windows.Ole.MockOleServices<System.Private.Windows.Ole.ClipboardCoreTests>>;
using ClipboardScope = System.Private.Windows.Ole.ClipboardScope<System.Private.Windows.Ole.MockOleServices<System.Private.Windows.Ole.ClipboardCoreTests>>;
using DataObject = System.Private.Windows.Ole.TestDataObject<System.Private.Windows.Ole.MockOleServices<System.Private.Windows.Ole.ClipboardCoreTests>>;

namespace System.Private.Windows.Ole;

public unsafe class ClipboardCoreTests
{
    [Fact]
    public void Clear_ChecksThreadState()
    {
        Assert.Throws<ThreadStateException>(() => ClipboardCore<InvalidThreadOleServices>.Clear());
    }

    [Fact]
    public void SetData_ChecksThreadState()
    {
        Assert.Throws<ThreadStateException>(() => ClipboardCore<InvalidThreadOleServices>.SetData(null!, false));
    }

    [Fact]
    public void TryGetData_ChecksThreadState()
    {
        Assert.Throws<ThreadStateException>(() => ClipboardCore<InvalidThreadOleServices>.TryGetData(out _, out _));
    }

    private class InvalidThreadOleServices() : IOleServices
    {
#if NET
        static TYMED IOleServices.AllowedTymeds => throw new NotImplementedException();
        static bool IOleServices.AllowTypeWithoutResolver<T>() => throw new NotImplementedException();
        static IComVisibleDataObject IOleServices.CreateDataObject() => throw new NotImplementedException();
        static void IOleServices.EnsureThreadState() => throw new ThreadStateException();
        static HRESULT IOleServices.GetDataHere(string format, object data, FORMATETC* pformatetc, STGMEDIUM* pmedium) => throw new NotImplementedException();
        static bool IOleServices.IsValidTypeForFormat(Type type, string format) => throw new NotImplementedException();
        static HRESULT IOleServices.OleFlushClipboard() => throw new NotImplementedException();
        static HRESULT IOleServices.OleGetClipboard(IDataObject** dataObject) => throw new NotImplementedException();
        static HRESULT IOleServices.OleSetClipboard(IDataObject* dataObject) => throw new NotImplementedException();
        static bool IOleServices.TryGetObjectFromDataObject<T>(IDataObject* dataObject, string requestedFormat, [NotNullWhen(true)] out T data) => throw new NotImplementedException();
        static void IOleServices.ValidateDataStoreData(ref string format, bool autoConvert, object? data) => throw new NotImplementedException();
#else
        bool IOleServices.UseNativeClipboardTextFallback => false;
        TYMED IOleServices.AllowedTymeds => throw new NotImplementedException();
        bool IOleServices.AllowTypeWithoutResolver<T>() => throw new NotImplementedException();
        IComVisibleDataObject IOleServices.CreateDataObject() => throw new NotImplementedException();
        void IOleServices.EnsureThreadState() => throw new ThreadStateException();
        HRESULT IOleServices.GetDataHere(string format, object data, FORMATETC* pformatetc, STGMEDIUM* pmedium) => throw new NotImplementedException();
        bool IOleServices.IsValidTypeForFormat(Type type, string format) => throw new NotImplementedException();
        HRESULT IOleServices.OleFlushClipboard() => throw new NotImplementedException();
        HRESULT IOleServices.OleGetClipboard(IDataObject** dataObject) => throw new NotImplementedException();
        HRESULT IOleServices.OleSetClipboard(IDataObject* dataObject) => throw new NotImplementedException();
        bool IOleServices.TryGetObjectFromDataObject<T>(IDataObject* dataObject, string requestedFormat, [NotNullWhen(true)] out T data) => throw new NotImplementedException();
        void IOleServices.ValidateDataStoreData(ref string format, bool autoConvert, object? data) => throw new NotImplementedException();
#endif
    }

    [Fact]
    public void MockOleServices_ValidatePointerBehavior()
    {
        DataObject dataObject = new();
        using ComScope<IDataObject> iDataObject = ComHelpers.GetComScope<IDataObject>(dataObject);
        using AgileComPointer<IDataObject> agileComPointer = new(iDataObject.Value, takeOwnership: false);
        using ComScope<IDataObject> fetched = agileComPointer.GetInterface();

        // We don't get a proxy when in process. Faking a proxy would require not using ComWrappers as we
        // cannot control QueryInterface behavior (it depends on IUnknown being it's pointer).
        Assert.Equal((nint)iDataObject.Value, (nint)fetched.Value);
    }

    [Fact]
    public void SetData_SetsClipboard()
    {
        using ClipboardScope scope = new();
        DataObject dataObject = new();
        HRESULT result = ClipboardCore.SetData(dataObject, copy: false, retryTimes: 1, retryDelay: 0);
        result.Should().Be(HRESULT.S_OK);

        result = ClipboardCore.TryGetData(out var data, out var original, retryTimes: 1, retryDelay: 0);
        using (data)
        {
            result.Should().Be(HRESULT.S_OK);
            data.IsNull.Should().BeFalse();
#if NET
            // This will only hold true on .NET, not .NET Framework for our mock implementation.
            original.Should().BeSameAs(dataObject);
#endif
        }
    }

    [Fact]
    public void Clear_ClearsClipboard()
    {
        HRESULT result;
        DataObject dataObject = new();

        using (ClipboardScope scope = new())
        {
            result = ClipboardCore.SetData(dataObject, copy: false, retryTimes: 1, retryDelay: 0);
            result.Should().Be(HRESULT.S_OK);
        }

        result = ClipboardCore.TryGetData(out var data, out var original, retryTimes: 1, retryDelay: 0);
        using (data)
        {
            result.Should().Be(HRESULT.CLIPBRD_E_BAD_DATA);
            data.IsNull.Should().BeTrue();
            original.Should().BeNull();
        }
    }

    [StaTheory]
    [InlineData("Clear", 0x0305u)]
    [InlineData("SetData", 0x0305u)]
    [InlineData("Flush", 0x0305u)]
    [InlineData("SetDataAndFlush", 0x0305u)]
    [InlineData("TryGetData", 0x0305u)]
    [InlineData("Clear", 0x8001u)]
    [InlineData("SetData", 0x8001u)]
    [InlineData("Flush", 0x8001u)]
    [InlineData("SetDataAndFlush", 0x8001u)]
    [InlineData("TryGetData", 0x8001u)]
    public void Retry_DispatchesSentMessagesWithoutDispatchingPostedMessages(string operation, uint sentMessage)
    {
        using ClipboardScope scope = new();
        DataObject dataObject = new();
        ClipboardCore.SetData(dataObject, copy: false).Should().Be(HRESULT.S_OK);
        using ManualResetEventSlim operationStarted = new();
        int handled = 0;
        int posted = 0;
        using SentMessageWindow window = new(
            () => Volatile.Write(ref handled, 1),
            () => posted++,
            sentMessage);

        ((bool)PInvokeCore.PostMessage((HWND)window.Handle, (uint)0x8000, default, default)).Should().BeTrue();
        bool sent = false;
        Thread reader = new(() =>
        {
            if (operationStarted.Wait(TimeSpan.FromSeconds(5)))
            {
                sent = window.SendRequest();
            }
        });

        reader.Start();
        SetResultCallback(operation, () =>
        {
            operationStarted.Set();
            return Volatile.Read(ref handled) == 1 ? HRESULT.S_OK : HRESULT.CLIPBRD_E_CANT_OPEN;
        });

        try
        {
            HRESULT result = InvokeClipboardOperation(operation, dataObject);
            window.ThrowCallbackException();
            posted.Should().Be(0);
            result.Should().Be(HRESULT.S_OK);
            Volatile.Read(ref handled).Should().Be(1);
            MSG message;
            ((bool)PInvokeCore.PeekMessage(
                &message,
                (HWND)window.Handle,
                0x8000,
                0x8000,
                PEEK_MESSAGE_REMOVE_TYPE.PM_NOREMOVE)).Should().BeTrue();
        }
        finally
        {
            SetResultCallback(operation, null);
            operationStarted.Set();
            reader.Join(TimeSpan.FromSeconds(5)).Should().BeTrue();
        }

        sent.Should().BeTrue();
    }

    [StaTheory]
    [InlineData("Clear", false)]
    [InlineData("SetData", false)]
    [InlineData("Flush", false)]
    [InlineData("SetDataAndFlush", false)]
    [InlineData("TryGetData", false)]
    [InlineData("Clear", true)]
    [InlineData("SetData", true)]
    [InlineData("Flush", true)]
    [InlineData("SetDataAndFlush", true)]
    [InlineData("TryGetData", true)]
    public void Retry_RejectsReentrantClipboardOperations(string operation, bool failOuter)
    {
        using ClipboardScope scope = new();
        DataObject initialData = new();
        initialData.SetData(DataFormatNames.UnicodeText, "initial");
        ClipboardCore.SetData(initialData, copy: false).Should().Be(HRESULT.S_OK);
        DataObject outerData = new();
        outerData.SetData(DataFormatNames.UnicodeText, "outer");
        DataObject nestedData = new();
        nestedData.SetData(DataFormatNames.UnicodeText, "nested");
        using ManualResetEventSlim operationStarted = new();
        bool outerActive = false;
        bool reenteredOuter = false;
        bool inSentHandler = false;
        bool nestedFinished = false;
        int outerAttempts = 0;
        int nestedAttempts = 0;
        HRESULT nestedResult = HRESULT.E_FAIL;
        using SentMessageWindow window = new(
            () =>
            {
                reenteredOuter = outerActive;
                inSentHandler = true;
                try
                {
                    nestedResult = InvokeClipboardOperation(operation, nestedData, retryTimes: 2, retryDelay: 10);
                }
                finally
                {
                    inSentHandler = false;
                    nestedFinished = true;
                }
            },
            () => { },
            sentMessage: 0x8001);
        bool sent = false;
        Thread sender = new(() =>
        {
            if (operationStarted.Wait(TimeSpan.FromSeconds(5)))
            {
                sent = window.SendRequest();
            }
        });

        SetResultCallback(operation, () =>
        {
            if (inSentHandler)
            {
                nestedAttempts++;
                return HRESULT.S_OK;
            }

            outerAttempts++;
            operationStarted.Set();
            return failOuter || !nestedFinished ? HRESULT.CLIPBRD_E_CANT_OPEN : HRESULT.S_OK;
        });
        sender.Start();

        try
        {
            outerActive = true;
            HRESULT result = InvokeClipboardOperation(operation, outerData, retryTimes: 2, retryDelay: 100);
            outerActive = false;
            window.ThrowCallbackException();
            result.Should().Be(failOuter ? HRESULT.CLIPBRD_E_CANT_OPEN : HRESULT.S_OK);
            nestedResult.Should().Be(HRESULT.CLIPBRD_E_CANT_OPEN);
            reenteredOuter.Should().BeTrue();
            outerAttempts.Should().Be(failOuter ? 3 : 2);
            nestedAttempts.Should().Be(0);
        }
        finally
        {
            SetResultCallback(operation, null);
            operationStarted.Set();
            sender.Join(TimeSpan.FromSeconds(5)).Should().BeTrue();
        }

        sent.Should().BeTrue();
        HRESULT readResult = ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out ITestDataObject? actual);
        if (operation == "Clear" && !failOuter)
        {
            readResult.Should().Be(HRESULT.CLIPBRD_E_BAD_DATA);
            actual.Should().BeNull();
        }
        else
        {
            readResult.Should().Be(HRESULT.S_OK);
            string expectedText = operation switch
            {
                "SetData" => failOuter ? "initial" : "outer",
                "SetDataAndFlush" => "outer",
                _ => "initial"
            };
            actual.Should().NotBeNull();
            actual!.GetData(DataFormatNames.UnicodeText).Should().Be(expectedText);
        }
    }

    [StaFact]
    public void Retry_RejectsReentryAcrossOleServices()
    {
        using ClipboardScope scope = new();
        using ManualResetEventSlim operationStarted = new();
        int outerAttempts = 0;
        int nestedAttempts = 0;
        HRESULT nestedResult = HRESULT.E_FAIL;
        using SentMessageWindow window = new(
            () => nestedResult = ClipboardCore<MockOleServices<SentMessageWindow>>.Clear(),
            () => { },
            sentMessage: 0x8001);

        MockOleServices<ClipboardCoreTests>.OleSetClipboardResult = () =>
        {
            operationStarted.Set();
            return ++outerAttempts == 1 ? HRESULT.CLIPBRD_E_CANT_OPEN : HRESULT.S_OK;
        };
        MockOleServices<SentMessageWindow>.OleSetClipboardResult = () =>
        {
            nestedAttempts++;
            return HRESULT.S_OK;
        };
        bool sent = false;
        Thread sender = new(() =>
        {
            if (operationStarted.Wait(TimeSpan.FromSeconds(5)))
            {
                sent = window.SendRequest();
            }
        });

        sender.Start();
        try
        {
            ClipboardCore.Clear(retryTimes: 1, retryDelay: 100).Should().Be(HRESULT.S_OK);
            window.ThrowCallbackException();
            nestedResult.Should().Be(HRESULT.CLIPBRD_E_CANT_OPEN);
            nestedAttempts.Should().Be(0);

            ClipboardCore<MockOleServices<SentMessageWindow>>.Clear().Should().Be(HRESULT.S_OK);
            nestedAttempts.Should().Be(1);
        }
        finally
        {
            MockOleServices<ClipboardCoreTests>.OleSetClipboardResult = null;
            MockOleServices<SentMessageWindow>.OleSetClipboardResult = null;
            operationStarted.Set();
            sender.Join(TimeSpan.FromSeconds(5)).Should().BeTrue();
        }

        sent.Should().BeTrue();
    }

    [StaFact]
    public void Retry_DoesNotBlockNativeOleCallbacks()
    {
        using ClipboardScope scope = new();
        DataObject dataObject = new();
        ClipboardCore.SetData(dataObject, copy: false).Should().Be(HRESULT.S_OK);
        HRESULT callbackResult = HRESULT.E_FAIL;
        bool callbackHasData = false;
        MockOleServices<ClipboardCoreTests>.OleSetClipboardResult = () =>
        {
            callbackResult = ClipboardCore.TryGetData(out var data, out _, retryTimes: 0, retryDelay: 0);
            using (data)
            {
                callbackHasData = !data.IsNull;
            }

            return HRESULT.S_OK;
        };

        try
        {
            ClipboardCore.Clear().Should().Be(HRESULT.S_OK);
            callbackResult.Should().Be(HRESULT.S_OK);
            callbackHasData.Should().BeTrue();
        }
        finally
        {
            MockOleServices<ClipboardCoreTests>.OleSetClipboardResult = null;
        }
    }

    [Theory]
    [InlineData("Clear", 0)]
    [InlineData("SetData", 0)]
    [InlineData("Flush", 0)]
    [InlineData("SetDataAndFlush", 0)]
    [InlineData("TryGetData", 0)]
    [InlineData("Clear", 20)]
    [InlineData("SetData", 20)]
    [InlineData("Flush", 20)]
    [InlineData("SetDataAndFlush", 20)]
    [InlineData("TryGetData", 20)]
    public void Retry_PreservesAttemptLimitAndFailure(string operation, int retryDelay)
    {
        using ClipboardScope scope = new();
        DataObject dataObject = new();
        int attempts = 0;
        SetResultCallback(operation, () =>
        {
            attempts++;
            return HRESULT.CLIPBRD_E_CANT_OPEN;
        });

        try
        {
            InvokeClipboardOperation(operation, dataObject, retryTimes: 2, retryDelay)
                .Should().Be(HRESULT.CLIPBRD_E_CANT_OPEN);
            attempts.Should().Be(3);
        }
        finally
        {
            SetResultCallback(operation, null);
        }
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(2, false, false)]
    [InlineData(2, true, false)]
    [InlineData(2, false, true)]
    public void Retry_SetDataAndFlushPreservesIndependentAttemptLimits(int retryTimes, bool failSet, bool failFlush)
    {
        using ClipboardScope scope = new();
        DataObject dataObject = new();
        int setAttempts = 0;
        int flushAttempts = 0;
        MockOleServices<ClipboardCoreTests>.OleSetClipboardResult = () =>
            ++setAttempts <= retryTimes || failSet ? HRESULT.CLIPBRD_E_CANT_OPEN : HRESULT.S_OK;
        MockOleServices<ClipboardCoreTests>.OleFlushClipboardResult = () =>
            ++flushAttempts <= retryTimes || failFlush ? HRESULT.E_FAIL : HRESULT.S_OK;

        try
        {
            HRESULT expected = failSet
                ? HRESULT.CLIPBRD_E_CANT_OPEN
                : failFlush ? HRESULT.E_FAIL : HRESULT.S_OK;
            ClipboardCore.SetData(dataObject, copy: true, retryTimes, retryDelay: 0).Should().Be(expected);
            setAttempts.Should().Be(retryTimes + 1);
            flushAttempts.Should().Be(failSet ? 0 : retryTimes + 1);
        }
        finally
        {
            MockOleServices<ClipboardCoreTests>.OleSetClipboardResult = null;
            MockOleServices<ClipboardCoreTests>.OleFlushClipboardResult = null;
        }
    }

    private static void SetResultCallback(string operation, Func<HRESULT>? callback)
    {
        switch (operation)
        {
            case "Clear":
            case "SetData":
                MockOleServices<ClipboardCoreTests>.OleSetClipboardResult = callback;
                break;
            case "Flush":
            case "SetDataAndFlush":
                MockOleServices<ClipboardCoreTests>.OleFlushClipboardResult = callback;
                break;
            case "TryGetData":
                MockOleServices<ClipboardCoreTests>.OleGetClipboardResult = callback;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    private static HRESULT InvokeClipboardOperation(
        string operation,
        DataObject dataObject,
        int retryTimes = 10,
        int retryDelay = 100)
    {
        switch (operation)
        {
            case "Clear":
                return ClipboardCore.Clear(retryTimes, retryDelay);
            case "SetData":
                return ClipboardCore.SetData(dataObject, copy: false, retryTimes, retryDelay);
            case "Flush":
                return ClipboardCore.Flush(retryTimes, retryDelay);
            case "SetDataAndFlush":
                return ClipboardCore.SetData(dataObject, copy: true, retryTimes, retryDelay);
            case "TryGetData":
                HRESULT result = ClipboardCore.TryGetData(out var data, out _, retryTimes, retryDelay);
                data.Dispose();
                return result;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    private sealed class SentMessageWindow : IDisposable
    {
        private readonly WindowProcedure _procedure;
        private readonly nint _previousProcedure;
        private readonly uint _sentMessage;
        private ExceptionDispatchInfo? _callbackException;

        public nint Handle { get; }

        public SentMessageWindow(Action sent, Action posted, uint sentMessage = 0x0305)
        {
            _sentMessage = sentMessage;
            Handle = CreateWindowExW(0, "STATIC", null, 0, 0, 0, 0, 0, -3, 0, 0, 0);
            if (Handle == 0)
            {
                throw new Win32Exception();
            }

            _procedure = (window, message, wParam, lParam) =>
            {
                if (message == _sentMessage)
                {
                    try
                    {
                        sent();
                    }
                    catch (Exception exception)
                    {
                        _callbackException = ExceptionDispatchInfo.Capture(exception);
                    }

                    return 0;
                }

                if (message == 0x8000)
                {
                    posted();
                    return 0;
                }

                return CallWindowProcW(_previousProcedure, window, message, wParam, lParam);
            };

            nint procedure = Marshal.GetFunctionPointerForDelegate(_procedure);
            _previousProcedure = sizeof(nint) == 8
                ? SetWindowLongPtrW(Handle, -4, procedure)
                : SetWindowLongW(Handle, -4, procedure);
            if (_previousProcedure == 0)
            {
                int error = Marshal.GetLastWin32Error();
                DestroyWindow(Handle);
                throw new Win32Exception(error);
            }
        }

        public bool SendRequest() =>
            SendMessageTimeoutW(Handle, _sentMessage, 0, 0, 3, 3000, out _) != 0;

        public void ThrowCallbackException() => _callbackException?.Throw();

        public void Dispose()
        {
            DestroyWindow(Handle).Should().BeTrue();
            GC.KeepAlive(_procedure);
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate nint WindowProcedure(nint window, uint message, nuint wParam, nint lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern nint CreateWindowExW(
            uint extendedStyle, string className, string? windowName, uint style,
            int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern nint SetWindowLongPtrW(nint window, int index, nint value);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLongW(nint window, int index, nint value);

        [DllImport("user32.dll")]
        private static extern nint CallWindowProcW(nint previous, nint window, uint message, nuint wParam, nint lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern nint SendMessageTimeoutW(
            nint window, uint message, nuint wParam, nint lParam, uint flags, uint timeout, out nuint result);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyWindow(nint window);
    }

    [Fact]
    public void RoundTrip_Text()
    {
        using ClipboardScope scope = new();
        DataObject dataObject = new();
        dataObject.SetData(DataFormatNames.Text, "Hello, World!");
        HRESULT result = ClipboardCore.SetData(dataObject, copy: false, retryTimes: 1, retryDelay: 0);
        result.Should().Be(HRESULT.S_OK);

        result = ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var data, retryTimes: 1, retryDelay: 0);
        result.Should().Be(HRESULT.S_OK);
        data.Should().NotBeNull();
        data!.GetDataPresent(DataFormatNames.Text).Should().BeTrue();
        data.GetData(DataFormatNames.Text).Should().Be("Hello, World!");

        data.GetDataPresent(DataFormatNames.UnicodeText).Should().BeTrue();
        data.GetData(DataFormatNames.UnicodeText).Should().Be("Hello, World!");

#if NET
        // On .NET the original DataObject is unwrapped, so the DataStore distinguishes between
        // explicitly stored and auto-converted formats. On .NET Framework, a NativeToManagedAdapter
        // wraps the COM pointer, and the COM round-trip does not preserve that distinction.
        data.GetDataPresent(DataFormatNames.UnicodeText, autoConvert: false).Should().BeFalse();
        data.GetData(DataFormatNames.UnicodeText, autoConvert: false).Should().BeNull();
#endif

        IDataObjectInternal iDataObject = data.Should().BeAssignableTo<IDataObjectInternal>().Subject;
        iDataObject.TryGetData(out string? text).Should().BeTrue();
        text.Should().Be("Hello, World!");

        iDataObject.TryGetData(DataFormatNames.Text, out text).Should().BeTrue();
        text.Should().Be("Hello, World!");
        iDataObject.TryGetData(DataFormatNames.UnicodeText, out text).Should().BeTrue();
        text.Should().Be("Hello, World!");
#if NET
        iDataObject.TryGetData(DataFormatNames.UnicodeText, autoConvert: false, out text).Should().BeFalse();
        text.Should().BeNull();
#endif
    }

    [Fact]
    public void DerivedDataObject_DataPresent()
    {
        // https://github.com/dotnet/winforms/issues/12789
        SomeDataObject data = new();

        // This was provided as a workaround for the above and should not break, but should
        // also work without it.
        data.SetData(SomeDataObject.Format, data);

        ClipboardCore.SetData(data, copy: false, retryTimes: 1, retryDelay: 0);
        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var outData).Should().Be(HRESULT.S_OK);
        outData!.GetDataPresent(SomeDataObject.Format).Should().BeTrue();
    }

    internal class SomeDataObject : DataObject
    {
        public static string Format => "SomeDataObjectId";
        public override string[] GetFormats() => [Format];

        public override bool GetDataPresent(string format, bool autoConvert)
            => format == Format || base.GetDataPresent(format, autoConvert);
    }

#if NET
    // This feature currently only works with the .NET implementation of the clipboard code.
    [Fact]
    public void SerializableObject_InProcess_DoesNotUseBinaryFormatter()
    {
        // This test ensures that the SerializableObject does not use BinaryFormatter when running in process.
        using ClipboardScope scope = new();

        DataObject dataObject = new();
        SerializablePerson person = new() { Name = "John Doe", Age = 30 };
        dataObject.SetData(person);
        HRESULT result = ClipboardCore.SetData(dataObject, copy: false, retryTimes: 1, retryDelay: 0);
        result.Should().Be(HRESULT.S_OK);

        result = ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var data, retryTimes: 1, retryDelay: 0);
        result.Should().Be(HRESULT.S_OK);
        data.Should().NotBeNull();
        data!.GetDataPresent(typeof(SerializablePerson).FullName!).Should().BeTrue();

        data.GetData(typeof(SerializablePerson).FullName!).Should().BeSameAs(person);
    }
#endif

    [Serializable]
    internal class SerializablePerson
    {
        public string Name { get; set; } = "DefaultName";
        public int Age { get; set; }
    }

    [Fact]
    public void Clear_InvokeMultipleTimes_Success()
    {
        ClipboardCore.Clear();
        HRESULT result = ClipboardCore.TryGetData(out var data, out var original, retryTimes: 1, retryDelay: 0);
        using (data)
        {
            result.Should().Be(HRESULT.CLIPBRD_E_BAD_DATA);
            data.IsNull.Should().BeTrue();
            original.Should().BeNull();
        }

        ClipboardCore.Clear();
        result = ClipboardCore.TryGetData(out var data1, out var original1, retryTimes: 1, retryDelay: 0);
        using (data1)
        {
            result.Should().Be(HRESULT.CLIPBRD_E_BAD_DATA);
            data1.IsNull.Should().BeTrue();
            original1.Should().BeNull();
        }
    }

    [Fact]
    public void Contains_InvokeMultipleTimes_Success()
    {
        DataObject dataObject = new();
        HRESULT result = ClipboardCore.SetData(dataObject, copy: false, retryTimes: 1, retryDelay: 0);
        result.Should().Be(HRESULT.S_OK);

        ClipboardCore.Clear();

        result = ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var data, retryTimes: 1, retryDelay: 0);
        HRESULT result2 = ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var data2, retryTimes: 1, retryDelay: 0);
        result.Should().Be(result2);
        result.Should().Be(HRESULT.CLIPBRD_E_BAD_DATA);

        data.Should().Be(data2);
        data.Should().BeNull();
    }

    [Theory]
    [StringWithNullData]
    public void ContainsData_InvokeMultipleTimes_Success(string? format)
    {
        SetAndGetClipboardDataMultipleTimes(format, null!, out ITestDataObject? outData1, out ITestDataObject? outData2);

        outData1!.GetFormats().Should().BeEquivalentTo(outData2!.GetFormats());
    }

    [Theory]
    [EnumData<TextDataFormat>]
    public void ContainsText_TextDataFormat_InvokeMultipleTimes_Success(string format)
    {
        SetAndGetClipboardDataMultipleTimes(format, null!, out ITestDataObject? outData1, out ITestDataObject? outData2);

        outData1!.GetFormats().Contains(format).Should().BeTrue();
        outData1!.GetFormats().Should().BeEquivalentTo(outData2!.GetFormats());
    }

    [Fact]
    public void GetAudioStream_InvokeMultipleTimes_Success()
    {
        string testData = "WaveAudio";
        string format = DataFormatNames.WaveAudio;
        SetAndGetClipboardDataMultipleTimes(format, testData, out ITestDataObject? outData1, out ITestDataObject? outData2);

        VerifyResult(testData, format, outData1, outData2);
    }

    [Fact]
    public void GetDataObject_InvokeMultipleTimes_Success()
    {
        SetAndGetClipboardDataMultipleTimes(null, null!, out ITestDataObject? outData1, out ITestDataObject? outData2);

        outData1.Should().NotBeNull();
        outData2.Should().NotBeNull();
        outData1.GetFormats().Should().BeEquivalentTo(outData2.GetFormats());
    }

    [Fact]
    public void GetFileDropList_InvokeMultipleTimes_Success()
    {
        string[] testData = ["FileDrop"];
        string format = DataFormatNames.FileDrop;

        DataObject dataObject = new();
        dataObject.SetData(format, testData);
        HRESULT result = ClipboardCore.SetData(dataObject, copy: false, retryTimes: 1, retryDelay: 0);
        result.Should().Be(HRESULT.S_OK);

        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var outData1, retryTimes: 1, retryDelay: 0);
        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var outData2, retryTimes: 1, retryDelay: 0);

        outData1.Should().NotBeNull();
        outData2.Should().NotBeNull();
        outData1.GetDataPresent(format).Should().BeTrue();
        outData1.GetData(format, autoConvert: false).Should().BeEquivalentTo(testData);
        outData1.GetData(format, autoConvert: false).Should().BeEquivalentTo(outData2.GetData(format, autoConvert: false));
    }

    [Fact]
    public void GetImage_InvokeMultipleTimes_Success()
    {
        string testData = "Bitmap";
        string format = DataFormatNames.Bitmap;
        SetAndGetClipboardDataMultipleTimes(format, testData, out ITestDataObject? outData1, out ITestDataObject? outData2);

        VerifyResult(testData, format, outData1, outData2);
    }

    [Fact]
    public void GetText_InvokeMultipleTimes_Success()
    {
        string testData = "Text";
        string format = DataFormatNames.UnicodeText;
        SetAndGetClipboardDataMultipleTimes(format, testData, out ITestDataObject? outData1, out ITestDataObject? outData2);

        VerifyResult(testData, format, outData1, outData2);
    }

    [Theory]
    [EnumData<TextDataFormat>]
    public void GetText_TextDataFormat_InvokeMultipleTimes_Success(string format)
    {
        string testData = "Text";
        SetAndGetClipboardDataMultipleTimes(format, testData, out ITestDataObject? outData1, out ITestDataObject? outData2);

        VerifyResult(testData, format, outData1, outData2);
    }

    private static void SetAndGetClipboardDataMultipleTimes(string? format, string data, out ITestDataObject? outData1, out ITestDataObject? outData2)
    {
        DataObject dataObject = string.IsNullOrEmpty(format) ? new() : new(format!, data);
        HRESULT result = ClipboardCore.SetData(dataObject, copy: false, retryTimes: 1, retryDelay: 0);
        result.Should().Be(HRESULT.S_OK);

        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out outData1, retryTimes: 1, retryDelay: 0);
        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out outData2, retryTimes: 1, retryDelay: 0);
    }

    private static void VerifyResult(string testData, string format, ITestDataObject? outData1, ITestDataObject? outData2)
    {
        outData1.Should().NotBeNull();
        outData2.Should().NotBeNull();
        outData1.GetDataPresent(format).Should().BeTrue();
        outData1.GetData(format, autoConvert: false).Should().Be(testData);
        outData1.GetData(format, autoConvert: false).Should().Be(outData2.GetData(format, autoConvert: false));
    }

    [Fact]
    public void SetData_Int_GetReturnsExpected()
    {
        ClipboardCore.SetData(new DataObject(SomeDataObject.Format, 1), copy: false, retryTimes: 1, retryDelay: 0);
        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var outData, retryTimes: 1, retryDelay: 0);
        outData.Should().NotBeNull();
        outData.GetDataPresent("SomeDataObjectId").Should().BeTrue();
        outData.GetData("SomeDataObjectId").Should().Be(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    [InlineData(null)]
    public void SetData_EmptyOrWhitespaceFormat_ThrowsArgumentException(string? format)
    {
        Action action = () => ClipboardCore.SetData(new DataObject(format!, "data"), copy: true);
        action.Should().Throw<ArgumentException>().WithParameterName("format");
    }

    [Fact]
    public void SetFileDropList_NullFilePaths_ThrowsArgumentNullException()
    {
        Action action = () => ClipboardCore.SetFileDropList(null!);
        action.Should().Throw<ArgumentNullException>().WithParameterName("filePaths");
    }

    [Fact]
    public void SetFileDropList_EmptyFilePaths_ThrowsArgumentException()
    {
        Action action = static () => ClipboardCore.SetFileDropList([]);
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("\0")]
    public void SetFileDropList_InvalidFileInPaths_ThrowsArgumentException(string filePath)
    {
        StringCollection filePaths =
        [
            filePath
        ];
        Action action = () => ClipboardCore.SetFileDropList(filePaths);
        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SetText_InvokeString_GetReturnsExpected()
    {
        ClipboardCore.SetData(new DataObject(DataFormatNames.UnicodeText, "text"), copy: false, retryTimes: 1, retryDelay: 0);
        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var outData, retryTimes: 1, retryDelay: 0);
        outData.Should().NotBeNull();
        outData.GetDataPresent(DataFormatNames.UnicodeText).Should().BeTrue();
        outData.GetData(DataFormatNames.UnicodeText).Should().Be("text");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\t")]
    public void GetData_NullOrEmptyFormat_Returns_Null(string? format)
    {
        ClipboardCore.SetData(new DataObject(SomeDataObject.Format, null!), copy: false, retryTimes: 1, retryDelay: 0);
        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var outData, retryTimes: 1, retryDelay: 0);
        outData.Should().NotBeNull();
        outData.GetDataPresent(format!).Should().BeFalse();
    }

    [Theory]
    [EnumData<TextDataFormat>]
    public void GetData_InvalidFormat_Returns_Null(string format)
    {
        ClipboardCore.SetData(new DataObject(SomeDataObject.Format, null!), copy: false, retryTimes: 1, retryDelay: 0);
        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var outData, retryTimes: 1, retryDelay: 0);
        outData.Should().NotBeNull();
        outData.GetData(format).Should().BeNull();
    }

    [Theory]
    [InlineData(new byte[] { 1, 2, 3 })]
    [InlineData(new byte[] { })]
    [InlineData(null)]
    public void SetAudio_InvokeByteArray_GetReturnsExpected(byte[]? audioBytes)
    {
        DataObject dataObject = new(DataFormatNames.WaveAudio, audioBytes!);
        HRESULT result = ClipboardCore.SetData(dataObject, copy: false, retryTimes: 1, retryDelay: 0);
        result.Should().Be(HRESULT.S_OK);

        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var outData, retryTimes: 1, retryDelay: 0);
        outData.Should().NotBeNull();
        outData.GetDataPresent(DataFormatNames.WaveAudio).Should().BeTrue();
        outData.GetData(DataFormatNames.WaveAudio).Should().BeEquivalentTo(audioBytes);
    }

    public static IEnumerable<TheoryDataRow<Stream, byte[]>> GetEmptyStreamData()
    {
        yield return new TheoryDataRow<Stream, byte[]>(new MemoryStream([1, 2, 3]), [1, 2, 3]);
    }

    [Theory]
    [MemberData(nameof(GetEmptyStreamData))]
    public void SetAudio_InvokeStream_GetReturnsExpected(Stream audioStream, byte[] audioBytes)
    {
        DataObject dataObject = new(DataFormatNames.WaveAudio, audioStream);
        HRESULT result = ClipboardCore.SetData(dataObject, copy: false, retryTimes: 1, retryDelay: 0);
        result.Should().Be(HRESULT.S_OK);

        ClipboardCore.GetDataObject<DataObject, ITestDataObject>(out var outData, retryTimes: 1, retryDelay: 0);
        outData.Should().NotBeNull();
        outData.GetDataPresent(DataFormatNames.WaveAudio).Should().BeTrue();
        outData.GetData(DataFormatNames.WaveAudio).Should().BeOfType<MemoryStream>().Which.ToArray().Should().Equal(audioBytes);
    }
}
