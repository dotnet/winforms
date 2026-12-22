// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace System.Drawing.Tests;

public partial class RegionTests
{
    private static GraphicsPath CreateTrianglePath()
    {
        GraphicsPath path = new();
        path.AddPolygon([new Point(0, 0), new Point(10, 0), new Point(0, 10)]);
        return path;
    }

    private static void AssertTriangleInclusion(Region region)
    {
        Assert.True(region.IsVisible(2, 2));
        Assert.True(region.IsVisible(1, 7));
        Assert.False(region.IsVisible(8, 8));
        Assert.False(region.IsVisible(-1, 2));
        Assert.False(region.IsVisible(2, 11));
    }

    // A default region is infinite, so it contains the origin as well as points far away in every direction.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1000000, -1000000)]
    [InlineData(1000000, -1000000)]
    [InlineData(-1000000, 1000000)]
    [InlineData(1000000, 1000000)]
    public void Ctor_Default_ContainsAnyPoint(float x, float y)
    {
        using Region region = new();
        Assert.True(region.IsVisible(x, y));
        Assert.True(region.IsVisible(new RectangleF(x, y, 10, 10)));
    }

    // A rectangle region includes its left and top edges but excludes its right and bottom edges.
    [Theory]
    [InlineData(1, 2, true)]
    [InlineData(3, 5, true)]
    [InlineData(2, 3, true)]
    [InlineData(4, 2, false)]
    [InlineData(1, 6, false)]
    [InlineData(0, 2, false)]
    [InlineData(1, 1, false)]
    public void Ctor_Rectangle_IncludesOnlyPointsInsideRectangle(int x, int y, bool expected)
    {
        using Region region = new(new Rectangle(1, 2, 3, 4));
        Assert.Equal(expected, region.IsVisible(new Point(x, y)));
    }

    // A region built from a RectangleF keeps its fractional origin and size in its bounds, includes interior points
    // and rejects points outside the rectangle. Points stay well away from the fractional edges because GDI+
    // rasterizes region hit tests to pixels.
    [Theory]
    [InlineData(12f, 22f, true)]
    [InlineData(25.5f, 40.25f, true)]
    [InlineData(39f, 59f, true)]
    [InlineData(8f, 40f, false)]
    [InlineData(43f, 40f, false)]
    [InlineData(25f, 18f, false)]
    [InlineData(25f, 64f, false)]
    public void Ctor_RectangleF_IncludesOnlyPointsInsideRectangle(float x, float y, bool expected)
    {
        RectangleF rectangle = new(10.5f, 20.5f, 30.25f, 40.75f);
        using Region region = new(rectangle);
        Assert.Equal(rectangle, region.GetBounds(s_graphic));
        Assert.Equal(expected, region.IsVisible(new PointF(x, y)));
    }

    // Rectangle and RectangleF constructors describe the same area when given equivalent integer coordinates.
    [Fact]
    public void Ctor_Rectangle_EqualsRectangleFRegion()
    {
        using Region region = new(new Rectangle(1, 2, 3, 4));
        using Region other = new(new RectangleF(1, 2, 3, 4));
        Assert.True(region.Equals(other, s_graphic));
    }

    // A non-rectangular path region includes points inside the shape and excludes points within its bounds but outside the shape.
    [Fact]
    public void Ctor_GraphicsPath_IncludesOnlyPointsInsideShape()
    {
        using GraphicsPath path = CreateTrianglePath();
        using Region region = new(path);
        AssertTriangleInclusion(region);
        Assert.Equal(new RectangleF(0, 0, 10, 10), region.GetBounds(s_graphic));
    }

    private static GraphicsPath CreateNestedRectanglesPath(FillMode fillMode)
    {
        GraphicsPath path = new(fillMode);
        path.AddRectangle(new Rectangle(0, 0, 10, 10));
        path.AddRectangle(new Rectangle(3, 3, 4, 4));
        return path;
    }

    private static void AssertNestedRectanglesInclusion(Region region, bool innerVisible)
    {
        Assert.True(region.IsVisible(1, 1));
        Assert.Equal(innerVisible, region.IsVisible(5, 5));
        Assert.False(region.IsVisible(11, 11));
    }

    // The path fill mode decides whether a nested figure becomes a hole (Alternate) or stays filled (Winding).
    [Theory]
    [InlineData(FillMode.Alternate, false)]
    [InlineData(FillMode.Winding, true)]
    public void Ctor_GraphicsPath_HonorsFillMode(FillMode fillMode, bool innerVisible)
    {
        using GraphicsPath path = CreateNestedRectanglesPath(fillMode);
        using Region region = new(path);
        AssertNestedRectanglesInclusion(region, innerVisible);
    }

    // Serialized data of a path region keeps the hole or filled center produced by the path fill mode.
    [Theory]
    [InlineData(FillMode.Alternate, false)]
    [InlineData(FillMode.Winding, true)]
    public void Ctor_RegionData_PathRegion_PreservesFillMode(FillMode fillMode, bool innerVisible)
    {
        using GraphicsPath path = CreateNestedRectanglesPath(fillMode);
        using Region region = new(path);
        using Region other = new(region.GetRegionData()!);
        AssertNestedRectanglesInclusion(other, innerVisible);
    }

    // A clone of a path region keeps the hole or filled center produced by the path fill mode.
    [Theory]
    [InlineData(FillMode.Alternate, false)]
    [InlineData(FillMode.Winding, true)]
    public void Clone_PathRegion_PreservesFillMode(FillMode fillMode, bool innerVisible)
    {
        using GraphicsPath path = CreateNestedRectanglesPath(fillMode);
        using Region region = new(path);
        using Region clone = region.Clone();
        AssertNestedRectanglesInclusion(clone, innerVisible);
    }

    // The region captures the path at construction; later changes to or disposal of the path do not alter it.
    [Fact]
    public void Ctor_GraphicsPath_LaterPathChangesDoNotAffectRegion()
    {
        GraphicsPath path = CreateTrianglePath();
        using Region region = new(path);

        path.Reset();
        path.AddRectangle(new Rectangle(20, 20, 5, 5));
        Assert.False(region.IsVisible(22, 22));
        AssertTriangleInclusion(region);

        path.Dispose();
        AssertTriangleInclusion(region);
    }

    // Disposing the region does not dispose the path it was created from.
    [Fact]
    public void Dispose_DoesNotDisposeSourcePath()
    {
        using GraphicsPath path = CreateTrianglePath();
        Region region = new(path);
        region.Dispose();

        Assert.Equal(3, path.PointCount);
        using Region other = new(path);
        AssertTriangleInclusion(other);
    }

    // Serialized data of a non-rectangular path region recreates the same shape.
    [Fact]
    public void Ctor_RegionData_PathRegion_PreservesInclusion()
    {
        using GraphicsPath path = CreateTrianglePath();
        using Region region = new(path);
        using Region other = new(region.GetRegionData()!);
        AssertTriangleInclusion(other);
        Assert.True(region.Equals(other, s_graphic));
    }

    // Serialized data of an infinite region recreates an infinite region.
    [Fact]
    public void Ctor_RegionData_InfiniteRegion_IsInfinite()
    {
        using Region region = new();
        using Region other = new(region.GetRegionData()!);
        Assert.True(other.IsInfinite(s_graphic));
        Assert.False(other.IsEmpty(s_graphic));
        Assert.True(other.IsVisible(-1000000, 1000000));
    }

    // Serialized data of an emptied region recreates an empty region.
    [Fact]
    public void Ctor_RegionData_EmptyRegion_IsEmpty()
    {
        using Region region = new(new Rectangle(1, 2, 3, 4));
        region.MakeEmpty();

        using Region other = new(region.GetRegionData()!);
        Assert.True(other.IsEmpty(s_graphic));
        Assert.False(other.IsInfinite(s_graphic));
        Assert.False(other.IsVisible(2, 3));
    }

    // The region copies the serialized bytes; clearing the source array afterwards does not alter it.
    [Fact]
    public void Ctor_RegionData_LaterDataChangesDoNotAffectRegion()
    {
        using Region region = new(new Rectangle(1, 2, 3, 4));
        RegionData regionData = region.GetRegionData()!;
        using Region other = new(regionData);

        Array.Clear(regionData.Data);

        Assert.True(other.IsVisible(2, 3));
        Assert.False(other.IsVisible(5, 7));
        Assert.Equal(new RectangleF(1, 2, 3, 4), other.GetBounds(s_graphic));
    }

    // Serialized data truncated from a valid region is rejected by GDI+.
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(16)]
    public void Ctor_TruncatedRegionData_ThrowsExternalException(int bytesRemoved)
    {
        using GraphicsPath path = CreateTrianglePath();
        using Region region = new(path);
        RegionData regionData = region.GetRegionData()!;
        regionData.Data = regionData.Data[..^bytesRemoved];

        Assert.Throws<ExternalException>(() => new Region(regionData));
    }

    // A clone of an infinite region stays infinite.
    [Fact]
    public void Clone_InfiniteRegion_IsInfinite()
    {
        using Region region = new();
        using Region clone = region.Clone();
        Assert.True(clone.IsInfinite(s_graphic));
        Assert.True(clone.IsVisible(1000000, -1000000));
    }

    // A clone of an emptied region stays empty.
    [Fact]
    public void Clone_EmptyRegion_IsEmpty()
    {
        using Region region = new();
        region.MakeEmpty();

        using Region clone = region.Clone();
        Assert.True(clone.IsEmpty(s_graphic));
        Assert.False(clone.IsVisible(0, 0));
    }

    // A clone of a non-rectangular path region keeps the same shape.
    [Fact]
    public void Clone_PathRegion_PreservesInclusion()
    {
        using GraphicsPath path = CreateTrianglePath();
        using Region region = new(path);
        using Region clone = region.Clone();
        AssertTriangleInclusion(clone);
        Assert.True(region.Equals(clone, s_graphic));
    }

    // Changing a clone does not change the original, and changing the original does not change the clone.
    [Fact]
    public void Clone_ChangesAreIndependent()
    {
        using Region region = new(new Rectangle(1, 2, 3, 4));
        using Region clone = region.Clone();

        clone.MakeEmpty();
        Assert.True(region.IsVisible(2, 3));
        Assert.True(clone.IsEmpty(s_graphic));

        region.MakeInfinite();
        Assert.True(clone.IsEmpty(s_graphic));
        Assert.True(region.IsInfinite(s_graphic));
    }

    // A clone remains usable after the original region is disposed.
    [Fact]
    public void Clone_OriginalDisposed_CloneRemainsUsable()
    {
        Region region = new(new Rectangle(1, 2, 3, 4));
        using Region clone = region.Clone();
        region.Dispose();

        Assert.True(clone.IsVisible(2, 3));
        Assert.Equal(new RectangleF(1, 2, 3, 4), clone.GetBounds(s_graphic));
        using Region secondClone = clone.Clone();
        Assert.True(secondClone.IsVisible(2, 3));
    }

    // Disposing a region more than once is a no-op and the region stays unusable.
    [Fact]
    public void Dispose_MultipleTimes_DoesNotThrow()
    {
        Region region = new(new Rectangle(1, 2, 3, 4));
        region.Dispose();
        region.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => region.IsVisible(2, 3));
    }

    // Disposing a clone does not affect the region it was cloned from.
    [Fact]
    public void Dispose_Clone_DoesNotAffectOriginal()
    {
        using Region region = new(new Rectangle(1, 2, 3, 4));
        Region clone = region.Clone();
        clone.Dispose();

        Assert.True(region.IsVisible(2, 3));
        AssertExtensions.Throws<ArgumentException>(null, () => clone.IsVisible(2, 3));
    }
}
