// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using Encoder = System.Drawing.Imaging.Encoder;

namespace System.Drawing.Tests;

public class ImagePixelFormatAndEncoderParameterTests
{
    // The pixel depth lives in bits 8-15 of the format value. Individual flag values and the
    // Max sentinel carry no depth, and bits outside that byte (including the sign bit) are ignored.
    [Theory]
    [InlineData(PixelFormat.Indexed, 0)]
    [InlineData(PixelFormat.Gdi, 0)]
    [InlineData(PixelFormat.Alpha, 0)]
    [InlineData(PixelFormat.PAlpha, 0)]
    [InlineData(PixelFormat.Extended, 0)]
    [InlineData(PixelFormat.Canonical, 0)]
    [InlineData(PixelFormat.Max, 0)]
    [InlineData((PixelFormat)0x0000_FF00, 255)]
    [InlineData((PixelFormat)0x7F00_2000, 32)]
    [InlineData((PixelFormat)(-1), 255)]
    public void GetPixelFormatSize_FlagsAndRawValues_ReturnsDepthByte(PixelFormat format, int expectedSize)
    {
        Image.GetPixelFormatSize(format).Should().Be(expectedSize);
    }

    // Only the Alpha flag marks a format as having alpha. PAlpha on its own (without Alpha) and the
    // other flags do not; the standard premultiplied formats report alpha because they also set Alpha.
    [Theory]
    [InlineData(PixelFormat.Alpha, true)]
    [InlineData(PixelFormat.Alpha | PixelFormat.PAlpha, true)]
    [InlineData(PixelFormat.PAlpha, false)]
    [InlineData(PixelFormat.Indexed, false)]
    [InlineData(PixelFormat.Gdi, false)]
    [InlineData(PixelFormat.Extended, false)]
    [InlineData(PixelFormat.Canonical, false)]
    [InlineData(PixelFormat.Max, false)]
    public void IsAlphaPixelFormat_Flags_ReturnsExpected(PixelFormat format, bool expected)
    {
        Image.IsAlphaPixelFormat(format).Should().Be(expected);
    }

    // Extended formats are the 16 bits-per-channel family plus 16bpp grayscale; every GDI-compatible
    // format and every non-Extended flag reports false.
    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed, false)]
    [InlineData(PixelFormat.Format4bppIndexed, false)]
    [InlineData(PixelFormat.Format8bppIndexed, false)]
    [InlineData(PixelFormat.Format16bppGrayScale, true)]
    [InlineData(PixelFormat.Format16bppRgb555, false)]
    [InlineData(PixelFormat.Format16bppRgb565, false)]
    [InlineData(PixelFormat.Format16bppArgb1555, false)]
    [InlineData(PixelFormat.Format24bppRgb, false)]
    [InlineData(PixelFormat.Format32bppRgb, false)]
    [InlineData(PixelFormat.Format32bppArgb, false)]
    [InlineData(PixelFormat.Format32bppPArgb, false)]
    [InlineData(PixelFormat.Format48bppRgb, true)]
    [InlineData(PixelFormat.Format64bppArgb, true)]
    [InlineData(PixelFormat.Format64bppPArgb, true)]
    [InlineData(PixelFormat.Extended, true)]
    [InlineData(PixelFormat.Indexed, false)]
    [InlineData(PixelFormat.Gdi, false)]
    [InlineData(PixelFormat.Alpha, false)]
    [InlineData(PixelFormat.PAlpha, false)]
    [InlineData(PixelFormat.Canonical, false)]
    [InlineData(PixelFormat.Max, false)]
    public void IsExtendedPixelFormat_ReturnsExpected(PixelFormat format, bool expected)
    {
        Image.IsExtendedPixelFormat(format).Should().Be(expected);
    }

    // Only the non-premultiplied ARGB formats carry the Canonical flag. The premultiplied
    // PArgb formats are not canonical even though they share depth and alpha with them.
    [Theory]
    [InlineData(PixelFormat.Format1bppIndexed, false)]
    [InlineData(PixelFormat.Format4bppIndexed, false)]
    [InlineData(PixelFormat.Format8bppIndexed, false)]
    [InlineData(PixelFormat.Format16bppGrayScale, false)]
    [InlineData(PixelFormat.Format16bppRgb555, false)]
    [InlineData(PixelFormat.Format16bppRgb565, false)]
    [InlineData(PixelFormat.Format16bppArgb1555, false)]
    [InlineData(PixelFormat.Format24bppRgb, false)]
    [InlineData(PixelFormat.Format32bppRgb, false)]
    [InlineData(PixelFormat.Format32bppArgb, true)]
    [InlineData(PixelFormat.Format32bppPArgb, false)]
    [InlineData(PixelFormat.Format48bppRgb, false)]
    [InlineData(PixelFormat.Format64bppArgb, true)]
    [InlineData(PixelFormat.Format64bppPArgb, false)]
    [InlineData(PixelFormat.Canonical, true)]
    [InlineData(PixelFormat.Indexed, false)]
    [InlineData(PixelFormat.Gdi, false)]
    [InlineData(PixelFormat.Alpha, false)]
    [InlineData(PixelFormat.PAlpha, false)]
    [InlineData(PixelFormat.Extended, false)]
    [InlineData(PixelFormat.Max, false)]
    public void IsCanonicalPixelFormat_ReturnsExpected(PixelFormat format, bool expected)
    {
        Image.IsCanonicalPixelFormat(format).Should().Be(expected);
    }

    // Undefined and DontCare are the same zero value, so every helper reports no depth and no flags for both.
    [Fact]
    public void PixelFormatHelpers_UndefinedAndDontCare_ReportNoDepthOrFlags()
    {
        PixelFormat.DontCare.Should().Be(PixelFormat.Undefined);

        foreach (PixelFormat format in (PixelFormat[])[PixelFormat.Undefined, PixelFormat.DontCare])
        {
            Image.GetPixelFormatSize(format).Should().Be(0);
            Image.IsAlphaPixelFormat(format).Should().BeFalse();
            Image.IsExtendedPixelFormat(format).Should().BeFalse();
            Image.IsCanonicalPixelFormat(format).Should().BeFalse();
        }
    }

    public static TheoryData<string, (Guid Encoder, EncoderParameterValueType Type, int NumberOfValues)[]> EncoderParameterList_TestData => new()
    {
        {
            "image/jpeg",
            [
                (Encoder.Transformation.Guid, EncoderParameterValueType.ValueTypeLong, 5),
                (Encoder.Quality.Guid, EncoderParameterValueType.ValueTypeLongRange, 1),
                (Encoder.LuminanceTable.Guid, EncoderParameterValueType.ValueTypeShort, 0),
                (Encoder.ChrominanceTable.Guid, EncoderParameterValueType.ValueTypeShort, 0),
                (Encoder.ImageItems.Guid, EncoderParameterValueType.ValueTypePointer, 0)
            ]
        },
        {
            "image/gif",
            [
                (Encoder.ImageItems.Guid, EncoderParameterValueType.ValueTypePointer, 0),
                (Encoder.SaveFlag.Guid, EncoderParameterValueType.ValueTypeLong, 1)
            ]
        },
        {
            "image/tiff",
            [
                (Encoder.Compression.Guid, EncoderParameterValueType.ValueTypeLong, 5),
                (Encoder.ColorDepth.Guid, EncoderParameterValueType.ValueTypeLong, 5),
                (Encoder.SaveFlag.Guid, EncoderParameterValueType.ValueTypeLong, 1),
                (Encoder.SaveAsCmyk.Guid, EncoderParameterValueType.ValueTypeLong, 1)
            ]
        },
        {
            "image/png",
            [
                (Encoder.ImageItems.Guid, EncoderParameterValueType.ValueTypePointer, 0)
            ]
        }
    };

    // Each built-in encoder advertises its own parameter set (identity, value type and value count).
    // The list depends only on the selected codec, not on the source image's pixel format or image type.
    [Theory]
    [MemberData(nameof(EncoderParameterList_TestData))]
    public void GetEncoderParameterList_BuiltInEncoder_DescribesCodecParametersForAnyImage(
        string mimeType,
        (Guid Encoder, EncoderParameterValueType Type, int NumberOfValues)[] expected)
    {
        Guid clsid = GetEncoderClsid(mimeType);

        using Bitmap argb = new(2, 2, PixelFormat.Format32bppArgb);
        using Bitmap indexed = new(2, 2, PixelFormat.Format1bppIndexed);
        using Bitmap rgb = new(2, 2, PixelFormat.Format24bppRgb);
        using Metafile metafile = new(Helpers.GetTestBitmapPath("telescope_01.wmf"));

        foreach (Image image in (Image[])[argb, indexed, rgb, metafile])
        {
            using EncoderParameters parameters = image.GetEncoderParameterList(clsid);

            parameters.Should().NotBeNull();
            parameters.Param.Select(p => (p.Encoder.Guid, p.ValueType, p.NumberOfValues))
                .Should().Equal(expected);
            parameters.Param.Should().AllSatisfy(p => p.Type.Should().Be(p.ValueType));
        }
    }

    // The BMP encoder has no configurable parameters; GDI+ reports that as not implemented.
    [Fact]
    public void GetEncoderParameterList_BmpEncoder_ThrowsNotImplementedException()
    {
        using Bitmap bitmap = new(1, 1);
        Guid clsid = GetEncoderClsid("image/bmp");

        Action action = () => bitmap.GetEncoderParameterList(clsid);

        action.Should().Throw<NotImplementedException>();
    }

    // Only installed encoder CLSIDs are accepted. An empty GUID, a random GUID, and an
    // ImageFormat GUID (which identifies a file format, not an encoder) are reported as not found.
    [Theory]
    [MemberData(nameof(UnknownEncoder_TestData))]
    public void GetEncoderParameterList_UnknownEncoder_ThrowsFileNotFoundException(Guid encoder)
    {
        using Bitmap bitmap = new(1, 1);

        Action action = () => bitmap.GetEncoderParameterList(encoder);

        action.Should().Throw<FileNotFoundException>();
    }

    public static TheoryData<Guid> UnknownEncoder_TestData => new()
    {
        Guid.Empty,
        new Guid("6cab1bc3-16e7-4994-810f-9f7d3bb3c3ab"),
        ImageFormat.Png.Guid
    };

    // Querying a disposed image fails instead of touching the released native image.
    [Fact]
    public void GetEncoderParameterList_DisposedImage_ThrowsArgumentException()
    {
        Guid clsid = GetEncoderClsid("image/jpeg");
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        Action action = () => bitmap.GetEncoderParameterList(clsid);

        action.Should().Throw<ArgumentException>();
    }

    // Each call returns a new, caller-owned list with its own native value buffers. Disposing one list
    // frees its parameters' buffers, disposing those parameters again is safe, and a list returned by
    // another call keeps its buffers.
    [Fact]
    public unsafe void GetEncoderParameterList_ReturnedLists_AreIndependentlyDisposable()
    {
        using Bitmap bitmap = new(1, 1);
        Guid clsid = GetEncoderClsid("image/tiff");

        EncoderParameters first = bitmap.GetEncoderParameterList(clsid);
        using EncoderParameters second = bitmap.GetEncoderParameterList(clsid);

        first.Should().NotBeSameAs(second);
        EncoderParameter[] firstParameters = first.Param;
        firstParameters.Should().HaveSameCount(second.Param);
        for (int i = 0; i < firstParameters.Length; i++)
        {
            firstParameters[i].Should().NotBeSameAs(second.Param[i]);
            ((nint)firstParameters[i].ToNative().Value).Should().NotBe(0);
            ((nint)firstParameters[i].ToNative().Value).Should().NotBe((nint)second.Param[i].ToNative().Value);
        }

        nint[] secondValues = [.. second.Param.Select(p => (nint)p.ToNative().Value)];

        first.Dispose();
        first.Param.Should().BeNull();
        firstParameters.Should().AllSatisfy(p => ((nint)p.ToNative().Value).Should().Be(0));
        foreach (EncoderParameter parameter in firstParameters)
        {
            parameter.Dispose();
        }

        second.Param.Select(p => (nint)p.ToNative().Value).Should().Equal(secondValues);

        second.Param.Select(p => (p.Encoder.Guid, p.ValueType, p.NumberOfValues)).Should().Equal(
            (Encoder.Compression.Guid, EncoderParameterValueType.ValueTypeLong, 5),
            (Encoder.ColorDepth.Guid, EncoderParameterValueType.ValueTypeLong, 5),
            (Encoder.SaveFlag.Guid, EncoderParameterValueType.ValueTypeLong, 1),
            (Encoder.SaveAsCmyk.Guid, EncoderParameterValueType.ValueTypeLong, 1));
    }

    private static Guid GetEncoderClsid(string mimeType) =>
        ImageCodecInfo.GetImageEncoders().Single(c => c.MimeType == mimeType).Clsid;
}
