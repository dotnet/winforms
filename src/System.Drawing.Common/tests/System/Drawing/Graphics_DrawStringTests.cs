// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace System.Drawing.Tests;

public sealed class Graphics_DrawStringTests : IClassFixture<Graphics_DrawStringTests.TestFont>
{
    private const int BitmapWidth = 200;
    private const int BitmapHeight = 100;

    private readonly FontFamily _fontFamily;
    private readonly Font _font;

    public Graphics_DrawStringTests(TestFont testFont)
    {
        _fontFamily = testFont.Family;
        _font = testFont.Font;
    }

    /// <summary>
    ///  Loads the test font once for all tests in the class. The font is loaded from memory so that it is only
    ///  visible to GDI+ and is fully released when the fixture is disposed.
    /// </summary>
    public sealed class TestFont : IDisposable
    {
        private readonly PrivateFontCollection _fontCollection;
        private readonly IntPtr _fontData;

        public TestFont()
        {
            // A monospaced font shipped with the test data and sized in pixels keeps the layout independent of the
            // fonts installed on the machine and of the display DPI.
            byte[] data = File.ReadAllBytes(Helpers.GetTestFontPath("CodeNewRoman.ttf"));
            _fontData = Marshal.AllocCoTaskMem(data.Length);
            try
            {
                Marshal.Copy(data, 0, _fontData, data.Length);
                _fontCollection = new PrivateFontCollection();
                _fontCollection.AddMemoryFont(_fontData, data.Length);
                Family = new FontFamily("Code New Roman", _fontCollection);
                Font = new Font(Family, 16, FontStyle.Regular, GraphicsUnit.Pixel);
            }
            catch
            {
                Family?.Dispose();
                _fontCollection?.Dispose();
                Marshal.FreeCoTaskMem(_fontData);
                throw;
            }
        }

        public FontFamily Family { get; }

        public Font Font { get; }

        public void Dispose()
        {
            // A font keeps its own reference to the family that Font.Dispose does not release.
            FontFamily fontFamily = Font.FontFamily;
            Font.Dispose();
            fontFamily.Dispose();
            Family.Dispose();
            _fontCollection.Dispose();
            Marshal.FreeCoTaskMem(_fontData);
        }
    }

    [Fact]
    public void DrawString_PointAndSpanOverloads_MatchZeroSizeLayoutRectangle()
    {
        // Every point overload, for both string and span text, draws exactly what the rectangle overload draws
        // for an unbounded (zero-size) layout rectangle at the same origin.
        const string Text = "Hello";
        const float X = 80.5f;
        const float Y = 20.25f;
        PointF point = new(X, Y);
        using StringFormat format = new() { Alignment = StringAlignment.Far };

        int[] expected = Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, new RectangleF(X, Y, 0, 0), null));
        AssertHasInk(expected);

        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, X, Y)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text.AsSpan(), _font, Brushes.Black, X, Y)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, point)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text.AsSpan(), _font, Brushes.Black, point)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, X, Y, null)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text.AsSpan(), _font, Brushes.Black, X, Y, null)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, point, null)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text.AsSpan(), _font, Brushes.Black, point, null)));

        // The format is forwarded by the formatted point overloads. Far alignment at a point places the text
        // to the left of the origin, so the output differs from the default.
        int[] formatted = Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, new RectangleF(X, Y, 0, 0), format));
        Rectangle formattedInk = GetInkBounds(formatted);
        Assert.NotEqual(expected, formatted);
        Assert.True(formattedInk.Left > 0);
        Assert.True(formattedInk.Right <= X + 1);

        Assert.Equal(formatted, Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, X, Y, format)));
        Assert.Equal(formatted, Render(graphics => graphics.DrawString(Text.AsSpan(), _font, Brushes.Black, X, Y, format)));
        Assert.Equal(formatted, Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, point, format)));
        Assert.Equal(formatted, Render(graphics => graphics.DrawString(Text.AsSpan(), _font, Brushes.Black, point, format)));
    }

    [Fact]
    public void DrawString_RectangleOverloads_StringAndSpanMatch()
    {
        // The rectangle overloads without a format use the default format, and the span overloads draw only the
        // characters in the span, even when it is a slice of a larger buffer.
        const string Text = "HH HH HH HH";
        RectangleF layout = new(10, 5, 40, 90);
        using StringFormat format = new() { Alignment = StringAlignment.Center };

        int[] expected = Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, layout, null));
        AssertHasInk(expected);

        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, layout)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text.AsSpan(), _font, Brushes.Black, layout)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text.AsSpan(), _font, Brushes.Black, layout, null)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString($"<<{Text}>>".AsSpan(2, Text.Length), _font, Brushes.Black, layout)));

        int[] formatted = Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, layout, format));
        AssertHasInk(formatted);
        Assert.NotEqual(expected, formatted);
        Assert.Equal(formatted, Render(graphics => graphics.DrawString(Text.AsSpan(), _font, Brushes.Black, layout, format)));
    }

    [Fact]
    public void DrawString_NonAsciiText_StringAndSpanMatch()
    {
        // Accented Latin, right-to-left Hebrew and a surrogate pair draw identically through the string and span
        // overloads. Glyph shapes outside the test font depend on the machine's font fallback, so the surrogate
        // pair is only checked to be drawn (it takes up room on the line and adds ink between the text before it
        // and the marker after it) and not to cut the text short (the marker is still drawn).
        const string Prefix = "\u00DC\u00E9 \u05E9\u05DC\u05D5\u05DD";
        const string Text = $"{Prefix} \U0001F600H";
        const string WithoutMarker = $"{Prefix} \U0001F600";
        const string WithoutPair = $"{Prefix} H";
        PointF point = new(5, 5);

        int[] expected = Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, point));
        Rectangle expectedInk = GetInkBounds(expected);
        Assert.True(expectedInk.Right < BitmapWidth);

        Assert.Equal(expected, Render(graphics => graphics.DrawString(Text.AsSpan(), _font, Brushes.Black, point)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString($"x{Text}x".AsSpan(1, Text.Length), _font, Brushes.Black, point)));

        Assert.True(expectedInk.Right > GetInkBounds(Render(graphics => graphics.DrawString(WithoutMarker, _font, Brushes.Black, point))).Right);
        Assert.True(expectedInk.Right > GetInkBounds(Render(graphics => graphics.DrawString(WithoutPair, _font, Brushes.Black, point))).Right);

        int prefixRight = GetInkBounds(Render(graphics => graphics.DrawString(Prefix, _font, Brushes.Black, point))).Right;
        int markerLeft = expectedInk.Right - GetInkBounds(Render(graphics => graphics.DrawString("H", _font, Brushes.Black, point))).Width;
        Assert.True(markerLeft > prefixRight);
        AssertHasInk(KeepOnly(expected, Rectangle.FromLTRB(prefixRight, 0, markerLeft, BitmapHeight)));
    }

    [Fact]
    public void DrawString_PointOverload_DoesNotWrapButRectangleOverloadDoes()
    {
        // A point origin gives the text unlimited width, so it stays on one line. A narrow layout rectangle
        // wraps the same text at each word boundary, exactly as if each word were on its own line, unless
        // wrapping is turned off.
        const string Text = "AB CD EF GH";
        RectangleF layout = new(10, 5, 40, 90);
        using StringFormat noWrap = new(StringFormatFlags.NoWrap | StringFormatFlags.NoClip) { Trimming = StringTrimming.None };

        Rectangle singleLine = GetInkBounds(Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, layout.Location)));
        int[] wrappedPixels = Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, layout));
        Rectangle wrapped = GetInkBounds(wrappedPixels);
        Rectangle unwrapped = GetInkBounds(Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, layout, noWrap)));

        Assert.True(singleLine.Width > layout.Width);
        Assert.True(wrapped.Width <= layout.Width);
        Assert.True(wrapped.Height >= singleLine.Height * 3);
        Assert.Equal(Render(graphics => graphics.DrawString("AB\nCD\nEF\nGH", _font, Brushes.Black, layout)), wrappedPixels);
        Assert.Equal(singleLine.Height, unwrapped.Height);
        Assert.True(unwrapped.Width > layout.Width);
    }

    [Fact]
    public void DrawString_HorizontalAlignment_PositionsTextWithinLayoutRectangle()
    {
        // Near, center and far alignment shift the same unchanged text from the left edge, to the middle, to the
        // right edge of the layout rectangle, with matching margins at the near and far edges.
        Rectangle layout = new(20, 10, 160, 80);

        Rectangle near = RenderAligned(StringAlignment.Near, StringAlignment.Near);
        Rectangle center = RenderAligned(StringAlignment.Center, StringAlignment.Near);
        Rectangle far = RenderAligned(StringAlignment.Far, StringAlignment.Near);

        AssertSameSize(near, center);
        AssertSameSize(near, far);
        Assert.Equal(near.Top, center.Top);
        Assert.Equal(near.Top, far.Top);
        Assert.True(near.Left < center.Left && center.Left < far.Left);

        Assert.True(near.Left >= layout.Left);
        Assert.True(far.Right <= layout.Right);
        AssertClose(near.Left - layout.Left, layout.Right - far.Right, tolerance: 2);
        AssertClose(center.Left - layout.Left, layout.Right - center.Right, tolerance: 2);
    }

    [Fact]
    public void DrawString_LineAlignment_PositionsTextWithinLayoutRectangle()
    {
        // Near, center and far line alignment shift the same unchanged text from the top, to the middle, to the
        // bottom of the layout rectangle.
        RectangleF layout = new(20, 10, 160, 80);

        Rectangle near = RenderAligned(StringAlignment.Near, StringAlignment.Near);
        Rectangle center = RenderAligned(StringAlignment.Near, StringAlignment.Center);
        Rectangle far = RenderAligned(StringAlignment.Near, StringAlignment.Far);

        AssertSameSize(near, center);
        AssertSameSize(near, far);
        Assert.Equal(near.Left, center.Left);
        Assert.Equal(near.Left, far.Left);
        Assert.True(near.Top < center.Top && center.Top < far.Top);

        Assert.True(near.Top >= layout.Top);
        Assert.True(far.Bottom <= layout.Bottom);
        AssertClose(center.Top - near.Top, far.Top - center.Top, tolerance: 1);
    }

    [Fact]
    public void DrawString_RightToLeft_MirrorsHorizontalAlignment()
    {
        // In a right-to-left paragraph, near alignment starts at the right edge of the layout rectangle and far
        // alignment at the left edge, the reverse of a left-to-right paragraph.
        RectangleF layout = new(20, 10, 160, 80);

        Rectangle ltrNear = RenderAligned(StringAlignment.Near, StringAlignment.Near);
        Rectangle ltrFar = RenderAligned(StringAlignment.Far, StringAlignment.Near);
        Rectangle rtlNear = RenderAligned(StringAlignment.Near, StringAlignment.Near, StringFormatFlags.DirectionRightToLeft);
        Rectangle rtlFar = RenderAligned(StringAlignment.Far, StringAlignment.Near, StringFormatFlags.DirectionRightToLeft);

        AssertClose(ltrFar, rtlNear, tolerance: 1);
        AssertClose(ltrNear, rtlFar, tolerance: 1);

        // Right-to-left script text with near alignment also starts from the right edge, whichever installed font
        // supplies its glyphs.
        using StringFormat format = new(StringFormatFlags.DirectionRightToLeft);
        Rectangle hebrew = GetInkBounds(Render(graphics => graphics.DrawString("\u05E9\u05DC\u05D5\u05DD", _font, Brushes.Black, layout, format)));
        Assert.True(hebrew.Left > layout.Left + (layout.Width / 2));
        Assert.True(hebrew.Right <= layout.Right);

        // Mixed-direction text keeps the left-to-right run first in reading order: it is drawn at the left of a
        // left-to-right paragraph and at the right of a right-to-left paragraph, with the Hebrew run beside it.
        const string Latin = "HF";
        const string Mixed = $"{Latin} \u05E9\u05DC\u05D5\u05DD";
        using StringFormat ltr = new();
        AssertLatinRunPosition(ltr, latinFirst: true);
        AssertLatinRunPosition(format, latinFirst: false);

        void AssertLatinRunPosition(StringFormat paragraph, bool latinFirst)
        {
            int[] latinOnly = Render(graphics => graphics.DrawString(Latin, _font, Brushes.Black, layout, paragraph));
            int[] mixed = Render(graphics => graphics.DrawString(Mixed, _font, Brushes.Black, layout, paragraph));
            Rectangle latinInk = GetInkBounds(latinOnly);
            Rectangle mixedInk = GetInkBounds(mixed);

            AssertRegionEqual(latinOnly, mixed, latinInk);
            if (latinFirst)
            {
                Assert.Equal(latinInk.Left, mixedInk.Left);
                Assert.True(mixedInk.Right > latinInk.Right);
            }
            else
            {
                Assert.Equal(latinInk.Right, mixedInk.Right);
                Assert.True(mixedInk.Left < latinInk.Left);
            }
        }
    }

    [Fact]
    public void DrawString_DirectionVertical_LaysOutTextTopToBottom()
    {
        // Vertical text runs down the page, so the text keeps its length but along the vertical axis.
        using StringFormat vertical = new(StringFormatFlags.DirectionVertical);
        PointF point = new(20, 5);

        Rectangle horizontalInk = GetInkBounds(Render(graphics => graphics.DrawString("HHHH", _font, Brushes.Black, point)));
        Rectangle verticalInk = GetInkBounds(Render(graphics => graphics.DrawString("HHHH", _font, Brushes.Black, point, vertical)));

        Assert.True(horizontalInk.Width > horizontalInk.Height * 2);
        Assert.True(verticalInk.Height > verticalInk.Width * 2);
        AssertClose(horizontalInk.Width, verticalInk.Height, tolerance: 2);
        AssertClose(horizontalInk.Height, verticalInk.Width, tolerance: 2);
    }

    [Fact]
    public void DrawString_LayoutRectangle_ClipsUnlessNoClip()
    {
        // Text that overflows its layout rectangle is clipped to the rectangle by default, cutting through a glyph
        // at the edge while keeping all ink inside the rectangle. With NoClip the overflowing glyphs are drawn
        // outside the rectangle.
        const string Text = "HHHHHHHHHH";
        RectangleF layout = new(10, 10, 40, 30);
        using StringFormat clipped = new(StringFormatFlags.NoWrap) { Trimming = StringTrimming.None };
        using StringFormat unclipped = new(StringFormatFlags.NoWrap | StringFormatFlags.NoClip) { Trimming = StringTrimming.None };

        int[] clippedPixels = Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, layout, clipped));
        AssertHasInk(clippedPixels);
        int[] unclippedPixels = Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, layout, unclipped));
        Rectangle unclippedInk = GetInkBounds(unclippedPixels);

        Assert.True(unclippedInk.Right > layout.Right + 20);
        Assert.Equal(KeepOnly(unclippedPixels, Rectangle.Round(layout)), clippedPixels);
    }

    [Fact]
    public void DrawString_GraphicsClip_LimitsTextDrawnAtPoint()
    {
        // Text drawn at a point has no layout clipping, but the clip region of the Graphics still applies: the
        // ink inside the clip is unchanged and the ink outside it, including part of a cut glyph, is not drawn.
        Rectangle clip = new(0, 0, 30, BitmapHeight);
        PointF point = new(10, 10);

        int[] full = Render(graphics => graphics.DrawString("HHHHHHHHHH", _font, Brushes.Black, point));
        int[] clipped = Render(graphics =>
        {
            graphics.SetClip(clip);
            graphics.DrawString("HHHHHHHHHH", _font, Brushes.Black, point);
        });
        AssertHasInk(clipped);

        Assert.True(GetInkBounds(full).Right > clip.Right);
        Assert.Equal(KeepOnly(full, clip), clipped);
    }

    [Fact]
    public void DrawString_TabStops_PositionTextAfterTab()
    {
        // Text after a tab character starts at the next tab stop, so moving the tab stop moves only that text by
        // the same distance.
        using StringFormat shortTab = new();
        shortTab.SetTabStops(0, [32]);
        using StringFormat longTab = new();
        longTab.SetTabStops(0, [64]);
        PointF point = new(10, 10);

        Rectangle shortInk = GetInkBounds(Render(graphics => graphics.DrawString("H\tH", _font, Brushes.Black, point, shortTab)));
        Rectangle longInk = GetInkBounds(Render(graphics => graphics.DrawString("H\tH", _font, Brushes.Black, point, longTab)));
        Rectangle firstOnly = GetInkBounds(Render(graphics => graphics.DrawString("H", _font, Brushes.Black, point, shortTab)));

        Assert.Equal(firstOnly.Left, shortInk.Left);
        Assert.Equal(firstOnly.Left, longInk.Left);
        Assert.True(shortInk.Right > firstOnly.Right + 16);
        AssertClose(32, longInk.Right - shortInk.Right, tolerance: 1);
    }

    [Fact]
    public void DrawString_HotkeyPrefix_ControlsAmpersandRendering()
    {
        // With no hotkey processing the ampersand is drawn. Hiding the prefix removes the ampersand, a doubled
        // ampersand draws one literal ampersand, and showing the prefix underlines the next character.
        PointF point = new(10, 10);
        using StringFormat none = new() { HotkeyPrefix = HotkeyPrefix.None };
        using StringFormat hide = new() { HotkeyPrefix = HotkeyPrefix.Hide };
        using StringFormat show = new() { HotkeyPrefix = HotkeyPrefix.Show };

        int[] plain = Render(graphics => graphics.DrawString("HH", _font, Brushes.Black, point, none));
        int[] literal = Render(graphics => graphics.DrawString("&HH", _font, Brushes.Black, point, none));
        int[] hidden = Render(graphics => graphics.DrawString("&HH", _font, Brushes.Black, point, hide));
        int[] shown = Render(graphics => graphics.DrawString("&HH", _font, Brushes.Black, point, show));
        int[] escaped = Render(graphics => graphics.DrawString("&&HH", _font, Brushes.Black, point, hide));

        Assert.Equal(plain, hidden);
        Assert.Equal(literal, escaped);
        Assert.True(GetInkBounds(literal).Width > GetInkBounds(plain).Width);

        // The underline only adds ink: a thin horizontal stroke at the baseline that spans the first character's
        // cell (allowing a few pixels of side bearing) and stops before the second character.
        Rectangle plainInk = GetInkBounds(plain);
        Rectangle firstCharacter = GetInkBounds(Render(graphics => graphics.DrawString("H", _font, Brushes.Black, point, none)));
        int secondCharacterLeft = plainInk.Right - firstCharacter.Width;
        Rectangle underline = GetDifferenceBounds(plain, shown);

        for (int i = 0; i < plain.Length; i++)
        {
            if (plain[i] != 0)
            {
                Assert.Equal(plain[i], shown[i]);
            }
        }

        Assert.True(underline.Top > plainInk.Top + (plainInk.Height / 2));
        Assert.True(underline.Bottom <= plainInk.Bottom + 4);
        Assert.True(underline.Height <= 3);
        Assert.True(underline.Left >= firstCharacter.Left - 3);
        Assert.True(underline.Left < firstCharacter.Right);
        Assert.True(underline.Width >= firstCharacter.Width / 2);
        Assert.True(underline.Right <= secondCharacterLeft);

        int longestStroke = 0;
        for (int y = underline.Top; y < underline.Bottom; y++)
        {
            int stroke = 0;
            for (int x = underline.Left; x < underline.Right; x++)
            {
                int i = (y * BitmapWidth) + x;
                stroke = plain[i] == 0 && shown[i] != 0 ? stroke + 1 : 0;
                longestStroke = Math.Max(longestStroke, stroke);
            }
        }

        Assert.True(longestStroke >= firstCharacter.Width / 2);
    }

    [Fact]
    public void DrawString_TrailingSpaces_IgnoredUnlessMeasured()
    {
        // Far alignment ignores trailing spaces by default, so the text lines up with the same text without them.
        // MeasureTrailingSpaces keeps the spaces, which in a monospaced font take the room of the same number of
        // visible characters.
        RectangleF layout = new(20, 10, 160, 80);
        using StringFormat ignoreSpaces = new() { Alignment = StringAlignment.Far };
        using StringFormat measureSpaces = new(StringFormatFlags.MeasureTrailingSpaces) { Alignment = StringAlignment.Far };

        int[] withoutSpaces = Render(graphics => graphics.DrawString("HH", _font, Brushes.Black, layout, ignoreSpaces));
        int[] ignored = Render(graphics => graphics.DrawString("HH   ", _font, Brushes.Black, layout, ignoreSpaces));
        Rectangle measured = GetInkBounds(Render(graphics => graphics.DrawString("HH   ", _font, Brushes.Black, layout, measureSpaces)));
        Rectangle fiveCharacters = GetInkBounds(Render(graphics => graphics.DrawString("HHHHH", _font, Brushes.Black, layout, measureSpaces)));

        Assert.Equal(withoutSpaces, ignored);
        Assert.True(measured.Right < GetInkBounds(withoutSpaces).Right);
        AssertClose(fiveCharacters.Left, measured.Left, tolerance: 1);
    }

    public static TheoryData<StringTrimming, StringFormatFlags, string, string, int> Trimming_TestData() => new()
    {
        // Character and word trimming drop the text that does not fit, at a character or at a word boundary.
        { StringTrimming.Character, 0, "AB CD EF GH", "AB C", 4 },
        { StringTrimming.Word, 0, "AB CD EF GH", "AB", 3 },

        // Ellipsis trimming replaces the end of the text with an ellipsis, cutting it at a character or a word.
        { StringTrimming.EllipsisCharacter, 0, "A BCDEFGH", "A B\u2026", 3 },
        { StringTrimming.EllipsisWord, 0, "A BCDEFGH", "A\u2026", 2 },

        // Path trimming keeps the start and the end of the text, preferring the last path segment, and reports
        // every character as fitted.
        { StringTrimming.EllipsisPath, 0, @"AB\CD\EF\GH", "\u2026\\GH", 11 },
        { StringTrimming.EllipsisPath, 0, "A BCDEFGH", "A\u2026H", 9 },

        // Trimming applies in reading order, so right-to-left and vertical text keep the same leading text.
        { StringTrimming.Character, StringFormatFlags.DirectionRightToLeft, "AB CD EF GH", "AB C", 4 },
        { StringTrimming.Word, StringFormatFlags.DirectionRightToLeft, "AB CD EF GH", "AB", 3 },
        { StringTrimming.EllipsisCharacter, StringFormatFlags.DirectionRightToLeft, "AB CD EF GH", "AB\u2026", 3 },
        { StringTrimming.EllipsisPath, StringFormatFlags.DirectionRightToLeft, "AB CD EF GH", "A\u2026H", 11 },
        { StringTrimming.Character, StringFormatFlags.DirectionVertical, "AB CD EF GH", "AB C", 4 },
        { StringTrimming.Word, StringFormatFlags.DirectionVertical, "AB CD EF GH", "AB", 3 },
        { StringTrimming.EllipsisPath, StringFormatFlags.DirectionVertical, "AB CD EF GH", "A\u2026H", 11 },
    };

    [Theory]
    [MemberData(nameof(Trimming_TestData))]
    public void DrawString_Trimming_DrawsTrimmedTextAndMeasuresFittedCharacters(
        StringTrimming trimming,
        StringFormatFlags direction,
        string text,
        string expectedText,
        int expectedCharactersFitted)
    {
        // A single line of text that is too long for its layout rectangle is drawn exactly like the shorter text
        // that the trimming mode leaves visible, with all ink inside the rectangle. Measuring with the same format
        // reports one line and the number of source characters kept by the trimming.
        bool vertical = direction.HasFlag(StringFormatFlags.DirectionVertical);
        RectangleF layout = vertical ? new(10, 10, 30, 50) : new(10, 10, 50, 30);
        using StringFormat trimmed = new(direction | StringFormatFlags.NoWrap) { Trimming = trimming };
        using StringFormat untrimmed = new(direction | StringFormatFlags.NoWrap | StringFormatFlags.NoClip) { Trimming = StringTrimming.None };

        int[] actual = Render(graphics => graphics.DrawString(text, _font, Brushes.Black, layout, trimmed));
        int[] expected = Render(graphics => graphics.DrawString(expectedText, _font, Brushes.Black, layout, untrimmed));
        Rectangle fullText = GetInkBounds(Render(graphics => graphics.DrawString(text, _font, Brushes.Black, layout, untrimmed)));

        Assert.Equal(expected, actual);
        Assert.True(Rectangle.Round(layout).Contains(GetInkBounds(actual)));
        Assert.False(Rectangle.Round(layout).Contains(fullText));

        using Bitmap bitmap = new(1, 1);
        using Graphics graphics = Graphics.FromImage(bitmap);
        SizeF size = graphics.MeasureString(text, _font, layout.Size, trimmed, out int charactersFitted, out int linesFilled);
        Assert.Equal(expectedCharactersFitted, charactersFitted);
        Assert.Equal(1, linesFilled);
        Assert.True(size.Width <= layout.Width);
        Assert.True(size.Height <= layout.Height);
    }

    [Fact]
    public void DrawString_LineLimit_DropsPartiallyVisibleLastLine()
    {
        // Wrapped text that does not fit the layout rectangle shows the top of a partially visible second line.
        // LineLimit only lays out lines that fit completely, and the trimming mode then decides how the remaining
        // text ends the last complete line: wrapped at a word, cut at a character, or replaced by an ellipsis.
        const string Text = "AB CD EF GH IJ";
        RectangleF layout = new(10, 10, 50, 30);
        using StringFormat singleLine = new(StringFormatFlags.NoWrap | StringFormatFlags.NoClip) { Trimming = StringTrimming.None };

        Rectangle firstLine = GetInkBounds(Render(graphics => graphics.DrawString("AB", _font, Brushes.Black, layout, singleLine)));
        Rectangle partial = GetInkBounds(Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, layout)));

        Assert.True(partial.Bottom > firstLine.Bottom + 5);
        Assert.True(partial.Bottom <= layout.Bottom);
        AssertLineLimit(StringTrimming.None, "AB");
        AssertLineLimit(StringTrimming.Character, "AB C");
        AssertLineLimit(StringTrimming.EllipsisCharacter, "AB\u2026");

        void AssertLineLimit(StringTrimming trimming, string expectedText)
        {
            using StringFormat lineLimit = new(StringFormatFlags.LineLimit) { Trimming = trimming };
            Assert.Equal(
                Render(graphics => graphics.DrawString(expectedText, _font, Brushes.Black, layout, singleLine)),
                Render(graphics => graphics.DrawString(Text, _font, Brushes.Black, layout, lineLimit)));
        }
    }

    [Fact]
    public void DrawString_NoFontFallback_DrawsMissingGlyphPlaceholder()
    {
        // The test font has no Hebrew glyphs. By default another installed font supplies them, so different
        // letters look different. With NoFontFallback every missing letter is drawn with the font's same
        // placeholder glyph.
        const string Shin = "\u05E9\u05E9";
        const string Lamed = "\u05DC\u05DC";
        PointF point = new(10, 10);
        using StringFormat fallback = new();
        using StringFormat noFallback = new(StringFormatFlags.NoFontFallback);

        int[] shinFallback = Render(graphics => graphics.DrawString(Shin, _font, Brushes.Black, point, fallback));
        int[] lamedFallback = Render(graphics => graphics.DrawString(Lamed, _font, Brushes.Black, point, fallback));
        int[] shinPlaceholder = Render(graphics => graphics.DrawString(Shin, _font, Brushes.Black, point, noFallback));
        int[] lamedPlaceholder = Render(graphics => graphics.DrawString(Lamed, _font, Brushes.Black, point, noFallback));

        AssertHasInk(shinPlaceholder);
        Assert.NotEqual(shinFallback, lamedFallback);
        Assert.Equal(shinPlaceholder, lamedPlaceholder);
        Assert.NotEqual(shinFallback, shinPlaceholder);
    }

    [Fact]
    public void DrawString_DisplayFormatControl_ShowsInvisibleFormatCharacters()
    {
        // An invisible left-to-right mark between two letters draws nothing by default. DisplayFormatControl
        // draws a visible glyph for the mark in addition to both unchanged letters, while leaving text without
        // format characters unchanged.
        PointF point = new(10, 10);
        using StringFormat hidden = new();
        using StringFormat shown = new(StringFormatFlags.DisplayFormatControl);

        int[] letters = Render(graphics => graphics.DrawString("HH", _font, Brushes.Black, point, hidden));
        int[] mark = Render(graphics => graphics.DrawString("H\u200EH", _font, Brushes.Black, point, shown));

        Assert.Equal(letters, Render(graphics => graphics.DrawString("H\u200EH", _font, Brushes.Black, point, hidden)));
        Assert.Equal(letters, Render(graphics => graphics.DrawString("HH", _font, Brushes.Black, point, shown)));

        int addedInk = 0;
        for (int i = 0; i < letters.Length; i++)
        {
            if (letters[i] != 0)
            {
                Assert.Equal(letters[i], mark[i]);
            }
            else if (mark[i] != 0)
            {
                addedInk++;
            }
        }

        Assert.True(addedInk > 0);
    }

    [Fact]
    public void DrawString_NullOrEmptyText_DrawsNothing()
    {
        // Null and empty text return before the font, the brush's native state or the Graphics are used, so
        // nothing is drawn even when those are null, disposed or busy. Only a null brush is still rejected.
        using Bitmap image = new(10, 10);
        Brush disposedBrush = new SolidBrush(Color.Black);
        disposedBrush.Dispose();

        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.DrawString((string)null, null, Brushes.Black, 0, 0);
            graphics.DrawString(string.Empty, null, Brushes.Black, PointF.Empty);
            graphics.DrawString(ReadOnlySpan<char>.Empty, null, Brushes.Black, RectangleF.Empty);
            graphics.DrawString(string.Empty, _font, disposedBrush, new RectangleF(0, 0, 10, 10), null);

            graphics.GetHdc();
            try
            {
                graphics.DrawString(string.Empty, _font, Brushes.Black, 0, 0);
                graphics.DrawString(ReadOnlySpan<char>.Empty, _font, Brushes.Black, PointF.Empty, null);
            }
            finally
            {
                graphics.ReleaseHdc();
            }
        }

        Graphics disposed = Graphics.FromImage(image);
        disposed.Dispose();
        disposed.DrawString(string.Empty, _font, Brushes.Black, 0, 0, null);

        Assert.True(IsBlank(image));
    }

    [Fact]
    public void DrawString_NullBrush_ThrowsArgumentNullException()
    {
        // The brush is validated first by every overload, including for empty text.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);

        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a", _font, null, 0, 0));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a".AsSpan(), _font, null, 0, 0));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a", _font, null, PointF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a".AsSpan(), _font, null, PointF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a", _font, null, 0, 0, null));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a".AsSpan(), _font, null, 0, 0, null));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a", _font, null, PointF.Empty, null));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a".AsSpan(), _font, null, PointF.Empty, null));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a", _font, null, RectangleF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a".AsSpan(), _font, null, RectangleF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a", _font, null, RectangleF.Empty, null));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString("a".AsSpan(), _font, null, RectangleF.Empty, null));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString((string)null, null, null, 0, 0));
        AssertExtensions.Throws<ArgumentNullException>("brush", () => graphics.DrawString(ReadOnlySpan<char>.Empty, null, null, PointF.Empty));
    }

    [Fact]
    public void DrawString_NullFont_ThrowsArgumentNullException()
    {
        // A null font is rejected by every overload once there is text to draw.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);

        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a", null, Brushes.Black, 0, 0));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a".AsSpan(), null, Brushes.Black, 0, 0));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a", null, Brushes.Black, PointF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a".AsSpan(), null, Brushes.Black, PointF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a", null, Brushes.Black, 0, 0, null));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a".AsSpan(), null, Brushes.Black, 0, 0, null));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a", null, Brushes.Black, PointF.Empty, null));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a".AsSpan(), null, Brushes.Black, PointF.Empty, null));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a", null, Brushes.Black, RectangleF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a".AsSpan(), null, Brushes.Black, RectangleF.Empty));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a", null, Brushes.Black, RectangleF.Empty, null));
        AssertExtensions.Throws<ArgumentNullException>("font", () => graphics.DrawString("a".AsSpan(), null, Brushes.Black, RectangleF.Empty, null));
    }

    [Fact]
    public void DrawString_DisposedFontOrBrush_ThrowsArgumentException()
    {
        // Disposed fonts and brushes are rejected for string and span text.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        Font disposedFont = new(_fontFamily, 16, FontStyle.Regular, GraphicsUnit.Pixel);
        using FontFamily disposedFontFamily = disposedFont.FontFamily;
        disposedFont.Dispose();
        Brush disposedBrush = new SolidBrush(Color.Black);
        disposedBrush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawString("a", disposedFont, Brushes.Black, 0, 0));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawString("a".AsSpan(), disposedFont, Brushes.Black, RectangleF.Empty, null));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawString("a", _font, disposedBrush, PointF.Empty));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawString("a".AsSpan(), _font, disposedBrush, RectangleF.Empty, null));
    }

    [Fact]
    public void DrawString_DisposedFormat_UsesDefaultLayout()
    {
        // A disposed format no longer has native state, so the text is drawn with the default layout instead of
        // the settings the format had before it was disposed.
        RectangleF layout = new(20, 10, 160, 80);
        StringFormat format = new() { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Far };
        int[] farAligned = Render(graphics => graphics.DrawString("HH", _font, Brushes.Black, layout, format));
        format.Dispose();

        int[] expected = Render(graphics => graphics.DrawString("HH", _font, Brushes.Black, layout, null));
        AssertHasInk(expected);
        Assert.NotEqual(expected, farAligned);

        Assert.Equal(expected, Render(graphics => graphics.DrawString("HH", _font, Brushes.Black, layout, format)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString("HH".AsSpan(), _font, Brushes.Black, layout, format)));
        Assert.Equal(expected, Render(graphics => graphics.DrawString("HH", _font, Brushes.Black, layout.Location, format)));
    }

    [Fact]
    public void DrawString_Busy_ThrowsInvalidOperationException()
    {
        // Text cannot be drawn while the device context of the Graphics is in use.
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.DrawString("a", _font, Brushes.Black, 0, 0));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawString("a".AsSpan(), _font, Brushes.Black, PointF.Empty, null));
            Assert.Throws<InvalidOperationException>(() => graphics.DrawString("a", _font, Brushes.Black, RectangleF.Empty, null));
        }
        finally
        {
            graphics.ReleaseHdc();
        }
    }

    [Fact]
    public void DrawString_Disposed_ThrowsArgumentException()
    {
        // Text cannot be drawn with a disposed Graphics.
        using Bitmap image = new(10, 10);
        Graphics graphics = Graphics.FromImage(image);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawString("a", _font, Brushes.Black, 0, 0));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawString("a".AsSpan(), _font, Brushes.Black, PointF.Empty, null));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.DrawString("a", _font, Brushes.Black, RectangleF.Empty, null));
    }

    private Rectangle RenderAligned(StringAlignment alignment, StringAlignment lineAlignment, StringFormatFlags flags = 0)
    {
        using StringFormat format = new(flags) { Alignment = alignment, LineAlignment = lineAlignment };
        return GetInkBounds(Render(graphics => graphics.DrawString("HHHH", _font, Brushes.Black, new RectangleF(20, 10, 160, 80), format)));
    }

    private static int[] Render(Action<Graphics> draw)
    {
        using Bitmap bitmap = new(BitmapWidth, BitmapHeight, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            // Aliased glyphs keep the output independent of the machine's font smoothing settings.
            graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
            draw(graphics);
        }

        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, BitmapWidth, BitmapHeight), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int[] pixels = new int[BitmapWidth * BitmapHeight];
            for (int y = 0; y < BitmapHeight; y++)
            {
                Marshal.Copy(data.Scan0 + (y * data.Stride), pixels, y * BitmapWidth, BitmapWidth);
            }

            return pixels;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static void AssertHasInk(int[] pixels) => _ = GetInkBounds(pixels);

    private static Rectangle GetInkBounds(int[] pixels)
    {
        int left = int.MaxValue;
        int top = int.MaxValue;
        int right = int.MinValue;
        int bottom = int.MinValue;

        for (int y = 0; y < BitmapHeight; y++)
        {
            for (int x = 0; x < BitmapWidth; x++)
            {
                if (pixels[(y * BitmapWidth) + x] != 0)
                {
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x);
                    bottom = Math.Max(bottom, y);
                }
            }
        }

        // Every rendering measured in these tests is expected to contain ink; an empty result would make position
        // comparisons meaningless.
        Assert.True(left != int.MaxValue, "Nothing was drawn.");
        return Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }

    private static bool IsBlank(Bitmap bitmap)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() != 0)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static Rectangle GetDifferenceBounds(int[] expected, int[] actual)
    {
        int[] difference = new int[expected.Length];
        for (int i = 0; i < expected.Length; i++)
        {
            difference[i] = expected[i] == actual[i] ? 0 : 1;
        }

        return GetInkBounds(difference);
    }

    private static int[] KeepOnly(int[] pixels, Rectangle region)
    {
        int[] result = new int[pixels.Length];
        for (int y = Math.Max(region.Top, 0); y < Math.Min(region.Bottom, BitmapHeight); y++)
        {
            for (int x = Math.Max(region.Left, 0); x < Math.Min(region.Right, BitmapWidth); x++)
            {
                result[(y * BitmapWidth) + x] = pixels[(y * BitmapWidth) + x];
            }
        }

        return result;
    }

    private static void AssertRegionEqual(int[] expected, int[] actual, Rectangle region)
    {
        for (int y = region.Top; y < region.Bottom; y++)
        {
            for (int x = region.Left; x < region.Right; x++)
            {
                Assert.Equal(expected[(y * BitmapWidth) + x], actual[(y * BitmapWidth) + x]);
            }
        }
    }

    private static void AssertClose(int expected, int actual, int tolerance) =>
        Assert.InRange(actual, expected - tolerance, expected + tolerance);

    // Alignment can place the text at a fractional origin, which may change grid-fitted ink by a pixel.
    private static void AssertSameSize(Rectangle expected, Rectangle actual)
    {
        AssertClose(expected.Width, actual.Width, tolerance: 1);
        AssertClose(expected.Height, actual.Height, tolerance: 1);
    }

    private static void AssertClose(Rectangle expected, Rectangle actual, int tolerance)
    {
        AssertClose(expected.Left, actual.Left, tolerance);
        AssertClose(expected.Top, actual.Top, tolerance);
        AssertClose(expected.Right, actual.Right, tolerance);
        AssertClose(expected.Bottom, actual.Bottom, tolerance);
    }
}
