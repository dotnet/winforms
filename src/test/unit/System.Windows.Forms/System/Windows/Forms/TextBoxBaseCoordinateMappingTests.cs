// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

// These tests use the native edit and rich edit controls to map between character indices,
// line numbers and client coordinates. Pixel assertions are relative to positions reported by
// the control itself, so they don't depend on the font size or the monitor DPI.
public class TextBoxBaseCoordinateMappingTests
{
    private const string WrappingText =
        "alpha bravo charlie delta echo foxtrot golf hotel india juliet kilo lima mike november oscar papa";

    public static TheoryData<bool> ControlKinds => [false, true];

    // Text ending in a non-empty line, text with an empty line in the middle, and text ending with a line
    // break after one or two lines.
    private static readonly string[][] s_lineSets = [["ab", "cde", "f"], ["ab", "", "cd"], ["ab", ""], ["ab", "cd", ""]];

    public static IEnumerable<TheoryDataRow<bool, string[]>> HardLineBreaks_TestData()
    {
        foreach (bool richTextBox in new[] { false, true })
        {
            foreach (string[] lines in s_lineSets)
            {
                yield return new(richTextBox, lines);
            }
        }
    }

    public static IEnumerable<TheoryDataRow<string[]>> LineSets_TestData()
    {
        foreach (string[] lines in s_lineSets)
        {
            yield return new(lines);
        }
    }

    // A multiline control with hard line breaks maps each line number to the index of its first
    // character, and every character index (including the end of the text) back to its line.
    // Line numbers past the last line have no first character.
    [WinFormsTheory]
    [MemberData(nameof(HardLineBreaks_TestData))]
    public void TextBoxBase_HardLineBreaks_MapLinesAndCharIndices(bool richTextBox, string[] lines)
    {
        using TextBoxBase control = CreateMultilineControl(richTextBox, lines, wordWrap: false);
        int[] lineStarts = GetExpectedLineStarts(lines, LineBreakLength(richTextBox));
        string text = control.Text;

        for (int line = 0; line < lines.Length; line++)
        {
            control.GetFirstCharIndexFromLine(line).Should().Be(lineStarts[line], $"line {line} of \"{text}\"");

            // Every index of the line, including all characters of the line break that ends it.
            int lineEnd = line + 1 < lines.Length ? lineStarts[line + 1] - 1 : text.Length;
            for (int index = lineStarts[line]; index <= lineEnd; index++)
            {
                control.GetLineFromCharIndex(index).Should().Be(line, $"index {index} of \"{text}\"");
            }
        }

        control.GetFirstCharIndexFromLine(lines.Length).Should().Be(-1);
        control.GetLineFromCharIndex(text.Length).Should().Be(lines.Length - 1);
    }

    // With word wrapping, a single logical line is split into several physical lines. Line numbers
    // and line start indices are physical, consistent with each other, and each wrapped line starts
    // at the left text margin, below the previous one. Hit-testing a wrapped line's start, or a later
    // character on that line, finds the same character again.
    [WinFormsTheory]
    [MemberData(nameof(ControlKinds))]
    public void TextBoxBase_WordWrap_MapsPhysicalLines(bool richTextBox)
    {
        using TextBoxBase control = CreateMultilineControl(richTextBox, [WrappingText], wordWrap: true);

        // Size the text area in font units: six line heights wide so every word fits on a line but the
        // text wraps, and one line per word tall so every wrapped line stays inside the client area.
        int fontHeight = control.Font.Height;
        control.ClientSize = new Size(fontHeight * 6, fontHeight * (WrappingText.Split(' ').Length + 2));

        int lastLine = control.GetLineFromCharIndex(WrappingText.Length - 1);
        lastLine.Should().BeGreaterThan(0, "the text is much wider than the control");
        control.GetLineFromCharIndex(WrappingText.Length).Should().Be(lastLine);
        control.GetFirstCharIndexFromLine(lastLine + 1).Should().Be(-1);

        Point firstCharPosition = control.GetPositionFromCharIndex(0);
        int previousStart = 0;
        Point previousPosition = firstCharPosition;
        for (int line = 1; line <= lastLine; line++)
        {
            int start = control.GetFirstCharIndexFromLine(line);
            start.Should().BeGreaterThan(previousStart);
            control.GetLineFromCharIndex(start).Should().Be(line);
            control.GetLineFromCharIndex(start - 1).Should().Be(line - 1);
            WrappingText[start - 1].Should().Be(' ', $"word wrapping breaks line {line} between words");

            Point position = control.GetPositionFromCharIndex(start);
            position.X.Should().Be(firstCharPosition.X, $"line {line} starts at index {start}");
            position.Y.Should().BeGreaterThan(previousPosition.Y);
            control.ClientRectangle.Contains(position).Should().BeTrue($"line {line} is visible");
            control.GetCharIndexFromPosition(position).Should().Be(start);

            // Every word has at least four letters, so the second character of a wrapped line is visible
            // to the right of its start; hit-testing it must distinguish that column from the line start.
            Point secondCharPosition = control.GetPositionFromCharIndex(start + 1);
            secondCharPosition.Y.Should().Be(position.Y);
            secondCharPosition.X.Should().BeGreaterThan(position.X);
            control.ClientRectangle.Contains(secondCharPosition).Should().BeTrue();
            control.GetCharIndexFromPosition(secondCharPosition).Should().Be(start + 1, $"second character of line {line}");

            previousStart = start;
            previousPosition = position;
        }
    }

    // Turning word wrapping off keeps the same long text on a single physical line.
    [WinFormsTheory]
    [MemberData(nameof(ControlKinds))]
    public void TextBoxBase_NoWordWrap_KeepsLongTextOnFirstLine(bool richTextBox)
    {
        using TextBoxBase control = CreateMultilineControl(richTextBox, [WrappingText], wordWrap: false);
        control.ClientSize = new Size(control.Font.Height * 6, control.ClientSize.Height);

        control.GetLineFromCharIndex(WrappingText.Length - 1).Should().Be(0);
        control.GetFirstCharIndexFromLine(1).Should().Be(-1);
        control.GetPositionFromCharIndex(WrappingText.Length - 1).Y
            .Should().Be(control.GetPositionFromCharIndex(0).Y);

        // The end of the unwrapped line is reported past the right edge, where it would be drawn.
        control.GetPositionFromCharIndex(WrappingText.Length - 1).X.Should().BeGreaterThan(control.ClientSize.Width);
    }

    // The position reported for every visible character maps back to that same character, every line starts
    // at the left text margin, characters advance to the right within a line, and lines (including empty
    // ones) are evenly spaced downward.
    [WinFormsTheory]
    [MemberData(nameof(HardLineBreaks_TestData))]
    public void TextBoxBase_HardLineBreaks_PositionsRoundTrip(bool richTextBox, string[] lines)
    {
        using TextBoxBase control = CreateMultilineControl(richTextBox, lines, wordWrap: false);
        int[] lineStarts = GetExpectedLineStarts(lines, LineBreakLength(richTextBox));
        Point origin = control.GetPositionFromCharIndex(0);

        // An empty line's start is the line break that ends it. A TextBox has no position for the end of
        // its text, so a trailing empty line can only be measured on a RichTextBox.
        bool HasLineStartPosition(int line) => richTextBox || lineStarts[line] < control.Text.Length;

        // The spacing between the first two lines; every following line must keep it.
        int lineHeight = HasLineStartPosition(1) ? control.GetPositionFromCharIndex(lineStarts[1]).Y - origin.Y : 0;
        if (HasLineStartPosition(1))
        {
            lineHeight.Should().BeGreaterThan(0);
        }

        for (int line = 0; line < lines.Length; line++)
        {
            if (HasLineStartPosition(line))
            {
                Point lineStart = control.GetPositionFromCharIndex(lineStarts[line]);
                lineStart.Should().Be(new Point(origin.X, origin.Y + line * lineHeight), $"line {line} starts at index {lineStarts[line]}");
            }

            int? previousX = null;
            for (int index = lineStarts[line]; index < lineStarts[line] + lines[line].Length; index++)
            {
                Point position = control.GetPositionFromCharIndex(index);

                // Points outside the client area are clamped, so only an inside point proves the round trip.
                control.ClientRectangle.Contains(position).Should().BeTrue($"position {position} of index {index}");
                control.GetCharIndexFromPosition(position).Should().Be(index, $"position {position} of index {index}");
                position.Y.Should().Be(origin.Y + line * lineHeight, $"index {index} is on line {line}");
                if (previousX is int x)
                {
                    position.X.Should().BeGreaterThan(x);
                }

                previousX = position.X;
            }
        }
    }

    // A point to the right of the last line, or below the text, hits the last line. Past the end of that
    // line, or on the empty line after a trailing line break, there is no character, so the last character
    // is returned instead of an index past the end of the text.
    [WinFormsTheory]
    [MemberData(nameof(HardLineBreaks_TestData))]
    public void TextBoxBase_GetCharIndexFromPosition_PastEndOfText_ReturnsLastCharIndex(bool richTextBox, string[] lines)
    {
        using TextBoxBase control = CreateMultilineControl(richTextBox, lines, wordWrap: false);
        int[] lineStarts = GetExpectedLineStarts(lines, LineBreakLength(richTextBox));
        int lastIndex = control.Text.Length - 1;
        Size clientSize = control.ClientSize;
        int textLeft = control.GetPositionFromCharIndex(0).X;

        // A TextBox has no position for the start of an empty last line, so measure the last line with the
        // same text plus a visible character appended to it.
        string[] linesWithAppendedChar = [.. lines[..^1], lines[^1] + "x"];
        using TextBoxBase appended = CreateMultilineControl(richTextBox, linesWithAppendedChar, wordWrap: false);
        Point afterLastLine = appended.GetPositionFromCharIndex(lineStarts[^1] + lines[^1].Length);
        if (lines[^1].Length > 0)
        {
            afterLastLine.Y.Should().Be(control.GetPositionFromCharIndex(lastIndex).Y);
        }

        // Right of the last line's text, at that line's own height and inside the client area.
        Point rightOfLastLine = new(clientSize.Width - 2, afterLastLine.Y);
        rightOfLastLine.X.Should().BeGreaterThan(afterLastLine.X);
        control.ClientRectangle.Contains(rightOfLastLine).Should().BeTrue();
        int rightOfLastLineIndex = control.GetCharIndexFromPosition(rightOfLastLine);
        rightOfLastLineIndex.Should().Be(lastIndex);
        if (lines[^1].Length > 0)
        {
            control.GetLineFromCharIndex(rightOfLastLineIndex).Should().Be(lines.Length - 1);
        }

        // The same height at the left margin hits the start of the last line, which shows the point above is
        // on the last line even when that line is empty and its result is the preceding line break.
        control.GetCharIndexFromPosition(new Point(textLeft, afterLastLine.Y)).Should().Be(Math.Min(lineStarts[^1], lastIndex));

        // At the same right edge but on the first line's height, the hit stays on the first line, past its text.
        int firstLineY = control.GetPositionFromCharIndex(0).Y;
        afterLastLine.Y.Should().BeGreaterThan(firstLineY);
        int rightOfFirstLineIndex = control.GetCharIndexFromPosition(new Point(clientSize.Width - 2, firstLineY));
        rightOfFirstLineIndex.Should().BeGreaterThanOrEqualTo(lines[0].Length);
        control.GetLineFromCharIndex(rightOfFirstLineIndex).Should().Be(0);

        control.GetCharIndexFromPosition(new Point(clientSize.Width - 2, clientSize.Height - 2)).Should().Be(lastIndex);
        control.GetCharIndexFromPosition(new Point(textLeft, clientSize.Height - 2))
            .Should().Be(Math.Min(lineStarts[^1], lastIndex));
        control.GetCharIndexFromPosition(Point.Empty).Should().Be(0);
    }

    // A TextBox has no character position at or past the end of its text, nor before its start.
    [WinFormsTheory]
    [MemberData(nameof(LineSets_TestData))]
    public void TextBox_GetPositionFromCharIndex_OutsideText_ReturnsEmpty(string[] lines)
    {
        using TextBoxBase control = CreateMultilineControl(richTextBox: false, lines, wordWrap: false);
        int length = control.Text.Length;

        control.GetPositionFromCharIndex(length).Should().Be(Point.Empty);
        control.GetPositionFromCharIndex(length + 1).Should().Be(Point.Empty);
        control.GetPositionFromCharIndex(-1).Should().Be(Point.Empty);
    }

    // A RichTextBox reports the end of its text as the position just after the last character, or the
    // start of the empty last line after a trailing line break, which is where an appended character
    // would be drawn. Hit-testing that position returns the last character. Indices past the end of the
    // text or before its start have no position.
    [WinFormsTheory]
    [MemberData(nameof(LineSets_TestData))]
    public void RichTextBox_GetPositionFromCharIndex_EndOfText_ReturnsPositionAfterLastChar(string[] lines)
    {
        using TextBoxBase control = CreateMultilineControl(richTextBox: true, lines, wordWrap: false);
        int[] lineStarts = GetExpectedLineStarts(lines, LineBreakLength(richTextBox: true));
        int length = control.Text.Length;

        Point endPosition = control.GetPositionFromCharIndex(length);
        if (lines[^1].Length > 0)
        {
            Point lastCharPosition = control.GetPositionFromCharIndex(length - 1);
            endPosition.Y.Should().Be(lastCharPosition.Y);
            endPosition.X.Should().BeGreaterThan(lastCharPosition.X);
        }
        else
        {
            endPosition.X.Should().Be(control.GetPositionFromCharIndex(0).X);
            endPosition.Y.Should().BeGreaterThan(control.GetPositionFromCharIndex(lineStarts[^2]).Y);
        }

        control.ClientRectangle.Contains(endPosition).Should().BeTrue();
        control.GetCharIndexFromPosition(endPosition).Should().Be(length - 1);
        control.GetPositionFromCharIndex(length + 1).Should().Be(Point.Empty);
        control.GetPositionFromCharIndex(-1).Should().Be(Point.Empty);

        // The end of the text is exactly where a visible character appended to the same text would be drawn.
        string[] linesWithAppendedChar = [.. lines[..^1], lines[^1] + "x"];
        using TextBoxBase appended = CreateMultilineControl(richTextBox: true, linesWithAppendedChar, wordWrap: false);
        endPosition.Should().Be(appended.GetPositionFromCharIndex(length));
    }

    // An empty multiline control has a single line that starts at index 0, and every point maps to index 0.
    // A TextBox has no position for index 0; a RichTextBox reports its caret origin, which is where the
    // first character of a non-empty RichTextBox is drawn.
    [WinFormsTheory]
    [MemberData(nameof(ControlKinds))]
    public void TextBoxBase_EmptyMultiline_MapsToFirstLineAndIndex(bool richTextBox)
    {
        using TextBoxBase control = CreateMultilineControl(richTextBox, [string.Empty], wordWrap: false);

        control.GetFirstCharIndexFromLine(0).Should().Be(0);
        control.GetFirstCharIndexFromLine(1).Should().Be(-1);
        control.GetLineFromCharIndex(0).Should().Be(0);
        control.GetCharIndexFromPosition(Point.Empty).Should().Be(0);
        control.GetCharIndexFromPosition(new Point(50, 50)).Should().Be(0);
        control.GetFirstCharIndexOfCurrentLine().Should().Be(0);

        Point position = control.GetPositionFromCharIndex(0);
        if (richTextBox)
        {
            using TextBoxBase nonEmpty = CreateMultilineControl(richTextBox: true, ["a"], wordWrap: false);
            position.Should().Be(nonEmpty.GetPositionFromCharIndex(0));
            control.GetCharIndexFromPosition(position).Should().Be(0);
        }
        else
        {
            position.Should().Be(Point.Empty);
        }
    }

    // The first character of the caret's line follows the caret as it moves between lines.
    [WinFormsTheory]
    [MemberData(nameof(ControlKinds))]
    public void TextBoxBase_GetFirstCharIndexOfCurrentLine_FollowsCaret(bool richTextBox)
    {
        string[] lines = ["ab", "cde", "f"];
        using TextBoxBase control = CreateMultilineControl(richTextBox, lines, wordWrap: false);
        int[] lineStarts = GetExpectedLineStarts(lines, LineBreakLength(richTextBox));

        for (int line = 0; line < lines.Length; line++)
        {
            control.SelectionStart = lineStarts[line] + lines[line].Length;
            control.GetFirstCharIndexOfCurrentLine().Should().Be(lineStarts[line], $"caret on line {line}");
        }
    }

    // For a TextBox, a negative character index asks for the line that contains the caret.
    [WinFormsFact]
    public void TextBox_GetLineFromCharIndex_NegativeIndex_ReturnsCaretLine()
    {
        string[] lines = ["ab", "cde", "f"];
        using TextBoxBase control = CreateMultilineControl(richTextBox: false, lines, wordWrap: false);
        int[] lineStarts = GetExpectedLineStarts(lines, LineBreakLength(richTextBox: false));

        for (int line = 0; line < lines.Length; line++)
        {
            control.SelectionStart = lineStarts[line] + 1;
            control.GetLineFromCharIndex(-1).Should().Be(line, $"caret on line {line}");
        }
    }

    private static TextBoxBase CreateMultilineControl(bool richTextBox, string[] lines, bool wordWrap)
    {
        TextBoxBase control = richTextBox ? new RichTextBox() : new TextBox();
        control.Multiline = true;
        control.WordWrap = wordWrap;

        // Size the text area in font units so every line of the short test texts is visible at any font size.
        control.ClientSize = new Size(control.Font.Height * 20, control.Font.Height * 8);
        control.Text = string.Join(richTextBox ? "\n" : "\r\n", lines);

        // Create the native control so queries reach it and ClientSize reflects the actual client rectangle.
        _ = control.Handle;
        return control;
    }

    // TextBox stores a hard line break as "\r\n"; RichTextBox stores it as a single character.
    private static int LineBreakLength(bool richTextBox) => richTextBox ? 1 : 2;

    private static int[] GetExpectedLineStarts(string[] lines, int lineBreakLength)
    {
        int[] starts = new int[lines.Length];
        for (int i = 1; i < lines.Length; i++)
        {
            starts[i] = starts[i - 1] + lines[i - 1].Length + lineBreakLength;
        }

        return starts;
    }
}
