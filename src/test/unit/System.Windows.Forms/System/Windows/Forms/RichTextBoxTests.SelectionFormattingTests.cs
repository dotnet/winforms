// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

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
        // existing formatted document is left untouched.
        [WinFormsTheory]
        [MemberData(nameof(MissingRtfHeaderData))]
        public void RichTextBox_Rtf_SetValueWithoutRtfHeaderWithExistingContent_ThrowsAndPreservesContent(string value)
        {
            using RichTextBox control = new() { Text = TwoWords };
            control.Select(0, 5);
            control.SelectionColor = Color.Red;
            string originalRtf = control.Rtf!;

            Action act = () => control.Rtf = value;

            act.Should().Throw<ArgumentException>();
            control.Text.Should().Be(TwoWords);
            control.Rtf.Should().Be(originalRtf);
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

        public static TheoryData<string> MalformedRtfBodyData =>
        [
            // A bare header with no document body.
            "{\\rtf",
            // A group that is never closed.
            "{\\rtf1 {\\b Unterminated"
        ];

        // RTF that passes the header check but that the native reader rejects is reported as an error from both
        // Rtf and SelectedRtf rather than being accepted silently. The native reader may already have replaced
        // some content by then, so only the reported failure is asserted here.
        [WinFormsTheory]
        [MemberData(nameof(MalformedRtfBodyData))]
        public void RichTextBox_RtfAndSelectedRtf_SetMalformedBody_ThrowsInvalidOperationException(string value)
        {
            using RichTextBox control = new() { Text = TwoWords };
            Action setRtf = () => control.Rtf = value;
            setRtf.Should().Throw<InvalidOperationException>();

            control.Text = TwoWords;
            control.Select(6, 5);
            Action setSelectedRtf = () => control.SelectedRtf = value;
            setSelectedRtf.Should().Throw<InvalidOperationException>();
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
