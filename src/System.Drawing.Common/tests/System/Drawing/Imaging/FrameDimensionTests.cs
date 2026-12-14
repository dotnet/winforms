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
        }
    }

    [Theory]
    [MemberData(nameof(ImageFormatGuidTestData))]
    public void Guid_ReturnsExpected(Guid expected, FrameDimension frameDimension)
    {
        Assert.Equal(expected, frameDimension.Guid);
    }

    [Theory]
    [MemberData(nameof(FrameDimensionEqualsTestData))]
    public void Equals_Object_ReturnsExpected(FrameDimension frameDimension, object? obj, bool result)
    {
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
        Assert.Equal(expected, imageFormat.ToString());
    }
}
