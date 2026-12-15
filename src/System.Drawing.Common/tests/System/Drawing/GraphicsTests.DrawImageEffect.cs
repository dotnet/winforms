// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Imaging.Effects;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace System.Drawing.Tests;

public partial class GraphicsTests
{
    // The source image is 20x20 with four solid 10x10 quadrants.
    private static readonly Color s_effectTopLeft = Color.FromArgb(255, 255, 0, 0);
    private static readonly Color s_effectTopRight = Color.FromArgb(255, 0, 255, 0);
    private static readonly Color s_effectBottomLeft = Color.FromArgb(255, 0, 0, 255);
    private static readonly Color s_effectBottomRight = Color.FromArgb(255, 255, 255, 0);
    private static readonly Color s_effectBackground = Color.FromArgb(255, 10, 20, 30);

    [Fact]
    public void DrawImage_Effect_DrawsWholeImageAtOriginWithEffectApplied()
    {
        // Scenario: the two-argument overload draws the full image at its native size at the origin,
        // runs every pixel through the effect, and leaves the source bitmap untouched.
        using Bitmap source = CreateEffectQuadrantSource();
        Color[] original = GetEffectPixels(source);
        using Bitmap target = CreateEffectTarget(40, out Graphics graphics);
        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            graphics.DrawImage(source, effect);
        }

        AssertEffectPixel(target, 5, 5, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 15, 5, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 5, 15, RotateChannels(s_effectBottomLeft));
        AssertEffectPixel(target, 15, 15, RotateChannels(s_effectBottomRight));
        AssertEffectPixel(target, 25, 5, s_effectBackground);
        AssertEffectPixel(target, 5, 25, s_effectBackground);
        AssertEffectPixel(target, 30, 30, s_effectBackground);

        // The drawn region is exactly (0, 0) to (19, 19): check the last drawn row and column and their neighbors.
        AssertEffectPixel(target, 0, 0, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 19, 5, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 20, 5, s_effectBackground);
        AssertEffectPixel(target, 5, 19, RotateChannels(s_effectBottomLeft));
        AssertEffectPixel(target, 5, 20, s_effectBackground);
        AssertEffectPixel(target, 19, 19, RotateChannels(s_effectBottomRight));
        AssertEffectPixel(target, 20, 20, s_effectBackground);
        Assert.Equal(original, GetEffectPixels(source));
    }

    [Fact]
    public void DrawImage_EffectEmptySourceRectangle_MatchesShortOverload()
    {
        // Scenario: an empty source rectangle with no transform or attributes means "the whole image",
        // so the full overload renders exactly what the two-argument overload renders.
        using Bitmap source = CreateEffectQuadrantSource();
        using ColorMatrixEffect effect = CreateRotateChannelsEffect();

        using Bitmap expected = CreateEffectTarget(40, out Graphics expectedGraphics);
        using (expectedGraphics)
        {
            expectedGraphics.DrawImage(source, effect);
        }

        using Bitmap actual = CreateEffectTarget(40, out Graphics actualGraphics);
        using (actualGraphics)
        {
            actualGraphics.DrawImage(source, effect, RectangleF.Empty, transform: null, GraphicsUnit.Pixel, imageAttr: null);
        }

        Assert.Equal(GetEffectPixels(expected), GetEffectPixels(actual));
        AssertEffectPixel(actual, 15, 15, RotateChannels(s_effectBottomRight));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawImage_EffectNonSquareImage_DrawsFullWidthAndHeight(bool useFullOverload)
    {
        // Scenario: drawing a whole 12x25 image (short overload, or the full overload with an empty
        // source rectangle) covers exactly its own width and height, so neither dimension is
        // substituted for the other or clipped.
        using Bitmap source = new(12, 25);
        using (Graphics sourceGraphics = Graphics.FromImage(source))
        {
            sourceGraphics.Clear(s_effectTopLeft);
            using SolidBrush brush = new(s_effectBottomLeft);
            sourceGraphics.FillRectangle(brush, 0, 20, 12, 5);
        }

        using Bitmap target = CreateEffectTarget(40, out Graphics graphics);
        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            if (useFullOverload)
            {
                graphics.DrawImage(source, effect, RectangleF.Empty, transform: null, GraphicsUnit.Pixel, imageAttr: null);
            }
            else
            {
                graphics.DrawImage(source, effect);
            }
        }

        AssertEffectPixel(target, 11, 5, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 12, 5, s_effectBackground);
        AssertEffectPixel(target, 5, 19, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 5, 24, RotateChannels(s_effectBottomLeft));
        AssertEffectPixel(target, 11, 24, RotateChannels(s_effectBottomLeft));
        AssertEffectPixel(target, 5, 25, s_effectBackground);
        AssertEffectPixel(target, 12, 25, s_effectBackground);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 0)]
    [InlineData(0, 10)]
    [InlineData(10, 10)]
    public void DrawImage_EffectSourceRectangle_DrawsOnlyThatPortionInPlace(int x, int y)
    {
        // Scenario: with no transform, the destination is the source rectangle itself, so only the
        // selected quadrant is drawn (with the effect) at its own location and nothing else is touched.
        using Bitmap source = CreateEffectQuadrantSource();
        Color[] original = GetEffectPixels(source);
        using Bitmap target = CreateEffectTarget(40, out Graphics graphics);
        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            graphics.DrawImage(source, effect, new RectangleF(x, y, 10, 10), transform: null, GraphicsUnit.Pixel, imageAttr: null);
        }

        for (int qy = 0; qy <= 10; qy += 10)
        {
            for (int qx = 0; qx <= 10; qx += 10)
            {
                Color expected = qx == x && qy == y
                    ? RotateChannels(source.GetPixel(qx + 5, qy + 5))
                    : s_effectBackground;
                AssertEffectPixel(target, qx + 5, qy + 5, expected);
            }
        }

        AssertEffectPixel(target, 30, 30, s_effectBackground);
        Assert.Equal(original, GetEffectPixels(source));
    }

    [Fact]
    public void DrawImage_EffectSourceRectangleStraddlingQuadrants_DrawsExactSourceRegion()
    {
        // Scenario: a source rectangle that is not aligned to the quadrants picks up exactly the
        // pixels it covers from each quadrant.
        using Bitmap source = CreateEffectQuadrantSource();
        using Bitmap target = CreateEffectTarget(40, out Graphics graphics);
        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            graphics.DrawImage(source, effect, new RectangleF(5, 5, 10, 10), transform: null, GraphicsUnit.Pixel, imageAttr: null);
        }

        AssertEffectPixel(target, 7, 7, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 12, 7, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 7, 12, RotateChannels(s_effectBottomLeft));
        AssertEffectPixel(target, 12, 12, RotateChannels(s_effectBottomRight));
        AssertEffectPixel(target, 2, 2, s_effectBackground);
        AssertEffectPixel(target, 17, 17, s_effectBackground);

        // The drawn region is exactly (5, 5) to (14, 14): check the pixels just inside and just outside each edge.
        AssertEffectPixel(target, 5, 7, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 4, 7, s_effectBackground);
        AssertEffectPixel(target, 14, 7, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 15, 7, s_effectBackground);
        AssertEffectPixel(target, 7, 5, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 7, 4, s_effectBackground);
        AssertEffectPixel(target, 7, 14, RotateChannels(s_effectBottomLeft));
        AssertEffectPixel(target, 7, 15, s_effectBackground);
    }

    [Fact]
    public void DrawImage_EffectFractionalSourceRectangle_IsNotTruncated()
    {
        // Scenario: a fractional, non-square source rectangle (5.5, 0, 10.5, 7.5) scaled by 2 must cover
        // destination columns 11 to 31 and rows 0 to 14. Truncating its position or size, or swapping
        // its width and height, moves at least one edge by a pixel, so the pixels just inside and
        // outside each edge tell these apart. Exactly where GDI+ resamples the quadrant seam inside the
        // scaled effect output is an implementation detail, so colors are only checked well away from it.
        using Bitmap source = CreateEffectQuadrantSource();
        using Bitmap target = CreateEffectTarget(40, out Graphics graphics);
        using Matrix transform = new(Matrix3x2.CreateScale(2));

        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            graphics.DrawImage(source, effect, new RectangleF(5.5f, 0, 10.5f, 7.5f), transform, GraphicsUnit.Pixel, imageAttr: null);
        }

        AssertEffectPixel(target, 10, 5, s_effectBackground);
        AssertEffectPixel(target, 11, 5, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 13, 5, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 29, 5, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 31, 5, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 32, 5, s_effectBackground);
        AssertEffectPixel(target, 15, 14, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 15, 15, s_effectBackground);
        AssertEffectPixel(target, 31, 14, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 31, 15, s_effectBackground);
    }

    [Fact]
    public void DrawImage_EffectTranslateTransform_MovesSourceRectangle()
    {
        // Scenario: the transform maps the source rectangle to its destination, and the caller's
        // matrix is not modified by the call.
        using Bitmap source = CreateEffectQuadrantSource();
        using Bitmap target = CreateEffectTarget(60, out Graphics graphics);
        using Matrix transform = new();
        transform.Translate(15, 5);
        Matrix3x2 elements = transform.MatrixElements;

        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            graphics.DrawImage(source, effect, new RectangleF(10, 0, 10, 10), transform, GraphicsUnit.Pixel, imageAttr: null);
        }

        // Source (10, 0, 10, 10) lands at (25, 5, 10, 10).
        AssertEffectPixel(target, 30, 10, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 15, 5, s_effectBackground);
        AssertEffectPixel(target, 5, 5, s_effectBackground);
        AssertEffectPixel(target, 40, 10, s_effectBackground);
        Assert.Equal(elements, transform.MatrixElements);
    }

    [Fact]
    public void DrawImage_EffectMatrix3x2Transform_ScalesAndTranslatesWholeImage()
    {
        // Scenario: a Matrix built from a Matrix3x2 (scale x by 2 and y by 1, then move by 5) maps the
        // whole 20x20 image into a 40x20 destination at (5, 5), so the two axes are scaled independently.
        using Bitmap source = CreateEffectQuadrantSource();
        Color[] original = GetEffectPixels(source);
        using Bitmap target = CreateEffectTarget(60, out Graphics graphics);
        Matrix3x2 elements = Matrix3x2.CreateScale(2, 1) * Matrix3x2.CreateTranslation(5, 5);
        using Matrix transform = new(elements);

        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            graphics.DrawImage(source, effect, RectangleF.Empty, transform, GraphicsUnit.Pixel, imageAttr: null);
        }

        AssertEffectPixel(target, 15, 10, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 35, 10, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 15, 20, RotateChannels(s_effectBottomLeft));
        AssertEffectPixel(target, 35, 20, RotateChannels(s_effectBottomRight));
        AssertEffectPixel(target, 44, 24, RotateChannels(s_effectBottomRight));
        AssertEffectPixel(target, 45, 20, s_effectBackground);
        AssertEffectPixel(target, 35, 25, s_effectBackground);
        AssertEffectPixel(target, 4, 10, s_effectBackground);
        AssertEffectPixel(target, 15, 4, s_effectBackground);
        Assert.Equal(elements, transform.MatrixElements);
        Assert.Equal(original, GetEffectPixels(source));
    }

    [Fact]
    public void DrawImage_EffectQuarterTurnTransform_RotatesQuadrants()
    {
        // Scenario: a quarter-turn Matrix3x2 (off-diagonal terms only) plus a move maps source
        // point (x, y) to (30 - y, 5 + x), so each quadrant lands in its rotated position.
        using Bitmap source = CreateEffectQuadrantSource();
        using Bitmap target = CreateEffectTarget(40, out Graphics graphics);
        using Matrix transform = new(new Matrix3x2(0, 1, -1, 0, 30, 5));

        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            graphics.DrawImage(source, effect, RectangleF.Empty, transform, GraphicsUnit.Pixel, imageAttr: null);
        }

        AssertEffectPixel(target, 25, 10, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 25, 20, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 15, 10, RotateChannels(s_effectBottomLeft));
        AssertEffectPixel(target, 15, 20, RotateChannels(s_effectBottomRight));
        AssertEffectPixel(target, 5, 15, s_effectBackground);
        AssertEffectPixel(target, 35, 15, s_effectBackground);
        AssertEffectPixel(target, 20, 2, s_effectBackground);
        AssertEffectPixel(target, 20, 30, s_effectBackground);
    }

    [Fact]
    public void DrawImage_EffectWithWorldTransformElements_AppliesWorldTransform()
    {
        // Scenario: a Matrix3x2 world transform set through Graphics.TransformElements also
        // positions effect drawing, and the call does not change the world transform.
        using Bitmap source = CreateEffectQuadrantSource();
        using Bitmap target = CreateEffectTarget(60, out Graphics graphics);
        Matrix3x2 world = Matrix3x2.CreateTranslation(20, 20);

        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            graphics.TransformElements = world;
            graphics.DrawImage(source, effect);
            Assert.Equal(world, graphics.TransformElements);
        }

        AssertEffectPixel(target, 25, 25, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 35, 25, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 25, 35, RotateChannels(s_effectBottomLeft));
        AssertEffectPixel(target, 35, 35, RotateChannels(s_effectBottomRight));
        AssertEffectPixel(target, 5, 5, s_effectBackground);
        AssertEffectPixel(target, 50, 50, s_effectBackground);
    }

    [Fact]
    public void DrawImage_EffectWithWorldAndArgumentTransforms_ComposesBoth()
    {
        // Scenario: the transform argument is applied first and the world transform second.
        // Scale by 2 then move by 20 maps the whole image to a 40x40 square at (20, 20).
        using Bitmap source = CreateEffectQuadrantSource();
        using Bitmap target = CreateEffectTarget(70, out Graphics graphics);
        using Matrix transform = new(Matrix3x2.CreateScale(2));

        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            graphics.TransformElements = Matrix3x2.CreateTranslation(20, 20);
            graphics.DrawImage(source, effect, RectangleF.Empty, transform, GraphicsUnit.Pixel, imageAttr: null);
        }

        AssertEffectPixel(target, 30, 30, RotateChannels(s_effectTopLeft));
        AssertEffectPixel(target, 50, 30, RotateChannels(s_effectTopRight));
        AssertEffectPixel(target, 30, 50, RotateChannels(s_effectBottomLeft));
        AssertEffectPixel(target, 50, 50, RotateChannels(s_effectBottomRight));
        AssertEffectPixel(target, 10, 10, s_effectBackground);
        AssertEffectPixel(target, 65, 65, s_effectBackground);
    }

    [Fact]
    public void DrawImage_EffectWithImageAttributes_AppliesAttributesAfterEffectAndKeepsInputsReusable()
    {
        // Scenario: image attributes (a matrix that removes green) are applied to the effect's output,
        // the source is not modified, and the effect and attributes are still usable for a second
        // draw that produces identical output. The two adjustments do not commute: red becomes green
        // through the effect and then black through the attributes, but would stay green if the
        // attributes ran first.
        using Bitmap source = CreateEffectQuadrantSource();
        Color[] original = GetEffectPixels(source);
        using ColorMatrixEffect effect = CreateRotateChannelsEffect();
        using ImageAttributes attributes = new();
        attributes.SetColorMatrix(new ColorMatrix(
        [
            [1, 0, 0, 0, 0],
            [0, 0, 0, 0, 0],
            [0, 0, 1, 0, 0],
            [0, 0, 0, 1, 0],
            [0, 0, 0, 0, 1]
        ]));

        using Bitmap first = CreateEffectTarget(40, out Graphics firstGraphics);
        using (firstGraphics)
        {
            firstGraphics.DrawImage(source, effect, RectangleF.Empty, transform: null, GraphicsUnit.Pixel, attributes);
        }

        AssertEffectPixel(first, 5, 5, RemoveGreen(RotateChannels(s_effectTopLeft)));
        AssertEffectPixel(first, 15, 5, RemoveGreen(RotateChannels(s_effectTopRight)));
        AssertEffectPixel(first, 5, 15, RemoveGreen(RotateChannels(s_effectBottomLeft)));
        AssertEffectPixel(first, 15, 15, RemoveGreen(RotateChannels(s_effectBottomRight)));
        AssertEffectPixel(first, 30, 30, s_effectBackground);
        Assert.Equal(Color.FromArgb(255, 0, 0, 0).ToArgb(), first.GetPixel(5, 5).ToArgb());
        Assert.Equal(original, GetEffectPixels(source));

        using Bitmap second = CreateEffectTarget(40, out Graphics secondGraphics);
        using (secondGraphics)
        {
            secondGraphics.DrawImage(source, effect, RectangleF.Empty, transform: null, GraphicsUnit.Pixel, attributes);
        }

        Assert.Equal(GetEffectPixels(first), GetEffectPixels(second));
        Assert.Equal(original, GetEffectPixels(source));
    }

    [Fact]
    public void DrawImage_EffectNullImage_ThrowsArgumentException()
    {
        // Scenario: a null image reaches GDI+ as a null pointer and is rejected as an invalid parameter.
        using Bitmap target = CreateEffectTarget(10, out Graphics graphics);
        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            Assert.Throws<ArgumentException>(() => graphics.DrawImage(null!, effect));
            Assert.Throws<ArgumentException>(() => graphics.DrawImage(null!, effect, RectangleF.Empty, transform: null, GraphicsUnit.Pixel, imageAttr: null));
        }

        AssertEffectPixel(target, 5, 5, s_effectBackground);
    }

    [Fact]
    public void DrawImage_EffectDisposedGraphics_ThrowsArgumentException()
    {
        // Scenario: drawing with an effect through a disposed Graphics is rejected.
        using Bitmap source = CreateEffectQuadrantSource();
        using Bitmap target = CreateEffectTarget(10, out Graphics graphics);
        graphics.Dispose();
        using ColorMatrixEffect effect = CreateRotateChannelsEffect();

        Assert.Throws<ArgumentException>(() => graphics.DrawImage(source, effect));
        Assert.Throws<ArgumentException>(() => graphics.DrawImage(source, effect, RectangleF.Empty, transform: null, GraphicsUnit.Pixel, imageAttr: null));
    }

    [Fact]
    public void DrawImage_EffectBusyGraphics_ThrowsInvalidOperationException()
    {
        // Scenario: while the Graphics has an HDC checked out it is busy, so effect drawing is
        // rejected and nothing is drawn.
        using Bitmap source = CreateEffectQuadrantSource();
        using Bitmap target = CreateEffectTarget(40, out Graphics graphics);
        using (graphics)
        using (ColorMatrixEffect effect = CreateRotateChannelsEffect())
        {
            graphics.GetHdc();
            try
            {
                Assert.Throws<InvalidOperationException>(() => graphics.DrawImage(source, effect));
                Assert.Throws<InvalidOperationException>(() => graphics.DrawImage(source, effect, RectangleF.Empty, transform: null, GraphicsUnit.Pixel, imageAttr: null));
            }
            finally
            {
                graphics.ReleaseHdc();
            }
        }

        AssertEffectPixel(target, 5, 5, s_effectBackground);
    }

    [Fact]
    public void DrawImage_EffectInputsOnlyReferencedByCall_RenderCorrectlyUnderGarbageCollection()
    {
        // Scenario: the effect, transform and attributes are created by non-inlined helpers so the call
        // arguments are their only references, while another thread repeatedly forces garbage
        // collections and runs finalizers. The call must keep them alive until native drawing finishes.
        // This is a best-effort stress check: it cannot fail when the arguments stay alive, but a
        // collection is not guaranteed to overlap the native call (and Debug code keeps arguments alive
        // regardless), so it does not deterministically catch a missing keep-alive.
        const int Size = 256;
        using Bitmap source = new(Size, Size);
        using (Graphics sourceGraphics = Graphics.FromImage(source))
        {
            sourceGraphics.Clear(s_effectTopLeft);
        }

        using Bitmap target = CreateEffectTarget(Size + 20, out Graphics targetGraphics);
        using Graphics graphics = targetGraphics;
        Color expected = Invert(RotateChannels(s_effectTopLeft));

        bool stop = false;
        Thread collector = new(() =>
        {
            while (!Volatile.Read(ref stop))
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        })
        {
            IsBackground = true
        };

        collector.Start();
        try
        {
            for (int i = 0; i < 20; i++)
            {
                graphics.Clear(s_effectBackground);
                graphics.DrawImage(
                    source,
                    CreateUnrootedRotateChannelsEffect(),
                    RectangleF.Empty,
                    CreateUnrootedTranslateTransform(),
                    GraphicsUnit.Pixel,
                    CreateUnrootedInvertAttributes());

                AssertEffectPixel(target, 10, 10, expected);
                AssertEffectPixel(target, Size / 2 + 10, Size / 2 + 10, expected);
                AssertEffectPixel(target, Size + 9, Size + 9, expected);
                AssertEffectPixel(target, 5, 5, s_effectBackground);
            }
        }
        finally
        {
            Volatile.Write(ref stop, true);
            collector.Join();
        }

        Assert.Equal(s_effectTopLeft.ToArgb(), source.GetPixel(Size / 2, Size / 2).ToArgb());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ColorMatrixEffect CreateUnrootedRotateChannelsEffect() => CreateRotateChannelsEffect();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Matrix CreateUnrootedTranslateTransform() => new(Matrix3x2.CreateTranslation(10, 10));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ImageAttributes CreateUnrootedInvertAttributes() => CreateInvertAttributes();

    private static Bitmap CreateEffectQuadrantSource()
    {
        Bitmap source = new(20, 20);
        using Graphics graphics = Graphics.FromImage(source);
        using (SolidBrush brush = new(s_effectTopLeft))
        {
            graphics.FillRectangle(brush, 0, 0, 10, 10);
        }

        using (SolidBrush brush = new(s_effectTopRight))
        {
            graphics.FillRectangle(brush, 10, 0, 10, 10);
        }

        using (SolidBrush brush = new(s_effectBottomLeft))
        {
            graphics.FillRectangle(brush, 0, 10, 10, 10);
        }

        using (SolidBrush brush = new(s_effectBottomRight))
        {
            graphics.FillRectangle(brush, 10, 10, 10, 10);
        }

        return source;
    }

    private static Bitmap CreateEffectTarget(int size, out Graphics graphics)
    {
        Bitmap target = new(size, size);
        graphics = Graphics.FromImage(target);
        graphics.Clear(s_effectBackground);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        return target;
    }

    // Moves red to green, green to blue and blue to red, so every quadrant color visibly changes.
    private static ColorMatrixEffect CreateRotateChannelsEffect() => new(new ColorMatrix(
    [
        [0, 1, 0, 0, 0],
        [0, 0, 1, 0, 0],
        [1, 0, 0, 0, 0],
        [0, 0, 0, 1, 0],
        [0, 0, 0, 0, 1]
    ]));

    private static ImageAttributes CreateInvertAttributes()
    {
        ImageAttributes attributes = new();
        attributes.SetColorMatrix(new ColorMatrix(
        [
            [-1, 0, 0, 0, 0],
            [0, -1, 0, 0, 0],
            [0, 0, -1, 0, 0],
            [0, 0, 0, 1, 0],
            [1, 1, 1, 0, 1]
        ]));

        return attributes;
    }

    private static Color RotateChannels(Color color) => Color.FromArgb(color.A, color.B, color.R, color.G);

    private static Color Invert(Color color) => Color.FromArgb(color.A, 255 - color.R, 255 - color.G, 255 - color.B);

    private static Color RemoveGreen(Color color) => Color.FromArgb(color.A, color.R, 0, color.B);

    private static void AssertEffectPixel(Bitmap bitmap, int x, int y, Color expected) =>
        Assert.Equal(expected.ToArgb(), bitmap.GetPixel(x, y).ToArgb());

    private static Color[] GetEffectPixels(Bitmap bitmap)
    {
        Color[] pixels = new Color[bitmap.Width * bitmap.Height];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                pixels[y * bitmap.Width + x] = bitmap.GetPixel(x, y);
            }
        }

        return pixels;
    }
}
