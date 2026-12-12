// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace System.Drawing.Tests;

public class Graphics_ClipTests
{
    private const int Width = 20;
    private const int Height = 10;

    // The current clip and the operand overlap, and each also covers pixels the other does not.
    // Region, path and graphics operands add a second rectangle separated by a gap that lies
    // inside the current clip, so a clip that used only the operand's bounding box would paint
    // the wrong pixels in every combine mode.
    private static readonly Rectangle s_current = new(1, 1, 15, 6);
    private static readonly Rectangle s_operand = new(7, 3, 5, 6);
    private static readonly Rectangle s_operandExtra = new(14, 3, 4, 6);

    private static readonly int s_painted = Color.Red.ToArgb();

    public enum ClipOperand
    {
        Rectangle,
        RectangleF,
        Path,
        Region,
        Graphics
    }

    public enum ClipShortcut
    {
        ClipProperty,
        SetClipRectangle,
        SetClipRectangleF,
        SetClipPath,
        SetClipGraphics,
        IntersectClipRectangle,
        IntersectClipRectangleF,
        IntersectClipRegion,
        ExcludeClipRectangle,
        ExcludeClipRegion
    }

    public enum ClipSource
    {
        ClipProperty,
        SetClipRegion,
        SetClipPath,
        SetClipGraphics
    }

    public static TheoryData<ClipOperand, CombineMode, bool, bool, bool> CombineMode_TestData()
    {
        TheoryData<ClipOperand, CombineMode, bool, bool, bool> data = [];
        foreach (ClipOperand operand in Enum.GetValues<ClipOperand>())
        {
            data.Add(operand, CombineMode.Replace, false, true, true);
            data.Add(operand, CombineMode.Intersect, false, true, false);
            data.Add(operand, CombineMode.Union, true, true, true);
            data.Add(operand, CombineMode.Xor, true, false, true);
            data.Add(operand, CombineMode.Exclude, true, false, false);
            data.Add(operand, CombineMode.Complement, false, false, true);
        }

        return data;
    }

    // Combining a rectangular clip with every supported operand type and every combine mode
    // should paint exactly the pixels that the combined region covers. Exclude and Complement
    // differ only in operand order, so they verify which side is subtracted.
    [Theory]
    [MemberData(nameof(CombineMode_TestData))]
    public void SetClip_CombineMode_PaintsCombinedRegion(
        ClipOperand operand,
        CombineMode combineMode,
        bool currentOnlyPainted,
        bool bothPainted,
        bool operandOnlyPainted)
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(s_current);

        ApplyOperand(graphics, operand, combineMode);
        FillAll(graphics);

        bool hasExtra = HasExtraRectangle(operand);
        AssertPixels(bitmap, (x, y) => Expected(x, y, hasExtra, currentOnlyPainted, bothPainted, operandOnlyPainted));
    }

    public static TheoryData<ClipShortcut, bool, bool, bool> Shortcut_TestData() => new()
    {
        { ClipShortcut.ClipProperty, false, true, true },
        { ClipShortcut.SetClipRectangle, false, true, true },
        { ClipShortcut.SetClipRectangleF, false, true, true },
        { ClipShortcut.SetClipPath, false, true, true },
        { ClipShortcut.SetClipGraphics, false, true, true },
        { ClipShortcut.IntersectClipRectangle, false, true, false },
        { ClipShortcut.IntersectClipRectangleF, false, true, false },
        { ClipShortcut.IntersectClipRegion, false, true, false },
        { ClipShortcut.ExcludeClipRectangle, true, false, false },
        { ClipShortcut.ExcludeClipRegion, true, false, false }
    };

    // The overloads without a combine mode replace the clip, while IntersectClip and ExcludeClip
    // keep the current clip and intersect it with, or subtract, the operand.
    [Theory]
    [MemberData(nameof(Shortcut_TestData))]
    public void ClipShortcut_PaintsExpectedRegion(
        ClipShortcut shortcut,
        bool currentOnlyPainted,
        bool bothPainted,
        bool operandOnlyPainted)
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Region region = CreateOperandRegion();
        using GraphicsPath path = CreateOperandPath();
        using Bitmap sourceBitmap = CreateBitmap();
        using Graphics source = CreateOperandGraphics(sourceBitmap);

        graphics.SetClip(s_current);

        bool hasExtra = true;
        switch (shortcut)
        {
            case ClipShortcut.ClipProperty:
                graphics.Clip = region;
                break;
            case ClipShortcut.SetClipRectangle:
                graphics.SetClip(s_operand);
                hasExtra = false;
                break;
            case ClipShortcut.SetClipRectangleF:
                graphics.SetClip((RectangleF)s_operand);
                hasExtra = false;
                break;
            case ClipShortcut.SetClipPath:
                graphics.SetClip(path);
                break;
            case ClipShortcut.SetClipGraphics:
                graphics.SetClip(source);
                break;
            case ClipShortcut.IntersectClipRectangle:
                graphics.IntersectClip(s_operand);
                hasExtra = false;
                break;
            case ClipShortcut.IntersectClipRectangleF:
                graphics.IntersectClip((RectangleF)s_operand);
                hasExtra = false;
                break;
            case ClipShortcut.IntersectClipRegion:
                graphics.IntersectClip(region);
                break;
            case ClipShortcut.ExcludeClipRectangle:
                graphics.ExcludeClip(s_operand);
                hasExtra = false;
                break;
            case ClipShortcut.ExcludeClipRegion:
                graphics.ExcludeClip(region);
                break;
        }

        FillAll(graphics);

        AssertPixels(bitmap, (x, y) => Expected(x, y, hasExtra, currentOnlyPainted, bothPainted, operandOnlyPainted));
    }

    public static TheoryData<CombineMode, bool, bool> CombineWithDefaultClip_TestData() => new()
    {
        { CombineMode.Replace, true, false },
        { CombineMode.Intersect, true, false },
        { CombineMode.Union, true, true },
        { CombineMode.Xor, false, true },
        { CombineMode.Exclude, false, true },
        { CombineMode.Complement, false, false }
    };

    // A new graphics object has an unbounded clip. Combining that clip with a rectangle should
    // treat it as covering the whole bitmap: Complement leaves nothing, Exclude and Xor leave a hole.
    [Theory]
    [MemberData(nameof(CombineWithDefaultClip_TestData))]
    public void SetClip_CombineWithDefaultClip_PaintsCombinedRegion(
        CombineMode combineMode,
        bool insideOperandPainted,
        bool outsideOperandPainted)
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);

        graphics.SetClip(s_operand, combineMode);
        FillAll(graphics);

        AssertPixels(bitmap, (x, y) => s_operand.Contains(x, y) ? insideOperandPainted : outsideOperandPainted);
    }

    // Each read of Clip returns a new region. Changing or disposing that region must not change
    // the clip used for drawing.
    [Fact]
    public void Clip_Get_ReturnsIndependentCopy()
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(s_current);

        using Region first = graphics.Clip;
        using Region second = graphics.Clip;
        Assert.NotSame(first, second);

        first.MakeEmpty();
        second.Union(s_operand);
        graphics.Clip.Dispose();

        Assert.Equal((RectangleF)s_current, graphics.ClipBounds);
        using (Region third = graphics.Clip)
        {
            Assert.Equal((RectangleF)s_current, third.GetBounds(graphics));
        }

        FillAll(graphics);

        AssertPixels(bitmap, s_current.Contains);
    }

    // The clip setter and the region, path and graphics operands are copied into the graphics
    // state. Changing and then disposing the source object afterwards must not change the clip.
    [Theory]
    [InlineData(ClipSource.ClipProperty)]
    [InlineData(ClipSource.SetClipRegion)]
    [InlineData(ClipSource.SetClipPath)]
    [InlineData(ClipSource.SetClipGraphics)]
    public void SetClip_SourceChangedAfterwards_ClipUnchanged(ClipSource clipSource)
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);

        switch (clipSource)
        {
            case ClipSource.ClipProperty:
            case ClipSource.SetClipRegion:
                using (Region region = new(s_current))
                {
                    if (clipSource == ClipSource.ClipProperty)
                    {
                        graphics.Clip = region;
                    }
                    else
                    {
                        graphics.SetClip(region, CombineMode.Replace);
                    }

                    region.MakeEmpty();
                    region.Union(s_operand);
                }

                break;
            case ClipSource.SetClipPath:
                using (GraphicsPath path = new())
                {
                    path.AddRectangle(s_current);
                    graphics.SetClip(path);
                    path.Reset();
                    path.AddRectangle(s_operand);
                }

                break;
            case ClipSource.SetClipGraphics:
                using (Bitmap sourceBitmap = CreateBitmap())
                using (Graphics source = Graphics.FromImage(sourceBitmap))
                {
                    source.SetClip(s_current);
                    graphics.SetClip(source);
                    source.SetClip(s_operand);
                }

                break;
        }

        Assert.Equal((RectangleF)s_current, graphics.ClipBounds);

        FillAll(graphics);

        AssertPixels(bitmap, s_current.Contains);
    }

    public static TheoryData<bool, int, int> TranslateClip_TestData() => new()
    {
        { false, 10, 3 },
        { true, 10, 3 },
        { false, -2, -1 },
        { true, -2, -1 }
    };

    // Translating the clip moves the painted area by the offset; the original location is no
    // longer painted unless the moved clip still covers it.
    [Theory]
    [MemberData(nameof(TranslateClip_TestData))]
    public void TranslateClip_MovesPaintedArea(bool useFloatOverload, int dx, int dy)
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle clip = new(4, 3, 4, 4);
        graphics.SetClip(clip);

        if (useFloatOverload)
        {
            graphics.TranslateClip((float)dx, (float)dy);
        }
        else
        {
            graphics.TranslateClip(dx, dy);
        }

        Rectangle expected = clip;
        expected.Offset(dx, dy);
        Assert.Equal((RectangleF)expected, graphics.ClipBounds);

        FillAll(graphics);

        AssertPixels(bitmap, expected.Contains);
    }

    // GDI+ snaps a fractional clip on an untransformed graphics object to whole pixels by moving
    // each edge up to the next pixel boundary. The fractional values must reach GDI+ unchanged:
    // truncating them to integers first would move the edges down instead and paint other pixels.
    [Fact]
    public void SetClipAndTranslateClip_Fractional_SnapsEdgesUpToWholePixels()
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);

        // Edges 2.25-8.25 and 1.25-5.25 snap to 3-9 and 2-6; truncation would give 2-8 and 1-5.
        graphics.SetClip(new RectangleF(2.25f, 1.25f, 6f, 4f));
        Rectangle snapped = new(3, 2, 6, 4);
        Assert.Equal((RectangleF)snapped, graphics.ClipBounds);

        FillAll(graphics);
        AssertPixels(bitmap, snapped.Contains);

        // Moving the whole-pixel clip by 1.25 and 0.25 snaps to an offset of 2 and 1; truncating
        // the offsets would move it by only 1 and 0.
        using Bitmap translatedBitmap = CreateBitmap();
        using Graphics translated = Graphics.FromImage(translatedBitmap);
        translated.SetClip(new Rectangle(2, 1, 6, 4));
        translated.TranslateClip(1.25f, 0.25f);
        Rectangle moved = new(4, 2, 6, 4);
        Assert.Equal((RectangleF)moved, translated.ClipBounds);

        FillAll(translated);
        AssertPixels(translatedBitmap, moved.Contains);
    }

    // ResetClip removes a combined clip so the whole bitmap is painted, and a later combine
    // starts from the unbounded clip rather than the previous one.
    [Fact]
    public void ResetClip_RemovesCombinedClip()
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(s_current);
        graphics.SetClip(s_operand, CombineMode.Xor);
        graphics.TranslateClip(1, 0);

        graphics.ResetClip();
        FillAll(graphics);

        AssertPixels(bitmap, (x, y) => true);

        using Bitmap secondBitmap = CreateBitmap();
        using Graphics second = Graphics.FromImage(secondBitmap);
        second.SetClip(s_current);
        second.ResetClip();
        second.IntersectClip(s_operand);
        FillAll(second);

        AssertPixels(secondBitmap, s_operand.Contains);
    }

    public static TheoryData<ClipOperand, CombineMode> InvalidCombineMode_TestData()
    {
        TheoryData<ClipOperand, CombineMode> data = [];
        foreach (ClipOperand operand in Enum.GetValues<ClipOperand>())
        {
            data.Add(operand, (CombineMode)(-1));
            data.Add(operand, CombineMode.Complement + 1);
        }

        return data;
    }

    // Combine modes outside the defined range are rejected by GDI+ and leave the clip unchanged.
    [Theory]
    [MemberData(nameof(InvalidCombineMode_TestData))]
    public void SetClip_InvalidCombineMode_ThrowsArgumentException(ClipOperand operand, CombineMode combineMode)
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Region region = CreateOperandRegion();
        using GraphicsPath path = CreateOperandPath();
        using Bitmap sourceBitmap = CreateBitmap();
        using Graphics source = CreateOperandGraphics(sourceBitmap);
        graphics.SetClip(s_current);

        Action setClip = operand switch
        {
            ClipOperand.Rectangle => () => graphics.SetClip(s_operand, combineMode),
            ClipOperand.RectangleF => () => graphics.SetClip((RectangleF)s_operand, combineMode),
            ClipOperand.Path => () => graphics.SetClip(path, combineMode),
            ClipOperand.Region => () => graphics.SetClip(region, combineMode),
            _ => () => graphics.SetClip(source, combineMode)
        };

        AssertExtensions.Throws<ArgumentException>(null, setClip);

        AssertClipIsCurrent(graphics, bitmap);
    }

    [Fact]
    public void ClipOperations_NullOperand_ThrowsArgumentNullException()
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);

        AssertExtensions.Throws<ArgumentNullException>("region", () => graphics.Clip = null);
        AssertExtensions.Throws<ArgumentNullException>("g", () => graphics.SetClip((Graphics)null));
        AssertExtensions.Throws<ArgumentNullException>("g", () => graphics.SetClip((Graphics)null, CombineMode.Union));
        AssertExtensions.Throws<ArgumentNullException>("path", () => graphics.SetClip((GraphicsPath)null));
        AssertExtensions.Throws<ArgumentNullException>("path", () => graphics.SetClip((GraphicsPath)null, CombineMode.Union));
        AssertExtensions.Throws<ArgumentNullException>("region", () => graphics.SetClip((Region)null, CombineMode.Union));
        AssertExtensions.Throws<ArgumentNullException>("region", () => graphics.IntersectClip((Region)null));
        AssertExtensions.Throws<ArgumentNullException>("region", () => graphics.ExcludeClip((Region)null));
    }

    // A disposed graphics object cannot supply its clip, so it is rejected as an operand and the
    // target clip is unchanged.
    [Fact]
    public void SetClip_DisposedGraphicsOperand_ThrowsArgumentException()
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Bitmap sourceBitmap = CreateBitmap();
        Graphics source = Graphics.FromImage(sourceBitmap);
        source.Dispose();
        graphics.SetClip(s_current);

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SetClip(source));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SetClip(source, CombineMode.Union));

        AssertClipIsCurrent(graphics, bitmap);
    }

    // While the device context is held, clip operations are rejected and the clip is unchanged.
    [Fact]
    public void ClipOperations_Busy_ThrowsInvalidOperationException()
    {
        using Bitmap bitmap = CreateBitmap();
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Region region = CreateOperandRegion();
        using GraphicsPath path = CreateOperandPath();
        using Bitmap sourceBitmap = CreateBitmap();
        using Graphics source = CreateOperandGraphics(sourceBitmap);
        graphics.SetClip(s_current);

        graphics.GetHdc();
        try
        {
            Assert.Throws<InvalidOperationException>(() => graphics.Clip);
            Assert.Throws<InvalidOperationException>(() => graphics.Clip = region);
            Assert.Throws<InvalidOperationException>(() => graphics.ClipBounds);
            Assert.Throws<InvalidOperationException>(() => graphics.SetClip(s_operand, CombineMode.Union));
            Assert.Throws<InvalidOperationException>(() => graphics.SetClip(path, CombineMode.Union));
            Assert.Throws<InvalidOperationException>(() => graphics.SetClip(region, CombineMode.Union));
            Assert.Throws<InvalidOperationException>(() => graphics.SetClip(source, CombineMode.Union));
            Assert.Throws<InvalidOperationException>(() => graphics.IntersectClip(s_operand));
            Assert.Throws<InvalidOperationException>(() => graphics.ExcludeClip(s_operand));
            Assert.Throws<InvalidOperationException>(graphics.ResetClip);
            Assert.Throws<InvalidOperationException>(() => graphics.TranslateClip(1, 1));
            Assert.Throws<InvalidOperationException>(() => graphics.TranslateClip(1f, 1f));
        }
        finally
        {
            graphics.ReleaseHdc();
        }

        AssertClipIsCurrent(graphics, bitmap);
    }

    [Fact]
    public void ClipOperations_Disposed_ThrowsArgumentException()
    {
        using Bitmap bitmap = CreateBitmap();
        using Region region = CreateOperandRegion();
        using GraphicsPath path = CreateOperandPath();
        using Bitmap sourceBitmap = CreateBitmap();
        using Graphics source = CreateOperandGraphics(sourceBitmap);
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.Clip);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.Clip = region);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ClipBounds);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SetClip(s_operand, CombineMode.Union));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SetClip(path, CombineMode.Union));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SetClip(region, CombineMode.Union));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SetClip(source, CombineMode.Union));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.IntersectClip(s_operand));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.ExcludeClip(s_operand));
        AssertExtensions.Throws<ArgumentException>(null, graphics.ResetClip);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TranslateClip(1, 1));
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.TranslateClip(1f, 1f));
    }

    private static Bitmap CreateBitmap() => new(Width, Height, PixelFormat.Format32bppArgb);

    private static bool HasExtraRectangle(ClipOperand operand) =>
        operand is ClipOperand.Path or ClipOperand.Region or ClipOperand.Graphics;

    private static Region CreateOperandRegion()
    {
        Region region = new(s_operand);
        region.Union(s_operandExtra);
        return region;
    }

    private static GraphicsPath CreateOperandPath()
    {
        GraphicsPath path = new();
        path.AddRectangle(s_operand);
        path.AddRectangle(s_operandExtra);
        return path;
    }

    private static Graphics CreateOperandGraphics(Bitmap bitmap)
    {
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(s_operand);
        graphics.SetClip(s_operandExtra, CombineMode.Union);
        return graphics;
    }

    private static void ApplyOperand(Graphics graphics, ClipOperand operand, CombineMode combineMode)
    {
        switch (operand)
        {
            case ClipOperand.Rectangle:
                graphics.SetClip(s_operand, combineMode);
                break;
            case ClipOperand.RectangleF:
                graphics.SetClip((RectangleF)s_operand, combineMode);
                break;
            case ClipOperand.Path:
                using (GraphicsPath path = CreateOperandPath())
                {
                    graphics.SetClip(path, combineMode);
                }

                break;
            case ClipOperand.Region:
                using (Region region = CreateOperandRegion())
                {
                    graphics.SetClip(region, combineMode);
                }

                break;
            case ClipOperand.Graphics:
                using (Bitmap sourceBitmap = CreateBitmap())
                using (Graphics source = CreateOperandGraphics(sourceBitmap))
                {
                    graphics.SetClip(source, combineMode);
                }

                break;
        }
    }

    private static bool Expected(
        int x,
        int y,
        bool hasExtra,
        bool currentOnlyPainted,
        bool bothPainted,
        bool operandOnlyPainted)
    {
        bool inCurrent = s_current.Contains(x, y);
        bool inOperand = s_operand.Contains(x, y) || (hasExtra && s_operandExtra.Contains(x, y));
        return inCurrent
            ? inOperand ? bothPainted : currentOnlyPainted
            : inOperand && operandOnlyPainted;
    }

    private static void FillAll(Graphics graphics)
    {
        using SolidBrush brush = new(Color.Red);
        graphics.FillRectangle(brush, 0, 0, Width, Height);
    }

    // Fills through the clip and checks that exactly the current clip was painted. Pixels outside
    // it are compared with their values before the fill, because taking and releasing a device
    // context can rewrite the alpha of untouched pixels.
    private static void AssertClipIsCurrent(Graphics graphics, Bitmap bitmap)
    {
        Assert.Equal((RectangleF)s_current, graphics.ClipBounds);

        int[,] before = new int[Width, Height];
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                before[x, y] = bitmap.GetPixel(x, y).ToArgb();
            }
        }

        FillAll(graphics);
        AssertPixels(bitmap, s_current.Contains, (x, y) => before[x, y]);
    }

    // Painted pixels must be exactly the fill color and all other pixels must keep the
    // background, so partially covered pixels are reported as failures.
    private static void AssertPixels(Bitmap bitmap, Func<int, int, bool> expectedPainted, Func<int, int, int> background = null)
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int expected = expectedPainted(x, y) ? s_painted : background?.Invoke(x, y) ?? 0;
                Assert.True(
                    expected == bitmap.GetPixel(x, y).ToArgb(),
                    $"Pixel ({x}, {y}) expected ARGB 0x{expected:X8} but was 0x{bitmap.GetPixel(x, y).ToArgb():X8}.");
            }
        }
    }
}
