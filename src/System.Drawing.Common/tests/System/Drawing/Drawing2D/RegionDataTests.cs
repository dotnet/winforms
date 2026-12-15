// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace System.Drawing.Drawing2D.Tests;

public class RegionDataTests
{
    private static readonly Rectangle s_source = new(1, 2, 3, 4);
    private static readonly Rectangle s_other = new(20, 30, 5, 6);

    private static RegionData GetRectangleData(Rectangle rectangle)
    {
        using Region region = new(rectangle);
        return region.GetRegionData()!;
    }

    private static RectangleF[] GetScans(Region region)
    {
        using Matrix identity = new();
        return region.GetRegionScans(identity);
    }

    public static TheoryData<string> RegionKinds() => ["Infinite", "Empty", "Rectangle", "Ellipse", "Union"];

    private static Region CreateRegion(string kind)
    {
        switch (kind)
        {
            case "Infinite":
                return new Region();
            case "Empty":
                Region empty = new();
                empty.MakeEmpty();
                return empty;
            case "Rectangle":
                return new Region(s_source);
            case "Ellipse":
                using (GraphicsPath path = new())
                {
                    path.AddEllipse(0, 0, 10, 10);
                    return new Region(path);
                }

            case "Union":
                Region union = new(s_source);
                union.Union(s_other);
                return union;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
    }

    // Every kind of region serializes to a nonempty buffer whose leading size field describes exactly the
    // rest of the buffer, so the returned array is neither over-allocated nor padded.
    [Theory]
    [MemberData(nameof(RegionKinds))]
    public void GetRegionData_ReturnsNonEmptyBufferSizedByItsHeader(string kind)
    {
        using Region region = CreateRegion(kind);

        byte[] data = region.GetRegionData()!.Data;

        Assert.NotEmpty(data);
        Assert.True(data.Length > 8);
        Assert.Equal(data.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(data));
    }

    // RegionData is a plain holder: its setter keeps the exact array (or null) it is given without copying or
    // validating the bytes.
    [Fact]
    public void Data_Set_StoresArrayWithoutValidation()
    {
        RegionData regionData = GetRectangleData(s_source);
        byte[] garbage = [1, 2, 3];

        regionData.Data = garbage;
        Assert.Same(garbage, regionData.Data);
        Assert.Equal([1, 2, 3], regionData.Data);

        regionData.Data = null!;
        Assert.Null(regionData.Data);
    }

    // A region is built from whatever bytes the RegionData currently holds. Replacing the data with another
    // region's bytes, or with a copy of the original bytes, yields that region's membership.
    [Fact]
    public void Ctor_RegionData_UsesCurrentlyAssignedBytes()
    {
        RegionData regionData = GetRectangleData(s_source);
        byte[] sourceBytes = regionData.Data;

        regionData.Data = GetRectangleData(s_other).Data;
        using (Region other = new(regionData))
        {
            Assert.Equal([new RectangleF(s_other.X, s_other.Y, s_other.Width, s_other.Height)], GetScans(other));
            Assert.True(other.IsVisible(22, 33));
            Assert.False(other.IsVisible(2, 3));
        }

        regionData.Data = (byte[])sourceBytes.Clone();
        using Region copy = new(regionData);
        Assert.Equal([new RectangleF(s_source.X, s_source.Y, s_source.Width, s_source.Height)], GetScans(copy));
        Assert.True(copy.IsVisible(2, 3));
        Assert.False(copy.IsVisible(22, 33));
    }

    // Equivalent regions created through different constructors serialize to identical bytes.
    [Fact]
    public void GetRegionData_EquivalentRectangleRegions_ProduceIdenticalBytes()
    {
        using Region fromRectangle = new(s_source);
        using Region fromRectangleF = new(new RectangleF(s_source.X, s_source.Y, s_source.Width, s_source.Height));

        Assert.Equal(fromRectangle.GetRegionData()!.Data, fromRectangleF.GetRegionData()!.Data);
    }

    // Changing any single byte of a serialized region, whether in the size field, checksum, format marker or
    // geometry, makes the constructor reject the buffer rather than build a different region. The rejected
    // buffer is left untouched.
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(35)]
    public void Ctor_RegionData_CorruptedByte_ThrowsExternalException(int index)
    {
        RegionData regionData = GetRectangleData(s_source);
        Assert.Equal(36, regionData.Data.Length);
        regionData.Data[index] ^= 0xFF;
        byte[] corrupted = (byte[])regionData.Data.Clone();

        Assert.Throws<ExternalException>(() => new Region(regionData));
        Assert.Equal(corrupted, regionData.Data);
    }

    // A buffer cut short in the middle of a multi-rectangle region is rejected, even when the shorter length
    // happens to equal the length of a valid single-rectangle buffer.
    [Theory]
    [InlineData(8)]
    [InlineData(20)]
    [InlineData(36)]
    [InlineData(59)]
    public void Ctor_RegionData_TruncatedMultiRectangleData_ThrowsExternalException(int length)
    {
        using Region union = CreateRegion("Union");
        RegionData regionData = union.GetRegionData()!;
        Assert.Equal(60, regionData.Data.Length);
        regionData.Data = regionData.Data[..length];

        Assert.Throws<ExternalException>(() => new Region(regionData));
    }

    // Bytes after the length declared in the header are ignored: the region is rebuilt with the original
    // membership and serializes back to the original buffer without the extra bytes.
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(100)]
    public void Ctor_RegionData_TrailingBytes_AreIgnored(int extraBytes)
    {
        using Region union = CreateRegion("Union");
        RegionData regionData = union.GetRegionData()!;
        byte[] original = regionData.Data;
        byte[] padded = new byte[original.Length + extraBytes];
        original.CopyTo(padded);
        padded.AsSpan(original.Length).Fill(0xCD);
        regionData.Data = padded;

        using Region rebuilt = new(regionData);

        Assert.Equal(GetScans(union), GetScans(rebuilt));
        Assert.Equal(original, rebuilt.GetRegionData()!.Data);
    }
}
