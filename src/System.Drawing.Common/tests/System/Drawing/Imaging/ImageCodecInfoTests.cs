// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// Authors:
//  Jordi Mas i Hernandez (jordi@ximian.com)
//  Sebastien Pouliot  <sebastien@ximian.com>
//
// (C) 2004 Ximian, Inc. http://www.ximian.com
// Copyright (C) 2004-2007 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//
namespace System.Drawing.Imaging.Tests;

public class ImageCodecInfoTests
{
    private const string GIF_CSID = "557cf402-1a04-11d3-9a73-0000f81ef32e";
    private const string EMF_CSID = "557cf403-1a04-11d3-9a73-0000f81ef32e";
    private const string BMP_DIB_RLE_CSID = "557cf400-1a04-11d3-9a73-0000f81ef32e";
    private const string JPG_JPEG_JPE_JFIF_CSID = "557cf401-1a04-11d3-9a73-0000f81ef32e";
    private const string PNG_CSID = "557cf406-1a04-11d3-9a73-0000f81ef32e";
    private const string ICO_CSID = "557cf407-1a04-11d3-9a73-0000f81ef32e";
    private const string WMF_CSID = "557cf404-1a04-11d3-9a73-0000f81ef32e";
    private const string TIF_CSID = "557cf405-1a04-11d3-9a73-0000f81ef32e";

    private readonly Dictionary<Guid, ImageCodecInfo> _decoders;
    private readonly Dictionary<Guid, ImageCodecInfo> _encoders;

    public ImageCodecInfoTests()
    {
        _decoders = [];
        _encoders = [];

        foreach (ImageCodecInfo decoder in ImageCodecInfo.GetImageDecoders())
            _decoders[decoder.Clsid] = decoder;

        foreach (ImageCodecInfo encoder in ImageCodecInfo.GetImageEncoders())
            _encoders[encoder.Clsid] = encoder;
    }

    private ImageCodecInfo GetEncoder(string clsid)
    {
        _encoders.TryGetValue(new Guid(clsid), out ImageCodecInfo encoder);
        return encoder;
    }

    private ImageCodecInfo GetDecoder(string clsid)
    {
        _decoders.TryGetValue(new Guid(clsid), out ImageCodecInfo decoder);
        return decoder;
    }

    private void CheckDecoderAndEncoder(string clsid, ImageFormat format, string CodecName, string? DllName,
        string FilenameExtension, ImageCodecFlags Flags, string FormatDescription,
        string MimeType, int signatureLength, string mask, string pattern, string? pattern2)
    {
        ImageCodecInfo encoder = GetEncoder(clsid);
        ImageCodecInfo decoder = GetDecoder(clsid);

        // Every built-in codec decodes, so a missing decoder is a failure rather than a skipped check.
        Assert.NotNull(decoder);
        CheckImageCodecInfo(clsid, format, CodecName, DllName, FilenameExtension, Flags, FormatDescription, MimeType, signatureLength, mask, pattern, pattern2, decoder);

        // The encoder list must contain the codec exactly when its flags advertise encoding.
        if (Flags.HasFlag(ImageCodecFlags.Encoder))
        {
            Assert.NotNull(encoder);
            CheckImageCodecInfo(clsid, format, CodecName, DllName, FilenameExtension, Flags, FormatDescription, MimeType, signatureLength, mask, pattern, pattern2, encoder);
        }
        else
        {
            Assert.Null(encoder);
        }
    }

    private static void CheckImageCodecInfo(string clsid, ImageFormat format, string CodecName, string DllName, string FilenameExtension, ImageCodecFlags Flags, string FormatDescription, string MimeType, int signatureLength, string mask, string pattern, string pattern2, ImageCodecInfo codecInfo)
    {
        Assert.Equal(new Guid(clsid), codecInfo.Clsid);
        Assert.Equal(format.Guid, codecInfo.FormatID);
        Assert.Equal(CodecName, codecInfo.CodecName);
        Assert.Equal(DllName, codecInfo.DllName);
        Assert.Equal(FilenameExtension, codecInfo.FilenameExtension);
        Assert.Equal(Flags, codecInfo.Flags);
        Assert.Equal(FormatDescription, codecInfo.FormatDescription);
        Assert.Equal(MimeType, codecInfo.MimeType);
        Assert.Equal(1, codecInfo.Version);
        Assert.Equal(signatureLength, codecInfo.SignatureMasks.Length);
        Assert.Equal(signatureLength, codecInfo.SignaturePatterns.Length);

        string?[] expectedPatterns = [pattern, pattern2];
        for (int i = 0; i < signatureLength; i++)
        {
            Assert.Equal(mask, BitConverter.ToString(codecInfo.SignatureMasks[i]));
            Assert.Equal(expectedPatterns[i], BitConverter.ToString(codecInfo.SignaturePatterns[i]));
        }
    }

    public static IEnumerable<TheoryDataRow<string, ImageFormat, string, string?, string, ImageCodecFlags, string, string, int, string, string, string?>> CodecInfoTestData
    {
        get
        {
            yield return new(
                WMF_CSID, ImageFormat.Wmf,
                "Built-in WMF Codec", null, "*.WMF",
                ImageCodecFlags.Builtin | ImageCodecFlags.Decoder | ImageCodecFlags.SupportBitmap,
                "WMF", "image/x-wmf", 1, "FF-FF-FF-FF", "D7-CD-C6-9A", null
            );

            yield return new(
                EMF_CSID, ImageFormat.Emf,
                "Built-in EMF Codec", null, "*.EMF",
                ImageCodecFlags.Builtin | ImageCodecFlags.Decoder | ImageCodecFlags.SupportBitmap,
                "EMF", "image/x-emf", 1, "00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-FF-FF-FF-FF",
                "00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-20-45-4D-46", null
            );

            yield return new(
                ICO_CSID, ImageFormat.Icon,
                "Built-in ICO Codec", null, "*.ICO",
                ImageCodecFlags.Builtin | ImageCodecFlags.Decoder | ImageCodecFlags.SupportBitmap,
                "ICO", "image/x-icon", 1, "FF-FF-FF-FF", "00-00-01-00", null
            );

            yield return new(
                TIF_CSID, ImageFormat.Tiff,
                "Built-in TIFF Codec", null, "*.TIF;*.TIFF",
                ImageCodecFlags.Builtin | ImageCodecFlags.Encoder | ImageCodecFlags.Decoder | ImageCodecFlags.SupportBitmap,
                "TIFF", "image/tiff", 2, "FF-FF", "49-49", "4D-4D"
            );

            yield return new(
                PNG_CSID, ImageFormat.Png,
                "Built-in PNG Codec", null, "*.PNG",
                ImageCodecFlags.Builtin | ImageCodecFlags.Encoder | ImageCodecFlags.Decoder | ImageCodecFlags.SupportBitmap,
                "PNG", "image/png", 1, "FF-FF-FF-FF-FF-FF-FF-FF", "89-50-4E-47-0D-0A-1A-0A", null
            );

            yield return new(
                JPG_JPEG_JPE_JFIF_CSID, ImageFormat.Jpeg,
                "Built-in JPEG Codec", null, "*.JPG;*.JPEG;*.JPE;*.JFIF",
                ImageCodecFlags.Builtin | ImageCodecFlags.Encoder | ImageCodecFlags.Decoder | ImageCodecFlags.SupportBitmap,
                "JPEG", "image/jpeg", 1, "FF-FF", "FF-D8", null
            );

            yield return new(
                GIF_CSID, ImageFormat.Gif,
                "Built-in GIF Codec", null, "*.GIF",
                ImageCodecFlags.Builtin | ImageCodecFlags.Encoder | ImageCodecFlags.Decoder | ImageCodecFlags.SupportBitmap,
                "GIF", "image/gif", 2, "FF-FF-FF-FF-FF-FF", "47-49-46-38-39-61", "47-49-46-38-37-61"
            );

            yield return new(
                BMP_DIB_RLE_CSID, ImageFormat.Bmp,
                "Built-in BMP Codec", null, "*.BMP;*.DIB;*.RLE",
                ImageCodecFlags.Builtin | ImageCodecFlags.Encoder | ImageCodecFlags.Decoder | ImageCodecFlags.SupportBitmap,
                "BMP", "image/bmp", 1, "FF-FF", "42-4D", null
            );
        }
    }

    [Theory]
    [InlineData(GIF_CSID)]
    [InlineData(EMF_CSID)]
    [InlineData(BMP_DIB_RLE_CSID)]
    [InlineData(JPG_JPEG_JPE_JFIF_CSID)]
    [InlineData(PNG_CSID)]
    [InlineData(ICO_CSID)]
    [InlineData(WMF_CSID)]
    [InlineData(TIF_CSID)]
    public void GetDecoder_Success(string csid)
    {
        Assert.NotNull(GetDecoder(csid));
    }

    [Theory]
    [InlineData(GIF_CSID)]
    [InlineData(BMP_DIB_RLE_CSID)]
    [InlineData(JPG_JPEG_JPE_JFIF_CSID)]
    [InlineData(PNG_CSID)]
    [InlineData(TIF_CSID)]
    public void GetEncoder_Success(string csid)
    {
        Assert.NotNull(GetEncoder(csid));
    }

    // GDI+ always provides five built-in encoders; optional codecs added by Windows are not counted.
    [Fact]
    public void CountEncoders_ReturnsExpected()
    {
        Assert.Equal(5, _encoders.Values.Count(c => c.Flags.HasFlag(ImageCodecFlags.Builtin)));
    }

    // GDI+ always provides eight built-in decoders; optional codecs added by Windows are not counted.
    [Fact]
    public void CountDecoders_ReturnsExpected()
    {
        Assert.Equal(8, _decoders.Values.Count(c => c.Flags.HasFlag(ImageCodecFlags.Builtin)));
    }

    [Theory]
    [MemberData(nameof(CodecInfoTestData))]
    public void CheckDecoderAndEncoder_ReturnsExpected(string clsid, ImageFormat format, string codecName, string? dllName,
        string fileNameExtension, ImageCodecFlags flags, string formatDescription,
        string mimeType, int signatureLength, string mask, string pattern, string? pattern2)
    {
        CheckDecoderAndEncoder(clsid, format, codecName, dllName, fileNameExtension, flags, formatDescription, mimeType, signatureLength, mask, pattern, pattern2);
    }

    [Theory]
    [InlineData(WMF_CSID)]
    [InlineData(EMF_CSID)]
    [InlineData(ICO_CSID)]
    public void GetEncoder_NoSuchEncoding_ReturnsNull(string clsid)
    {
        Assert.Null(GetEncoder(clsid));
    }

    // Every codec GDI+ enumerates, including optional codecs that a given Windows installation may add,
    // must advertise the role it was listed for, have a unique non-empty CLSID and format ID, and pair
    // each signature pattern with a mask of the same length.
    [Fact]
    public void GetImageDecodersAndEncoders_AllCodecs_AreWellFormed()
    {
        ImageCodecInfo[] decoders = ImageCodecInfo.GetImageDecoders();
        ImageCodecInfo[] encoders = ImageCodecInfo.GetImageEncoders();

        AssertWellFormed(decoders, ImageCodecFlags.Decoder);
        AssertWellFormed(encoders, ImageCodecFlags.Encoder);

        static void AssertWellFormed(ImageCodecInfo[] codecs, ImageCodecFlags role)
        {
            Assert.NotEmpty(codecs);
            Assert.Equal(codecs.Length, codecs.Select(c => c.Clsid).Distinct().Count());

            foreach (ImageCodecInfo codec in codecs)
            {
                Assert.NotEqual(Guid.Empty, codec.Clsid);
                Assert.NotEqual(Guid.Empty, codec.FormatID);
                Assert.True(codec.Flags.HasFlag(role), $"{codec.CodecName} is listed without the {role} flag.");
                Assert.NotNull(codec.SignaturePatterns);
                Assert.NotNull(codec.SignatureMasks);
                Assert.Equal(codec.SignaturePatterns.Length, codec.SignatureMasks.Length);

                for (int i = 0; i < codec.SignaturePatterns.Length; i++)
                {
                    Assert.NotEmpty(codec.SignaturePatterns[i]);
                    Assert.Equal(codec.SignaturePatterns[i].Length, codec.SignatureMasks[i].Length);
                }
            }
        }
    }

    // The built-in codecs form a fixed set; optional codecs installed by Windows are never flagged as built-in.
    // Every built-in encoder is also listed as a decoder.
    [Fact]
    public void GetImageDecodersAndEncoders_BuiltinCodecs_AreTheKnownSet()
    {
        Guid[] builtinDecoders = [.. _decoders.Values.Where(c => c.Flags.HasFlag(ImageCodecFlags.Builtin)).Select(c => c.Clsid).Order()];
        Guid[] builtinEncoders = [.. _encoders.Values.Where(c => c.Flags.HasFlag(ImageCodecFlags.Builtin)).Select(c => c.Clsid).Order()];

        Assert.Equal(
            new Guid[]
            {
                new(BMP_DIB_RLE_CSID), new(JPG_JPEG_JPE_JFIF_CSID), new(GIF_CSID), new(EMF_CSID),
                new(WMF_CSID), new(TIF_CSID), new(PNG_CSID), new(ICO_CSID)
            }.Order(),
            builtinDecoders);

        Assert.Equal(
            new Guid[] { new(BMP_DIB_RLE_CSID), new(JPG_JPEG_JPE_JFIF_CSID), new(GIF_CSID), new(TIF_CSID), new(PNG_CSID) }.Order(),
            builtinEncoders);

        Assert.All(builtinEncoders, clsid => Assert.Contains(clsid, builtinDecoders));
    }

    // Each call to either API returns a fresh snapshot, so changing a returned codec, its arrays,
    // or the bytes inside its signatures does not affect what later calls to either API return.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GetImageDecodersAndEncoders_ReturnIndependentSnapshots(bool mutateEncoders)
    {
        ImageCodecInfo[] first = mutateEncoders ? ImageCodecInfo.GetImageEncoders() : ImageCodecInfo.GetImageDecoders();
        ImageCodecInfo png = first.Single(c => c.Clsid == new Guid(PNG_CSID));
        png.CodecName = "Changed";
        png.MimeType = "changed/changed";
        png.Version = 42;
        png.SignaturePatterns![0][0] = 0x00;
        png.SignatureMasks![0][0] = 0x00;
        first[0] = null!;

        ImageCodecInfo[] encoders = ImageCodecInfo.GetImageEncoders();
        ImageCodecInfo[] decoders = ImageCodecInfo.GetImageDecoders();
        Assert.NotSame(first, encoders);
        Assert.NotSame(first, decoders);
        Assert.All(encoders, Assert.NotNull);
        Assert.All(decoders, Assert.NotNull);

        foreach (ImageCodecInfo fresh in new[] { encoders, decoders }.Select(codecs => codecs.Single(c => c.Clsid == new Guid(PNG_CSID))))
        {
            Assert.NotSame(png, fresh);
            Assert.Equal("Built-in PNG Codec", fresh.CodecName);
            Assert.Equal("image/png", fresh.MimeType);
            Assert.Equal(1, fresh.Version);
            Assert.Equal("89-50-4E-47-0D-0A-1A-0A", BitConverter.ToString(fresh.SignaturePatterns![0]));
            Assert.Equal("FF-FF-FF-FF-FF-FF-FF-FF", BitConverter.ToString(fresh.SignatureMasks![0]));
        }
    }

    public static TheoryData<ImageFormat, bool, bool> BuiltinCapabilityTestData => new()
    {
        { ImageFormat.Bmp, true, true },
        { ImageFormat.Jpeg, true, true },
        { ImageFormat.Gif, true, true },
        { ImageFormat.Png, true, true },
        { ImageFormat.Tiff, true, true },
        { ImageFormat.Emf, true, false },
        { ImageFormat.Wmf, true, false },
        { ImageFormat.Icon, true, false },
        { ImageFormat.MemoryBmp, false, false },
        { ImageFormat.Exif, false, false },
        { ImageFormat.Heif, false, false },
        { ImageFormat.Webp, false, false },
    };

    // A recognized ImageFormat identity does not imply codec support: built-in decoding and encoding exist
    // only for some formats, and identities such as MemoryBmp, Exif, HEIF and WebP have no built-in codec.
    // HEIF and WebP may still be provided by optional Windows codecs, so only built-in codecs are checked.
    [Theory]
    [MemberData(nameof(BuiltinCapabilityTestData))]
    public void BuiltinCodecs_ForImageFormat_MatchExpectedCapability(ImageFormat format, bool canDecode, bool canEncode)
    {
        Assert.Equal(canDecode ? 1 : 0, _decoders.Values.Count(c => c.FormatID == format.Guid && c.Flags.HasFlag(ImageCodecFlags.Builtin)));
        Assert.Equal(canEncode ? 1 : 0, _encoders.Values.Count(c => c.FormatID == format.Guid && c.Flags.HasFlag(ImageCodecFlags.Builtin)));
    }
}
