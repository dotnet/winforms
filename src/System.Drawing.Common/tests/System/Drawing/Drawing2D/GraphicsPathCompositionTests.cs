// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Tests;

namespace System.Drawing.Drawing2D.Tests;

/// <summary>
///  Tests appending existing figures and glyph outlines to a graphics path.
/// </summary>
public class GraphicsPathCompositionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AddPath_MultipleFigures_PreservesSourceAndCopiesGeometry(bool closed, bool connect)
    {
        // Only an open destination can join the first copied figure; later figure boundaries stay intact.
        using GraphicsPath destination = new();
        destination.AddRectangle(new Rectangle(4, 4, 12, 12));
        destination.AddLine(20, 20, 28, 20);
        if (closed)
        {
            destination.CloseFigure();
        }

        PointF[] destinationPoints = destination.PathPoints;
        byte[] destinationTypes = destination.PathTypes;
        PointF[] sourcePoints;
        byte[] sourceTypes;
        using (GraphicsPath source = new())
        {
            source.AddBezier(40, 30, 48, 36, 52, 48, 56, 32);
            source.AddRectangle(new Rectangle(64, 40, 12, 12));
            sourcePoints = source.PathPoints;
            sourceTypes = source.PathTypes;

            destination.AddPath(source, connect);

            Assert.Equal(sourcePoints, source.PathPoints);
            Assert.Equal(sourceTypes, source.PathTypes);
            source.Reset();
        }

        if (connect && !closed)
        {
            sourceTypes[0] = (byte)PathPointType.Line;
        }

        PointF[] expectedPoints = [.. destinationPoints, .. sourcePoints];
        byte[] expectedTypes = [.. destinationTypes, .. sourceTypes];
        Assert.Equal(expectedPoints, destination.PathPoints);
        Assert.Equal(expectedTypes, destination.PathTypes);

        using Bitmap bitmap = new(96, 64);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.FillPath(Brushes.Black, destination);
        Assert.Equal(Color.Black.ToArgb(), bitmap.GetPixel(70, 46).ToArgb());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddPath_EmptySource_ThrowsAndPreservesOpenFigure(bool connect)
    {
        // Rejecting an empty source does not change the destination or start a new figure.
        using GraphicsPath source = new();
        using GraphicsPath destination = new();
        destination.AddLine(4, 4, 8, 8);

        Assert.Throws<ArgumentException>(() => destination.AddPath(source, connect));
        destination.AddLine(8, 8, 12, 4);

        PointF[] expectedPoints = [new(4, 4), new(8, 8), new(12, 4)];
        byte[] expectedTypes = [(byte)PathPointType.Start, (byte)PathPointType.Line, (byte)PathPointType.Line];
        Assert.Equal(expectedPoints, destination.PathPoints);
        Assert.Equal(expectedTypes, destination.PathTypes);
        Assert.Equal(0, source.PointCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddString_Point_TranslatesOutlineAndRendersAfterDisposal(bool fractional)
    {
        // Moving the origin translates the same far-aligned outline by the full offset.
        const float EmSize = 24;
        using GraphicsPath baseline = new();
        using GraphicsPath translated = new();
        PointF offset;
        using (FontFamily family = FontFamily.GenericSerif)
        using (StringFormat format = new(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Far })
        {
            baseline.AddString("O", family, (int)FontStyle.Italic, EmSize, RectangleF.Empty, format);
            if (fractional)
            {
                offset = new(60.5f, 48.25f);
                translated.AddString("O", family, (int)FontStyle.Italic, EmSize, offset, format);
            }
            else
            {
                Point origin = new(60, 48);
                offset = origin;
                translated.AddString("O", family, (int)FontStyle.Italic, EmSize, origin, format);
            }
        }

        RectangleF expected = baseline.GetBounds();
        expected.Left.Should().BeLessThan(-EmSize / 4);
        expected.Offset(offset);
        translated.GetBounds().Should().BeApproximately(expected, precision: 0.02f);
        Assert.Equal(baseline.PathTypes, translated.PathTypes);
        AssertRendersGlyphs(translated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddString_Rectangle_FarAlignmentMovesOutlineWithoutResizing(bool fractional)
    {
        // Near alignment uses the layout origin; far alignment also tracks both layout dimensions.
        const string Text = "O";
        const int Style = (int)FontStyle.Italic;
        const float EmSize = 24;
        RectangleF layout = fractional ? new(16.5f, 12.25f, 120.5f, 80.25f) : new(16, 12, 120, 80);
        SizeF growth = fractional ? new(13.5f, 10.25f) : new(13, 10);
        using GraphicsPath reference = new();
        using GraphicsPath near = new();
        using GraphicsPath far = new();
        using GraphicsPath expanded = new();
        using FontFamily family = FontFamily.GenericSerif;
        using StringFormat format = new(StringFormatFlags.NoWrap);
        reference.AddString(Text, family, Style, EmSize, new RectangleF(PointF.Empty, layout.Size), format);
        AddOutline(near, layout);
        format.Alignment = StringAlignment.Far;
        format.LineAlignment = StringAlignment.Far;
        AddOutline(far, layout);
        AddOutline(expanded, new(layout.Location, layout.Size + growth));

        RectangleF nearBounds = reference.GetBounds();
        nearBounds.Offset(layout.Location);
        near.GetBounds().Should().BeApproximately(nearBounds, 0.02f);
        RectangleF farBounds = far.GetBounds();
        farBounds.Width.Should().BeApproximately(nearBounds.Width, 0.02f);
        farBounds.Height.Should().BeApproximately(nearBounds.Height, 0.02f);
        farBounds.Left.Should().BeGreaterThan(nearBounds.Left + layout.Width / 2);
        farBounds.Top.Should().BeGreaterThan(nearBounds.Top + layout.Height / 2);
        farBounds.Right.Should().BeLessThanOrEqualTo(layout.Right);
        farBounds.Bottom.Should().BeLessThanOrEqualTo(layout.Bottom);
        farBounds.Offset(growth.Width, growth.Height);
        expanded.GetBounds().Should().BeApproximately(farBounds, 0.02f);
        AssertRendersGlyphs(far);

        void AddOutline(GraphicsPath path, RectangleF bounds)
        {
            if (fractional)
            {
                path.AddString(Text, family, Style, EmSize, bounds, format);
            }
            else
            {
                path.AddString(Text, family, Style, EmSize, Rectangle.Truncate(bounds), format);
            }
        }
    }

    [Fact]
    public void AddString_FontFamilyStyleAndEmSize_ChangeOutlineGeometry()
    {
        // Change one font argument at a time to distinguish family, italic style, and size.
        const float EmSize = 32;
        PointF origin = new(12, 12);
        using FontFamily sansSerif = FontFamily.GenericSansSerif;
        using FontFamily serif = FontFamily.GenericSerif;
        using GraphicsPath regular = new();
        using GraphicsPath italic = new();
        using GraphicsPath larger = new();
        using GraphicsPath serifs = new();
        regular.AddString("H", sansSerif, (int)FontStyle.Regular, EmSize, origin, format: null);
        italic.AddString("H", sansSerif, (int)FontStyle.Italic, EmSize, origin, format: null);
        larger.AddString("H", sansSerif, (int)FontStyle.Regular, EmSize * 2, origin, format: null);
        serifs.AddString("H", serif, (int)FontStyle.Regular, EmSize, origin, format: null);

        RectangleF regularBounds = regular.GetBounds();
        RectangleF italicBounds = italic.GetBounds();
        RectangleF largerBounds = larger.GetBounds();
        regularBounds.Width.Should().BeGreaterThan(0);
        regularBounds.Height.Should().BeGreaterThan(0);
        italicBounds.Width.Should().BeGreaterThan(regularBounds.Width + 1);
        largerBounds.Width.Should().BeApproximately(regularBounds.Width * 2, 1f);
        largerBounds.Height.Should().BeApproximately(regularBounds.Height * 2, 1f);
        serifs.GetBounds().Width.Should().BeGreaterThan(0);
        Assert.NotEqual(regular.PathPoints, serifs.PathPoints);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddString_EmptyStringWithRectangle_LeavesExistingGeometryUnchanged(bool fractional)
    {
        // An empty string contributes no figures even when the path already contains geometry.
        using GraphicsPath path = new();
        using FontFamily family = FontFamily.GenericSansSerif;
        path.AddEllipse(new Rectangle(8, 8, 16, 16));
        PointF[] points = path.PathPoints;
        byte[] types = path.PathTypes;

        if (fractional)
        {
            path.AddString(string.Empty, family, (int)FontStyle.Regular, 24, new RectangleF(16.5f, 12, 120, 80), format: null);
        }
        else
        {
            path.AddString(string.Empty, family, (int)FontStyle.Regular, 24, new Rectangle(16, 12, 120, 80), format: null);
        }

        Assert.Equal(points, path.PathPoints);
        Assert.Equal(types, path.PathTypes);
    }

    private static void AssertRendersGlyphs(GraphicsPath path)
    {
        using Bitmap bitmap = new(160, 112);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.FillPath(Brushes.Black, path);
        GraphicsTests.VerifyBitmapNotEmpty(bitmap);
    }
}
