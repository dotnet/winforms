// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;

namespace System.Drawing.Drawing2D.Tests;

public class GraphicsPathLifetimeTests
{
    private static readonly int s_red = Color.Red.ToArgb();

    // A clone copies every point, point type (including close and marker flags) and the fill mode of the source.
    [Theory]
    [InlineData(FillMode.Alternate)]
    [InlineData(FillMode.Winding)]
    public void Clone_PopulatedPath_CopiesPointsTypesAndFillMode(FillMode fillMode)
    {
        using GraphicsPath path = CreatePopulatedPath(fillMode);

        using GraphicsPath clone = Assert.IsType<GraphicsPath>(path.Clone());

        Assert.NotSame(path, clone);
        Assert.Equal(fillMode, clone.FillMode);
        Assert.Equal(path.PointCount, clone.PointCount);
        Assert.Equal(path.PathPoints, clone.PathPoints);
        Assert.Equal(path.PathTypes, clone.PathTypes);
        Assert.Equal(path.GetLastPoint(), clone.GetLastPoint());
    }

    // Mutating the source after cloning leaves the clone's native data untouched.
    [Fact]
    public void Clone_SourceChanged_CloneIsIndependent()
    {
        using GraphicsPath path = CreatePopulatedPath(FillMode.Alternate);
        using GraphicsPath clone = (GraphicsPath)path.Clone();
        PointF[] expectedPoints = clone.PathPoints;
        byte[] expectedTypes = clone.PathTypes;

        path.FillMode = FillMode.Winding;
        path.Reverse();
        path.AddLine(100, 100, 120, 130);
        path.ClearMarkers();
        path.CloseAllFigures();

        Assert.Equal(FillMode.Alternate, clone.FillMode);
        Assert.Equal(expectedPoints, clone.PathPoints);
        Assert.Equal(expectedTypes, clone.PathTypes);

        path.Reset();

        Assert.Equal(0, path.PointCount);
        Assert.Equal(expectedPoints, clone.PathPoints);
        Assert.Equal(expectedTypes, clone.PathTypes);
    }

    // Mutating the clone leaves the source unchanged.
    [Fact]
    public void Clone_CloneChanged_SourceIsIndependent()
    {
        using GraphicsPath path = CreatePopulatedPath(FillMode.Winding);
        PointF[] expectedPoints = path.PathPoints;
        byte[] expectedTypes = path.PathTypes;
        using GraphicsPath clone = (GraphicsPath)path.Clone();

        clone.FillMode = FillMode.Alternate;
        clone.AddEllipse(0, 0, 10, 10);
        clone.SetMarkers();

        Assert.Equal(FillMode.Winding, path.FillMode);
        Assert.Equal(expectedPoints, path.PathPoints);
        Assert.Equal(expectedTypes, path.PathTypes);

        clone.Reset();

        Assert.Equal(FillMode.Alternate, clone.FillMode);
        Assert.Equal(0, clone.PointCount);
        Assert.Equal(expectedPoints, path.PathPoints);
    }

    // Disposing the source releases only its own native path; the clone keeps working, including cloning again.
    [Fact]
    public void Clone_SourceDisposed_CloneRemainsUsable()
    {
        GraphicsPath path = CreatePopulatedPath(FillMode.Winding);
        PointF[] expectedPoints = path.PathPoints;
        byte[] expectedTypes = path.PathTypes;
        using GraphicsPath clone = (GraphicsPath)path.Clone();

        path.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => path.PointCount);
        Assert.Equal(FillMode.Winding, clone.FillMode);
        Assert.Equal(expectedPoints, clone.PathPoints);
        Assert.Equal(expectedTypes, clone.PathTypes);

        PathData data = clone.PathData;
        Assert.Equal(expectedPoints, data.Points);
        Assert.Equal(expectedTypes, data.Types);

        using GraphicsPath secondClone = (GraphicsPath)clone.Clone();
        Assert.Equal(expectedPoints, secondClone.PathPoints);
    }

    // Disposing the clone leaves the source usable.
    [Fact]
    public void Clone_CloneDisposed_SourceRemainsUsable()
    {
        using GraphicsPath path = CreatePopulatedPath(FillMode.Alternate);
        PointF[] expectedPoints = path.PathPoints;
        GraphicsPath clone = (GraphicsPath)path.Clone();

        clone.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => clone.PointCount);
        Assert.Equal(expectedPoints, path.PathPoints);
        path.AddLine(50, 50, 60, 60);
        Assert.Equal(expectedPoints.Length + 2, path.PointCount);
    }

    // Two nested squares drawn in the same direction leave a hole under alternate filling but not under winding filling.
    // A clone filled after its source is disposed must render with the fill mode and figures it copied.
    [Theory]
    [InlineData(FillMode.Alternate, false)]
    [InlineData(FillMode.Winding, true)]
    public void Clone_SourceDisposed_FillPathUsesClonedFillModeAndFigures(FillMode fillMode, bool centerFilled)
    {
        GraphicsPath path = new(fillMode);
        path.AddRectangle(new Rectangle(2, 2, 16, 16));
        path.AddRectangle(new Rectangle(6, 6, 8, 8));
        using GraphicsPath clone = (GraphicsPath)path.Clone();
        path.Dispose();

        using Bitmap bitmap = new(20, 20, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        using (SolidBrush brush = new(Color.Red))
        {
            graphics.FillPath(brush, clone);
        }

        Assert.Equal(s_red, bitmap.GetPixel(3, 3).ToArgb());
        Assert.Equal(centerFilled ? s_red : 0, bitmap.GetPixel(10, 10).ToArgb());
        Assert.Equal(0, bitmap.GetPixel(19, 19).ToArgb());
    }

    // Dispose can be called any number of times, including on a path that was never populated or one already disposed.
    [Fact]
    public void Dispose_MultipleTimes_DoesNotThrow()
    {
        GraphicsPath empty = new();
        empty.Dispose();
        empty.Dispose();

        GraphicsPath populated = CreatePopulatedPath(FillMode.Alternate);
        populated.Dispose();
        populated.Dispose();
        populated.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => populated.PointCount);
    }

    public static TheoryData<string> DisposedPathMembers =>
    [
        nameof(GraphicsPath.Clone),
        nameof(GraphicsPath.PointCount),
        nameof(GraphicsPath.PathPoints),
        nameof(GraphicsPath.PathTypes),
        nameof(GraphicsPath.PathData),
        "GetFillMode",
        "SetFillMode",
        nameof(GraphicsPath.GetPathPoints),
        nameof(GraphicsPath.GetPathTypes),
        nameof(GraphicsPath.Reset),
        nameof(GraphicsPath.CloseFigure),
        nameof(GraphicsPath.CloseAllFigures),
        nameof(GraphicsPath.SetMarkers),
        nameof(GraphicsPath.ClearMarkers),
        nameof(GraphicsPath.Reverse),
        nameof(GraphicsPath.AddLine),
        nameof(GraphicsPath.AddRectangle),
        nameof(GraphicsPath.AddEllipse),
        nameof(GraphicsPath.AddPath),
    ];

    // Once disposed, the path no longer has a native handle; every member that checks the GDI+ status reports an invalid
    // parameter instead of touching freed memory.
    [Theory]
    [MemberData(nameof(DisposedPathMembers))]
    public void DisposedPath_Member_ThrowsArgumentException(string member)
    {
        GraphicsPath path = CreatePopulatedPath(FillMode.Alternate);
        path.Dispose();
        using GraphicsPath other = new();
        other.AddLine(0, 0, 5, 5);

        Action action = member switch
        {
            nameof(GraphicsPath.Clone) => () => path.Clone(),
            nameof(GraphicsPath.PointCount) => () => _ = path.PointCount,
            nameof(GraphicsPath.PathPoints) => () => _ = path.PathPoints,
            nameof(GraphicsPath.PathTypes) => () => _ = path.PathTypes,
            nameof(GraphicsPath.PathData) => () => _ = path.PathData,
            "GetFillMode" => () => _ = path.FillMode,
            "SetFillMode" => () => path.FillMode = FillMode.Winding,
            nameof(GraphicsPath.GetPathPoints) => () => path.GetPathPoints(new PointF[4]),
            nameof(GraphicsPath.GetPathTypes) => () => path.GetPathTypes(new byte[4]),
            nameof(GraphicsPath.Reset) => path.Reset,
            nameof(GraphicsPath.CloseFigure) => path.CloseFigure,
            nameof(GraphicsPath.CloseAllFigures) => path.CloseAllFigures,
            nameof(GraphicsPath.SetMarkers) => path.SetMarkers,
            nameof(GraphicsPath.ClearMarkers) => path.ClearMarkers,
            nameof(GraphicsPath.Reverse) => path.Reverse,
            nameof(GraphicsPath.AddLine) => () => path.AddLine(0, 0, 10, 10),
            nameof(GraphicsPath.AddRectangle) => () => path.AddRectangle(new RectangleF(0, 0, 10, 10)),
            nameof(GraphicsPath.AddEllipse) => () => path.AddEllipse(0, 0, 10, 10),
            nameof(GraphicsPath.AddPath) => () => path.AddPath(other, connect: false),
            _ => throw new ArgumentOutOfRangeException(nameof(member)),
        };

        AssertExtensions.Throws<ArgumentException>(null, action);
        Assert.Equal(2, other.PointCount);
    }

    // StartFigure and GetLastPoint ignore the GDI+ status by design, so on a disposed path they return without throwing
    // and without touching freed memory.
    [Fact]
    public void DisposedPath_StatusIgnoringMembers_DoNotThrow()
    {
        GraphicsPath path = CreatePopulatedPath(FillMode.Alternate);
        path.Dispose();

        path.StartFigure();
        path.GetLastPoint();

        AssertExtensions.Throws<ArgumentException>(null, () => path.PointCount);
    }

    // Managed argument validation still runs first on a disposed path, so callers see the argument error.
    [Fact]
    public void DisposedPath_InvalidArguments_ThrowArgumentErrorsBeforeNativeCall()
    {
        GraphicsPath path = new();
        path.Dispose();

        Assert.Throws<InvalidEnumArgumentException>("value", () => path.FillMode = (FillMode)(-1));
        AssertExtensions.Throws<ArgumentNullException>("addingPath", () => path.AddPath(null!, connect: true));
        Assert.Equal(0, path.GetPathPoints([]));
        Assert.Equal(0, path.GetPathTypes([]));
    }

    // Appending a disposed path to a live path fails and leaves the live path unchanged.
    [Theory]
    [BoolData]
    public void AddPath_DisposedSource_ThrowsArgumentExceptionAndLeavesTargetUnchanged(bool connect)
    {
        using GraphicsPath target = new();
        target.AddLine(1, 2, 3, 4);
        PointF[] expectedPoints = target.PathPoints;
        GraphicsPath source = CreatePopulatedPath(FillMode.Alternate);
        source.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => target.AddPath(source, connect));

        Assert.Equal(expectedPoints, target.PathPoints);
    }

    // Clipping to a disposed path fails and leaves the current clip unchanged. The path only partially overlaps the clip,
    // so any use of its former geometry would change the clip bounds.
    [Fact]
    public void SetClip_DisposedPath_ThrowsArgumentExceptionAndKeepsClip()
    {
        RectangleF expectedClip = new(2, 3, 5, 6);
        using Bitmap bitmap = new(20, 20, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SetClip(expectedClip);
        GraphicsPath path = new();
        path.AddRectangle(new Rectangle(4, 5, 10, 10));
        path.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SetClip(path));
        Assert.Equal(expectedClip, graphics.ClipBounds);

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.SetClip(path, CombineMode.Intersect));
        Assert.Equal(expectedClip, graphics.ClipBounds);
    }

    // An iterator over a disposed path sees no native path, so it behaves like an iterator over no path at all.
    [Fact]
    public void GraphicsPathIterator_DisposedPath_IsEmpty()
    {
        GraphicsPath path = CreatePopulatedPath(FillMode.Alternate);
        path.Dispose();

        using GraphicsPathIterator iterator = new(path);

        Assert.Equal(0, iterator.Count);
        Assert.Equal(0, iterator.SubpathCount);
        Assert.False(iterator.HasCurve());
        Assert.Equal(0, iterator.NextSubpath(out _, out _, out _));
    }

    // Copying a subpath or marker range into a disposed destination path writes nothing and leaves the iterator usable.
    [Fact]
    public void GraphicsPathIterator_DisposedDestination_CopiesNothing()
    {
        using GraphicsPath source = CreatePopulatedPath(FillMode.Alternate);
        using GraphicsPathIterator iterator = new(source);
        GraphicsPath destination = new();
        destination.Dispose();

        Assert.Equal(0, iterator.NextSubpath(destination, out _));
        Assert.Equal(0, iterator.NextMarker(destination));

        iterator.Rewind();
        using GraphicsPath liveDestination = new();
        Assert.True(iterator.NextSubpath(liveDestination, out _) > 0);
        Assert.True(liveDestination.PointCount > 0);
    }

    // A path that is never disposed is left to the garbage collector. Once the undisposed source is unreachable, has been
    // collected and pending finalizers have drained, a clone of it must be unaffected because it owns its own native path.
    [Fact]
    public void Clone_UndisposedSourceCollected_CloneRemainsUsable()
    {
        using GraphicsPath expected = CreatePopulatedPath(FillMode.Winding);
        using GraphicsPath clone = CloneOfAbandonedPath(out WeakReference source);

        for (int i = 0; i < 10 && source.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(source.IsAlive);

        // A short weak reference is cleared before the finalizer runs, so wait for it explicitly.
        GC.WaitForPendingFinalizers();

        Assert.Equal(FillMode.Winding, clone.FillMode);
        Assert.Equal(expected.PathPoints, clone.PathPoints);
        Assert.Equal(expected.PathTypes, clone.PathTypes);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static GraphicsPath CloneOfAbandonedPath(out WeakReference source)
    {
        GraphicsPath path = CreatePopulatedPath(FillMode.Winding);
        source = new WeakReference(path);
        return (GraphicsPath)path.Clone();
    }

    // Two figures: an open polyline ending in a marker, and a closed Bezier figure.
    private static GraphicsPath CreatePopulatedPath(FillMode fillMode)
    {
        GraphicsPath path = new(fillMode);
        path.AddLines([new PointF(1, 1), new PointF(10, 2), new PointF(12, 15)]);
        path.SetMarkers();
        path.StartFigure();
        path.AddBezier(20, 20, 30, 10, 40, 30, 50, 20);
        path.CloseFigure();
        return path;
    }
}
