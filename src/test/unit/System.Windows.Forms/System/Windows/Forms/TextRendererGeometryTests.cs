// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Windows.Forms.Metafiles;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies where <see cref="TextRenderer"/> places text and how its measurements relate to what it draws.
///  Text is drawn into an offscreen enhanced metafile and the recorded text-out records are inspected. Expected
///  positions are derived from <see cref="TextRenderer.MeasureText(IDeviceContext, string?, Font?, Size, TextFormatFlags)"/>
///  on the same kind of device context, so the assertions don't depend on specific font metrics.
/// </summary>
public class TextRendererGeometryTests
{
    private const string Sample = "Acrylic";
    private static readonly Size s_unbounded = new(int.MaxValue, int.MaxValue);

    // Every Point overload anchors the top-left of the text at the given point. Without flags the default glyph
    // overhang padding is applied, flags passed to an overload are honored (NoPadding puts the text exactly at
    // the point), and a back color passed to an overload paints an opaque background in that color.
    [WinFormsTheory]
    [InlineData("String")]
    [InlineData("Span")]
    [InlineData("StringBackColor")]
    [InlineData("SpanBackColor")]
    [InlineData("StringFlags")]
    [InlineData("SpanFlags")]
    [InlineData("StringBackColorFlags")]
    [InlineData("SpanBackColorFlags")]
    public void TextRenderer_DrawText_PointOverload_AnchorsTextAtPoint(string overload)
    {
        Font font = SystemFonts.DefaultFont;
        Point origin = SingleText(DrawAndCapture(dc =>
            TextRenderer.DrawText(dc, Sample, font, Point.Empty, Color.Red, TextFormatFlags.Default))).Reference;

        Assert.Equal(0, origin.Y);
        Assert.True(origin.X > 0, "Default flags pad the left side of the text.");

        Point pt = new(7, 11);
        RecordedText drawn = SingleText(DrawAndCapture(dc => DrawAtPoint(overload, dc, font, pt)));

        Assert.Equal(Sample, drawn.Text);
        Point expected = overload.EndsWith("Flags", StringComparison.Ordinal)
            ? pt
            : new Point(origin.X + pt.X, origin.Y + pt.Y);
        Assert.Equal(expected, drawn.Reference);
        AssertBackground(overload, drawn);
    }

    // Rectangle overloads without formatting flags center the text both horizontally and vertically, which is
    // the same as passing HorizontalCenter | VerticalCenter, and is not where left or right aligned text goes.
    // A back color passed to an overload paints an opaque background in that color.
    [WinFormsTheory]
    [InlineData("String")]
    [InlineData("Span")]
    [InlineData("StringBackColor")]
    [InlineData("SpanBackColor")]
    public void TextRenderer_DrawText_RectangleOverloadWithoutFlags_CentersTextInBounds(string overload)
    {
        Font font = SystemFonts.DefaultFont;
        Size measured = Measure(Sample, font, s_unbounded, TextFormatFlags.Default);
        Rectangle bounds = new(5, 9, measured.Width * 3, measured.Height * 4);

        RecordedText drawn = SingleText(DrawAndCapture(dc => DrawInRectangle(overload, dc, font, bounds)));
        Point center = SingleText(DrawAndCapture(dc => TextRenderer.DrawText(
            dc, Sample, font, bounds, Color.Red, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter))).Reference;
        Point left = SingleText(DrawAndCapture(dc => TextRenderer.DrawText(
            dc, Sample, font, bounds, Color.Red, TextFormatFlags.VerticalCenter))).Reference;
        Point right = SingleText(DrawAndCapture(dc => TextRenderer.DrawText(
            dc, Sample, font, bounds, Color.Red, TextFormatFlags.Right | TextFormatFlags.VerticalCenter))).Reference;

        Assert.Equal(Sample, drawn.Text);
        Assert.Equal(center, drawn.Reference);
        Assert.Equal(bounds.Y + bounds.Height / 2 - measured.Height / 2, drawn.Reference.Y);
        Assert.True(left.X < drawn.Reference.X && drawn.Reference.X < right.X);
        Assert.InRange((drawn.Reference.X - left.X) - (right.X - drawn.Reference.X), -1, 1);
        AssertBackground(overload, drawn);
    }

    // GDI only vertically aligns single-line text, so TextRenderer positions multiline text itself: centered or
    // bottom aligned within the bounds when the block fits, and pinned to the top of the bounds when it doesn't.
    [WinFormsTheory]
    [InlineData(TextFormatFlags.Top, true)]
    [InlineData(TextFormatFlags.VerticalCenter, true)]
    [InlineData(TextFormatFlags.Bottom, true)]
    [InlineData(TextFormatFlags.VerticalCenter, false)]
    [InlineData(TextFormatFlags.Bottom, false)]
    public void TextRenderer_DrawText_MultilineVerticalAlignment_PositionsTextBlock(TextFormatFlags alignment, bool fits)
    {
        Font font = SystemFonts.DefaultFont;
        int lineHeight = Measure("One", font, s_unbounded, TextFormatFlags.Default).Height;
        Size block = Measure("One\r\nTwo", font, s_unbounded, TextFormatFlags.Default);
        Assert.Equal(2 * lineHeight, block.Height);

        Rectangle bounds = new(3, 10, block.Width * 2, fits ? block.Height * 3 : block.Height - 1);
        RecordedText[] drawn = DrawAndCapture(dc =>
            TextRenderer.DrawText(dc, "One\r\nTwo", font, bounds, Color.Red, alignment));

        int expectedTop = !fits
            ? bounds.Y
            : alignment switch
            {
                TextFormatFlags.VerticalCenter => bounds.Y + bounds.Height / 2 - block.Height / 2,
                TextFormatFlags.Bottom => bounds.Bottom - block.Height,
                _ => bounds.Y
            };

        Assert.Equal(new[] { "One", "Two" }, drawn.Select(r => r.Text));
        Assert.Equal(expectedTop, drawn[0].Reference.Y);
        Assert.Equal(expectedTop + lineHeight, drawn[1].Reference.Y);
        Assert.Equal(drawn[0].Reference.X, drawn[1].Reference.X);
    }

    // Single-line text is vertically aligned within taller bounds: top, center and bottom alignment place the
    // line at distinct, evenly spaced positions with the bottom of the line on the bottom of the bounds.
    // Vertical alignment doesn't change the unbounded single-line measurement.
    [WinFormsFact]
    public void TextRenderer_DrawText_SingleLineVerticalAlignment_UsesAvailableHeight()
    {
        Font font = SystemFonts.DefaultFont;
        Size measured = Measure(Sample, font, s_unbounded, TextFormatFlags.SingleLine);
        Assert.Equal(measured, Measure(Sample, font, s_unbounded, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter));
        Assert.Equal(measured, Measure(Sample, font, s_unbounded, TextFormatFlags.SingleLine | TextFormatFlags.Bottom));

        Rectangle bounds = new(3, 10, measured.Width * 2, measured.Height * 3);

        int TopOf(TextFormatFlags alignment) => SingleText(DrawAndCapture(dc => TextRenderer.DrawText(
            dc, Sample, font, bounds, Color.Red, TextFormatFlags.SingleLine | alignment))).Reference.Y;

        int top = TopOf(TextFormatFlags.Top);
        int center = TopOf(TextFormatFlags.VerticalCenter);
        int bottom = TopOf(TextFormatFlags.Bottom);

        Assert.Equal(bounds.Y, top);
        Assert.Equal(bounds.Bottom - measured.Height, bottom);
        Assert.True(top < center && center < bottom);
        Assert.InRange((center - top) - (bottom - center), -1, 1);
    }

    // The font passed in controls both measurement and rendering: each drawn line starts exactly one measured
    // line height below the previous one, the measured block is that many lines tall and as wide as the widest
    // line, and single-line formatting keeps all of the text on one measured line.
    [WinFormsTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void TextRenderer_DrawText_Multiline_LinePitchMatchesMeasuredLineHeight(int scale)
    {
        Font defaultFont = SystemFonts.DefaultFont;
        using Font font = new(defaultFont.FontFamily, defaultFont.Size * scale);
        string[] lines = ["One", "Two", "Three"];
        string text = string.Join("\r\n", lines);

        int lineHeight = Measure("One", font, s_unbounded, TextFormatFlags.Default).Height;
        Size block = Measure(text, font, s_unbounded, TextFormatFlags.Default);
        int widestLine = lines.Max(line => Measure(line, font, s_unbounded, TextFormatFlags.Default).Width);
        if (scale > 1)
        {
            Assert.True(lineHeight > Measure("One", defaultFont, s_unbounded, TextFormatFlags.Default).Height);
        }

        Assert.Equal(new Size(widestLine, lines.Length * lineHeight), block);
        Assert.Equal(lineHeight, Measure(text, font, s_unbounded, TextFormatFlags.SingleLine).Height);

        Point pt = new(4, 6);
        RecordedText[] drawn = DrawAndCapture(dc =>
            TextRenderer.DrawText(dc, text, font, pt, Color.Red, TextFormatFlags.Default));

        Assert.Equal(lines, drawn.Select(r => r.Text));
        for (int i = 0; i < drawn.Length; i++)
        {
            Assert.Equal(new Point(drawn[0].Reference.X, pt.Y + i * lineHeight), drawn[i].Reference);
        }
    }

    // Bounds sized exactly to the measured text leave no slack, so every horizontal and vertical alignment puts
    // the text in the same place. This holds for each padding option, for mnemonic and right-to-left text and for
    // multiline text, and none of the text is truncated.
    [WinFormsTheory]
    [InlineData("Sparkling Cider", TextFormatFlags.SingleLine)]
    [InlineData("Sparkling Cider", TextFormatFlags.SingleLine | TextFormatFlags.LeftAndRightPadding)]
    [InlineData("Sparkling Cider", TextFormatFlags.SingleLine | TextFormatFlags.NoPadding)]
    [InlineData("&Sparkling Cider", TextFormatFlags.SingleLine)]
    [InlineData("Sparkling Cider", TextFormatFlags.SingleLine | TextFormatFlags.RightToLeft)]
    [InlineData("Sparkling\r\nCider", TextFormatFlags.Default)]
    [InlineData("Sparkling\r\nCider", TextFormatFlags.NoPadding)]
    public void TextRenderer_DrawText_BoundsOfMeasuredSize_AllAlignmentsCoincide(string text, TextFormatFlags flags)
    {
        Font font = SystemFonts.DefaultFont;
        Size measured = Measure(text, font, s_unbounded, flags);
        if (flags.HasFlag(TextFormatFlags.RightToLeft))
        {
            Assert.Equal(Measure(text, font, s_unbounded, flags & ~TextFormatFlags.RightToLeft), measured);
        }

        Rectangle bounds = new(new Point(13, 17), measured);
        string expectedText = text.Replace("&", string.Empty).Replace("\r\n", string.Empty);
        TextFormatFlags[] horizontal = [TextFormatFlags.Left, TextFormatFlags.HorizontalCenter, TextFormatFlags.Right];
        TextFormatFlags[] vertical = [TextFormatFlags.Top, TextFormatFlags.VerticalCenter, TextFormatFlags.Bottom];
        int? expectedX = null;

        foreach (TextFormatFlags h in horizontal)
        {
            foreach (TextFormatFlags v in vertical)
            {
                RecordedText[] drawn = DrawAndCapture(dc =>
                    TextRenderer.DrawText(dc, text, font, bounds, Color.Red, flags | h | v));

                Assert.Equal(expectedText, string.Concat(drawn.Select(r => r.Text)));
                Assert.Equal(bounds.Y, drawn.Min(r => r.Reference.Y));

                int x = drawn.Min(r => r.Reference.X);
                expectedX ??= x;
                Assert.Equal(expectedX, x);
            }
        }

        if (flags.HasFlag(TextFormatFlags.NoPadding))
        {
            Assert.Equal(bounds.X, expectedX);
        }
        else
        {
            Assert.True(expectedX > bounds.X, "Padded text starts after the left edge of the bounds.");
        }
    }

    // The measured width is exactly the narrowest width that shows the whole string: at that width end ellipsis
    // leaves the text alone, and one pixel narrower the text is truncated with an ellipsis that still fits.
    [WinFormsTheory]
    [InlineData(TextFormatFlags.Default)]
    [InlineData(TextFormatFlags.LeftAndRightPadding)]
    [InlineData(TextFormatFlags.NoPadding)]
    public void TextRenderer_DrawText_EndEllipsis_TruncatesOnlyBelowMeasuredWidth(TextFormatFlags padding)
    {
        const string Text = "Sparkling Cider";
        Font font = SystemFonts.DefaultFont;
        TextFormatFlags flags = padding | TextFormatFlags.SingleLine;
        Size measured = Measure(Text, font, s_unbounded, flags);

        RecordedText[] full = DrawAndCapture(dc => TextRenderer.DrawText(
            dc, Text, font, new Rectangle(Point.Empty, measured), Color.Red, flags | TextFormatFlags.EndEllipsis));
        Assert.Equal(Text, string.Concat(full.Select(r => r.Text)));

        Rectangle narrower = new(0, 0, measured.Width - 1, measured.Height);
        string truncated = string.Concat(DrawAndCapture(dc => TextRenderer.DrawText(
            dc, Text, font, narrower, Color.Red, flags | TextFormatFlags.EndEllipsis)).Select(r => r.Text));

        Assert.NotEqual(Text, truncated);
        string? kept = truncated.EndsWith("...", StringComparison.Ordinal)
            ? truncated[..^3]
            : truncated.EndsWith('\u2026') ? truncated[..^1] : null;
        Assert.NotNull(kept);
        Assert.NotEmpty(kept);
        Assert.StartsWith(kept, Text, StringComparison.Ordinal);
        Assert.True(
            Measure(truncated, font, s_unbounded, flags | TextFormatFlags.NoPrefix).Width <= narrower.Width,
            truncated);
    }

    // Without WordBreak the proposed size is only a starting point: a tiny proposal grows to fit the text on one
    // line. With WordBreak a tiny width puts each word on its own line, an unbounded width doesn't wrap at all,
    // and the measured size of the wrapped text is exactly what drawing with word break lays out. String and span
    // overloads, with and without a device context, measure the same way.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TextRenderer_MeasureText_ProposedSizeAndWordBreak_MatchDrawnLines(bool useDeviceContext, bool useSpan)
    {
        const string Text = "Sparkling apple cider";
        string[] words = ["Sparkling", "apple", "cider"];
        Font font = SystemFonts.DefaultFont;
        Size tiny = new(1, 1);

        Size MeasureWith(string text, Size proposedSize, TextFormatFlags flags)
        {
            if (!useDeviceContext)
            {
                return useSpan
                    ? TextRenderer.MeasureText(text.AsSpan(), font, proposedSize, flags)
                    : TextRenderer.MeasureText(text, font, proposedSize, flags);
            }

            using EmfScope emf = new();
            IDeviceContext dc = new HdcDeviceContextAdapter(emf);
            return useSpan
                ? TextRenderer.MeasureText(dc, text.AsSpan(), font, proposedSize, flags)
                : TextRenderer.MeasureText(dc, text, font, proposedSize, flags);
        }

        Size unwrapped = MeasureWith(Text, s_unbounded, TextFormatFlags.Default);
        int lineHeight = unwrapped.Height;
        int widestWord = words.Max(word => MeasureWith(word, s_unbounded, TextFormatFlags.Default).Width);

        Assert.Equal(unwrapped, MeasureWith(Text, tiny, TextFormatFlags.Default));
        using (EmfScope emf = new())
        {
            IDeviceContext dc = new HdcDeviceContextAdapter(emf);
            Size measuredWithoutFlags = (useDeviceContext, useSpan) switch
            {
                (true, true) => TextRenderer.MeasureText(dc, Text.AsSpan(), font, tiny),
                (true, false) => TextRenderer.MeasureText(dc, Text, font, tiny),
                (false, true) => TextRenderer.MeasureText(Text.AsSpan(), font, tiny),
                (false, false) => TextRenderer.MeasureText(Text, font, tiny)
            };

            Assert.Equal(unwrapped, measuredWithoutFlags);
        }

        Assert.Equal(unwrapped, MeasureWith(Text, s_unbounded, TextFormatFlags.WordBreak));

        Size wrapped = MeasureWith(Text, tiny, TextFormatFlags.WordBreak);
        Assert.Equal(new Size(widestWord, words.Length * lineHeight), wrapped);

        // Adjacent words together are wider than any single word, so the wrapped width can't merge lines.
        Assert.True(MeasureWith("apple cider", s_unbounded, TextFormatFlags.Default).Width > widestWord);

        if (useDeviceContext && !useSpan)
        {
            RecordedText[] drawn = DrawAndCapture(dc => TextRenderer.DrawText(
                dc, Text, font, new Rectangle(Point.Empty, wrapped), Color.Red, TextFormatFlags.WordBreak));

            Assert.Equal(words, drawn.Select(r => r.Text.Trim()));
            Assert.Equal(Enumerable.Range(0, words.Length).Select(i => i * lineHeight), drawn.Select(r => r.Reference.Y));
        }
    }

    // Prefix characters are processed the same way when measuring and when drawing: by default (and with
    // HidePrefix) a single '&' is not drawn and "&&" draws one '&', while NoPrefix draws the string verbatim.
    // Only default processing of a single '&' underlines the mnemonic; HidePrefix records exactly the same
    // drawing as the plain text.
    [WinFormsTheory]
    [InlineData("&Save", TextFormatFlags.Default, "Save", true)]
    [InlineData("&Save", TextFormatFlags.HidePrefix, "Save", false)]
    [InlineData("&Save", TextFormatFlags.NoPrefix, "&Save", false)]
    [InlineData("Save && Exit", TextFormatFlags.Default, "Save & Exit", false)]
    public void TextRenderer_DrawText_PrefixFlags_MeasureAndDrawSameText(
        string text,
        TextFormatFlags prefix,
        string expectedText,
        bool underlined)
    {
        Font font = SystemFonts.DefaultFont;
        TextFormatFlags flags = prefix | TextFormatFlags.SingleLine;
        TextFormatFlags plainFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

        RecordedText[] drawn = DrawAndCapture(dc => TextRenderer.DrawText(dc, text, font, Point.Empty, Color.Red, flags));

        Assert.Equal(expectedText, string.Concat(drawn.Select(r => r.Text)));
        Size measured = Measure(text, font, s_unbounded, flags);
        Assert.Equal(Measure(expectedText, font, s_unbounded, plainFlags), measured);
        if (expectedText != text)
        {
            Assert.True(Measure(text, font, s_unbounded, plainFlags).Width > measured.Width);
        }

        ENHANCED_METAFILE_RECORD_TYPE[] records = CaptureRecordTypes(dc =>
            TextRenderer.DrawText(dc, text, font, Point.Empty, Color.Red, flags));
        ENHANCED_METAFILE_RECORD_TYPE[] plainRecords = CaptureRecordTypes(dc =>
            TextRenderer.DrawText(dc, expectedText, font, Point.Empty, Color.Red, plainFlags));

        if (underlined)
        {
            Assert.True(records.Length > plainRecords.Length, "The mnemonic underline adds drawing records.");
        }
        else
        {
            Assert.Equal(plainRecords, records);
        }
    }

    // An empty fore color draws with the text color already selected into the device context, and an empty or
    // transparent back color leaves the background unfilled; explicit colors are used while drawing. Either
    // way the device context's own text color, background color and background mode are put back afterwards.
    [WinFormsTheory]
    [InlineData("Empty", "Empty")]
    [InlineData("Red", "Empty")]
    [InlineData("Red", "Transparent")]
    [InlineData("Empty", "Blue")]
    [InlineData("Red", "Blue")]
    public void TextRenderer_DrawText_UnspecifiedColors_UseDeviceContextState(string foreColorName, string backColorName)
    {
        Color foreColor = ColorFromName(foreColorName);
        Color backColor = ColorFromName(backColorName);
        Color presetTextColor = Color.Green;
        Color presetBackColor = Color.Yellow;

        using EmfScope emf = new();
        PInvokeCore.SetTextColor(emf, (COLORREF)presetTextColor);
        PInvokeCore.SetBkColor(emf, (COLORREF)presetBackColor);
        PInvokeCore.SetBkMode(emf, BACKGROUND_MODE.OPAQUE);
        DeviceContextState state = new(emf);

        TextRenderer.DrawText(new HdcDeviceContextAdapter(emf), Sample, SystemFonts.DefaultFont, Point.Empty, foreColor, backColor);

        Assert.Equal((COLORREF)presetTextColor, PInvoke.GetTextColor(emf));
        Assert.Equal((COLORREF)presetBackColor, PInvoke.GetBkColor(emf));
        Assert.Equal(BACKGROUND_MODE.OPAQUE, PInvoke.GetBkMode(emf));

        RecordedText drawn = SingleText(Capture(emf, state));
        Assert.Equal((COLORREF)(foreColor.IsEmpty ? presetTextColor : foreColor), drawn.TextColor);

        // An explicit back color fills the background before the text itself is drawn transparently.
        bool opaque = !backColor.IsEmpty && backColor != Color.Transparent;
        Assert.Equal(BACKGROUND_MODE.TRANSPARENT, drawn.BackgroundMode);
        Assert.Equal(opaque ? (COLORREF?)(COLORREF)backColor : null, drawn.FillColor);
        AssertFillAlignedWithText(drawn);
    }

    // A null font draws with the font already selected into the device context instead of a default font.
    [WinFormsFact]
    public void TextRenderer_DrawText_NullFont_UsesDeviceContextFont()
    {
        using Font selectedFont = new(FontFamily.GenericMonospace, 12);
        Font defaultFont = SystemFonts.DefaultFont;
        Assert.NotEqual(defaultFont.Name, selectedFont.Name);

        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        using ObjectScope hfont = new((HGDIOBJ)selectedFont.ToHfont());
        using (SelectObjectScope selection = new(emf, hfont))
        {
            IDeviceContext dc = new HdcDeviceContextAdapter(emf);
            TextRenderer.DrawText(dc, "Null", null, Point.Empty, Color.Red);
            TextRenderer.DrawText(dc, "Explicit", defaultFont, new Point(0, 40), Color.Red);
        }

        RecordedText[] drawn = Capture(emf, state);

        Assert.Equal(new[] { "Null", "Explicit" }, drawn.Select(r => r.Text));
        Assert.Equal(selectedFont.Name, drawn[0].FontFace);
        Assert.Equal(defaultFont.Name, drawn[1].FontFace);
    }

    // A null device context is rejected even when there would otherwise be nothing to draw or measure (null or
    // empty text, or a transparent fore color), for both string and span overloads.
    [WinFormsTheory]
    [InlineData("DrawNullStringAtPoint")]
    [InlineData("DrawEmptyStringInRectangle")]
    [InlineData("DrawEmptySpanAtPointWithBackColor")]
    [InlineData("DrawEmptySpanInRectangleWithFlags")]
    [InlineData("DrawTransparentInRectangleWithFlags")]
    [InlineData("MeasureEmptySpan")]
    [InlineData("MeasureEmptySpanWithSize")]
    [InlineData("MeasureEmptySpanWithSizeAndFlags")]
    public void TextRenderer_NullDeviceContext_ThrowsBeforeNoOpChecks(string call)
    {
        Font font = SystemFonts.DefaultFont;
        Rectangle bounds = new(0, 0, 100, 20);

        Action action = call switch
        {
            "DrawNullStringAtPoint" => () => TextRenderer.DrawText(null!, (string?)null, font, Point.Empty, Color.Red),
            "DrawEmptyStringInRectangle" => () => TextRenderer.DrawText(null!, string.Empty, font, bounds, Color.Red),
            "DrawEmptySpanAtPointWithBackColor" => () =>
                TextRenderer.DrawText(null!, ReadOnlySpan<char>.Empty, font, Point.Empty, Color.Red, Color.Blue),
            "DrawEmptySpanInRectangleWithFlags" => () =>
                TextRenderer.DrawText(null!, ReadOnlySpan<char>.Empty, font, bounds, Color.Red, TextFormatFlags.Default),
            "DrawTransparentInRectangleWithFlags" => () =>
                TextRenderer.DrawText(null!, "text", font, bounds, Color.Transparent, TextFormatFlags.Default),
            "MeasureEmptySpan" => () => TextRenderer.MeasureText(null!, ReadOnlySpan<char>.Empty, font),
            "MeasureEmptySpanWithSize" => () => TextRenderer.MeasureText(null!, ReadOnlySpan<char>.Empty, font, new Size(100, 20)),
            "MeasureEmptySpanWithSizeAndFlags" => () =>
                TextRenderer.MeasureText(null!, ReadOnlySpan<char>.Empty, font, new Size(100, 20), TextFormatFlags.Default),
            _ => throw new ArgumentOutOfRangeException(nameof(call))
        };

        Assert.Throws<ArgumentNullException>("dc", action);
    }

    private static void DrawAtPoint(string overload, IDeviceContext dc, Font font, Point pt)
    {
        switch (overload)
        {
            case "String":
                TextRenderer.DrawText(dc, Sample, font, pt, Color.Red);
                break;
            case "Span":
                TextRenderer.DrawText(dc, Sample.AsSpan(), font, pt, Color.Red);
                break;
            case "StringBackColor":
                TextRenderer.DrawText(dc, Sample, font, pt, Color.Red, Color.Blue);
                break;
            case "SpanBackColor":
                TextRenderer.DrawText(dc, Sample.AsSpan(), font, pt, Color.Red, Color.Blue);
                break;
            case "StringFlags":
                TextRenderer.DrawText(dc, Sample, font, pt, Color.Red, TextFormatFlags.NoPadding);
                break;
            case "SpanFlags":
                TextRenderer.DrawText(dc, Sample.AsSpan(), font, pt, Color.Red, TextFormatFlags.NoPadding);
                break;
            case "StringBackColorFlags":
                TextRenderer.DrawText(dc, Sample, font, pt, Color.Red, Color.Blue, TextFormatFlags.NoPadding);
                break;
            case "SpanBackColorFlags":
                TextRenderer.DrawText(dc, Sample.AsSpan(), font, pt, Color.Red, Color.Blue, TextFormatFlags.NoPadding);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(overload));
        }
    }

    private static void DrawInRectangle(string overload, IDeviceContext dc, Font font, Rectangle bounds)
    {
        switch (overload)
        {
            case "String":
                TextRenderer.DrawText(dc, Sample, font, bounds, Color.Red);
                break;
            case "Span":
                TextRenderer.DrawText(dc, Sample.AsSpan(), font, bounds, Color.Red);
                break;
            case "StringBackColor":
                TextRenderer.DrawText(dc, Sample, font, bounds, Color.Red, Color.Blue);
                break;
            case "SpanBackColor":
                TextRenderer.DrawText(dc, Sample.AsSpan(), font, bounds, Color.Red, Color.Blue);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(overload));
        }
    }

    private static void AssertBackground(string overload, RecordedText drawn)
    {
        Assert.Equal(BACKGROUND_MODE.TRANSPARENT, drawn.BackgroundMode);
        Assert.Equal(
            overload.Contains("BackColor", StringComparison.Ordinal) ? (COLORREF?)(COLORREF)Color.Blue : null,
            drawn.FillColor);
        AssertFillAlignedWithText(drawn);
    }

    // A background fill is recorded at the same position as the text it sits behind.
    private static void AssertFillAlignedWithText(RecordedText drawn)
    {
        if (drawn.FillColor is not null)
        {
            Assert.Equal(drawn.Reference, drawn.FillReference);
        }
        else
        {
            Assert.Null(drawn.FillReference);
        }
    }

    private static Color ColorFromName(string name) => name == "Empty" ? Color.Empty : Color.FromName(name);

    /// <summary>
    ///  Measures on a metafile device context, matching the device and font quality used when drawing.
    /// </summary>
    private static Size Measure(string text, Font font, Size proposedSize, TextFormatFlags flags)
    {
        using EmfScope emf = new();
        return TextRenderer.MeasureText(new HdcDeviceContextAdapter(emf), text, font, proposedSize, flags);
    }

    private static RecordedText SingleText(RecordedText[] records)
    {
        Assert.Single(records);
        return records[0];
    }

    private static ENHANCED_METAFILE_RECORD_TYPE[] CaptureRecordTypes(Action<IDeviceContext> draw)
    {
        using EmfScope emf = new();
        draw(new HdcDeviceContextAdapter(emf));
        List<ENHANCED_METAFILE_RECORD_TYPE> types = [];
        emf.Enumerate((ref EmfRecord record) =>
        {
            types.Add(record.Type);
            return true;
        });

        return [.. types];
    }

    private static RecordedText[] DrawAndCapture(Action<IDeviceContext> draw)
    {
        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        draw(new HdcDeviceContextAdapter(emf));
        return Capture(emf, state);
    }

    /// <summary>
    ///  Closes the metafile and returns its text-out records with the device context state at the time each was
    ///  recorded. With an opaque background GDI first records a blank, opaque text-out that fills the background
    ///  and then draws the text transparently; that fill is reported as the <see cref="RecordedText.FillColor"/>
    ///  of the text that follows it rather than as text of its own. Empty records are skipped.
    /// </summary>
    private static unsafe RecordedText[] Capture(EmfScope emf, DeviceContextState state)
    {
        List<RecordedText> records = [];
        COLORREF? pendingFill = null;
        Point? pendingFillReference = null;
        emf.EnumerateWithState((ref EmfRecord record, DeviceContextState current) =>
        {
            if (record.Type == ENHANCED_METAFILE_RECORD_TYPE.EMR_EXTTEXTOUTW)
            {
                EMREXTTEXTOUTW* textOut = record.ExtTextOutWRecord;
                string text = textOut->emrtext.GetText().ToString();
                if (string.IsNullOrWhiteSpace(text))
                {
                    if (current.BackgroundMode == BACKGROUND_MODE.OPAQUE)
                    {
                        pendingFill = current.BackColor;
                        pendingFillReference = textOut->emrtext.ptlReference;
                    }
                }
                else
                {
                    records.Add(new(
                        text,
                        textOut->emrtext.ptlReference,
                        current.TextColor,
                        current.BackgroundMode,
                        pendingFill,
                        pendingFillReference,
                        current.SelectedFont.FaceName.ToString()));
                    pendingFill = null;
                    pendingFillReference = null;
                }
            }

            return true;
        },
        state);

        return [.. records];
    }

    private readonly record struct RecordedText(
        string Text,
        Point Reference,
        COLORREF TextColor,
        BACKGROUND_MODE BackgroundMode,
        COLORREF? FillColor,
        Point? FillReference,
        string FontFace);
}
