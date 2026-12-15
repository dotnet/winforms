// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class PathDataTests
{
    [Fact]
    public void Ctor_Default_HasNullArrays()
    {
        // A newly created container holds no point or type arrays until a caller assigns them.
        PathData data = new();

        Assert.Null(data.Points);
        Assert.Null(data.Types);
    }

    [Fact]
    public void PointsAndTypes_Set_StoreCallerArraysWithoutCopying()
    {
        // The container keeps the caller's arrays, so later edits through either reference are shared.
        PointF[] points = [new(1.5f, -2.25f), new(3, 4)];
        byte[] types = [(byte)PathPointType.Start, (byte)(PathPointType.Line | PathPointType.CloseSubpath)];
        PathData data = new()
        {
            Points = points,
            Types = types
        };

        Assert.Same(points, data.Points);
        Assert.Same(types, data.Types);

        points[1] = new PointF(7, 8);
        data.Types[0] = (byte)PathPointType.Line;
        Assert.Equal(new PointF(7, 8), data.Points[1]);
        Assert.Equal((byte)PathPointType.Line, types[0]);
    }

    [Fact]
    public void PointsAndTypes_Set_AcceptMismatchedLengthsAndArbitraryTypeBytes()
    {
        // The container performs no validation; consumers such as GraphicsPath are responsible for rejecting bad data.
        PointF[] points = [new(1, 2), new(3, 4), new(5, 6)];
        byte[] types = [0xFF];
        PathData data = new()
        {
            Points = points,
            Types = types
        };

        Assert.Same(points, data.Points);
        Assert.Same(types, data.Types);

        data.Points = [];
        data.Types = [];
        Assert.Empty(data.Points);
        Assert.Empty(data.Types);
    }

    [Fact]
    public void PointsAndTypes_SetNull_ClearsPreviousArrays()
    {
        // Assigning null replaces previously stored arrays rather than being ignored.
        PathData data = new()
        {
            Points = [new(1, 2)],
            Types = [(byte)PathPointType.Start]
        };

        data.Points = null;
        data.Types = null;

        Assert.Null(data.Points);
        Assert.Null(data.Types);
    }
}
