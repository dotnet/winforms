// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Text;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.System.Ole;
using Windows.Win32.System.SystemServices;
using Windows.Win32.UI.Controls.RichEdit;
using Com = Windows.Win32.System.Com;

namespace System.Windows.Forms.Tests;

public partial class RichTextBoxTests
{
    // These tests drive a real native rich edit control so that formatting is applied to, and read back from,
    // partial and mixed selections rather than to an empty control or through mocked native responses.
    public class SelectionFormattingTests
    {
        private const string TwoWords = "Hello World";
        private const string ThreeParagraphs = "First\nSecond\nThird";
        private const int SecondParagraphStart = 6;
        private const int ThirdParagraphStart = 13;

        // A well-formed embedded object whose object data isn't valid hexadecimal.
        private const string BadObjectDataRtf = "{\\rtf1 A{\\object\\objemb{\\*\\objdata ZZZZ}}B}";

        // Applying a font to the first word changes only that word, and a selection spanning both
        // differently-named fonts reports no single font.
        [WinFormsFact]
        public void RichTextBox_SelectionFont_SetOnPartialSelection_AppliesOnlyToSelection()
        {
            using RichTextBox control = new() { Text = TwoWords };
            control.Select(5, 6);
            using Font original = control.SelectionFont!;

            using Font font = new("Times New Roman", 14f, FontStyle.Bold | FontStyle.Italic);
            control.Select(0, 5);
            control.SelectionFont = font;

            control.Select(0, 5);
            using (Font selected = control.SelectionFont!)
            {
                selected.Name.Should().Be("Times New Roman");
                selected.SizeInPoints.Should().Be(14f);
                selected.Style.Should().Be(FontStyle.Bold | FontStyle.Italic);
            }

            // The space and the second word are both outside the formatted range.
            control.Select(5, 6);
            using (Font unselected = control.SelectionFont!)
            {
                unselected.Name.Should().Be(original.Name);
                unselected.SizeInPoints.Should().Be(original.SizeInPoints);
                unselected.Style.Should().Be(FontStyle.Regular);
            }

            control.Select(0, TwoWords.Length);
            control.SelectionFont.Should().BeNull();
            control.Text.Should().Be(TwoWords);
        }

        // When the face and size match but only one word is bold, the shared face is still reported and
        // the style that is not common to the whole selection is not.
        [WinFormsFact]
        public void RichTextBox_SelectionFont_GetMixedStyleSameFace_ReturnsCommonAttributesOnly()
        {
            using RichTextBox control = new() { Text = TwoWords };
            using Font regular = new("Times New Roman", 12f, FontStyle.Underline);
            using Font bold = new("Times New Roman", 12f, FontStyle.Bold | FontStyle.Underline);
            control.SelectAll();
            control.SelectionFont = regular;
            control.Select(0, 5);
            control.SelectionFont = bold;

            control.Select(0, 5);
            using (Font first = control.SelectionFont!)
            {
                first.Style.Should().Be(FontStyle.Bold | FontStyle.Underline);
            }

            control.Select(6, 5);
            using (Font second = control.SelectionFont!)
            {
                second.Style.Should().Be(FontStyle.Underline);
            }

            control.Select(0, TwoWords.Length);
            using Font? mixed = control.SelectionFont;

            mixed.Should().NotBeNull();
            mixed!.Name.Should().Be("Times New Roman");
            mixed.SizeInPoints.Should().Be(12f);
            mixed.Style.Should().Be(FontStyle.Underline);
        }

        // Text color applied to one word leaves the space and the other word with their previous color, and a
        // selection covering both colors reports Color.Empty as documented.
        [WinFormsFact]
        public void RichTextBox_SelectionColor_SetOnPartialSelection_AppliesOnlyToSelection()
        {
            using RichTextBox control = new() { Text = TwoWords };
            control.SelectAll();
            control.SelectionColor = Color.Blue;

            control.Select(0, 5);
            control.SelectionColor = Color.Red;

            control.Select(0, 5);
            control.SelectionColor.ToArgb().Should().Be(Color.Red.ToArgb());
            control.Select(5, 6);
            control.SelectionColor.ToArgb().Should().Be(Color.Blue.ToArgb());
            control.Select(0, TwoWords.Length);
            control.SelectionColor.Should().Be(Color.Empty);
        }

        // Background color applied to one word leaves the space and the other word with their previous
        // background, and a selection covering both backgrounds reports Color.Empty.
        [WinFormsFact]
        public void RichTextBox_SelectionBackColor_SetOnPartialSelection_AppliesOnlyToSelection()
        {
            using RichTextBox control = new() { Text = TwoWords };
            control.SelectAll();
            control.SelectionBackColor = Color.Blue;

            control.Select(0, 5);
            control.SelectionBackColor = Color.Yellow;

            control.Select(0, 5);
            control.SelectionBackColor.ToArgb().Should().Be(Color.Yellow.ToArgb());
            control.Select(5, 6);
            control.SelectionBackColor.ToArgb().Should().Be(Color.Blue.ToArgb());
            control.Select(0, TwoWords.Length);
            control.SelectionBackColor.Should().Be(Color.Empty);
        }

        // Superscript offset applied to one word does not move the space or the other word off the baseline.
        [WinFormsFact]
        public void RichTextBox_SelectionCharOffset_SetOnPartialSelection_AppliesOnlyToSelection()
        {
            using RichTextBox control = new() { Text = TwoWords };
            control.Select(0, 5);
            control.SelectionCharOffset = 10;

            control.Select(0, 5);
            control.SelectionCharOffset.Should().BeGreaterThan(0);
            control.Select(5, 6);
            control.SelectionCharOffset.Should().Be(0);
        }

        // Paragraph alignment applied to a selection spanning the first two paragraphs changes both of them
        // but not the third, and a selection covering mixed alignments falls back to Left.
        [WinFormsFact]
        public void RichTextBox_SelectionAlignment_SetOnMultiParagraphSelection_AppliesOnlyToSelectedParagraphs()
        {
            using RichTextBox control = new() { Text = ThreeParagraphs };
            control.Select(2, SecondParagraphStart);
            control.SelectionAlignment = HorizontalAlignment.Center;

            control.Select(0, 0);
            control.SelectionAlignment.Should().Be(HorizontalAlignment.Center);
            control.Select(SecondParagraphStart, 0);
            control.SelectionAlignment.Should().Be(HorizontalAlignment.Center);
            control.Select(ThirdParagraphStart, 0);
            control.SelectionAlignment.Should().Be(HorizontalAlignment.Left);

            control.Select(SecondParagraphStart, 0);
            control.SelectionAlignment = HorizontalAlignment.Right;
            control.Select(0, SecondParagraphStart + 2);
            control.SelectionAlignment.Should().Be(HorizontalAlignment.Left);
        }

        // Bullets applied to the first two paragraphs do not bullet the third, and a selection mixing
        // bulleted and plain paragraphs reports false.
        [WinFormsFact]
        public void RichTextBox_SelectionBullet_SetOnMultiParagraphSelection_AppliesOnlyToSelectedParagraphs()
        {
            using RichTextBox control = new() { Text = ThreeParagraphs };
            control.Select(2, SecondParagraphStart);
            control.SelectionBullet = true;

            control.Select(0, SecondParagraphStart + 2);
            control.SelectionBullet.Should().BeTrue();
            control.Select(ThirdParagraphStart, 0);
            control.SelectionBullet.Should().BeFalse();
            control.SelectAll();
            control.SelectionBullet.Should().BeFalse();
            control.Text.Should().Be(ThreeParagraphs);
        }

        // Left, right and hanging indents applied to the first two paragraphs leave the third unindented,
        // and a selection mixing indented and unindented paragraphs reports zero for each.
        [WinFormsFact]
        public void RichTextBox_SelectionIndents_SetOnMultiParagraphSelection_AppliesOnlyToSelectedParagraphs()
        {
            using RichTextBox control = new() { Text = ThreeParagraphs };
            control.Select(2, SecondParagraphStart);
            control.SelectionIndent = 30;
            control.SelectionRightIndent = 20;
            control.SelectionHangingIndent = 10;

            control.Select(0, SecondParagraphStart + 2);
            int indent = control.SelectionIndent;
            int rightIndent = control.SelectionRightIndent;
            int hangingIndent = control.SelectionHangingIndent;
            indent.Should().BeGreaterThan(0);
            rightIndent.Should().BeGreaterThan(0);
            hangingIndent.Should().BeGreaterThan(0);

            control.Select(ThirdParagraphStart, 0);
            control.SelectionIndent.Should().Be(0);
            control.SelectionRightIndent.Should().Be(0);
            control.SelectionHangingIndent.Should().Be(0);

            control.SelectAll();
            control.SelectionIndent.Should().Be(0);
            control.SelectionRightIndent.Should().Be(0);
            control.SelectionHangingIndent.Should().Be(0);
        }

        // Tab stops applied to the first two paragraphs are not added to the third, and a selection mixing
        // paragraphs with different tab stops reports no tab stops.
        [WinFormsFact]
        public void RichTextBox_SelectionTabs_SetOnMultiParagraphSelection_AppliesOnlyToSelectedParagraphs()
        {
            using RichTextBox control = new() { Text = ThreeParagraphs };
            control.Select(2, SecondParagraphStart);
            control.SelectionTabs = [50, 100];

            control.Select(0, SecondParagraphStart + 2);
            int[] tabs = control.SelectionTabs;
            tabs.Should().HaveCount(2);
            tabs[0].Should().BeGreaterThan(0);
            tabs[1].Should().BeGreaterThan(tabs[0]);

            control.Select(ThirdParagraphStart, 0);
            control.SelectionTabs.Should().BeEmpty();
            control.SelectAll();
            control.SelectionTabs.Should().BeEmpty();
        }

        // SelectedRtf returns only the selected run with its formatting: loading it into another control yields
        // just the selected word, still bold, while the source document is unchanged.
        [WinFormsFact]
        public void RichTextBox_SelectedRtf_GetPartialSelection_ReturnsOnlySelectedFormattedText()
        {
            using RichTextBox control = new() { Text = TwoWords };
            control.Select(6, 5);
            using (Font current = control.SelectionFont!)
            {
                using Font bold = new(current, FontStyle.Bold);
                control.SelectionFont = bold;
            }

            control.Select(6, 5);
            string selectedRtf = control.SelectedRtf;

            selectedRtf.Should().StartWith("{\\rtf");
            using RichTextBox target = new() { Rtf = selectedRtf };
            target.Text.Should().Be("World");
            target.SelectAll();
            using (Font imported = target.SelectionFont!)
            {
                imported.Bold.Should().BeTrue();
            }

            control.Text.Should().Be(TwoWords);
            control.Select(0, 5);
            using Font unselected = control.SelectionFont!;
            unselected.Bold.Should().BeFalse();
        }

        // Assigning SelectedRtf replaces only the selected text: the inserted run keeps its own formatting
        // and the unselected text keeps its existing color.
        [WinFormsFact]
        public void RichTextBox_SelectedRtf_SetOnPartialSelection_PreservesUnselectedContent()
        {
            using RichTextBox control = new() { Text = TwoWords };
            control.Select(6, 5);
            control.SelectionColor = Color.Red;

            control.Select(0, 5);
            control.SelectedRtf = "{\\rtf1\\ansi {\\b Howdy}}";

            control.Text.Should().Be("Howdy World");
            control.Select(0, 5);
            using (Font inserted = control.SelectionFont!)
            {
                inserted.Bold.Should().BeTrue();
            }

            control.Select(6, 5);
            control.SelectionColor.ToArgb().Should().Be(Color.Red.ToArgb());
            using Font unselected = control.SelectionFont!;
            unselected.Bold.Should().BeFalse();
        }

        public static TheoryData<string> MissingRtfHeaderData =>
        [
            // Long enough to read a header, but the header is not "{\rtf".
            "plain text",
            // Shorter than the "{\rtf" header.
            "{\\rt"
        ];

        // Assigning text without an RTF header is rejected before it reaches the native control, so the
        // existing formatted document and the selection are left untouched.
        [WinFormsTheory]
        [MemberData(nameof(MissingRtfHeaderData))]
        public void RichTextBox_Rtf_SetValueWithoutRtfHeaderWithExistingContent_ThrowsAndPreservesContentAndSelection(string value)
        {
            using RichTextBox control = new() { Text = TwoWords };
            control.Select(0, 5);
            control.SelectionColor = Color.Red;
            string originalRtf = control.Rtf!;
            control.Select(6, 5);

            Action act = () => control.Rtf = value;

            act.Should().Throw<ArgumentException>();
            control.Text.Should().Be(TwoWords);
            control.Rtf.Should().Be(originalRtf);
            control.SelectionStart.Should().Be(6);
            control.SelectionLength.Should().Be(5);
            control.Select(0, 5);
            control.SelectionColor.ToArgb().Should().Be(Color.Red.ToArgb());
        }

        // Assigning text without an RTF header to a selection is rejected before it reaches the native control,
        // so both the document and the selection are left untouched.
        [WinFormsTheory]
        [MemberData(nameof(MissingRtfHeaderData))]
        public void RichTextBox_SelectedRtf_SetValueWithoutRtfHeaderWithSelection_ThrowsAndPreservesContentAndSelection(string value)
        {
            using RichTextBox control = new() { Text = TwoWords };
            control.Select(0, 5);
            control.SelectionColor = Color.Red;
            string originalRtf = control.Rtf!;
            control.Select(6, 5);

            Action act = () => control.SelectedRtf = value;

            act.Should().Throw<ArgumentException>();
            control.Text.Should().Be(TwoWords);
            control.Rtf.Should().Be(originalRtf);
            control.SelectionStart.Should().Be(6);
            control.SelectionLength.Should().Be(5);
            control.SelectedText.Should().Be("World");
        }

        private static readonly string[] s_malformedRtfBodies =
        [
            // A bare header with no document body.
            "{\\rtf",
            // A group that is never closed.
            "{\\rtf1 {\\b Unterminated",
            // An unclosed group that also starts a new centered paragraph of protected text.
            "{\\rtf1\\pard\\qc {\\protect Locked\\par Next",
            BadObjectDataRtf
        ];

        public static TheoryData<string> MalformedRtfBodyData => [.. s_malformedRtfBodies];

        public static TheoryData<string, int, int> MalformedRtfBodyWithSelectionData
        {
            get
            {
                TheoryData<string, int, int> data = [];
                foreach (string value in s_malformedRtfBodies)
                {
                    // Replace a whole paragraph's text.
                    data.Add(value, SecondParagraphStart, 6);
                    // Replace a range that spans a paragraph break and a formatting change.
                    data.Add(value, 3, 6);
                    // Replace only the break between two differently aligned paragraphs.
                    data.Add(value, SecondParagraphStart - 1, 1);
                    // Insert at the start of the document.
                    data.Add(value, 0, 0);
                    // Append at the end of the document.
                    data.Add(value, ThreeParagraphs.Length, 0);
                }

                return data;
            }
        }

        // Builds a document with character and paragraph formatting, and parents it to a form so that
        // protected-text notifications are delivered.
        private static RichTextBox CreateFormattedDocument(Form form)
        {
            RichTextBox control = new() { Text = ThreeParagraphs };
            form.Controls.Add(control);
            form.CreateControl();
            control.Select(0, 5);
            control.SelectionColor = Color.Red;
            control.Select(SecondParagraphStart, 6);
            control.SelectionAlignment = HorizontalAlignment.Center;
            return control;
        }

        // RTF that passes the header check but that the native reader rejects must not replace the document:
        // the error is reported and the prior text, formatting, selection and modified state are all kept,
        // without raising change notifications.
        [WinFormsTheory]
        [MemberData(nameof(MalformedRtfBodyData))]
        public void RichTextBox_Rtf_SetMalformedBodyWithExistingContent_ThrowsAndPreservesContent(string value)
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            string originalRtf = control.Rtf!;
            control.Select(3, 6);
            control.Modified = false;
            int protectedCallCount = 0;
            control.Protected += (sender, e) => protectedCallCount++;
            int textChangedCallCount = 0;
            control.TextChanged += (sender, e) => textChangedCallCount++;
            int selectionChangedCallCount = 0;
            control.SelectionChanged += (sender, e) => selectionChangedCallCount++;

            Action act = () => control.Rtf = value;

            act.Should().Throw<InvalidOperationException>();
            control.Rtf.Should().Be(originalRtf);
            control.Text.Should().Be(ThreeParagraphs);
            control.SelectionStart.Should().Be(3);
            control.SelectionLength.Should().Be(6);
            control.Modified.Should().BeFalse();
            protectedCallCount.Should().Be(0);
            textChangedCallCount.Should().Be(0);
            selectionChangedCallCount.Should().Be(0);
        }

        // RTF that passes the header check but that the native reader rejects must not replace or insert into
        // the selection: the error is reported and the prior text, character and paragraph formatting, selection
        // and modified state are all kept, without raising change notifications. This holds whether the selection
        // replaces text, spans paragraphs, covers only a paragraph break, or is an insertion point at either end
        // of the document.
        [WinFormsTheory]
        [MemberData(nameof(MalformedRtfBodyWithSelectionData))]
        public void RichTextBox_SelectedRtf_SetMalformedBodyWithSelection_ThrowsAndPreservesContentAndSelection(string value, int start, int length)
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            string originalRtf = control.Rtf!;
            control.Select(start, length);
            control.Modified = false;
            int protectedCallCount = 0;
            control.Protected += (sender, e) => protectedCallCount++;
            int textChangedCallCount = 0;
            control.TextChanged += (sender, e) => textChangedCallCount++;
            int selectionChangedCallCount = 0;
            control.SelectionChanged += (sender, e) => selectionChangedCallCount++;

            Action act = () => control.SelectedRtf = value;

            act.Should().Throw<InvalidOperationException>();
            control.Rtf.Should().Be(originalRtf);
            control.Text.Should().Be(ThreeParagraphs);
            control.SelectionStart.Should().Be(start);
            control.SelectionLength.Should().Be(length);
            control.Modified.Should().BeFalse();
            protectedCallCount.Should().Be(0);
            textChangedCallCount.Should().Be(0);
            selectionChangedCallCount.Should().Be(0);
        }

        // A rejected RTF load leaves the undo history alone, so undo still reverses the last successful edit.
        [WinFormsFact]
        public void RichTextBox_Undo_AfterMalformedSelectedRtf_ReversesLastSuccessfulEdit()
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            string originalRtf = control.Rtf!;
            control.Select(SecondParagraphStart, 6);
            control.SelectedRtf = "{\\rtf1 Middle}";
            control.Text.Should().Be("First\nMiddle\nThird");
            control.Select(0, 5);

            Action act = () => control.SelectedRtf = "{\\rtf1 {\\b Unterminated";

            act.Should().Throw<InvalidOperationException>();
            control.Text.Should().Be("First\nMiddle\nThird");
            control.CanUndo.Should().BeTrue();
            control.Undo();
            control.Text.Should().Be(ThreeParagraphs);
            control.Rtf.Should().Be(originalRtf);
        }

        // An earlier formatting change that was blocked by protected text must not hide a later malformed RTF
        // load into unprotected text: the load is still reported and the content is kept.
        [WinFormsFact]
        public void RichTextBox_SelectedRtf_SetMalformedBodyAfterBlockedProtectedEdit_ThrowsAndPreservesContent()
        {
            using Form form = new();
            using RichTextBox control = new() { Text = TwoWords };
            form.Controls.Add(control);
            form.CreateControl();
            int protectedCallCount = 0;
            control.Protected += (sender, e) => protectedCallCount++;
            control.Select(0, 5);
            control.SelectionProtected = true;
            control.Select(0, 5);
            control.SelectionColor = Color.Red;
            protectedCallCount.Should().Be(1);
            string originalRtf = control.Rtf!;
            control.Select(6, 5);

            Action act = () => control.SelectedRtf = "{\\rtf1 {\\b Unterminated";

            act.Should().Throw<InvalidOperationException>();
            control.Text.Should().Be(TwoWords);
            control.Rtf.Should().Be(originalRtf);
            control.SelectionStart.Should().Be(6);
            control.SelectionLength.Should().Be(5);
            protectedCallCount.Should().Be(1);
        }

        // Malformed RTF assigned to protected text is rejected before the control is asked to change it, so it
        // reports the load error instead of a protected edit and leaves the content and selection unchanged.
        [WinFormsFact]
        public void RichTextBox_SelectedRtf_SetMalformedBodyOnProtectedSelection_ThrowsWithoutRaisingProtected()
        {
            using Form form = new();
            using RichTextBox control = new() { Text = TwoWords };
            form.Controls.Add(control);
            form.CreateControl();
            control.Select(0, 5);
            control.SelectionProtected = true;
            int protectedCallCount = 0;
            control.Protected += (sender, e) => protectedCallCount++;
            string originalRtf = control.Rtf!;
            control.Select(0, 5);

            Action act = () => control.SelectedRtf = "{\\rtf1 {\\b Unterminated";

            act.Should().Throw<InvalidOperationException>();
            control.Text.Should().Be(TwoWords);
            control.Rtf.Should().Be(originalRtf);
            control.SelectionStart.Should().Be(0);
            control.SelectionLength.Should().Be(5);
            protectedCallCount.Should().Be(0);
        }

        // A read-only control still rejects malformed RTF assigned in code without keeping any inserted text.
        [WinFormsFact]
        public void RichTextBox_SelectedRtf_SetMalformedBodyAtInsertionPointWhenReadOnly_ThrowsAndPreservesContent()
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            control.ReadOnly = true;
            string originalRtf = control.Rtf!;
            control.Select(ThreeParagraphs.Length, 0);

            Action act = () => control.SelectedRtf = "{\\rtf1 {\\b Unterminated";

            act.Should().Throw<InvalidOperationException>();
            control.Rtf.Should().Be(originalRtf);
            control.SelectionStart.Should().Be(ThreeParagraphs.Length);
            control.SelectionLength.Should().Be(0);
        }

        // After a malformed RTF load is rejected, valid RTF can still be loaded into the same selection.
        [WinFormsFact]
        public void RichTextBox_SelectedRtf_SetValidAfterMalformedBody_ReplacesSelection()
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            control.Select(SecondParagraphStart, 6);
            Action act = () => control.SelectedRtf = "{\\rtf1 {\\b Unterminated";
            act.Should().Throw<InvalidOperationException>();

            control.SelectedRtf = "{\\rtf1 Middle}";

            control.Text.Should().Be("First\nMiddle\nThird");
        }

        // Loading a malformed RTF file is rejected the same way as assigning malformed RTF, so the document
        // that was already loaded is kept.
        [WinFormsFact]
        public void RichTextBox_LoadFile_MalformedRtfStream_ThrowsAndPreservesContent()
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            string originalRtf = control.Rtf!;
            using MemoryStream stream = new(Encoding.ASCII.GetBytes("{\\rtf1 {\\b Unterminated"));

            Action act = () => control.LoadFile(stream, RichTextBoxStreamType.RichText);

            act.Should().Throw<InvalidOperationException>();
            control.Rtf.Should().Be(originalRtf);
            control.Text.Should().Be(ThreeParagraphs);
        }

        // Loading a whole document first clears the selection. A SelectionChanged handler that reads Rtf at
        // that point must not stop the file's content from being loaded.
        [WinFormsTheory]
        [InlineData(RichTextBoxStreamType.RichText)]
        [InlineData(RichTextBoxStreamType.UnicodePlainText)]
        public void RichTextBox_LoadFile_SelectionChangedHandlerReadsRtf_LoadsStreamContent(RichTextBoxStreamType fileType)
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            control.Select(3, 6);
            int selectionChangedCallCount = 0;
            control.SelectionChanged += (sender, e) =>
            {
                selectionChangedCallCount++;
                control.Rtf.Should().NotBeNullOrEmpty();
            };

            using MemoryStream stream = new(fileType == RichTextBoxStreamType.RichText
                ? Encoding.ASCII.GetBytes("{\\rtf1 Replacement}")
                : Encoding.Unicode.GetBytes("Replacement"));

            control.LoadFile(stream, fileType);

            selectionChangedCallCount.Should().BeGreaterThan(0);
            control.Text.Should().Be("Replacement");
        }

        // A SelectionChanged handler that assigns SelectedRtf while a whole document is being loaded must not stop
        // the file's content from being loaded.
        [WinFormsTheory]
        [InlineData(RichTextBoxStreamType.RichText)]
        [InlineData(RichTextBoxStreamType.UnicodePlainText)]
        public void RichTextBox_LoadFile_SelectionChangedHandlerSetsSelectedRtf_LoadsStreamContent(RichTextBoxStreamType fileType)
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            control.Select(3, 6);
            bool assigned = false;
            control.SelectionChanged += (sender, e) =>
            {
                if (!assigned)
                {
                    assigned = true;
                    control.SelectedRtf = "{\\rtf1 Inserted}";
                }
            };

            using MemoryStream stream = new(fileType == RichTextBoxStreamType.RichText
                ? Encoding.ASCII.GetBytes("{\\rtf1 Replacement}")
                : Encoding.Unicode.GetBytes("Replacement"));

            control.LoadFile(stream, fileType);

            assigned.Should().BeTrue();
            control.Text.Should().Be("Replacement");
        }

        // A SelectionChanged handler runs after the file's RTF has been checked but before it is loaded. If the
        // handler changes the bytes behind the stream, the control still loads the RTF that was checked, so the
        // change can neither slip malformed RTF past the check nor load different content.
        [WinFormsTheory]
        [InlineData("{\\rtf1 Replacement ")]
        [InlineData("{\\rtf1 Substituted}")]
        public void RichTextBox_LoadFile_SelectionChangedHandlerChangesStreamBytes_LoadsCheckedRtf(string changedRtf)
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            control.Select(3, 6);
            byte[] bytes = Encoding.ASCII.GetBytes("{\\rtf1 Replacement}");
            byte[] changedBytes = Encoding.ASCII.GetBytes(changedRtf);
            changedBytes.Length.Should().Be(bytes.Length);
            using MemoryStream stream = new(bytes);
            bool changed = false;
            control.SelectionChanged += (sender, e) =>
            {
                if (!changed)
                {
                    changed = true;
                    changedBytes.CopyTo(bytes, 0);
                }
            };

            control.LoadFile(stream, RichTextBoxStreamType.RichText);

            changed.Should().BeTrue();
            control.Text.Should().Be("Replacement");
            stream.Position.Should().Be(bytes.Length);
        }

        // A file stream that reads the control's Rtf whenever the native reader asks for more of the file must not
        // cut the file short: well-formed RTF longer than one read is still loaded in full.
        [WinFormsFact]
        public void RichTextBox_LoadFile_StreamReadsControlRtfWhileLoading_LoadsWholeStream()
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            string body = new('a', 20_000);
            using RtfReadingStream stream = new(control, Encoding.ASCII.GetBytes($"{{\\rtf1 {{\\b {body}}}}}"));

            control.LoadFile(stream, RichTextBoxStreamType.RichText);

            // The RTF is checked in several reads, so Rtf is read more than once while more of the stream is needed.
            stream.RtfReadCount.Should().BeGreaterThanOrEqualTo(2);
            control.Text.Should().Be(body);
        }

        // Loading RTF into another RichTextBox on the same thread while this control's RTF is still being checked
        // checks the nested RTF while the outer check is in progress. Neither load may affect the other, and both
        // controls must still accept or reject RTF correctly afterwards.
        [WinFormsTheory]
        [InlineData("{\\rtf1 Nested}", false, "Nested")]
        [InlineData("{\\rtf1 {\\b Unterminated", true, "Other")]
        public void RichTextBox_LoadFile_StreamLoadsAnotherControlWhileLoading_LoadsBothControls(
            string nestedRtf,
            bool nestedRejected,
            string expectedNestedText)
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);

            // Loading RTF first leaves a checking window cached on this thread for the outer load to use.
            using RichTextBox other = new() { Rtf = "{\\rtf1 Other}" };
            string body = new('a', 20_000);
            bool rejected = false;
            string? textDuringNestedLoad = null;
            using NestedLoadingStream stream = new(
                Encoding.ASCII.GetBytes($"{{\\rtf1 {{\\b {body}}}}}"),
                () =>
                {
                    textDuringNestedLoad = control.Text;
                    try
                    {
                        other.Rtf = nestedRtf;
                    }
                    catch (InvalidOperationException)
                    {
                        rejected = true;
                    }
                });

            control.LoadFile(stream, RichTextBoxStreamType.RichText);

            stream.Loaded.Should().BeTrue();
            textDuringNestedLoad.Should().Be(ThreeParagraphs);
            rejected.Should().Be(nestedRejected);
            control.Text.Should().Be(body);
            other.Text.Should().Be(expectedNestedText);

            Action setMalformed = () => control.Rtf = "{\\rtf1 {\\b Unterminated";
            setMalformed.Should().Throw<InvalidOperationException>();
            control.Text.Should().Be(body);
            other.Rtf = "{\\rtf1 Later}";
            other.Text.Should().Be("Later");
        }

        // Well-formed RTF that embeds a picture is still loaded into the selection.
        [WinFormsFact]
        public void RichTextBox_SelectedRtf_SetValidBodyWithPicture_InsertsPicture()
        {
            using Form form = new();
            using RichTextBox control = CreateFormattedDocument(form);
            using MemoryStream png = new();
            using (Bitmap bitmap = new(1, 1))
            {
                bitmap.Save(png, ImageFormat.Png);
            }

            control.Select(SecondParagraphStart, 6);

            control.SelectedRtf = $"{{\\rtf1 {{\\pict\\pngblip\\picw1\\pich1\\picwgoal15\\pichgoal15 {Convert.ToHexString(png.ToArray())}}}}}";

            control.Text.Should().StartWith("First\n").And.EndWith("\nThird");
            control.Text.Length.Should().Be(ThreeParagraphs.Length - 6 + 1);
            control.Rtf.Should().Contain("\\pict");
        }

        // Checking RTF before it is loaded must not keep a disposed control alive.
        [WinFormsFact]
        public void RichTextBox_Rtf_SetAndDispose_ControlCanBeCollected()
        {
            WeakReference control = SetRtfAndDispose();

            for (int i = 0; i < 5 && control.IsAlive; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            control.IsAlive.Should().BeFalse();

            [MethodImpl(MethodImplOptions.NoInlining)]
            static WeakReference SetRtfAndDispose()
            {
                using RichTextBox control = new();
                control.CreateControl();
                control.Rtf = "{\\rtf1 Hello}";
                return new WeakReference(control);
            }
        }

        // A derived control whose callback refuses to store embedded objects still loads the text around an
        // object with unreadable data. Its callback is called once for each load, as before.
        [WinFormsFact]
        public void RichTextBox_Rtf_SetBadObjectDataWithStorageDenyingCallback_LoadsSurroundingText()
        {
            using StorageDenyingRichTextBox control = new() { Text = TwoWords };
            control.CreateControl();

            control.Rtf = BadObjectDataRtf;

            control.Text.Should().Be("AB");
            control.Callback.GetNewStorageCallCount.Should().Be(1);

            control.Text = TwoWords;
            control.Select(6, 5);
            control.SelectedRtf = BadObjectDataRtf;

            control.Text.Should().Be("Hello AB");
            control.Callback.GetNewStorageCallCount.Should().Be(2);
        }

        // Malformed RTF is still rejected without changing content when a derived control supplies its own
        // callback.
        [WinFormsFact]
        public void RichTextBox_Rtf_SetMalformedBodyWithStorageDenyingCallback_ThrowsAndPreservesContent()
        {
            using StorageDenyingRichTextBox control = new() { Text = TwoWords };
            control.CreateControl();
            string originalRtf = control.Rtf!;

            Action act = () => control.Rtf = "{\\rtf1 {\\b Unterminated";

            act.Should().Throw<InvalidOperationException>();
            control.Rtf.Should().Be(originalRtf);
            control.Text.Should().Be(TwoWords);
        }

        // Reads the owning control's Rtf on every read that continues past the start of the stream, so that the
        // reads happen while the native reader still needs more of the stream.
        private sealed class RtfReadingStream(RichTextBox control, byte[] buffer) : MemoryStream(buffer)
        {
            public int RtfReadCount { get; private set; }

            public override int Read(byte[] buffer, int offset, int count)
            {
                ReadRtf();
                return base.Read(buffer, offset, count);
            }

            public override int Read(Span<byte> buffer)
            {
                ReadRtf();
                return base.Read(buffer);
            }

            private void ReadRtf()
            {
                if (Position > 0)
                {
                    RtfReadCount++;
                    control.Rtf.Should().NotBeNullOrEmpty();
                }
            }
        }

        private sealed class NestedLoadingStream(byte[] buffer, Action load) : MemoryStream(buffer)
        {
            public bool Loaded { get; private set; }

            public override int Read(byte[] buffer, int offset, int count)
            {
                LoadOnce();
                return base.Read(buffer, offset, count);
            }

            public override int Read(Span<byte> buffer)
            {
                LoadOnce();
                return base.Read(buffer);
            }

            // The header check and the first chunk read from the start, so the first read past it is made by the
            // check of the whole RTF, before anything is loaded into the control.
            private void LoadOnce()
            {
                if (Position > 0 && !Loaded)
                {
                    Loaded = true;
                    load();
                }
            }
        }

        private sealed class StorageDenyingRichTextBox : RichTextBox
        {
            public StorageDenyingOleCallback Callback { get; } = new();

            protected override object CreateRichEditOleCallback() => Callback;
        }

        private sealed unsafe class StorageDenyingOleCallback : IRichEditOleCallback.Interface, Com.IManagedWrapper<IRichEditOleCallback>
        {
            public int GetNewStorageCallCount { get; private set; }

            public HRESULT GetNewStorage(IStorage** lplpstg)
            {
                GetNewStorageCallCount++;
                *lplpstg = null;
                return HRESULT.E_FAIL;
            }

            public HRESULT GetInPlaceContext(
                IOleInPlaceFrame** lplpFrame,
                IOleInPlaceUIWindow** lplpDoc,
                OLEINPLACEFRAMEINFO* lpFrameInfo) => HRESULT.E_NOTIMPL;

            public HRESULT ShowContainerUI(BOOL fShow) => HRESULT.S_OK;

            public HRESULT QueryInsertObject(Guid* lpclsid, IStorage* lpstg, int cp) => HRESULT.S_OK;

            public HRESULT DeleteObject(IOleObject* lpoleobj) => HRESULT.S_OK;

            public HRESULT QueryAcceptData(
                Com.IDataObject* lpdataobj,
                ushort* lpcfFormat,
                RECO_FLAGS reco,
                BOOL fReally,
                HGLOBAL hMetaPict) => HRESULT.E_NOTIMPL;

            public HRESULT ContextSensitiveHelp(BOOL fEnterMode) => HRESULT.E_NOTIMPL;

            public HRESULT GetClipboardData(CHARRANGE* lpchrg, uint reco, Com.IDataObject** lplpdataobj) => HRESULT.E_NOTIMPL;

            public HRESULT GetDragDropEffect(BOOL fDrag, MODIFIERKEYS_FLAGS grfKeyState, DROPEFFECT* pdwEffect)
            {
                *pdwEffect = DROPEFFECT.DROPEFFECT_NONE;
                return HRESULT.S_OK;
            }

            public HRESULT GetContextMenu(
                RICH_EDIT_GET_CONTEXT_MENU_SEL_TYPE seltype,
                IOleObject* lpoleobj,
                CHARRANGE* lpchrg,
                HMENU* hmenu)
            {
                *hmenu = HMENU.Null;
                return HRESULT.S_OK;
            }
        }

        // A selection that is only partly protected is not reported as protected.
        [WinFormsFact]
        public void RichTextBox_SelectionProtected_GetPartiallyProtectedSelection_ReturnsFalse()
        {
            using RichTextBox control = new() { Text = TwoWords };
            control.Select(0, 5);
            control.SelectionProtected = true;

            control.Select(0, 5);
            control.SelectionProtected.Should().BeTrue();
            control.Select(6, 5);
            control.SelectionProtected.Should().BeFalse();
            control.Select(0, TwoWords.Length);
            control.SelectionProtected.Should().BeFalse();
        }

        // Replacing a protected selection with plain text or RTF raises Protected instead of editing, and the
        // existing text is kept.
        [WinFormsFact]
        public void RichTextBox_SelectedTextAndSelectedRtf_SetOnProtectedSelection_RaisesProtectedAndPreservesContent()
        {
            using Form form = new();
            using RichTextBox control = new() { Text = TwoWords };
            form.Controls.Add(control);
            form.Handle.Should().NotBe(IntPtr.Zero);
            control.Handle.Should().NotBe(IntPtr.Zero);

            int protectedCallCount = 0;
            control.Protected += (sender, e) =>
            {
                sender.Should().BeSameAs(control);
                protectedCallCount++;
            };

            control.Select(0, 5);
            control.SelectionProtected = true;
            protectedCallCount.Should().Be(0);
            string protectedRtf = control.Rtf!;

            control.Select(0, 5);
            control.SelectedText = "Howdy";
            protectedCallCount.Should().Be(1);
            control.Text.Should().Be(TwoWords);
            control.Rtf.Should().Be(protectedRtf);
            control.SelectionStart.Should().Be(0);
            control.SelectionLength.Should().Be(5);

            control.SelectedRtf = "{\\rtf1\\ansi Howdy}";
            protectedCallCount.Should().Be(2);
            control.Text.Should().Be(TwoWords);
            control.Rtf.Should().Be(protectedRtf);
            control.SelectionStart.Should().Be(0);
            control.SelectionLength.Should().Be(5);

            // The unprotected word can still be replaced.
            control.Select(6, 5);
            control.SelectedText = "There";
            protectedCallCount.Should().Be(2);
            control.Text.Should().Be("Hello There");
        }

        // Paragraph and character formatting cannot be changed on protected text, but the protection itself can
        // be removed, after which formatting applies normally.
        [WinFormsFact]
        public void RichTextBox_SelectionFormatting_SetOnProtectedSelection_RaisesProtectedUntilUnprotected()
        {
            using Form form = new();
            using RichTextBox control = new() { Text = TwoWords };
            form.Controls.Add(control);
            form.Handle.Should().NotBe(IntPtr.Zero);
            control.Handle.Should().NotBe(IntPtr.Zero);

            int protectedCallCount = 0;
            control.Protected += (sender, e) => protectedCallCount++;

            control.Select(0, 5);
            control.SelectionProtected = true;
            Color originalColor = control.SelectionColor;

            control.Select(0, 5);
            control.SelectionColor = Color.Red;
            control.SelectionAlignment = HorizontalAlignment.Center;

            protectedCallCount.Should().Be(2);
            control.Select(0, 5);
            control.SelectionColor.ToArgb().Should().Be(originalColor.ToArgb());
            control.SelectionAlignment.Should().Be(HorizontalAlignment.Left);

            control.SelectionProtected = false;
            control.SelectionProtected.Should().BeFalse();
            control.SelectionColor = Color.Red;
            control.SelectionColor.ToArgb().Should().Be(Color.Red.ToArgb());
            protectedCallCount.Should().Be(2);
            control.Text.Should().Be(TwoWords);
        }

        // Replacing the whole document through Rtf is allowed even when part of it is protected.
        [WinFormsFact]
        public void RichTextBox_Rtf_SetWithProtectedContent_ReplacesDocument()
        {
            using Form form = new();
            using RichTextBox control = new() { Text = TwoWords };
            form.Controls.Add(control);
            form.Handle.Should().NotBe(IntPtr.Zero);
            control.Handle.Should().NotBe(IntPtr.Zero);

            int protectedCallCount = 0;
            control.Protected += (sender, e) => protectedCallCount++;
            control.Select(0, 5);
            control.SelectionProtected = true;

            control.Rtf = "{\\rtf1\\ansi Replaced}";

            control.Text.Should().Be("Replaced");
            protectedCallCount.Should().Be(0);
        }
    }
}
