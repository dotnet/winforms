// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the declared encoder values and their use as TIFF compression selectors.
/// </summary>
public class EncoderValueTests
{
    public static TheoryData<EncoderValue, int> DeclaredValues { get; } = new()
    {
        { EncoderValue.ColorTypeCMYK, 0 },
        { EncoderValue.ColorTypeYCCK, 1 },
        { EncoderValue.CompressionLZW, 2 },
        { EncoderValue.CompressionCCITT3, 3 },
        { EncoderValue.CompressionCCITT4, 4 },
        { EncoderValue.CompressionRle, 5 },
        { EncoderValue.CompressionNone, 6 },
        { EncoderValue.ScanMethodInterlaced, 7 },
        { EncoderValue.ScanMethodNonInterlaced, 8 },
        { EncoderValue.VersionGif87, 9 },
        { EncoderValue.VersionGif89, 10 },
        { EncoderValue.RenderProgressive, 11 },
        { EncoderValue.RenderNonProgressive, 12 },
        { EncoderValue.TransformRotate90, 13 },
        { EncoderValue.TransformRotate180, 14 },
        { EncoderValue.TransformRotate270, 15 },
        { EncoderValue.TransformFlipHorizontal, 16 },
        { EncoderValue.TransformFlipVertical, 17 },
        { EncoderValue.MultiFrame, 18 },
        { EncoderValue.LastFrame, 19 },
        { EncoderValue.Flush, 20 },
        { EncoderValue.FrameDimensionTime, 21 },
        { EncoderValue.FrameDimensionResolution, 22 },
        { EncoderValue.FrameDimensionPage, 23 }
    };

    [Theory]
    [MemberData(nameof(DeclaredValues))]
    public static void DeclaredValue_MatchesExpectedNumber(EncoderValue value, int expected)
    {
        // The numeric value for each named encoder selector is part of the public contract.
        Assert.Equal(expected, (int)value);
    }

    [Fact]
    public static void Declaration_HasNoAdditionalNamesOrFlags()
    {
        // The selectors are individual values, with no aliases or flags combinations.
        Assert.Equal(DeclaredValues.Count, Enum.GetNames<EncoderValue>().Length);
        Assert.False(typeof(EncoderValue).IsDefined(typeof(FlagsAttribute), inherit: false));
    }

    [Theory]
    [InlineData(EncoderValue.CompressionNone, 1)]
    [InlineData(EncoderValue.CompressionLZW, 5)]
    [InlineData((EncoderValue)int.MaxValue, null)]
    public static void Save_TiffCompressionSelector_UsesSelectedCompressionOrRejectsUndefinedValue(
        EncoderValue selector, int? tiffCompression)
    {
        // The TIFF encoder applies supported selectors to an RGB bitmap and rejects an undefined selector.
        const int TiffCompressionTag = 0x0103;
        ImageCodecInfo encoder = ImageCodecInfo.GetImageEncoders().Single(codec => codec.FormatID == ImageFormat.Tiff.Guid);
        using Bitmap bitmap = new(4, 4, PixelFormat.Format24bppRgb);
        using EncoderParameters parameters = new();
        parameters.Param[0] = new EncoderParameter(Encoder.Compression, (long)selector);
        using MemoryStream stream = new();

        if (tiffCompression is not int expected)
        {
            Assert.False(Enum.IsDefined(selector));
            Assert.Throws<ArgumentException>(() => bitmap.Save(stream, encoder, parameters));
            return;
        }

        bitmap.Save(stream, encoder, parameters);
        stream.Position = 0;
        using Image encoded = Image.FromStream(stream);

        Assert.Equal(ImageFormat.Tiff, encoded.RawFormat);
        PropertyItem? compression = encoded.GetPropertyItem(TiffCompressionTag);
        Assert.NotNull(compression);
        Assert.NotNull(compression.Value);
        Assert.Equal(expected, BitConverter.ToUInt16(compression.Value));
    }
}
