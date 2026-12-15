// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

public class FrameDimensionTests
{
    [Fact]
    public void Ctor_Guid()
    {
        Guid guid = Guid.NewGuid();
        FrameDimension fd = new(guid);
        Assert.Equal(guid, fd.Guid);
    }

    public static IEnumerable<TheoryDataRow<Guid, FrameDimension>> ImageFormatGuidTestData
    {
        get
        {
            yield return new(new Guid("{6aedbd6d-3fb5-418a-83a6-7f45229dc872}"), FrameDimension.Time);
            yield return new(new Guid("{84236f7b-3bd3-428f-8dab-4ea1439ca315}"), FrameDimension.Resolution);
            yield return new(new Guid("{7462dc86-6180-4c7e-8e3f-ee7333a7a483}"), FrameDimension.Page);
            yield return new(new Guid("48749428-316f-496a-ab30-c819a92b3137"), new FrameDimension(new Guid("48749428-316f-496a-ab30-c819a92b3137")));
            yield return new(Guid.Empty, new FrameDimension(Guid.Empty));
        }
    }

    public static IEnumerable<TheoryDataRow<FrameDimension, object?, bool>> FrameDimensionEqualsTestData
    {
        get
        {
            yield return new(new FrameDimension(new Guid("48749428-316f-496a-ab30-c819a92b3137")), new FrameDimension(new Guid("48749428-316f-496a-ab30-c819a92b3137")), true);
            yield return new(new FrameDimension(new Guid("48749428-316f-496a-ab30-c819a92b3137")), new FrameDimension(new Guid("b96b3cad-0728-11d3-9d7b-0000f81ef32e")), false);
            yield return new(new FrameDimension(new Guid("48749428-316f-496a-ab30-c819a92b3137")), null, false);
            yield return new(new FrameDimension(new Guid("48749428-316f-496a-ab30-c819a92b3137")), new(), false);

            // A standard dimension equals a separately constructed instance with the same identifier.
            yield return new(FrameDimension.Time, new FrameDimension(new Guid("{6aedbd6d-3fb5-418a-83a6-7f45229dc872}")), true);
            yield return new(new FrameDimension(new Guid("{7462dc86-6180-4c7e-8e3f-ee7333a7a483}")), FrameDimension.Page, true);
            yield return new(new FrameDimension(Guid.Empty), new FrameDimension(Guid.Empty), true);

            // The standard dimensions are distinct from each other.
            yield return new(FrameDimension.Time, FrameDimension.Page, false);
            yield return new(FrameDimension.Page, FrameDimension.Resolution, false);
            yield return new(FrameDimension.Resolution, FrameDimension.Time, false);

            // Objects that only carry the same identifier, such as the raw GUID or an image format, are not equal.
            yield return new(FrameDimension.Time, FrameDimension.Time.Guid, false);
            yield return new(new FrameDimension(Guid.Empty), ImageFormat.MemoryBmp, false);
            yield return new(new FrameDimension(ImageFormat.Png.Guid), ImageFormat.Png, false);
        }
    }

    public static IEnumerable<TheoryDataRow<FrameDimension>> StandardAndArbitraryFrameDimensionTestData
    {
        get
        {
            yield return new(FrameDimension.Time);
            yield return new(FrameDimension.Resolution);
            yield return new(FrameDimension.Page);
            yield return new(new FrameDimension(new Guid("48749428-316f-496a-ab30-c819a92b3137")));
            yield return new(new FrameDimension(Guid.Empty));
        }
    }

    public static IEnumerable<TheoryDataRow<string, FrameDimension>> FrameDimensionToStringTestData
    {
        get
        {
            yield return new("Time", FrameDimension.Time);
            yield return new("Resolution", FrameDimension.Resolution);
            yield return new("Page", FrameDimension.Page);
            yield return new("[FrameDimension: 48749428-316f-496a-ab30-c819a92b3137]", new FrameDimension(new Guid("48749428-316f-496a-ab30-c819a92b3137")));
            yield return new("[FrameDimension: 00000000-0000-0000-0000-000000000000]", new FrameDimension(Guid.Empty));

            // The friendly names belong to the shared standard instances; an equal instance constructed from a
            // standard identifier formats its GUID instead.
            yield return new("[FrameDimension: 6aedbd6d-3fb5-418a-83a6-7f45229dc872]", new FrameDimension(new Guid("{6aedbd6d-3fb5-418a-83a6-7f45229dc872}")));
            yield return new("[FrameDimension: 84236f7b-3bd3-428f-8dab-4ea1439ca315]", new FrameDimension(new Guid("{84236f7b-3bd3-428f-8dab-4ea1439ca315}")));
            yield return new("[FrameDimension: 7462dc86-6180-4c7e-8e3f-ee7333a7a483]", new FrameDimension(new Guid("{7462dc86-6180-4c7e-8e3f-ee7333a7a483}")));
        }
    }

    [Fact]
    public void StandardDimensions_ReturnSameInstanceOnEveryAccess()
    {
        // Each standard dimension is a single shared instance, so repeated reads observe the same object and the
        // three standard dimensions never alias each other.
        FrameDimension time = FrameDimension.Time;
        FrameDimension resolution = FrameDimension.Resolution;
        FrameDimension page = FrameDimension.Page;

        Assert.Same(time, FrameDimension.Time);
        Assert.Same(resolution, FrameDimension.Resolution);
        Assert.Same(page, FrameDimension.Page);
        Assert.NotSame(time, resolution);
        Assert.NotSame(resolution, page);
        Assert.NotSame(page, time);
    }

    [Theory]
    [MemberData(nameof(StandardAndArbitraryFrameDimensionTestData))]
    public void Equals_InstanceWithSameGuid_IsSymmetricWithEqualHashCode(FrameDimension frameDimension)
    {
        // A dimension rebuilt from another dimension's GUID is interchangeable with it: equality holds in both
        // directions and both report the GUID's hash code, so either can be used as a dictionary key.
        FrameDimension copy = new(frameDimension.Guid);

        Assert.True(frameDimension.Equals(frameDimension));
        Assert.True(frameDimension.Equals(copy));
        Assert.True(copy.Equals(frameDimension));
        Assert.Equal(frameDimension.GetHashCode(), copy.GetHashCode());
        Assert.Equal(frameDimension.Guid.GetHashCode(), frameDimension.GetHashCode());
    }

    [Theory]
    [MemberData(nameof(ImageFormatGuidTestData))]
    public void Guid_ReturnsExpected(Guid expected, FrameDimension frameDimension)
    {
        // Standard dimensions expose their well-known GDI+ identifiers and constructed dimensions keep the exact GUID,
        // including the empty GUID.
        Assert.Equal(expected, frameDimension.Guid);
    }

    [Theory]
    [MemberData(nameof(FrameDimensionEqualsTestData))]
    public void Equals_Object_ReturnsExpected(FrameDimension frameDimension, object? obj, bool result)
    {
        // Equality is decided by the GUID alone between frame dimensions, and never matches other object types.
        Assert.Equal(result, frameDimension.Equals(obj));
    }

    [Fact]
    public void GetHashCode_Success()
    {
        Guid guid = Guid.NewGuid();
        Assert.Equal(guid.GetHashCode(), new FrameDimension(guid).GetHashCode());
    }

    [Theory]
    [MemberData(nameof(FrameDimensionToStringTestData))]
    public void ToString_ReturnsExpected(string expected, FrameDimension imageFormat)
    {
        // Standard instances report their names and every other instance reports its GUID in a stable format.
        Assert.Equal(expected, imageFormat.ToString());
    }
}
