// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers.Binary;
using System.Text;

namespace System.Drawing.Imaging.Tests;

public class ImageFormatTests
{
    private static ImageFormat BmpImageFormat { get; } = new(new Guid("b96b3cab-0728-11d3-9d7b-0000f81ef32e"));
    private static ImageFormat EmfImageFormat { get; } = new(new Guid("b96b3cac-0728-11d3-9d7b-0000f81ef32e"));
    private static ImageFormat ExifImageFormat { get; } = new(new Guid("b96b3cb2-0728-11d3-9d7b-0000f81ef32e"));
    private static ImageFormat GifImageFormat { get; } = new(new Guid("b96b3cb0-0728-11d3-9d7b-0000f81ef32e"));
    private static ImageFormat TiffImageFormat { get; } = new(new Guid("b96b3cb1-0728-11d3-9d7b-0000f81ef32e"));
    private static ImageFormat PngImageFormat { get; } = new(new Guid("b96b3caf-0728-11d3-9d7b-0000f81ef32e"));
    private static ImageFormat MemoryBmpImageFormat { get; } = new(new Guid("b96b3caa-0728-11d3-9d7b-0000f81ef32e"));
    private static ImageFormat IconImageFormat { get; } = new(new Guid("b96b3cb5-0728-11d3-9d7b-0000f81ef32e"));
    private static ImageFormat JpegImageFormat { get; } = new(new Guid("b96b3cae-0728-11d3-9d7b-0000f81ef32e"));
    private static ImageFormat WmfImageFormat { get; } = new(new Guid("b96b3cad-0728-11d3-9d7b-0000f81ef32e"));
    private static ImageFormat HeifImageFormat { get; } = new(new Guid("{b96b3cb6-0728-11d3-9d7b-0000f81ef32e}"));
    private static ImageFormat WebpImageFormat { get; } = new(new Guid("{b96b3cb7-0728-11d3-9d7b-0000f81ef32e}"));
    private static ImageFormat CustomImageFormat { get; } = new(new Guid("48749428-316f-496a-ab30-c819a92b3137"));

    public static IEnumerable<TheoryDataRow<Guid, ImageFormat>> ImageFormatGuidTestData
    {
        get
        {
            yield return new(BmpImageFormat.Guid, ImageFormat.Bmp);
            yield return new(EmfImageFormat.Guid, ImageFormat.Emf);
            yield return new(ExifImageFormat.Guid, ImageFormat.Exif);
            yield return new(GifImageFormat.Guid, ImageFormat.Gif);
            yield return new(TiffImageFormat.Guid, ImageFormat.Tiff);
            yield return new(PngImageFormat.Guid, ImageFormat.Png);
            yield return new(MemoryBmpImageFormat.Guid, ImageFormat.MemoryBmp);
            yield return new(IconImageFormat.Guid, ImageFormat.Icon);
            yield return new(JpegImageFormat.Guid, ImageFormat.Jpeg);
            yield return new(WmfImageFormat.Guid, ImageFormat.Wmf);
#if NET
#pragma warning disable CA1416 // Validate platform compatibility
            yield return new(HeifImageFormat.Guid, ImageFormat.Heif);
            yield return new(WebpImageFormat.Guid, ImageFormat.Webp);
#pragma warning restore CA1416
#endif
            yield return new(new Guid("48749428-316f-496a-ab30-c819a92b3137"), CustomImageFormat);
        }
    }

    public static IEnumerable<TheoryDataRow<string, ImageFormat>> ImageFormatToStringTestData
    {
        get
        {
            yield return new("Bmp", ImageFormat.Bmp);
            yield return new("Emf", ImageFormat.Emf);
            yield return new("Exif", ImageFormat.Exif);
            yield return new("Gif", ImageFormat.Gif);
            yield return new("Tiff", ImageFormat.Tiff);
            yield return new("Png", ImageFormat.Png);
            yield return new("MemoryBMP", ImageFormat.MemoryBmp);
            yield return new("Icon", ImageFormat.Icon);
            yield return new("Jpeg", ImageFormat.Jpeg);
            yield return new("Wmf", ImageFormat.Wmf);
#if NET
#pragma warning disable CA1416 // Validate platform compatibility
            yield return new("Heif", ImageFormat.Heif);
            yield return new("Webp", ImageFormat.Webp);
#pragma warning restore CA1416
#endif
            yield return new("[ImageFormat: 48749428-316f-496a-ab30-c819a92b3137]", CustomImageFormat);

            // An empty GUID and the GDI+ "undefined" format GUID have no well-known name, and the GUID text is
            // always written in lowercase "D" format regardless of how it was originally parsed.
            yield return new("[ImageFormat: 00000000-0000-0000-0000-000000000000]", new ImageFormat(Guid.Empty));
            yield return new("[ImageFormat: b96b3ca9-0728-11d3-9d7b-0000f81ef32e]", new ImageFormat(new Guid("{B96B3CA9-0728-11D3-9D7B-0000F81EF32E}")));
        }
    }

    public static IEnumerable<TheoryDataRow<ImageFormat>> StandardImageFormats
    {
        get
        {
            yield return new(ImageFormat.MemoryBmp);
            yield return new(ImageFormat.Bmp);
            yield return new(ImageFormat.Emf);
            yield return new(ImageFormat.Wmf);
            yield return new(ImageFormat.Gif);
            yield return new(ImageFormat.Jpeg);
            yield return new(ImageFormat.Png);
            yield return new(ImageFormat.Tiff);
            yield return new(ImageFormat.Exif);
            yield return new(ImageFormat.Icon);
#if NET
#pragma warning disable CA1416 // Validate platform compatibility
            yield return new(ImageFormat.Heif);
            yield return new(ImageFormat.Webp);
#pragma warning restore CA1416
#endif
        }
    }

    public static IEnumerable<TheoryDataRow<string, string>> ImageFromFileToStringTestData
    {
        get
        {
            yield return new(Path.Join("bitmaps", "nature24bits.gif"), "Gif");
            yield return new(Path.Join("bitmaps", "nature24bits.jpg"), "Jpeg");
            yield return new(Path.Join("bitmaps", "VisualPng.ico"), "Icon");
            yield return new(Path.Join("bitmaps", "almogaver32bits.tif"), "Tiff");
            yield return new(Path.Join("bitmaps", "16x16_nonindexed_24bit.png"), "Png");
            yield return new(Path.Join("bitmaps", "bitmap_173x183_indexed_8bit.bmp"), "Bmp");
        }
    }

    public static IEnumerable<TheoryDataRow<ImageFormat, object?, bool>> ImageFormatEqualsTestData
    {
        get
        {
            yield return new(new ImageFormat(new Guid("48749428-316f-496a-ab30-c819a92b3137")), new ImageFormat(new Guid("48749428-316f-496a-ab30-c819a92b3137")), true);
            yield return new(new ImageFormat(new Guid("48749428-316f-496a-ab30-c819a92b3137")), new ImageFormat(new Guid("b96b3cad-0728-11d3-9d7b-0000f81ef32e")), false);
            yield return new(new ImageFormat(new Guid("48749428-316f-496a-ab30-c819a92b3137")), null, false);
            yield return new(new ImageFormat(new Guid("48749428-316f-496a-ab30-c819a92b3137")), new(), false);

            // Equality is decided by GUID alone: two empty-GUID formats are equal, an unknown GUID never equals a
            // standard format, a raw Guid with the same value is not an ImageFormat, and GUIDs that differ only in
            // their last byte are unequal.
            yield return new(new ImageFormat(Guid.Empty), new ImageFormat(Guid.Empty), true);
            yield return new(new ImageFormat(Guid.Empty), ImageFormat.MemoryBmp, false);
            yield return new(CustomImageFormat, ImageFormat.Png, false);
            yield return new(ImageFormat.Png, ImageFormat.Png.Guid, false);
            yield return new(new ImageFormat(new Guid("48749428-316f-496a-ab30-c819a92b3137")), new ImageFormat(new Guid("48749428-316f-496a-ab30-c819a92b3138")), false);
        }
    }

    [Theory]
    [MemberData(nameof(ImageFormatGuidTestData))]
    public void Guid_ReturnsExpected(Guid expectedGuid, ImageFormat imageFormat)
    {
        Assert.Equal(expectedGuid, imageFormat.Guid);
    }

    [Theory]
    [MemberData(nameof(ImageFormatToStringTestData))]
    public void ToString_ReturnsExpected(string expected, ImageFormat imageFormat)
    {
        Assert.Equal(expected, imageFormat.ToString());
    }

    [Theory]
    [MemberData(nameof(ImageFromFileToStringTestData))]
    public void Image_RawFormat_ToString(string path, string expected)
    {
        // A decoded file reports its container format by name; the image is disposed so the file is not left locked.
        using Image img = Image.FromFile(path);
        Assert.Equal(expected, img.RawFormat.ToString());
    }

    [Theory]
    [MemberData(nameof(ImageFormatEqualsTestData))]
    public void Equals_Object_ReturnsExpected(ImageFormat imageFormat, object? obj, bool result)
    {
        Assert.Equal(result, imageFormat.Equals(obj));
    }

    [Fact]
    public void GetHashCode_Success()
    {
        Guid guid = Guid.NewGuid();
        Assert.Equal(guid.GetHashCode(), new ImageFormat(guid).GetHashCode());
    }

    [Theory]
    [MemberData(nameof(StandardImageFormats))]
    public void Ctor_StandardGuid_IsInterchangeableWithStaticFormat(ImageFormat standard)
    {
        // A format constructed from a well-known GUID is a distinct instance, but it is equal to the static format in
        // both directions, hashes identically and gets the same well-known name.
        ImageFormat constructed = new(standard.Guid);

        Assert.NotSame(standard, constructed);
        Assert.True(constructed.Equals(standard));
        Assert.True(standard.Equals(constructed));
        Assert.Equal(standard.GetHashCode(), constructed.GetHashCode());
        Assert.Equal(standard.ToString(), constructed.ToString());
        Assert.DoesNotContain("[ImageFormat:", constructed.ToString());
    }

    [Fact]
    public void StaticFormats_AreCachedAndHaveDistinctGuids()
    {
        // Each static property returns the same cached instance every time, and no two standard formats share a GUID
        // or a name, so they are all mutually unequal.
        Assert.Same(ImageFormat.Png, ImageFormat.Png);
        Assert.Same(ImageFormat.MemoryBmp, ImageFormat.MemoryBmp);
#if NET
#pragma warning disable CA1416 // Validate platform compatibility
        Assert.Same(ImageFormat.Heif, ImageFormat.Heif);
        Assert.Same(ImageFormat.Webp, ImageFormat.Webp);
#pragma warning restore CA1416
#endif

        ImageFormat[] formats = [.. StandardImageFormats.Select(row => row.Data)];
        Assert.Equal(formats.Length, formats.Select(f => f.Guid).Distinct().Count());
        Assert.Equal(formats.Length, formats.Select(f => f.ToString()).Distinct().Count());
        for (int i = 0; i < formats.Length; i++)
        {
            Assert.True(formats[i].Equals(formats[i]));
            for (int j = i + 1; j < formats.Length; j++)
            {
                Assert.False(formats[i].Equals(formats[j]));
            }
        }
    }

    [Theory]
    [MemberData(nameof(StandardImageFormats))]
    public void Encoder_MatchesInstalledEncoderForFormat(ImageFormat format)
    {
        // A format identifier only maps to an encoder when GDI+ reports one for that GUID; otherwise it is empty.
        Guid expected = ImageCodecInfo.GetImageEncoders().SingleOrDefault(codec => codec.FormatID == format.Guid)?.Clsid
            ?? Guid.Empty;

        Assert.Equal(expected, format.Encoder);
        Assert.Equal(expected, new ImageFormat(format.Guid).Encoder);
    }

    [Fact]
    public void Encoder_UnknownGuid_IsEmpty()
    {
        // An arbitrary GUID never resolves to an encoder.
        Assert.Equal(Guid.Empty, CustomImageFormat.Encoder);
        Assert.Equal(Guid.Empty, new ImageFormat(Guid.Empty).Encoder);
    }

#if NET
    public static IEnumerable<TheoryDataRow<string>> ModernImageFormatNames
    {
        get
        {
            yield return new("Heif");
            yield return new("Webp");
        }
    }

    [Theory]
    [MemberData(nameof(ModernImageFormatNames))]
    public void Save_ModernFormatToStream_RequiresInstalledEncoder(string formatName)
    {
        // Having a HEIF or WebP identifier does not mean the format can be written. Saving to a stream only succeeds
        // when GDI+ reports an encoder for that GUID; otherwise it is rejected before anything is written.
#pragma warning disable CA1416 // Validate platform compatibility
        ImageFormat format = formatName == "Heif" ? ImageFormat.Heif : ImageFormat.Webp;
#pragma warning restore CA1416
        bool hasEncoder = ImageCodecInfo.GetImageEncoders().Any(codec => codec.FormatID == format.Guid);

        using Bitmap bitmap = new(4, 4);
        using MemoryStream stream = new();

        if (hasEncoder)
        {
            bitmap.Save(stream, format);
            byte[] bytes = stream.ToArray();
            Assert.True(bytes.Length >= 12);
            if (formatName == "Heif")
            {
                // HEIF files start with an ISO base media "ftyp" box whose major or compatible brands include a
                // HEIF brand (structural, HEVC image/sequence/multi-layer, or AV1-based AVIF brands); other ISO
                // media files such as MP4 use different brands.
                Assert.Equal("ftyp"u8.ToArray(), bytes[4..8]);
                int boxSize = BinaryPrimitives.ReadInt32BigEndian(bytes);
                Assert.InRange(boxSize, 16, bytes.Length);
                List<string> brands = [Encoding.ASCII.GetString(bytes, 8, 4)];
                for (int offset = 16; offset + 4 <= boxSize; offset += 4)
                {
                    brands.Add(Encoding.ASCII.GetString(bytes, offset, 4));
                }

                Assert.Contains(brands, brand => brand is "mif1" or "mif2" or "mif3" or "msf1"
                    or "heic" or "heix" or "heim" or "heis"
                    or "hevc" or "hevx" or "hevm" or "hevs"
                    or "avif" or "avis");
            }
            else
            {
                Assert.Equal("RIFF"u8.ToArray(), bytes[0..4]);
                Assert.Equal("WEBP"u8.ToArray(), bytes[8..12]);
            }
        }
        else
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => bitmap.Save(stream, format));
            Assert.Equal("encoder", exception.ParamName);
            Assert.Equal(0, stream.Length);
        }
    }
#endif
}
