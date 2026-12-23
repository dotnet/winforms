// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;

namespace System.Drawing.Drawing2D.Tests;

public class CustomLineCapTests
{
    public static IEnumerable<TheoryDataRow<GraphicsPath?, GraphicsPath?, LineCap, float, LineCap>> Ctor_Path_Path_LineCap_Float_TestData()
    {
        yield return new(new GraphicsPath(), null, LineCap.Flat, 0f, LineCap.Flat);
        yield return new(new GraphicsPath(), null, LineCap.Square, 1f, LineCap.Square);
        yield return new(new GraphicsPath(), null, LineCap.Round, -1f, LineCap.Round);
        yield return new(new GraphicsPath(), null, LineCap.Triangle, float.MaxValue, LineCap.Triangle);
        // All of these "anchor" values yield a "Flat" LineCap.
        yield return new(new GraphicsPath(), null, LineCap.NoAnchor, 0f, LineCap.Flat);
        yield return new(new GraphicsPath(), null, LineCap.SquareAnchor, 0f, LineCap.Flat);
        yield return new(new GraphicsPath(), null, LineCap.DiamondAnchor, 0f, LineCap.Flat);
        yield return new(new GraphicsPath(), null, LineCap.ArrowAnchor, 0f, LineCap.Flat);

        // Boxy cap
        GraphicsPath strokePath = new();
        strokePath.AddRectangle(new Rectangle(0, 0, 10, 10));
        yield return new(null, strokePath, LineCap.Square, 0f, LineCap.Square);

        // Hook-shaped cap
        strokePath = new GraphicsPath();
        strokePath.AddLine(new Point(0, 0), new Point(0, 5));
        strokePath.AddLine(new Point(0, 5), new Point(5, 1));
        strokePath.AddLine(new Point(5, 1), new Point(3, 1));
        yield return new(null, strokePath, LineCap.Flat, 0f, LineCap.Flat);

        // Fill path -- Must intercept the Y-axis.
        GraphicsPath fillPath = new();
        fillPath.AddLine(new Point(-5, -10), new Point(0, 10));
        fillPath.AddLine(new Point(0, 10), new Point(5, -10));
        fillPath.AddLine(new Point(5, -10), new Point(-5, -10));
        yield return new(fillPath, null, LineCap.Flat, 0f, LineCap.Flat);
    }

    [Theory]
    [MemberData(nameof(Ctor_Path_Path_LineCap_Float_TestData))]
    public void Ctor_Path_Path_LineCap_Float(GraphicsPath? fillPath, GraphicsPath? strokePath, LineCap baseCap, float baseInset, LineCap expectedCap)
    {
        using (fillPath)
        using (strokePath)
        using (CustomLineCap customLineCap = new(fillPath, strokePath, baseCap, baseInset))
        {
            Assert.Equal(expectedCap, customLineCap.BaseCap);
            Assert.Equal(baseInset, customLineCap.BaseInset);
            Assert.Equal(LineJoin.Miter, customLineCap.StrokeJoin);
            Assert.Equal(1f, customLineCap.WidthScale);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ctor_ShorterOverloads_UseDefaultBaseCapInsetAndStrokeSettings(bool passBaseCap)
    {
        // The shorter constructors default the base cap to Flat (unless supplied) and the inset to zero,
        // and every new cap starts with Flat stroke caps, a Miter join and a width scale of one.
        using GraphicsPath strokePath = new();
        strokePath.AddRectangle(new Rectangle(-1, -1, 2, 2));
        using CustomLineCap customLineCap = passBaseCap
            ? new(null, strokePath, LineCap.Round)
            : new(null, strokePath);

        Assert.Equal(passBaseCap ? LineCap.Round : LineCap.Flat, customLineCap.BaseCap);
        Assert.Equal(0f, customLineCap.BaseInset);
        Assert.Equal(LineJoin.Miter, customLineCap.StrokeJoin);
        Assert.Equal(1f, customLineCap.WidthScale);
        customLineCap.GetStrokeCaps(out LineCap startCap, out LineCap endCap);
        Assert.Equal(LineCap.Flat, startCap);
        Assert.Equal(LineCap.Flat, endCap);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Ctor_NoUsablePath_ThrowsArgumentException(bool passDisposedFillPath, bool passDisposedStrokePath)
    {
        // At least one live path is required; a disposed path has no native path, so it counts as missing.
        using GraphicsPath disposedPath = new();
        disposedPath.AddRectangle(new Rectangle(-1, -1, 2, 2));
        disposedPath.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => new CustomLineCap(
            passDisposedFillPath ? disposedPath : null,
            passDisposedStrokePath ? disposedPath : null));
    }

    [Fact]
    public void Ctor_FillAndStrokePaths_DrawsStrokePathOnly()
    {
        // When both paths are supplied, the fill path is ignored and the cap draws exactly like a stroke-only cap.
        using GraphicsPath fillPath = new();
        fillPath.AddPolygon([new Point(-5, -10), new Point(0, 10), new Point(5, -10)]);
        using GraphicsPath strokePath = new();
        strokePath.AddRectangle(new Rectangle(-3, -3, 6, 6));

        using CustomLineCap bothPaths = new(fillPath, strokePath);
        using CustomLineCap strokeOnly = new(null, strokePath);
        using CustomLineCap fillOnly = new(fillPath, null);

        bool[] strokePixels = RenderCapPixels(strokeOnly);
        bool[] fillPixels = RenderCapPixels(fillOnly);
        Assert.Contains(true, strokePixels);
        Assert.Contains(true, fillPixels);
        Assert.Equal(strokePixels, RenderCapPixels(bothPaths));
        Assert.NotEqual(strokePixels, fillPixels);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ctor_InputPathChangedThenDisposed_CapKeepsItsOwnCopy(bool useFillPath)
    {
        // The cap copies the path when it is created, so later changes to the caller's path and disposing
        // it must not change or invalidate the cap.
        using GraphicsPath inputPath = CreatePath();
        using GraphicsPath untouchedPath = CreatePath();
        using CustomLineCap fromInputPath = useFillPath
            ? new(inputPath, null, LineCap.Round, 1f)
            : new(null, inputPath, LineCap.Round, 1f);
        using CustomLineCap fromUntouchedPath = useFillPath
            ? new(untouchedPath, null, LineCap.Round, 1f)
            : new(null, untouchedPath, LineCap.Round, 1f);

        inputPath.AddRectangle(new Rectangle(-12, -12, 24, 24));
        inputPath.Dispose();

        Assert.Equal(LineCap.Round, fromInputPath.BaseCap);
        Assert.Equal(1f, fromInputPath.BaseInset);
        bool[] expectedPixels = RenderCapPixels(fromUntouchedPath);
        Assert.Contains(true, expectedPixels);
        Assert.Equal(expectedPixels, RenderCapPixels(fromInputPath));

        using CustomLineCap clone = Assert.IsType<CustomLineCap>(fromInputPath.Clone());
        Assert.Equal(expectedPixels, RenderCapPixels(clone));

        GraphicsPath CreatePath()
        {
            GraphicsPath path = new();
            if (useFillPath)
            {
                path.AddPolygon([new Point(-5, -10), new Point(0, 10), new Point(5, -10)]);
            }
            else
            {
                path.AddRectangle(new Rectangle(-3, -3, 6, 6));
            }

            return path;
        }
    }

    [Fact]
    public void ConfiguredCap_DrawsAtBothEndpointsAndScalesWithWidthScale()
    {
        // A configured cap keeps its settings when assigned to a pen, draws beyond the line only at the
        // two endpoints, and a larger width scale draws a visibly larger cap at each end.
        using GraphicsPath strokePath = new();
        strokePath.AddRectangle(new Rectangle(-1, -1, 2, 2));
        using CustomLineCap cap = new(null, strokePath)
        {
            BaseCap = LineCap.Round,
            StrokeJoin = LineJoin.Round
        };
        cap.SetStrokeCaps(LineCap.Round, LineCap.Round);

        using (Pen pen = new(Color.Black, 4) { CustomStartCap = cap, CustomEndCap = cap })
        using (CustomLineCap penStartCap = pen.CustomStartCap)
        using (CustomLineCap penEndCap = pen.CustomEndCap)
        {
            AssertConfiguredSettings(penStartCap);
            AssertConfiguredSettings(penEndCap);
        }

        CapExtents normal = MeasureCapExtents(cap);
        cap.WidthScale = 2f;
        CapExtents scaled = MeasureCapExtents(cap);

        Assert.True(normal.MiddleLineIntact);
        Assert.True(scaled.MiddleLineIntact);
        Assert.False(normal.MiddleExceedsLine);
        Assert.False(scaled.MiddleExceedsLine);
        Assert.True(normal.Start > CapExtents.LineBand, $"Start cap extent {normal.Start} should exceed the line.");
        Assert.True(normal.End > CapExtents.LineBand, $"End cap extent {normal.End} should exceed the line.");
        Assert.True(scaled.Start >= normal.Start + 3, $"Scaled start cap extent {scaled.Start} should exceed {normal.Start}.");
        Assert.True(scaled.End >= normal.End + 3, $"Scaled end cap extent {scaled.End} should exceed {normal.End}.");

        static void AssertConfiguredSettings(CustomLineCap penCap)
        {
            Assert.Equal(LineCap.Round, penCap.BaseCap);
            Assert.Equal(LineJoin.Round, penCap.StrokeJoin);
            Assert.Equal(1f, penCap.WidthScale);
            penCap.GetStrokeCaps(out LineCap startCap, out LineCap endCap);
            Assert.Equal(LineCap.Round, startCap);
            Assert.Equal(LineCap.Round, endCap);
        }
    }

    [Theory]
    // These values are outside the valid range of the LineCap enum.
    [InlineData(LineCap.Flat - 1)]
    [InlineData(LineCap.Custom + 1)]
    public void Ctor_InvalidLineCap_ReturnsFlat(LineCap baseCap)
    {
        using GraphicsPath fillPath = new();
        using GraphicsPath strokePath = new();
        using CustomLineCap customLineCap = new(fillPath, strokePath, baseCap, 0f);
        Assert.Equal(LineCap.Flat, customLineCap.BaseCap);
    }

    [Fact]
    public void Ctor_FillPath_Incomplete_ThrowsArgumentException()
    {
        using GraphicsPath fillPath = new();
        fillPath.AddLine(new Point(0, -10), new Point(0, 10));
        AssertExtensions.Throws<ArgumentException>(null, () => new CustomLineCap(fillPath, null));
    }

    [Fact]
    public void Ctor_FillPath_DoesNotCrossYAxis_ThrowsNotImplementedException()
    {
        // Closed fillPath, but does not cross the Y-axis.
        using GraphicsPath fillPath = new();
        fillPath.AddLine(new Point(-5, 5), new Point(5, 5));
        fillPath.AddLine(new Point(5, 5), new Point(5, 1));
        fillPath.AddLine(new Point(5, 1), new Point(-5, 5));
        Assert.Throws<NotImplementedException>(() => new CustomLineCap(fillPath, null));
    }

    [Theory]
    [InlineData(LineCap.Square, LineCap.Square)]
    [InlineData(LineCap.Round, LineCap.Round)]
    [InlineData(LineCap.Triangle, LineCap.Triangle)]
    public void SetThenGetStrokeCaps_Success(LineCap startCap, LineCap endCap)
    {
        using GraphicsPath strokePath = new();
        using CustomLineCap customLineCap = new(null, strokePath);
        customLineCap.SetStrokeCaps(startCap, endCap);
        customLineCap.GetStrokeCaps(out LineCap retrievedStartCap, out LineCap retrievedEndCap);

        Assert.Equal(startCap, retrievedStartCap);
        Assert.Equal(endCap, retrievedEndCap);
    }

    [Theory]
    [InlineData(LineCap.SquareAnchor, LineCap.SquareAnchor)]
    [InlineData(LineCap.Custom, LineCap.Custom)]
    [InlineData(LineCap.Square, LineCap.Custom)]
    [InlineData(LineCap.Custom, LineCap.SquareAnchor)]
    [InlineData(LineCap.Flat - 1, LineCap.Flat)] // Below valid enum range
    [InlineData(LineCap.Custom + 1, LineCap.Flat)] // Above valid enum range
    public void SetStrokeCaps_InvalidLineCap_ThrowsArgumentException(LineCap startCap, LineCap endCap)
    {
        using GraphicsPath strokePath = new();
        using CustomLineCap customLineCap = new(null, strokePath);
        AssertExtensions.Throws<ArgumentException>(null, () => customLineCap.SetStrokeCaps(startCap, endCap));

        // start and end cap should be unchanged.
        customLineCap.GetStrokeCaps(out LineCap retrievedStartCap, out LineCap retrievedEndCap);
        Assert.Equal(LineCap.Flat, retrievedStartCap);
        Assert.Equal(LineCap.Flat, retrievedEndCap);
    }

    [Theory]
    [InlineData(LineJoin.Miter)] // Default value
    [InlineData(LineJoin.Bevel)]
    [InlineData(LineJoin.Round)]
    [InlineData(LineJoin.MiterClipped)]
    // Invalid (non-enum) values are allowed. Their values are stored and returned unchanged.
    [InlineData(LineJoin.Miter - 1)]
    [InlineData(LineJoin.MiterClipped + 1)]
    public void StrokeJoin_SetThenGet_Success(LineJoin lineJoin)
    {
        using GraphicsPath strokePath = new();
        using CustomLineCap customLineCap = new(null, strokePath);
        customLineCap.StrokeJoin = lineJoin;
        Assert.Equal(lineJoin, customLineCap.StrokeJoin);
    }

    [Theory]
    [InlineData(LineCap.Flat)] // Default value
    [InlineData(LineCap.Square)]
    [InlineData(LineCap.Round)]
    [InlineData(LineCap.Triangle)]
    public void BaseCap_SetThenGet_Success(LineCap baseCap)
    {
        using GraphicsPath strokePath = new();
        using CustomLineCap customLineCap = new(null, strokePath);
        customLineCap.BaseCap = baseCap;
        Assert.Equal(baseCap, customLineCap.BaseCap);
    }

    [Theory]
    [InlineData(LineCap.NoAnchor)]
    [InlineData(LineCap.SquareAnchor)]
    [InlineData(LineCap.RoundAnchor)]
    [InlineData(LineCap.DiamondAnchor)]
    [InlineData(LineCap.Custom)]
    [InlineData(LineCap.Flat - 1)]
    [InlineData(LineCap.Custom + 1)]
    public void BaseCap_Set_InvalidLineCap_ThrowsArgumentException(LineCap baseCap)
    {
        using GraphicsPath strokePath = new();
        using CustomLineCap customLineCap = new(null, strokePath);
        AssertExtensions.Throws<ArgumentException>(null, () => customLineCap.BaseCap = baseCap);
        Assert.Equal(LineCap.Flat, customLineCap.BaseCap);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(10f)]
    [InlineData(10000f)]
    [InlineData(-1f)]
    [InlineData(-10f)]
    [InlineData(-10000f)]
    [InlineData(float.MaxValue)]
    [InlineData(float.MinValue)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.NaN)]
    public void BaseInset_SetThenGet_Success(float value)
    {
        using GraphicsPath strokePath = new();
        using CustomLineCap customLineCap = new(null, strokePath);
        customLineCap.BaseInset = value;
        Assert.Equal(value, customLineCap.BaseInset);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(10f)]
    [InlineData(10000f)]
    [InlineData(-1f)]
    [InlineData(-10f)]
    [InlineData(-10000f)]
    [InlineData(float.MaxValue)]
    [InlineData(float.MinValue)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.NaN)]
    public void WidthScale_SetThenGet_Success(float value)
    {
        using GraphicsPath strokePath = new();
        using CustomLineCap customLineCap = new(null, strokePath);
        customLineCap.WidthScale = value;
        Assert.Equal(value, customLineCap.WidthScale);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Clone_PathBackedCap_PreservesStateAndSurvivesEitherDisposalOrder(bool disposeSourceFirst)
    {
        // A path-backed cap and its clone keep their own state, regardless of which one is disposed first.
        using GraphicsPath fillPath = new();
        fillPath.AddPolygon([new Point(-5, -10), new Point(0, 10), new Point(5, -10)]);
        using CustomLineCap source = new(fillPath, null, LineCap.Round, 2f)
        {
            StrokeJoin = LineJoin.Bevel,
            WidthScale = 1.5f
        };
        source.SetStrokeCaps(LineCap.Square, LineCap.Triangle);

        using CustomLineCap clone = Assert.IsType<CustomLineCap>(source.Clone());
        Assert.NotSame(source, clone);
        Assert.Equal(LineCap.Round, clone.BaseCap);
        Assert.Equal(2f, clone.BaseInset);
        Assert.Equal(LineJoin.Bevel, clone.StrokeJoin);
        Assert.Equal(1.5f, clone.WidthScale);
        clone.GetStrokeCaps(out LineCap startCap, out LineCap endCap);
        Assert.Equal(LineCap.Square, startCap);
        Assert.Equal(LineCap.Triangle, endCap);

        bool[] sourcePixels = RenderCapPixels(source);
        Assert.Contains(true, sourcePixels);
        Assert.Equal(sourcePixels, RenderCapPixels(clone));

        clone.BaseInset = 4f;
        source.StrokeJoin = LineJoin.Round;
        Assert.Equal(2f, source.BaseInset);
        Assert.Equal(LineJoin.Bevel, clone.StrokeJoin);
        clone.BaseInset = 2f;
        source.StrokeJoin = LineJoin.Bevel;

        if (disposeSourceFirst)
        {
            source.Dispose();
            Assert.Equal(sourcePixels, RenderCapPixels(clone));
        }
        else
        {
            clone.Dispose();
            Assert.Equal(sourcePixels, RenderCapPixels(source));
        }
    }

    [Fact]
    public void PenCapCopies_RemainUsableAfterPenDisposal()
    {
        // Caps already returned to the caller remain usable when the pen releases its own start and end caps.
        using GraphicsPath strokePath = new();
        strokePath.AddRectangle(new Rectangle(-3, -4, 6, 8));
        using CustomLineCap startSource = new(null, strokePath, LineCap.Round, 2f);
        using AdjustableArrowCap endSource = new(3f, 4f);
        using Pen pen = new(Color.Black)
        {
            CustomStartCap = startSource,
            CustomEndCap = endSource
        };
        using CustomLineCap startCopy = pen.CustomStartCap;
        using CustomLineCap endCopy = pen.CustomEndCap;

        pen.Dispose();

        Assert.IsType<CustomLineCap>(startCopy);
        Assert.Equal(2f, startCopy.BaseInset);
        var arrowCopy = Assert.IsType<AdjustableArrowCap>(endCopy);
        Assert.Equal(3f, arrowCopy.Width);
        Assert.Equal(4f, arrowCopy.Height);
    }

    [Fact]
    public void Dispose_DerivedCap_ClearsHandleAndSuppressesFinalization()
    {
        // Repeated public disposal passes true and leaves the handle cleared; finalization does not call the override.
        List<DisposeCall> calls = [];
        WeakReference cap = DisposeDerivedCapTwice(calls);

        GC.Collect();
        GC.WaitForPendingFinalizers();

        Assert.False(cap.IsAlive);
        Assert.Collection(
            calls,
            call => Assert.Equal(new DisposeCall(Disposing: true, HadHandle: true, HasHandle: false), call),
            call => Assert.Equal(new DisposeCall(Disposing: true, HadHandle: false, HasHandle: false), call));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Finalizer_DerivedCap_PassesFalseAndLeavesHandleCleared(bool releaseBeforeFinalization)
    {
        // An abandoned cap is finalized with false, even if a direct protected call already released the cap.
        List<DisposeCall> calls = [];
        AbandonDerivedCap(calls, releaseBeforeFinalization);

        GC.Collect();
        GC.WaitForPendingFinalizers();

        if (releaseBeforeFinalization)
        {
            Assert.Collection(
                calls,
                call => Assert.Equal(new DisposeCall(Disposing: false, HadHandle: true, HasHandle: false), call),
                call => Assert.Equal(new DisposeCall(Disposing: false, HadHandle: false, HasHandle: false), call));
        }
        else
        {
            Assert.Equal(new DisposeCall(Disposing: false, HadHandle: true, HasHandle: false), Assert.Single(calls));
        }
    }

    [Fact]
    public void Disposed_MembersThrow()
    {
        using GraphicsPath strokePath = new();
        using CustomLineCap customLineCap = new(null, strokePath);
        customLineCap.Dispose();
        AssertExtensions.Throws<ArgumentException>(null, () => customLineCap.StrokeJoin);
        AssertExtensions.Throws<ArgumentException>(null, () => customLineCap.BaseCap);
        AssertExtensions.Throws<ArgumentException>(null, () => customLineCap.BaseInset);
        AssertExtensions.Throws<ArgumentException>(null, () => customLineCap.WidthScale);
        AssertExtensions.Throws<ArgumentException>(null, customLineCap.Clone);
        AssertExtensions.Throws<ArgumentException>(null, () => customLineCap.SetStrokeCaps(LineCap.Flat, LineCap.Flat));
        AssertExtensions.Throws<ArgumentException>(null, () => customLineCap.GetStrokeCaps(out LineCap startCap, out LineCap endCap));
    }

    private static bool[] RenderCapPixels(CustomLineCap cap)
    {
        const int ImageSize = 96;
        const int Axis = ImageSize / 2;
        const int PenWidth = 2;

        using Bitmap bitmap = new(ImageSize, ImageSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Pen pen = new(Color.Black, PenWidth) { CustomEndCap = cap };
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.Clear(Color.Transparent);
        graphics.DrawLine(pen, 16, Axis, 64, Axis);

        bool[] pixels = new bool[ImageSize * ImageSize];
        for (int y = 0; y < ImageSize; y++)
        {
            if (Math.Abs(y - Axis) <= PenWidth)
            {
                continue;
            }

            for (int x = 0; x < ImageSize; x++)
            {
                pixels[y * ImageSize + x] = bitmap.GetPixel(x, y).A != 0;
            }
        }

        return pixels;
    }

    private static CapExtents MeasureCapExtents(CustomLineCap cap)
    {
        const int ImageWidth = 128;
        const int ImageHeight = 64;
        const int Axis = ImageHeight / 2;
        const int LineStartX = 32;
        const int LineEndX = 96;
        const int MiddleStartX = 48;
        const int MiddleEndX = 80;

        using Bitmap bitmap = new(ImageWidth, ImageHeight);
        bitmap.SetResolution(96, 96);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Pen pen = new(Color.Black, CapExtents.LineHalfWidth * 2) { CustomStartCap = cap, CustomEndCap = cap };
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.Clear(Color.Transparent);
        graphics.DrawLine(pen, LineStartX, Axis, LineEndX, Axis);

        int start = 0;
        int end = 0;
        bool middleExceedsLine = false;
        bool middleLineIntact = true;
        for (int y = 0; y < ImageHeight; y++)
        {
            int distance = Math.Abs(y - Axis);
            for (int x = 0; x < ImageWidth; x++)
            {
                if (bitmap.GetPixel(x, y).A == 0)
                {
                    if (y == Axis && x >= MiddleStartX && x < MiddleEndX)
                    {
                        middleLineIntact = false;
                    }

                    continue;
                }

                if (x < MiddleStartX)
                {
                    start = Math.Max(start, distance);
                }
                else if (x >= MiddleEndX)
                {
                    end = Math.Max(end, distance);
                }
                else if (distance > CapExtents.LineBand)
                {
                    middleExceedsLine = true;
                }
            }
        }

        return new CapExtents(start, end, middleExceedsLine, middleLineIntact);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference DisposeDerivedCapTwice(List<DisposeCall> calls)
    {
        using GraphicsPath strokePath = new();
        RecordingCap cap = new(strokePath, calls);
        cap.Dispose();
        cap.Dispose();
        return new WeakReference(cap);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AbandonDerivedCap(List<DisposeCall> calls, bool releaseBeforeFinalization)
    {
        using GraphicsPath strokePath = new();
        RecordingCap cap = new(strokePath, calls);
        if (releaseBeforeFinalization)
        {
            cap.ReleaseNativeCap();
        }

        GC.KeepAlive(cap);
    }

    /// <summary>
    ///  Records the disposal flag and native handle state without accessing the native cap after release.
    /// </summary>
    private readonly record struct DisposeCall(bool Disposing, bool HadHandle, bool HasHandle);

    /// <summary>
    ///  Largest distance, in pixels, of drawn pixels from the line axis near each endpoint, whether
    ///  anything was drawn beyond the plain line between the two endpoints, and whether the line's
    ///  axis is fully drawn there.
    /// </summary>
    private readonly record struct CapExtents(int Start, int End, bool MiddleExceedsLine, bool MiddleLineIntact)
    {
        public const int LineHalfWidth = 2;

        // Allows one pixel of rasterization rounding around the plain line.
        public const int LineBand = LineHalfWidth + 1;
    }

    /// <summary>
    ///  Exposes protected cleanup and records calls made through the base cap's disposal paths.
    /// </summary>
    private sealed class RecordingCap(GraphicsPath strokePath, List<DisposeCall> calls) : CustomLineCap(null, strokePath)
    {
        private readonly List<DisposeCall> _calls = calls;

        internal void ReleaseNativeCap() => Dispose(disposing: false);

        protected override unsafe void Dispose(bool disposing)
        {
            bool hadHandle = _nativeCap is not null;
            base.Dispose(disposing);
            _calls.Add(new DisposeCall(disposing, hadHandle, _nativeCap is not null));
        }
    }
}
