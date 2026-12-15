// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace System.Drawing.Tests;

public class PensTests
{
    public static IEnumerable<TheoryDataRow<Func<Pen>, Color>> Pens_TestData()
    {
        yield return Pen(() => Pens.AliceBlue, Color.AliceBlue);
        yield return Pen(() => Pens.AntiqueWhite, Color.AntiqueWhite);
        yield return Pen(() => Pens.Aqua, Color.Aqua);
        yield return Pen(() => Pens.Aquamarine, Color.Aquamarine);
        yield return Pen(() => Pens.Azure, Color.Azure);
        yield return Pen(() => Pens.Beige, Color.Beige);
        yield return Pen(() => Pens.Bisque, Color.Bisque);
        yield return Pen(() => Pens.Black, Color.Black);
        yield return Pen(() => Pens.BlanchedAlmond, Color.BlanchedAlmond);
        yield return Pen(() => Pens.Blue, Color.Blue);
        yield return Pen(() => Pens.BlueViolet, Color.BlueViolet);
        yield return Pen(() => Pens.Brown, Color.Brown);
        yield return Pen(() => Pens.BurlyWood, Color.BurlyWood);
        yield return Pen(() => Pens.CadetBlue, Color.CadetBlue);
        yield return Pen(() => Pens.Chartreuse, Color.Chartreuse);
        yield return Pen(() => Pens.Chocolate, Color.Chocolate);
        yield return Pen(() => Pens.Coral, Color.Coral);
        yield return Pen(() => Pens.CornflowerBlue, Color.CornflowerBlue);
        yield return Pen(() => Pens.Cornsilk, Color.Cornsilk);
        yield return Pen(() => Pens.Crimson, Color.Crimson);
        yield return Pen(() => Pens.Cyan, Color.Cyan);
        yield return Pen(() => Pens.DarkBlue, Color.DarkBlue);
        yield return Pen(() => Pens.DarkCyan, Color.DarkCyan);
        yield return Pen(() => Pens.DarkGoldenrod, Color.DarkGoldenrod);
        yield return Pen(() => Pens.DarkGray, Color.DarkGray);
        yield return Pen(() => Pens.DarkGreen, Color.DarkGreen);
        yield return Pen(() => Pens.DarkKhaki, Color.DarkKhaki);
        yield return Pen(() => Pens.DarkMagenta, Color.DarkMagenta);
        yield return Pen(() => Pens.DarkOliveGreen, Color.DarkOliveGreen);
        yield return Pen(() => Pens.DarkOrange, Color.DarkOrange);
        yield return Pen(() => Pens.DarkOrchid, Color.DarkOrchid);
        yield return Pen(() => Pens.DarkRed, Color.DarkRed);
        yield return Pen(() => Pens.DarkSalmon, Color.DarkSalmon);
        yield return Pen(() => Pens.DarkSeaGreen, Color.DarkSeaGreen);
        yield return Pen(() => Pens.DarkSlateBlue, Color.DarkSlateBlue);
        yield return Pen(() => Pens.DarkSlateGray, Color.DarkSlateGray);
        yield return Pen(() => Pens.DarkTurquoise, Color.DarkTurquoise);
        yield return Pen(() => Pens.DarkViolet, Color.DarkViolet);
        yield return Pen(() => Pens.DeepPink, Color.DeepPink);
        yield return Pen(() => Pens.DeepSkyBlue, Color.DeepSkyBlue);
        yield return Pen(() => Pens.DimGray, Color.DimGray);
        yield return Pen(() => Pens.DodgerBlue, Color.DodgerBlue);
        yield return Pen(() => Pens.Firebrick, Color.Firebrick);
        yield return Pen(() => Pens.FloralWhite, Color.FloralWhite);
        yield return Pen(() => Pens.ForestGreen, Color.ForestGreen);
        yield return Pen(() => Pens.Fuchsia, Color.Fuchsia);
        yield return Pen(() => Pens.Gainsboro, Color.Gainsboro);
        yield return Pen(() => Pens.GhostWhite, Color.GhostWhite);
        yield return Pen(() => Pens.Gold, Color.Gold);
        yield return Pen(() => Pens.Goldenrod, Color.Goldenrod);
        yield return Pen(() => Pens.Gray, Color.Gray);
        yield return Pen(() => Pens.Green, Color.Green);
        yield return Pen(() => Pens.GreenYellow, Color.GreenYellow);
        yield return Pen(() => Pens.Honeydew, Color.Honeydew);
        yield return Pen(() => Pens.HotPink, Color.HotPink);
        yield return Pen(() => Pens.IndianRed, Color.IndianRed);
        yield return Pen(() => Pens.Indigo, Color.Indigo);
        yield return Pen(() => Pens.Ivory, Color.Ivory);
        yield return Pen(() => Pens.Khaki, Color.Khaki);
        yield return Pen(() => Pens.Lavender, Color.Lavender);
        yield return Pen(() => Pens.LavenderBlush, Color.LavenderBlush);
        yield return Pen(() => Pens.LawnGreen, Color.LawnGreen);
        yield return Pen(() => Pens.LemonChiffon, Color.LemonChiffon);
        yield return Pen(() => Pens.LightBlue, Color.LightBlue);
        yield return Pen(() => Pens.LightCoral, Color.LightCoral);
        yield return Pen(() => Pens.LightCyan, Color.LightCyan);
        yield return Pen(() => Pens.LightGoldenrodYellow, Color.LightGoldenrodYellow);
        yield return Pen(() => Pens.LightGray, Color.LightGray);
        yield return Pen(() => Pens.LightGreen, Color.LightGreen);
        yield return Pen(() => Pens.LightPink, Color.LightPink);
        yield return Pen(() => Pens.LightSalmon, Color.LightSalmon);
        yield return Pen(() => Pens.LightSeaGreen, Color.LightSeaGreen);
        yield return Pen(() => Pens.LightSkyBlue, Color.LightSkyBlue);
        yield return Pen(() => Pens.LightSlateGray, Color.LightSlateGray);
        yield return Pen(() => Pens.LightSteelBlue, Color.LightSteelBlue);
        yield return Pen(() => Pens.LightYellow, Color.LightYellow);
        yield return Pen(() => Pens.Lime, Color.Lime);
        yield return Pen(() => Pens.LimeGreen, Color.LimeGreen);
        yield return Pen(() => Pens.Linen, Color.Linen);
        yield return Pen(() => Pens.Magenta, Color.Magenta);
        yield return Pen(() => Pens.Maroon, Color.Maroon);
        yield return Pen(() => Pens.MediumAquamarine, Color.MediumAquamarine);
        yield return Pen(() => Pens.MediumBlue, Color.MediumBlue);
        yield return Pen(() => Pens.MediumOrchid, Color.MediumOrchid);
        yield return Pen(() => Pens.MediumPurple, Color.MediumPurple);
        yield return Pen(() => Pens.MediumSeaGreen, Color.MediumSeaGreen);
        yield return Pen(() => Pens.MediumSlateBlue, Color.MediumSlateBlue);
        yield return Pen(() => Pens.MediumSpringGreen, Color.MediumSpringGreen);
        yield return Pen(() => Pens.MediumTurquoise, Color.MediumTurquoise);
        yield return Pen(() => Pens.MediumVioletRed, Color.MediumVioletRed);
        yield return Pen(() => Pens.MidnightBlue, Color.MidnightBlue);
        yield return Pen(() => Pens.MintCream, Color.MintCream);
        yield return Pen(() => Pens.MistyRose, Color.MistyRose);
        yield return Pen(() => Pens.Moccasin, Color.Moccasin);
        yield return Pen(() => Pens.NavajoWhite, Color.NavajoWhite);
        yield return Pen(() => Pens.Navy, Color.Navy);
        yield return Pen(() => Pens.OldLace, Color.OldLace);
        yield return Pen(() => Pens.Olive, Color.Olive);
        yield return Pen(() => Pens.OliveDrab, Color.OliveDrab);
        yield return Pen(() => Pens.Orange, Color.Orange);
        yield return Pen(() => Pens.OrangeRed, Color.OrangeRed);
        yield return Pen(() => Pens.Orchid, Color.Orchid);
        yield return Pen(() => Pens.PaleGoldenrod, Color.PaleGoldenrod);
        yield return Pen(() => Pens.PaleGreen, Color.PaleGreen);
        yield return Pen(() => Pens.PaleTurquoise, Color.PaleTurquoise);
        yield return Pen(() => Pens.PaleVioletRed, Color.PaleVioletRed);
        yield return Pen(() => Pens.PapayaWhip, Color.PapayaWhip);
        yield return Pen(() => Pens.PeachPuff, Color.PeachPuff);
        yield return Pen(() => Pens.Peru, Color.Peru);
        yield return Pen(() => Pens.Pink, Color.Pink);
        yield return Pen(() => Pens.Plum, Color.Plum);
        yield return Pen(() => Pens.PowderBlue, Color.PowderBlue);
        yield return Pen(() => Pens.Purple, Color.Purple);
        yield return Pen(() => Pens.Red, Color.Red);
        yield return Pen(() => Pens.RosyBrown, Color.RosyBrown);
        yield return Pen(() => Pens.RoyalBlue, Color.RoyalBlue);
        yield return Pen(() => Pens.SaddleBrown, Color.SaddleBrown);
        yield return Pen(() => Pens.Salmon, Color.Salmon);
        yield return Pen(() => Pens.SandyBrown, Color.SandyBrown);
        yield return Pen(() => Pens.SeaGreen, Color.SeaGreen);
        yield return Pen(() => Pens.SeaShell, Color.SeaShell);
        yield return Pen(() => Pens.Sienna, Color.Sienna);
        yield return Pen(() => Pens.Silver, Color.Silver);
        yield return Pen(() => Pens.SkyBlue, Color.SkyBlue);
        yield return Pen(() => Pens.SlateBlue, Color.SlateBlue);
        yield return Pen(() => Pens.SlateGray, Color.SlateGray);
        yield return Pen(() => Pens.Snow, Color.Snow);
        yield return Pen(() => Pens.SpringGreen, Color.SpringGreen);
        yield return Pen(() => Pens.SteelBlue, Color.SteelBlue);
        yield return Pen(() => Pens.Tan, Color.Tan);
        yield return Pen(() => Pens.Teal, Color.Teal);
        yield return Pen(() => Pens.Thistle, Color.Thistle);
        yield return Pen(() => Pens.Tomato, Color.Tomato);
        yield return Pen(() => Pens.Transparent, Color.Transparent);
        yield return Pen(() => Pens.Turquoise, Color.Turquoise);
        yield return Pen(() => Pens.Violet, Color.Violet);
        yield return Pen(() => Pens.Wheat, Color.Wheat);
        yield return Pen(() => Pens.White, Color.White);
        yield return Pen(() => Pens.WhiteSmoke, Color.WhiteSmoke);
        yield return Pen(() => Pens.Yellow, Color.Yellow);
        yield return Pen(() => Pens.YellowGreen, Color.YellowGreen);
    }

    public static TheoryDataRow<Func<Pen>, Color> Pen(Func<Pen> getPen, Color expectedColor) => new(getPen, expectedColor);

    // Each stock pen is a cached, one-pixel solid pen of its named color. Disposing it, calling SetLineCap
    // or assigning any settable property is rejected without changing the shared instance.
    [Theory]
    [MemberData(nameof(Pens_TestData))]
    public void Pens_Get_ReturnsExpected(Func<Pen> getPen, Color expectedColor)
    {
        Pen pen = getPen();
        Assert.Equal(expectedColor, pen.Color);
        Assert.True(pen.Color.IsNamedColor);
        Assert.False(pen.Color.IsSystemColor);
        Assert.Equal(1.0f, pen.Width);
        Assert.Equal(PenType.SolidColor, pen.PenType);
        Assert.Equal(DashStyle.Solid, pen.DashStyle);
        Assert.Same(pen, getPen());

        AssertExtensions.Throws<ArgumentException>(null, pen.Dispose);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.SetLineCap(LineCap.ArrowAnchor, LineCap.Custom, DashCap.Round));

        // Valid values are used so that only the immutability check, not argument validation, can reject them.
        AssertExtensions.Throws<ArgumentException>(null, () => pen.Alignment = PenAlignment.Inset);
        using (SolidBrush brush = new(Color.Red))
        {
            AssertExtensions.Throws<ArgumentException>(null, () => pen.Brush = brush);
        }

        AssertExtensions.Throws<ArgumentException>(null, () => pen.Color = Color.AliceBlue);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.CompoundArray = [0.0f, 0.5f]);
        using (AdjustableArrowCap cap = new(2, 2))
        {
            AssertExtensions.Throws<ArgumentException>(null, () => pen.CustomEndCap = cap);
            AssertExtensions.Throws<ArgumentException>(null, () => pen.CustomStartCap = cap);
        }

        AssertExtensions.Throws<ArgumentException>(null, () => pen.DashCap = DashCap.Round);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.DashStyle = DashStyle.Dash);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.DashOffset = 10);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.DashPattern = [1.0f, 2.0f]);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.EndCap = LineCap.RoundAnchor);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.LineJoin = LineJoin.MiterClipped);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.MiterLimit = 20);
        AssertExtensions.Throws<ArgumentException>(null, () => pen.StartCap = LineCap.RoundAnchor);
        using (Matrix matrix = new())
        {
            AssertExtensions.Throws<ArgumentException>(null, () => pen.Transform = matrix);
        }

        AssertExtensions.Throws<ArgumentException>(null, () => pen.Width = 10);

        // The rejected operations leave the cached pen alive and unchanged.
        Pen afterRejections = getPen();
        Assert.Same(pen, afterRejections);
        Assert.Equal(expectedColor, afterRejections.Color);
        Assert.Equal(1.0f, afterRejections.Width);
        Assert.Equal(PenType.SolidColor, afterRejections.PenType);
        Assert.Equal(PenAlignment.Center, afterRejections.Alignment);
        Assert.Equal(DashStyle.Solid, afterRejections.DashStyle);
        Assert.Equal(DashCap.Flat, afterRejections.DashCap);
        Assert.Equal(LineCap.Flat, afterRejections.StartCap);
        Assert.Equal(LineCap.Flat, afterRejections.EndCap);
        Assert.Equal(LineJoin.Miter, afterRejections.LineJoin);
        Assert.Equal(10.0f, afterRejections.MiterLimit);
        Assert.Equal(0.0f, afterRejections.DashOffset);
        using Matrix transform = afterRejections.Transform;
        Assert.True(transform.IsIdentity);
    }

    // Cloning a stock pen produces a separate, mutable pen; changing and disposing the clone must not
    // affect the shared stock instance.
    [Theory]
    [MemberData(nameof(Pens_TestData))]
    public void Pens_Clone_ReturnsIndependentMutableCopy(Func<Pen> getPen, Color expectedColor)
    {
        Pen stockPen = getPen();
        Color replacementColor = Color.FromArgb(0x12, 0x34, 0x56, 0x78);

        Pen clone = Assert.IsType<Pen>(stockPen.Clone());
        try
        {
            Assert.NotSame(stockPen, clone);
            Assert.Equal(expectedColor.ToArgb(), clone.Color.ToArgb());
            Assert.Equal(1.0f, clone.Width);
            Assert.Equal(PenType.SolidColor, clone.PenType);

            clone.Color = replacementColor;
            clone.Width = 5.0f;
            clone.DashStyle = DashStyle.Dash;

            // The same values the stock pen rejects are accepted by the mutable clone.
            clone.Alignment = PenAlignment.Inset;
            clone.DashCap = DashCap.Round;
            clone.DashOffset = 10;
            clone.DashPattern = [1.0f, 2.0f];
            clone.EndCap = LineCap.RoundAnchor;
            clone.LineJoin = LineJoin.MiterClipped;
            clone.MiterLimit = 20;
            clone.StartCap = LineCap.RoundAnchor;
            clone.SetLineCap(LineCap.ArrowAnchor, LineCap.Custom, DashCap.Round);
            using (AdjustableArrowCap cap = new(2, 2))
            {
                clone.CustomEndCap = cap;
                clone.CustomStartCap = cap;
            }

            using (Matrix matrix = new())
            {
                clone.Transform = matrix;
            }

            using (SolidBrush brush = new(replacementColor))
            {
                clone.Brush = brush;
            }

            Assert.Equal(replacementColor.ToArgb(), clone.Color.ToArgb());
            Assert.Equal(replacementColor.ToArgb(), GetNativeBrushArgb(clone));
            Assert.Equal(5.0f, clone.Width);
            Assert.Equal(PenAlignment.Inset, clone.Alignment);
            Assert.Equal([1.0f, 2.0f], clone.DashPattern);
            Assert.Equal(LineJoin.MiterClipped, clone.LineJoin);
            Assert.Equal(20.0f, clone.MiterLimit);

            // GDI+ doesn't combine compound lines with inset alignment, so check the compound array on a separate clone.
            using (Pen compoundClone = Assert.IsType<Pen>(stockPen.Clone()))
            {
                compoundClone.CompoundArray = [0.0f, 0.5f];
                Assert.Equal([0.0f, 0.5f], compoundClone.CompoundArray);
            }

            Assert.Equal(expectedColor, stockPen.Color);
            Assert.Equal(expectedColor.ToArgb(), GetNativeBrushArgb(stockPen));
            Assert.Equal(1.0f, stockPen.Width);
            Assert.Equal(DashStyle.Solid, stockPen.DashStyle);
            Assert.Equal(PenAlignment.Center, stockPen.Alignment);
            Assert.Equal(LineJoin.Miter, stockPen.LineJoin);
            Assert.Equal(10.0f, stockPen.MiterLimit);
        }
        finally
        {
            clone.Dispose();
        }

        Pen afterCloneDisposed = getPen();
        Assert.Same(stockPen, afterCloneDisposed);
        Assert.Equal(expectedColor, afterCloneDisposed.Color);
        Assert.Equal(expectedColor.ToArgb(), GetNativeBrushArgb(afterCloneDisposed));
        Assert.Equal(1.0f, afterCloneDisposed.Width);
        Assert.Equal(PenType.SolidColor, afterCloneDisposed.PenType);
        Assert.Equal(DashStyle.Solid, afterCloneDisposed.DashStyle);
    }

    private static int GetNativeBrushArgb(Pen pen)
    {
        using Brush brush = pen.Brush;
        return Assert.IsType<SolidBrush>(brush).Color.ToArgb();
    }

    // Every public static Pens property returns a distinct pen whose color has the same name as the
    // property, and the explicit test data above enumerates exactly those pens.
    [Fact]
    public void Pens_TestData_CoversEveryPublicStaticPen()
    {
        PropertyInfo[] properties = typeof(Pens).GetProperties(BindingFlags.Public | BindingFlags.Static);
        Assert.NotEmpty(properties);

        HashSet<Pen> reflectedPens = new(ReferenceEqualityComparer.Instance);
        foreach (PropertyInfo property in properties)
        {
            Assert.Equal(typeof(Pen), property.PropertyType);
            Assert.False(property.CanWrite);

            Pen pen = Assert.IsType<Pen>(property.GetValue(null));
            PropertyInfo? colorProperty = typeof(Color).GetProperty(property.Name, BindingFlags.Public | BindingFlags.Static);
            Assert.NotNull(colorProperty);
            Assert.Equal((Color)colorProperty.GetValue(null)!, pen.Color);
            Assert.Equal(property.Name, pen.Color.Name);

            Assert.True(reflectedPens.Add(pen), $"Pens.{property.Name} returned a pen shared with another property.");
        }

        HashSet<Pen> testDataPens = new(ReferenceEqualityComparer.Instance);
        foreach (TheoryDataRow<Func<Pen>, Color> row in Pens_TestData())
        {
            Assert.True(testDataPens.Add(row.Data.Item1()), "Pens test data contains a duplicate pen.");
        }

        Assert.True(reflectedPens.SetEquals(testDataPens));
    }

    // Stock pens are cached per thread: another thread receives its own instance with the same color
    // and width, and the current thread's cached instance is unaffected.
    [Fact]
    public void Pens_Get_CachesSeparateInstancePerThread()
    {
        PropertyInfo[] properties = typeof(Pens).GetProperties(BindingFlags.Public | BindingFlags.Static);
        Pen[] currentThreadPens = [.. properties.Select(property => (Pen)property.GetValue(null)!)];
        (Pen Pen, Color Color, float Width, bool IsCached)[] otherThreadResults = new (Pen, Color, float, bool)[properties.Length];

        ExceptionDispatchInfo? otherThreadException = null;
        Thread thread = new(() =>
        {
            try
            {
                for (int i = 0; i < properties.Length; i++)
                {
                    Pen pen = (Pen)properties[i].GetValue(null)!;
                    otherThreadResults[i] = (pen, pen.Color, pen.Width, ReferenceEquals(pen, properties[i].GetValue(null)));
                }
            }
            catch (Exception ex)
            {
                otherThreadException = ExceptionDispatchInfo.Capture(ex);
            }
        })
        {
            IsBackground = true
        };

        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromMinutes(1)));
        otherThreadException?.Throw();

        for (int i = 0; i < properties.Length; i++)
        {
            (Pen otherPen, Color otherColor, float otherWidth, bool otherIsCached) = otherThreadResults[i];
            Assert.NotNull(otherPen);
            Assert.True(otherIsCached);
            Assert.NotSame(currentThreadPens[i], otherPen);
            Assert.Equal(currentThreadPens[i].Color, otherColor);
            Assert.Equal(1.0f, otherWidth);
            Assert.Same(currentThreadPens[i], properties[i].GetValue(null));
        }
    }

    // Unlike the Transform setter, the transform methods don't check whether a pen is read-only, so they
    // change the calling thread's cached stock pen. Document that existing behavior on a dedicated thread,
    // so the changed pens stay in that thread's cache, and confirm that the change doesn't reach the stock
    // pens cached on another thread.
    [Fact]
    public void Pens_TransformMethods_ChangeOnlyCallingThreadCachedPen()
    {
        PropertyInfo[] properties = typeof(Pens).GetProperties(BindingFlags.Public | BindingFlags.Static);
        Pen[] currentThreadPens = [.. properties.Select(property => (Pen)property.GetValue(null)!)];
        foreach (Pen pen in currentThreadPens)
        {
            using Matrix transform = pen.Transform;
            Assert.True(transform.IsIdentity);
        }

        ExceptionDispatchInfo? otherThreadException = null;
        Thread thread = new(() =>
        {
            try
            {
                using Matrix multiplier = new(1, 2, 3, 4, 5, 6);
                for (int i = 0; i < properties.Length; i++)
                {
                    PropertyInfo property = properties[i];
                    Pen pen = (Pen)property.GetValue(null)!;

                    // Confirm this thread has its own cached pen before changing it, so the runner thread's pen can't be affected.
                    Assert.NotSame(currentThreadPens[i], pen);
                    Color color = pen.Color;

                    using Matrix expected = new();
                    pen.TranslateTransform(10, 20);
                    expected.Translate(10, 20);
                    pen.TranslateTransform(1, 2, MatrixOrder.Append);
                    expected.Translate(1, 2, MatrixOrder.Append);
                    pen.ScaleTransform(2, 3);
                    expected.Scale(2, 3);
                    pen.ScaleTransform(4, 5, MatrixOrder.Append);
                    expected.Scale(4, 5, MatrixOrder.Append);
                    pen.RotateTransform(90);
                    expected.Rotate(90);
                    pen.RotateTransform(45, MatrixOrder.Append);
                    expected.Rotate(45, MatrixOrder.Append);
                    pen.MultiplyTransform(multiplier);
                    expected.Multiply(multiplier);
                    pen.MultiplyTransform(multiplier, MatrixOrder.Append);
                    expected.Multiply(multiplier, MatrixOrder.Append);

                    Assert.Same(pen, property.GetValue(null));
                    using (Matrix changed = pen.Transform)
                    {
                        Assert.Equal(expected, changed);
                    }

                    pen.ResetTransform();
                    using (Matrix reset = pen.Transform)
                    {
                        Assert.True(reset.IsIdentity);
                    }

                    // Leave this thread's cached pen with a non-identity transform; the Transform setter is still
                    // rejected without replacing it.
                    pen.RotateTransform(30);
                    using Matrix rotated = pen.Transform;
                    Assert.False(rotated.IsIdentity);
                    AssertExtensions.Throws<ArgumentException>(null, () => pen.Transform = multiplier);
                    using (Matrix afterRejectedSet = pen.Transform)
                    {
                        Assert.Equal(rotated, afterRejectedSet);
                    }

                    Assert.Equal(color, pen.Color);
                    Assert.Equal(1.0f, pen.Width);
                }
            }
            catch (Exception ex)
            {
                otherThreadException = ExceptionDispatchInfo.Capture(ex);
            }
        })
        {
            IsBackground = true
        };

        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromMinutes(1)));
        otherThreadException?.Throw();

        for (int i = 0; i < properties.Length; i++)
        {
            Pen pen = currentThreadPens[i];
            Assert.Same(pen, properties[i].GetValue(null));
            using Matrix transform = pen.Transform;
            Assert.True(transform.IsIdentity);
        }
    }
}
