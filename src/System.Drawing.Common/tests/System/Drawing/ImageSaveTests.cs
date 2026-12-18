// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Encoder = System.Drawing.Imaging.Encoder;

namespace System.Drawing.Tests;

public class ImageSaveTests : FileCleanupTestBase
{
    private const int ImageSize = 16;
    private const int HalfWidth = ImageSize / 2;

    public enum SaveTarget
    {
        FileWithFormat,
        FileWithCodec,
        StreamWithFormat,
        StreamWithCodec
    }

    public static TheoryData<string, SaveTarget> EncodableFormatTargets
    {
        get
        {
            TheoryData<string, SaveTarget> data = [];
            foreach (string format in (string[])["Bmp", "Gif", "Jpeg", "Png", "Tiff"])
            {
                foreach (SaveTarget target in Enum.GetValues<SaveTarget>())
                {
                    data.Add(format, target);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(EncodableFormatTargets))]
    public void Save_EncodableFormat_ProducesDecodableImageWithExpectedPixels(string formatName, SaveTarget target)
    {
        // Saving through each public file and stream overload with every built-in encoder should produce
        // an image that decodes back to the requested format, the original size and the original pixels.
        ImageFormat format = GetFormat(formatName);
        using Bitmap source = CreateTwoColorBitmap();

        using Bitmap decoded = SaveAndDecode(source, format, target);

        decoded.RawFormat.Should().Be(format);
        decoded.Size.Should().Be(source.Size);

        // JPEG is lossy, so it only has to stay close to the original colors.
        int tolerance = format.Equals(ImageFormat.Jpeg) ? 24 : 0;
        AssertColorNear(Color.Red, decoded.GetPixel(HalfWidth / 2, HalfWidth), tolerance);
        AssertColorNear(Color.Blue, decoded.GetPixel(HalfWidth + (HalfWidth / 2), HalfWidth), tolerance);
    }

    [Theory]
    [InlineData("16x16_nonindexed_24bit.png", "Png")]
    [InlineData("nature24bits.jpg", "Jpeg")]
    [InlineData("bitmap_173x183_indexed_8bit.bmp", "Bmp")]
    public void Save_FileNameOnly_UsesRawFormatOfLoadedImage(string fileName, string expectedFormatName)
    {
        // Save(string) without a format should re-encode the image in the format it was loaded from.
        string path = GetTestFilePath();
        using (Bitmap source = new(Helpers.GetTestBitmapPath(fileName)))
        {
            source.Save(path);
        }

        using Bitmap decoded = new(path);
        decoded.RawFormat.Should().Be(GetFormat(expectedFormatName));
    }

    [Fact]
    public void Save_FileNameOnly_MemoryBitmap_SavesAsPng()
    {
        // An in-memory bitmap has no encoder for its raw format, so Save(string) falls back to PNG.
        string path = GetTestFilePath();
        using (Bitmap source = CreateTwoColorBitmap())
        {
            source.RawFormat.Should().Be(ImageFormat.MemoryBmp);
            source.Save(path);
        }

        using Bitmap decoded = new(path);
        decoded.RawFormat.Should().Be(ImageFormat.Png);
        decoded.GetPixel(0, 0).ToArgb().Should().Be(Color.Red.ToArgb());
    }

    public static TheoryData<string> FormatsWithoutEncoder =>
    [
        "MemoryBmp",
        "Emf",
        "Wmf",
        "Exif",
        "Icon",
        "Custom"
    ];

    [Theory]
    [MemberData(nameof(FormatsWithoutEncoder))]
    public void Save_FileWithFormatWithoutEncoder_FallsBackToPng(string formatName)
    {
        // Saving to a file in a format GDI+ cannot encode silently writes a PNG instead.
        string path = GetTestFilePath();
        using (Bitmap source = CreateTwoColorBitmap())
        {
            source.Save(path, GetFormat(formatName));
        }

        using Bitmap decoded = new(path);
        decoded.RawFormat.Should().Be(ImageFormat.Png);
        decoded.GetPixel(ImageSize - 1, 0).ToArgb().Should().Be(Color.Blue.ToArgb());
    }

    [Theory]
    [MemberData(nameof(FormatsWithoutEncoder))]
    public void Save_StreamWithFormatWithoutEncoder_ThrowsArgumentNullException(string formatName)
    {
        // Unlike the file overload, the stream overload rejects formats without an encoder and writes nothing.
        using Bitmap source = CreateTwoColorBitmap();
        using MemoryStream stream = new();

        Action action = () => source.Save(stream, GetFormat(formatName));

        action.Should().Throw<ArgumentNullException>().WithParameterName("encoder");
        stream.Length.Should().Be(0);
    }

    [Fact]
    public void Save_NullArguments_ThrowArgumentNullException()
    {
        // Every save overload validates its required arguments before touching the file system or stream.
        using Bitmap source = CreateTwoColorBitmap();
        using MemoryStream stream = new();
        ImageCodecInfo codec = GetEncoder(ImageFormat.Png);

        ((Action)(() => source.Save((string)null!))).Should().Throw<ArgumentNullException>().WithParameterName("filename");
        ((Action)(() => source.Save((string)null!, ImageFormat.Png))).Should().Throw<ArgumentNullException>().WithParameterName("filename");
        ((Action)(() => source.Save((string)null!, codec, null))).Should().Throw<ArgumentNullException>().WithParameterName("filename");
        ((Action)(() => source.Save(GetTestFilePath(), (ImageFormat)null!))).Should().Throw<ArgumentNullException>().WithParameterName("format");
        ((Action)(() => source.Save((Stream)null!, ImageFormat.Png))).Should().Throw<ArgumentNullException>().WithParameterName("stream");
        ((Action)(() => source.Save((Stream)null!, codec, null))).Should().Throw<ArgumentNullException>().WithParameterName("stream");
        ((Action)(() => source.Save(stream, (ImageFormat)null!))).Should().Throw<ArgumentNullException>().WithParameterName("format");
        ((Action)(() => source.Save(stream, (ImageCodecInfo)null!, null))).Should().Throw<ArgumentNullException>().WithParameterName("encoder");

        stream.Length.Should().Be(0);
        Directory.GetFiles(TestDirectory).Should().BeEmpty();
    }

    [Fact]
    public void Save_CodecWithEmptyClsid_ThrowsArgumentNullException()
    {
        // A codec description without an encoder CLSID is rejected by both the file and stream overloads.
        using Bitmap source = CreateTwoColorBitmap();
        using MemoryStream stream = new();
        ImageCodecInfo codec = GetEncoder(ImageFormat.Png);
        codec.Clsid = Guid.Empty;
        string path = GetTestFilePath();

        ((Action)(() => source.Save(path, codec, null))).Should().Throw<ArgumentNullException>().WithParameterName("encoder");
        ((Action)(() => source.Save(stream, codec, null))).Should().Throw<ArgumentNullException>().WithParameterName("encoder");

        File.Exists(path).Should().BeFalse();
        stream.Length.Should().Be(0);
    }

    [Fact]
    public void Save_CodecClsidAndFormatGuid_SelectEncoderByClsid()
    {
        // The codec overload chooses the encoder from Clsid, so a mismatched FormatID does not change the output.
        using Bitmap source = CreateTwoColorBitmap();
        ImageCodecInfo codec = GetEncoder(ImageFormat.Bmp);
        codec.FormatID = ImageFormat.Png.Guid;
        string path = GetTestFilePath();
        using MemoryStream stream = new();

        source.Save(path, codec, null);
        source.Save(stream, codec, null);

        using (Bitmap fromFile = new(path))
        {
            fromFile.RawFormat.Should().Be(ImageFormat.Bmp);
        }

        stream.Position = 0;
        using Bitmap fromStream = new(stream);
        fromStream.RawFormat.Should().Be(ImageFormat.Bmp);
    }

    [Theory]
    [InlineData(SaveTarget.FileWithCodec)]
    [InlineData(SaveTarget.StreamWithCodec)]
    public void Save_JpegQualityEncoderParameter_ChangesEncodedSize(SaveTarget target)
    {
        // Encoder parameters passed to the codec overloads must reach the encoder: lower JPEG quality yields
        // a smaller but still decodable image.
        using Bitmap source = CreateNoisyBitmap();
        ImageCodecInfo codec = GetEncoder(ImageFormat.Jpeg);

        long lowQualityLength = SaveJpegWithQuality(source, codec, target, quality: 5);
        long highQualityLength = SaveJpegWithQuality(source, codec, target, quality: 100);

        lowQualityLength.Should().BeLessThan(highQualityLength);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Save_Stream_WritesAtCurrentPositionAndLeavesStreamOpen(bool useCodec)
    {
        // Saving to a stream that was seeked into existing data must write the image exactly at the current
        // position: bytes before it stay intact, bytes after the image are not touched, the position advances to
        // the end of the image, and the caller's stream stays open so it can be written again.
        const byte Filler = 0xEE;
        byte[] prefix = [0x01, 0x02, 0x03, 0x04, 0x05];
        using Bitmap source = CreateTwoColorBitmap();

        using MemoryStream reference = new();
        SaveToStream(source, reference, useCodec);
        byte[] expectedImage = reference.ToArray();

        byte[] initial = new byte[prefix.Length + (expectedImage.Length * 3)];
        initial.AsSpan().Fill(Filler);
        prefix.CopyTo(initial, 0);

        using MemoryStream stream = new();
        stream.Write(initial);
        stream.Position = prefix.Length;

        SaveToStream(source, stream, useCodec);

        int firstImageEnd = prefix.Length + expectedImage.Length;
        stream.Position.Should().Be(firstImageEnd);
        stream.Length.Should().Be(initial.Length);
        byte[] contents = stream.ToArray();
        contents[..prefix.Length].Should().Equal(prefix);
        contents[prefix.Length..firstImageEnd].Should().Equal(expectedImage);
        contents[firstImageEnd..].Should().OnlyContain(b => b == Filler);

        // The stream remains usable for a second save that continues from the new position.
        stream.CanWrite.Should().BeTrue();
        SaveToStream(source, stream, useCodec);
        stream.Position.Should().Be(firstImageEnd + expectedImage.Length);
        stream.ToArray()[firstImageEnd..(int)stream.Position].Should().Equal(expectedImage);

        using Bitmap decoded = new(new MemoryStream(contents[prefix.Length..firstImageEnd]));
        decoded.RawFormat.Should().Be(ImageFormat.Png);
        decoded.GetPixel(0, 0).ToArgb().Should().Be(Color.Red.ToArgb());
    }

    [Fact]
    public void Save_DisposedImage_ThrowsArgumentException()
    {
        // Once an image is disposed its native handle is gone, so every save overload fails without writing output.
        Bitmap source = CreateTwoColorBitmap();
        source.Dispose();
        using MemoryStream stream = new();
        string path = GetTestFilePath();

        ((Action)(() => source.Save(stream, ImageFormat.Png))).Should().Throw<ArgumentException>();
        ((Action)(() => source.Save(stream, GetEncoder(ImageFormat.Png), null))).Should().Throw<ArgumentException>();
        ((Action)(() => source.Save(path, ImageFormat.Png))).Should().Throw<ArgumentException>();

        stream.Length.Should().Be(0);
        File.Exists(path).Should().BeFalse();
    }

    [Theory]
    [InlineData(SaveTarget.FileWithFormat)]
    [InlineData(SaveTarget.FileWithCodec)]
    public void Save_FileInMissingDirectory_ThrowsDirectoryNotFoundException(SaveTarget target)
    {
        // Saving into a directory that does not exist fails up front with a descriptive message and creates nothing.
        string missingDirectory = Path.Join(TestDirectory, "missing");
        string path = Path.Join(missingDirectory, "image.png");
        using Bitmap source = CreateTwoColorBitmap();

        Action action = () => SaveToFile(source, path, ImageFormat.Png, target);

        action.Should().Throw<DirectoryNotFoundException>()
            .WithMessage($"The directory {missingDirectory} of the filename {path} does not exist.");
        Directory.Exists(missingDirectory).Should().BeFalse();
    }

    [Theory]
    [InlineData(SaveTarget.FileWithFormat)]
    [InlineData(SaveTarget.FileWithCodec)]
    public void Save_ReadOnlyFile_ThrowsAndKeepsOriginalContent(SaveTarget target)
    {
        // A read-only destination cannot be overwritten; the save fails and the existing file is left intact.
        string path = GetTestFilePath();
        byte[] original = [0x10, 0x20, 0x30];
        File.WriteAllBytes(path, original);
        File.SetAttributes(path, FileAttributes.ReadOnly);

        try
        {
            using Bitmap source = CreateTwoColorBitmap();
            Action action = () => SaveToFile(source, path, ImageFormat.Png, target);

            action.Should().Throw<ExternalException>();
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }

        File.ReadAllBytes(path).Should().Equal(original);
    }

    [Theory]
    [InlineData(SaveTarget.FileWithFormat)]
    [InlineData(SaveTarget.FileWithCodec)]
    public void Save_FileLockedByAnotherHandle_ThrowsAndKeepsOriginalContent(SaveTarget target)
    {
        // A destination held open without write sharing cannot be replaced while the lock is held.
        string path = GetTestFilePath();
        byte[] original = [0x10, 0x20, 0x30];
        File.WriteAllBytes(path, original);
        using Bitmap source = CreateTwoColorBitmap();

        using (FileStream locked = new(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Action action = () => SaveToFile(source, path, ImageFormat.Png, target);
            action.Should().Throw<ExternalException>();
        }

        File.ReadAllBytes(path).Should().Equal(original);

        // Once the lock is released the same save succeeds.
        SaveToFile(source, path, ImageFormat.Png, target);
        using Bitmap decoded = new(path);
        decoded.RawFormat.Should().Be(ImageFormat.Png);
    }

    [Fact]
    public void Save_OverExistingFile_ReplacesEntireContent()
    {
        // Saving over an existing, larger file replaces it completely rather than leaving stale trailing bytes.
        string path = GetTestFilePath();
        File.WriteAllBytes(path, new byte[1024 * 1024]);
        using Bitmap source = CreateTwoColorBitmap();

        source.Save(path, ImageFormat.Png);

        using MemoryStream expected = new();
        source.Save(expected, ImageFormat.Png);
        File.ReadAllBytes(path).Should().Equal(expected.ToArray());
    }

    [Theory]
    [InlineData(SaveTarget.FileWithFormat)]
    [InlineData(SaveTarget.FileWithCodec)]
    public void Save_ToSourceFileOfLoadedImage_ThrowsAndKeepsSource(SaveTarget target)
    {
        // An image loaded from a file keeps that file open, so saving back over it fails and leaves the source intact.
        string path = GetTestFilePath();
        File.Copy(Helpers.GetTestBitmapPath("16x16_nonindexed_24bit.png"), path);
        byte[] original = File.ReadAllBytes(path);

        using (Bitmap loaded = new(path))
        {
            Action action = () => SaveToFile(loaded, path, ImageFormat.Bmp, target);
            action.Should().Throw<ExternalException>();
        }

        File.ReadAllBytes(path).Should().Equal(original);
    }

    [Fact]
    public void Save_CopyOfLoadedImageAfterSourceDisposed_OverwritesSourceFile()
    {
        // The supported way to overwrite a source file is to copy the image and dispose the original first.
        string path = GetTestFilePath();
        File.Copy(Helpers.GetTestBitmapPath("16x16_nonindexed_24bit.png"), path);

        Bitmap copy;
        using (Bitmap loaded = new(path))
        {
            copy = new Bitmap(loaded);
        }

        using (copy)
        {
            copy.Save(path, ImageFormat.Bmp);
        }

        using Bitmap decoded = new(path);
        decoded.RawFormat.Should().Be(ImageFormat.Bmp);
        decoded.Size.Should().Be(new Size(16, 16));
    }

    [Theory]
    [MemberData(nameof(AllSaveTargets))]
    public void Save_AnimatedGifAsGif_WritesOriginalBytes(SaveTarget target)
    {
        // GDI+ cannot re-encode animated GIFs, so saving one as GIF without encoder parameters must write the
        // original file bytes so that every frame is preserved.
        string sourcePath = Helpers.GetTestBitmapPath("animated-timer-1fps-repeat-2.gif");
        byte[] original = File.ReadAllBytes(sourcePath);
        using Bitmap source = new(sourcePath);

        byte[] saved = SaveToBytes(source, ImageFormat.Gif, target);

        saved.Should().Equal(original);
    }

    public static TheoryData<SaveTarget> AllSaveTargets => [.. Enum.GetValues<SaveTarget>()];

    [Fact]
    public void Save_AnimatedGifToLargerExistingFile_ReplacesEntireContent()
    {
        // Writing the original animated GIF bytes over a larger existing file must not leave stale trailing bytes.
        string sourcePath = Helpers.GetTestBitmapPath("animated-timer-1fps-repeat-2.gif");
        byte[] original = File.ReadAllBytes(sourcePath);
        string path = GetTestFilePath();
        File.WriteAllBytes(path, new byte[original.Length * 2]);
        using Bitmap source = new(sourcePath);

        source.Save(path, ImageFormat.Gif);

        File.ReadAllBytes(path).Should().Equal(original);
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            string directory = TestDirectory;
            foreach (string file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        base.Dispose(disposing);
    }

    private static ImageFormat GetFormat(string name) => name switch
    {
        "Bmp" => ImageFormat.Bmp,
        "Gif" => ImageFormat.Gif,
        "Jpeg" => ImageFormat.Jpeg,
        "Png" => ImageFormat.Png,
        "Tiff" => ImageFormat.Tiff,
        "MemoryBmp" => ImageFormat.MemoryBmp,
        "Emf" => ImageFormat.Emf,
        "Wmf" => ImageFormat.Wmf,
        "Exif" => ImageFormat.Exif,
        "Icon" => ImageFormat.Icon,
        "Custom" => new ImageFormat(new Guid("5f1d9b1e-6a2c-4c55-9a43-0f2b7c3d8e11")),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static ImageCodecInfo GetEncoder(ImageFormat format) =>
        ImageCodecInfo.GetImageEncoders().Single(codec => codec.FormatID == format.Guid);

    private static Bitmap CreateTwoColorBitmap()
    {
        Bitmap bitmap = new(ImageSize, ImageSize, PixelFormat.Format32bppArgb);
        for (int y = 0; y < ImageSize; y++)
        {
            for (int x = 0; x < ImageSize; x++)
            {
                bitmap.SetPixel(x, y, x < HalfWidth ? Color.Red : Color.Blue);
            }
        }

        return bitmap;
    }

    private static Bitmap CreateNoisyBitmap()
    {
        const int size = 64;
        Bitmap bitmap = new(size, size, PixelFormat.Format24bppRgb);
        Random random = new(1234);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bitmap.SetPixel(x, y, Color.FromArgb(random.Next(256), random.Next(256), random.Next(256)));
            }
        }

        return bitmap;
    }

    private static void AssertColorNear(Color expected, Color actual, int tolerance)
    {
        actual.A.Should().Be(255);
        ((int)actual.R).Should().BeInRange(expected.R - tolerance, expected.R + tolerance);
        ((int)actual.G).Should().BeInRange(expected.G - tolerance, expected.G + tolerance);
        ((int)actual.B).Should().BeInRange(expected.B - tolerance, expected.B + tolerance);
    }

    private static void SaveToStream(Image image, Stream stream, bool useCodec)
    {
        if (useCodec)
        {
            image.Save(stream, GetEncoder(ImageFormat.Png), null);
        }
        else
        {
            image.Save(stream, ImageFormat.Png);
        }
    }

    private static void SaveToFile(Image image, string path, ImageFormat format, SaveTarget target)
    {
        if (target == SaveTarget.FileWithCodec)
        {
            image.Save(path, GetEncoder(format), null);
        }
        else
        {
            image.Save(path, format);
        }
    }

    private byte[] SaveToBytes(Image image, ImageFormat format, SaveTarget target)
    {
        switch (target)
        {
            case SaveTarget.FileWithFormat:
            case SaveTarget.FileWithCodec:
                string path = GetTestFilePath();
                SaveToFile(image, path, format, target);
                return File.ReadAllBytes(path);
            case SaveTarget.StreamWithFormat:
                using (MemoryStream stream = new())
                {
                    image.Save(stream, format);
                    return stream.ToArray();
                }

            default:
                using (MemoryStream stream = new())
                {
                    image.Save(stream, GetEncoder(format), null);
                    return stream.ToArray();
                }
        }
    }

    private Bitmap SaveAndDecode(Image image, ImageFormat format, SaveTarget target) =>
        new(new MemoryStream(SaveToBytes(image, format, target)));

    private long SaveJpegWithQuality(Image image, ImageCodecInfo codec, SaveTarget target, long quality)
    {
        using EncoderParameters parameters = new(1);
        parameters.Param[0] = new EncoderParameter(Encoder.Quality, quality);

        byte[] bytes;
        if (target == SaveTarget.FileWithCodec)
        {
            string path = GetTestFilePath();
            image.Save(path, codec, parameters);
            bytes = File.ReadAllBytes(path);
        }
        else
        {
            using MemoryStream stream = new();
            image.Save(stream, codec, parameters);
            bytes = stream.ToArray();
        }

        using Bitmap decoded = new(new MemoryStream(bytes));
        decoded.RawFormat.Should().Be(ImageFormat.Jpeg);
        decoded.Size.Should().Be(image.Size);
        return bytes.Length;
    }
}
