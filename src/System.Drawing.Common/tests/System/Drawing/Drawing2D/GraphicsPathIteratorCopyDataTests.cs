// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class GraphicsPathIteratorCopyDataTests
{
    private static readonly PointF[] s_points = [new(1f, 2f), new(3f, 4f), new(5f, 6f), new(7f, 8f), new(9f, 10f)];
    private static readonly byte[] s_types = [0, 1, 1, 1, 0x81];
    private static readonly PointF s_sentinelPoint = new(-99f, -99f);
    private const byte SentinelType = 0x7F;

    // A range copy through either overload writes exactly the requested slice to the start of the buffers.
    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 3)]
    [InlineData(2, 2)]
    [InlineData(4, 4)]
    public void CopyData_Array_Range_CopiesSelectedSlice(int startIndex, int endIndex)
    {
        int count = endIndex - startIndex + 1;
        PointF[] points = new PointF[count];
        byte[] types = new byte[count];

        using GraphicsPath path = new(s_points, s_types);
        using GraphicsPathIterator iterator = new(path);

        Assert.Equal(count, iterator.CopyData(ref points, ref types, startIndex, endIndex));
        Assert.Equal(s_points[startIndex..(endIndex + 1)], points);
        Assert.Equal(s_types[startIndex..(endIndex + 1)], types);
    }

    // The span overload copies the same slice and leaves buffer elements beyond the copied count untouched.
    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 3)]
    [InlineData(2, 2)]
    [InlineData(4, 4)]
    public void CopyData_Span_Range_CopiesSelectedSliceAndLeavesRemainderUntouched(int startIndex, int endIndex)
    {
        int count = endIndex - startIndex + 1;
        PointF[] points = CreateSentinelPoints(s_points.Length);
        byte[] types = CreateSentinelTypes(s_points.Length);

        using GraphicsPath path = new(s_points, s_types);
        using GraphicsPathIterator iterator = new(path);

        Assert.Equal(count, iterator.CopyData(points.AsSpan(), types.AsSpan(), startIndex, endIndex));
        Assert.Equal(s_points[startIndex..(endIndex + 1)], points[..count]);
        Assert.Equal(s_types[startIndex..(endIndex + 1)], types[..count]);
        Assert.All(points[count..], p => Assert.Equal(s_sentinelPoint, p));
        Assert.All(types[count..], t => Assert.Equal(SentinelType, t));
    }

    // An oversized array buffer receives the selected slice at the front and keeps its tail values.
    [Fact]
    public void CopyData_Array_LargerBuffer_LeavesRemainderUntouched()
    {
        PointF[] points = CreateSentinelPoints(4);
        byte[] types = CreateSentinelTypes(4);

        using GraphicsPath path = new(s_points, s_types);
        using GraphicsPathIterator iterator = new(path);

        Assert.Equal(2, iterator.CopyData(ref points, ref types, 3, 4));
        Assert.Equal(new PointF[] { s_points[3], s_points[4], s_sentinelPoint, s_sentinelPoint }, points);
        Assert.Equal(new byte[] { s_types[3], s_types[4], SentinelType, SentinelType }, types);
    }

    public static IEnumerable<TheoryDataRow<int, int, int, int>> CopyData_Span_Invalid_TestData()
    {
        // Point and type buffer lengths differ.
        yield return new(5, 4, 0, 0);
        yield return new(4, 5, 0, 0);

        // Negative indexes.
        yield return new(5, 5, -1, 2);
        yield return new(5, 5, 0, -1);

        // Start index after end index.
        yield return new(5, 5, 3, 2);

        // End index equal to the path point count.
        yield return new(5, 5, 0, 5);
        yield return new(5, 5, 5, 5);

        // Requested range is larger than the buffers.
        yield return new(2, 2, 0, 2);
        yield return new(0, 0, 0, 0);
    }

    // Invalid span sizes or indexes are rejected without writing into the buffers.
    [Theory]
    [MemberData(nameof(CopyData_Span_Invalid_TestData))]
    public void CopyData_Span_InvalidSizeOrIndex_ThrowsArgumentExceptionAndLeavesBuffersUntouched(
        int pointsLength,
        int typesLength,
        int startIndex,
        int endIndex)
    {
        PointF[] points = CreateSentinelPoints(pointsLength);
        byte[] types = CreateSentinelTypes(typesLength);

        using GraphicsPath path = new(s_points, s_types);
        using GraphicsPathIterator iterator = new(path);

        AssertExtensions.Throws<ArgumentException>(null, () => iterator.CopyData(points.AsSpan(), types.AsSpan(), startIndex, endIndex));
        Assert.All(points, p => Assert.Equal(s_sentinelPoint, p));
        Assert.All(types, t => Assert.Equal(SentinelType, t));
    }

    // An array range ending at the path point count is rejected even when the buffers are large enough.
    [Fact]
    public void CopyData_Array_EndIndexEqualToCount_ThrowsArgumentException()
    {
        PointF[] points = new PointF[s_points.Length + 1];
        byte[] types = new byte[s_points.Length + 1];

        using GraphicsPath path = new(s_points, s_types);
        using GraphicsPathIterator iterator = new(path);

        AssertExtensions.Throws<ArgumentException>(null, () => iterator.CopyData(ref points, ref types, 0, s_points.Length));
    }

    // After advancing to the second figure, a range copy still uses absolute path indexes, not figure-relative ones.
    [Fact]
    public void CopyData_AfterNextSubpath_UsesAbsoluteIndexes()
    {
        PointF[] points = new PointF[2];
        byte[] types = new byte[2];

        using GraphicsPath path = new();
        path.AddLine(0, 0, 10, 10);
        path.StartFigure();
        path.AddLine(20, 20, 30, 30);
        using GraphicsPathIterator iterator = new(path);

        Assert.Equal(2, iterator.NextSubpath(out _, out _, out _));
        Assert.Equal(2, iterator.NextSubpath(out int startIndex, out int endIndex, out _));
        Assert.Equal(2, startIndex);
        Assert.Equal(3, endIndex);

        Assert.Equal(2, iterator.CopyData(ref points, ref types, 0, 1));
        Assert.Equal(path.PathPoints[..2], points);
        Assert.Equal(path.PathTypes[..2], types);
    }

    // The span overload of Enumerate copies every point and type of the path.
    [Fact]
    public void Enumerate_Span_ExactBuffer_CopiesAllPoints()
    {
        PointF[] points = new PointF[s_points.Length];
        byte[] types = new byte[s_points.Length];

        using GraphicsPath path = new(s_points, s_types);
        using GraphicsPathIterator iterator = new(path);

        Assert.Equal(s_points.Length, iterator.Enumerate(points.AsSpan(), types.AsSpan()));
        Assert.Equal(s_points, points);
        Assert.Equal(s_types, types);
    }

    // Oversized buffers receive all path data at the front, return the path count, and keep their tail values.
    [Fact]
    public void Enumerate_Array_LargerBuffer_ReturnsCountAndLeavesRemainderUntouched()
    {
        PointF[] points = CreateSentinelPoints(s_points.Length + 2);
        byte[] types = CreateSentinelTypes(s_points.Length + 2);

        using GraphicsPath path = new(s_points, s_types);
        using GraphicsPathIterator iterator = new(path);

        Assert.Equal(s_points.Length, iterator.Enumerate(ref points, ref types));
        Assert.Equal(s_points, points[..s_points.Length]);
        Assert.Equal(s_types, types[..s_points.Length]);
        Assert.Equal(new PointF[] { s_sentinelPoint, s_sentinelPoint }, points[s_points.Length..]);
        Assert.Equal(new byte[] { SentinelType, SentinelType }, types[s_points.Length..]);
    }

    // The span overload behaves the same as the array overload for oversized buffers.
    [Fact]
    public void Enumerate_Span_LargerBuffer_ReturnsCountAndLeavesRemainderUntouched()
    {
        PointF[] points = CreateSentinelPoints(s_points.Length + 2);
        byte[] types = CreateSentinelTypes(s_points.Length + 2);

        using GraphicsPath path = new(s_points, s_types);
        using GraphicsPathIterator iterator = new(path);

        Assert.Equal(s_points.Length, iterator.Enumerate(points.AsSpan(), types.AsSpan()));
        Assert.Equal(s_points, points[..s_points.Length]);
        Assert.Equal(s_types, types[..s_points.Length]);
        Assert.Equal(new PointF[] { s_sentinelPoint, s_sentinelPoint }, points[s_points.Length..]);
        Assert.Equal(new byte[] { SentinelType, SentinelType }, types[s_points.Length..]);
    }

    // Enumerating empty spans over an empty or null path copies nothing.
    [Theory]
    [BoolData]
    public void Enumerate_Span_EmptyPath_ReturnsZero(bool nullPath)
    {
        using GraphicsPath? path = nullPath ? null : new();
        using GraphicsPathIterator iterator = new(path);

        Assert.Equal(0, iterator.Enumerate(Span<PointF>.Empty, Span<byte>.Empty));
    }

    public static IEnumerable<TheoryDataRow<int, int>> Enumerate_Span_Invalid_TestData()
    {
        // Point and type buffer lengths differ.
        yield return new(5, 6);
        yield return new(6, 5);

        // Buffers smaller than the path point count.
        yield return new(4, 4);
        yield return new(0, 0);
    }

    // Mismatched or too-small span buffers are rejected without writing into them.
    [Theory]
    [MemberData(nameof(Enumerate_Span_Invalid_TestData))]
    public void Enumerate_Span_InvalidSize_ThrowsArgumentExceptionAndLeavesBuffersUntouched(int pointsLength, int typesLength)
    {
        PointF[] points = CreateSentinelPoints(pointsLength);
        byte[] types = CreateSentinelTypes(typesLength);

        using GraphicsPath path = new(s_points, s_types);
        using GraphicsPathIterator iterator = new(path);

        AssertExtensions.Throws<ArgumentException>(null, () => iterator.Enumerate(points.AsSpan(), types.AsSpan()));
        Assert.All(points, p => Assert.Equal(s_sentinelPoint, p));
        Assert.All(types, t => Assert.Equal(SentinelType, t));
    }

    // The first Dispose call puts the iterator in the disposed state, and a second call is harmless.
    [Fact]
    public void Dispose_Repeated_RejectsFurtherUse()
    {
        using GraphicsPath path = new(s_points, s_types);
        GraphicsPathIterator iterator = new(path);

        iterator.Dispose();
        AssertDisposed(iterator);

        iterator.Dispose();
        AssertDisposed(iterator);
    }

    // The iterator can still be disposed, once and again, after its source path has already been disposed.
    [Fact]
    public void Dispose_AfterSourcePathDisposed_DisposesIterator()
    {
        GraphicsPath path = new(s_points, s_types);
        GraphicsPathIterator iterator = new(path);
        Assert.Equal(s_points.Length, iterator.Count);

        path.Dispose();

        iterator.Dispose();
        AssertDisposed(iterator);

        iterator.Dispose();
        AssertDisposed(iterator);
    }

    private static void AssertDisposed(GraphicsPathIterator iterator)
    {
        PointF[] points = new PointF[s_points.Length];
        byte[] types = new byte[s_points.Length];

        AssertExtensions.Throws<ArgumentException>(null, () => iterator.Count);
        AssertExtensions.Throws<ArgumentException>(null, () => iterator.Enumerate(ref points, ref types));
        AssertExtensions.Throws<ArgumentException>(null, () => iterator.Enumerate(points.AsSpan(), types.AsSpan()));
        AssertExtensions.Throws<ArgumentException>(null, () => iterator.CopyData(ref points, ref types, 0, 0));
        AssertExtensions.Throws<ArgumentException>(null, () => iterator.CopyData(points.AsSpan(), types.AsSpan(), 0, 0));
    }

    private static PointF[] CreateSentinelPoints(int length)
    {
        PointF[] points = new PointF[length];
        Array.Fill(points, s_sentinelPoint);
        return points;
    }

    private static byte[] CreateSentinelTypes(int length)
    {
        byte[] types = new byte[length];
        Array.Fill(types, SentinelType);
        return types;
    }
}
