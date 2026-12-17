// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace System.Drawing.Tests;

public class BrushesTests
{
    private static PropertyInfo[] StockBrushProperties { get; } =
        typeof(Brushes).GetProperties(BindingFlags.Public | BindingFlags.Static);

    public static TheoryData<string> Brushes_TestData()
    {
        TheoryData<string> data = [];
        foreach (PropertyInfo property in StockBrushProperties)
        {
            data.Add(property.Name);
        }

        return data;
    }

    // Every public stock brush returns a cached SolidBrush whose managed color and native GDI+ fill
    // color match the Color property of the same name, and which callers are allowed to mutate.
    [Theory]
    [MemberData(nameof(Brushes_TestData))]
    public void Brushes_Get_ReturnsExpected(string name)
    {
        Color expectedColor = GetNamedColor(name);
        SolidBrush brush = Assert.IsType<SolidBrush>(GetStockBrush(name));
        Assert.Equal(expectedColor, brush.Color);
        Assert.Equal(name, brush.Color.Name);

        // GDI+ stores fully transparent pixels as zero, so only the alpha survives for Transparent.
        Assert.Equal(expectedColor.A == 0 ? 0 : expectedColor.ToArgb(), FillPixel(brush));

        Assert.Same(brush, GetStockBrush(name));

        // Brushes are not immutable.
        Color color = brush.Color;
        try
        {
            brush.Color = Color.Red;
            Assert.Equal(Color.Red, brush.Color);
        }
        finally
        {
            brush.Color = color;
        }
    }

    // The stock brush inventory is the set of named, non-system Color properties except
    // RebeccaPurple, which was added to Color without a matching stock brush. Each entry is a
    // read-only property of type Brush. A brush added without a matching color, or a new color
    // without a brush, fails here.
    [Fact]
    public void Brushes_Properties_MatchNamedColors()
    {
        foreach (PropertyInfo property in StockBrushProperties)
        {
            Assert.Equal(typeof(Brush), property.PropertyType);
            Assert.False(property.CanWrite);
        }

        string[] brushNames = [.. StockBrushProperties.Select(p => p.Name).Order(StringComparer.Ordinal)];
        string[] colorNames =
        [
            .. typeof(Color).GetProperties(BindingFlags.Public | BindingFlags.Static)
                .Where(p => p.PropertyType == typeof(Color) && p.Name != nameof(Color.Empty))
                .Select(p => p.Name)
                .Order(StringComparer.Ordinal)
        ];

        Assert.Empty(brushNames.Except(colorNames));
        Assert.Equal([nameof(Color.RebeccaPurple)], colorNames.Except(brushNames));
        Assert.Equal(141, brushNames.Length);
    }

    // Reading every stock brush on one fresh thread yields a distinct cached instance per property
    // with that property's color, so no two properties share a cache entry.
    [Fact]
    public void Brushes_Get_UsesDistinctCacheEntryPerProperty()
    {
        Brush[] brushes = [];

        RunOnNewThread(() =>
        {
            brushes = [.. StockBrushProperties.Select(p => GetStockBrush(p.Name))];
            for (int i = 0; i < brushes.Length; i++)
            {
                string name = StockBrushProperties[i].Name;
                Assert.Equal(GetNamedColor(name), Assert.IsType<SolidBrush>(brushes[i]).Color);
                Assert.Same(brushes[i], GetStockBrush(name));
            }
        });

        Assert.Equal(StockBrushProperties.Length, brushes.Distinct(ReferenceEqualityComparer.Instance).Count());
    }

    // Stock brushes are cached per thread: another thread gets its own instance with the same color,
    // and changing that instance does not affect the brush seen by the original thread.
    [Fact]
    public void Brushes_Get_IsCachedPerThread()
    {
        Brush current = Brushes.Teal;
        Brush? other = null;
        Brush? otherAgain = null;

        RunOnNewThread(() =>
        {
            other = Brushes.Teal;

            // Check isolation before mutating so a shared cache can't recolor this thread's brush.
            Assert.NotSame(current, other);
            otherAgain = Brushes.Teal;
            ((SolidBrush)other).Color = Color.Orange;
        });

        Assert.Same(other, otherAgain);
        Assert.Equal(Color.Orange, Assert.IsType<SolidBrush>(other).Color);
        Assert.Equal(Color.Teal, Assert.IsType<SolidBrush>(current).Color);
        Assert.Same(current, Brushes.Teal);
    }

    // Disposing a stock brush is allowed. The disposed instance stays cached for that thread, so
    // later reads return the same unusable brush, while other threads keep working brushes.
    [Fact]
    public void Brushes_Dispose_AffectsOnlyCurrentThreadCache()
    {
        Brush current = Brushes.Plum;
        Brush? disposed = null;
        Brush? afterDispose = null;
        Exception? cloneException = null;
        Color colorAfterDispose = default;

        RunOnNewThread(() =>
        {
            disposed = Brushes.Plum;

            // Check isolation before disposing so a shared cache can't break this thread's brush.
            Assert.NotSame(current, disposed);
            disposed.Dispose();
            afterDispose = Brushes.Plum;
            colorAfterDispose = ((SolidBrush)afterDispose).Color;
            cloneException = Record.Exception(afterDispose.Clone);
        });

        Assert.Same(disposed, afterDispose);
        Assert.Equal(Color.Plum, colorAfterDispose);
        Assert.IsType<ArgumentException>(cloneException);

        Assert.Same(current, Brushes.Plum);
        using SolidBrush clone = Assert.IsType<SolidBrush>(current.Clone());
        Assert.Equal(Color.Plum.ToArgb(), clone.Color.ToArgb());
        Assert.Equal(Color.Plum.ToArgb(), FillPixel(current));
    }

    private static Brush GetStockBrush(string name) =>
        Assert.IsAssignableFrom<Brush>(typeof(Brushes).GetProperty(name)!.GetValue(null));

    private static Color GetNamedColor(string name) =>
        Assert.IsType<Color>(typeof(Color).GetProperty(name, BindingFlags.Public | BindingFlags.Static)!.GetValue(null));

    private static int FillPixel(Brush brush)
    {
        using Bitmap bitmap = new(1, 1, PixelFormat.Format32bppArgb);

        // Seed with an opaque color that no stock brush uses so a no-op fill is detected.
        bitmap.SetPixel(0, 0, Color.FromArgb(255, 1, 2, 3));
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.FillRectangle(brush, 0, 0, 1, 1);
        }

        return bitmap.GetPixel(0, 0).ToArgb();
    }

    private static void RunOnNewThread(Action action)
    {
        ExceptionDispatchInfo? exception = null;
        Thread thread = new(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                exception = ExceptionDispatchInfo.Capture(ex);
            }
        });

        thread.Start();
        thread.Join();
        exception?.Throw();
    }
}
