// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Specialized;
using System.ComponentModel;
using System.Drawing;
using System.Private.Windows.Ole;
using System.Runtime.InteropServices;
using System.Text;

namespace System.Windows.Forms.Tests;

// These tests publish to the desktop clipboard and must not race other clipboard tests.
[Collection("Sequential")]
[UISettings(MaxAttempts = 3)] // Other processes can briefly change or lock the desktop clipboard.
public class ClipboardBuiltInFormatTests
{
    private const string PlainText = "plain text";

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

    // Scenario: each built-in setter replaces the previous clipboard contents and flushes only its own native formats
    // (plus formats Windows synthesizes from them), so other applications see the same kind, and every other built-in
    // kind reports missing data.
    [WinFormsTheory]
    [InlineData(DataFormatNames.Text)]
    [InlineData(DataFormatNames.UnicodeText)]
    [InlineData(DataFormatNames.Rtf)]
    [InlineData(DataFormatNames.Html)]
    [InlineData(DataFormatNames.Csv)]
    [InlineData(DataFormatNames.WaveAudio)]
    [InlineData(DataFormatNames.FileDrop)]
    [InlineData(DataFormatNames.Bitmap)]
    public void BuiltInSetter_PublishesNativeFormatsAndReportsOtherKindsMissing(string format)
    {
        using Bitmap bitmap = new(10, 10);

        try
        {
            // Seed another kind first so the absence checks prove the setter replaced the previous contents.
            if (format == DataFormatNames.Rtf)
            {
                Clipboard.SetText(GetText(DataFormatNames.Html), TextDataFormat.Html);
            }
            else
            {
                Clipboard.SetText(GetText(DataFormatNames.Rtf), TextDataFormat.Rtf);
            }

            Publish(format, bitmap);

            bool plainText = format is DataFormatNames.Text or DataFormatNames.UnicodeText;
            string[] expectedFormats = format switch
            {
                DataFormatNames.Text or DataFormatNames.UnicodeText
                    => [DataFormatNames.Text, DataFormatNames.UnicodeText, DataFormatNames.OemText],
                DataFormatNames.FileDrop
                    => [DataFormatNames.FileDrop, DataFormatNames.FileNameUnicode, DataFormatNames.FileNameAnsi],
                DataFormatNames.Bitmap => [DataFormatNames.Bitmap, DataFormatNames.Dib],
                _ => [format]
            };

            foreach (string builtInFormat in s_builtInFormats)
            {
                bool expected = expectedFormats.Contains(builtInFormat);
                IsClipboardFormatAvailable((uint)DataFormats.GetFormat(builtInFormat).Id)
                    .Should().Be(expected, $"the native clipboard should only advertise {builtInFormat} when it is published");
                Clipboard.ContainsData(builtInFormat).Should().Be(expected, builtInFormat);

                if (!expected)
                {
#pragma warning disable WFDEV005 // Type or member is obsolete
                    Clipboard.GetData(builtInFormat).Should().BeNull(builtInFormat);
#pragma warning restore WFDEV005
                }
            }

            foreach (TextDataFormat textFormat in Enum.GetValues<TextDataFormat>())
            {
                string textFormatName = ClipboardUtilities.ConvertToDataFormats(textFormat);
                bool expected = textFormatName == format || (plainText && textFormatName is DataFormatNames.Text or DataFormatNames.UnicodeText);
                Clipboard.ContainsText(textFormat).Should().Be(expected, textFormat.ToString());
                string text = Clipboard.GetText(textFormat);
                if (format == DataFormatNames.UnicodeText && textFormat == TextDataFormat.Text)
                {
                    // Windows synthesizes ANSI text with the locale code page, so non-ASCII characters are machine dependent.
                    text.Should().HaveLength(GetText(format).Length).And.StartWith("Gr");
                }
                else
                {
                    text.Should().Be(expected ? GetText(format) : string.Empty, textFormat.ToString());
                }
            }

            Clipboard.ContainsText().Should().Be(plainText);
            Clipboard.GetText().Should().Be(plainText ? GetText(format) : string.Empty);

            Clipboard.ContainsAudio().Should().Be(format == DataFormatNames.WaveAudio);
            if (format == DataFormatNames.WaveAudio)
            {
                Clipboard.GetAudioStream().Should().BeOfType<MemoryStream>().Which.ToArray().Should().Equal(s_audioBytes);
            }
            else
            {
                Clipboard.GetAudioStream().Should().BeNull();
            }

            Clipboard.ContainsFileDropList().Should().Be(format == DataFormatNames.FileDrop);
            Clipboard.GetFileDropList().Cast<string>().Should().Equal(format == DataFormatNames.FileDrop ? s_filePaths : []);

            Clipboard.ContainsImage().Should().Be(format == DataFormatNames.Bitmap);
            if (format == DataFormatNames.Bitmap)
            {
                using Image image = Clipboard.GetImage().Should().BeOfType<Bitmap>().Subject;
                image.Size.Should().Be(bitmap.Size);
            }
            else
            {
                Clipboard.GetImage().Should().BeNull();
            }
        }
        finally
        {
            Clipboard.Clear();
        }
    }

    // Scenario: other applications read built-in text, audio and file-drop data in the documented native encoding:
    // the active ANSI code page for Text and RTF, UTF-16 for Unicode text, UTF-8 for HTML, raw bytes for audio and
    // DROPFILES for files.
    [WinFormsTheory]
    [InlineData(DataFormatNames.Text)]
    [InlineData(DataFormatNames.UnicodeText)]
    [InlineData(DataFormatNames.Rtf)]
    [InlineData(DataFormatNames.Html)]
    [InlineData(DataFormatNames.WaveAudio)]
    [InlineData(DataFormatNames.FileDrop)]
    public void BuiltInSetter_WritesExpectedNativeData(string format)
    {
        using Bitmap bitmap = new(1, 1);

        try
        {
            // Non-ASCII ANSI text distinguishes the active code page from UTF-8 unless the machine code page is UTF-8.
            const string AnsiText = "Gr\u00fc\u00dfe";
            const string AnsiRtf = "{\\rtf1\\ansi Gr\u00fc\u00dfe}";
            switch (format)
            {
                case DataFormatNames.Text:
                    Clipboard.SetText(AnsiText, TextDataFormat.Text);
                    break;
                case DataFormatNames.Rtf:
                    Clipboard.SetText(AnsiRtf, TextDataFormat.Rtf);
                    break;
                default:
                    Publish(format, bitmap);
                    break;
            }

            byte[] expected = format switch
            {
                DataFormatNames.Text => [.. GetAnsiBytes(AnsiText), 0],
                DataFormatNames.UnicodeText => [.. Encoding.Unicode.GetBytes(GetText(format)), 0, 0],
                DataFormatNames.Rtf => [.. GetAnsiBytes(AnsiRtf), 0],
                DataFormatNames.Html => [.. Encoding.UTF8.GetBytes(GetText(format)), 0],
                DataFormatNames.WaveAudio => s_audioBytes,
                DataFormatNames.FileDrop => CreateDropFiles(s_filePaths),
                _ => throw new InvalidOperationException()
            };

            byte[] actual = ReadNativeClipboardData((uint)DataFormats.GetFormat(format).Id);

            // Global allocations can be rounded up, so only the written prefix is significant.
            actual.Length.Should().BeGreaterThanOrEqualTo(expected.Length);
            actual.AsSpan(0, expected.Length).ToArray().Should().Equal(expected);
        }
        finally
        {
            Clipboard.Clear();
        }
    }

    // Scenario: invalid arguments to the built-in setters, including empty text and out-of-range text formats,
    // are rejected before the clipboard is opened, so the previous clipboard contents remain published.
    [WinFormsTheory]
    [InlineData("SetTextNull", typeof(ArgumentNullException), "text")]
    [InlineData("SetTextEmpty", typeof(ArgumentNullException), "text")]
    [InlineData("SetTextEmptyHtml", typeof(ArgumentNullException), "text")]
    [InlineData("SetTextEmptyWithInvalidFormat", typeof(ArgumentNullException), "text")]
    [InlineData("SetTextFormatBelowRange", typeof(InvalidEnumArgumentException), "format")]
    [InlineData("SetTextFormatAboveRange", typeof(InvalidEnumArgumentException), "format")]
    [InlineData("SetAudioNullBytes", typeof(ArgumentNullException), "audioBytes")]
    [InlineData("SetAudioNullStream", typeof(ArgumentNullException), "audioStream")]
    [InlineData("SetImageNull", typeof(ArgumentNullException), "image")]
    [InlineData("SetFileDropListNull", typeof(ArgumentNullException), "filePaths")]
    [InlineData("SetFileDropListEmpty", typeof(ArgumentException), null)]
    [InlineData("SetFileDropListEmptyPath", typeof(ArgumentException), null)]
    [InlineData("SetFileDropListPathWithNullCharacter", typeof(ArgumentException), null)]
    public void BuiltInSetter_InvalidArgument_ThrowsWithoutReplacingClipboard(string call, Type exceptionType, string? paramName)
    {
        const string Sentinel = "sentinel";

        try
        {
            Clipboard.SetText(Sentinel);
            uint sequenceNumber = GetClipboardSequenceNumber();

            Action action = call switch
            {
                "SetTextNull" => () => Clipboard.SetText(null!, TextDataFormat.UnicodeText),
                "SetTextEmpty" => () => Clipboard.SetText(string.Empty),
                "SetTextEmptyHtml" => () => Clipboard.SetText(string.Empty, TextDataFormat.Html),
                "SetTextEmptyWithInvalidFormat" => () => Clipboard.SetText(string.Empty, (TextDataFormat)(-1)),
                "SetTextFormatBelowRange" => () => Clipboard.SetText("text", (TextDataFormat)(-1)),
                "SetTextFormatAboveRange" => () => Clipboard.SetText("text", TextDataFormat.CommaSeparatedValue + 1),
                "SetAudioNullBytes" => () => Clipboard.SetAudio((byte[])null!),
                "SetAudioNullStream" => () => Clipboard.SetAudio((Stream)null!),
                "SetImageNull" => () => Clipboard.SetImage(null!),
                "SetFileDropListNull" => () => Clipboard.SetFileDropList(null!),
                "SetFileDropListEmpty" => () => Clipboard.SetFileDropList([]),
                "SetFileDropListEmptyPath" => () => Clipboard.SetFileDropList([s_filePaths[0], string.Empty]),
                "SetFileDropListPathWithNullCharacter" => () => Clipboard.SetFileDropList([s_filePaths[0], "file\0name"]),
                _ => throw new InvalidOperationException()
            };

            ArgumentException exception = action.Should().Throw<ArgumentException>().Which;
            exception.Should().BeOfType(exceptionType);
            if (paramName is not null)
            {
                exception.ParamName.Should().Be(paramName);
            }

            GetClipboardSequenceNumber().Should().Be(sequenceNumber);
            Clipboard.GetText().Should().Be(Sentinel);
        }
        finally
        {
            Clipboard.Clear();
        }
    }

    private static string GetText(string format) => format switch
    {
        DataFormatNames.UnicodeText => "Gr\u00fc\u00dfe \u20ac",
        DataFormatNames.Text => PlainText,
        DataFormatNames.Rtf => @"{\rtf1\ansi plain text}",
        DataFormatNames.Html => "<p>Gr\u00fc\u00dfe \u20ac</p>",
        DataFormatNames.Csv => "a,b\r\n1,2",
        _ => throw new InvalidOperationException()
    };

    private static void Publish(string format, Bitmap bitmap)
    {
        switch (format)
        {
            case DataFormatNames.Text:
                Clipboard.SetText(PlainText, TextDataFormat.Text);
                break;
            case DataFormatNames.UnicodeText:
                // The default text format is Unicode, so non-ASCII text must round-trip unchanged.
                Clipboard.SetText(GetText(format));
                break;
            case DataFormatNames.Rtf:
                Clipboard.SetText(GetText(format), TextDataFormat.Rtf);
                break;
            case DataFormatNames.Html:
                Clipboard.SetText(GetText(format), TextDataFormat.Html);
                break;
            case DataFormatNames.Csv:
                Clipboard.SetText(GetText(format), TextDataFormat.CommaSeparatedValue);
                break;
            case DataFormatNames.WaveAudio:
                Clipboard.SetAudio(s_audioBytes);
                break;
            case DataFormatNames.FileDrop:
                StringCollection filePaths = [];
                filePaths.AddRange(s_filePaths);
                Clipboard.SetFileDropList(filePaths);
                break;
            case DataFormatNames.Bitmap:
                Clipboard.SetImage(bitmap);
                break;
            default:
                throw new InvalidOperationException();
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

    private static byte[] ReadNativeClipboardData(uint format)
    {
        // Another process can briefly hold the clipboard open; wait for it like other clipboard readers do.
        bool opened = false;
        for (int attempt = 0; attempt < 20 && !(opened = OpenClipboard(0)); attempt++)
        {
            Thread.Sleep(50);
        }

        opened.Should().BeTrue("the clipboard must be available for reading");

        try
        {
            nint handle = GetClipboardData(format);
            handle.Should().NotBe(0, $"format {format} should be rendered on the native clipboard");

            nint pointer = GlobalLock(handle);
            pointer.Should().NotBe(0);
            try
            {
                byte[] data = new byte[(int)GlobalSize(handle)];
                Marshal.Copy(pointer, data, 0, data.Length);
                return data;
            }
            finally
            {
                GlobalUnlock(handle);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenClipboard(nint hWndNewOwner);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    private static extern nint GetClipboardData(uint format);

    [DllImport("kernel32.dll")]
    private static extern nint GlobalLock(nint handle);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(nint handle);

    [DllImport("kernel32.dll")]
    private static extern nuint GlobalSize(nint handle);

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
