// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace System.Drawing.Tests;

public partial class GraphicsTests
{
    [Theory]
    [InlineData(EmfType.EmfPlusOnly)]
    [InlineData(EmfType.EmfPlusDual)]
    public void AddMetafileComment_BinaryData_RecordsExactBytes(EmfType emfType)
    {
        // Binary comments retain their exact bytes and boundaries in a completed recording.
        byte[] first = [0x43, 0x6F, 0x6D, 0x00, 0x80, 0xFF, 0x21, 0x31];
        byte[] second = [0xA7, 0x00, 0x42, 0xFE];
        using Bitmap bitmap = new(16, 16);
        using Graphics graphics = Graphics.FromImage(bitmap);
        IntPtr hdc = graphics.GetHdc();
        Metafile metafile;
        try
        {
            metafile = new Metafile(hdc, new Rectangle(0, 0, 16, 16), MetafileFrameUnit.Pixel, emfType);
        }
        finally
        {
            graphics.ReleaseHdc(hdc);
        }

        using (metafile)
        {
            using (Graphics recording = Graphics.FromImage(metafile))
            {
                recording.AddMetafileComment(first);
                recording.AddMetafileComment(second);
            }

            List<byte[]> comments = [];
            graphics.EnumerateMetafile(metafile, Point.Empty, (recordType, flags, dataSize, data, _) =>
            {
                if (recordType == EmfPlusRecordType.Comment)
                {
                    byte[] copy = new byte[dataSize];
                    if (dataSize > 0)
                    {
                        Marshal.Copy(data, copy, 0, dataSize);
                    }

                    comments.Add(copy);
                }

                return true;
            });

            Assert.Collection(
                comments,
                comment => Assert.Equal(first, comment),
                comment => Assert.Equal(second, comment));
        }
    }

    [Fact]
    public void AddMetafileComment_NullData_ThrowsArgumentNullException()
    {
        // Null is rejected by the managed guard before the target reaches GDI+.
        using Bitmap bitmap = new(16, 16);
        using Graphics graphics = Graphics.FromImage(bitmap);

        AssertExtensions.Throws<ArgumentNullException>("data", () => graphics.AddMetafileComment(null));
    }

    [Theory]
    [InlineData(EmfType.EmfPlusOnly)]
    [InlineData(EmfType.EmfPlusDual)]
    public void AddMetafileComment_EmptyData_ThrowsArgumentException(EmfType emfType)
    {
        // Empty data pins to a null pointer and is rejected even on a recording target.
        using Bitmap bitmap = new(16, 16);
        using Graphics graphics = Graphics.FromImage(bitmap);
        IntPtr hdc = graphics.GetHdc();
        Metafile metafile;
        try
        {
            metafile = new Metafile(hdc, new Rectangle(0, 0, 16, 16), MetafileFrameUnit.Pixel, emfType);
        }
        finally
        {
            graphics.ReleaseHdc(hdc);
        }

        using (metafile)
        using (Graphics recording = Graphics.FromImage(metafile))
        {
            AssertExtensions.Throws<ArgumentException>(null, () => recording.AddMetafileComment([]));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddMetafileComment_BitmapTarget_ThrowsArgumentException(bool empty)
    {
        // Raster graphics cannot record comments, regardless of whether the payload is empty.
        using Bitmap bitmap = new(16, 16);
        using Graphics graphics = Graphics.FromImage(bitmap);
        byte[] data = empty ? [] : [0x43, 0x00, 0xFF];

        AssertExtensions.Throws<ArgumentException>(null, () => graphics.AddMetafileComment(data));
    }
}
