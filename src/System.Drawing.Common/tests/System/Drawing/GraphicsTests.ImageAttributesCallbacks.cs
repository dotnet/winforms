// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace System.Drawing.Tests;

public partial class GraphicsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawImage_IntegerPoints_AttributesAndCallbacks_RenderPixels(bool useAttributes)
    {
        // Attributes affect the rendered image with or without a continuing callback.
        Point[] points = [new(0, 0), new(8, 0), new(0, 8)];
        Rectangle sourceRectangle = new(0, 0, 8, 8);

        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, points, sourceRectangle, GraphicsUnit.Pixel, attributes),
            useAttributes);
        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, points, sourceRectangle, GraphicsUnit.Pixel, attributes, callback),
            useAttributes);
        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, points, sourceRectangle, GraphicsUnit.Pixel, attributes, callback, (int)data),
            useAttributes,
            callbackData: -1234567);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawImage_FloatPoints_AttributesAndCallbacks_RenderPixels(bool useAttributes)
    {
        // Floating-point overloads apply the same adjustment when a callback and signed data are supplied.
        PointF[] points = [new(0, 0), new(8, 0), new(0, 8)];
        RectangleF sourceRectangle = new(0, 0, 8, 8);

        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, points, sourceRectangle, GraphicsUnit.Pixel, attributes),
            useAttributes);
        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, points, sourceRectangle, GraphicsUnit.Pixel, attributes, callback),
            useAttributes);
        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, points, sourceRectangle, GraphicsUnit.Pixel, attributes, callback, (int)data),
            useAttributes,
            callbackData: -1234567);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawImage_IntegerRectangle_AttributesAndCallbacks_RenderPixels(bool useAttributes)
    {
        // Rectangle overloads preserve color adjustment when forwarding an optional callback and pointer-sized data.
        Rectangle destinationRectangle = new(0, 0, 8, 8);
        nint callbackData = IntPtr.Size == 8 ? new IntPtr(0x1234567887654321L) : 0x12345678;

        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, destinationRectangle, 0, 0, 8, 8, GraphicsUnit.Pixel, attributes),
            useAttributes);
        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, destinationRectangle, 0, 0, 8, 8, GraphicsUnit.Pixel, attributes, callback),
            useAttributes);
        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, destinationRectangle, 0, 0, 8, 8, GraphicsUnit.Pixel, attributes, callback, data),
            useAttributes,
            callbackData);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawImage_FloatRectangle_AttributesAndCallbacks_RenderPixels(bool useAttributes)
    {
        // Floating source coordinates must not lose attributes when forwarding a callback and pointer-sized data.
        Rectangle destinationRectangle = new(0, 0, 8, 8);
        nint callbackData = IntPtr.Size == 8 ? new IntPtr(0x1234567887654321L) : 0x12345678;

        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, destinationRectangle, 0f, 0f, 8f, 8f, GraphicsUnit.Pixel, attributes),
            useAttributes);
        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, destinationRectangle, 0f, 0f, 8f, 8f, GraphicsUnit.Pixel, attributes, callback),
            useAttributes);
        VerifyImageAttributesDraw(
            (graphics, image, attributes, callback, data) =>
                graphics.DrawImage(image, destinationRectangle, 0f, 0f, 8f, 8f, GraphicsUnit.Pixel, attributes, callback, data),
            useAttributes,
            callbackData);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawImage_UndecodedImage_ForwardsCallbackDataAndAppliesAttributes(bool useAttributes)
    {
        // An image loaded without validation is decoded during the draw, so GDI+ polls the callback
        // with the caller's data while the attributes still adjust the rendered colors.
        Point[] points = [new(0, 0), new(8, 0), new(0, 8)];
        PointF[] pointsF = [new(0, 0), new(8, 0), new(0, 8)];
        Rectangle destinationRectangle = new(0, 0, 8, 8);
        nint pointerData = IntPtr.Size == 8 ? new IntPtr(0x1234567887654321L) : 0x12345678;

        VerifyUndecodedImageDraw(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, points, new Rectangle(0, 0, 8, 8), GraphicsUnit.Pixel, attributes, callback),
            useAttributes,
            expectedData: 0);
        VerifyUndecodedImageDraw(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, points, new Rectangle(0, 0, 8, 8), GraphicsUnit.Pixel, attributes, callback, -1234567),
            useAttributes,
            expectedData: -1234567);
        VerifyUndecodedImageDraw(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, pointsF, new RectangleF(0, 0, 8, 8), GraphicsUnit.Pixel, attributes, callback),
            useAttributes,
            expectedData: 0);
        VerifyUndecodedImageDraw(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, pointsF, new RectangleF(0, 0, 8, 8), GraphicsUnit.Pixel, attributes, callback, -1234567),
            useAttributes,
            expectedData: -1234567);
        VerifyUndecodedImageDraw(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, destinationRectangle, 0, 0, 8, 8, GraphicsUnit.Pixel, attributes, callback),
            useAttributes,
            expectedData: 0);
        VerifyUndecodedImageDraw(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, destinationRectangle, 0, 0, 8, 8, GraphicsUnit.Pixel, attributes, callback, pointerData),
            useAttributes,
            pointerData);
        VerifyUndecodedImageDraw(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, destinationRectangle, 0f, 0f, 8f, 8f, GraphicsUnit.Pixel, attributes, callback),
            useAttributes,
            expectedData: 0);
        VerifyUndecodedImageDraw(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, destinationRectangle, 0f, 0f, 8f, 8f, GraphicsUnit.Pixel, attributes, callback, pointerData),
            useAttributes,
            pointerData);
    }

    [Fact]
    public void DrawImage_UndecodedImage_CallbackReturningTrueCancelsDraw()
    {
        // A callback that asks to stop while the image is being decoded aborts the draw,
        // surfaces an abort error, and leaves the destination untouched.
        Point[] points = [new(0, 0), new(8, 0), new(0, 8)];
        PointF[] pointsF = [new(0, 0), new(8, 0), new(0, 8)];
        Rectangle destinationRectangle = new(0, 0, 8, 8);
        nint pointerData = IntPtr.Size == 8 ? new IntPtr(0x1234567887654321L) : 0x12345678;

        VerifyUndecodedImageDrawCancelled(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, points, new Rectangle(0, 0, 8, 8), GraphicsUnit.Pixel, attributes, callback, -1234567),
            expectedData: -1234567);
        VerifyUndecodedImageDrawCancelled(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, pointsF, new RectangleF(0, 0, 8, 8), GraphicsUnit.Pixel, attributes, callback, -1234567),
            expectedData: -1234567);
        VerifyUndecodedImageDrawCancelled(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, destinationRectangle, 0, 0, 8, 8, GraphicsUnit.Pixel, attributes, callback, pointerData),
            pointerData);
        VerifyUndecodedImageDrawCancelled(
            (graphics, image, attributes, callback) =>
                graphics.DrawImage(image, destinationRectangle, 0f, 0f, 8f, 8f, GraphicsUnit.Pixel, attributes, callback, pointerData),
            pointerData);
    }

    private static MemoryStream CreateRedPngStream()
    {
        using Bitmap source = new(8, 8);
        using (Graphics sourceGraphics = Graphics.FromImage(source))
        {
            sourceGraphics.Clear(Color.Red);
        }

        MemoryStream stream = new();
        source.Save(stream, ImageFormat.Png);
        stream.Position = 0;
        return stream;
    }

    private static ImageAttributes CreateRedToBlueAttributes()
    {
        ImageAttributes attributes = new();
        attributes.SetColorMatrix(new ColorMatrix
        {
            Matrix00 = 0,
            Matrix02 = 1,
            Matrix20 = 1,
            Matrix22 = 0
        });

        return attributes;
    }

    private static void VerifyUndecodedImageDraw(
        Action<Graphics, Image, ImageAttributes?, Graphics.DrawImageAbort> draw,
        bool useAttributes,
        nint expectedData)
    {
        // Skipping validation keeps GDI+ from decoding the image until it is drawn.
        using MemoryStream stream = CreateRedPngStream();
        using Image image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false);
        using ImageAttributes attributes = CreateRedToBlueAttributes();
        using Bitmap destination = new(8, 8);

        List<nint> observedData = [];
        Graphics.DrawImageAbort callback = data =>
        {
            observedData.Add(data);
            return false;
        };

        using (Graphics graphics = Graphics.FromImage(destination))
        {
            draw(graphics, image, useAttributes ? attributes : null, callback);
        }

        Assert.NotEmpty(observedData);
        Assert.All(observedData, data => Assert.Equal(expectedData, data));

        int expectedColor = (useAttributes ? Color.Blue : Color.Red).ToArgb();
        for (int y = 0; y < destination.Height; y++)
        {
            for (int x = 0; x < destination.Width; x++)
            {
                Assert.Equal(expectedColor, destination.GetPixel(x, y).ToArgb());
            }
        }
    }

    private static void VerifyUndecodedImageDrawCancelled(
        Action<Graphics, Image, ImageAttributes?, Graphics.DrawImageAbort> draw,
        nint expectedData)
    {
        using MemoryStream stream = CreateRedPngStream();
        using Image image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false);
        using ImageAttributes attributes = CreateRedToBlueAttributes();
        using Bitmap destination = new(8, 8);

        List<nint> observedData = [];
        Graphics.DrawImageAbort callback = data =>
        {
            observedData.Add(data);
            return true;
        };

        using (Graphics graphics = Graphics.FromImage(destination))
        {
            graphics.Clear(Color.Green);
            ExternalException exception = Assert.Throws<ExternalException>(() => draw(graphics, image, attributes, callback));
            Assert.Equal(unchecked((int)0x80004004), exception.ErrorCode); // E_ABORT
        }

        // GDI+ decodes the whole image before compositing it, so aborting the decode leaves nothing to draw.
        Assert.NotEmpty(observedData);
        Assert.All(observedData, data => Assert.Equal(expectedData, data));

        for (int y = 0; y < destination.Height; y++)
        {
            for (int x = 0; x < destination.Width; x++)
            {
                Assert.Equal(Color.Green.ToArgb(), destination.GetPixel(x, y).ToArgb());
            }
        }
    }

    private static void VerifyImageAttributesDraw(
        Action<Graphics, Image, ImageAttributes?, Graphics.DrawImageAbort, nint> draw,
        bool useAttributes,
        nint callbackData = 0)
    {
        using Bitmap source = new(8, 8);
        using (Graphics sourceGraphics = Graphics.FromImage(source))
        {
            sourceGraphics.Clear(Color.Red);
        }

        using ImageAttributes attributes = CreateRedToBlueAttributes();

        using Bitmap destination = new(8, 8);
        List<nint> observedData = [];
        Graphics.DrawImageAbort callback = data =>
        {
            observedData.Add(data);
            return false;
        };

        using (Graphics graphics = Graphics.FromImage(destination))
        {
            draw(graphics, source, useAttributes ? attributes : null, callback, callbackData);
        }

        // An in-memory bitmap needs no decoding, so GDI+ may not poll the callback; check data only for calls it makes.
        Assert.All(observedData, data => Assert.Equal(callbackData, data));
        int expectedColor = (useAttributes ? Color.Blue : Color.Red).ToArgb();
        for (int y = 0; y < destination.Height; y++)
        {
            for (int x = 0; x < destination.Width; x++)
            {
                Assert.Equal(expectedColor, destination.GetPixel(x, y).ToArgb());
                Assert.Equal(Color.Red.ToArgb(), source.GetPixel(x, y).ToArgb());
            }
        }
    }
}
