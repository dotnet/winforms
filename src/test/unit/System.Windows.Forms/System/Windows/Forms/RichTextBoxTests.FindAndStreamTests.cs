// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Text;
using Windows.Win32.UI.Controls.RichEdit;
using static Interop.Richedit;

namespace System.Windows.Forms.Tests;

public partial class RichTextBoxTests
{
    private const string FindRangeText = "Word word WORD swordfish word";

    public static IEnumerable<TheoryDataRow<string, int, int, RichTextBoxFinds, int>> Find_RangeAndOptions_TestData()
    {
        // Forward searches return the first match inside [start, end).
        yield return new("word", 0, -1, RichTextBoxFinds.None, 0);
        yield return new("word", 0, -1, RichTextBoxFinds.MatchCase, 5);
        yield return new("WORD", 0, -1, RichTextBoxFinds.MatchCase, 10);
        yield return new("word", 6, -1, RichTextBoxFinds.MatchCase, 16);
        yield return new("word", 6, -1, RichTextBoxFinds.MatchCase | RichTextBoxFinds.WholeWord, 25);
        yield return new("word", 11, 20, RichTextBoxFinds.None, 16);
        yield return new("word", 11, 20, RichTextBoxFinds.WholeWord, -1);
        yield return new("word", 1, 9, RichTextBoxFinds.None, 5);

        // A match that straddles the end of the range isn't found.
        yield return new("word", 1, 8, RichTextBoxFinds.None, -1);

        // Reverse searches return the last match inside [start, end).
        yield return new("word", 0, -1, RichTextBoxFinds.Reverse, 25);
        yield return new("word", 0, 24, RichTextBoxFinds.Reverse, 16);
        yield return new("word", 0, 24, RichTextBoxFinds.Reverse | RichTextBoxFinds.WholeWord, 10);
        yield return new("word", 0, 24, RichTextBoxFinds.Reverse | RichTextBoxFinds.WholeWord | RichTextBoxFinds.MatchCase, 5);
        yield return new("word", 0, 9, RichTextBoxFinds.Reverse | RichTextBoxFinds.MatchCase, 5);
        yield return new("word", 1, 8, RichTextBoxFinds.Reverse, -1);
    }

    // Scenario: a document containing several case and word-boundary variants of the same word is
    // searched with a restricted range and combinations of the reverse, whole-word and match-case
    // options. The result must be the first (or, in reverse, the last) match that satisfies every
    // option and lies completely inside the range.
    [WinFormsTheory]
    [MemberData(nameof(Find_RangeAndOptions_TestData))]
    public void RichTextBox_Find_StringRangeAndOptions_ReturnsExpected(string str, int start, int end, RichTextBoxFinds options, int expected)
    {
        using RichTextBox control = new()
        {
            Text = FindRangeText
        };

        control.Find(str, start, end, options | RichTextBoxFinds.NoHighlight).Should().Be(expected);
    }

    public static IEnumerable<TheoryDataRow<RichTextBoxFinds, int, int, int>> Find_Highlight_TestData()
    {
        yield return new(RichTextBoxFinds.None, 0, 0, 3);
        yield return new(RichTextBoxFinds.Reverse, 8, 8, 3);
        yield return new(RichTextBoxFinds.MatchCase | RichTextBoxFinds.WholeWord, 0, 0, 3);
        yield return new(RichTextBoxFinds.NoHighlight, 0, 5, 2);
        yield return new(RichTextBoxFinds.NoHighlight | RichTextBoxFinds.Reverse, 8, 5, 2);
    }

    // Scenario: a user searches for a word that appears twice. Unless NoHighlight is requested,
    // the found text becomes the selection; with NoHighlight the existing selection is preserved.
    [WinFormsTheory]
    [MemberData(nameof(Find_Highlight_TestData))]
    public void RichTextBox_Find_String_UpdatesSelectionUnlessNoHighlight(
        RichTextBoxFinds options,
        int expected,
        int expectedSelectionStart,
        int expectedSelectionLength)
    {
        using RichTextBox control = new()
        {
            Text = "one two one two"
        };
        control.Select(5, 2);

        control.Find("one", options).Should().Be(expected);
        control.SelectionStart.Should().Be(expectedSelectionStart);
        control.SelectionLength.Should().Be(expectedSelectionLength);
    }

    // Scenario: searching for text that doesn't exist, or searching by character set, reports the
    // result without disturbing the user's current selection.
    [WinFormsFact]
    public void RichTextBox_Find_NotFoundOrCharacterSet_PreservesSelection()
    {
        using RichTextBox control = new()
        {
            Text = "one two one two"
        };
        control.Select(5, 2);

        control.Find("three").Should().Be(-1);
        control.SelectionStart.Should().Be(5);
        control.SelectionLength.Should().Be(2);

        control.Find(['w']).Should().Be(5);
        control.SelectionStart.Should().Be(5);
        control.SelectionLength.Should().Be(2);
    }

    // Scenario: Arabic text may contain kashida (U+0640) justification characters that a search
    // ignores. When such a match is highlighted, the selection must include the kashida so the
    // whole visual word is selected, regardless of search direction or word matching.
    [WinFormsTheory]
    [InlineData("ab\u0640cd", RichTextBoxFinds.None, 0, "ab\u0640cd")]
    [InlineData("x ab\u0640cd y", RichTextBoxFinds.None, 2, "ab\u0640cd")]
    [InlineData("x a\u0640b\u0640\u0640cd y", RichTextBoxFinds.None, 2, "a\u0640b\u0640\u0640cd")]
    [InlineData("x a\u0640b\u0640\u0640cd y", RichTextBoxFinds.Reverse, 2, "a\u0640b\u0640\u0640cd")]
    [InlineData("x a\u0640b\u0640\u0640cd y", RichTextBoxFinds.WholeWord, 2, "a\u0640b\u0640\u0640cd")]
    [InlineData("x a\u0640b\u0640\u0640cd y", RichTextBoxFinds.MatchCase, 2, "a\u0640b\u0640\u0640cd")]
    public void RichTextBox_Find_StringWithKashida_SelectsKashida(string text, RichTextBoxFinds options, int expected, string expectedSelectedText)
    {
        using RichTextBox control = new()
        {
            Text = text
        };

        control.Find("abcd", options).Should().Be(expected);
        control.SelectionStart.Should().Be(expected);
        control.SelectedText.Should().Be(expectedSelectedText);
    }

    public static IEnumerable<TheoryDataRow<RichTextBoxStreamType, byte[]>> LoadFile_Path_TestData()
    {
        yield return new(RichTextBoxStreamType.RichText, Encoding.ASCII.GetBytes("{\\rtf1\\ansi Hello File}"));
        yield return new(RichTextBoxStreamType.PlainText, Encoding.ASCII.GetBytes("Hello File"));
        yield return new(RichTextBoxStreamType.UnicodePlainText, Encoding.Unicode.GetBytes("Hello File"));
    }

    // Scenario: a document is opened from disk with each loadable stream type. The content replaces
    // the existing text and the file is released so that it can be deleted immediately afterwards.
    [WinFormsTheory]
    [MemberData(nameof(LoadFile_Path_TestData))]
    public void RichTextBox_LoadFile_Path_LoadsContentAndReleasesFile(RichTextBoxStreamType fileType, byte[] content)
    {
        using TempFile file = TempFile.Create(content);
        using RichTextBox control = new()
        {
            Text = "Old"
        };

        control.LoadFile(file.Path, fileType);

        control.Text.Should().Be("Hello File");
        control.Modified.Should().BeTrue();
        File.Delete(file.Path);
        File.Exists(file.Path).Should().BeFalse();
    }

    // Scenario: the single-argument LoadFile overload treats the file as RTF, so an RTF file loads
    // and a plain text file is rejected as an invalid format without changing the current text.
    [WinFormsFact]
    public void RichTextBox_LoadFile_PathDefaultType_RequiresRtf()
    {
        using TempFile rtfFile = TempFile.Create(Encoding.ASCII.GetBytes("{\\rtf1\\ansi Rich}"));
        using TempFile textFile = TempFile.Create(Encoding.ASCII.GetBytes("Plain text"));
        using RichTextBox control = new();

        control.LoadFile(rtfFile.Path);
        control.Text.Should().Be("Rich");

        Action action = () => control.LoadFile(textFile.Path);
        action.Should().Throw<ArgumentException>();
        control.Text.Should().Be("Rich");
        File.Delete(textFile.Path);
        File.Exists(textFile.Path).Should().BeFalse();
    }

    // Scenario: loading from a path reports a missing file, a file locked by another writer, an
    // undefined stream type and a stream type that can only be saved.
    [WinFormsFact]
    public void RichTextBox_LoadFile_PathErrors_Throw()
    {
        using TempFile missingFile = TempFile.Create();
        using TempFile lockedFile = TempFile.Create(Encoding.ASCII.GetBytes("{\\rtf1 Locked}"));
        using RichTextBox control = new()
        {
            Text = "Original"
        };

        ((Action)(() => control.LoadFile(missingFile.Path))).Should().Throw<FileNotFoundException>();
        ((Action)(() => control.LoadFile(missingFile.Path, (RichTextBoxStreamType)(-1))))
            .Should().Throw<InvalidEnumArgumentException>().WithParameterName("fileType");
        ((Action)(() => control.LoadFile(lockedFile.Path, RichTextBoxStreamType.RichNoOleObjs)))
            .Should().Throw<ArgumentException>();

        using (new FileStream(lockedFile.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            ((Action)(() => control.LoadFile(lockedFile.Path))).Should().Throw<IOException>();
        }

        control.Text.Should().Be("Original");
    }

    // Scenario: saving to a path reports an undefined stream type without creating the file, and
    // reports an IO error when the destination is locked or its directory doesn't exist.
    [WinFormsFact]
    public void RichTextBox_SaveFile_PathErrors_Throw()
    {
        using TempFile file = TempFile.Create();
        using TempFile lockedFile = TempFile.Create(Encoding.ASCII.GetBytes("Locked"));
        using RichTextBox control = new()
        {
            Text = "Content"
        };

        ((Action)(() => control.SaveFile(file.Path, (RichTextBoxStreamType)(-1))))
            .Should().Throw<InvalidEnumArgumentException>().WithParameterName("fileType");
        File.Exists(file.Path).Should().BeFalse();

        string missingDirectoryPath = Path.Join(file.Path, "missing", "file.rtf");
        ((Action)(() => control.SaveFile(missingDirectoryPath))).Should().Throw<DirectoryNotFoundException>();

        using (new FileStream(lockedFile.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            ((Action)(() => control.SaveFile(lockedFile.Path))).Should().Throw<IOException>();
        }

        File.ReadAllText(lockedFile.Path).Should().Be("Locked");
    }

    // Scenario: plain text streams are read from their current position, so content that follows a
    // caller-defined header loads without the header. The caller's stream is left open.
    [WinFormsFact]
    public void RichTextBox_LoadFile_PlainTextStreamAtOffset_LoadsRemainingContent()
    {
        using RichTextBox control = new();
        using MemoryStream stream = new(Encoding.ASCII.GetBytes("HDR:Hello"));
        stream.Position = 4;

        control.LoadFile(stream, RichTextBoxStreamType.PlainText);

        control.Text.Should().Be("Hello");
        stream.CanRead.Should().BeTrue();
    }

    // Scenario: RTF content that follows a caller-defined header is loaded when the stream is
    // positioned at the start of the RTF, consistent with the plain text stream types.
    [WinFormsFact]
    public void RichTextBox_LoadFile_RichTextStreamAtOffset_LoadsRemainingContent()
    {
        using RichTextBox control = new();
        using MemoryStream stream = new(Encoding.ASCII.GetBytes("HDR:{\\rtf1\\ansi Hello}"));
        stream.Position = 4;

        control.LoadFile(stream, RichTextBoxStreamType.RichText);

        control.Text.Should().Be("Hello");
        stream.CanRead.Should().BeTrue();
    }

    // Scenario: an RTF stream whose header is shorter than the RTF signature, or whose signature is
    // misspelled, is rejected as an invalid format and the existing text is kept.
    [WinFormsTheory]
    [InlineData("{\\rt")]
    [InlineData("{\\RTF1 Hello}")]
    public void RichTextBox_LoadFile_RichTextInvalidSignature_ThrowsArgumentException(string content)
    {
        using RichTextBox control = new()
        {
            Text = "Original"
        };
        using MemoryStream stream = new(Encoding.ASCII.GetBytes(content));

        ((Action)(() => control.LoadFile(stream, RichTextBoxStreamType.RichText))).Should().Throw<ArgumentException>();
        control.Text.Should().Be("Original");
    }

    // Scenario: the source stream fails with an IO error while the control is reading it. The
    // failure is reported to the caller as an InvalidOperationException instead of being ignored.
    [WinFormsTheory]
    [InlineData(RichTextBoxStreamType.RichText)]
    [InlineData(RichTextBoxStreamType.PlainText)]
    [InlineData(RichTextBoxStreamType.UnicodePlainText)]
    public void RichTextBox_LoadFile_StreamReadIOException_ThrowsInvalidOperationException(RichTextBoxStreamType fileType)
    {
        using RichTextBox control = new();
        using FailingStream stream = new(Encoding.ASCII.GetBytes("{\\rtf1\\ansi Hello}"), failReadAfter: 5);

        // The control asserts in debug builds when the stream reports an IO error.
        using NoAssertContext noAssertContext = new();
        ((Action)(() => control.LoadFile(stream, fileType))).Should().Throw<InvalidOperationException>();
    }

    // Scenario: the destination stream fails with an IO error while the control is writing to it.
    // The failure is reported to the caller as an InvalidOperationException.
    [WinFormsTheory]
    [InlineData(RichTextBoxStreamType.RichText)]
    [InlineData(RichTextBoxStreamType.PlainText)]
    [InlineData(RichTextBoxStreamType.UnicodePlainText)]
    [InlineData(RichTextBoxStreamType.RichNoOleObjs)]
    [InlineData(RichTextBoxStreamType.TextTextOleObjs)]
    public void RichTextBox_SaveFile_StreamWriteIOException_ThrowsInvalidOperationException(RichTextBoxStreamType fileType)
    {
        using RichTextBox control = new()
        {
            Text = "Hello"
        };
        using FailingStream stream = new([], failReadAfter: int.MaxValue, failWrite: true);

        // The control asserts in debug builds when the stream reports an IO error.
        using NoAssertContext noAssertContext = new();
        ((Action)(() => control.SaveFile(stream, fileType))).Should().Throw<InvalidOperationException>();
        control.Text.Should().Be("Hello");
    }

    // Scenario: the zoom factor chosen before the control is shown is applied to the native control
    // when its handle is created, and survives handle recreation without changing the content.
    [WinFormsFact]
    public unsafe void RichTextBox_ZoomFactor_AppliedOnHandleCreateAndPreservedOnRecreate()
    {
        using RecreatableRichTextBox control = new()
        {
            Text = "Zoomed text",
            ZoomFactor = 2.5f
        };

        control.CreateControl();
        int numerator = 0;
        int denominator = 0;
        PInvokeCore.SendMessage(control, PInvokeCore.EM_GETZOOM, (WPARAM)(&numerator), ref denominator);
        (numerator / (float)denominator).Should().Be(2.5f);

        control.ZoomFactor = 1.5f;
        string rtf = control.Rtf;
        control.RecreateHandle();

        control.ZoomFactor.Should().Be(1.5f);
        control.Text.Should().Be("Zoomed text");
        control.Rtf.Should().Be(rtf);

        // Resetting to 1 clears the native zoom ratio.
        control.ZoomFactor = 1.0f;
        PInvokeCore.SendMessage(control, PInvokeCore.EM_GETZOOM, (WPARAM)(&numerator), ref denominator);
        numerator.Should().Be(0);
        denominator.Should().Be(0);
        control.ZoomFactor.Should().Be(1.0f);
    }

    // Scenario: with URL detection on, typed web addresses are formatted as links; turning detection
    // off (which recreates the handle) keeps the text but removes the link formatting, and turning
    // it back on restores it.
    [WinFormsFact]
    public void RichTextBox_DetectUrls_Toggle_UpdatesLinkFormattingAndKeepsText()
    {
        const string Text = "visit https://example.com now";
        using RichTextBox control = new()
        {
            Text = Text
        };
        control.CreateControl();

        IsLink(control, 6, 19).Should().Be(true);
        IsLink(control, 0, 5).Should().Be(false);

        control.DetectUrls = false;
        control.Text.Should().Be(Text);
        IsLink(control, 6, 19).Should().Be(false);

        control.DetectUrls = true;
        control.Text.Should().Be(Text);
        IsLink(control, 6, 19).Should().Be(true);
    }

    // Scenario: when the native control reports a mouse-down on a detected link, LinkClicked is
    // raised with the link text and range; cursor and other mouse notifications don't raise it.
    [WinFormsTheory]
    [InlineData(PInvokeCore.WM_LBUTTONDOWN, 1, 1)]
    [InlineData(PInvokeCore.WM_SETCURSOR, 1, 0)]
    [InlineData(PInvokeCore.WM_MOUSEMOVE, 0, 0)]
    public unsafe void RichTextBox_WndProc_ReflectNotifyLink_RaisesLinkClicked(uint message, int expectedResult, int expectedCallCount)
    {
        using SubRichTextBox control = new()
        {
            Text = "visit https://example.com now"
        };
        control.CreateControl();

        int callCount = 0;
        control.LinkClicked += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            e.LinkText.Should().Be("https://example.com");
            e.LinkStart.Should().Be(6);
            e.LinkLength.Should().Be(19);
            callCount++;
        };

        ENLINK enlink = new()
        {
            nmhdr = new NMHDR { hwndFrom = (HWND)control.Handle, code = PInvoke.EN_LINK },
            msg = (int)message,
            charrange = new CHARRANGE { cpMin = 6, cpMax = 25 }
        };
        Message m = new()
        {
            Msg = (int)MessageId.WM_REFLECT_NOTIFY,
            HWnd = control.Handle,
            LParam = (IntPtr)(&enlink),
            Result = 250
        };

        control.WndProc(ref m);

        m.Result.Should().Be(expectedResult);
        callCount.Should().Be(expectedCallCount);
    }

    // Returns null when the range mixes linked and unlinked characters.
    private static unsafe bool? IsLink(RichTextBox control, int start, int length)
    {
        control.Select(start, length);
        CHARFORMAT2W format = new()
        {
            cbSize = (uint)sizeof(CHARFORMAT2W),
            dwMask = CFM_MASK.CFM_LINK
        };
        PInvokeCore.SendMessage(control, PInvokeCore.EM_GETCHARFORMAT, (WPARAM)PInvoke.SCF_SELECTION, ref format);
        return (format.dwMask & CFM_MASK.CFM_LINK) == 0 ? null : (format.dwEffects & CFE_EFFECTS.CFE_LINK) != 0;
    }

    private sealed class RecreatableRichTextBox : RichTextBox
    {
        public new void RecreateHandle() => base.RecreateHandle();
    }

    private sealed class FailingStream : MemoryStream
    {
        private readonly int _failReadAfter;
        private readonly bool _failWrite;

        public FailingStream(byte[] content, int failReadAfter, bool failWrite = false)
        {
            Write(content);
            Position = 0;
            _failReadAfter = failReadAfter;
            _failWrite = failWrite;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (Position >= _failReadAfter)
            {
                throw new IOException("Simulated read failure.");
            }

            return base.Read(buffer, offset, (int)Math.Min(count, _failReadAfter - Position));
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_failWrite)
            {
                throw new IOException("Simulated write failure.");
            }

            base.Write(buffer, offset, count);
        }
    }
}
