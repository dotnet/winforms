// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.Serialization;

namespace System.Drawing.Tests;

/// <summary>
///  Verifies legacy serialization contracts without invoking a formatter.
/// </summary>
public class LegacySerializationTests
{
    private const string MultiSizeIcon = "48x48_multiple_entries_4bit.ico";

    [Theory]
    [InlineData(typeof(Image))]
    [InlineData(typeof(Bitmap))]
    [InlineData(typeof(Metafile))]
    [InlineData(typeof(Icon))]
    [InlineData(typeof(Font))]
    public void DrawingType_DeclaresSerializableAttribute(Type type)
    {
        // The legacy serializable marker is present on each drawing type, not just on Image.
        Assert.True(type.IsDefined(typeof(SerializableAttribute), inherit: false));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Icon_GetObjectData_PreservesSelectedSizeAndIconData(bool fromHandle)
    {
        // A file-backed icon preserves its original bytes and cached size; a handle-backed icon encodes its
        // native frame and discovers its size while saving.
        string path = Helpers.GetTestBitmapPath(MultiSizeIcon);
        Size selectedSize = new(16, 16);
        SerializationInfo info = CreateSerializationInfo(typeof(Icon));
        using Icon source = new(path, selectedSize);
        if (fromHandle)
        {
            using Icon borrowed = Icon.FromHandle(source.Handle);
            WriteObjectData(borrowed, info);
        }
        else
        {
            Assert.Equal(selectedSize, source.Size);
            WriteObjectData(source, info);
        }

        Dictionary<string, SerializationEntry> entries = GetEntries(info);
        Assert.Equal(2, entries.Count);
        Assert.Equal(typeof(Size), entries["IconSize"].ObjectType);
        Assert.Equal(selectedSize, Assert.IsType<Size>(entries["IconSize"].Value));
        Assert.Equal(typeof(byte[]), entries["IconData"].ObjectType);
        byte[] data = Assert.IsType<byte[]>(entries["IconData"].Value);
        if (!fromHandle)
        {
            Assert.Equal(File.ReadAllBytes(path), data);
        }

        using Icon restored = InvokeSerializationConstructor<Icon>(info);
        using Bitmap bitmap = Bitmap.FromHicon(restored.Handle);
        Assert.Equal(selectedSize, bitmap.Size);

        if (fromHandle)
        {
            using Bitmap expected = source.ToBitmap();
            using Bitmap actual = restored.ToBitmap();
            int opaquePixels = 0;
            for (int y = 0; y < expected.Height; y++)
            {
                for (int x = 0; x < expected.Width; x++)
                {
                    Color pixel = expected.GetPixel(x, y);
                    if (pixel.A == byte.MaxValue)
                    {
                        Assert.Equal(pixel, actual.GetPixel(x, y));
                        opaquePixels++;
                    }
                }
            }

            Assert.True(opaquePixels > 0);
        }
    }

    [Fact]
    public void Icon_GetObjectData_FileBackedIconWithUncachedSize_WritesEmptySize()
    {
        // Serializing the original ICO bytes does not populate the file-backed icon's lazy size cache.
        using Icon icon = new(Helpers.GetTestBitmapPath(MultiSizeIcon), new Size(16, 16));
        SerializationInfo info = CreateSerializationInfo(typeof(Icon));

        WriteObjectData(icon, info);

        Assert.Equal(Size.Empty, Assert.IsType<Size>(GetEntries(info)["IconSize"].Value));
    }

    [Theory]
    [InlineData("IconData")]
    [InlineData("IconSize")]
    public void Icon_SerializationConstructor_MissingField_ThrowsSerializationException(string missingField)
    {
        // Either missing field fails even when the other field contains valid icon metadata.
        SerializationInfo info = CreateSerializationInfo(typeof(Icon));
        if (missingField == "IconSize")
        {
            info.AddValue("IconData", File.ReadAllBytes(Helpers.GetTestBitmapPath(MultiSizeIcon)), typeof(byte[]));
        }
        else
        {
            info.AddValue("IconSize", new Size(16, 16), typeof(Size));
        }

        AssertMissingFieldThrows<Icon>(info);
    }

    [Fact]
    public void Font_GetObjectData_WritesExactFieldTypes()
    {
        // Inspect the declared types directly so SerializationInfo conversions cannot hide a schema change.
        using FontFamily family = FontFamily.GenericSansSerif;
        using Font font = new(family, 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        SerializationInfo info = CreateSerializationInfo(typeof(Font));
        WriteObjectData(font, info);

        Dictionary<string, SerializationEntry> entries = GetEntries(info);
        Assert.Equal(4, entries.Count);
        Assert.Equal(typeof(string), entries["Name"].ObjectType);
        Assert.Equal(typeof(float), entries["Size"].ObjectType);
        Assert.Equal(typeof(FontStyle), entries["Style"].ObjectType);
        Assert.Equal(typeof(GraphicsUnit), entries["Unit"].ObjectType);
    }

    [Theory]
    [InlineData("Name")]
    [InlineData("Size")]
    [InlineData("Style")]
    [InlineData("Unit")]
    public void Font_SerializationConstructor_MissingField_ThrowsSerializationException(string missingField)
    {
        // Each font field is required even when the other three fields describe a valid font.
        using FontFamily family = FontFamily.GenericSansSerif;
        SerializationInfo info = CreateSerializationInfo(typeof(Font));
        (string Name, object Value)[] fields =
        [
            ("Name", family.Name),
            ("Size", 10.5f),
            ("Style", FontStyle.Regular),
            ("Unit", GraphicsUnit.Pixel)
        ];

        foreach (var (name, value) in fields)
        {
            if (name != missingField)
            {
                info.AddValue(name, value);
            }
        }

        AssertMissingFieldThrows<Font>(info);
    }

#pragma warning disable SYSLIB0050 // Exercise the legacy metadata APIs without invoking a formatter.
    private static SerializationInfo CreateSerializationInfo(Type type) => new(type, new FormatterConverter());

    private static void WriteObjectData(ISerializable value, SerializationInfo info)
        => value.GetObjectData(info, default);
#pragma warning restore SYSLIB0050

    private static Dictionary<string, SerializationEntry> GetEntries(SerializationInfo info)
    {
        Dictionary<string, SerializationEntry> entries = [];
        foreach (SerializationEntry entry in info)
        {
            entries.Add(entry.Name, entry);
        }

        return entries;
    }

    private static void AssertMissingFieldThrows<T>(SerializationInfo info) where T : IDisposable
    {
        var exception = Assert.Throws<TargetInvocationException>(() =>
        {
            using T restored = InvokeSerializationConstructor<T>(info);
        });
        Assert.IsType<SerializationException>(exception.InnerException);
    }

    private static T InvokeSerializationConstructor<T>(SerializationInfo info)
    {
        ConstructorInfo? constructor = typeof(T).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            [typeof(SerializationInfo), typeof(StreamingContext)]);

        Assert.NotNull(constructor);
        return (T)constructor.Invoke([info, default(StreamingContext)]);
    }
}
