// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Windows.Forms.Design;
using System.Windows.Forms.TestUtilities;
using Moq;

namespace System.Drawing.Design.Tests;

public class FontNameEditorTests
{
    private readonly ITypeDescriptorContext _typeDescriptorContext;

    public FontNameEditorTests()
    {
        _typeDescriptorContext = new Mock<ITypeDescriptorContext>(MockBehavior.Strict).Object;
    }

    [Fact]
    public void FontNameEditor_Ctor_Default()
    {
        FontNameEditor editor = new();
        Assert.False(editor.IsDropDownResizable);
    }

    public static IEnumerable<TheoryDataRow<object>> EditValue_TestData()
    {
        yield return new(null);
        yield return new("value");
        yield return new(new object());
    }

    [Theory]
    [MemberData(nameof(EditValue_TestData))]
    public void FontNameEditor_EditValue_ValidProvider_ReturnsValue(object value)
    {
        FontNameEditor editor = new();
        Mock<IWindowsFormsEditorService> mockEditorService = new(MockBehavior.Strict);
        Mock<IServiceProvider> mockServiceProvider = new(MockBehavior.Strict);
        mockServiceProvider
            .Setup(p => p.GetService(typeof(IWindowsFormsEditorService)))
            .Returns(mockEditorService.Object)
            .Verifiable();
        Assert.Same(value, editor.EditValue(null, mockServiceProvider.Object, value));
        mockServiceProvider.Verify(p => p.GetService(typeof(IWindowsFormsEditorService)), Times.Never());

        // Edit again.
        Assert.Same(value, editor.EditValue(null, mockServiceProvider.Object, value));
        mockServiceProvider.Verify(p => p.GetService(typeof(IWindowsFormsEditorService)), Times.Never());
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetEditValueInvalidProviderTestData))]
    public void FontNameEditor_EditValue_InvalidProvider_ReturnsValue(IServiceProvider provider, object value)
    {
        FontNameEditor editor = new();
        Assert.Same(value, editor.EditValue(null, provider, value));
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void FontNameEditor_GetEditStyle_Invoke_ReturnsNone(ITypeDescriptorContext context)
    {
        FontNameEditor editor = new();
        Assert.Equal(UITypeEditorEditStyle.None, editor.GetEditStyle(context));
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void FontNameEditor_GetPaintValueSupported_Invoke_ReturnsTrue(ITypeDescriptorContext context)
    {
        FontNameEditor editor = new();
        Assert.True(editor.GetPaintValueSupported(context));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\t")]
    public void FontNameEditor_PaintValue_ReturnsEarly_InvalidPaintValueEventArgsValue(string fontName)
    {
        PaintValueEventArgs e;
        using (Bitmap bitmap = new(1, 1))
        {
            using var g = Graphics.FromImage(bitmap);
            e = new PaintValueEventArgs(_typeDescriptorContext, fontName, g, Rectangle.Empty);
        }

        // assert by the virtue of calling the method
        // if the implementation is incorrect, having disposed of the Graphics object
        // we would received an AE attempting to call e.Graphics.FillRectangle()
        FontNameEditor editor = new();
        editor.PaintValue(e);
    }

    [Fact]
    public void FontNameEditor_PaintValue_AvailableFamily_RendersPreview()
    {
        // An available family paints both the preview background and a sample of its text.
        using FontFamily family = FontFamily.GenericSansSerif;
        using Bitmap bitmap = new(160, 80);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Bitmap expected = new(bitmap.Width, bitmap.Height);
        using Graphics expectedGraphics = Graphics.FromImage(expected);
        graphics.PageUnit = GraphicsUnit.Pixel;
        expectedGraphics.PageUnit = GraphicsUnit.Pixel;
        graphics.Clear(Color.Transparent);
        expectedGraphics.Clear(Color.Transparent);
        Rectangle bounds = new(8, 8, 144, 64);
        PaintValueEventArgs e = new(_typeDescriptorContext, family.Name, graphics, bounds);

        FontStyle[] styles = [FontStyle.Regular, FontStyle.Italic, FontStyle.Bold, FontStyle.Bold | FontStyle.Italic];
        FontStyle style = styles.First(family.IsStyleAvailable);
        using Font font = new(family, bounds.Height / 1.5f, style, GraphicsUnit.Pixel);
        using StringFormat format = new(StringFormatFlags.NoWrap | StringFormatFlags.NoFontFallback)
        {
            LineAlignment = StringAlignment.Far
        };
        expectedGraphics.FillRectangle(SystemBrushes.ActiveCaption, bounds);
        expectedGraphics.DrawString("abcd", font, SystemBrushes.ActiveCaptionText, bounds, format);

        FontNameEditor editor = new();
        editor.PaintValue(e);

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Assert.Equal(expected.GetPixel(x, y).ToArgb(), bitmap.GetPixel(x, y).ToArgb());
            }
        }
    }

    [Fact]
    public void FontNameEditor_PaintValue_UnavailableFamily_LeavesBitmapUnchanged()
    {
        // An unavailable family leaves the existing preview untouched instead of drawing a fallback.
        using Bitmap bitmap = new(32, 24);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.Clear(Color.Transparent);
        Color originalPixel = bitmap.GetPixel(0, 0);
        Assert.Equal(0, originalPixel.A);
        string fontName = $"Missing{Guid.NewGuid():N}"[..24];
        Assert.Throws<ArgumentException>(() =>
        {
            using FontFamily family = new(fontName);
        });

        PaintValueEventArgs e = new(_typeDescriptorContext, fontName, graphics, new Rectangle(4, 4, 24, 16));

        FontNameEditor editor = new();
        editor.PaintValue(e);

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Assert.Equal(originalPixel.ToArgb(), bitmap.GetPixel(x, y).ToArgb());
            }
        }
    }
}
