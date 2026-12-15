// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class GraphicsPathFigureTests
{
    private const byte Start = (byte)PathPointType.Start;
    private const byte Line = (byte)PathPointType.Line;
    private const byte Bezier = (byte)PathPointType.Bezier3;
    private const byte Marker = (byte)PathPointType.PathMarker;
    private const byte Close = (byte)PathPointType.CloseSubpath;

    [Fact]
    public void StartFigure_EmptyPath_DoesNotAddPoints()
    {
        // Starting a figure on an empty path records nothing; the next segment is the first figure.
        using GraphicsPath path = new();
        path.StartFigure();
        path.PointCount.Should().Be(0);
        path.PathTypes.Should().BeEmpty();

        path.AddLine(1, 1, 2, 2);
        path.PathTypes.Should().Equal(Start, Line);
    }

    [Fact]
    public void StartFigure_BetweenLines_StartsNewOpenFigure()
    {
        // Without StartFigure a second line joins the current figure; with it the line begins a new open figure.
        using GraphicsPath connected = new();
        connected.AddLine(1, 1, 2, 2);
        connected.AddLine(3, 3, 4, 4);
        connected.PathTypes.Should().Equal(Start, Line, Line, Line);

        using GraphicsPath separate = new();
        separate.AddLine(1, 1, 2, 2);
        separate.StartFigure();
        separate.AddLine(3, 3, 4, 4);
        separate.PathTypes.Should().Equal(Start, Line, Start, Line);
        separate.PathPoints.Should().Equal(new PointF(1, 1), new PointF(2, 2), new PointF(3, 3), new PointF(4, 4));
    }

    [Fact]
    public void StartFigure_CalledRepeatedly_DoesNotCreateEmptyFigures()
    {
        // Repeated StartFigure calls without segments in between leave no empty figures or extra points behind.
        using GraphicsPath path = new();
        path.AddLine(1, 1, 2, 2);
        path.StartFigure();
        path.StartFigure();
        path.StartFigure();
        path.PointCount.Should().Be(2);

        path.AddLine(3, 3, 4, 4);
        path.PathTypes.Should().Equal(Start, Line, Start, Line);
    }

    [Fact]
    public void CloseFigure_MultipleFigures_ClosesOnlyCurrentFigure()
    {
        // CloseFigure sets the close flag on the last point of the current figure only; earlier figures stay open.
        using GraphicsPath path = new();
        path.AddLine(1, 1, 2, 2);
        path.StartFigure();
        path.AddLine(3, 3, 4, 4);

        path.CloseFigure();
        path.PathTypes.Should().Equal(Start, Line, Start, Line | Close);
    }

    [Fact]
    public void CloseFigure_CalledTwice_IsIdempotentAndNextSegmentStartsNewFigure()
    {
        // Closing an already closed figure changes nothing, and a following segment starts a new figure.
        using GraphicsPath path = new();
        path.AddLine(1, 1, 2, 2);
        path.CloseFigure();
        path.CloseFigure();
        path.PathTypes.Should().Equal(Start, Line | Close);

        path.AddLine(3, 3, 4, 4);
        path.PathTypes.Should().Equal(Start, Line | Close, Start, Line);
    }

    [Fact]
    public void CloseAllFigures_MixedOpenAndClosedFigures_ClosesOpenFiguresOnly()
    {
        // CloseAllFigures closes every open figure while leaving already closed figures, markers and all points unchanged.
        using GraphicsPath path = new();
        path.AddRectangle(new Rectangle(0, 0, 10, 10));
        path.AddLine(20, 20, 30, 30);
        path.SetMarkers();
        path.StartFigure();
        path.AddBezier(40, 40, 50, 50, 60, 40, 70, 50);
        PointF[] points = path.PathPoints;
        path.PathTypes.Should().Equal(Start, Line, Line, Line | Close, Start, Line | Marker, Start, Bezier, Bezier, Bezier);

        path.CloseAllFigures();
        path.PathTypes.Should().Equal(Start, Line, Line, Line | Close, Start, Line | Marker | Close, Start, Bezier, Bezier, Bezier | Close);
        path.PathPoints.Should().Equal(points);
    }

    [Fact]
    public void SetMarkers_MarksOnlyLastPointAndIsIdempotent()
    {
        // A marker is set on the current last point only, repeating SetMarkers adds nothing, and later points are unmarked.
        using GraphicsPath path = new();
        path.AddLines([new Point(1, 1), new Point(2, 2), new Point(3, 3)]);
        path.SetMarkers();
        path.SetMarkers();
        path.PathTypes.Should().Equal(Start, Line, Line | Marker);

        path.AddLine(3, 3, 4, 4);
        path.PathTypes.Should().Equal(Start, Line, Line | Marker, Line);
    }

    [Fact]
    public void SetMarkers_ThenCloseFigure_CombinesMarkerAndCloseFlags()
    {
        // A marked figure end that is then closed carries both the marker and the close flags.
        using GraphicsPath path = new();
        path.AddLine(1, 1, 2, 2);
        path.SetMarkers();
        path.CloseFigure();
        path.PathTypes.Should().Equal(Start, Line | Marker | Close);
    }

    [Fact]
    public void ClearMarkers_MultipleFigures_RemovesAllMarkersAndKeepsCloseFlags()
    {
        // ClearMarkers strips markers from every figure but preserves close flags, points and fill mode.
        using GraphicsPath path = new(FillMode.Winding);
        path.AddLine(1, 1, 2, 2);
        path.SetMarkers();
        path.CloseFigure();
        path.AddLine(3, 3, 4, 4);
        path.SetMarkers();
        PointF[] points = path.PathPoints;
        path.PathTypes.Should().Equal(Start, Line | Marker | Close, Start, Line | Marker);

        path.ClearMarkers();
        path.PathTypes.Should().Equal(Start, Line | Close, Start, Line);
        path.PathPoints.Should().Equal(points);
        path.FillMode.Should().Be(FillMode.Winding);
    }

    [Fact]
    public void Reverse_EmptyPath_RemainsEmpty()
    {
        // Reversing an empty path succeeds and leaves it empty.
        using GraphicsPath path = new();
        path.Reverse();
        path.PointCount.Should().Be(0);
        path.PathTypes.Should().BeEmpty();
    }

    [Fact]
    public void Reverse_MultipleOpenFigures_ReversesFigureAndPointOrder()
    {
        // Reverse emits the last figure first, each figure's points backwards, and keeps start types on figure starts.
        using GraphicsPath path = new();
        path.AddLine(1, 1, 2, 2);
        path.StartFigure();
        path.AddLines([new Point(10, 10), new Point(20, 10), new Point(20, 20)]);

        path.Reverse();
        path.PathPoints.Should().Equal(
            new PointF(20, 20), new PointF(20, 10), new PointF(10, 10),
            new PointF(2, 2), new PointF(1, 1));
        path.PathTypes.Should().Equal(Start, Line, Line, Start, Line);
    }

    [Fact]
    public void Reverse_Twice_RestoresOriginalFiguresMarkersAndFillMode()
    {
        // Reversing twice restores the original points, figure order, close and marker flags, and fill mode.
        using GraphicsPath path = new(FillMode.Winding);
        path.AddLine(1, 1, 2, 2);
        path.SetMarkers();
        path.CloseFigure();
        path.AddBezier(5, 6, 7, 8, 9, 10, 11, 12);
        path.StartFigure();
        path.AddLines([new Point(20, 20), new Point(30, 20), new Point(30, 30)]);
        PointF[] points = path.PathPoints;
        byte[] types = path.PathTypes;

        types.Should().Equal(Start, Line | Marker | Close, Start, Bezier, Bezier, Bezier, Start, Line, Line);

        path.Reverse();
        path.PathTypes.Should().Equal(Start, Line, Line, Start, Bezier, Bezier, Bezier | Marker, Start, Line | Close);

        path.Reverse();
        path.PathPoints.Should().Equal(points);
        path.PathTypes.Should().Equal(types);
        path.FillMode.Should().Be(FillMode.Winding);
    }

    [Fact]
    public void FigureAndMarkerOperations_PreserveFillMode()
    {
        // Figure, marker and reverse operations never change a non-default fill mode.
        using GraphicsPath path = new(FillMode.Winding);
        path.AddLine(1, 1, 2, 2);

        path.StartFigure();
        path.FillMode.Should().Be(FillMode.Winding);
        path.AddLine(3, 3, 4, 4);
        path.CloseFigure();
        path.FillMode.Should().Be(FillMode.Winding);
        path.CloseAllFigures();
        path.FillMode.Should().Be(FillMode.Winding);
        path.SetMarkers();
        path.FillMode.Should().Be(FillMode.Winding);
        path.ClearMarkers();
        path.FillMode.Should().Be(FillMode.Winding);
        path.Reverse();
        path.FillMode.Should().Be(FillMode.Winding);
    }

    [Theory]
    [InlineData(FillMode.Alternate)]
    [InlineData(FillMode.Winding)]
    public void Reset_PathWithFiguresAndMarkers_ClearsPathAndRestoresAlternateFillMode(FillMode fillMode)
    {
        // Reset discards all figures, flags and markers and sets the fill mode back to Alternate.
        using GraphicsPath path = new(fillMode);
        path.AddRectangle(new Rectangle(0, 0, 10, 10));
        path.AddLine(20, 20, 30, 30);
        path.SetMarkers();

        path.Reset();
        path.PointCount.Should().Be(0);
        path.PathTypes.Should().BeEmpty();
        path.PathPoints.Should().BeEmpty();
        path.FillMode.Should().Be(FillMode.Alternate);
    }

    [Fact]
    public void Reset_OpenFigure_NextSegmentStartsFreshFigure()
    {
        // After Reset the next segment begins a new unmarked figure instead of continuing the discarded one.
        using GraphicsPath path = new();
        path.AddLine(1, 1, 2, 2);
        path.SetMarkers();

        path.Reset();
        path.AddLine(5, 5, 6, 6);
        path.PathTypes.Should().Equal(Start, Line);
        path.PathPoints.Should().Equal(new PointF(5, 5), new PointF(6, 6));
    }
}
