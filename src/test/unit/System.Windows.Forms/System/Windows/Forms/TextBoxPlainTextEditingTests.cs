// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

public class TextBoxPlainTextEditingTests
{
    public enum ProgrammaticEdit
    {
        Text,
        SelectedText,
        AppendText,
        PasteText,
        Lines
    }

    public enum UnchangedEdit
    {
        AppendNull,
        AppendEmpty,
        SameLines
    }

    public enum EditingStyle
    {
        Multiline,
        WordWrap,
        ScrollBars
    }

    [WinFormsTheory]
    [InlineData("", 0, 0, 'a', "a", 1)]
    [InlineData("ac", 1, 0, 'b', "abc", 2)]
    [InlineData("abcd", 1, 2, 'x', "axd", 2)]
    public void TextBox_TypedCharacter_EditsAtCaretOrSelection_RaisesTextChangedOnce(
        string text,
        int selectionStart,
        int selectionLength,
        char typed,
        string expectedText,
        int expectedCaret)
    {
        // A character typed by the user is inserted at the caret, or replaces the selection,
        // and the edit raises exactly one TextChanged and marks the text as modified.
        using TextBox control = CreateTextBoxWithHandle(text);
        control.Select(selectionStart, selectionLength);
        int textChangedCount = 0;
        control.TextChanged += (sender, e) => textChangedCount++;

        TypeCharacter(control, typed);

        control.Text.Should().Be(expectedText);
        control.SelectionStart.Should().Be(expectedCaret);
        control.SelectionLength.Should().Be(0);
        control.Modified.Should().BeTrue();
        textChangedCount.Should().Be(1);
    }

    [WinFormsTheory]
    [InlineData("ab", 2, 0, 'c', "abc", 1)]
    [InlineData("abc", 3, 0, 'd', "abc", 0)]
    [InlineData("abc", 0, 0, 'd', "abc", 0)]
    [InlineData("abc", 1, 1, 'x', "axc", 1)]
    public void TextBox_TypedCharacter_IsLimitedByMaxLength(
        string text,
        int selectionStart,
        int selectionLength,
        char typed,
        string expectedText,
        int expectedTextChangedCount)
    {
        // With MaxLength = 3, typing is accepted below the limit or when it replaces a selection,
        // but is rejected once the text is full; a rejected keystroke changes nothing and raises no event.
        using TextBox control = CreateTextBoxWithHandle(text);
        control.MaxLength = 3;
        control.Select(selectionStart, selectionLength);
        int textChangedCount = 0;
        control.TextChanged += (sender, e) => textChangedCount++;

        TypeCharacter(control, typed);

        control.Text.Should().Be(expectedText);
        control.Modified.Should().Be(expectedTextChangedCount > 0);
        textChangedCount.Should().Be(expectedTextChangedCount);
    }

    [WinFormsTheory]
    [InlineData(ProgrammaticEdit.Text)]
    [InlineData(ProgrammaticEdit.SelectedText)]
    [InlineData(ProgrammaticEdit.AppendText)]
    [InlineData(ProgrammaticEdit.PasteText)]
    [InlineData(ProgrammaticEdit.Lines)]
    public void TextBox_ProgrammaticEdit_IgnoresMaxLengthButKeepsUserInputLimit(ProgrammaticEdit edit)
    {
        // MaxLength only limits what the user types: code can grow the text past the limit,
        // raising one TextChanged, while the native typing limit stays in place afterwards.
        using TextBox control = CreateTextBoxWithHandle("ab");
        control.MaxLength = 2;
        control.Select(2, 0);
        int textChangedCount = 0;
        control.TextChanged += (sender, e) => textChangedCount++;

        switch (edit)
        {
            case ProgrammaticEdit.Text:
                control.Text = "abcd";
                break;
            case ProgrammaticEdit.SelectedText:
                control.SelectedText = "cd";
                break;
            case ProgrammaticEdit.AppendText:
                control.AppendText("cd");
                break;
            case ProgrammaticEdit.PasteText:
                control.Paste("cd");
                break;
            case ProgrammaticEdit.Lines:
                control.Lines = ["abcd"];
                break;
        }

        control.Text.Should().Be("abcd");
        textChangedCount.Should().Be(1);
        control.MaxLength.Should().Be(2);
        GetNativeTextLimit(control).Should().Be(2);

        control.Select(control.TextLength, 0);
        TypeCharacter(control, 'e');

        control.Text.Should().Be("abcd");
        textChangedCount.Should().Be(1);
    }

    [WinFormsTheory]
    [InlineData(UnchangedEdit.AppendNull)]
    [InlineData(UnchangedEdit.AppendEmpty)]
    [InlineData(UnchangedEdit.SameLines)]
    public void TextBox_EditThatLeavesTextUnchanged_DoesNotRaiseTextChanged(UnchangedEdit edit)
    {
        // Appending nothing, or assigning lines that produce the current text, is not a mutation
        // and must not raise TextChanged or move the selection.
        using TextBox control = CreateTextBoxWithHandle("ab\r\ncd", multiline: true);
        control.Select(1, 2);
        int textChangedCount = 0;
        control.TextChanged += (sender, e) => textChangedCount++;

        switch (edit)
        {
            case UnchangedEdit.AppendNull:
                control.AppendText(null);
                break;
            case UnchangedEdit.AppendEmpty:
                control.AppendText(string.Empty);
                break;
            case UnchangedEdit.SameLines:
                control.Lines = ["ab", "cd"];
                break;
        }

        control.Text.Should().Be("ab\r\ncd");
        control.SelectionStart.Should().Be(1);
        control.SelectionLength.Should().Be(2);
        textChangedCount.Should().Be(0);
    }

    [WinFormsFact]
    public void TextBox_SelectedText_WithLineBreak_SplitsLineAndPlacesCaretAfterInsertion()
    {
        // Inserting a CR/LF pair into a multiline box splits the current line in two and
        // leaves the caret after both newline characters.
        using TextBox control = CreateTextBoxWithHandle("ab", multiline: true);
        control.Select(1, 0);

        control.SelectedText = "\r\n";

        control.Text.Should().Be("a\r\nb");
        control.Lines.Should().Equal("a", "b");
        GetNativeLineCount(control).Should().Be(2);
        control.SelectionStart.Should().Be(3);
        control.SelectionLength.Should().Be(0);
    }

    [WinFormsFact]
    public void TextBox_AppendText_WithLineBreak_AddsLineAndMovesCaretToEnd()
    {
        // Appending text that starts with a line break adds a new last line, even when another
        // range was selected, and leaves the caret at the end of the text.
        using TextBox control = CreateTextBoxWithHandle("first", multiline: true);
        control.Select(0, 2);
        int textChangedCount = 0;
        control.TextChanged += (sender, e) => textChangedCount++;

        control.AppendText("\r\nsecond");

        control.Text.Should().Be("first\r\nsecond");
        control.Lines.Should().Equal("first", "second");
        GetNativeLineCount(control).Should().Be(2);
        control.SelectionStart.Should().Be(control.TextLength);
        control.SelectionLength.Should().Be(0);
        textChangedCount.Should().Be(1);
    }

    [WinFormsFact]
    public void TextBox_Lines_SetWithEmptyLines_RoundTripsThroughNativeControl()
    {
        // Empty lines, including a trailing one, survive the trip through the native edit control:
        // Lines joins them with CR/LF and the control reports the same number of lines.
        using TextBox control = CreateTextBoxWithHandle(string.Empty, multiline: true);
        int textChangedCount = 0;
        control.TextChanged += (sender, e) => textChangedCount++;

        control.Lines = ["x", "", "y", ""];

        control.Text.Should().Be("x\r\n\r\ny\r\n");
        control.Lines.Should().Equal("x", "", "y", "");
        GetNativeLineCount(control).Should().Be(4);
        textChangedCount.Should().Be(1);
    }

    [WinFormsTheory]
    [BoolData]
    public void TextBox_TypedEnter_InsertsLineBreakOnlyWhenMultiline(bool multiline)
    {
        // An Enter keystroke that reaches the control inserts a CR/LF pair in a multiline box,
        // but a single-line box ignores it and raises no TextChanged.
        using TextBox control = CreateTextBoxWithHandle("ab", multiline);
        control.Select(1, 0);
        int textChangedCount = 0;
        control.TextChanged += (sender, e) => textChangedCount++;

        TypeCharacter(control, '\r');

        if (multiline)
        {
            control.Text.Should().Be("a\r\nb");
            control.Lines.Should().Equal("a", "b");
            control.SelectionStart.Should().Be(3);
            textChangedCount.Should().Be(1);
        }
        else
        {
            control.Text.Should().Be("ab");
            control.SelectionStart.Should().Be(1);
            textChangedCount.Should().Be(0);
        }
    }

    [WinFormsFact]
    public void TextBox_TypedTab_InMultiline_InsertsTabCharacter()
    {
        // A tab character that reaches a multiline box is inserted at the caret like any other
        // character and raises one TextChanged.
        using TextBox control = CreateTextBoxWithHandle("ab", multiline: true);
        control.Select(1, 0);
        int textChangedCount = 0;
        control.TextChanged += (sender, e) => textChangedCount++;

        TypeCharacter(control, '\t');

        control.Text.Should().Be("a\tb");
        control.SelectionStart.Should().Be(2);
        textChangedCount.Should().Be(1);
    }

    [WinFormsTheory]
    [InlineData(true, true, Keys.Enter, false, true)]
    [InlineData(true, true, Keys.Enter, true, true)]
    [InlineData(true, false, Keys.Enter, false, false)]
    [InlineData(true, false, Keys.Enter, true, false)]
    [InlineData(true, true, Keys.Enter | Keys.Shift, false, true)]
    [InlineData(true, true, Keys.Enter | Keys.Shift, true, true)]
    [InlineData(true, true, Keys.Enter | Keys.Alt, false, false)]
    [InlineData(true, true, Keys.Enter | Keys.Alt, true, false)]
    [InlineData(false, true, Keys.Enter, false, false)]
    [InlineData(false, true, Keys.Enter, true, false)]
    [InlineData(false, false, Keys.Enter, false, false)]
    [InlineData(false, false, Keys.Enter, true, false)]
    public void TextBox_IsInputKey_Enter_HonorsMultilineAndAcceptsReturn(
        bool multiline,
        bool acceptsReturn,
        Keys keyData,
        bool createHandle,
        bool expected)
    {
        // Enter is treated as text input only by a multiline box with AcceptsReturn set; otherwise,
        // or with Alt held, it is left for the form (for example, to click the default button).
        using SubTextBox control = new()
        {
            Multiline = multiline,
            AcceptsReturn = acceptsReturn
        };

        if (createHandle)
        {
            control.CreateControl();
        }

        control.IsInputKey(keyData).Should().Be(expected);
        control.IsHandleCreated.Should().Be(createHandle);
    }

    [WinFormsTheory]
    [InlineData(true, false, HorizontalAlignment.Left, ScrollBars.Both, true, true)]
    [InlineData(true, true, HorizontalAlignment.Left, ScrollBars.Both, false, true)]
    [InlineData(true, false, HorizontalAlignment.Center, ScrollBars.Horizontal, false, false)]
    [InlineData(true, false, HorizontalAlignment.Right, ScrollBars.Both, false, true)]
    [InlineData(true, false, HorizontalAlignment.Left, ScrollBars.Vertical, false, true)]
    [InlineData(true, false, HorizontalAlignment.Left, ScrollBars.None, false, false)]
    [InlineData(false, false, HorizontalAlignment.Left, ScrollBars.Both, false, false)]
    public void TextBox_CreateParams_ScrollBars_MapToWindowStyles(
        bool multiline,
        bool wordWrap,
        HorizontalAlignment textAlign,
        ScrollBars scrollBars,
        bool expectHorizontal,
        bool expectVertical)
    {
        // Scroll bars apply only to multiline boxes, and a horizontal bar is requested only when
        // lines can extend sideways: left-aligned text with WordWrap turned off.
        using SubTextBox control = new()
        {
            Multiline = multiline,
            WordWrap = wordWrap,
            TextAlign = textAlign,
            ScrollBars = scrollBars
        };

        int style = control.CreateParams.Style;

        (style & (int)WINDOW_STYLE.WS_HSCROLL).Should().Be(expectHorizontal ? (int)WINDOW_STYLE.WS_HSCROLL : 0);
        (style & (int)WINDOW_STYLE.WS_VSCROLL).Should().Be(expectVertical ? (int)WINDOW_STYLE.WS_VSCROLL : 0);
        control.IsHandleCreated.Should().BeFalse();
    }

    [WinFormsFact]
    public void TextBox_ScrollBars_SetWithHandle_RecreatesHandleOnlyWhenChanged()
    {
        // Changing ScrollBars on a live box rebuilds the native window so the new scroll bars take
        // effect; assigning the current value again does not.
        using SubTextBox control = new()
        {
            Multiline = true,
            Text = string.Join("\r\n", Enumerable.Repeat("line", 20))
        };
        control.CreateControl();
        int handleCreatedCount = 0;
        control.HandleCreated += (sender, e) => handleCreatedCount++;

        control.ScrollBars = ScrollBars.Vertical;

        handleCreatedCount.Should().Be(1);
        HasNativeStyle(control, (int)WINDOW_STYLE.WS_VSCROLL).Should().BeTrue();

        control.ScrollBars = ScrollBars.Vertical;

        handleCreatedCount.Should().Be(1);
    }

    [WinFormsTheory]
    [InvalidEnumData<ScrollBars>]
    public void TextBox_ScrollBars_SetInvalid_ThrowsAndKeepsValue(ScrollBars value)
    {
        // An undefined ScrollBars value is rejected and the previous setting is kept.
        using TextBox control = new() { Multiline = true, ScrollBars = ScrollBars.Vertical };

        Action act = () => control.ScrollBars = value;

        act.Should().Throw<InvalidEnumArgumentException>().WithParameterName("value");
        control.ScrollBars.Should().Be(ScrollBars.Vertical);
    }

    [WinFormsTheory]
    [InlineData(EditingStyle.Multiline)]
    [InlineData(EditingStyle.WordWrap)]
    [InlineData(EditingStyle.ScrollBars)]
    public void TextBox_EditingStyleChange_PreservesTextSelectionAndLimitWithoutTextChanged(EditingStyle style)
    {
        // Changing a property that rebuilds the native edit window keeps the text, the selection and
        // the typing limit, and does not report the rebuild as a text change.
        using TextBox control = CreateTextBoxWithHandle("abc def", multiline: true);
        control.MaxLength = 10;
        control.Select(2, 3);
        int textChangedCount = 0;
        control.TextChanged += (sender, e) => textChangedCount++;
        int handleCreatedCount = 0;
        control.HandleCreated += (sender, e) => handleCreatedCount++;

        switch (style)
        {
            case EditingStyle.Multiline:
                control.Multiline = false;
                break;
            case EditingStyle.WordWrap:
                control.WordWrap = false;
                break;
            case EditingStyle.ScrollBars:
                control.ScrollBars = ScrollBars.Both;
                break;
        }

        handleCreatedCount.Should().Be(1);
        control.Text.Should().Be("abc def");
        control.SelectionStart.Should().Be(2);
        control.SelectionLength.Should().Be(3);
        control.SelectedText.Should().Be("c d");
        GetNativeTextLimit(control).Should().Be(10);
        textChangedCount.Should().Be(0);
    }

    [WinFormsFact]
    public void TextBox_WordWrap_ControlsVisualWrappingButNotLines()
    {
        // In a narrow multiline box, WordWrap wraps a long line onto several visual lines without
        // changing the logical Lines; turning it off keeps one visual line that scrolls sideways.
        using TextBox control = new()
        {
            Multiline = true,
            Width = 60,
            Text = "aaa bbb ccc ddd eee fff ggg hhh"
        };
        control.CreateControl();

        control.WordWrap.Should().BeTrue();
        GetNativeLineCount(control).Should().BeGreaterThan(1);
        HasNativeStyle(control, PInvoke.ES_AUTOHSCROLL).Should().BeFalse();
        control.Lines.Should().Equal("aaa bbb ccc ddd eee fff ggg hhh");

        control.WordWrap = false;

        GetNativeLineCount(control).Should().Be(1);
        HasNativeStyle(control, PInvoke.ES_AUTOHSCROLL).Should().BeTrue();
        control.Lines.Should().Equal("aaa bbb ccc ddd eee fff ggg hhh");
    }

    private static TextBox CreateTextBoxWithHandle(string text, bool multiline = false)
    {
        TextBox control = new() { Multiline = multiline };
        control.CreateControl();
        control.Text = text;
        return control;
    }

    private static void TypeCharacter(TextBox control, char character)
        => PInvokeCore.SendMessage(control, PInvokeCore.WM_CHAR, (WPARAM)character, 1);

    private static int GetNativeTextLimit(TextBox control)
        => (int)PInvokeCore.SendMessage(control, PInvokeCore.EM_GETLIMITTEXT);

    private static int GetNativeLineCount(TextBox control)
        => (int)PInvokeCore.SendMessage(control, PInvokeCore.EM_GETLINECOUNT);

    private static bool HasNativeStyle(TextBox control, int style)
        => ((int)PInvokeCore.GetWindowLong(control, WINDOW_LONG_PTR_INDEX.GWL_STYLE) & style) != 0;

    private class SubTextBox : TextBox
    {
        public new CreateParams CreateParams => base.CreateParams;

        public new bool IsInputKey(Keys keyData) => base.IsInputKey(keyData);
    }
}
