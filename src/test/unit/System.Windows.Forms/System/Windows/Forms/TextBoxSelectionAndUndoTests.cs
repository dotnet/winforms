// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

public class TextBoxSelectionAndUndoTests
{
    public static TheoryData<int, int, int, int, string> Select_ReversedOrOverflowingRange_TestData() => new()
    {
        { 3, -2, 1, 2, "ex" },
        { 2, -5, 0, 2, "te" },
        { 4, -4, 0, 4, "text" },
        { 5, -3, 2, 2, "xt" },
        { 1, int.MaxValue, 1, 3, "ext" },
        { int.MaxValue, int.MinValue, 0, 4, "text" },
        { int.MaxValue, int.MaxValue, 4, 0, string.Empty }
    };

    // A live edit control receives the clamped start/end pair. Negative lengths select backwards from the start,
    // and lengths that would overflow are capped to the text bounds, so the reported selection is always ordered
    // and inside the text.
    [WinFormsTheory]
    [MemberData(nameof(Select_ReversedOrOverflowingRange_TestData))]
    public void TextBox_Select_WithHandle_NormalizesReversedAndOverflowingRanges(
        int start,
        int length,
        int expectedSelectionStart,
        int expectedSelectionLength,
        string expectedSelectedText)
    {
        using TextBox control = new() { Text = "text" };
        control.Handle.Should().NotBe(IntPtr.Zero);

        control.Select(start, length);

        control.SelectionStart.Should().Be(expectedSelectionStart);
        control.SelectionLength.Should().Be(expectedSelectionLength);
        control.SelectedText.Should().Be(expectedSelectedText);
        control.Text.Should().Be("text");
        control.CanUndo.Should().BeFalse();
        control.Modified.Should().BeFalse();
    }

    // Before the handle exists the requested range is cached. Reads clamp it to the current text without discarding
    // it, so the original range reappears when the text grows back, and a reversed range is applied in order once
    // the native control is created.
    [WinFormsFact]
    public void TextBox_Select_BeforeHandle_ClampsCachedRangeToCurrentTextAndAppliesItOnHandleCreation()
    {
        using TextBox control = new() { Text = "abcdef" };
        control.Select(2, 3);

        control.Text = "ab";
        control.SelectionStart.Should().Be(2);
        control.SelectionLength.Should().Be(0);
        control.SelectedText.Should().BeEmpty();

        control.Text = "abcd";
        control.SelectionStart.Should().Be(2);
        control.SelectionLength.Should().Be(2);
        control.SelectedText.Should().Be("cd");

        control.Text = "abcdef";
        control.SelectionStart.Should().Be(2);
        control.SelectionLength.Should().Be(3);
        control.SelectedText.Should().Be("cde");
        control.IsHandleCreated.Should().BeFalse();

        control.Handle.Should().NotBe(IntPtr.Zero);
        control.SelectionStart.Should().Be(2);
        control.SelectionLength.Should().Be(3);
        control.SelectedText.Should().Be("cde");

        using TextBox reversed = new() { Text = "text" };
        reversed.Select(3, -2);
        reversed.IsHandleCreated.Should().BeFalse();
        reversed.Handle.Should().NotBe(IntPtr.Zero);
        reversed.SelectionStart.Should().Be(1);
        reversed.SelectionLength.Should().Be(2);
        reversed.SelectedText.Should().Be("ex");
    }

    // Clearing the selection on a live control collapses it to a caret at the lower end of the range. It is not
    // an edit, so an earlier typed edit stays modified and can still be undone.
    [WinFormsTheory]
    [InlineData(1, 2, 1)]
    [InlineData(3, -2, 1)]
    [InlineData(0, 4, 0)]
    public void TextBox_DeselectAll_WithHandle_CollapsesSelectionWithoutEditing(int start, int length, int expectedSelectionStart)
    {
        using TextBox control = new() { Text = "text" };
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.Select(4, 0);
        TypeCharacter(control, 'X');
        control.Text.Should().Be("textX");
        control.Select(start, length);

        control.DeselectAll();

        control.SelectionStart.Should().Be(expectedSelectionStart);
        control.SelectionLength.Should().Be(0);
        control.SelectedText.Should().BeEmpty();
        control.Text.Should().Be("textX");
        control.CanUndo.Should().BeTrue();
        control.Modified.Should().BeTrue();

        control.Undo();
        control.Text.Should().Be("text");
    }

    // Typing a character over a selection replaces it as an undoable edit: the caret follows the inserted
    // character, the control is marked modified, and the single-level undo toggles between the original and
    // edited text in both single-line and multiline editors.
    [WinFormsTheory]
    [BoolData]
    public void TextBox_TypedCharacter_ReplacesSelectionAsUndoableEdit(bool multiline)
    {
        using TextBox control = new() { Multiline = multiline, Text = "abcdef" };
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.Select(1, 3);

        TypeCharacter(control, 'X');

        control.Text.Should().Be("aXef");
        control.SelectionStart.Should().Be(2);
        control.SelectionLength.Should().Be(0);
        control.CanUndo.Should().BeTrue();
        control.Modified.Should().BeTrue();

        control.Undo();
        control.Text.Should().Be("abcdef");
        control.CanUndo.Should().BeTrue();

        control.Undo();
        control.Text.Should().Be("aXef");
        control.CanUndo.Should().BeTrue();
    }

    // Assigning SelectedText replaces the selection but deliberately discards the undo history and the modified
    // flag, including an earlier undoable edit, so a later Undo has nothing to revert.
    [WinFormsFact]
    public void TextBox_SelectedText_SetAfterUndoableEdit_ClearsHistoryAndModified()
    {
        using TextBox control = new() { Text = "abcdef" };
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.Select(0, 1);
        TypeCharacter(control, 'Z');
        control.CanUndo.Should().BeTrue();
        control.Modified.Should().BeTrue();

        control.Select(1, 2);
        control.SelectedText = "Q";

        control.Text.Should().Be("ZQdef");
        control.CanUndo.Should().BeFalse();
        control.Modified.Should().BeFalse();

        control.Undo();
        control.Text.Should().Be("ZQdef");
    }

    // ClearUndo drops a real pending edit from the undo buffer, so Undo no longer changes the text, while the
    // modified flag still reports that the text was edited.
    [WinFormsFact]
    public void TextBox_ClearUndo_AfterEdit_DiscardsHistoryButKeepsModified()
    {
        using TextBox control = new() { Text = "abc" };
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.SelectionStart = 3;
        TypeCharacter(control, 'd');
        control.CanUndo.Should().BeTrue();

        control.ClearUndo();

        control.CanUndo.Should().BeFalse();
        control.Modified.Should().BeTrue();

        control.Undo();
        control.Text.Should().Be("abcd");
        control.CanUndo.Should().BeFalse();
    }

    // The modified flag follows the native editor: an edit raises ModifiedChanged through the editor's update
    // notification, before TextChanged and without anyone reading Modified; setting Text resets the flag; and the
    // event is raised once per transition no matter how many times Modified is read.
    [WinFormsFact]
    public void TextBox_Modified_FollowsEditsAndRaisesModifiedChangedOncePerTransition()
    {
        using Form form = new();
        using TextBox control = new() { Text = "abc" };
        form.Controls.Add(control);
        form.Handle.Should().NotBe(IntPtr.Zero);
        control.Handle.Should().NotBe(IntPtr.Zero);
        int modifiedChangedCount = 0;
        List<string> raisedEvents = [];
        control.ModifiedChanged += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            modifiedChangedCount++;
            raisedEvents.Add(nameof(TextBox.ModifiedChanged));
        };
        control.TextChanged += (sender, e) => raisedEvents.Add(nameof(TextBox.TextChanged));

        control.SelectionStart = 3;
        TypeCharacter(control, 'd');
        control.Text.Should().Be("abcd");
        raisedEvents.Should().Equal(nameof(TextBox.ModifiedChanged), nameof(TextBox.TextChanged));
        modifiedChangedCount.Should().Be(1);
        control.Modified.Should().BeTrue();
        control.Modified.Should().BeTrue();
        modifiedChangedCount.Should().Be(1);

        control.Text = "reset";
        control.Modified.Should().BeFalse();
        control.Modified.Should().BeFalse();
        modifiedChangedCount.Should().Be(2);
    }

    // A typed character edits an editable control and can be undone, while a read-only control rejects it and
    // records neither a modification nor any undo history.
    [WinFormsTheory]
    [BoolData]
    public void TextBox_TypedCharacter_EditsOnlyWhenNotReadOnly(bool readOnly)
    {
        using TextBox control = new() { Text = "abc", ReadOnly = readOnly };
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.Select(1, 1);

        TypeCharacter(control, 'X');

        if (readOnly)
        {
            control.Text.Should().Be("abc");
            control.CanUndo.Should().BeFalse();
            control.Modified.Should().BeFalse();
        }
        else
        {
            control.Text.Should().Be("aXc");
            control.CanUndo.Should().BeTrue();
            control.Modified.Should().BeTrue();

            control.Undo();
            control.Text.Should().Be("abc");
        }
    }

    // Toggling ReadOnly on a live control updates the native editor: typing is rejected while read-only and
    // becomes an undoable edit again once editing is re-enabled.
    [WinFormsFact]
    public void TextBox_ReadOnly_ToggledWithHandle_ControlsWhetherTypingEdits()
    {
        using TextBox control = new() { Text = "abc" };
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.Select(1, 1);

        control.ReadOnly = true;
        TypeCharacter(control, 'X');

        control.Text.Should().Be("abc");
        control.CanUndo.Should().BeFalse();
        control.Modified.Should().BeFalse();

        control.ReadOnly = false;
        control.Select(1, 1);
        TypeCharacter(control, 'X');

        control.Text.Should().Be("aXc");
        control.CanUndo.Should().BeTrue();
        control.Modified.Should().BeTrue();

        control.Undo();
        control.Text.Should().Be("abc");
    }

    private static void TypeCharacter(TextBox control, char character) =>
        PInvokeCore.SendMessage(control, PInvokeCore.WM_CHAR, (WPARAM)character, (LPARAM)1);
}
