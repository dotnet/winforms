// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class AdjustableArrowCapTests
{
    public static IEnumerable<TheoryDataRow<float, float>> Ctor_Float_Float_TestData()
    {
        yield return new(1f, 1f);
        yield return new(50f, 50f);
        yield return new(float.MaxValue, float.MaxValue);
        // Nonsensical values -- but still permitted.
        yield return new(-1f, 1f);
        yield return new(float.PositiveInfinity, 1f);
        yield return new(float.NegativeInfinity, 1f);
        yield return new(float.NaN, 1f);
        yield return new(0f, 1f);
        yield return new(0f, 0f);
        yield return new(1f, -1f);
    }

    [Theory]
    [MemberData(nameof(Ctor_Float_Float_TestData))]
    public void Ctor_Float_Float(float width, float height)
    {
        using AdjustableArrowCap arrowCap = new(width, height);
        Assert.Equal(width, arrowCap.Width);
        Assert.Equal(height, arrowCap.Height);
        Assert.True(arrowCap.Filled);
    }

    public static IEnumerable<TheoryDataRow<float, float, bool>> Ctor_Float_Float_Bool_TestData()
    {
        foreach (TheoryDataRow<float, float> data in Ctor_Float_Float_TestData())
        {
            yield return new(data.Data.Item1, data.Data.Item2, true);
            yield return new(data.Data.Item1, data.Data.Item2, false);
        }
    }

    [Theory]
    [MemberData(nameof(Ctor_Float_Float_Bool_TestData))]
    public void Ctor_Float_Float_Bool(float width, float height, bool filled)
    {
        using AdjustableArrowCap arrowCap = new(width, height, filled);
        Assert.Equal(width, arrowCap.Width);
        Assert.Equal(height, arrowCap.Height);
        Assert.Equal(filled, arrowCap.Filled);
    }

    public static IEnumerable<TheoryDataRow<object>> Properties_TestData()
    {
        yield return new(-1);
        yield return new(0);
        yield return new(10);
        yield return new(5000);
        yield return new(float.MaxValue);
        yield return new(float.PositiveInfinity);
        yield return new(float.NegativeInfinity);
        yield return new(float.NaN);
    }

    [Theory]
    [MemberData(nameof(Properties_TestData))]
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts the integers to float.
    public void Width_Set_GetReturnsExpected(float width)
#pragma warning restore xUnit1039
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        arrowCap.Width = width;
        Assert.Equal(width, arrowCap.Width);
    }

    [Theory]
    [MemberData(nameof(Properties_TestData))]
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts the integers to float.
    public void Height_Set_GetReturnsExpected(float height)
#pragma warning restore xUnit1039
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        arrowCap.Height = height;
        Assert.Equal(height, arrowCap.Height);
    }

    [Theory]
    [MemberData(nameof(Properties_TestData))]
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts the integers to float.
    public void MiddleInset_Set_GetReturnsExpected(float middleInset)
#pragma warning restore xUnit1039
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        arrowCap.MiddleInset = middleInset;
        Assert.Equal(middleInset, arrowCap.MiddleInset);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Filled_Set_GetReturnsExpected(bool filled)
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        arrowCap.Filled = filled;
        Assert.Equal(filled, arrowCap.Filled);
    }

    [Fact]
    public void Clone_Success()
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        using AdjustableArrowCap clone = Assert.IsType<AdjustableArrowCap>(arrowCap.Clone());
        Assert.NotSame(clone, arrowCap);
        Assert.Equal(clone.Width, arrowCap.Width);
        Assert.Equal(clone.Height, arrowCap.Height);
        Assert.Equal(clone.MiddleInset, arrowCap.MiddleInset);
        Assert.Equal(clone.Filled, arrowCap.Filled);
    }

    [Fact]
    public void BaseCap_ReturnsTriangle()
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        Assert.Equal(LineCap.Triangle, arrowCap.BaseCap);
    }

    private const int ImageWidth = 140;
    private const int ImageHeight = 120;
    private const int Axis = 60;
    private const int LineStartX = 20;
    private const int LineEndX = 90;
    private const float PenWidth = 2;

    // Rows this far from the line axis are outside the pen stroke, so painted pixels there belong to the arrow head.
    private const int OffAxisDistance = 4;

    [Fact]
    public void Width_Increase_WidensRenderedArrow()
    {
        // A wider arrow spreads farther across the line while keeping roughly the same length along the line.
        using AdjustableArrowCap narrow = new(12, 12);
        using AdjustableArrowCap wide = new(20, 12);

        Rectangle narrowBounds = GetOffAxisBounds(Render(narrow));
        Rectangle wideBounds = GetOffAxisBounds(Render(wide));

        Assert.InRange(narrowBounds.Height, 20, 28);
        Assert.InRange(wideBounds.Height, 36, 44);

        // The wider arrow crosses the off-axis cutoff slightly closer to the tip, so it may measure a little longer.
        Assert.InRange(wideBounds.Width - narrowBounds.Width, 0, 6);
    }

    [Fact]
    public void Height_Increase_LengthensRenderedArrow()
    {
        // A taller arrow reaches farther back along the line while keeping the same spread across the line.
        using AdjustableArrowCap shortCap = new(12, 12);
        using AdjustableArrowCap longCap = new(12, 20);

        Rectangle shortBounds = GetOffAxisBounds(Render(shortCap));
        Rectangle longBounds = GetOffAxisBounds(Render(longCap));

        // Scaled by the pen width the arrows are 24 and 40 pixels long; the off-axis cutoff trims about 8 and 13 pixels
        // from their narrow tips.
        Assert.InRange(shortBounds.Width, 12, 20);
        Assert.InRange(longBounds.Width, 23, 31);
        Assert.InRange(longBounds.Height - shortBounds.Height, -2, 2);
    }

    [Fact]
    public void Filled_False_RendersHollowArrowWithSameOutline()
    {
        // An unfilled arrow draws only its outline: it spans the same area as the filled arrow but leaves the inside empty.
        using AdjustableArrowCap filledCap = new(16, 12, isFilled: true);
        using AdjustableArrowCap hollowCap = new(16, 12, isFilled: false);

        bool[,] filled = Render(filledCap);
        bool[,] hollow = Render(hollowCap);
        Rectangle filledBounds = GetOffAxisBounds(filled);
        Rectangle hollowBounds = GetOffAxisBounds(hollow);

        Assert.InRange(hollowBounds.Left - filledBounds.Left, -3, 3);
        Assert.InRange(hollowBounds.Right - filledBounds.Right, -3, 3);
        Assert.InRange(hollowBounds.Top - filledBounds.Top, -3, 3);
        Assert.InRange(hollowBounds.Bottom - filledBounds.Bottom, -3, 3);
        Assert.True(CountOffAxis(hollow) < CountOffAxis(filled), "Hollow arrow painted at least as many pixels as the filled arrow.");

        // A point a quarter of the way from the base towards the tip, just off the line, is inside the arrow head.
        int interiorX = filledBounds.Left + (filledBounds.Width / 4);
        int interiorY = Axis + (filledBounds.Height / 6);
        Assert.True(filled[interiorX, interiorY]);
        Assert.False(hollow[interiorX, interiorY]);
    }

    [Fact]
    public void MiddleInset_Positive_NotchesArrowBase()
    {
        // A positive middle inset pulls the midpoint of the base towards the tip, cutting a notch out of the filled arrow
        // while keeping the base corners (and so the spread across the line) in place.
        using AdjustableArrowCap plainCap = new(16, 16);
        using AdjustableArrowCap notchedCap = new(16, 16) { MiddleInset = 8 };

        bool[,] plain = Render(plainCap);
        bool[,] notched = Render(notchedCap);
        Rectangle plainBounds = GetOffAxisBounds(plain);
        Rectangle notchedBounds = GetOffAxisBounds(notched);

        // The base corners stay put, so the notched arrow reaches as far back and as far across the line as the plain one.
        Assert.InRange(notchedBounds.Left - plainBounds.Left, -2, 2);
        Assert.InRange(notchedBounds.Top - plainBounds.Top, -2, 2);
        Assert.InRange(notchedBounds.Bottom - plainBounds.Bottom, -2, 2);
        Assert.True(CountOffAxis(notched) < CountOffAxis(plain) * 0.8, $"Notched arrow painted {CountOffAxis(notched)} pixels; plain arrow {CountOffAxis(plain)}.");

        // Just in front of the base, off the line, lies inside the notch.
        int notchX = plainBounds.Left + 3;
        int notchY = Axis + 5;
        Assert.True(plain[notchX, notchY]);
        Assert.False(notched[notchX, notchY]);

        // Clearing the inset on the same cap removes the notch again.
        notchedCap.MiddleInset = 0;
        AssertSameRendering(plain, Render(notchedCap));
    }

    [Fact]
    public void MiddleInset_Negative_ExtendsArrowBaseAwayFromTip()
    {
        // A negative middle inset pushes the midpoint of the base away from the tip; at minus the height the filled
        // arrow becomes a diamond that reaches much farther back along the line, with the same tip and spread.
        using AdjustableArrowCap plainCap = new(16, 16);
        using AdjustableArrowCap diamondCap = new(16, 16) { MiddleInset = -16 };

        Rectangle plainBounds = GetOffAxisBounds(Render(plainCap));
        Rectangle diamondBounds = GetOffAxisBounds(Render(diamondCap));

        Assert.True(diamondBounds.Left <= plainBounds.Left - 16, $"Diamond arrow starts at x = {diamondBounds.Left}; plain arrow at x = {plainBounds.Left}.");

        // The rear half mirrors the front half, so it reaches back about as far as the plain arrow reaches forward.
        int rearExtension = plainBounds.Left - diamondBounds.Left;
        Assert.InRange(rearExtension - plainBounds.Width, -3, 3);
        Assert.InRange(diamondBounds.Right - plainBounds.Right, -2, 2);
        Assert.InRange(diamondBounds.Top - plainBounds.Top, -2, 2);
        Assert.InRange(diamondBounds.Bottom - plainBounds.Bottom, -2, 2);
    }

    [Theory]
    [InlineData(16f)]
    [InlineData(20f)]
    public void MiddleInset_AtLeastHeight_FilledArrowDisappears(float middleInset)
    {
        // When the base midpoint is pulled all the way to (or past) the tip, a filled arrow has no area left to draw.
        using AdjustableArrowCap visibleCap = new(16, 16);
        using AdjustableArrowCap collapsedCap = new(16, 16) { MiddleInset = middleInset };

        bool[,] visible = Render(visibleCap);
        Assert.True(CountOffAxis(visible) > 0);

        bool[,] collapsed = Render(collapsedCap);

        // The line itself is still drawn, in the same place as under a visible arrow; only the cap is gone. Take the rows
        // the shaft paints well before the endpoint, then require that nothing anywhere in the image (including around the
        // endpoint) is painted outside those rows.
        int shaftX = LineStartX + 10;
        int shaftTop = int.MaxValue, shaftBottom = int.MinValue;
        for (int y = 0; y < ImageHeight; y++)
        {
            Assert.Equal(visible[shaftX, y], collapsed[shaftX, y]);
            if (collapsed[shaftX, y])
            {
                shaftTop = Math.Min(shaftTop, y);
                shaftBottom = Math.Max(shaftBottom, y);
            }
        }

        Assert.True(shaftTop <= shaftBottom, "The line shaft was not drawn.");
        Assert.InRange(shaftBottom - shaftTop + 1, 1, (int)PenWidth + 1);

        int strayPixels = 0;
        for (int x = 0; x < ImageWidth; x++)
        {
            for (int y = 0; y < ImageHeight; y++)
            {
                if (collapsed[x, y] && (y < shaftTop || y > shaftBottom))
                {
                    strayPixels++;
                }
            }
        }

        Assert.Equal(0, strayPixels);

        // Within the shaft rows the line is one unbroken run from its start point that never reaches past its end point.
        // Where it stops short of the end point is left to GDI+, which may shorten a capped line.
        int shaftStart = int.MaxValue, shaftEnd = int.MinValue, paintedColumns = 0;
        for (int x = 0; x < ImageWidth; x++)
        {
            if (collapsed[x, shaftTop] || collapsed[x, shaftBottom])
            {
                shaftStart = Math.Min(shaftStart, x);
                shaftEnd = Math.Max(shaftEnd, x);
                paintedColumns++;
            }
        }

        Assert.InRange(shaftStart, LineStartX - 1, LineStartX + 1);
        Assert.True(shaftEnd <= LineEndX + 1, $"The line extends to x = {shaftEnd}, past its end point.");
        Assert.Equal(shaftEnd - shaftStart + 1, paintedColumns);
    }

    [Theory]
    [InlineData(8f)]
    [InlineData(16f)]
    [InlineData(20f)]
    public void MiddleInset_HollowArrow_DoesNotChangeRendering(float middleInset)
    {
        // The middle inset only reshapes filled arrows: an unfilled arrow draws the same outline whatever its inset,
        // even when the inset reaches or passes the arrow height.
        using AdjustableArrowCap plainCap = new(16, 16, isFilled: false);
        using AdjustableArrowCap insetCap = new(16, 16, isFilled: false) { MiddleInset = middleInset };

        AssertSameRendering(Render(plainCap), Render(insetCap));
    }

    [Fact]
    public void Setters_ChangeRenderedArrowLikeConstructorArguments()
    {
        // Changing dimensions and fill state on an existing cap renders exactly like a cap created with those values,
        // after every individual change rather than only once all changes are made.
        using AdjustableArrowCap defaultFilled = new(16, 12);
        using AdjustableArrowCap explicitFilled = new(16, 12, isFilled: true);
        AssertSameRendering(Render(explicitFilled), Render(defaultFilled));

        using AdjustableArrowCap mutated = new(6, 6, isFilled: true);

        mutated.Width = 16;
        using AdjustableArrowCap widened = new(16, 6, isFilled: true);
        AssertSameRendering(Render(widened), Render(mutated));

        mutated.Height = 12;
        using AdjustableArrowCap lengthened = new(16, 12, isFilled: true);
        AssertSameRendering(Render(lengthened), Render(mutated));

        mutated.Filled = false;
        using AdjustableArrowCap hollowed = new(16, 12, isFilled: false);
        AssertSameRendering(Render(hollowed), Render(mutated));

        mutated.Filled = true;
        AssertSameRendering(Render(lengthened), Render(mutated));

        // Resizing a cap that is already hollow redraws its outline at the new size after each change too.
        using AdjustableArrowCap mutatedHollow = new(6, 6, isFilled: false);

        mutatedHollow.Width = 16;
        using AdjustableArrowCap widenedHollow = new(16, 6, isFilled: false);
        AssertSameRendering(Render(widenedHollow), Render(mutatedHollow));

        mutatedHollow.Height = 12;
        AssertSameRendering(Render(hollowed), Render(mutatedHollow));

        // A stored middle inset has no effect while the cap is hollow and takes effect again once it is refilled.
        using AdjustableArrowCap toggled = new(16, 16) { MiddleInset = 8 };
        toggled.Filled = false;
        using AdjustableArrowCap hollowPlain = new(16, 16, isFilled: false);
        AssertSameRendering(Render(hollowPlain), Render(toggled));

        toggled.Filled = true;
        using AdjustableArrowCap notched = new(16, 16) { MiddleInset = 8 };
        AssertSameRendering(Render(notched), Render(toggled));
    }

    [Fact]
    public void WidthScale_Increase_EnlargesRenderedArrow()
    {
        // The inherited width scale multiplies the arrow size on top of the pen width.
        using AdjustableArrowCap unscaled = new(10, 10);
        using AdjustableArrowCap scaled = new(10, 10) { WidthScale = 2 };

        Rectangle unscaledBounds = GetOffAxisBounds(Render(unscaled));
        Rectangle scaledBounds = GetOffAxisBounds(Render(scaled));

        Assert.InRange(unscaledBounds.Height, 16, 24);
        Assert.InRange(scaledBounds.Height, 36, 44);

        // Scaling doubles the arrow length too: well beyond the small gain a merely wider arrow shows at the off-axis cutoff.
        Assert.InRange(scaledBounds.Width - unscaledBounds.Width, 12, 28);
    }

    [Fact]
    public void Clone_NonDefault_PreservesGeometryAndInheritedState()
    {
        // A clone of a customized arrow keeps its type, its arrow settings and the inherited width scale and line join,
        // and renders identically.
        using AdjustableArrowCap arrowCap = new(16, 12, isFilled: false)
        {
            MiddleInset = 3,
            WidthScale = 1.5f,
            StrokeJoin = LineJoin.Round
        };

        using AdjustableArrowCap clone = Assert.IsType<AdjustableArrowCap>(arrowCap.Clone());

        Assert.Equal(16, clone.Width);
        Assert.Equal(12, clone.Height);
        Assert.Equal(3, clone.MiddleInset);
        Assert.False(clone.Filled);
        Assert.Equal(1.5f, clone.WidthScale);
        Assert.Equal(LineJoin.Round, clone.StrokeJoin);

        AssertSameRendering(Render(arrowCap), Render(clone));
    }

    [Fact]
    public void Clone_ChangesDoNotAffectOtherInstance()
    {
        // The source and its clone are separate native caps: changing either one leaves the other's values and shape intact.
        using AdjustableArrowCap source = new(12, 12);
        bool[,] sourceRendering = Render(source);
        using AdjustableArrowCap clone = Assert.IsType<AdjustableArrowCap>(source.Clone());
        bool[,] cloneRendering = Render(clone);

        clone.Width = 20;
        clone.Height = 20;
        clone.MiddleInset = 4;
        clone.Filled = false;
        clone.WidthScale = 2;

        Assert.Equal(12, source.Width);
        Assert.Equal(12, source.Height);
        Assert.Equal(0, source.MiddleInset);
        Assert.True(source.Filled);
        Assert.Equal(1, source.WidthScale);
        AssertSameRendering(sourceRendering, Render(source));

        using AdjustableArrowCap secondClone = Assert.IsType<AdjustableArrowCap>(source.Clone());
        source.Width = 4;
        source.Height = 4;
        source.Filled = false;

        Assert.Equal(12, secondClone.Width);
        Assert.Equal(12, secondClone.Height);
        Assert.True(secondClone.Filled);
        AssertSameRendering(cloneRendering, Render(secondClone));
    }

    [Fact]
    public void Clone_SurvivesSourceDisposal()
    {
        // Disposing the source cap must not invalidate a clone taken from it.
        AdjustableArrowCap source = new(16, 12) { MiddleInset = 2 };
        bool[,] sourceRendering = Render(source);
        using AdjustableArrowCap clone = Assert.IsType<AdjustableArrowCap>(source.Clone());
        source.Dispose();

        Assert.Equal(16, clone.Width);
        Assert.Equal(12, clone.Height);
        Assert.Equal(2, clone.MiddleInset);
        Assert.True(clone.Filled);
        AssertSameRendering(sourceRendering, Render(clone));
    }

    [Fact]
    public void Disposed_MembersThrowArgumentException()
    {
        // After disposal the native cap is gone: arrow and inherited members fail, while disposing again is harmless.
        AdjustableArrowCap arrowCap = new(10, 10);
        arrowCap.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => arrowCap.Width);
        AssertExtensions.Throws<ArgumentException>(null, () => arrowCap.Width = 1);
        AssertExtensions.Throws<ArgumentException>(null, () => arrowCap.Height);
        AssertExtensions.Throws<ArgumentException>(null, () => arrowCap.Height = 1);
        AssertExtensions.Throws<ArgumentException>(null, () => arrowCap.MiddleInset);
        AssertExtensions.Throws<ArgumentException>(null, () => arrowCap.MiddleInset = 1);
        AssertExtensions.Throws<ArgumentException>(null, () => arrowCap.Filled);
        AssertExtensions.Throws<ArgumentException>(null, () => arrowCap.Filled = false);
        AssertExtensions.Throws<ArgumentException>(null, () => arrowCap.BaseCap);
        AssertExtensions.Throws<ArgumentException>(null, () => arrowCap.WidthScale);
        AssertExtensions.Throws<ArgumentException>(null, arrowCap.Clone);

        arrowCap.Dispose();
    }

    private static bool[,] Render(AdjustableArrowCap arrowCap)
    {
        using Bitmap bitmap = new(ImageWidth, ImageHeight);

        using (Graphics graphics = Graphics.FromImage(bitmap))
        using (Pen pen = new(Color.Black, PenWidth))
        {
            // Pixel page units with an identity transform map coordinates and pen width one-to-one onto bitmap pixels,
            // so the rendered geometry does not depend on the bitmap's resolution.
            graphics.PageUnit = GraphicsUnit.Pixel;
            graphics.PageScale = 1;
            graphics.Clear(Color.White);
            pen.CustomEndCap = arrowCap;
            graphics.DrawLine(pen, LineStartX, Axis, LineEndX, Axis);
        }

        bool[,] painted = new bool[ImageWidth, ImageHeight];
        for (int x = 0; x < ImageWidth; x++)
        {
            for (int y = 0; y < ImageHeight; y++)
            {
                painted[x, y] = bitmap.GetPixel(x, y).R < 128;
            }
        }

        return painted;
    }

    private static void AssertSameRendering(bool[,] expected, bool[,] actual)
    {
        Assert.True(CountOffAxis(expected) > 0, "The reference rendering has no visible arrow head.");

        int differences = 0;
        for (int x = 0; x < ImageWidth; x++)
        {
            for (int y = 0; y < ImageHeight; y++)
            {
                if (expected[x, y] != actual[x, y])
                {
                    differences++;
                }
            }
        }

        Assert.True(differences == 0, $"{differences} pixels differ between the renderings.");
    }

    private static Rectangle GetOffAxisBounds(bool[,] painted)
    {
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        for (int x = 0; x < ImageWidth; x++)
        {
            for (int y = 0; y < ImageHeight; y++)
            {
                if (painted[x, y] && Math.Abs(y - Axis) >= OffAxisDistance)
                {
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x);
                    bottom = Math.Max(bottom, y);
                }
            }
        }

        Assert.True(left <= right, "No arrow head pixels were painted off the line axis.");
        return Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }

    private static int CountOffAxis(bool[,] painted)
    {
        int count = 0;
        for (int x = 0; x < ImageWidth; x++)
        {
            for (int y = 0; y < ImageHeight; y++)
            {
                if (painted[x, y] && Math.Abs(y - Axis) >= OffAxisDistance)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
