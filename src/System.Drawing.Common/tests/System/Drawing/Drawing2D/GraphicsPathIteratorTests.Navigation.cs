// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public partial class GraphicsPathIteratorTests
{
    // Scenario: Walk closed and open figures, then rewind and copy each figure into a reused destination.
    [Fact]
    public void NextSubpath_MultipleFigures_ReturnsRangesAndCopiesFigures()
    {
        using GraphicsPath source = new();
        PopulateMarkedPath(source);
        using GraphicsPathIterator iterator = new(source);
        using GraphicsPath destination = new();
        PointF[] points = source.PathPoints;
        byte[] types = source.PathTypes;
        (int Start, int End, bool Closed)[] figures = [(0, 2, true), (3, 7, false), (8, 9, false)];

        Assert.Equal(10, iterator.Count);
        Assert.Equal(figures.Length, iterator.SubpathCount);
        foreach (var (start, end, closed) in figures)
        {
            Assert.Equal(end - start + 1, iterator.NextSubpath(out int actualStart, out int actualEnd, out bool actualClosed));
            Assert.Equal((start, end, closed), (actualStart, actualEnd, actualClosed));
        }

        Assert.Equal(0, iterator.NextSubpath(out _, out _, out _));
        Assert.Equal(0, iterator.NextSubpath(destination, out _));
        iterator.Rewind();

        destination.AddRectangle(new Rectangle(100, 100, 5, 5));
        foreach (var (start, end, closed) in figures)
        {
            Assert.Equal(end - start + 1, iterator.NextSubpath(destination, out bool actualClosed));
            Assert.Equal(closed, actualClosed);
            Assert.Equal(points[start..(end + 1)], destination.PathPoints);
            Assert.Equal(types[start..(end + 1)], destination.PathTypes);
        }

        Assert.Equal(0, iterator.NextSubpath(destination, out _));
        var (lastStart, lastEnd, _) = figures[^1];
        Assert.Equal(points[lastStart..(lastEnd + 1)], destination.PathPoints);
        Assert.Equal(types[lastStart..(lastEnd + 1)], destination.PathTypes);
    }

    // Scenario: Two markers split a single figure into two marked sections and an unmarked tail.
    [Fact]
    public void NextMarker_MarkersInsideFigure_ReturnsRangesAndCopiesSections()
    {
        using GraphicsPath source = new();
        source.AddLine(1, 2, 3, 5);
        source.SetMarkers();
        Point[] middle = [new(3, 5), new(6, 8), new(10, 13)];
        source.AddLines(middle);
        source.SetMarkers();
        Point[] tail = [new(10, 13), new(15, 20), new(21, 28), new(28, 37)];
        source.AddLines(tail);
        using GraphicsPathIterator iterator = new(source);
        using GraphicsPath destination = new();
        PointF[] points = source.PathPoints;
        byte[] types = source.PathTypes;
        (int Start, int End)[] sections = [(0, 1), (2, 3), (4, 6)];

        foreach (var (start, end) in sections)
        {
            Assert.Equal(end - start + 1, iterator.NextMarker(out int actualStart, out int actualEnd));
            Assert.Equal((start, end), (actualStart, actualEnd));
        }

        Assert.Equal(0, iterator.NextMarker(out _, out _));
        Assert.Equal(0, iterator.NextMarker(destination));
        iterator.Rewind();

        destination.AddRectangle(new Rectangle(100, 100, 5, 5));
        foreach (var (start, end) in sections)
        {
            Assert.Equal(end - start + 1, iterator.NextMarker(destination));
            Assert.Equal(points[start..(end + 1)], destination.PathPoints);
            Assert.Equal(types[start..(end + 1)], destination.PathTypes);
        }

        Assert.Equal(0, iterator.NextMarker(destination));
        var (lastStart, lastEnd) = sections[^1];
        Assert.Equal(points[lastStart..(lastEnd + 1)], destination.PathPoints);
        Assert.Equal(types[lastStart..(lastEnd + 1)], destination.PathTypes);
    }

    // Scenario: Type runs stay within the current figure and replay after rewinding.
    [Fact]
    public void NextPathType_MixedFigures_ReplaysLineAndBezierRunsAfterRewind()
    {
        using GraphicsPath source = new();
        PopulateMarkedPath(source);
        using GraphicsPathIterator iterator = new(source);

        Assert.True(iterator.HasCurve());
        AssertFirstTwoLineRuns();

        // Rewind with the Bezier run still pending in the current figure.
        iterator.Rewind();
        Assert.Equal(0, iterator.NextPathType(out _, out _, out _));
        AssertFirstTwoLineRuns();
        AssertRun(PathPointType.Bezier, start: 4, end: 7);
        Assert.Equal(0, iterator.NextPathType(out _, out _, out _));

        Assert.Equal(2, iterator.NextSubpath(out _, out _, out _));
        AssertRun(PathPointType.Line, start: 8, end: 9);
        Assert.Equal(0, iterator.NextPathType(out _, out _, out _));
        Assert.Equal(0, iterator.NextSubpath(out _, out _, out _));

        void AssertFirstTwoLineRuns()
        {
            Assert.Equal(3, iterator.NextSubpath(out _, out _, out _));
            AssertRun(PathPointType.Line, start: 0, end: 2);
            Assert.Equal(0, iterator.NextPathType(out _, out _, out _));

            Assert.Equal(5, iterator.NextSubpath(out _, out _, out _));
            AssertRun(PathPointType.Line, start: 3, end: 4);
        }

        void AssertRun(PathPointType type, int start, int end)
        {
            Assert.Equal(end - start + 1, iterator.NextPathType(out byte actualType, out int actualStart, out int actualEnd));
            Assert.Equal(((byte)type, start, end), (actualType, actualStart, actualEnd));
        }
    }

    // Scenario: An empty or null source has no figures, types or marker sections even after rewinding.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Navigation_EmptyOrNullSource_ReturnsNoResults(bool nullSource)
    {
        using GraphicsPath? source = nullSource ? null : new GraphicsPath();
        using GraphicsPathIterator iterator = new(source);
        using GraphicsPath destination = new();
        destination.AddRectangle(new Rectangle(100, 100, 5, 5));
        PointF[] points = destination.PathPoints;
        byte[] types = destination.PathTypes;

        iterator.Rewind();

        Assert.Equal(0, iterator.NextSubpath(out _, out _, out bool closed));
        Assert.False(closed);
        Assert.Equal(0, iterator.NextPathType(out _, out _, out _));
        Assert.Equal(0, iterator.NextMarker(out _, out _));
        Assert.Equal(0, iterator.NextSubpath(destination, out closed));
        Assert.False(closed);
        Assert.Equal(points, destination.PathPoints);
        Assert.Equal(types, destination.PathTypes);
        Assert.Equal(0, iterator.NextMarker(destination));
        Assert.Equal(points, destination.PathPoints);
        Assert.Equal(types, destination.PathTypes);
    }

    // Scenario: A populated path made only of lines does not report curves.
    [Fact]
    public void HasCurve_LineFigure_ReturnsFalse()
    {
        using GraphicsPath source = new();
        source.AddRectangle(new Rectangle(1, 2, 4, 8));
        using GraphicsPathIterator iterator = new(source);

        Assert.False(iterator.HasCurve());
    }

    // Scenario: A null copy destination returns no data and leaves the first figure and marker available.
    [Fact]
    public void Navigation_NullDestination_DoesNotAdvance()
    {
        using GraphicsPath source = new();
        PopulateMarkedPath(source);
        using GraphicsPathIterator iterator = new(source);

        Assert.Equal(0, iterator.NextSubpath(null!, out _));
        Assert.Equal(3, iterator.NextSubpath(out int start, out int end, out bool closed));
        Assert.Equal((0, 2, true), (start, end, closed));

        Assert.Equal(0, iterator.NextMarker(null!));
        Assert.Equal(3, iterator.NextMarker(out start, out end));
        Assert.Equal((0, 2), (start, end));
    }

    private static void PopulateMarkedPath(GraphicsPath source)
    {
        Point[] firstFigure = [new(1, 2), new(5, 2), new(5, 7)];
        source.AddLines(firstFigure);
        source.CloseFigure();
        source.SetMarkers();
        source.AddLine(10, 11, 12, 13);
        source.AddBezier(12, 13, 14, 17, 18, 19, 20, 23);
        source.StartFigure();
        source.AddLine(24, 25, 27, 29);
    }
}
