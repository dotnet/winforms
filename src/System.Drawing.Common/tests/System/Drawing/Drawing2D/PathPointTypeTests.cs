// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class PathPointTypeTests
{
    [Theory]
    [InlineData(nameof(PathPointType.Start), PathPointType.Start, 0x00)]
    [InlineData(nameof(PathPointType.Line), PathPointType.Line, 0x01)]
    [InlineData(nameof(PathPointType.Bezier), PathPointType.Bezier, 0x03)]
    [InlineData(nameof(PathPointType.PathTypeMask), PathPointType.PathTypeMask, 0x07)]
    [InlineData(nameof(PathPointType.DashMode), PathPointType.DashMode, 0x10)]
    [InlineData(nameof(PathPointType.PathMarker), PathPointType.PathMarker, 0x20)]
    [InlineData(nameof(PathPointType.CloseSubpath), PathPointType.CloseSubpath, 0x80)]
    [InlineData(nameof(PathPointType.Bezier3), PathPointType.Bezier3, 0x03)]
    public void NamedValue_HasExpectedNumericAssignment(string name, PathPointType value, int expected)
    {
        // Every public name, including the Bezier alias, retains its native numeric assignment.
        Assert.Equal(expected, (int)value);
        Assert.Equal(value, Enum.Parse<PathPointType>(name));
    }

    [Fact]
    public void Enum_IsNotMarkedAsFlags()
    {
        // Path type modifiers are bits, but the enum itself is not declared as a flags enum.
        Assert.False(Attribute.IsDefined(typeof(PathPointType), typeof(FlagsAttribute)));
    }

    [Theory]
    [InlineData(0x00, false)]
    [InlineData(0x01, true)]
    [InlineData(0x03, false)]
    [InlineData(0x07, false)]
    [InlineData(0x10, false)]
    [InlineData(0x20, false)]
    [InlineData(0x80, false)]
    [InlineData(0x21, true)]
    [InlineData(0x11, true)]
    [InlineData(0x09, true)]
    [InlineData(0x41, true)]
    [InlineData(0x81, true)]
    [InlineData(0xA1, true)]
    [InlineData(0x02, false)]
    [InlineData(0x04, false)]
    [InlineData(0x08, false)]
    [InlineData(0xFF, false)]
    public void Constructors_PointTypeBytes(byte lastType, bool preserved)
    {
        // Native constructors can produce an empty path for invalid sequences without throwing.
        Point[] points = [new(0, 0), new(1, 1), new(2, 1), new(3, 0)];
        PointF[] pointsF = [new(0, 0), new(1, 1), new(2, 1), new(3, 0)];
        byte[] types = [0, 1, 1, lastType];

        byte[] integerTypes = [.. types];
        byte[] floatTypes = [.. types];
        using GraphicsPath integerPath = new(points, integerTypes);
        using GraphicsPath floatPath = new(pointsF, floatTypes);

        byte[] expected = preserved ? types : [];
        Assert.Equal(expected, integerPath.PathTypes);
        Assert.Equal(expected, floatPath.PathTypes);
        Assert.Equal(types, integerTypes);
        Assert.Equal(types, floatTypes);
    }

    [Fact]
    public void Constructors_BezierSequence_PreservesTypes()
    {
        // A complete cubic segment requires three consecutive Bezier points.
        Point[] points = [new(0, 0), new(1, 1), new(2, 1), new(3, 0)];
        PointF[] pointsF = [new(0, 0), new(1, 1), new(2, 1), new(3, 0)];
        byte[] types = [(byte)PathPointType.Start, (byte)PathPointType.Bezier, (byte)PathPointType.Bezier3, (byte)PathPointType.Bezier];

        byte[] integerTypes = [.. types];
        byte[] floatTypes = [.. types];
        using GraphicsPath integerPath = new(points, integerTypes);
        using GraphicsPath floatPath = new(pointsF, floatTypes);

        Assert.Equal(types, integerPath.PathTypes);
        Assert.Equal(types, floatPath.PathTypes);
        Assert.Equal(types, integerTypes);
        Assert.Equal(types, floatTypes);
    }

    [Fact]
    public void Constructors_ClosedFiguresWithMarkedBezier_PreserveTypes()
    {
        // A second figure may start after a closed line, with marker and close bits on its cubic endpoint.
        Point[] points = [new(0, 0), new(1, 1), new(2, 0), new(3, 1), new(4, 1), new(5, 0)];
        PointF[] pointsF = [new(0, 0), new(1, 1), new(2, 0), new(3, 1), new(4, 1), new(5, 0)];
        byte[] types =
        [
            (byte)PathPointType.Start,
            (byte)(PathPointType.Line | PathPointType.CloseSubpath),
            (byte)PathPointType.Start,
            (byte)PathPointType.Bezier,
            (byte)PathPointType.Bezier,
            (byte)(PathPointType.Bezier3 | PathPointType.PathMarker | PathPointType.CloseSubpath)
        ];
        byte[] integerTypes = [.. types];
        byte[] floatTypes = [.. types];
        using GraphicsPath integerPath = new(points, integerTypes);
        using GraphicsPath floatPath = new(pointsF, floatTypes);

        Assert.Equal(types, integerPath.PathTypes);
        Assert.Equal(types, floatPath.PathTypes);
        Assert.Equal(types, integerTypes);
        Assert.Equal(types, floatTypes);
    }

    [Fact]
    public void MarkerAndCloseSubpath_CombineAndClearIndependently()
    {
        // Clearing a marker keeps the endpoint's line type and closed-figure bit.
        using GraphicsPath path = new();
        path.AddLine(0, 0, 3, 3);
        path.SetMarkers();
        path.CloseFigure();

        Assert.Equal(
            (byte)(PathPointType.Line | PathPointType.PathMarker | PathPointType.CloseSubpath),
            path.PathTypes[1]);

        path.ClearMarkers();

        Assert.Equal((byte)(PathPointType.Line | PathPointType.CloseSubpath), path.PathTypes[1]);
    }
}
