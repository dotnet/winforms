// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

public class PixelFormatTests
{
    // Scenario: Every public pixel format name keeps the numeric value defined by gdipluspixelformats.h,
    // so persisted values and interop with native GDI+ stay stable.
    [Theory]
    [InlineData("Indexed", 0x00010000)]
    [InlineData("Gdi", 0x00020000)]
    [InlineData("Alpha", 0x00040000)]
    [InlineData("PAlpha", 0x00080000)]
    [InlineData("Extended", 0x00100000)]
    [InlineData("Canonical", 0x00200000)]
    [InlineData("Undefined", 0x00000000)]
    [InlineData("DontCare", 0x00000000)]
    [InlineData("Format1bppIndexed", 0x00030101)]
    [InlineData("Format4bppIndexed", 0x00030402)]
    [InlineData("Format8bppIndexed", 0x00030803)]
    [InlineData("Format16bppGrayScale", 0x00101004)]
    [InlineData("Format16bppRgb555", 0x00021005)]
    [InlineData("Format16bppRgb565", 0x00021006)]
    [InlineData("Format16bppArgb1555", 0x00061007)]
    [InlineData("Format24bppRgb", 0x00021808)]
    [InlineData("Format32bppRgb", 0x00022009)]
    [InlineData("Format32bppArgb", 0x0026200A)]
    [InlineData("Format32bppPArgb", 0x000E200B)]
    [InlineData("Format48bppRgb", 0x0010300C)]
    [InlineData("Format64bppArgb", 0x0034400D)]
    [InlineData("Format64bppPArgb", 0x001C400E)]
    [InlineData("Max", 0x0000000F)]
    public void PixelFormat_Name_HasExpectedValue(string name, int expected)
    {
        ((int)Enum.Parse<PixelFormat>(name)).Should().Be(expected);
    }

    // Scenario: The enum declares exactly the documented names, with Undefined and DontCare as the only
    // two names sharing a value (zero). It encodes flag bits but is not a [Flags] enum.
    [Fact]
    public void PixelFormat_Declaration_HasExpectedShape()
    {
        Enum.GetNames<PixelFormat>().Should().BeEquivalentTo(
        [
            "Indexed", "Gdi", "Alpha", "PAlpha", "Extended", "Canonical", "Undefined", "DontCare",
            "Format1bppIndexed", "Format4bppIndexed", "Format8bppIndexed", "Format16bppGrayScale",
            "Format16bppRgb555", "Format16bppRgb565", "Format16bppArgb1555", "Format24bppRgb",
            "Format32bppRgb", "Format32bppArgb", "Format32bppPArgb", "Format48bppRgb",
            "Format64bppArgb", "Format64bppPArgb", "Max"
        ]);

        Enum.GetValues<PixelFormat>().Distinct().Should().HaveCount(22);
        Enum.GetValues<PixelFormat>().Count(value => value == 0).Should().Be(2);
        PixelFormat.DontCare.Should().Be(PixelFormat.Undefined);

        Enum.GetUnderlyingType(typeof(PixelFormat)).Should().Be(typeof(int));
        typeof(PixelFormat).IsDefined(typeof(FlagsAttribute), inherit: false).Should().BeFalse();
    }

    // Scenario: Each concrete format is composed of a unique format index (low byte), its bits per pixel
    // (second byte) and exactly the declared flag constants (high bits).
    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed, 1, 1, PixelFormat.Indexed | PixelFormat.Gdi)]
    [InlineData(PixelFormat.Format4bppIndexed, 2, 4, PixelFormat.Indexed | PixelFormat.Gdi)]
    [InlineData(PixelFormat.Format8bppIndexed, 3, 8, PixelFormat.Indexed | PixelFormat.Gdi)]
    [InlineData(PixelFormat.Format16bppGrayScale, 4, 16, PixelFormat.Extended)]
    [InlineData(PixelFormat.Format16bppRgb555, 5, 16, PixelFormat.Gdi)]
    [InlineData(PixelFormat.Format16bppRgb565, 6, 16, PixelFormat.Gdi)]
    [InlineData(PixelFormat.Format16bppArgb1555, 7, 16, PixelFormat.Alpha | PixelFormat.Gdi)]
    [InlineData(PixelFormat.Format24bppRgb, 8, 24, PixelFormat.Gdi)]
    [InlineData(PixelFormat.Format32bppRgb, 9, 32, PixelFormat.Gdi)]
    [InlineData(PixelFormat.Format32bppArgb, 10, 32, PixelFormat.Alpha | PixelFormat.Gdi | PixelFormat.Canonical)]
    [InlineData(PixelFormat.Format32bppPArgb, 11, 32, PixelFormat.Alpha | PixelFormat.PAlpha | PixelFormat.Gdi)]
    [InlineData(PixelFormat.Format48bppRgb, 12, 48, PixelFormat.Extended)]
    [InlineData(PixelFormat.Format64bppArgb, 13, 64, PixelFormat.Alpha | PixelFormat.Canonical | PixelFormat.Extended)]
    [InlineData(PixelFormat.Format64bppPArgb, 14, 64, PixelFormat.Alpha | PixelFormat.PAlpha | PixelFormat.Extended)]
    public void PixelFormat_ConcreteFormat_ComposesIndexSizeAndFlags(PixelFormat format, int index, int bitsPerPixel, PixelFormat flags)
    {
        const PixelFormat AllFlags = PixelFormat.Indexed | PixelFormat.Gdi | PixelFormat.Alpha
            | PixelFormat.PAlpha | PixelFormat.Extended | PixelFormat.Canonical;

        format.Should().Be((PixelFormat)(index | (bitsPerPixel << 8)) | flags);
        (format & AllFlags).Should().Be(flags);
        ((int)format & 0xFF).Should().BeLessThan((int)PixelFormat.Max);
    }

    // Scenario: IsCanonicalPixelFormat reports only the Canonical bit. The premultiplied formats are not
    // canonical, and arbitrary undefined bit patterns are decoded without membership validation.
    [Theory]
    [InlineData(PixelFormat.Canonical, true)]
    [InlineData(PixelFormat.Format32bppArgb, true)]
    [InlineData(PixelFormat.Format64bppArgb, true)]
    [InlineData(PixelFormat.Format32bppPArgb, false)]
    [InlineData(PixelFormat.Format64bppPArgb, false)]
    [InlineData(PixelFormat.Undefined, false)]
    [InlineData(PixelFormat.Indexed, false)]
    [InlineData(PixelFormat.Gdi, false)]
    [InlineData(PixelFormat.Alpha, false)]
    [InlineData(PixelFormat.PAlpha, false)]
    [InlineData(PixelFormat.Extended, false)]
    [InlineData(PixelFormat.Max, false)]
    [InlineData(PixelFormat.Format1bppIndexed, false)]
    [InlineData(PixelFormat.Format4bppIndexed, false)]
    [InlineData(PixelFormat.Format8bppIndexed, false)]
    [InlineData(PixelFormat.Format16bppGrayScale, false)]
    [InlineData(PixelFormat.Format16bppRgb555, false)]
    [InlineData(PixelFormat.Format16bppRgb565, false)]
    [InlineData(PixelFormat.Format16bppArgb1555, false)]
    [InlineData(PixelFormat.Format24bppRgb, false)]
    [InlineData(PixelFormat.Format32bppRgb, false)]
    [InlineData(PixelFormat.Format48bppRgb, false)]
    [InlineData((PixelFormat)(-1), true)]
    [InlineData((PixelFormat)0x002000FF, true)]
    [InlineData((PixelFormat)~0x00200000, false)]
    public void IsCanonicalPixelFormat_ReturnsExpected(PixelFormat format, bool expected)
    {
        Image.IsCanonicalPixelFormat(format).Should().Be(expected);
    }

    // Scenario: IsExtendedPixelFormat reports only the Extended bit (16 bits per channel formats), and
    // arbitrary undefined bit patterns are decoded without membership validation.
    [Theory]
    [InlineData(PixelFormat.Extended, true)]
    [InlineData(PixelFormat.Format16bppGrayScale, true)]
    [InlineData(PixelFormat.Format48bppRgb, true)]
    [InlineData(PixelFormat.Format64bppArgb, true)]
    [InlineData(PixelFormat.Format64bppPArgb, true)]
    [InlineData(PixelFormat.Undefined, false)]
    [InlineData(PixelFormat.Indexed, false)]
    [InlineData(PixelFormat.Gdi, false)]
    [InlineData(PixelFormat.Alpha, false)]
    [InlineData(PixelFormat.PAlpha, false)]
    [InlineData(PixelFormat.Canonical, false)]
    [InlineData(PixelFormat.Max, false)]
    [InlineData(PixelFormat.Format1bppIndexed, false)]
    [InlineData(PixelFormat.Format4bppIndexed, false)]
    [InlineData(PixelFormat.Format8bppIndexed, false)]
    [InlineData(PixelFormat.Format16bppRgb555, false)]
    [InlineData(PixelFormat.Format16bppRgb565, false)]
    [InlineData(PixelFormat.Format16bppArgb1555, false)]
    [InlineData(PixelFormat.Format24bppRgb, false)]
    [InlineData(PixelFormat.Format32bppRgb, false)]
    [InlineData(PixelFormat.Format32bppArgb, false)]
    [InlineData(PixelFormat.Format32bppPArgb, false)]
    [InlineData((PixelFormat)(-1), true)]
    [InlineData((PixelFormat)0x001000FF, true)]
    [InlineData((PixelFormat)~0x00100000, false)]
    public void IsExtendedPixelFormat_ReturnsExpected(PixelFormat format, bool expected)
    {
        Image.IsExtendedPixelFormat(format).Should().Be(expected);
    }

    // Scenario: GetPixelFormatSize decodes the second byte of any value, so flag-only constants, Max and
    // undefined bit patterns return the encoded size rather than being rejected.
    [Theory]
    [InlineData(PixelFormat.Undefined, 0)]
    [InlineData(PixelFormat.Indexed, 0)]
    [InlineData(PixelFormat.Gdi, 0)]
    [InlineData(PixelFormat.Alpha, 0)]
    [InlineData(PixelFormat.PAlpha, 0)]
    [InlineData(PixelFormat.Extended, 0)]
    [InlineData(PixelFormat.Canonical, 0)]
    [InlineData(PixelFormat.Max, 0)]
    [InlineData((PixelFormat)0x00007F00, 127)]
    [InlineData((PixelFormat)(-1), 255)]
    [InlineData((PixelFormat)int.MinValue, 0)]
    public void GetPixelFormatSize_NonConcreteFormat_ReturnsEncodedSize(PixelFormat format, int expected)
    {
        Image.GetPixelFormatSize(format).Should().Be(expected);
    }

    // Scenario: IsAlphaPixelFormat reports only the Alpha bit, so PAlpha or Canonical alone are not alpha
    // formats, and undefined bit patterns are decoded without membership validation.
    [Theory]
    [InlineData(PixelFormat.Alpha, true)]
    [InlineData(PixelFormat.PAlpha, false)]
    [InlineData(PixelFormat.Canonical, false)]
    [InlineData(PixelFormat.Undefined, false)]
    [InlineData(PixelFormat.Max, false)]
    [InlineData((PixelFormat)(-1), true)]
    [InlineData((PixelFormat)~0x00040000, false)]
    public void IsAlphaPixelFormat_NonConcreteFormat_ReturnsExpected(PixelFormat format, bool expected)
    {
        Image.IsAlphaPixelFormat(format).Should().Be(expected);
    }
}
