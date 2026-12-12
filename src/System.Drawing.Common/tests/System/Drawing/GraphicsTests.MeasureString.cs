// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

public partial class GraphicsTests
{
    private const string MeasureSingleLineText = "Hello World";
    private const string MeasureWrappingText = "one two three four five six seven eight nine ten";

    // Fonts are sized in pixels and the page unit is pinned to pixels so that measurements do not depend on
    // the device resolution. Assertions compare measurements with each other rather than with absolute metrics.
    private static Font CreateMeasureFont() => new("Arial", 16, GraphicsUnit.Pixel);

    private static Graphics CreateMeasureGraphics(Bitmap bitmap)
    {
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        return graphics;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void MeasureString_FittedOverload_NullOrEmptyText_ReturnsEmptyWithZeroCounts(string? text)
    {
        // Scenario: measuring no text through the overload that reports fitted characters and lines returns an
        // empty size and zero counts, even with a null font, for both the string and span forms.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();

        SizeF size = graphics.MeasureString(text, font, new SizeF(100, 100), null, out int charactersFitted, out int linesFilled);
        size.Should().Be(SizeF.Empty);
        charactersFitted.Should().Be(0);
        linesFilled.Should().Be(0);

        size = graphics.MeasureString(text.AsSpan(), font, new SizeF(100, 100), null, out charactersFitted, out linesFilled);
        size.Should().Be(SizeF.Empty);
        charactersFitted.Should().Be(0);
        linesFilled.Should().Be(0);

        size = graphics.MeasureString(text, null!, new SizeF(100, 100), null, out charactersFitted, out linesFilled);
        size.Should().Be(SizeF.Empty);
        charactersFitted.Should().Be(0);
        linesFilled.Should().Be(0);

        size = graphics.MeasureString(text.AsSpan(), null!, new SizeF(100, 100), null, out charactersFitted, out linesFilled);
        size.Should().Be(SizeF.Empty);
        charactersFitted.Should().Be(0);
        linesFilled.Should().Be(0);
    }

    [Fact]
    public void MeasureString_FittedOverload_NullFont_ThrowsArgumentNullException()
    {
        // Scenario: measuring non-empty text through the fitted overload requires a font.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);

        Assert.Throws<ArgumentNullException>(
            "font",
            () => graphics.MeasureString("a", null!, new SizeF(100, 100), null, out _, out _));
        Assert.Throws<ArgumentNullException>(
            "font",
            () => graphics.MeasureString("a".AsSpan(), null!, new SizeF(100, 100), null, out _, out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeasureString_FittedOverload_UnboundedLayout_FitsAllCharactersOnOneLine(bool useSpan)
    {
        // Scenario: with no layout limit, all characters fit on a single line, and the reported size matches
        // the simple overload that takes only text and font.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();

        SizeF expected = graphics.MeasureString(MeasureSingleLineText, font);
        SizeF size = useSpan
            ? graphics.MeasureString(MeasureSingleLineText.AsSpan(), font, SizeF.Empty, null, out int charactersFitted, out int linesFilled)
            : graphics.MeasureString(MeasureSingleLineText, font, SizeF.Empty, null, out charactersFitted, out linesFilled);

        size.Should().Be(expected);
        size.Width.Should().BeGreaterThan(0);
        size.Height.Should().BeGreaterThan(0);
        charactersFitted.Should().Be(MeasureSingleLineText.Length);
        linesFilled.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeasureString_FittedOverload_NarrowWidth_WrapsAllCharactersOntoMultipleLines(bool useSpan)
    {
        // Scenario: a layout narrower than the text but tall enough for everything wraps the words onto several
        // lines, keeps the width within the layout, fits every character and grows the height with each line
        // (each wrapped line adds less than a standalone measurement, which includes extra padding).
        // The integer width overload must agree with the equivalent size-based layout.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();

        SizeF singleLine = graphics.MeasureString(MeasureWrappingText, font);
        int width = (int)(singleLine.Width / 3);
        SizeF layout = new(width, 999999);

        SizeF size = useSpan
            ? graphics.MeasureString(MeasureWrappingText.AsSpan(), font, layout, null, out int charactersFitted, out int linesFilled)
            : graphics.MeasureString(MeasureWrappingText, font, layout, null, out charactersFitted, out linesFilled);

        charactersFitted.Should().Be(MeasureWrappingText.Length);
        linesFilled.Should().BeGreaterThanOrEqualTo(3);
        size.Width.Should().BeGreaterThan(0);
        size.Width.Should().BeLessThanOrEqualTo(width);
        size.Height.Should().BeGreaterThan(singleLine.Height * (linesFilled - 1));
        size.Height.Should().BeLessThanOrEqualTo(singleLine.Height * linesFilled);

        SizeF widthOverload = useSpan
            ? graphics.MeasureString(MeasureWrappingText.AsSpan(), font, width)
            : graphics.MeasureString(MeasureWrappingText, font, width);
        widthOverload.Should().Be(size);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeasureString_FittedOverload_PartialLineHeight_LineLimitExcludesPartialLine(bool useSpan)
    {
        // Scenario: when the layout height holds two and a half lines, the default layout includes the partially
        // visible third line, while LineLimit keeps only the two whole lines and therefore fits fewer characters.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();

        SizeF singleLine = graphics.MeasureString(MeasureWrappingText, font);
        float width = (int)(singleLine.Width / 3);
        SizeF layout = new(width, singleLine.Height * 2.5f);

        // Precondition: the text wraps onto at least three lines at this width.
        graphics.MeasureString(MeasureWrappingText, font, new SizeF(width, 999999), null, out _, out int allLines);
        allLines.Should().BeGreaterThanOrEqualTo(3);

        using StringFormat lineLimit = new() { FormatFlags = StringFormatFlags.LineLimit };

        SizeF partial = useSpan
            ? graphics.MeasureString(MeasureWrappingText.AsSpan(), font, layout, null, out int partialCharacters, out int partialLines)
            : graphics.MeasureString(MeasureWrappingText, font, layout, null, out partialCharacters, out partialLines);
        SizeF whole = useSpan
            ? graphics.MeasureString(MeasureWrappingText.AsSpan(), font, layout, lineLimit, out int wholeCharacters, out int wholeLines)
            : graphics.MeasureString(MeasureWrappingText, font, layout, lineLimit, out wholeCharacters, out wholeLines);

        partialLines.Should().Be(3);
        wholeLines.Should().Be(2);
        wholeCharacters.Should().BeGreaterThan(0);
        wholeCharacters.Should().BeLessThan(partialCharacters);
        partialCharacters.Should().BeLessThanOrEqualTo(MeasureWrappingText.Length);
        whole.Height.Should().BeLessThanOrEqualTo(layout.Height);
        whole.Height.Should().BeLessThan(partial.Height);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeasureString_FittedOverload_NoWrap_KeepsTextOnOneLine(bool useSpan)
    {
        // Scenario: with NoWrap, a narrow layout no longer wraps; the text stays on a single line of normal
        // height and only the characters that fit the width are reported.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();
        using StringFormat noWrap = new() { FormatFlags = StringFormatFlags.NoWrap };

        SizeF singleLine = graphics.MeasureString(MeasureWrappingText, font);
        SizeF layout = new((int)(singleLine.Width / 3), 999999);

        SizeF size = useSpan
            ? graphics.MeasureString(MeasureWrappingText.AsSpan(), font, layout, noWrap, out int charactersFitted, out int linesFilled)
            : graphics.MeasureString(MeasureWrappingText, font, layout, noWrap, out charactersFitted, out linesFilled);

        linesFilled.Should().Be(1);
        charactersFitted.Should().BeGreaterThan(0);
        charactersFitted.Should().BeLessThan(MeasureWrappingText.Length);
        size.Width.Should().BeGreaterThan(0);
        size.Width.Should().BeLessThanOrEqualTo(layout.Width);
        size.Height.Should().BeApproximately(singleLine.Height, 1.0f);
    }

    [Theory]
    [InlineData("First\nSecond", false)]
    [InlineData("First\nSecond", true)]
    [InlineData("First\r\nSecond", false)]
    [InlineData("First\r\nSecond", true)]
    public void MeasureString_FittedOverload_ExplicitLineBreak_CountsTwoLines(string text, bool useSpan)
    {
        // Scenario: an explicit line break produces two lines even with an unbounded layout, every character
        // (including the break) is reported as fitted and the height grows beyond one line but not past two.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();

        SizeF oneLine = graphics.MeasureString("First", font);
        SizeF size = useSpan
            ? graphics.MeasureString(text.AsSpan(), font, SizeF.Empty, null, out int charactersFitted, out int linesFilled)
            : graphics.MeasureString(text, font, SizeF.Empty, null, out charactersFitted, out linesFilled);

        linesFilled.Should().Be(2);
        charactersFitted.Should().Be(text.Length);
        size.Height.Should().BeGreaterThan(oneLine.Height);
        size.Height.Should().BeLessThanOrEqualTo(oneLine.Height * 2);
    }

    [Theory]
    [InlineData(0f, 1000f)]
    [InlineData(-1f, 1000f)]
    [InlineData(-20f, -20f)]
    [InlineData(float.MinValue, float.MinValue)]
    public void MeasureString_NonPositiveLayoutDimensions_MeasureAsUnbounded(float width, float height)
    {
        // Scenario: a non-positive layout width does not wrap text whose height is not limited, and a layout with
        // both dimensions non-positive is unbounded, so the text is measured as a single unconstrained line.
        // (A negative width combined with a height that cuts the text off yields an empty size in GDI+.)
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();

        SizeF expected = graphics.MeasureString(MeasureWrappingText, font, SizeF.Empty, null, out int expectedCharacters, out int expectedLines);
        expectedCharacters.Should().Be(MeasureWrappingText.Length);
        expectedLines.Should().Be(1);

        SizeF layout = new(width, height);
        SizeF size = graphics.MeasureString(MeasureWrappingText, font, layout, null, out int charactersFitted, out int linesFilled);
        size.Should().Be(expected);
        charactersFitted.Should().Be(expectedCharacters);
        linesFilled.Should().Be(expectedLines);

        graphics.MeasureString(MeasureWrappingText.AsSpan(), font, layout).Should().Be(expected);
        graphics.MeasureString(MeasureWrappingText, font, layout).Should().Be(expected);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void MeasureString_NonPositiveLayoutHeight_StillWrapsToWidth(float height)
    {
        // Scenario: a zero or negative layout height removes only the height limit; a positive narrow width still
        // wraps the text exactly as it does with a very tall layout of the same width.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();

        float width = (int)(graphics.MeasureString(MeasureWrappingText, font).Width / 3);
        SizeF expected = graphics.MeasureString(MeasureWrappingText, font, new SizeF(width, 999999), null, out int expectedCharacters, out int expectedLines);
        expectedCharacters.Should().Be(MeasureWrappingText.Length);
        expectedLines.Should().BeGreaterThanOrEqualTo(3);

        SizeF size = graphics.MeasureString(MeasureWrappingText, font, new SizeF(width, height), null, out int charactersFitted, out int linesFilled);
        size.Should().Be(expected);
        charactersFitted.Should().Be(expectedCharacters);
        linesFilled.Should().Be(expectedLines);
    }

    [Fact]
    public void MeasureString_ZeroLayoutWidth_StillLimitedByHeight()
    {
        // Scenario: a zero layout width removes only the width limit; a positive height of two and a half lines
        // still limits text with four explicit lines, exactly as it does with a very wide layout.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();

        const string Text = "One\nTwo\nThree\nFour";
        float height = graphics.MeasureString("One", font).Height * 2.5f;
        SizeF expected = graphics.MeasureString(Text, font, new SizeF(999999, height), null, out int expectedCharacters, out int expectedLines);
        expectedLines.Should().BeInRange(2, 3);
        expectedCharacters.Should().BeLessThan(Text.Length);

        SizeF size = graphics.MeasureString(Text, font, new SizeF(0, height), null, out int charactersFitted, out int linesFilled);
        size.Should().Be(expected);
        charactersFitted.Should().Be(expectedCharacters);
        linesFilled.Should().Be(expectedLines);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(10.5f, 20.25f)]
    [InlineData(-100f, -50f)]
    public void MeasureString_Origin_DoesNotAffectMeasuredSize(float x, float y)
    {
        // Scenario: the origin overload measures text without a layout limit, so its result is independent of
        // where the text starts and matches measuring with an empty layout size. A vertical format is used so
        // that the result also proves the format is honored rather than ignored.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();
        using StringFormat vertical = new() { FormatFlags = StringFormatFlags.DirectionVertical };

        SizeF unformatted = graphics.MeasureString(MeasureWrappingText, font);
        SizeF expected = graphics.MeasureString(MeasureWrappingText, font, SizeF.Empty, vertical);
        expected.Should().NotBe(unformatted);
        PointF origin = new(x, y);

        graphics.MeasureString(MeasureWrappingText, font, origin, vertical).Should().Be(expected);
        graphics.MeasureString(MeasureWrappingText.AsSpan(), font, origin, vertical).Should().Be(expected);
        graphics.MeasureString(MeasureWrappingText, font, origin, null).Should().Be(unformatted);
        graphics.MeasureString(MeasureWrappingText.AsSpan(), font, origin, null).Should().Be(unformatted);
    }

    [Fact]
    public void MeasureString_SpanSlice_MatchesEquivalentString()
    {
        // Scenario: every span overload measures only the characters inside the span, so a slice of a longer
        // buffer measures exactly like a string holding the same characters. A NoWrap format, which changes the
        // wrapped result, shows that the formatted overloads pass the format through.
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = CreateMeasureGraphics(bitmap);
        using Font font = CreateMeasureFont();
        using StringFormat noWrap = new() { FormatFlags = StringFormatFlags.NoWrap };

        string text = MeasureWrappingText;
        ReadOnlySpan<char> slice = $"[[{text}]]".AsSpan(2, text.Length);
        int width = (int)(graphics.MeasureString(text, font).Width / 3);
        SizeF layout = new(width, 999999);
        PointF origin = new(5, 5);

        graphics.MeasureString(text, font, width, noWrap).Should().NotBe(graphics.MeasureString(text, font, width));
        graphics.MeasureString(text, font, width, noWrap).Should().Be(graphics.MeasureString(text, font, layout, noWrap));

        graphics.MeasureString(slice, font).Should().Be(graphics.MeasureString(text, font));
        graphics.MeasureString(slice, font, layout).Should().Be(graphics.MeasureString(text, font, layout));
        graphics.MeasureString(slice, font, layout, noWrap).Should().Be(graphics.MeasureString(text, font, layout, noWrap));
        graphics.MeasureString(slice, font, width).Should().Be(graphics.MeasureString(text, font, width));
        graphics.MeasureString(slice, font, width, noWrap).Should().Be(graphics.MeasureString(text, font, width, noWrap));
        graphics.MeasureString(slice, font, origin, noWrap).Should().Be(graphics.MeasureString(text, font, origin, noWrap));

        SizeF spanSize = graphics.MeasureString(slice, font, layout, null, out int spanCharacters, out int spanLines);
        SizeF stringSize = graphics.MeasureString(text, font, layout, null, out int stringCharacters, out int stringLines);
        spanSize.Should().Be(stringSize);
        spanCharacters.Should().Be(stringCharacters);
        spanLines.Should().Be(stringLines);
        spanLines.Should().BeGreaterThan(1);

        spanSize = graphics.MeasureString(slice, font, layout, noWrap, out spanCharacters, out spanLines);
        stringSize = graphics.MeasureString(text, font, layout, noWrap, out stringCharacters, out stringLines);
        spanSize.Should().Be(stringSize);
        spanCharacters.Should().Be(stringCharacters);
        spanLines.Should().Be(stringLines);
        spanLines.Should().Be(1);
    }
}
