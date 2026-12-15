// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Numerics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace System.Drawing.Tests;

public partial class RegionTests
{
    private static Region CreateCompositeRegion(string kind)
    {
        Region region;
        switch (kind)
        {
            case "UnionDisjoint":
                region = new(new Rectangle(0, 0, 10, 10));
                region.Union(new Rectangle(20, 5, 10, 10));
                break;
            case "ExcludeHole":
                region = new(new Rectangle(0, 0, 30, 30));
                region.Exclude(new Rectangle(10, 10, 10, 10));
                break;
            case "XorOverlap":
                region = new(new Rectangle(0, 0, 20, 20));
                region.Xor(new Rectangle(10, 10, 20, 20));
                break;
            case "IntersectEllipse":
                using (GraphicsPath path = new())
                {
                    path.AddEllipse(0, 0, 40, 30);
                    region = new(path);
                }

                region.Intersect(new Rectangle(10, 0, 40, 40));
                break;
            case "ComplementPath":
                region = new(new Rectangle(5, 5, 10, 10));
                using (GraphicsPath path = new())
                {
                    path.AddRectangle(new Rectangle(0, 0, 30, 20));
                    region.Complement(path);
                }

                break;
            case "UnionAfterMakeEmpty":
                region = new();
                region.MakeEmpty();
                region.Union(new Rectangle(0, 0, 5, 5));
                region.Union(new RectangleF(2.5f, 10, 5, 5));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }

        return region;
    }

    private static Matrix CreateScaleTranslateMatrix()
    {
        Matrix matrix = new();
        matrix.Translate(7, -3);
        matrix.Scale(2, 3);
        return matrix;
    }

    private static RectangleF[] ToRectangleFs(RECT[] rects) =>
        Array.ConvertAll(rects, r => (RectangleF)Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom));

    // GDI may batch DeleteObject, so query the region data first: that call is not batched and flushes
    // any pending deletion before the handle type is checked.
    private static unsafe bool IsLiveRegionHandle(nint handle) =>
        PInvokeCore.GetRegionData((HRGN)handle, 0, null) != 0
            && PInvokeCore.GetObjectType((HGDIOBJ)handle) == (uint)OBJ_TYPE.OBJ_REGION;

    private static void DeleteOwnedRegionHandles(params ReadOnlySpan<nint> handles)
    {
        for (int i = 0; i < handles.Length; i++)
        {
            nint handle = handles[i];
            if (handle != 0 && !handles[..i].Contains(handle))
            {
                PInvokeCore.DeleteObject((HGDIOBJ)handle);
            }
        }
    }

    // Releases a caller-owned HRGN and asserts that it was deleted. The handle stays tracked for cleanup
    // when it is still live, so a release that silently fails does not leak it.
    private static void ReleaseAndAssertDeleted(Region releaser, ref nint handle)
    {
        releaser.ReleaseHrgn(handle);
        bool stillLive = IsLiveRegionHandle(handle);
        if (!stillLive)
        {
            handle = 0;
        }

        Assert.False(stillLive);
    }

    // Serializing a region built from a tree of combine operations and rebuilding it from that data
    // reproduces the same region: the rebuilt region serializes back to identical bytes and reports the
    // same scans with and without a transforming matrix, even after the source region is disposed.
    [Theory]
    [InlineData("UnionDisjoint")]
    [InlineData("ExcludeHole")]
    [InlineData("XorOverlap")]
    [InlineData("IntersectEllipse")]
    [InlineData("ComplementPath")]
    [InlineData("UnionAfterMakeEmpty")]
    public void GetRegionData_CompositeRegion_RoundTripsBytesAndScans(string kind)
    {
        using Matrix identity = new();
        using Matrix transform = CreateScaleTranslateMatrix();

        Region source = CreateCompositeRegion(kind);
        RegionData data;
        RectangleF[] expectedScans;
        RectangleF[] expectedTransformedScans;
        try
        {
            data = source.GetRegionData();
            expectedScans = source.GetRegionScans(identity);
            expectedTransformedScans = source.GetRegionScans(transform);
        }
        finally
        {
            source.Dispose();
        }

        Assert.True(expectedScans.Length > 1);

        using Region rebuilt = new(data);
        Assert.Equal(data.Data, rebuilt.GetRegionData().Data);
        Assert.Equal(expectedScans, rebuilt.GetRegionScans(identity));
        Assert.Equal(expectedTransformedScans, rebuilt.GetRegionScans(transform));
    }

    // Each GetRegionData call returns a fresh copy of the region's current state. Changing the region
    // afterwards does not alter data captured earlier, and that data still rebuilds the earlier shape.
    [Fact]
    public void GetRegionData_LaterRegionChanges_DoNotAffectCapturedData()
    {
        using Matrix identity = new();
        using Region region = new(new Rectangle(1, 2, 3, 4));

        RegionData first = region.GetRegionData();
        RegionData second = region.GetRegionData();
        Assert.NotSame(first.Data, second.Data);
        Assert.Equal(first.Data, second.Data);
        byte[] firstBytes = (byte[])first.Data.Clone();

        region.Union(new Rectangle(10, 2, 3, 4));
        Assert.Equal(firstBytes, first.Data);
        Assert.NotEqual(firstBytes, region.GetRegionData().Data);

        using Region rebuilt = new(first);
        Assert.Equal([new RectangleF(1, 2, 3, 4)], rebuilt.GetRegionScans(identity));
    }

    // Two regions rebuilt from the same data are independent: changing one leaves the other and the
    // shared data untouched.
    [Fact]
    public void Ctor_RegionData_SameDataCreatesIndependentRegions()
    {
        using Matrix identity = new();
        using Region source = CreateCompositeRegion("UnionDisjoint");
        RegionData data = source.GetRegionData();
        byte[] originalBytes = (byte[])data.Data.Clone();
        RectangleF[] originalScans = source.GetRegionScans(identity);

        using Region first = new(data);
        using Region second = new(data);
        first.Exclude(new Rectangle(0, 0, 100, 100));

        Assert.Empty(first.GetRegionScans(identity));
        Assert.Equal(originalScans, second.GetRegionScans(identity));
        Assert.Equal(originalBytes, data.Data);
    }

    // A region with several horizontal bands reports every band mapped through the matrix, and asking
    // for transformed scans changes neither the matrix nor the region.
    [Fact]
    public void GetRegionScans_MultiBandRegion_MatrixMapsEveryBandWithoutSideEffects()
    {
        using Matrix identity = new();
        using Matrix transform = CreateScaleTranslateMatrix();
        float[] transformElements = transform.Elements;
        using Region region = new(new Rectangle(0, 0, 10, 10));
        region.Union(new Rectangle(0, 10, 20, 5));

        Assert.Equal(
            [new RectangleF(0, 0, 10, 10), new RectangleF(0, 10, 20, 5)],
            region.GetRegionScans(identity));
        Assert.Equal(
            [new RectangleF(7, -3, 20, 30), new RectangleF(7, 27, 40, 15)],
            region.GetRegionScans(transform));

        Assert.Equal(transformElements, transform.Elements);
        Assert.Equal(
            [new RectangleF(0, 0, 10, 10), new RectangleF(0, 10, 20, 5)],
            region.GetRegionScans(identity));
    }

    // Quarter and half turns map an axis-aligned rectangle onto another axis-aligned rectangle, so the
    // scans are the single rotated rectangle.
    [Theory]
    [InlineData(90f, -20f, 0f, 20f, 10f)]
    [InlineData(180f, -10f, -20f, 10f, 20f)]
    [InlineData(270f, 0f, -10f, 20f, 10f)]
    public void GetRegionScans_RightAngleRotation_ReturnsRotatedRectangle(float angle, float x, float y, float width, float height)
    {
        using Matrix rotation = new();
        rotation.Rotate(angle);
        using Region region = new(new Rectangle(0, 0, 10, 20));

        Assert.Equal([new RectangleF(x, y, width, height)], region.GetRegionScans(rotation));
    }

    // An empty region has no scans whatever matrix is applied.
    [Fact]
    public void GetRegionScans_EmptyRegionWithTransform_ReturnsEmpty()
    {
        using Matrix transform = CreateScaleTranslateMatrix();
        transform.Rotate(30);
        using Region region = new(new Rectangle(1, 2, 3, 4));
        region.MakeEmpty();

        Assert.Empty(region.GetRegionScans(transform));
    }

    // The HRGN produced for a region covers exactly the rectangles reported by its scans, and a region
    // created back from that HRGN reports the same scans and leaves the borrowed HRGN intact when disposed.
    [Theory]
    [InlineData("UnionDisjoint")]
    [InlineData("ExcludeHole")]
    [InlineData("XorOverlap")]
    [InlineData("IntersectEllipse")]
    [InlineData("ComplementPath")]
    [InlineData("UnionAfterMakeEmpty")]
    public void GetHrgn_CompositeRegion_MatchesScansAndRoundTripsThroughFromHrgn(string kind)
    {
        using Matrix identity = new();
        using Region region = CreateCompositeRegion(kind);
        RectangleF[] expectedScans = region.GetRegionScans(identity);

        nint handle = region.GetHrgn(s_graphic);
        try
        {
            Assert.True(IsLiveRegionHandle(handle));
            Assert.Equal(expectedScans, ToRectangleFs(((HRGN)handle).GetRegionRects()));

            using (Region fromHandle = Region.FromHrgn(handle))
            {
                Assert.Equal(expectedScans, fromHandle.GetRegionScans(identity));
            }

            Assert.True(IsLiveRegionHandle(handle));
            Assert.Equal(expectedScans, ToRectangleFs(((HRGN)handle).GetRegionRects()));
        }
        finally
        {
            DeleteOwnedRegionHandles(handle);
        }
    }

    // GetHrgn hands the caller a new HRGN on every call. Releasing one handle deletes only that handle;
    // the region and any other handle it produced remain valid.
    [Fact]
    public void GetHrgn_EachCallReturnsCallerOwnedHandle_ReleaseDeletesOnlyThatHandle()
    {
        using Matrix identity = new();
        using Region region = CreateCompositeRegion("UnionDisjoint");
        RectangleF[] expectedScans = region.GetRegionScans(identity);

        // Each owned handle is cleared once its release has been verified, so the cleanup below deletes only
        // handles still owned when an assertion fails.
        nint first = 0;
        nint second = 0;
        nint third = 0;
        try
        {
            first = region.GetHrgn(s_graphic);
            second = region.GetHrgn(s_graphic);
            Assert.NotEqual(first, second);
            Assert.True(IsLiveRegionHandle(first));
            Assert.True(IsLiveRegionHandle(second));

            ReleaseAndAssertDeleted(region, ref first);
            Assert.True(IsLiveRegionHandle(second));
            Assert.Equal(expectedScans, ToRectangleFs(((HRGN)second).GetRegionRects()));
            Assert.Equal(expectedScans, region.GetRegionScans(identity));

            third = region.GetHrgn(s_graphic);
            Assert.True(IsLiveRegionHandle(third));

            ReleaseAndAssertDeleted(region, ref second);
            Assert.True(IsLiveRegionHandle(third));

            ReleaseAndAssertDeleted(region, ref third);
        }
        finally
        {
            DeleteOwnedRegionHandles(first, second, third);
        }
    }

    // The HRGN belongs to the caller rather than to the region that produced it. It survives disposal of
    // the producing region with its geometry intact, and it can be released through another region,
    // including a disposed one, without affecting a producing region that is still alive.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReleaseHrgn_HandleFromAnotherRegion_DeletesHandle(bool disposeProducer, bool disposeReleasingRegion)
    {
        using Matrix identity = new();
        Region producer = new(new Rectangle(1, 2, 3, 4));
        Region releaser = new();
        nint handle = 0;
        try
        {
            handle = producer.GetHrgn(s_graphic);
            Assert.True(IsLiveRegionHandle(handle));

            if (disposeProducer)
            {
                producer.Dispose();
                Assert.True(IsLiveRegionHandle(handle));
                Assert.Equal([new RectangleF(1, 2, 3, 4)], ToRectangleFs(((HRGN)handle).GetRegionRects()));
            }

            if (disposeReleasingRegion)
            {
                releaser.Dispose();
            }

            ReleaseAndAssertDeleted(releaser, ref handle);

            if (!disposeProducer)
            {
                Assert.Equal([new RectangleF(1, 2, 3, 4)], producer.GetRegionScans(identity));
            }
        }
        finally
        {
            DeleteOwnedRegionHandles(handle);
            releaser.Dispose();
            producer.Dispose();
        }
    }

    // The HRGN is produced in device coordinates, so the world transform of the Graphics is applied to
    // it, while the region itself and the Graphics transform are left unchanged.
    [Fact]
    public void GetHrgn_GraphicsWorldTransform_AppliesTransformToHandle()
    {
        using Matrix identity = new();
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.TranslateTransform(10, 20);
        graphics.ScaleTransform(2, 3);
        Matrix3x2 graphicsTransform = graphics.TransformElements;
        using Region region = new(new Rectangle(1, 2, 3, 4));

        nint handle = region.GetHrgn(graphics);
        try
        {
            Assert.Equal([new RectangleF(12, 26, 6, 12)], ToRectangleFs(((HRGN)handle).GetRegionRects()));
        }
        finally
        {
            DeleteOwnedRegionHandles(handle);
        }

        Assert.Equal([new RectangleF(1, 2, 3, 4)], region.GetRegionScans(identity));
        Assert.Equal(graphicsTransform, graphics.TransformElements);
    }

    // FromHrgn copies the geometry of a borrowed HRGN. The source handle stays valid and owned by the
    // caller, later changes to the region do not alter it, and the region outlives the handle's deletion.
    [Fact]
    public void FromHrgn_BorrowedHandle_RemainsValidAndRegionOutlivesIt()
    {
        using Matrix identity = new();
        RectangleF[] expectedScans = [new(0, 0, 10, 5), new(0, 5, 10, 5), new(20, 5, 10, 5)];
        HRGN source = PInvokeCore.CreateRectRgn(0, 0, 10, 10);
        Region region;
        try
        {
            using (RegionScope second = new(20, 5, 30, 10))
            {
                Assert.Equal(
                    GDI_REGION_TYPE.COMPLEXREGION,
                    PInvokeCore.CombineRgn(source, source, second, RGN_COMBINE_MODE.RGN_OR));
            }

            region = Region.FromHrgn(source);

            Assert.True(IsLiveRegionHandle(source));
            Assert.Equal(expectedScans, region.GetRegionScans(identity));

            region.Union(new Rectangle(50, 50, 5, 5));
            Assert.Equal(expectedScans, ToRectangleFs(source.GetRegionRects()));
        }
        finally
        {
            Assert.True(PInvokeCore.DeleteObject(source));
        }

        using (region)
        {
            Assert.False(IsLiveRegionHandle(source));
            Assert.Equal([.. expectedScans, new(50, 50, 5, 5)], region.GetRegionScans(identity));
        }
    }

    // An empty HRGN produces an empty region with no scans. The HRGN is only borrowed, so it stays valid
    // after the region created from it is disposed.
    [Fact]
    public void FromHrgn_EmptyHandle_ReturnsEmptyRegion()
    {
        using Matrix identity = new();
        using RegionScope empty = new(0, 0, 0, 0);
        Region region = Region.FromHrgn(empty.Region);
        try
        {
            Assert.True(region.IsEmpty(s_graphic));
            Assert.Empty(region.GetRegionScans(identity));
        }
        finally
        {
            region.Dispose();
        }

        Assert.True(IsLiveRegionHandle(empty.Region));
    }

    // A GDI handle that is not a region, such as a bitmap handle, is rejected.
    [Fact]
    public void FromHrgn_NonRegionHandle_ThrowsArgumentException()
    {
        using Bitmap bitmap = new(1, 1);
        nint hbitmap = bitmap.GetHbitmap();
        try
        {
            AssertExtensions.Throws<ArgumentException>(null, () => Region.FromHrgn(hbitmap));
        }
        finally
        {
            Assert.True(PInvokeCore.DeleteObject((HGDIOBJ)hbitmap));
        }
    }
}
