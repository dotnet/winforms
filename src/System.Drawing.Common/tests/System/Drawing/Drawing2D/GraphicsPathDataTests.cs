// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class GraphicsPathDataTests
{
    private const byte Start = (byte)PathPointType.Start;
    private const byte Line = (byte)PathPointType.Line;
    private const byte Bezier = (byte)PathPointType.Bezier;
    private const byte DashMode = (byte)PathPointType.DashMode;
    private const byte PathMarker = (byte)PathPointType.PathMarker;
    private const byte CloseSubpath = (byte)PathPointType.CloseSubpath;

    private static readonly PointF[] s_multiFigurePoints =
    [
        new(0, 0), new(10, 0), new(10, 10),
        new(1, 1), new(2, 2), new(3, 3), new(4, 4)
    ];

    private static readonly byte[] s_multiFigureTypes =
    [
        Start, Line, Line | PathMarker | CloseSubpath,
        Start, Bezier, Bezier, Bezier
    ];

    private static GraphicsPath CreateMultiFigurePath()
    {
        GraphicsPath path = new();
        path.AddLine(0, 0, 10, 0);
        path.AddLine(10, 0, 10, 10);
        path.CloseFigure();
        path.SetMarkers();
        path.AddBezier(1, 1, 2, 2, 3, 3, 4, 4);
        return path;
    }

    [Fact]
    public void PathData_MultipleFigures_MatchesPointCountPathPointsAndPathTypes()
    {
        // A closed, marked line figure followed by an open Bezier figure is reported identically by every getter.
        using GraphicsPath path = CreateMultiFigurePath();

        Assert.Equal(s_multiFigurePoints.Length, path.PointCount);
        Assert.Equal(s_multiFigurePoints, path.PathPoints);
        Assert.Equal(s_multiFigureTypes, path.PathTypes);

        PathData data = path.PathData;
        Assert.Equal(s_multiFigurePoints, data.Points);
        Assert.Equal(s_multiFigureTypes, data.Types);
    }

#if NET9_0_OR_GREATER
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void GetPathPointsAndTypes_DestinationAtLeastPointCount_CopiesPathAndReturnsPointCount(int extraLength)
    {
        // Exact-size and oversized buffers receive the whole path, and any extra elements are left untouched.
        using GraphicsPath path = CreateMultiFigurePath();
        PointF sentinelPoint = new(-1, -1);
        const byte SentinelType = 0xEE;
        PointF[] points = new PointF[s_multiFigurePoints.Length + extraLength];
        byte[] types = new byte[s_multiFigureTypes.Length + extraLength];
        Array.Fill(points, sentinelPoint);
        Array.Fill(types, SentinelType);

        Assert.Equal(s_multiFigurePoints.Length, path.GetPathPoints(points));
        Assert.Equal(s_multiFigureTypes.Length, path.GetPathTypes(types));

        Assert.Equal(s_multiFigurePoints, points[..s_multiFigurePoints.Length]);
        Assert.Equal(s_multiFigureTypes, types[..s_multiFigureTypes.Length]);
        Assert.All(points[s_multiFigurePoints.Length..], point => Assert.Equal(sentinelPoint, point));
        Assert.All(types[s_multiFigureTypes.Length..], type => Assert.Equal(SentinelType, type));
    }

    [Fact]
    public void GetPathPointsAndTypes_SliceOfLargerBuffer_WritesOnlyInsideSlice()
    {
        // Writing into a slice leaves the elements before and after the slice unchanged.
        using GraphicsPath path = CreateMultiFigurePath();
        int count = s_multiFigurePoints.Length;
        PointF sentinelPoint = new(-1, -1);
        const byte SentinelType = 0xEE;
        PointF[] points = new PointF[count + 2];
        byte[] types = new byte[count + 2];
        Array.Fill(points, sentinelPoint);
        Array.Fill(types, SentinelType);

        Assert.Equal(count, path.GetPathPoints(points.AsSpan(1, count)));
        Assert.Equal(count, path.GetPathTypes(types.AsSpan(1, count)));

        Assert.Equal(sentinelPoint, points[0]);
        Assert.Equal(sentinelPoint, points[^1]);
        Assert.Equal(SentinelType, types[0]);
        Assert.Equal(SentinelType, types[^1]);
        Assert.Equal(s_multiFigurePoints, points[1..^1]);
        Assert.Equal(s_multiFigureTypes, types[1..^1]);
    }

    [Fact]
    public void GetPathPointsAndTypes_EmptyDestination_ReturnsZero()
    {
        // An empty destination is a no-op that reports nothing copied, even when the path has points.
        using GraphicsPath path = CreateMultiFigurePath();

        Assert.Equal(0, path.GetPathPoints([]));
        Assert.Equal(0, path.GetPathTypes([]));
        Assert.Equal(0, path.GetPathPoints(Span<PointF>.Empty));
        Assert.Equal(0, path.GetPathTypes(Span<byte>.Empty));
    }

    [Fact]
    public void GetPathPointsAndTypes_EmptyPath_ReturnsZeroAndLeavesDestinationUnchanged()
    {
        // A path without points reports zero and does not write into the caller's buffers.
        using GraphicsPath path = new();
        PointF[] points = [new(-1, -1), new(-2, -2)];
        byte[] types = [0xEE, 0xEF];

        Assert.Equal(0, path.GetPathPoints(points));
        Assert.Equal(0, path.GetPathTypes(types));

        Assert.Equal(new PointF[] { new(-1, -1), new(-2, -2) }, points);
        Assert.Equal(new byte[] { 0xEE, 0xEF }, types);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void GetPathPointsAndTypes_DestinationShorterThanPointCount_ThrowsOutOfMemoryException(int length)
    {
        // GDI+ reports an insufficient buffer instead of copying a truncated prefix.
        using GraphicsPath path = CreateMultiFigurePath();
        Assert.True(length < path.PointCount);

        Assert.Throws<OutOfMemoryException>(() => path.GetPathPoints(new PointF[length]));
        Assert.Throws<OutOfMemoryException>(() => path.GetPathTypes(new byte[length]));
    }
#endif

    [Theory]
    [InlineData(FillMode.Alternate)]
    [InlineData(FillMode.Winding)]
    public void Ctor_GetterOutput_RecreatesEquivalentPath(FillMode fillMode)
    {
        // Arrays read from a path are valid constructor input and rebuild the same points, flags and fill mode.
        using GraphicsPath source = CreateMultiFigurePath();
        source.FillMode = fillMode;

        using GraphicsPath fromArrays = new(source.PathPoints, source.PathTypes, source.FillMode);
        PathData data = source.PathData;
        using GraphicsPath fromPathData = new(data.Points, data.Types, source.FillMode);
        using GraphicsPath fromIntegerPoints = new(Array.ConvertAll(data.Points, Point.Round), data.Types, source.FillMode);

        foreach (GraphicsPath path in new[] { fromArrays, fromPathData, fromIntegerPoints })
        {
            Assert.Equal(fillMode, path.FillMode);
            Assert.Equal(s_multiFigurePoints, path.PathPoints);
            Assert.Equal(s_multiFigureTypes, path.PathTypes);
        }
    }

    public static TheoryData<byte[], byte[]> Ctor_AcceptedTypeBytes_TestData() => new()
    {
        // The first point always becomes a plain start point.
        { [Line, Line], [Start, Line] },
        { [Line], [Start] },
        { [Bezier, Bezier, Bezier, Bezier], [Start, Bezier, Bezier, Bezier] },
        { [Start | DashMode, Line], [Start, Line] },
        { [Start | PathMarker, Line], [Start, Line] },
        { [Start | CloseSubpath, Line], [Start, Line] },
        // Flag bits on later points, including the dash and unused bits, are kept as supplied.
        { [Start, Line | DashMode], [Start, Line | DashMode] },
        { [Start, Line | 0x40], [Start, Line | 0x40] },
    };

    [Theory]
    [MemberData(nameof(Ctor_AcceptedTypeBytes_TestData))]
    public void Ctor_AcceptedTypeBytes_StoresNormalizedTypes(byte[] types, byte[] expectedTypes)
    {
        // Native construction normalizes the first type byte while preserving the points and later bytes,
        // and neither overload rewrites the caller's arrays.
        PointF[] points = CreatePoints(types.Length);
        PointF[] floatPoints = [.. points];
        Point[] integerPoints = Array.ConvertAll(points, Point.Round);
        byte[] floatTypes = [.. types];
        byte[] integerTypes = [.. types];

        using GraphicsPath floatPath = new(floatPoints, floatTypes);
        using GraphicsPath integerPath = new(integerPoints, integerTypes);

        Assert.Equal(types, floatTypes);
        Assert.Equal(types, integerTypes);
        Assert.Equal(points, floatPoints);
        Assert.Equal(Array.ConvertAll(points, Point.Round), integerPoints);

        foreach (GraphicsPath path in new[] { floatPath, integerPath })
        {
            Assert.Equal(points.Length, path.PointCount);
            Assert.Equal(points, path.PathPoints);
            Assert.Equal(expectedTypes, path.PathTypes);
            Assert.Equal(expectedTypes, path.PathData.Types);
        }
    }

    public static TheoryData<byte[]> Ctor_RejectedTypeBytes_TestData() => new()
    {
        // Undefined base point types.
        { [Start, 2] },
        { [Start, 4] },
        // Bezier runs that are not a multiple of three points.
        { [Start, Bezier] },
        { [Start, Bezier, Bezier] },
        { [Start, Bezier, Bezier, Bezier, Bezier] },
        // A start point immediately followed by another start point.
        { [Start, Start] },
        { [Start, Start, Line] },
    };

    [Theory]
    [MemberData(nameof(Ctor_RejectedTypeBytes_TestData))]
    public void Ctor_RejectedTypeBytes_ProducesEmptyPath(byte[] types)
    {
        // GDI+ discards point data whose type sequence cannot describe a valid path, for array and span input.
        PointF[] points = CreatePoints(types.Length);
        Point[] integerPoints = Array.ConvertAll(points, Point.Round);

        using GraphicsPath floatPath = new(points, (byte[])types.Clone());
        using GraphicsPath integerPath = new(integerPoints, (byte[])types.Clone());
#if NET9_0_OR_GREATER
        using GraphicsPath floatSpanPath = new((ReadOnlySpan<PointF>)points, types);
        using GraphicsPath integerSpanPath = new((ReadOnlySpan<Point>)integerPoints, types);

        foreach (GraphicsPath path in new[] { floatPath, integerPath, floatSpanPath, integerSpanPath })
#else
        foreach (GraphicsPath path in new[] { floatPath, integerPath })
#endif
        {
            Assert.Equal(0, path.PointCount);
            Assert.Empty(path.PathPoints);
            Assert.Empty(path.PathTypes);
            Assert.Empty(path.PathData.Points);
            Assert.Empty(path.PathData.Types);
        }
    }

    private static PointF[] CreatePoints(int count)
    {
        PointF[] points = new PointF[count];
        for (int i = 0; i < count; i++)
        {
            points[i] = new PointF(i, i * 2);
        }

        return points;
    }
}
