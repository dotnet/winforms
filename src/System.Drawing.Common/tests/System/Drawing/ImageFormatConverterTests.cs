// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel.Design.Serialization;
using System.Drawing.Imaging;
using System.Globalization;
using System.Reflection;

namespace System.ComponentModel.TypeConverterTests;

public class ImageFormatConverterTest
{
    private readonly ImageFormat _imageFmt;
    private readonly ImageFormatConverter _imgFmtConv;
    private readonly ImageFormatConverter _imgFmtConvFrmTD;
    private readonly string _imageFmtStr;

    public ImageFormatConverterTest()
    {
        _imageFmt = ImageFormat.Bmp;
        _imageFmtStr = _imageFmt.ToString();

        _imgFmtConv = new ImageFormatConverter();
        _imgFmtConvFrmTD = (ImageFormatConverter)TypeDescriptor.GetConverter(_imageFmt);
    }

    [Fact]
    public void TestCanConvertFrom()
    {
        Assert.True(_imgFmtConv.CanConvertFrom(typeof(string)), "string (no context)");
        Assert.True(_imgFmtConv.CanConvertFrom(null, typeof(string)), "string");
        Assert.False(_imgFmtConv.CanConvertFrom(null, typeof(ImageFormat)), "ImageFormat");
        Assert.False(_imgFmtConv.CanConvertFrom(null, typeof(Guid)), "Guid");
        Assert.False(_imgFmtConv.CanConvertFrom(null, typeof(object)), "object");
        Assert.False(_imgFmtConv.CanConvertFrom(null, typeof(int)), "int");

        Assert.True(_imgFmtConvFrmTD.CanConvertFrom(typeof(string)), "TD string (no context)");
        Assert.True(_imgFmtConvFrmTD.CanConvertFrom(null, typeof(string)), "TD string");
        Assert.False(_imgFmtConvFrmTD.CanConvertFrom(null, typeof(ImageFormat)), "TD ImageFormat");
        Assert.False(_imgFmtConvFrmTD.CanConvertFrom(null, typeof(Guid)), "TD Guid");
        Assert.False(_imgFmtConvFrmTD.CanConvertFrom(null, typeof(object)), "TD object");
        Assert.False(_imgFmtConvFrmTD.CanConvertFrom(null, typeof(int)), "TD int");
    }

    [Fact]
    public void TestCanConvertTo()
    {
        Assert.True(_imgFmtConv.CanConvertTo(typeof(string)), "string (no context)");
        Assert.True(_imgFmtConv.CanConvertTo(null, typeof(string)), "string");
        Assert.False(_imgFmtConv.CanConvertTo(null, typeof(ImageFormat)), "ImageFormat");
        Assert.False(_imgFmtConv.CanConvertTo(null, typeof(Guid)), "Guid");
        Assert.False(_imgFmtConv.CanConvertTo(null, typeof(object)), "object");
        Assert.False(_imgFmtConv.CanConvertTo(null, typeof(int)), "int");

        Assert.True(_imgFmtConvFrmTD.CanConvertTo(typeof(string)), "TD string (no context)");
        Assert.True(_imgFmtConvFrmTD.CanConvertTo(null, typeof(string)), "TD string");
        Assert.False(_imgFmtConvFrmTD.CanConvertTo(null, typeof(ImageFormat)), "TD ImageFormat");
        Assert.False(_imgFmtConvFrmTD.CanConvertTo(null, typeof(Guid)), "TD Guid");
        Assert.False(_imgFmtConvFrmTD.CanConvertTo(null, typeof(object)), "TD object");
        Assert.False(_imgFmtConvFrmTD.CanConvertTo(null, typeof(int)), "TD int");
    }

    [Fact]
    public void TestConvertFrom_ImageFormatToString()
    {
        Assert.Equal(_imageFmt, (ImageFormat)_imgFmtConv.ConvertFrom(null, CultureInfo.InvariantCulture, ImageFormat.Bmp.ToString()));
        Assert.Equal(_imageFmt, (ImageFormat)_imgFmtConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, ImageFormat.Bmp.ToString()));
    }

    [Fact]
    public void TestConvertFrom_ThrowsNotSupportedException()
    {
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertFrom(null, CultureInfo.InvariantCulture, ImageFormat.Bmp));
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertFrom(null, CultureInfo.InvariantCulture, ImageFormat.Bmp.Guid));
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertFrom(null, CultureInfo.InvariantCulture, new object()));
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertFrom(null, CultureInfo.InvariantCulture, 10));

        Assert.Throws<NotSupportedException>(() => _imgFmtConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, ImageFormat.Bmp));
        Assert.Throws<NotSupportedException>(() => _imgFmtConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, ImageFormat.Bmp.Guid));
        Assert.Throws<NotSupportedException>(() => _imgFmtConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, new object()));
        Assert.Throws<NotSupportedException>(() => _imgFmtConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, 10));
    }

    private ImageFormat ConvertFromName(string imgFormatName)
    {
        return (ImageFormat)_imgFmtConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, imgFormatName);
    }

    [Fact]
    public void ConvertFrom_ShortName()
    {
        Assert.Equal(ImageFormat.Bmp, ConvertFromName("Bmp"));
        Assert.Equal(ImageFormat.Emf, ConvertFromName("Emf"));
        Assert.Equal(ImageFormat.Exif, ConvertFromName("Exif"));
        Assert.Equal(ImageFormat.Gif, ConvertFromName("Gif"));
        Assert.Equal(ImageFormat.Tiff, ConvertFromName("Tiff"));
        Assert.Equal(ImageFormat.Png, ConvertFromName("Png"));
        Assert.Equal(ImageFormat.MemoryBmp, ConvertFromName("MemoryBmp"));
        Assert.Equal(ImageFormat.Icon, ConvertFromName("Icon"));
        Assert.Equal(ImageFormat.Jpeg, ConvertFromName("Jpeg"));
        Assert.Equal(ImageFormat.Wmf, ConvertFromName("Wmf"));
#if NET
        Assert.Equal(ImageFormat.Heif, ConvertFromName("Heif"));
        Assert.Equal(ImageFormat.Webp, ConvertFromName("Webp"));
#endif
    }

    [Fact]
    public void ConvertFrom_LongName()
    {
        Guid testGuid = Guid.NewGuid();
        ImageFormat imageformat = ConvertFromName($"[ImageFormat: {testGuid}]");
        Assert.Equal(testGuid, imageformat.Guid);
    }

    [Fact]
    public void ConvertFrom_ThrowsFormatExceptionOnInvalidFormatString()
    {
        Assert.Throws<FormatException>(() => _imgFmtConv.ConvertFrom("System.Drawing.String"));
        Assert.Throws<FormatException>(() => _imgFmtConv.ConvertFrom(null, CultureInfo.InvariantCulture, "System.Drawing.String"));
        Assert.Throws<FormatException>(() => _imgFmtConv.ConvertFrom("[ImageFormat: abcdefgh-ijkl-mnop-qrst-uvwxyz012345]"));

        Assert.Throws<FormatException>(() => _imgFmtConvFrmTD.ConvertFrom("System.Drawing.String"));
        Assert.Throws<FormatException>(() => _imgFmtConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, "System.Drawing.String"));
        Assert.Throws<FormatException>(() => _imgFmtConvFrmTD.ConvertFrom("[ImageFormat: abcdefgh-ijkl-mnop-qrst-uvwxyz012345]"));
    }

    [Fact]
    public void TestConvertTo_String()
    {
        Assert.Equal(_imageFmtStr, (string)_imgFmtConv.ConvertTo(null, CultureInfo.InvariantCulture, _imageFmt, typeof(string)));
        Assert.Equal(_imageFmtStr, (string)_imgFmtConv.ConvertTo(_imageFmt, typeof(string)));

        Assert.Equal(_imageFmtStr, (string)_imgFmtConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _imageFmt, typeof(string)));
        Assert.Equal(_imageFmtStr, (string)_imgFmtConvFrmTD.ConvertTo(_imageFmt, typeof(string)));

        Assert.Equal(string.Empty, (string)_imgFmtConv.ConvertTo(null, typeof(string)));
        Assert.Equal(string.Empty, (string)_imgFmtConv.ConvertTo(null, CultureInfo.CreateSpecificCulture("ru-RU"), null, typeof(string)));

        Assert.Equal(string.Empty, (string)_imgFmtConvFrmTD.ConvertTo(null, typeof(string)));
        Assert.Equal(string.Empty, (string)_imgFmtConvFrmTD.ConvertTo(null, CultureInfo.CreateSpecificCulture("de-DE"), null, typeof(string)));
    }

    [Fact]
    public void TestConvertTo_ThrowsNotSupportedException()
    {
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertTo(null, CultureInfo.InvariantCulture, _imageFmt, typeof(ImageFormat)));
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertTo(null, CultureInfo.InvariantCulture, _imageFmt, typeof(Guid)));
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertTo(null, CultureInfo.InvariantCulture, _imageFmt, typeof(object)));
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertTo(null, CultureInfo.InvariantCulture, _imageFmt, typeof(int)));

        Assert.Throws<NotSupportedException>(() => _imgFmtConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _imageFmt, typeof(ImageFormat)));
        Assert.Throws<NotSupportedException>(() => _imgFmtConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _imageFmt, typeof(Guid)));
        Assert.Throws<NotSupportedException>(() => _imgFmtConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _imageFmt, typeof(object)));
        Assert.Throws<NotSupportedException>(() => _imgFmtConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, _imageFmt, typeof(int)));
    }

    [Fact]
    public void GetStandardValuesSupported()
    {
        Assert.True(_imgFmtConv.GetStandardValuesSupported(), "GetStandardValuesSupported()");
        Assert.True(_imgFmtConv.GetStandardValuesSupported(null), "GetStandardValuesSupported(null)");
    }

    private static void CheckStandardValues(ICollection values)
    {
        bool memorybmp = false;
        bool bmp = false;
        bool emf = false;
        bool wmf = false;
        bool gif = false;
        bool jpeg = false;
        bool png = false;
        bool tiff = false;
        bool exif = false;
        bool icon = false;
#if NET
        bool heif = false;
        bool webp = false;
#endif

        foreach (ImageFormat iformat in values)
        {
            switch (iformat.Guid.ToString())
            {
                case "b96b3caa-0728-11d3-9d7b-0000f81ef32e":
                    memorybmp = true;
                    break;
                case "b96b3cab-0728-11d3-9d7b-0000f81ef32e":
                    bmp = true;
                    break;
                case "b96b3cac-0728-11d3-9d7b-0000f81ef32e":
                    emf = true;
                    break;
                case "b96b3cad-0728-11d3-9d7b-0000f81ef32e":
                    wmf = true;
                    break;
                case "b96b3cb0-0728-11d3-9d7b-0000f81ef32e":
                    gif = true;
                    break;
                case "b96b3cae-0728-11d3-9d7b-0000f81ef32e":
                    jpeg = true;
                    break;
                case "b96b3caf-0728-11d3-9d7b-0000f81ef32e":
                    png = true;
                    break;
                case "b96b3cb1-0728-11d3-9d7b-0000f81ef32e":
                    tiff = true;
                    break;
                case "b96b3cb2-0728-11d3-9d7b-0000f81ef32e":
                    exif = true;
                    break;
                case "b96b3cb5-0728-11d3-9d7b-0000f81ef32e":
                    icon = true;
                    break;
#if NET
                case "b96b3cb6-0728-11d3-9d7b-0000f81ef32e":
                    heif = true;
                    break;
                case "b96b3cb7-0728-11d3-9d7b-0000f81ef32e":
                    webp = true;
                    break;
#endif
                default:
                    throw new InvalidOperationException($"Unknown GUID {iformat.Guid}.");
            }
        }

        Assert.True(memorybmp, "MemoryBMP");
        Assert.True(bmp, "Bmp");
        Assert.True(emf, "Emf");
        Assert.True(wmf, "Wmf");
        Assert.True(gif, "Gif");
        Assert.True(jpeg, "Jpeg");
        Assert.True(png, "Png");
        Assert.True(tiff, "Tiff");
        Assert.True(exif, "Exif");
        Assert.True(icon, "Icon");
#if NET
        Assert.True(heif, "Heif");
        Assert.True(webp, "Webp");
#endif
    }

    [Fact]
    public void GetStandardValues()
    {
        CheckStandardValues(_imgFmtConv.GetStandardValues());
        CheckStandardValues(_imgFmtConv.GetStandardValues(null));

        // The designer drop-down lists exactly the twelve well-known formats, in this order, as the shared static instances.
        ImageFormat[] expected =
        [
            ImageFormat.MemoryBmp, ImageFormat.Bmp, ImageFormat.Emf, ImageFormat.Wmf, ImageFormat.Gif, ImageFormat.Jpeg,
            ImageFormat.Png, ImageFormat.Tiff, ImageFormat.Exif, ImageFormat.Icon, ImageFormat.Heif, ImageFormat.Webp
        ];

        ImageFormat[] actual = _imgFmtConvFrmTD.GetStandardValues(null).Cast<ImageFormat>().ToArray();
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Same(expected[i], actual[i]);
        }
    }

    // The standard values are a suggestion list, so the property grid also accepts typed values outside that list.
    [Fact]
    public void GetStandardValuesExclusive_ReturnsFalse()
    {
        Assert.False(_imgFmtConv.GetStandardValuesExclusive());
        Assert.False(_imgFmtConvFrmTD.GetStandardValuesExclusive(null));
    }

    private static ImageFormat GetStaticFormat(string propertyName) =>
        (ImageFormat)typeof(ImageFormat).GetProperty(propertyName, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

    // Short format names are matched without regard to case, including the "MemoryBMP" spelling produced by
    // ImageFormat.ToString() and the newer Heif and Webp names, and resolve to the shared static instances.
    [Theory]
    [InlineData("bmp", nameof(ImageFormat.Bmp))]
    [InlineData("EMF", nameof(ImageFormat.Emf))]
    [InlineData("eXIF", nameof(ImageFormat.Exif))]
    [InlineData("GIF", nameof(ImageFormat.Gif))]
    [InlineData("icon", nameof(ImageFormat.Icon))]
    [InlineData("JPEG", nameof(ImageFormat.Jpeg))]
    [InlineData("MemoryBMP", nameof(ImageFormat.MemoryBmp))]
    [InlineData("memorybmp", nameof(ImageFormat.MemoryBmp))]
    [InlineData("pNg", nameof(ImageFormat.Png))]
    [InlineData("TIFF", nameof(ImageFormat.Tiff))]
    [InlineData("wmf", nameof(ImageFormat.Wmf))]
    [InlineData("HEIF", nameof(ImageFormat.Heif))]
    [InlineData("webP", nameof(ImageFormat.Webp))]
    public void ConvertFrom_ShortName_IgnoresCaseAndReturnsStaticInstance(string name, string expectedPropertyName)
    {
        ImageFormat expected = GetStaticFormat(expectedPropertyName);
        Assert.Same(expected, _imgFmtConv.ConvertFrom(null, CultureInfo.InvariantCulture, name));
        Assert.Same(expected, _imgFmtConvFrmTD.ConvertFrom(name));
    }

    public static TheoryData<string, string> StandardFormatNames => new()
    {
        { nameof(ImageFormat.MemoryBmp), "MemoryBMP" },
        { nameof(ImageFormat.Bmp), "Bmp" },
        { nameof(ImageFormat.Emf), "Emf" },
        { nameof(ImageFormat.Wmf), "Wmf" },
        { nameof(ImageFormat.Gif), "Gif" },
        { nameof(ImageFormat.Jpeg), "Jpeg" },
        { nameof(ImageFormat.Png), "Png" },
        { nameof(ImageFormat.Tiff), "Tiff" },
        { nameof(ImageFormat.Exif), "Exif" },
        { nameof(ImageFormat.Icon), "Icon" },
        { nameof(ImageFormat.Heif), "Heif" },
        { nameof(ImageFormat.Webp), "Webp" }
    };

    // Each well-known format converts to its display name, and that name converts back to the same static instance.
    [Theory]
    [MemberData(nameof(StandardFormatNames))]
    public void ConvertTo_String_StandardFormat_RoundTrips(string propertyName, string expectedName)
    {
        ImageFormat format = GetStaticFormat(propertyName);
        string text = Assert.IsType<string>(_imgFmtConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, format, typeof(string)));
        Assert.Equal(expectedName, text);
        Assert.Same(format, _imgFmtConvFrmTD.ConvertFrom(null, CultureInfo.InvariantCulture, text));
    }

    // A format created from an arbitrary GUID converts to the bracketed long form, which converts back to an equal format.
    [Fact]
    public void ConvertTo_String_CustomGuid_RoundTripsThroughLongName()
    {
        Guid guid = new("4a3e1c2b-5d6f-4789-8abc-def012345678");
        ImageFormat format = new(guid);

        string text = Assert.IsType<string>(_imgFmtConv.ConvertTo(format, typeof(string)));
        Assert.Equal($"[ImageFormat: {guid}]", text);

        ImageFormat roundTripped = Assert.IsType<ImageFormat>(_imgFmtConv.ConvertFrom(text));
        Assert.Equal(guid, roundTripped.Guid);
        Assert.Equal(format, roundTripped);
    }

    // The bracketed long form of a well-known GUID yields a new instance that is equal to the matching static format.
    [Theory]
    [MemberData(nameof(StandardFormatNames))]
    public void ConvertFrom_LongName_KnownGuid_EqualsStandardFormat(string propertyName, string expectedName)
    {
        ImageFormat format = GetStaticFormat(propertyName);
        ImageFormat result = Assert.IsType<ImageFormat>(_imgFmtConv.ConvertFrom($"[ImageFormat: {format.Guid}]"));
        Assert.NotSame(format, result);
        Assert.Equal(format, result);
        Assert.Equal(expectedName, result.ToString());
    }

    // Text that is neither a case-insensitive short name nor a long form with a parsable GUID is rejected with a
    // FormatException; surrounding spaces, aliases, MIME types, truncated GUIDs and non-GUID long forms are not accepted.
    [Theory]
    [InlineData("Bitmap")]
    [InlineData("Jpg")]
    [InlineData(" Png")]
    [InlineData("Bmp ")]
    [InlineData("image/png")]
    [InlineData("ImageFormat.Png")]
    [InlineData("[ImageFormat: b96b3caf-0728-11d3-9d7b]")]
    [InlineData("[ImageFormat: Png]")]
    [InlineData("[")]
    public void ConvertFrom_UnknownText_ThrowsFormatException(string text)
    {
        Assert.Throws<FormatException>(() => _imgFmtConv.ConvertFrom(null, CultureInfo.InvariantCulture, text));
        Assert.Throws<FormatException>(() => _imgFmtConvFrmTD.ConvertFrom(text));
    }

    // A null value is not a string, so it falls back to the base converter, which cannot convert it.
    [Fact]
    public void ConvertFrom_Null_ThrowsNotSupportedException()
    {
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertFrom(null, CultureInfo.InvariantCulture, null!));
        Assert.Throws<NotSupportedException>(() => _imgFmtConvFrmTD.ConvertFrom(null!));
    }

    // Designer code generation for the original ten well-known formats references the static ImageFormat property.
    [Theory]
    [InlineData("Bmp")]
    [InlineData("Emf")]
    [InlineData("Exif")]
    [InlineData("Gif")]
    [InlineData("Icon")]
    [InlineData("Jpeg")]
    [InlineData("MemoryBmp")]
    [InlineData("Png")]
    [InlineData("Tiff")]
    [InlineData("Wmf")]
    public void ConvertTo_InstanceDescriptor_StandardFormat_UsesStaticProperty(string propertyName)
    {
        ImageFormat staticFormat = GetStaticFormat(propertyName);

        // Matching is by GUID, so a separately constructed instance with the same GUID maps to the static property too.
        foreach (ImageFormat format in new[] { staticFormat, new ImageFormat(staticFormat.Guid) })
        {
            InstanceDescriptor descriptor = Assert.IsType<InstanceDescriptor>(
                _imgFmtConvFrmTD.ConvertTo(null, CultureInfo.InvariantCulture, format, typeof(InstanceDescriptor)));

            PropertyInfo property = Assert.IsAssignableFrom<PropertyInfo>(descriptor.MemberInfo);
            Assert.Equal(typeof(ImageFormat), property.DeclaringType);
            Assert.Equal(propertyName, property.Name);
            Assert.Empty(descriptor.Arguments);
            Assert.True(descriptor.IsComplete);
            Assert.Same(staticFormat, descriptor.Invoke());
        }
    }

    // Formats without a dedicated property mapping, including the newer Heif and Webp formats and arbitrary GUIDs,
    // are generated as a call to the ImageFormat(Guid) constructor that recreates an equal format.
    [Theory]
    [InlineData("b96b3cb6-0728-11d3-9d7b-0000f81ef32e")] // Heif
    [InlineData("b96b3cb7-0728-11d3-9d7b-0000f81ef32e")] // Webp
    [InlineData("4a3e1c2b-5d6f-4789-8abc-def012345678")] // Arbitrary GUID
    public void ConvertTo_InstanceDescriptor_OtherFormat_UsesGuidConstructor(string guid)
    {
        ImageFormat format = new(new Guid(guid));
        InstanceDescriptor descriptor = Assert.IsType<InstanceDescriptor>(_imgFmtConv.ConvertTo(format, typeof(InstanceDescriptor)));

        ConstructorInfo constructor = Assert.IsAssignableFrom<ConstructorInfo>(descriptor.MemberInfo);
        Assert.Equal(typeof(ImageFormat), constructor.DeclaringType);
        Assert.Equal(new[] { typeof(Guid) }, constructor.GetParameters().Select(p => p.ParameterType));
        Assert.Equal(new object[] { format.Guid }, descriptor.Arguments.Cast<object>());
        Assert.True(descriptor.IsComplete);

        ImageFormat created = Assert.IsType<ImageFormat>(descriptor.Invoke());
        Assert.Equal(format, created);
    }

    // Only ImageFormat values can produce an InstanceDescriptor; null and other types are rejected by the base converter.
    [Fact]
    public void ConvertTo_InstanceDescriptor_NonImageFormatValue_ThrowsNotSupportedException()
    {
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertTo(null, typeof(InstanceDescriptor)));
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertTo("Png", typeof(InstanceDescriptor)));
        Assert.Throws<NotSupportedException>(() => _imgFmtConv.ConvertTo(ImageFormat.Png.Guid, typeof(InstanceDescriptor)));
    }

    // A missing destination type is an argument error rather than an unsupported conversion.
    [Fact]
    public void ConvertTo_NullDestinationType_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("destinationType", () => _imgFmtConv.ConvertTo(null, CultureInfo.InvariantCulture, ImageFormat.Png, null!));
        Assert.Throws<ArgumentNullException>("destinationType", () => _imgFmtConvFrmTD.ConvertTo(ImageFormat.Png, null!));
    }

    // InstanceDescriptor is supported in both directions so designers can serialize ImageFormat values to code and
    // read them back; converting from a descriptor invokes it to recreate the format.
    [Fact]
    public void InstanceDescriptor_CanConvertAndConvertFromDescriptor()
    {
        Assert.True(_imgFmtConv.CanConvertTo(typeof(InstanceDescriptor)));
        Assert.True(_imgFmtConvFrmTD.CanConvertTo(null, typeof(InstanceDescriptor)));
        Assert.True(_imgFmtConv.CanConvertFrom(typeof(InstanceDescriptor)));
        Assert.True(_imgFmtConvFrmTD.CanConvertFrom(null, typeof(InstanceDescriptor)));

        InstanceDescriptor propertyDescriptor = (InstanceDescriptor)_imgFmtConv.ConvertTo(ImageFormat.Png, typeof(InstanceDescriptor))!;
        Assert.Same(ImageFormat.Png, _imgFmtConvFrmTD.ConvertFrom(propertyDescriptor));

        ImageFormat custom = new(new Guid("4a3e1c2b-5d6f-4789-8abc-def012345678"));
        InstanceDescriptor constructorDescriptor = (InstanceDescriptor)_imgFmtConv.ConvertTo(custom, typeof(InstanceDescriptor))!;
        Assert.Equal(custom, _imgFmtConvFrmTD.ConvertFrom(constructorDescriptor));
    }
}
