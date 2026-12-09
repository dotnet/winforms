// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Specialized;
using System.Drawing;
using System.Private.Windows.Ole;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Com = Windows.Win32.System.Com;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies what native OLE consumers see from the data objects that the built-in <see cref="Clipboard"/> setters
///  publish: the advertised native formats and the native encoding of text, audio, file-drop and image data. The
///  data objects are inspected directly through their COM interface, so the system clipboard is never used.
/// </summary>
public class DataObjectBuiltInFormatNativeTests
{
    private static readonly string[] s_builtInFormats =
    [
        DataFormatNames.Text,
        DataFormatNames.UnicodeText,
        DataFormatNames.OemText,
        DataFormatNames.Rtf,
        DataFormatNames.Html,
        DataFormatNames.Csv,
        DataFormatNames.WaveAudio,
        DataFormatNames.FileDrop,
        DataFormatNames.FileNameUnicode,
        DataFormatNames.FileNameAnsi,
        DataFormatNames.Bitmap,
        DataFormatNames.Dib
    ];

    private static readonly byte[] s_audioBytes = [1, 2, 3, 4, 5];

    private static readonly string[] s_filePaths = [@"C:\Clipboard\first.txt", @"C:\Clipboard\second.txt"];

    // Scenario: a data object built the way each built-in Clipboard setter builds it advertises only that kind's
    // native formats (with the medium native readers must request), and every other built-in kind reports missing data.
    [StaTheory]
    [InlineData(DataFormatNames.Text)]
    [InlineData(DataFormatNames.UnicodeText)]
    [InlineData(DataFormatNames.Rtf)]
    [InlineData(DataFormatNames.Html)]
    [InlineData(DataFormatNames.Csv)]
    [InlineData(DataFormatNames.WaveAudio)]
    [InlineData(DataFormatNames.FileDrop)]
    [InlineData(DataFormatNames.Bitmap)]
    public unsafe void BuiltInSetterDataObject_AdvertisesOnlyItsNativeFormats(string format)
    {
        using Bitmap bitmap = new(10, 10);
        DataObject dataObject = CreateBuiltInSetterDataObject(format, bitmap);
        using var native = ComHelpers.GetComScope<Com.IDataObject>(dataObject);

        Dictionary<string, TYMED> expectedFormats = format switch
        {
            DataFormatNames.Text or DataFormatNames.UnicodeText => new()
            {
                [DataFormatNames.Text] = TYMED.TYMED_HGLOBAL,
                [DataFormatNames.UnicodeText] = TYMED.TYMED_HGLOBAL,
                [DataFormatNames.String] = TYMED.TYMED_HGLOBAL
            },
            DataFormatNames.FileDrop => new()
            {
                [DataFormatNames.FileDrop] = TYMED.TYMED_HGLOBAL,
                [DataFormatNames.FileNameUnicode] = TYMED.TYMED_HGLOBAL,
                [DataFormatNames.FileNameAnsi] = TYMED.TYMED_HGLOBAL
            },
            DataFormatNames.Bitmap => new()
            {
                [DataFormatNames.Bitmap] = TYMED.TYMED_GDI,
                [DataFormatNames.BinaryFormatBitmap] = TYMED.TYMED_HGLOBAL
            },
            _ => new() { [format] = TYMED.TYMED_HGLOBAL }
        };

        // The complete enumeration, including managed alias formats, is what native readers can discover.
        EnumerateNativeFormats(native).Should().BeEquivalentTo(expectedFormats);

        foreach (string builtInFormat in s_builtInFormats)
        {
            bool expected = expectedFormats.TryGetValue(builtInFormat, out TYMED tymed);
            if (!expected)
            {
                tymed = builtInFormat == DataFormatNames.Bitmap ? TYMED.TYMED_GDI : TYMED.TYMED_HGLOBAL;
            }

            Com.FORMATETC formatEtc = CreateNativeFormat((ushort)DataFormats.GetFormat(builtInFormat).Id, tymed);
            native.Value->QueryGetData(&formatEtc).Should().Be(expected ? HRESULT.S_OK : HRESULT.DV_E_FORMATETC, builtInFormat);
        }

        // In process, the typed text accessors do not convert between text kinds; only native readers are offered
        // the converted ANSI/Unicode text formats advertised above. DataObject has always read TextDataFormat.Text
        // from the Unicode text format, so ANSI-only data is not visible through any typed text accessor.
        foreach (TextDataFormat textFormat in Enum.GetValues<TextDataFormat>())
        {
            string accessorFormat = textFormat switch
            {
                TextDataFormat.Rtf => DataFormatNames.Rtf,
                TextDataFormat.Html => DataFormatNames.Html,
                TextDataFormat.CommaSeparatedValue => DataFormatNames.Csv,
                _ => DataFormatNames.UnicodeText
            };

            bool expected = accessorFormat == format;
            dataObject.ContainsText(textFormat).Should().Be(expected, textFormat.ToString());
            dataObject.GetText(textFormat).Should().Be(expected ? GetText(format) : string.Empty, textFormat.ToString());
        }

        dataObject.ContainsAudio().Should().Be(format == DataFormatNames.WaveAudio);
        if (format == DataFormatNames.WaveAudio)
        {
            dataObject.GetAudioStream().Should().BeOfType<MemoryStream>().Which.ToArray().Should().Equal(s_audioBytes);
        }
        else
        {
            dataObject.GetAudioStream().Should().BeNull();
        }

        dataObject.ContainsFileDropList().Should().Be(format == DataFormatNames.FileDrop);
        dataObject.GetFileDropList().Cast<string>().Should().Equal(format == DataFormatNames.FileDrop ? s_filePaths : []);

        dataObject.ContainsImage().Should().Be(format == DataFormatNames.Bitmap);
        if (format == DataFormatNames.Bitmap)
        {
            dataObject.GetImage().Should().BeSameAs(bitmap);
        }
        else
        {
            dataObject.GetImage().Should().BeNull();
        }
    }

    // Scenario: native readers receive built-in text, audio and file-drop data in the documented native encoding:
    // the active ANSI code page for Text and RTF, UTF-16 for Unicode text, UTF-8 for HTML, raw bytes for audio,
    // DROPFILES for file drops and the first path for the legacy single-file-name formats.
    [StaTheory]
    [InlineData(DataFormatNames.Text, DataFormatNames.Text)]
    [InlineData(DataFormatNames.Text, DataFormatNames.UnicodeText)]
    [InlineData(DataFormatNames.UnicodeText, DataFormatNames.UnicodeText)]
    [InlineData(DataFormatNames.UnicodeText, DataFormatNames.Text)]
    [InlineData(DataFormatNames.Rtf, DataFormatNames.Rtf)]
    [InlineData(DataFormatNames.Html, DataFormatNames.Html)]
    [InlineData(DataFormatNames.WaveAudio, DataFormatNames.WaveAudio)]
    [InlineData(DataFormatNames.FileDrop, DataFormatNames.FileDrop)]
    [InlineData(DataFormatNames.FileDrop, DataFormatNames.FileNameUnicode)]
    [InlineData(DataFormatNames.FileDrop, DataFormatNames.FileNameAnsi)]
    public unsafe void BuiltInSetterDataObject_RendersExpectedNativeData(string setFormat, string requestedFormat)
    {
        using Bitmap bitmap = new(1, 1);
        DataObject dataObject = CreateBuiltInSetterDataObject(setFormat, bitmap);
        using var native = ComHelpers.GetComScope<Com.IDataObject>(dataObject);

        byte[] expected = requestedFormat switch
        {
            DataFormatNames.Text or DataFormatNames.Rtf => [.. GetAnsiBytes(GetText(setFormat)), 0],
            DataFormatNames.UnicodeText => [.. Encoding.Unicode.GetBytes(GetText(setFormat)), 0, 0],
            DataFormatNames.Html => [.. Encoding.UTF8.GetBytes(GetText(setFormat)), 0],
            DataFormatNames.WaveAudio => s_audioBytes,
            DataFormatNames.FileDrop => CreateDropFiles(s_filePaths),
            DataFormatNames.FileNameUnicode => [.. Encoding.Unicode.GetBytes(s_filePaths[0]), 0, 0],
            DataFormatNames.FileNameAnsi => [.. GetAnsiBytes(s_filePaths[0]), 0],
            _ => throw new InvalidOperationException()
        };

        Com.FORMATETC formatEtc = CreateNativeFormat((ushort)DataFormats.GetFormat(requestedFormat).Id, TYMED.TYMED_HGLOBAL);
        Com.STGMEDIUM medium = default;
        native.Value->GetData(&formatEtc, &medium).Should().Be(HRESULT.S_OK);

        try
        {
            ((TYMED)medium.tymed).Should().Be(TYMED.TYMED_HGLOBAL);
            medium.hGlobal.IsNull.Should().BeFalse();

            void* locked = PInvokeCore.GlobalLock(medium.hGlobal);
            ((nint)locked).Should().NotBe(0);
            try
            {
                // Global allocations can be rounded up, so only the written prefix is significant.
                int size = (int)PInvokeCore.GlobalSize(medium.hGlobal);
                size.Should().BeGreaterThanOrEqualTo(expected.Length);
                new ReadOnlySpan<byte>(locked, expected.Length).ToArray().Should().Equal(expected);
            }
            finally
            {
                PInvokeCore.GlobalUnlock(medium.hGlobal);
            }
        }
        finally
        {
            PInvokeCore.ReleaseStgMedium(ref medium);
        }
    }

    // Scenario: native readers receive a built-in image as a caller-owned GDI bitmap handle with the original
    // size and pixels.
    [StaFact]
    public unsafe void BuiltInSetterDataObject_RendersImageAsGdiBitmap()
    {
        using Bitmap bitmap = new(7, 5);
        bitmap.SetPixel(0, 0, Color.Red);
        bitmap.SetPixel(3, 2, Color.Lime);
        bitmap.SetPixel(6, 4, Color.Blue);
        DataObject dataObject = CreateBuiltInSetterDataObject(DataFormatNames.Bitmap, bitmap);
        using var native = ComHelpers.GetComScope<Com.IDataObject>(dataObject);

        Com.FORMATETC formatEtc = CreateNativeFormat((ushort)DataFormats.GetFormat(DataFormatNames.Bitmap).Id, TYMED.TYMED_GDI);
        Com.STGMEDIUM medium = default;
        native.Value->GetData(&formatEtc, &medium).Should().Be(HRESULT.S_OK);

        try
        {
            ((TYMED)medium.tymed).Should().Be(TYMED.TYMED_GDI);
            medium.u.hBitmap.IsNull.Should().BeFalse();
            using Bitmap rendered = Image.FromHbitmap((nint)medium.u.hBitmap);
            rendered.Size.Should().Be(bitmap.Size);
            rendered.GetPixel(0, 0).ToArgb().Should().Be(Color.Red.ToArgb());
            rendered.GetPixel(3, 2).ToArgb().Should().Be(Color.Lime.ToArgb());
            rendered.GetPixel(6, 4).ToArgb().Should().Be(Color.Blue.ToArgb());
        }
        finally
        {
            PInvokeCore.ReleaseStgMedium(ref medium);
        }
    }

    private static DataObject CreateBuiltInSetterDataObject(string format, Bitmap bitmap)
    {
        // Mirrors the data objects that Clipboard.SetText, SetAudio, SetFileDropList and SetImage publish.
        switch (format)
        {
            case DataFormatNames.Text:
            case DataFormatNames.UnicodeText:
            case DataFormatNames.Rtf:
            case DataFormatNames.Html:
            case DataFormatNames.Csv:
                return new DataObject(format, GetText(format));
            case DataFormatNames.WaveAudio:
                return new DataObject(DataFormatNames.WaveAudio, new MemoryStream(s_audioBytes));
            case DataFormatNames.FileDrop:
                StringCollection filePaths = [];
                filePaths.AddRange(s_filePaths);
                DataObject dataObject = new();
                ((IComVisibleDataObject)dataObject).SetFileDropList(filePaths);
                return dataObject;
            case DataFormatNames.Bitmap:
                return new DataObject(DataFormatNames.Bitmap, autoConvert: true, bitmap);
            default:
                throw new InvalidOperationException();
        }
    }

    private static string GetText(string format) => format switch
    {
        // Non-ASCII ANSI text distinguishes the active code page from UTF-8 unless the machine code page is UTF-8.
        DataFormatNames.Text => "Gr\u00fc\u00dfe",
        DataFormatNames.UnicodeText => "Gr\u00fc\u00dfe \u20ac",
        DataFormatNames.Rtf => "{\\rtf1\\ansi Gr\u00fc\u00dfe}",
        DataFormatNames.Html => "<p>Gr\u00fc\u00dfe \u20ac</p>",
        DataFormatNames.Csv => "a,b\r\n1,2",
        _ => throw new InvalidOperationException()
    };

    private static Com.FORMATETC CreateNativeFormat(ushort format, TYMED tymed) => new()
    {
        cfFormat = format,
        dwAspect = (uint)DVASPECT.DVASPECT_CONTENT,
        lindex = -1,
        tymed = (uint)tymed
    };

    private static unsafe Dictionary<string, TYMED> EnumerateNativeFormats(Com.IDataObject* native)
    {
        Com.IEnumFORMATETC* enumerator = null;
        native->EnumFormatEtc((uint)DATADIR.DATADIR_GET, &enumerator).Should().Be(HRESULT.S_OK);
        ((nint)enumerator).Should().NotBe(0);

        try
        {
            Dictionary<string, TYMED> formats = [];
            Com.FORMATETC format;
            uint fetched;
            HRESULT result;
            while ((result = enumerator->Next(1, &format, &fetched)) == HRESULT.S_OK)
            {
                fetched.Should().Be(1u);
                formats.Add(DataFormats.GetFormat(format.cfFormat).Name, (TYMED)format.tymed);
            }

            result.Should().Be(HRESULT.S_FALSE);
            fetched.Should().Be(0u);

            return formats;
        }
        finally
        {
            enumerator->Release();
        }
    }

    private static byte[] CreateDropFiles(string[] files)
    {
        // DROPFILES { DWORD pFiles; POINT pt; BOOL fNC; BOOL fWide; } followed by double-null-terminated UTF-16 paths.
        const int DropFilesSize = 20;
        List<byte> bytes = [.. BitConverter.GetBytes(DropFilesSize), .. new byte[12], .. BitConverter.GetBytes(1)];
        foreach (string file in files)
        {
            bytes.AddRange(Encoding.Unicode.GetBytes(file));
            bytes.AddRange([0, 0]);
        }

        bytes.AddRange([0, 0]);
        return [.. bytes];
    }

    private static unsafe byte[] GetAnsiBytes(string text)
    {
        const uint CP_ACP = 0;
        fixed (char* chars = text)
        {
            int length = WideCharToMultiByte(CP_ACP, 0, chars, text.Length, null, 0, 0, 0);
            length.Should().BePositive();
            byte[] bytes = new byte[length];
            fixed (byte* buffer = bytes)
            {
                WideCharToMultiByte(CP_ACP, 0, chars, text.Length, buffer, length, 0, 0).Should().Be(length);
            }

            return bytes;
        }
    }

    [DllImport("kernel32.dll")]
    private static extern unsafe int WideCharToMultiByte(
        uint codePage,
        uint flags,
        char* wideChars,
        int wideCharCount,
        byte* multiBytes,
        int multiByteCount,
        nint defaultChar,
        nint usedDefaultChar);
}
