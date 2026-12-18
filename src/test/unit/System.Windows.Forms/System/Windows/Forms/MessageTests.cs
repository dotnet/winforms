// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Runtime.InteropServices;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class MessageTests
{
    [Theory]
    [CommonMemberData(typeof(CommonTestHelper), nameof(CommonTestHelper.GetIntPtrTheoryData))]
    public void Message_HWnd_Set_GetReturnsExpected(IntPtr value)
    {
        Message message = new()
        {
            HWnd = value
        };
        Assert.Equal(value, message.HWnd);

        // Set same.
        message.HWnd = value;
        Assert.Equal(value, message.HWnd);
    }

    [Theory]
    [IntegerData<int>]
    public void Message_Msg_Set_GetReturnsExpected(int value)
    {
        Message message = new()
        {
            Msg = value
        };
        Assert.Equal(value, message.Msg);

        // Set same.
        message.Msg = value;
        Assert.Equal(value, message.Msg);
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelper), nameof(CommonTestHelper.GetIntPtrTheoryData))]
    public void Message_WParam_Set_GetReturnsExpected(IntPtr value)
    {
        Message message = new()
        {
            WParam = value
        };
        Assert.Equal(value, message.WParam);
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelper), nameof(CommonTestHelper.GetIntPtrTheoryData))]
    public void Message_LParam_Set_GetReturnsExpected(IntPtr value)
    {
        Message message = new()
        {
            LParam = value
        };
        Assert.Equal(value, message.LParam);

        // Set same.
        message.LParam = value;
        Assert.Equal(value, message.LParam);
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelper), nameof(CommonTestHelper.GetIntPtrTheoryData))]
    public void Message_Result_Set_GetReturnsExpected(IntPtr value)
    {
        Message message = new()
        {
            Result = value
        };
        Assert.Equal(value, message.Result);

        // Set same.
        message.Result = value;
        Assert.Equal(value, message.Result);
    }

    public static IEnumerable<TheoryDataRow<IntPtr>> NativeWidthValues_TestData()
    {
        yield return new(nint.MinValue);
        yield return new(nint.MaxValue);

        if (Environment.Is64BitProcess)
        {
            // These values equal nint.MinValue in a 32-bit process, so they are only distinct in a 64-bit process.
            yield return new((nint)int.MinValue);
            yield return new(unchecked((nint)(nuint)0x8000_0000u));

            yield return new(unchecked((nint)0x0000_0001_0000_0000L));
            yield return new(unchecked((nint)0x7FFF_FFFF_8000_0000L));
            yield return new(unchecked((nint)unchecked((long)0xFFFF_FFFE_0000_0001UL)));
        }
    }

    [Theory]
    [MemberData(nameof(NativeWidthValues_TestData))]
    public void Message_NativeWidthProperties_Set_GetReturnsExpected(IntPtr value)
    {
        // Pointer-sized properties keep the sign bit and every bit of the native width, including bits above the
        // low 32 bits in a 64-bit process. The four properties get pairwise-distinct values that keep or invert the
        // high bits of the row value, so a getter or setter wired to the wrong field is detected.
        nint hWnd = value;
        nint wParam = ~hWnd;
        nint lParam = hWnd ^ 0x0F0F;
        nint result = ~lParam;
        Message message = new()
        {
            HWnd = hWnd,
            WParam = wParam,
            LParam = lParam,
            Result = result
        };

        Assert.Equal(hWnd, message.HWnd);
        Assert.Equal(wParam, message.WParam);
        Assert.Equal((nuint)wParam, (nuint)message.WParamInternal);
        Assert.Equal(lParam, message.LParam);
        Assert.Equal(lParam, (nint)message.LParamInternal);
        Assert.Equal(result, message.Result);
        Assert.Equal(result, (nint)message.ResultInternal);
    }

    public static IEnumerable<TheoryDataRow<IntPtr, int, IntPtr, IntPtr>> Create_TestData()
    {
        yield return new((IntPtr)(-1), -1, (IntPtr)(-1), (IntPtr)(-1));
        yield return new(IntPtr.Zero, 1, IntPtr.Zero, IntPtr.Zero);
        yield return new((IntPtr)1, 1, (IntPtr)1, (IntPtr)1);

        // Distinct values per argument so that a field mix-up is detected.
        yield return new((IntPtr)0x1234, 0x0100, (IntPtr)0x5678, (IntPtr)(-0x9ABC));

        // Signed extremes of the native width and of the message id. The int extremes equal the native extremes in a
        // 32-bit process, so each row keeps all four values distinct in both process widths.
        yield return new(nint.MaxValue, int.MinValue, (IntPtr)(-2), (IntPtr)2);
        yield return new(nint.MinValue, int.MaxValue, (IntPtr)3, (IntPtr)(-3));
        yield return new((IntPtr)4, -4, nint.MinValue, nint.MaxValue);
        yield return new((IntPtr)(-5), 5, nint.MaxValue, nint.MinValue);

        // The 32-bit sign bit as an unsigned native value: negative in a 32-bit process, positive in a 64-bit process.
        yield return new(
            unchecked((nint)(nuint)0x8000_0000u),
            0x8000,
            unchecked((nint)(nuint)uint.MaxValue),
            unchecked((nint)(nuint)0x8000_0001u));

        if (Environment.Is64BitProcess)
        {
            // Bits above the low 32 bits must survive without truncation or sign changes.
            yield return new(
                unchecked((nint)0x0000_0001_0000_0002L),
                0x0400,
                unchecked((nint)0x7FFF_FFFF_0000_0000L),
                unchecked((nint)0x1234_5678_9ABC_DEF0L));
            yield return new(
                unchecked((nint)unchecked((long)0xFFFF_FFFF_0000_0001UL)),
                -2,
                unchecked((nint)unchecked((long)0x8000_0000_FFFF_FFFFUL)),
                unchecked((nint)unchecked((long)0xFEDC_BA98_7654_3210UL)));
        }
    }

    [Theory]
    [MemberData(nameof(Create_TestData))]
    public void Message_Create_Invoke_ReturnsExpected(IntPtr hWnd, int msg, IntPtr wparam, IntPtr lparam)
    {
        // Create stores each argument in its own field without truncating native-width values and starts with a
        // zero result.
        Message message = Message.Create(hWnd, msg, wparam, lparam);
        Assert.Equal(hWnd, message.HWnd);
        Assert.Equal(msg, message.Msg);
        Assert.Equal(wparam, message.WParam);
        Assert.Equal(lparam, message.LParam);
        Assert.Equal(IntPtr.Zero, message.Result);

        Assert.Equal(unchecked((uint)msg), (uint)message.MsgInternal);
        Assert.Equal(unchecked((nuint)wparam), (nuint)message.WParamInternal);
        Assert.Equal((nint)lparam, (nint)message.LParamInternal);
        Assert.Equal((nint)0, (nint)message.ResultInternal);
    }

    public static IEnumerable<TheoryDataRow<IntPtr, uint, IntPtr, IntPtr>> CreateNative_TestData()
    {
        // All-zero baseline; the remaining rows use distinct values per argument so a field mix-up is detected.
        yield return new(IntPtr.Zero, 0u, IntPtr.Zero, IntPtr.Zero);
        yield return new((IntPtr)0x1234, 0x0100u, (IntPtr)0x5678, (IntPtr)(-0x9ABC));

        // Unsigned message ids above int.MaxValue, and WPARAM values with the sign bit set. Each row keeps the four bit
        // patterns distinct in both process widths.
        yield return new(nint.MaxValue, 0x8000_0000u, unchecked((nint)nuint.MaxValue), (nint)(-2));
        yield return new(nint.MinValue, uint.MaxValue, nint.MinValue + 1, nint.MaxValue);
        yield return new(
            unchecked((nint)(nuint)0x8000_0000u),
            0xC000_0001u,
            unchecked((nint)(nuint)0x8000_0001u),
            unchecked((nint)(nuint)uint.MaxValue));

        if (Environment.Is64BitProcess)
        {
            // Bits above the low 32 bits must survive without truncation or sign changes.
            yield return new(
                unchecked((nint)0x0000_0001_0000_0002L),
                0xFFFF_0000u,
                unchecked((nint)unchecked((long)0x8000_0000_0000_0001UL)),
                unchecked((nint)unchecked((long)0xFEDC_BA98_7654_3210UL)));
        }
    }

    [Theory]
    [MemberData(nameof(CreateNative_TestData))]
    public unsafe void Message_Create_NativeOverloads_RetainFullWidth(IntPtr hWnd, uint msg, IntPtr wparam, IntPtr lparam)
    {
        // The native-typed Create overloads, including the one that reads a MSG structure, reinterpret the unsigned
        // message id and WPARAM bit for bit, keep the signed LPARAM, start with a zero result, and convert back to an
        // identical MSG. No window is involved; the handle value is only stored.
        MSG native = new()
        {
            hwnd = (HWND)hWnd,
            message = msg,
            wParam = (WPARAM)(nuint)wparam,
            lParam = (LPARAM)lparam
        };

        Message[] messages =
        [
            Message.Create((HWND)hWnd, msg, (WPARAM)(nuint)wparam, (LPARAM)lparam),
            Message.Create((HWND)hWnd, (MessageId)msg, (WPARAM)(nuint)wparam, (LPARAM)lparam),
            Message.Create(&native)
        ];

        foreach (Message message in messages)
        {
            Assert.Equal(hWnd, message.HWnd);
            Assert.Equal(unchecked((int)msg), message.Msg);
            Assert.Equal(msg, (uint)message.MsgInternal);
            Assert.Equal(wparam, message.WParam);
            Assert.Equal((nuint)wparam, (nuint)message.WParamInternal);
            Assert.Equal(lparam, message.LParam);
            Assert.Equal(IntPtr.Zero, message.Result);

            MSG roundTrip = message.ToMSG();
            Assert.Equal((HWND)hWnd, roundTrip.hwnd);
            Assert.Equal(msg, roundTrip.message);
            Assert.Equal((nuint)wparam, (nuint)roundTrip.wParam);
            Assert.Equal((nint)lparam, (nint)roundTrip.lParam);
        }
    }

    public static IEnumerable<TheoryDataRow<Message, object, bool>> Equals_TestData()
    {
        static Message Create(IntPtr hWnd, int msg, IntPtr wparam, IntPtr lparam, IntPtr result)
        {
            Message message = Message.Create(hWnd, msg, wparam, lparam);
            message.Result = result;
            return message;
        }

        yield return new(
            Create(1, 2, 3, 4, 5),
            Create(1, 2, 3, 4, 5),
            true);
        yield return new(
            Create(1, 2, 3, 4, 5),
            Create(2, 2, 3, 4, 5),
            false);
        yield return new(
            Create(1, 2, 3, 4, 5),
            Create(1, 3, 3, 4, 5),
            false);
        yield return new(
            Create(1, 2, 3, 4, 5),
            Create(1, 2, 4, 4, 5),
            false);
        yield return new(
            Create(1, 2, 3, 4, 5),
            Create(1, 2, 3, 5, 5),
            false);
        yield return new(
            Create(1, 2, 3, 4, 5),
            Create(1, 2, 3, 4, 6),
            false);

        yield return new(
            Create(-1, -1, -1, -1, -1),
            Create(-1, -1, -1, -1, -1),
            true);
        yield return new(
            Create(1, 2, 3, 4, 5),
            new Message { HWnd = 1, Msg = 2, WParam = 3, LParam = 4, Result = 5 },
            true);
        yield return new(
            Create(0, 0, 0, 0, 0),
            default(Message),
            true);
        yield return new(
            Create(0, 0, 0, 0, 0),
            Create(0, 0, 0, 0, 1),
            false);

        if (IntPtr.Size == 8)
        {
            // Native-sized fields compare all 64 bits, not just the low 32.
            nint high = unchecked((nint)(1L << 32));
            yield return new(Create(0, 0, 0, 0, 0), Create(high, 0, 0, 0, 0), false);
            yield return new(Create(0, 0, 0, 0, 0), Create(0, 0, high, 0, 0), false);
            yield return new(Create(0, 0, 0, 0, 0), Create(0, 0, 0, high, 0), false);
            yield return new(Create(0, 0, 0, 0, 0), Create(0, 0, 0, 0, high), false);
        }

        yield return new(
            Create(1, 2, 3, 4, 5),
            new(),
            false);
        yield return new(
            Create(1, 2, 3, 4, 5),
            (IntPtr)1,
            false);
        yield return new(
            Create(1, 2, 3, 4, 5),
            null,
            false);
    }

    [Theory]
    [MemberData(nameof(Equals_TestData))]
    public void Message_Equals_Invoke_ReturnsExpected(Message message, object other, bool expected)
    {
        // Every comparison path (object, typed, operators) agrees, is symmetric, and equal
        // messages built independently produce the same hash code.
        if (other is Message otherMessage)
        {
            Assert.Equal(expected, message.Equals(otherMessage));
            Assert.Equal(expected, otherMessage.Equals(message));
            Assert.Equal(expected, otherMessage.Equals((object)message));
            Assert.Equal(expected, message == otherMessage);
            Assert.Equal(expected, otherMessage == message);
            Assert.Equal(!expected, message != otherMessage);
            Assert.Equal(!expected, otherMessage != message);

            if (expected)
            {
                Assert.Equal(message.GetHashCode(), otherMessage.GetHashCode());
            }
        }

        Assert.Equal(expected, message.Equals(other));
    }

    [Fact]
    public void Message_Default_EqualsZeroCreatedMessage()
    {
        // A default Message carries zero in every field and is indistinguishable from one created from zeros.
        Message message = default;
        Assert.Equal(IntPtr.Zero, message.HWnd);
        Assert.Equal(0, message.Msg);
        Assert.Equal(IntPtr.Zero, message.WParam);
        Assert.Equal(IntPtr.Zero, message.LParam);
        Assert.Equal(IntPtr.Zero, message.Result);

        Message created = Message.Create(IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero);
        Assert.True(message.Equals(created));
        Assert.True(message == created);
        Assert.Equal(message.GetHashCode(), created.GetHashCode());
        Assert.Equal(message.ToString(), created.ToString());
    }

    [Fact]
    public void Message_GetHashCode_Invoke_ReturnsExpected()
    {
        // The hash code is stable across calls and matches for equal messages produced independently,
        // whether by Create or by setting each property.
        Message message = Message.Create(1, 2, 3, 4);
        message.Result = 5;
        Message other = new()
        {
            HWnd = 1,
            Msg = 2,
            WParam = 3,
            LParam = 4,
            Result = 5
        };

        Assert.Equal(message, other);
        Assert.Equal(message.GetHashCode(), message.GetHashCode());
        Assert.Equal(message.GetHashCode(), other.GetHashCode());
        Assert.Equal(message.GetHashCode(), ((object)other).GetHashCode());
    }

    [Fact]
    public void Message_GetLParam_Invoke_ReturnsExpected()
    {
        // Write the native layout independently of the managed struct, including its padding.
        const int NativeSize = 2 * sizeof(int);
        Assert.Equal(NativeSize, Marshal.SizeOf<TestStruct>());
        IntPtr ptr = Marshal.AllocHGlobal(NativeSize);
        try
        {
            Marshal.WriteInt16(ptr, -12345);
            Marshal.WriteInt16(ptr, sizeof(short), 0x5678);
            Marshal.WriteInt32(ptr, sizeof(int), 0x12345678);

            Message message = new()
            {
                LParam = ptr
            };
            TestStruct lparam = Assert.IsType<TestStruct>(message.GetLParam(typeof(TestStruct)));
            Assert.Equal(-12345, lparam._field1);
            Assert.Equal(0x12345678, lparam._field2);
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    [Theory]
    [InlineData(null, typeof(ArgumentNullException))]
    [InlineData(typeof(ValueTuple<int>), typeof(ArgumentException))]
    public void Message_GetLParam_InvalidType_Throws(Type structureType, Type exceptionType)
    {
        // Use valid native storage so each exception is attributable to the supplied type.
        IntPtr ptr = Marshal.AllocHGlobal(sizeof(int));
        try
        {
            Marshal.WriteInt32(ptr, 0);
            Message message = new() { LParam = ptr };

            Assert.Throws(exceptionType, () => message.GetLParam(structureType));
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    [Fact]
    public void Message_GetLParam_ZeroAddress_ReturnsNull()
    {
        // A message with no native payload returns null for a valid structure type.
        Message message = default;

        Assert.Null(message.GetLParam(typeof(TestStruct)));
    }

    /// <summary>
    ///  A sequential native payload with padding between fields of different widths.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct TestStruct
    {
        public short _field1;
        public int _field2;
    }

    public static IEnumerable<TheoryDataRow<int, string, string>> ToString_TestData()
    {
        yield return new(0x1FFF, null, null);
        yield return new(0x2000, " (WM_REFLECT + WM_NULL)", null);
        yield return new(-1 | 0x2000, " (WM_REFLECT + ???)", null);

        yield return new((int)PInvokeCore.WM_NULL, " (WM_NULL)", null);
        yield return new((int)PInvokeCore.WM_CREATE, " (WM_CREATE)", null);
        yield return new((int)PInvokeCore.WM_DESTROY, " (WM_DESTROY)", null);
        yield return new((int)PInvokeCore.WM_MOVE, " (WM_MOVE)", null);
        yield return new((int)PInvokeCore.WM_SIZE, " (WM_SIZE)", null);
        yield return new((int)PInvokeCore.WM_ACTIVATE, " (WM_ACTIVATE)", null);
        yield return new((int)PInvokeCore.WM_SETFOCUS, " (WM_SETFOCUS)", null);
        yield return new((int)PInvokeCore.WM_KILLFOCUS, " (WM_KILLFOCUS)", null);
        yield return new((int)PInvokeCore.WM_ENABLE, " (WM_ENABLE)", null);
        yield return new((int)PInvokeCore.WM_SETREDRAW, " (WM_SETREDRAW)", null);
        yield return new((int)PInvokeCore.WM_SETTEXT, " (WM_SETTEXT)", null);
        yield return new((int)PInvokeCore.WM_GETTEXT, " (WM_GETTEXT)", null);
        yield return new((int)PInvokeCore.WM_GETTEXTLENGTH, " (WM_GETTEXTLENGTH)", null);
        yield return new((int)PInvokeCore.WM_PAINT, " (WM_PAINT)", null);
        yield return new((int)PInvokeCore.WM_CLOSE, " (WM_CLOSE)", null);
        yield return new((int)PInvokeCore.WM_QUERYENDSESSION, " (WM_QUERYENDSESSION)", null);
        yield return new((int)PInvokeCore.WM_QUIT, " (WM_QUIT)", null);
        yield return new((int)PInvokeCore.WM_QUERYOPEN, " (WM_QUERYOPEN)", null);
        yield return new((int)PInvokeCore.WM_ERASEBKGND, " (WM_ERASEBKGND)", null);
        yield return new((int)PInvokeCore.WM_SYSCOLORCHANGE, " (WM_SYSCOLORCHANGE)", null);
        yield return new((int)PInvokeCore.WM_ENDSESSION, " (WM_ENDSESSION)", null);
        yield return new((int)PInvokeCore.WM_SHOWWINDOW, " (WM_SHOWWINDOW)", null);
        yield return new((int)PInvokeCore.WM_WININICHANGE, " (WM_WININICHANGE)", null);
        yield return new((int)PInvokeCore.WM_DEVMODECHANGE, " (WM_DEVMODECHANGE)", null);
        yield return new((int)PInvokeCore.WM_ACTIVATEAPP, " (WM_ACTIVATEAPP)", null);
        yield return new((int)PInvokeCore.WM_FONTCHANGE, " (WM_FONTCHANGE)", null);
        yield return new((int)PInvokeCore.WM_TIMECHANGE, " (WM_TIMECHANGE)", null);
        yield return new((int)PInvokeCore.WM_CANCELMODE, " (WM_CANCELMODE)", null);
        yield return new((int)PInvokeCore.WM_SETCURSOR, " (WM_SETCURSOR)", null);
        yield return new((int)PInvokeCore.WM_MOUSEACTIVATE, " (WM_MOUSEACTIVATE)", null);
        yield return new((int)PInvokeCore.WM_CHILDACTIVATE, " (WM_CHILDACTIVATE)", null);
        yield return new((int)PInvokeCore.WM_QUEUESYNC, " (WM_QUEUESYNC)", null);
        yield return new((int)PInvokeCore.WM_GETMINMAXINFO, " (WM_GETMINMAXINFO)", null);
        yield return new((int)PInvokeCore.WM_PAINTICON, " (WM_PAINTICON)", null);
        yield return new((int)PInvokeCore.WM_ICONERASEBKGND, " (WM_ICONERASEBKGND)", null);
        yield return new((int)PInvokeCore.WM_NEXTDLGCTL, " (WM_NEXTDLGCTL)", null);
        yield return new((int)PInvokeCore.WM_SPOOLERSTATUS, " (WM_SPOOLERSTATUS)", null);
        yield return new((int)PInvokeCore.WM_DRAWITEM, " (WM_DRAWITEM)", null);
        yield return new((int)PInvokeCore.WM_MEASUREITEM, " (WM_MEASUREITEM)", null);
        yield return new((int)PInvokeCore.WM_DELETEITEM, " (WM_DELETEITEM)", null);
        yield return new((int)PInvokeCore.WM_VKEYTOITEM, " (WM_VKEYTOITEM)", null);
        yield return new((int)PInvokeCore.WM_CHARTOITEM, " (WM_CHARTOITEM)", null);
        yield return new((int)PInvokeCore.WM_SETFONT, " (WM_SETFONT)", null);
        yield return new((int)PInvokeCore.WM_GETFONT, " (WM_GETFONT)", null);
        yield return new((int)PInvokeCore.WM_SETHOTKEY, " (WM_SETHOTKEY)", null);
        yield return new((int)PInvokeCore.WM_GETHOTKEY, " (WM_GETHOTKEY)", null);
        yield return new((int)PInvokeCore.WM_QUERYDRAGICON, " (WM_QUERYDRAGICON)", null);
        yield return new((int)PInvokeCore.WM_COMPAREITEM, " (WM_COMPAREITEM)", null);
        yield return new((int)PInvokeCore.WM_GETOBJECT, " (WM_GETOBJECT)", null);
        yield return new((int)PInvokeCore.WM_COMPACTING, " (WM_COMPACTING)", null);
        yield return new((int)PInvokeCore.WM_COMMNOTIFY, " (WM_COMMNOTIFY)", null);
        yield return new((int)PInvokeCore.WM_WINDOWPOSCHANGING, " (WM_WINDOWPOSCHANGING)", null);
        yield return new((int)PInvokeCore.WM_WINDOWPOSCHANGED, " (WM_WINDOWPOSCHANGED)", null);
        yield return new((int)PInvokeCore.WM_POWER, " (WM_POWER)", null);
        yield return new((int)PInvokeCore.WM_COPYDATA, " (WM_COPYDATA)", null);
        yield return new((int)PInvokeCore.WM_CANCELJOURNAL, " (WM_CANCELJOURNAL)", null);
        yield return new((int)PInvokeCore.WM_NOTIFY, " (WM_NOTIFY)", null);
        yield return new((int)PInvokeCore.WM_INPUTLANGCHANGEREQUEST, " (WM_INPUTLANGCHANGEREQUEST)", null);
        yield return new((int)PInvokeCore.WM_INPUTLANGCHANGE, " (WM_INPUTLANGCHANGE)", null);
        yield return new((int)PInvokeCore.WM_TCARD, " (WM_TCARD)", null);
        yield return new((int)PInvokeCore.WM_HELP, " (WM_HELP)", null);
        yield return new((int)PInvokeCore.WM_USERCHANGED, " (WM_USERCHANGED)", null);
        yield return new((int)PInvokeCore.WM_NOTIFYFORMAT, " (WM_NOTIFYFORMAT)", null);
        yield return new((int)PInvokeCore.WM_CONTEXTMENU, " (WM_CONTEXTMENU)", null);
        yield return new((int)PInvokeCore.WM_STYLECHANGING, " (WM_STYLECHANGING)", null);
        yield return new((int)PInvokeCore.WM_STYLECHANGED, " (WM_STYLECHANGED)", null);
        yield return new((int)PInvokeCore.WM_DISPLAYCHANGE, " (WM_DISPLAYCHANGE)", null);
        yield return new((int)PInvokeCore.WM_GETICON, " (WM_GETICON)", null);
        yield return new((int)PInvokeCore.WM_SETICON, " (WM_SETICON)", null);
        yield return new((int)PInvokeCore.WM_NCCREATE, " (WM_NCCREATE)", null);
        yield return new((int)PInvokeCore.WM_NCDESTROY, " (WM_NCDESTROY)", null);
        yield return new((int)PInvokeCore.WM_NCCALCSIZE, " (WM_NCCALCSIZE)", null);
        yield return new((int)PInvokeCore.WM_NCHITTEST, " (WM_NCHITTEST)", null);
        yield return new((int)PInvokeCore.WM_NCPAINT, " (WM_NCPAINT)", null);
        yield return new((int)PInvokeCore.WM_NCACTIVATE, " (WM_NCACTIVATE)", null);
        yield return new((int)PInvokeCore.WM_GETDLGCODE, " (WM_GETDLGCODE)", null);
        yield return new((int)PInvokeCore.WM_NCMOUSEMOVE, " (WM_NCMOUSEMOVE)", null);
        yield return new((int)PInvokeCore.WM_NCLBUTTONDOWN, " (WM_NCLBUTTONDOWN)", null);
        yield return new((int)PInvokeCore.WM_NCLBUTTONUP, " (WM_NCLBUTTONUP)", null);
        yield return new((int)PInvokeCore.WM_NCLBUTTONDBLCLK, " (WM_NCLBUTTONDBLCLK)", null);
        yield return new((int)PInvokeCore.WM_NCRBUTTONDOWN, " (WM_NCRBUTTONDOWN)", null);
        yield return new((int)PInvokeCore.WM_NCRBUTTONUP, " (WM_NCRBUTTONUP)", null);
        yield return new((int)PInvokeCore.WM_NCRBUTTONDBLCLK, " (WM_NCRBUTTONDBLCLK)", null);
        yield return new((int)PInvokeCore.WM_NCMBUTTONDOWN, " (WM_NCMBUTTONDOWN)", null);
        yield return new((int)PInvokeCore.WM_NCMBUTTONUP, " (WM_NCMBUTTONUP)", null);
        yield return new((int)PInvokeCore.WM_NCMBUTTONDBLCLK, " (WM_NCMBUTTONDBLCLK)", null);
        yield return new((int)PInvokeCore.WM_KEYDOWN, " (WM_KEYDOWN)", null);
        yield return new((int)PInvokeCore.WM_KEYUP, " (WM_KEYUP)", null);
        yield return new((int)PInvokeCore.WM_CHAR, " (WM_CHAR)", null);
        yield return new((int)PInvokeCore.WM_DEADCHAR, " (WM_DEADCHAR)", null);
        yield return new((int)PInvokeCore.WM_SYSKEYDOWN, " (WM_SYSKEYDOWN)", null);
        yield return new((int)PInvokeCore.WM_SYSKEYUP, " (WM_SYSKEYUP)", null);
        yield return new((int)PInvokeCore.WM_SYSCHAR, " (WM_SYSCHAR)", null);
        yield return new((int)PInvokeCore.WM_SYSDEADCHAR, " (WM_SYSDEADCHAR)", null);
        yield return new((int)PInvokeCore.WM_KEYLAST, " (WM_KEYLAST)", null);
        yield return new((int)PInvokeCore.WM_IME_STARTCOMPOSITION, " (WM_IME_STARTCOMPOSITION)", null);
        yield return new((int)PInvokeCore.WM_IME_ENDCOMPOSITION, " (WM_IME_ENDCOMPOSITION)", null);
        yield return new((int)PInvokeCore.WM_IME_COMPOSITION, " (WM_IME_COMPOSITION)", null);
        yield return new((int)PInvokeCore.WM_INITDIALOG, " (WM_INITDIALOG)", null);
        yield return new((int)PInvokeCore.WM_COMMAND, " (WM_COMMAND)", null);
        yield return new((int)PInvokeCore.WM_SYSCOMMAND, " (WM_SYSCOMMAND)", null);
        yield return new((int)PInvokeCore.WM_TIMER, " (WM_TIMER)", null);
        yield return new((int)PInvokeCore.WM_HSCROLL, " (WM_HSCROLL)", null);
        yield return new((int)PInvokeCore.WM_VSCROLL, " (WM_VSCROLL)", null);
        yield return new((int)PInvokeCore.WM_INITMENU, " (WM_INITMENU)", null);
        yield return new((int)PInvokeCore.WM_INITMENUPOPUP, " (WM_INITMENUPOPUP)", null);
        yield return new((int)PInvokeCore.WM_MENUSELECT, " (WM_MENUSELECT)", null);
        yield return new((int)PInvokeCore.WM_MENUCHAR, " (WM_MENUCHAR)", null);
        yield return new((int)PInvokeCore.WM_ENTERIDLE, " (WM_ENTERIDLE)", null);
        yield return new((int)PInvokeCore.WM_CTLCOLORMSGBOX, " (WM_CTLCOLORMSGBOX)", null);
        yield return new((int)PInvokeCore.WM_CTLCOLOREDIT, " (WM_CTLCOLOREDIT)", null);
        yield return new((int)PInvokeCore.WM_CTLCOLORLISTBOX, " (WM_CTLCOLORLISTBOX)", null);
        yield return new((int)PInvokeCore.WM_CTLCOLORBTN, " (WM_CTLCOLORBTN)", null);
        yield return new((int)PInvokeCore.WM_CTLCOLORDLG, " (WM_CTLCOLORDLG)", null);
        yield return new((int)PInvokeCore.WM_CTLCOLORSCROLLBAR, " (WM_CTLCOLORSCROLLBAR)", null);
        yield return new((int)PInvokeCore.WM_CTLCOLORSTATIC, " (WM_CTLCOLORSTATIC)", null);
        yield return new((int)PInvokeCore.WM_MOUSEMOVE, " (WM_MOUSEMOVE)", null);
        yield return new((int)PInvokeCore.WM_LBUTTONDOWN, " (WM_LBUTTONDOWN)", null);
        yield return new((int)PInvokeCore.WM_LBUTTONUP, " (WM_LBUTTONUP)", null);
        yield return new((int)PInvokeCore.WM_LBUTTONDBLCLK, " (WM_LBUTTONDBLCLK)", null);
        yield return new((int)PInvokeCore.WM_RBUTTONDOWN, " (WM_RBUTTONDOWN)", null);
        yield return new((int)PInvokeCore.WM_RBUTTONUP, " (WM_RBUTTONUP)", null);
        yield return new((int)PInvokeCore.WM_RBUTTONDBLCLK, " (WM_RBUTTONDBLCLK)", null);
        yield return new((int)PInvokeCore.WM_MBUTTONDOWN, " (WM_MBUTTONDOWN)", null);
        yield return new((int)PInvokeCore.WM_MBUTTONUP, " (WM_MBUTTONUP)", null);
        yield return new((int)PInvokeCore.WM_MBUTTONDBLCLK, " (WM_MBUTTONDBLCLK)", null);
        yield return new((int)PInvokeCore.WM_MOUSEWHEEL, " (WM_MOUSEWHEEL)", null);
        yield return new((int)PInvokeCore.WM_PARENTNOTIFY, " (WM_PARENTNOTIFY)", " (WM_DESTROY)");
        yield return new((int)PInvokeCore.WM_ENTERMENULOOP, " (WM_ENTERMENULOOP)", null);
        yield return new((int)PInvokeCore.WM_EXITMENULOOP, " (WM_EXITMENULOOP)", null);
        yield return new((int)PInvokeCore.WM_NEXTMENU, " (WM_NEXTMENU)", null);
        yield return new((int)PInvokeCore.WM_SIZING, " (WM_SIZING)", null);
        yield return new((int)PInvokeCore.WM_CAPTURECHANGED, " (WM_CAPTURECHANGED)", null);
        yield return new((int)PInvokeCore.WM_MOVING, " (WM_MOVING)", null);
        yield return new((int)PInvokeCore.WM_POWERBROADCAST, " (WM_POWERBROADCAST)", null);
        yield return new((int)PInvokeCore.WM_DEVICECHANGE, " (WM_DEVICECHANGE)", null);
        yield return new((int)PInvokeCore.WM_IME_SETCONTEXT, " (WM_IME_SETCONTEXT)", null);
        yield return new((int)PInvokeCore.WM_IME_NOTIFY, " (WM_IME_NOTIFY)", null);
        yield return new((int)PInvokeCore.WM_IME_CONTROL, " (WM_IME_CONTROL)", null);
        yield return new((int)PInvokeCore.WM_IME_COMPOSITIONFULL, " (WM_IME_COMPOSITIONFULL)", null);
        yield return new((int)PInvokeCore.WM_IME_SELECT, " (WM_IME_SELECT)", null);
        yield return new((int)PInvokeCore.WM_IME_CHAR, " (WM_IME_CHAR)", null);
        yield return new((int)PInvokeCore.WM_IME_KEYDOWN, " (WM_IME_KEYDOWN)", null);
        yield return new((int)PInvokeCore.WM_IME_KEYUP, " (WM_IME_KEYUP)", null);
        yield return new((int)PInvokeCore.WM_MDICREATE, " (WM_MDICREATE)", null);
        yield return new((int)PInvokeCore.WM_MDIDESTROY, " (WM_MDIDESTROY)", null);
        yield return new((int)PInvokeCore.WM_MDIACTIVATE, " (WM_MDIACTIVATE)", null);
        yield return new((int)PInvokeCore.WM_MDIRESTORE, " (WM_MDIRESTORE)", null);
        yield return new((int)PInvokeCore.WM_MDINEXT, " (WM_MDINEXT)", null);
        yield return new((int)PInvokeCore.WM_MDIMAXIMIZE, " (WM_MDIMAXIMIZE)", null);
        yield return new((int)PInvokeCore.WM_MDITILE, " (WM_MDITILE)", null);
        yield return new((int)PInvokeCore.WM_MDICASCADE, " (WM_MDICASCADE)", null);
        yield return new((int)PInvokeCore.WM_MDIICONARRANGE, " (WM_MDIICONARRANGE)", null);
        yield return new((int)PInvokeCore.WM_MDIGETACTIVE, " (WM_MDIGETACTIVE)", null);
        yield return new((int)PInvokeCore.WM_MDISETMENU, " (WM_MDISETMENU)", null);
        yield return new((int)PInvokeCore.WM_ENTERSIZEMOVE, " (WM_ENTERSIZEMOVE)", null);
        yield return new((int)PInvokeCore.WM_EXITSIZEMOVE, " (WM_EXITSIZEMOVE)", null);
        yield return new((int)PInvokeCore.WM_DROPFILES, " (WM_DROPFILES)", null);
        yield return new((int)PInvokeCore.WM_MDIREFRESHMENU, " (WM_MDIREFRESHMENU)", null);
        yield return new((int)PInvokeCore.WM_MOUSEHOVER, " (WM_MOUSEHOVER)", null);
        yield return new((int)PInvokeCore.WM_MOUSELEAVE, " (WM_MOUSELEAVE)", null);
        yield return new((int)PInvokeCore.WM_CUT, " (WM_CUT)", null);
        yield return new((int)PInvokeCore.WM_COPY, " (WM_COPY)", null);
        yield return new((int)PInvokeCore.WM_PASTE, " (WM_PASTE)", null);
        yield return new((int)PInvokeCore.WM_CLEAR, " (WM_CLEAR)", null);
        yield return new((int)PInvokeCore.WM_UNDO, " (WM_UNDO)", null);
        yield return new((int)PInvokeCore.WM_RENDERFORMAT, " (WM_RENDERFORMAT)", null);
        yield return new((int)PInvokeCore.WM_RENDERALLFORMATS, " (WM_RENDERALLFORMATS)", null);
        yield return new((int)PInvokeCore.WM_DESTROYCLIPBOARD, " (WM_DESTROYCLIPBOARD)", null);
        yield return new((int)PInvokeCore.WM_DRAWCLIPBOARD, " (WM_DRAWCLIPBOARD)", null);
        yield return new((int)PInvokeCore.WM_PAINTCLIPBOARD, " (WM_PAINTCLIPBOARD)", null);
        yield return new((int)PInvokeCore.WM_VSCROLLCLIPBOARD, " (WM_VSCROLLCLIPBOARD)", null);
        yield return new((int)PInvokeCore.WM_SIZECLIPBOARD, " (WM_SIZECLIPBOARD)", null);
        yield return new((int)PInvokeCore.WM_ASKCBFORMATNAME, " (WM_ASKCBFORMATNAME)", null);
        yield return new((int)PInvokeCore.WM_CHANGECBCHAIN, " (WM_CHANGECBCHAIN)", null);
        yield return new((int)PInvokeCore.WM_HSCROLLCLIPBOARD, " (WM_HSCROLLCLIPBOARD)", null);
        yield return new((int)PInvokeCore.WM_QUERYNEWPALETTE, " (WM_QUERYNEWPALETTE)", null);
        yield return new((int)PInvokeCore.WM_PALETTEISCHANGING, " (WM_PALETTEISCHANGING)", null);
        yield return new((int)PInvokeCore.WM_PALETTECHANGED, " (WM_PALETTECHANGED)", null);
        yield return new((int)PInvokeCore.WM_HOTKEY, " (WM_HOTKEY)", null);
        yield return new((int)PInvokeCore.WM_PRINT, " (WM_PRINT)", null);
        yield return new((int)PInvokeCore.WM_PRINTCLIENT, " (WM_PRINTCLIENT)", null);
        yield return new((int)PInvokeCore.WM_HANDHELDFIRST, " (WM_HANDHELDFIRST)", null);
        yield return new((int)PInvokeCore.WM_HANDHELDLAST, " (WM_HANDHELDLAST)", null);
        yield return new((int)PInvokeCore.WM_AFXFIRST, " (WM_AFXFIRST)", null);
        yield return new((int)PInvokeCore.WM_AFXLAST, " (WM_AFXLAST)", null);
        yield return new((int)PInvokeCore.WM_PENWINFIRST, " (WM_PENWINFIRST)", null);
        yield return new((int)PInvokeCore.WM_PENWINLAST, " (WM_PENWINLAST)", null);
        yield return new((int)PInvokeCore.WM_APP, " (WM_APP)", null);
        yield return new((int)PInvokeCore.WM_USER, " (WM_USER)", null);
        yield return new((int)PInvokeCore.WM_CTLCOLOR, " (WM_CTLCOLOR)", null);

        // RichEdit messages
        yield return new((int)PInvokeCore.EM_GETLIMITTEXT, " (EM_GETLIMITTEXT)", null);
        yield return new((int)PInvokeCore.EM_POSFROMCHAR, " (EM_POSFROMCHAR)", null);
        yield return new((int)PInvokeCore.EM_CHARFROMPOS, " (EM_CHARFROMPOS)", null);
        yield return new((int)PInvokeCore.EM_SCROLLCARET, " (EM_SCROLLCARET)", null);
        yield return new((int)PInvokeCore.EM_CANPASTE, " (EM_CANPASTE)", null);
        yield return new((int)PInvokeCore.EM_DISPLAYBAND, " (EM_DISPLAYBAND)", null);
        yield return new((int)PInvokeCore.EM_EXGETSEL, " (EM_EXGETSEL)", null);
        yield return new((int)PInvokeCore.EM_EXLIMITTEXT, " (EM_EXLIMITTEXT)", null);
        yield return new((int)PInvokeCore.EM_EXLINEFROMCHAR, " (EM_EXLINEFROMCHAR)", null);
        yield return new((int)PInvokeCore.EM_EXSETSEL, " (EM_EXSETSEL)", null);
        yield return new((int)PInvokeCore.EM_FINDTEXT, " (EM_FINDTEXT)", null);
        yield return new((int)PInvokeCore.EM_FORMATRANGE, " (EM_FORMATRANGE)", null);
        yield return new((int)PInvokeCore.EM_GETCHARFORMAT, " (EM_GETCHARFORMAT)", null);
        yield return new((int)PInvokeCore.EM_GETEVENTMASK, " (EM_GETEVENTMASK)", null);
        yield return new((int)PInvokeCore.EM_GETOLEINTERFACE, " (EM_GETOLEINTERFACE)", null);
        yield return new((int)PInvokeCore.EM_GETPARAFORMAT, " (EM_GETPARAFORMAT)", null);
        yield return new((int)PInvokeCore.EM_GETSELTEXT, " (EM_GETSELTEXT)", null);
        yield return new((int)PInvokeCore.EM_HIDESELECTION, " (EM_HIDESELECTION)", null);
        yield return new((int)PInvokeCore.EM_PASTESPECIAL, " (EM_PASTESPECIAL)", null);
        yield return new((int)PInvokeCore.EM_REQUESTRESIZE, " (EM_REQUESTRESIZE)", null);
        yield return new((int)PInvokeCore.EM_SELECTIONTYPE, " (EM_SELECTIONTYPE)", null);
        yield return new((int)PInvokeCore.EM_SETBKGNDCOLOR, " (EM_SETBKGNDCOLOR)", null);
        yield return new((int)PInvokeCore.EM_SETCHARFORMAT, " (EM_SETCHARFORMAT)", null);
        yield return new((int)PInvokeCore.EM_SETEVENTMASK, " (EM_SETEVENTMASK)", null);
        yield return new((int)PInvokeCore.EM_SETOLECALLBACK, " (EM_SETOLECALLBACK)", null);
        yield return new((int)PInvokeCore.EM_SETPARAFORMAT, " (EM_SETPARAFORMAT)", null);
        yield return new((int)PInvokeCore.EM_SETTARGETDEVICE, " (EM_SETTARGETDEVICE)", null);
        yield return new((int)PInvokeCore.EM_STREAMIN, " (EM_STREAMIN)", null);
        yield return new((int)PInvokeCore.EM_STREAMOUT, " (EM_STREAMOUT)", null);
        yield return new((int)PInvokeCore.EM_GETTEXTRANGE, " (EM_GETTEXTRANGE)", null);
        yield return new((int)PInvokeCore.EM_FINDWORDBREAK, " (EM_FINDWORDBREAK)", null);
        yield return new((int)PInvokeCore.EM_SETOPTIONS, " (EM_SETOPTIONS)", null);
        yield return new((int)PInvokeCore.EM_GETOPTIONS, " (EM_GETOPTIONS)", null);
        yield return new((int)PInvokeCore.EM_FINDTEXTEX, " (EM_FINDTEXTEX)", null);
        yield return new((int)PInvokeCore.EM_GETWORDBREAKPROCEX, " (EM_GETWORDBREAKPROCEX)", null);
        yield return new((int)PInvokeCore.EM_SETWORDBREAKPROCEX, " (EM_SETWORDBREAKPROCEX)", null);

        // Richedit v2.0 messages
        yield return new((int)PInvokeCore.EM_SETUNDOLIMIT, " (EM_SETUNDOLIMIT)", null);
        yield return new((int)PInvokeCore.EM_REDO, " (EM_REDO)", null);
        yield return new((int)PInvokeCore.EM_CANREDO, " (EM_CANREDO)", null);
        yield return new((int)PInvokeCore.EM_GETUNDONAME, " (EM_GETUNDONAME)", null);
        yield return new((int)PInvokeCore.EM_GETREDONAME, " (EM_GETREDONAME)", null);
        yield return new((int)PInvokeCore.EM_STOPGROUPTYPING, " (EM_STOPGROUPTYPING)", null);
        yield return new((int)PInvokeCore.EM_SETTEXTMODE, " (EM_SETTEXTMODE)", null);
        yield return new((int)PInvokeCore.EM_GETTEXTMODE, " (EM_GETTEXTMODE)", null);
        yield return new((int)PInvokeCore.EM_AUTOURLDETECT, " (EM_AUTOURLDETECT)", null);
        yield return new((int)PInvokeCore.EM_GETAUTOURLDETECT, " (EM_GETAUTOURLDETECT)", null);
        yield return new((int)PInvokeCore.EM_SETPALETTE, " (EM_SETPALETTE)", null);
        yield return new((int)PInvokeCore.EM_GETTEXTEX, " (EM_GETTEXTEX)", null);
        yield return new((int)PInvokeCore.EM_GETTEXTLENGTHEX, " (EM_GETTEXTLENGTHEX)", null);

        // Asia specific messages
        yield return new((int)PInvokeCore.EM_SETPUNCTUATION, " (EM_SETPUNCTUATION)", null);
        yield return new((int)PInvokeCore.EM_GETPUNCTUATION, " (EM_GETPUNCTUATION)", null);
        yield return new((int)PInvokeCore.EM_SETWORDWRAPMODE, " (EM_SETWORDWRAPMODE)", null);
        yield return new((int)PInvokeCore.EM_GETWORDWRAPMODE, " (EM_GETWORDWRAPMODE)", null);
        yield return new((int)PInvokeCore.EM_SETIMECOLOR, " (EM_SETIMECOLOR)", null);
        yield return new((int)PInvokeCore.EM_GETIMECOLOR, " (EM_GETIMECOLOR)", null);
        yield return new((int)PInvokeCore.EM_SETIMEOPTIONS, " (EM_SETIMEOPTIONS)", null);
        yield return new((int)PInvokeCore.EM_GETIMEOPTIONS, " (EM_GETIMEOPTIONS)", null);
        yield return new((int)PInvokeCore.EM_CONVPOSITION, " (EM_CONVPOSITION)", null);
        yield return new((int)PInvokeCore.EM_SETLANGOPTIONS, " (EM_SETLANGOPTIONS)", null);
        yield return new((int)PInvokeCore.EM_GETLANGOPTIONS, " (EM_GETLANGOPTIONS)", null);
        yield return new((int)PInvokeCore.EM_GETIMECOMPMODE, " (EM_GETIMECOMPMODE)", null);
        yield return new((int)PInvokeCore.EM_FINDTEXTW, " (EM_FINDTEXTW)", null);
        yield return new((int)PInvokeCore.EM_FINDTEXTEXW, " (EM_FINDTEXTEXW)", null);

        // Rich Edit 3.0 Asia msgs
        yield return new((int)PInvokeCore.EM_RECONVERSION, " (EM_RECONVERSION)", null);
        yield return new((int)PInvokeCore.EM_SETIMEMODEBIAS, " (EM_SETIMEMODEBIAS)", null);
        yield return new((int)PInvokeCore.EM_GETIMEMODEBIAS, " (EM_GETIMEMODEBIAS)", null);

        // BiDi Specific messages
        yield return new((int)PInvokeCore.EM_SETBIDIOPTIONS, " (EM_SETBIDIOPTIONS)", null);
        yield return new((int)PInvokeCore.EM_GETBIDIOPTIONS, " (EM_GETBIDIOPTIONS)", null);
        yield return new((int)PInvokeCore.EM_SETTYPOGRAPHYOPTIONS, " (EM_SETTYPOGRAPHYOPTIONS)", null);
        yield return new((int)PInvokeCore.EM_GETTYPOGRAPHYOPTIONS, " (EM_GETTYPOGRAPHYOPTIONS)", null);

        // Extended Edit style specific messages
        yield return new((int)PInvokeCore.EM_SETEDITSTYLE, " (EM_SETEDITSTYLE)", null);
        yield return new((int)PInvokeCore.EM_GETEDITSTYLE, " (EM_GETEDITSTYLE)", null);
    }

    [Theory]
    [MemberData(nameof(ToString_TestData))]
    public void Message_ToString_Invoke_ReturnsExpected(int msg, string expected, string additionalMsg = null)
    {
        Message message = Message.Create(1, msg, 2, 3);
        message.Result = 4;
        Assert.Equal($"msg=0x{msg:x}{expected} hwnd=0x1 wparam=0x2 lparam=0x3{additionalMsg} result=0x4", message.ToString());
    }

    public static IEnumerable<TheoryDataRow<IntPtr, string, string>> ToString_ParentNotify_TestData()
    {
        string allBits = IntPtr.Size == 8 ? "ffffffffffffffff" : "ffffffff";

        yield return new(0, "0", " (WM_NULL)");
        yield return new(0x0005_0001, "50001", " (WM_CREATE)");
        yield return new(0x0201, "201", " (WM_LBUTTONDOWN)");
        yield return new(0x1FFF, "1fff", string.Empty);
        yield return new(0x2000, "2000", " (WM_REFLECT + WM_NULL)");
        yield return new(0x8000, "8000", " (WM_APP)");
        yield return new(-1, allBits, " (WM_REFLECT + ???)");
    }

    [Theory]
    [MemberData(nameof(ToString_ParentNotify_TestData))]
    public void Message_ToString_ParentNotify_DecodesLowWordOfWParam(IntPtr wparam, string expectedWParam, string expectedDescription)
    {
        // WM_PARENTNOTIFY names the child event carried in the low word of WParam; the high word is ignored and
        // a low word that is not a known message adds no description.
        Message message = Message.Create(1, (int)PInvokeCore.WM_PARENTNOTIFY, wparam, 3);
        message.Result = 4;
        Assert.Equal(
            $"msg=0x210 (WM_PARENTNOTIFY) hwnd=0x1 wparam=0x{expectedWParam} lparam=0x3{expectedDescription} result=0x4",
            message.ToString());
    }

    [Fact]
    public void Message_ToString_NegativeValues_FormatsAsHex()
    {
        // An unknown message id falls back to its hex value only, and negative fields format as two's-complement
        // hex: HWnd always uses 64 bits, while WParam, LParam and Result use the native pointer width.
        string allBits = IntPtr.Size == 8 ? "ffffffffffffffff" : "ffffffff";
        Message message = Message.Create(-1, 0x1FFF, -1, -1);
        message.Result = -1;
        Assert.Equal(
            $"msg=0x1fff hwnd=0xffffffffffffffff wparam=0x{allBits} lparam=0x{allBits} result=0x{allBits}",
            message.ToString());
    }
}
