// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;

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

        using ImageAttributes attributes = new();
        attributes.SetColorMatrix(new ColorMatrix
        {
            Matrix00 = 0,
            Matrix02 = 1,
            Matrix20 = 1,
            Matrix22 = 0
        });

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

        // GDI+ need not invoke the callback for a bitmap; check data only for calls it actually makes.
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
