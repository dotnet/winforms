// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Globalization;

namespace System.ComponentModel.TypeConverterTests;

public class ImageConverterTest : IDisposable
{
    private const int OleBitmapPayloadEnd = 241_262; // The fixture's trailing presentation starts here.

    private readonly Bitmap _image;
    private readonly ImageConverter _imgConv;
    private readonly ImageConverter _imgConvFrmTD;
    private readonly string _imageStr;
    private readonly byte[] _imageBytes;

    public ImageConverterTest()
    {
        _image = Assert.IsType<Bitmap>(Image.FromFile(Path.Join("bitmaps", "TestImage.bmp")));
        _imageStr = _image.ToString();

        using (MemoryStream destStream = new())
        {
            _image.Save(destStream, _image.RawFormat);
            _imageBytes = destStream.ToArray();
        }

        _imgConv = new ImageConverter();
        _imgConvFrmTD = (ImageConverter)TypeDescriptor.GetConverter(_image);
    }

    public void Dispose() => _image.Dispose();

    [Theory]
    [InlineData("48x48_multiple_entries_4bit.ico")]
    [InlineData("256x256_seven_entries_multiple_bits.ico")]
    [InlineData("pngwithheight_icon.ico")]
    public void ImageConverterFromIconTest(string name)
    {
        using Icon icon = new(Helpers.GetTestBitmapPath(name));
        Bitmap IconBitmap = (Bitmap)_imgConv.ConvertFrom(icon);
        Assert.NotNull(IconBitmap);
        Assert.Equal(32, IconBitmap.Width);
        Assert.Equal(32, IconBitmap.Height);
        Assert.Equal(new Size(32, 32), IconBitmap.Size);
    }

    // Scenario: An Access OLE-wrapped bitmap decodes correctly with or without its trailing presentation.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ImageWithOleHeader(bool includePresentation)
    {
        byte[] bytes = File.ReadAllBytes(Path.Join("bitmaps", "TestImageWithOleHeader.bmp"));
        if (!includePresentation)
        {
            bytes = bytes[..OleBitmapPayloadEnd];
        }

        using var bitmap = Assert.IsType<Bitmap>(_imgConv.ConvertFrom(bytes));

        Assert.Equal(ImageFormat.Bmp, bitmap.RawFormat);
        Assert.Equal(new Size(283, 283), bitmap.Size);
        Assert.Equal(Color.White.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.FromArgb(255, 242, 0).ToArgb(), bitmap.GetPixel(100, 100).ToArgb());
    }

    // Scenario: Incomplete Access headers and embedded bitmap data do not decode as valid images.
    [Theory]
    [InlineData(19)] // One byte short of the fixed Access header.
    [InlineData(47)] // Complete Access header, but no OLE object data.
    [InlineData(OleBitmapPayloadEnd - 1)] // One byte short of the declared embedded data in this fixture.
    public void ConvertFrom_TruncatedOleBitmap_ThrowsArgumentException(int length)
    {
        byte[] bytes = File.ReadAllBytes(Path.Join("bitmaps", "TestImageWithOleHeader.bmp"));

        Assert.Throws<ArgumentException>(() => _imgConv.ConvertFrom(bytes[..length]));
    }

    // Scenario: A complete BMP payload does not make an invalid or non-Paintbrush OLE header convertible.
    [Theory]
    [InlineData(4, 1)] // Access object type is linked rather than embedded.
    [InlineData(16, 0)] // Access original width is not the expected -1.
    [InlineData(51, 1)] // OLE format is linked rather than embedded.
    [InlineData(59, (byte)'X')] // OLE server class is not PBrush.
    [InlineData(66, 1)] // OLE topic length is nonzero.
    [InlineData(70, 1)] // OLE item length is nonzero.
    public void ConvertFrom_InvalidOleHeader_ThrowsArgumentException(int offset, byte invalidValue)
    {
        byte[] bytes = File.ReadAllBytes(Path.Join("bitmaps", "TestImageWithOleHeader.bmp"));
        bytes[offset] = invalidValue;

        Assert.Throws<ArgumentException>(() => _imgConv.ConvertFrom(bytes));
    }

    // Scenario: Conversion capability reports supported input types and does not advertise an absent type.
    [Fact]
    public void TestCanConvertFrom()
    {
        Assert.True(_imgConv.CanConvertFrom(typeof(byte[])), "byte[] (no context)");
        Assert.True(_imgConv.CanConvertFrom(null, typeof(byte[])), "byte[]");
        Assert.True(_imgConv.CanConvertFrom(null, _imageBytes.GetType()), "_imageBytes.GetType()");
        Assert.True(_imgConv.CanConvertFrom(typeof(Icon)), "Icon (no context)");
        Assert.True(_imgConv.CanConvertFrom(null, typeof(Icon)), "Icon");
        Assert.False(_imgConv.CanConvertFrom(null, typeof(string)), "string");
        Assert.False(_imgConv.CanConvertFrom(null, typeof(Rectangle)), "Rectangle");
        Assert.False(_imgConv.CanConvertFrom(null, typeof(Point)), "Point");
        Assert.False(_imgConv.CanConvertFrom(null, typeof(PointF)), "PointF");
        Assert.False(_imgConv.CanConvertFrom(null, typeof(Size)), "Size");
        Assert.False(_imgConv.CanConvertFrom(null, typeof(SizeF)), "SizeF");
        Assert.False(_imgConv.CanConvertFrom(null, typeof(object)), "object");
        Assert.False(_imgConv.CanConvertFrom(null, typeof(int)), "int");
        Assert.False(_imgConv.CanConvertFrom(null, typeof(Metafile)), "Mefafile");
        Assert.False(_imgConv.CanConvertFrom(null, null));

        Assert.True(_imgConvFrmTD.CanConvertFrom(typeof(byte[])), "TD byte[] (no context)");
        Assert.True(_imgConvFrmTD.CanConvertFrom(null, typeof(byte[])), "TD byte[]");
        Assert.True(_imgConvFrmTD.CanConvertFrom(null, _imageBytes.GetType()), "TD _imageBytes.GetType()");
        Assert.False(_imgConvFrmTD.CanConvertFrom(null, typeof(string)), "TD string");
        Assert.False(_imgConvFrmTD.CanConvertFrom(null, typeof(Rectangle)), "TD Rectangle");
        Assert.False(_imgConvFrmTD.CanConvertFrom(null, typeof(Point)), "TD Point");
        Assert.False(_imgConvFrmTD.CanConvertFrom(null, typeof(PointF)), "TD PointF");
        Assert.False(_imgConvFrmTD.CanConvertFrom(null, typeof(Size)), "TD Size");
        Assert.False(_imgConvFrmTD.CanConvertFrom(null, typeof(SizeF)), "TD SizeF");
        Assert.False(_imgConvFrmTD.CanConvertFrom(null, typeof(object)), "TD object");
        Assert.False(_imgConvFrmTD.CanConvertFrom(null, typeof(int)), "TD int");
        Assert.False(_imgConvFrmTD.CanConvertFrom(null, typeof(Metafile)), "TD Metafile");
        Assert.False(_imgConvFrmTD.CanConvertFrom(null, null));
    }

    // Scenario: Conversion capability reports supported output types and does not advertise an absent type.
    [Fact]
    public void TestCanConvertTo()
    {
        Assert.True(_imgConv.CanConvertTo(typeof(string)), "stirng (no context)");
        Assert.True(_imgConv.CanConvertTo(null, typeof(string)), "string");
        Assert.True(_imgConv.CanConvertTo(null, _imageStr.GetType()), "_imageStr.GetType()");
        Assert.True(_imgConv.CanConvertTo(typeof(byte[])), "byte[] (no context)");
        Assert.True(_imgConv.CanConvertTo(null, typeof(byte[])), "byte[]");
        Assert.True(_imgConv.CanConvertTo(null, _imageBytes.GetType()), "_imageBytes.GetType()");
        Assert.False(_imgConv.CanConvertTo(null, typeof(Rectangle)), "Rectangle");
        Assert.False(_imgConv.CanConvertTo(null, typeof(Point)), "Point");
        Assert.False(_imgConv.CanConvertTo(null, typeof(PointF)), "PointF");
        Assert.False(_imgConv.CanConvertTo(null, typeof(Size)), "Size");
        Assert.False(_imgConv.CanConvertTo(null, typeof(SizeF)), "SizeF");
        Assert.False(_imgConv.CanConvertTo(null, typeof(object)), "object");
        Assert.False(_imgConv.CanConvertTo(null, typeof(int)), "int");
        Assert.False(_imgConv.CanConvertTo(null, null));

        Assert.True(_imgConvFrmTD.CanConvertTo(typeof(string)), "TD string (no context)");
        Assert.True(_imgConvFrmTD.CanConvertTo(null, typeof(string)), "TD string");
        Assert.True(_imgConvFrmTD.CanConvertTo(null, _imageStr.GetType()), "TD _imageStr.GetType()");
        Assert.True(_imgConvFrmTD.CanConvertTo(typeof(byte[])), "TD byte[] (no context)");
        Assert.True(_imgConvFrmTD.CanConvertTo(null, typeof(byte[])), "TD byte[]");
        Assert.True(_imgConvFrmTD.CanConvertTo(null, _imageBytes.GetType()), "TD _imageBytes.GetType()");
        Assert.False(_imgConvFrmTD.CanConvertTo(null, typeof(Rectangle)), "TD Rectangle");
        Assert.False(_imgConvFrmTD.CanConvertTo(null, typeof(Point)), "TD Point");
        Assert.False(_imgConvFrmTD.CanConvertTo(null, typeof(PointF)), "TD PointF");
        Assert.False(_imgConvFrmTD.CanConvertTo(null, typeof(Size)), "TD Size");
        Assert.False(_imgConvFrmTD.CanConvertTo(null, typeof(SizeF)), "TD SizeF");
        Assert.False(_imgConvFrmTD.CanConvertTo(null, typeof(object)), "TD object");
        Assert.False(_imgConvFrmTD.CanConvertTo(null, typeof(int)), "TD int");
        Assert.False(_imgConvFrmTD.CanConvertTo(null, null));
    }

    // Scenario: Both converters decode plain BMP and PNG bytes without losing the format or image content.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConvertFrom(bool usePng)
    {
        byte[] bytes = _imageBytes;
        ImageFormat format = ImageFormat.Bmp;
        if (usePng)
        {
            format = ImageFormat.Png;
            using MemoryStream stream = new();
            _image.Save(stream, format);
            bytes = stream.ToArray();
        }

        using var direct = Assert.IsType<Bitmap>(_imgConv.ConvertFrom(null, CultureInfo.InvariantCulture, bytes));
        using var fromTypeDescriptor = Assert.IsType<Bitmap>(_imgConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, bytes));
        int expectedPixel = _image.GetPixel(_image.Width / 2, _image.Height / 2).ToArgb();

        Assert.Equal(format, direct.RawFormat);
        Assert.Equal(format, fromTypeDescriptor.RawFormat);
        Assert.Equal(_image.Size, direct.Size);
        Assert.Equal(_image.Size, fromTypeDescriptor.Size);
        Assert.Equal(expectedPixel, direct.GetPixel(direct.Width / 2, direct.Height / 2).ToArgb());
        Assert.Equal(expectedPixel, fromTypeDescriptor.GetPixel(fromTypeDescriptor.Width / 2, fromTypeDescriptor.Height / 2).ToArgb());
    }

    // Scenario: Empty or unrecognized bytes passed to the image converter are rejected.
    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 1, 2, 3 })]
    public void ConvertFrom_InvalidBytes_ThrowsArgumentException(byte[] bytes)
    {
        Assert.Throws<ArgumentException>(() => _imgConv.ConvertFrom(bytes));
    }

    // Scenario: Missing values and nonconvertible object types are rejected as unsupported input.
    [Fact]
    public void ConvertFrom_ThrowsNotSupportedException()
    {
        using Bitmap bitmap = new(20, 20);
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertFrom(null!));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertFrom("System.Drawing.String"));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertFrom(null, CultureInfo.InvariantCulture, "System.Drawing.String"));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertFrom(null, CultureInfo.InvariantCulture, bitmap));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertFrom(null, CultureInfo.InvariantCulture, new Point(10, 10)));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertFrom(null, CultureInfo.InvariantCulture, new SizeF(10, 10)));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertFrom(null, CultureInfo.InvariantCulture, new object()));

        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertFrom(null!));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertFrom("System.Drawing.String"));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, "System.Drawing.String"));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, bitmap));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, new Point(10, 10)));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, new SizeF(10, 10)));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, new object()));
    }

    [Fact]
    public void ConvertTo_String()
    {
        Assert.Equal(_imageStr, (string)_imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(string)));
        Assert.Equal(_imageStr, (string)_imgConv.ConvertTo(_image, typeof(string)));
        Assert.Equal(_imageStr, (string)_imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(string)));
        Assert.Equal(_imageStr, (string)_imgConvFrmTD.ConvertTo(_image, typeof(string)));

        using (new ThreadCultureChange(CultureInfo.CreateSpecificCulture("fr-FR"), CultureInfo.InvariantCulture))
        {
            Assert.Equal("(none)", (string)_imgConv.ConvertTo(null, typeof(string)));
            Assert.Equal("(none)", (string)_imgConv.ConvertTo(null, CultureInfo.CreateSpecificCulture("ru-RU"), null, typeof(string)));

            Assert.Equal("(none)", (string)_imgConvFrmTD.ConvertTo(null, typeof(string)));
            Assert.Equal("(none)", (string)_imgConvFrmTD.ConvertTo(null, CultureInfo.CreateSpecificCulture("de-DE"), null, typeof(string)));
        }
    }

    [Fact]
    public void ConvertTo_ByteArray()
    {
        byte[] newImageBytes = (byte[])_imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, _imageBytes.GetType());
        Assert.Equal(_imageBytes, newImageBytes);

        newImageBytes = (byte[])_imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, _imageBytes.GetType());
        Assert.Equal(_imageBytes, newImageBytes);

        newImageBytes = (byte[])_imgConvFrmTD.ConvertTo(_image, _imageBytes.GetType());
        Assert.Equal(_imageBytes, newImageBytes);
    }

    // Scenario: A newly created bitmap has no file encoder and is serialized as PNG with its alpha intact.
    [Fact]
    public void ConvertTo_FromBitmapToByteArray()
    {
        using Bitmap value = new(2, 1);
        Color translucent = Color.FromArgb(128, 40, 100, 180);
        value.SetPixel(0, 0, translucent);
        value.SetPixel(1, 0, Color.Blue);

        Assert.Equal(ImageFormat.MemoryBmp, value.RawFormat);
        var converted = Assert.IsType<byte[]>(_imgConv.ConvertTo(value, typeof(byte[])));
        using MemoryStream stream = new(converted);
        using var decoded = Assert.IsType<Bitmap>(Image.FromStream(stream));

        Assert.Equal(ImageFormat.Png, decoded.RawFormat);
        Assert.Equal(new Size(2, 1), decoded.Size);
        Assert.Equal(translucent.ToArgb(), decoded.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), decoded.GetPixel(1, 0).ToArgb());
    }

    // Scenario: A JPEG is serialized to PNG so the already decoded pixels are not recompressed with loss.
    [Fact]
    public void ConvertTo_FromJpegToByteArray_UsesPng()
    {
        using MemoryStream jpegStream = new();
        _image.Save(jpegStream, ImageFormat.Jpeg);
        jpegStream.Position = 0;
        using var jpeg = Assert.IsType<Bitmap>(Image.FromStream(jpegStream));

        Assert.Equal(ImageFormat.Jpeg, jpeg.RawFormat);
        var converted = Assert.IsType<byte[]>(_imgConv.ConvertTo(jpeg, typeof(byte[])));
        using MemoryStream pngStream = new(converted);
        using var decoded = Assert.IsType<Bitmap>(Image.FromStream(pngStream));

        Assert.Equal(ImageFormat.Png, decoded.RawFormat);
        Assert.Equal(jpeg.Size, decoded.Size);
        int x = jpeg.Width / 2;
        int y = jpeg.Height / 2;
        Assert.Equal(jpeg.GetPixel(x, y).ToArgb(), decoded.GetPixel(x, y).ToArgb());
    }

    // Scenario: Serializing an animated GIF preserves its original bytes so no animation frames are lost.
    [Fact]
    public void ConvertTo_FromAnimatedGifToByteArray_PreservesOriginalBytes()
    {
        string path = Helpers.GetTestBitmapPath("animated-timer-1fps-repeat-2.gif");
        byte[] original = File.ReadAllBytes(path);
        using Bitmap gif = new(path);

        Assert.Equal(ImageFormat.Gif, gif.RawFormat);
        Assert.True(gif.GetFrameCount(FrameDimension.Time) > 1);
        Assert.Equal(original, Assert.IsType<byte[]>(_imgConv.ConvertTo(gif, typeof(byte[]))));
    }

    // Scenario: A missing image is represented by an empty byte array instead of an encoded image.
    [Fact]
    public void ConvertTo_NullToByteArray_ReturnsEmpty()
    {
        Assert.Empty(Assert.IsType<byte[]>(_imgConv.ConvertTo(null, typeof(byte[]))));
        Assert.Empty(Assert.IsType<byte[]>(_imgConvFrmTD.ConvertTo(null, typeof(byte[]))));
    }

    // Scenario: A supported output type does not make an arbitrary non-image value convertible.
    [Theory]
    [InlineData(typeof(byte[]))]
    [InlineData(typeof(string))]
    public void ConvertTo_NonImageValue_ThrowsNotSupportedException(Type destinationType)
    {
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertTo(42, destinationType));
    }

    // Scenario: Unsupported or missing destination types are rejected even when the value is a valid image.
    [Fact]
    public void ConvertTo_ThrowsNotSupportedException()
    {
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(Rectangle)));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, _image.GetType()));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(Size)));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(Bitmap)));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(Point)));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(Metafile)));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(object)));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(int)));
        Assert.Throws<NotSupportedException>(() => _imgConv.ConvertTo(null, CultureInfo.InvariantCulture, _image, null!));

        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(Rectangle)));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, _image.GetType()));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(Size)));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(Bitmap)));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(Point)));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(Metafile)));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(object)));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, typeof(int)));
        Assert.Throws<NotSupportedException>(() => _imgConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _image, null!));
    }

    [Fact]
    public void TestGetPropertiesSupported()
    {
        Assert.True(_imgConv.GetPropertiesSupported(), "GetPropertiesSupported()");
        Assert.True(_imgConv.GetPropertiesSupported(null), "GetPropertiesSupported(null)");
    }

    // Scenario: Unfiltered and default property queries expose the corresponding Image descriptors on both converters.
    [Fact]
    public void TestGetProperties()
    {
        string[] all = GetNames(TypeDescriptor.GetProperties(typeof(Image)));
        string[] browsable = GetNames(TypeDescriptor.GetProperties(typeof(Image), [BrowsableAttribute.Yes]));

        Assert.Contains(nameof(Image.Size), browsable);
        Assert.DoesNotContain(nameof(Image.Width), browsable);
        Assert.Contains(nameof(Image.Width), all);

        Assert.Equal(all, GetNames(_imgConv.GetProperties(null, _image, null)));
        Assert.Equal(browsable, GetNames(_imgConv.GetProperties(null, _image)));
        Assert.Equal(browsable, GetNames(_imgConv.GetProperties(_image)));
        Assert.Equal(all, GetNames(_imgConvFrmTD.GetProperties(null, _image, null)));
        Assert.Equal(browsable, GetNames(_imgConvFrmTD.GetProperties(null, _image)));
        Assert.Equal(browsable, GetNames(_imgConvFrmTD.GetProperties(_image)));

        static string[] GetNames(PropertyDescriptorCollection properties)
            => [.. properties.Cast<PropertyDescriptor>().Select(property => property.Name).Order(StringComparer.Ordinal)];
    }

    // Scenario: A hidden-property query without an image still returns usable Image descriptors.
    [Fact]
    public void GetProperties_NullValueWithHiddenFilter_ReturnsHiddenImageProperties()
    {
        PropertyDescriptorCollection properties = _imgConv.GetProperties(null, null, [BrowsableAttribute.No]);

        var width = Assert.IsAssignableFrom<PropertyDescriptor>(properties[nameof(Image.Width)]);
        Assert.Null(properties[nameof(Image.Size)]);
        Assert.Equal(typeof(Image), width.ComponentType);
        Assert.Equal(typeof(int), width.PropertyType);
        Assert.False(width.IsBrowsable);
        Assert.True(width.IsReadOnly);
        Assert.Equal(_image.Width, Assert.IsType<int>(width.GetValue(_image)));
    }
}
