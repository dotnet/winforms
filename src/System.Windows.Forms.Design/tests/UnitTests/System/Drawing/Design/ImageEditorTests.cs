// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing.Imaging;
using System.Windows.Forms.TestUtilities;

namespace System.Drawing.Design.Tests;

public class ImageEditorTests
{
    [Fact]
    public void ImageEditor_Ctor_Default()
    {
        ImageEditor editor = new();
        Assert.False(editor.IsDropDownResizable);
    }

    public static IEnumerable<TheoryDataRow<string[], string, string>> CreateExtensionsString_TestData()
    {
        yield return new(null, ",", null);
        yield return new(Array.Empty<string>(), ",", null);
        yield return new(new string[] { "a", "b", "c" }, ",", "*.a,*.b,*.c");
        yield return new(new string[] { "a", "b", "c" }, "", "*.a*.b*.c");
        yield return new(new string[] { "a", "b", "c" }, null, "*.a*.b*.c");
        yield return new(new string[] { null, null, null }, ",", "");
        yield return new(new string[] { string.Empty, string.Empty, string.Empty }, ",", "");

        // A single extension has no separator, and empty entries before or between valid
        // extensions are skipped without leaving doubled separators.
        yield return new(new string[] { "png" }, ",", "*.png");
        yield return new(new string[] { null, "a", "b" }, ",", "*.a,*.b");
        yield return new(new string[] { string.Empty, "a" }, ";", "*.a");
        yield return new(new string[] { "a", null, "b" }, ";", "*.a;*.b");
        yield return new(new string[] { "a", string.Empty, string.Empty, "b" }, ",", "*.a,*.b");

        // Multi-character separators are inserted verbatim.
        yield return new(new string[] { "a", "b" }, "; ", "*.a; *.b");
    }

    [Theory]
    [MemberData(nameof(CreateExtensionsString_TestData))]
    public void ImageEditor_CreateExtensionsString_Invoke_ReturnsExpected(string[] extensions, string sep, string expected)
    {
        Assert.Equal(expected, SubImageEditor.CreateExtensionsString(extensions, sep));
    }

    [Fact]
    public void ImageEditor_CreateFilterEntry_Invoke_CallsGetExtensionsOnce()
    {
        CustomGetImageExtendersEditor editor = new()
        {
            GetImageExtendersResult = [typeof(PublicImageEditor), typeof(PrivateImageEditor)]
        };
        Assert.Equal("CustomGetImageExtendersEditor(*.PublicImageEditor,*.PrivateImageEditor)|*.PublicImageEditor;*.PrivateImageEditor", SubImageEditor.CreateFilterEntry(editor));
        Assert.Equal(1, editor.GetImageExtendersCallCount);
    }

    [Fact]
    public void ImageEditor_CreateFilterEntry_SubclassContributesExtensions_ReturnsExpected()
    {
        // A subclass that supplies its own description and extensions produces a filter entry
        // with a comma-joined display list and a semicolon-joined pattern list.
        CustomExtensionsImageEditor editor = new()
        {
            Description = "Custom images",
            Extensions = ["abc", "def", "ghi"]
        };

        Assert.Equal("Custom images(*.abc,*.def,*.ghi)|*.abc;*.def;*.ghi", SubImageEditor.CreateFilterEntry(editor));
    }

    [Fact]
    public void ImageEditor_CreateFilterEntry_SubclassContributesNoExtensions_ReturnsEmptyPatterns()
    {
        // A subclass that supplies no extensions still produces a well-formed entry with empty patterns.
        CustomExtensionsImageEditor editor = new()
        {
            Description = "Nothing",
            Extensions = []
        };

        Assert.Equal("Nothing()|", SubImageEditor.CreateFilterEntry(editor));
    }

    [Fact]
    public void ImageEditor_CreateFilterEntry_NullE_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("e", () => SubImageEditor.CreateFilterEntry(null));
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetEditValueInvalidProviderTestData))]
    public void ImageEditor_EditValue_InvalidProvider_ReturnsValue(IServiceProvider provider, object value)
    {
        ImageEditor editor = new();
        Assert.Same(value, editor.EditValue(null, provider, value));
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void ImageEditor_GetEditStyle_Invoke_ReturnsModal(ITypeDescriptorContext context)
    {
        ImageEditor editor = new();
        Assert.Equal(UITypeEditorEditStyle.Modal, editor.GetEditStyle(context));
    }

    [Fact]
    public void ImageEditor_GetExtensions_InvokeDefault_ReturnsExpected()
    {
        SubImageEditor editor = new();
        string[] extensions = editor.GetExtensions();
        Assert.Equal(new string[] { "bmp", "gif", "jpg", "jpeg", "png", "ico", "emf", "wmf" }, extensions);
        Assert.NotSame(extensions, editor.GetExtensions());
    }

    [Fact]
    public void ImageEditor_GetExtensions_InvokeCustom_CallsGetImageExtendersOnce()
    {
        CustomGetImageExtendersEditor editor = new()
        {
            GetImageExtendersResult = [typeof(PublicImageEditor), typeof(PrivateImageEditor), typeof(ImageEditor), typeof(NullExtensionsImageEditor)]
        };
        Assert.Equal(new string[] { "PublicImageEditor", "PrivateImageEditor" }, editor.GetExtensions());
        Assert.Equal(1, editor.GetImageExtendersCallCount);
    }

    [Fact]
    public void ImageEditor_GetExtensions_InvokeInvalid_ReturnsExpected()
    {
        CustomGetImageExtendersEditor editor = new()
        {
            GetImageExtendersResult = [typeof(object), null]
        };
        Assert.Empty(editor.GetExtensions());
        Assert.Equal(1, editor.GetImageExtendersCallCount);
    }

    [Fact]
    public void ImageEditor_GetFileDialogDescription_Invoke_ReturnsExpected()
    {
        SubImageEditor editor = new();
        Assert.Equal("All image files", editor.GetFileDialogDescription());
    }

    [Fact]
    public void ImageEditor_GetImageExtenders_Invoke_ReturnsExpected()
    {
        SubImageEditor editor = new();
        Type[] extenders = editor.GetImageExtenders();
        Assert.Equal([typeof(BitmapEditor), typeof(MetafileEditor)], extenders);
        Assert.Same(extenders, editor.GetImageExtenders());
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void ImageEditor_GetPaintValueSupported_Invoke_ReturnsTrue(ITypeDescriptorContext context)
    {
        ImageEditor editor = new();
        Assert.True(editor.GetPaintValueSupported(context));
    }

    [Fact]
    public void ImageEditor_LoadFromStream_BitmapStream_ReturnsExpected()
    {
        SubImageEditor editor = new();
        using MemoryStream stream = new();
        using Bitmap image = new(10, 10);
        image.Save(stream, ImageFormat.Bmp);
        stream.Position = 0;
        Bitmap result = Assert.IsType<Bitmap>(editor.LoadFromStream(stream));
        Assert.Equal(new Size(10, 10), result.Size);

        using MemoryStream resultStream = new();
        result.Save(resultStream, ImageFormat.Bmp);
        Assert.Equal(stream.Length, resultStream.Length);
    }

    [Fact]
    public void ImageEditor_LoadFromStream_MetafileStream_ThrowsArgumentException()
    {
        SubImageEditor editor = new();
        using Stream stream = File.OpenRead("Resources/telescope_01.wmf");
        Assert.Throws<ArgumentException>(() => editor.LoadFromStream(stream));
    }

    [Fact]
    public void ImageEditor_LoadFromStream_StreamWithPrefix_DecodesFromCurrentPosition()
    {
        // Decoding starts at the caller's current stream position, so leading bytes before it are ignored.
        SubImageEditor editor = new();
        byte[] imageBytes = CreatePatternBitmapBytes();
        using MemoryStream stream = new();
        stream.Write([0x01, 0x02, 0x03, 0x04, 0x05]);
        stream.Write(imageBytes);
        stream.Position = 5;

        using Image result = editor.LoadFromStream(stream);

        AssertPatternBitmap(Assert.IsType<Bitmap>(result));
        Assert.Equal(stream.Length, stream.Position);
    }

    [Fact]
    public void ImageEditor_LoadFromStream_CallerStreamOverwrittenAndDisposed_ImageRemainsUsable()
    {
        // The loaded image owns a private copy of the data, so overwriting and closing the
        // caller's stream afterwards does not affect the image. A two-page TIFF is used because
        // selecting its second page makes GDI+ read the image's source again after the load.
        SubImageEditor editor = new();
        byte[] imageBytes = CreateTwoPageTiffBytes(Color.Red, Color.Blue);
        MemoryStream stream = new();
        stream.Write(imageBytes);
        stream.Position = 0;

        using Image result = editor.LoadFromStream(stream);

        stream.Position = 0;
        stream.Write(new byte[imageBytes.Length]);
        stream.Dispose();

        Bitmap bitmap = Assert.IsType<Bitmap>(result);
        Assert.Equal(2, bitmap.GetFrameCount(FrameDimension.Page));
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(1, 1).ToArgb());

        bitmap.SelectActiveFrame(FrameDimension.Page, 1);
        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(1, 1).ToArgb());

        bitmap.SelectActiveFrame(FrameDimension.Page, 0);
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(1, 1).ToArgb());
    }

    public static IEnumerable<TheoryDataRow<byte[]>> LoadFromStream_InvalidData_TestData()
    {
        yield return new(Array.Empty<byte>());
        yield return new("not an image"u8.ToArray());
    }

    [Theory]
    [MemberData(nameof(LoadFromStream_InvalidData_TestData))]
    public void ImageEditor_LoadFromStream_InvalidData_ThrowsArgumentException(byte[] data)
    {
        // Empty or malformed image data is rejected rather than producing an image.
        SubImageEditor editor = new();
        using MemoryStream stream = new(data);
        Assert.Throws<ArgumentException>(() => editor.LoadFromStream(stream));
    }

    [Fact]
    public void ImageEditor_LoadFromStream_StreamPositionedAtEnd_ThrowsArgumentException()
    {
        // A valid image stream that has already been read to the end leaves nothing to decode.
        SubImageEditor editor = new();
        using MemoryStream stream = new();
        stream.Write(CreatePatternBitmapBytes());

        Assert.Equal(stream.Length, stream.Position);
        Assert.Throws<ArgumentException>(() => editor.LoadFromStream(stream));
    }

    [Fact]
    public void ImageEditor_LoadFromStream_NullStream_ThrowsArgumentNullException()
    {
        SubImageEditor editor = new();
        Assert.Throws<ArgumentNullException>("stream", () => editor.LoadFromStream(null));
    }

    [Fact]
    public void ImageEditor_PaintValue_Invoke_Success()
    {
        ImageEditor editor = new();
        using Bitmap image = new(10, 10);
        using Bitmap otherImage = new(3, 2);
        using Graphics graphics = Graphics.FromImage(image);
        otherImage.SetPixel(0, 0, Color.Red);
        otherImage.SetPixel(1, 0, Color.Red);
        otherImage.SetPixel(2, 0, Color.Red);
        otherImage.SetPixel(0, 1, Color.Red);
        otherImage.SetPixel(1, 1, Color.Red);
        otherImage.SetPixel(2, 1, Color.Red);

        PaintValueEventArgs e = new(null, otherImage, graphics, new Rectangle(1, 2, 3, 4));
        editor.PaintValue(e);
    }

    public static IEnumerable<TheoryDataRow<object>> PaintValue_InvalidArgsValue_TestData()
    {
        yield return new(null);
        yield return new(new object());
    }

    [Theory]
    [MemberData(nameof(PaintValue_InvalidArgsValue_TestData))]
    public void ImageEditor_PaintValue_InvalidArgsValue_Nop(object value)
    {
        ImageEditor editor = new();
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        PaintValueEventArgs e = new(null, value, graphics, new Rectangle(1, 2, 3, 4));
        editor.PaintValue(e);
    }

    [Fact]
    public void ImageEditor_PaintValue_NullE_Nop()
    {
        ImageEditor editor = new();
        editor.PaintValue(null);
    }

    private static byte[] CreatePatternBitmapBytes()
    {
        using Bitmap bitmap = new(2, 2);
        bitmap.SetPixel(0, 0, Color.Red);
        bitmap.SetPixel(1, 0, Color.Lime);
        bitmap.SetPixel(0, 1, Color.Blue);
        bitmap.SetPixel(1, 1, Color.White);
        using MemoryStream stream = new();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static void AssertPatternBitmap(Bitmap bitmap)
    {
        Assert.Equal(new Size(2, 2), bitmap.Size);
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.Lime.ToArgb(), bitmap.GetPixel(1, 0).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(0, 1).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bitmap.GetPixel(1, 1).ToArgb());
    }

    private static byte[] CreateTwoPageTiffBytes(Color first, Color second)
    {
        ImageCodecInfo tiffEncoder = ImageCodecInfo.GetImageEncoders().Single(codec => codec.FormatID == ImageFormat.Tiff.Guid);
        using Bitmap firstPage = CreateSolidBitmap(first);
        using Bitmap secondPage = CreateSolidBitmap(second);
        using MemoryStream stream = new();

        using (EncoderParameters parameters = CreateSaveFlag(EncoderValue.MultiFrame))
        {
            firstPage.Save(stream, tiffEncoder, parameters);
        }

        using (EncoderParameters parameters = CreateSaveFlag(EncoderValue.FrameDimensionPage))
        {
            firstPage.SaveAdd(secondPage, parameters);
        }

        using (EncoderParameters parameters = CreateSaveFlag(EncoderValue.Flush))
        {
            firstPage.SaveAdd(parameters);
        }

        return stream.ToArray();
    }

    private static EncoderParameters CreateSaveFlag(EncoderValue value)
    {
        EncoderParameters parameters = new(1);
        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.SaveFlag, (long)value);
        return parameters;
    }

    private static Bitmap CreateSolidBitmap(Color color)
    {
        Bitmap bitmap = new(2, 2, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(color);
        return bitmap;
    }

    private class CustomExtensionsImageEditor : ImageEditor
    {
        public string Description { get; set; }

        public string[] Extensions { get; set; }

        protected override string GetFileDialogDescription() => Description;

        protected override string[] GetExtensions() => Extensions;
    }

    private class SubImageEditor : ImageEditor
    {
        public static new string CreateExtensionsString(string[] extensions, string sep)
        {
            return ImageEditor.CreateExtensionsString(extensions, sep);
        }

        public static new string CreateFilterEntry(ImageEditor e)
        {
            return ImageEditor.CreateFilterEntry(e);
        }

        public new string[] GetExtensions() => base.GetExtensions();

        public new string GetFileDialogDescription() => base.GetFileDialogDescription();

        public new Type[] GetImageExtenders() => base.GetImageExtenders();

        public new Image LoadFromStream(Stream stream) => base.LoadFromStream(stream);
    }

    private class CustomGetImageExtendersEditor : ImageEditor
    {
        public int GetImageExtendersCallCount { get; set; }

        public Type[] GetImageExtendersResult { get; set; }

        public new string[] GetExtensions() => base.GetExtensions();

        protected override string GetFileDialogDescription() => "CustomGetImageExtendersEditor";

        protected override Type[] GetImageExtenders()
        {
            GetImageExtendersCallCount++;
            return GetImageExtendersResult;
        }
    }

    private class PublicImageEditor : ImageEditor
    {
        public PublicImageEditor()
        {
        }

        protected override string[] GetExtensions() => ["PublicImageEditor"];
    }

    private class PrivateImageEditor : ImageEditor
    {
        private PrivateImageEditor()
        {
        }

        protected override string[] GetExtensions() => ["PrivateImageEditor"];
    }

    private class NullExtensionsImageEditor : ImageEditor
    {
        public NullExtensionsImageEditor()
        {
        }

        protected override string[] GetExtensions() => null;
    }
}
