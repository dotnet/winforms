// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// Copyright (C) 2005-2006 Novell, Inc (http://www.novell.com)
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

using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace System.Drawing.Imaging.Tests;

public class MetafileTests
{
    private const string WmfFile = "telescope_01.wmf";
    private const string BmpFile = "bitmap_173x183_indexed_8bit.bmp";

    // Size of the EMF+ header record: a 12-byte record header followed by 16 bytes of data.
    private const int EmfPlusHeaderSize = 28;

    // Size of the Aldus placeable header that precedes the standard WMF header in a placeable WMF file.
    private const int PlaceableHeaderSize = 22;

    // EMR_GDICOMMENT record type, the "EMF+" comment signature and the EMF+ header flag that marks display data.
    private const int EmrGdiComment = 70;
    private const int EmfPlusSignature = 0x2B464D45;
    private const int EmfPlusDisplayFlag = 1;

    private readonly Rectangle _rectangle = new(0, 0, 64, 64);
    private readonly RectangleF _rectangleF = new(0, 0, 64, 64);

    [Fact]
    public void Ctor_IntPtrZero_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(IntPtr.Zero, false));
    }

    [Fact]
    public void Ctor_IntPtrToWmf_ThrowsExternalException()
    {
        using Metafile metafile = new(GetPath(WmfFile));
        Assert.Throws<ExternalException>(() => new Metafile(metafile.GetHenhmetafile(), false));
    }

    [Fact]
    public void Ctor_String_Success()
    {
        using Metafile metafile = new(GetPath(WmfFile));
        AssertMetafile(metafile);
    }

    [Fact]
    public void Ctor_Bitmap_ThrowsExternalException()
    {
        Assert.Throws<ExternalException>(() => new Metafile(GetPath(BmpFile)));
    }

    [Fact]
    public void Ctor_NullString_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("path", () => new Metafile((string)null));
    }

    [Fact]
    public void Ctor_InvalidPath_ThrowsExternalException()
    {
        Assert.Throws<ExternalException>(() => new Metafile("fileNotExist"));
    }

    public static IEnumerable<TheoryDataRow<string>> InvalidPath_TestData()
    {
        yield return new(new string('a', 261));
        yield return new(@"fileNo*-//\\#@(found");
        yield return new(string.Empty);
    }

    [Theory]
    [InlineData("bad\0name")]
    [InlineData("")]
    public void Ctor_InvalidPath_ThrowsArgumentException(string path)
    {
        AssertExtensions.Throws<ArgumentException>("path", null, () => new Metafile(path));
    }

    [Fact]
    public void Ctor_Stream_Success()
    {
        using FileStream stream = File.OpenRead(GetPath(WmfFile));
        using Metafile metafile = new(stream);
        AssertMetafile(metafile);
    }

    [Fact]
    public void Ctor_NullStream_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentNullException, ArgumentException>("stream", null, () => new Metafile((Stream)null));
    }

    [Fact]
    public void Ctor_EmptyStream_ThrowsExternalException()
    {
        using MemoryStream stream = new();
        Assert.Throws<ExternalException>(() => new Metafile(stream));
    }

    public static IEnumerable<TheoryDataRow<EmfType>> EmfType_TestData()
    {
        yield return new(EmfType.EmfOnly);
        yield return new(EmfType.EmfPlusDual);
        yield return new(EmfType.EmfPlusOnly);
    }

    [Theory]
    [MemberData(nameof(EmfType_TestData))]
    public void Ctor_IntPtrEmfType_Success(EmfType emfType)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using Metafile metafile = new(g.GetHdc(), emfType);
        AssertMetafileIsBlank(metafile);
        AssertEmfType(metafile.GetMetafileHeader(), emfType);
    }

    public static IEnumerable<TheoryDataRow<EmfType>> EmfType_Invalid_TestData()
    {
        yield return new(EmfType.EmfOnly - 1);
        yield return new(EmfType.EmfPlusDual + 1);
        yield return new((EmfType)int.MaxValue);
        yield return new((EmfType)int.MinValue);
    }

    [Theory]
    [MemberData(nameof(EmfType_Invalid_TestData))]
    public void Ctor_IntPtrInvalidEmfType_ThrowsArgumentException(EmfType emfType)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(g.GetHdc(), emfType));
    }

    [Fact]
    public void Ctor_NullEmfType_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile((IntPtr)null, EmfType.EmfOnly));
    }

    [Fact]
    public void Ctor_ZeroPointerEmfType_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(IntPtr.Zero, EmfType.EmfOnly));
    }

    public static IEnumerable<TheoryDataRow<string?>> Description_TestData()
    {
        yield return new(null);
        yield return new("description");
    }

    [Theory]
    [MemberData(nameof(Description_TestData))]
    public void Ctor_IntPtrEmfTypeString_Success(string? description)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using Metafile metafile = new(g.GetHdc(), EmfType.EmfOnly, description);
        AssertMetafileIsBlank(metafile);
    }

    [Theory]
    [MemberData(nameof(InvalidPath_TestData))]
    public void Ctor_ZeroPointerEmfTypeInvalidString_ThrowsArgumentException(string description)
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(IntPtr.Zero, EmfType.EmfOnly, description));
    }

    [Fact]
    public void Ctor_IntPtrRectangleF_Success()
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using Metafile metafile = new(g.GetHdc(), _rectangleF);
        AssertMetafileIsBlank(metafile);
    }

    public static IEnumerable<TheoryDataRow<MetafileFrameUnit>> MetafileFrameUnit_TestData()
    {
        yield return new(MetafileFrameUnit.Pixel);
        yield return new(MetafileFrameUnit.Point);
        yield return new(MetafileFrameUnit.Inch);
        yield return new(MetafileFrameUnit.Document);
        yield return new(MetafileFrameUnit.Millimeter);
        yield return new(MetafileFrameUnit.GdiCompatible);
    }

    [Theory]
    [MemberData(nameof(MetafileFrameUnit_TestData))]
    public void Ctor_IntPtrRectangleFMetafileFrameUnit_Success(MetafileFrameUnit frameUnit)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using Metafile metafile = new(g.GetHdc(), _rectangleF, frameUnit);
        AssertMetafileIsBlank(metafile);
    }

    [Theory]
    [MemberData(nameof(EmfType_TestData))]
    public void Ctor_IntPtrRectangleFMetafileFrameUnitEmfType_Success(EmfType emfType)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using Metafile metafile = new(g.GetHdc(), _rectangleF, MetafileFrameUnit.Pixel, emfType);
        AssertMetafileIsBlank(metafile);
        AssertEmfType(metafile.GetMetafileHeader(), emfType);
    }

    [Theory]
    [MemberData(nameof(Description_TestData))]
    public void Ctor_IntPtrRectangleFMetafileFrameUnitEmfTypeString_Success(string? description)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using Metafile metafile = new(g.GetHdc(), _rectangleF, MetafileFrameUnit.Pixel, EmfType.EmfOnly, description);
        AssertMetafileIsBlank(metafile);
    }

    [Fact]
    public void Ctor_IntPtrRectangle_Success()
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using Metafile metafile = new(g.GetHdc(), _rectangle);
        AssertMetafileIsBlank(metafile);
    }

    [Theory]
    [MemberData(nameof(MetafileFrameUnit_TestData))]
    public void Ctor_IntPtrRectangleMetafileFrameUnit_Success(MetafileFrameUnit frameUnit)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using Metafile metafile = new(g.GetHdc(), _rectangle, frameUnit);
        AssertMetafileIsBlank(metafile);
    }

    [Theory]
    [MemberData(nameof(EmfType_TestData))]
    public void Ctor_IntPtrRectangleMetafileFrameUnitEmfType_Success(EmfType emfType)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using Metafile metafile = new(g.GetHdc(), _rectangle, MetafileFrameUnit.Pixel, emfType);
        AssertMetafileIsBlank(metafile);
        AssertEmfType(metafile.GetMetafileHeader(), emfType);
    }

    [Theory]
    [MemberData(nameof(Description_TestData))]
    public void Ctor_IntPtrRectangleMetafileFrameUnitEmfTypeString_Success(string? description)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using Metafile metafile = new(g.GetHdc(), _rectangle, MetafileFrameUnit.Pixel, EmfType.EmfOnly, description);
        AssertMetafileIsBlank(metafile);
    }

    [Fact]
    public void Ctor_IntPtrZeroI_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(IntPtr.Zero, _rectangleF));
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(IntPtr.Zero, _rectangleF, MetafileFrameUnit.Pixel));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(IntPtr.Zero, _rectangleF, MetafileFrameUnit.Pixel, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(IntPtr.Zero, _rectangleF, MetafileFrameUnit.Pixel, EmfType.EmfOnly, "description"));

        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(IntPtr.Zero, _rectangle));
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(IntPtr.Zero, _rectangle, MetafileFrameUnit.Pixel));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(IntPtr.Zero, _rectangle, MetafileFrameUnit.Pixel, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(IntPtr.Zero, _rectangle, MetafileFrameUnit.Pixel, EmfType.EmfOnly, "description"));
    }

    public static IEnumerable<TheoryDataRow<MetafileFrameUnit>> MetafileFrameUnit_Invalid_TestData()
    {
        yield return new(MetafileFrameUnit.Pixel - 1);
        yield return new(MetafileFrameUnit.GdiCompatible + 1);
        yield return new((MetafileFrameUnit)int.MaxValue);
        yield return new((MetafileFrameUnit)int.MinValue);
    }

    [Theory]
    [MemberData(nameof(MetafileFrameUnit_Invalid_TestData))]
    public void Ctor_InvalidMetafileFrameUnit_ThrowsArgumentException(MetafileFrameUnit farameUnit)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(referenceHdc, _rectangleF, farameUnit));
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(referenceHdc, _rectangleF, farameUnit, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(referenceHdc, _rectangleF, farameUnit, EmfType.EmfOnly, "description"));

        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(referenceHdc, _rectangle, farameUnit));
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(referenceHdc, _rectangle, farameUnit, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(referenceHdc, _rectangle, farameUnit, EmfType.EmfOnly, "description"));
    }

    [Theory]
    [MemberData(nameof(EmfType_Invalid_TestData))]
    public void Ctor_InvalidEmfType_ThrowsArgumentException(EmfType emfType)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, emfType));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, emfType, "description"));

        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(referenceHdc, _rectangle, MetafileFrameUnit.GdiCompatible, emfType));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(referenceHdc, _rectangle, MetafileFrameUnit.GdiCompatible, emfType, "description"));
    }

    [Fact]
    public void Ctor_StringIntPtr_Success()
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(fileName, g.GetHdc()))
        {
            AssertMetafileIsBlank(metafile);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Theory]
    [MemberData(nameof(EmfType_TestData))]
    public void Ctor_StringIntPtrEmfType_Success(EmfType emfType)
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(fileName, g.GetHdc(), emfType))
        {
            AssertMetafileIsBlank(metafile);
            AssertEmfType(metafile.GetMetafileHeader(), emfType);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Theory]
    [MemberData(nameof(Description_TestData))]
    public void Ctor_StringIntPtrEmfTypeDescription_Success(string? description)
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(fileName, g.GetHdc(), EmfType.EmfPlusDual, description))
        {
            AssertMetafileIsBlank(metafile);
            AssertEmfType(metafile.GetMetafileHeader(), EmfType.EmfPlusDual);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Fact]
    public void Ctor_IntPtrZeroII_ThrowsArgumentException()
    {
        string fileName = GetPath("newTestImage.wmf");
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, IntPtr.Zero));
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, IntPtr.Zero, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, IntPtr.Zero, EmfType.EmfOnly, "description"));
        DeleteFile(fileName);
    }

    [Theory]
    [MemberData(nameof(EmfType_Invalid_TestData))]
    public void Ctor_InvalidEmfTypeI_ThrowsArgumentException(EmfType emfType)
    {
        string fileName = GetPath("newTestImage.wmf");
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, referenceHdc, emfType));
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, referenceHdc, emfType, "description"));
        DeleteFile(fileName);
    }

    [Fact]
    public void Ctor_NullPath_ThrowsArgumentNullException()
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentNullException>("path", () => new Metafile((string)null, referenceHdc));
        AssertExtensions.Throws<ArgumentNullException>("path", () => new Metafile((string)null, referenceHdc, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentNullException>("path", () => new Metafile((string)null, referenceHdc, EmfType.EmfOnly, "description"));
    }

    [Theory]
    [InlineData("bad\0path")]
    [InlineData("")]
    public void Ctor_InvalidPathI_ThrowsArgumentException(string fileName)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentException>("path", null, () => new Metafile(fileName, referenceHdc));
        AssertExtensions.Throws<ArgumentException>("path", null, () => new Metafile(fileName, referenceHdc, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>("path", null, () => new Metafile(fileName, referenceHdc, EmfType.EmfOnly, "description"));
    }

    [Fact]
    public void Ctor_PathTooLong_ThrowsPathTooLongException()
    {
        string fileName = GetPath(new string('a', short.MaxValue));
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        Assert.Throws<PathTooLongException>(() => new Metafile(fileName, referenceHdc));
        Assert.Throws<PathTooLongException>(() => new Metafile(fileName, referenceHdc, EmfType.EmfOnly));
        Assert.Throws<PathTooLongException>(() => new Metafile(fileName, referenceHdc, EmfType.EmfOnly, "description"));
        DeleteFile(fileName);
    }

    [Fact]
    public void Ctor_StringIntPtrRectangleF_Success()
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(fileName, g.GetHdc(), _rectangleF))
        {
            AssertMetafileIsBlank(metafile);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Theory]
    [MemberData(nameof(MetafileFrameUnit_TestData))]
    public void Ctor_StringIntPtrRectangleFMetafileFrameUnit_Success(MetafileFrameUnit frameUnit)
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(fileName, g.GetHdc(), _rectangleF, frameUnit))
        {
            AssertMetafileIsBlank(metafile);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Theory]
    [MemberData(nameof(EmfType_TestData))]
    public void Ctor_StringIntPtrRectangleFMetafileFrameUnitEmfType_Success(EmfType emfType)
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(fileName, g.GetHdc(), _rectangleF, MetafileFrameUnit.GdiCompatible, emfType))
        {
            AssertMetafileIsBlank(metafile);
            AssertEmfType(metafile.GetMetafileHeader(), emfType);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Theory]
    [MemberData(nameof(Description_TestData))]
    public void Ctor_StringIntPtrRectangleFMetafileFrameUnitEmfTypeString_Success(string? description)
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(
            fileName, g.GetHdc(), _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, description))
        {
            AssertMetafileIsBlank(metafile);
            AssertEmfType(metafile.GetMetafileHeader(), EmfType.EmfOnly);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Theory]
    [MemberData(nameof(Description_TestData))]
    public void Ctor_RectangleFEmpty_Success(string? description)
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(
            fileName, g.GetHdc(), default(RectangleF), MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, description))
        {
            AssertMetafileIsBlank(metafile);
            AssertEmfType(metafile.GetMetafileHeader(), EmfType.EmfOnly);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Fact]
    public void Ctor_StringIntPtrRectangle_Success()
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(fileName, g.GetHdc(), _rectangle))
        {
            AssertMetafileIsBlank(metafile);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Theory]
    [MemberData(nameof(MetafileFrameUnit_TestData))]
    public void Ctor_StringIntPtrRectangleMetafileFrameUnit_Success(MetafileFrameUnit frameUnit)
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(fileName, g.GetHdc(), _rectangle, frameUnit))
        {
            AssertMetafileIsBlank(metafile);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Theory]
    [MemberData(nameof(EmfType_TestData))]
    public void Ctor_StringIntPtrRectangleMetafileFrameUnitEmfType_Success(EmfType emfType)
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(fileName, g.GetHdc(), _rectangle, MetafileFrameUnit.GdiCompatible, emfType))
        {
            AssertMetafileIsBlank(metafile);
            AssertEmfType(metafile.GetMetafileHeader(), emfType);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Theory]
    [MemberData(nameof(Description_TestData))]
    public void Ctor_StringIntPtrRectangleMetafileFrameUnitEmfTypeString_Success(string? description)
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(
            fileName, g.GetHdc(), _rectangle, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, description))
        {
            AssertMetafileIsBlank(metafile);
            AssertEmfType(metafile.GetMetafileHeader(), EmfType.EmfOnly);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Theory]
    [MemberData(nameof(Description_TestData))]
    public void Ctor_RectangleEmpty_Success(string? description)
    {
        string fileName = GetPath("newTestImage.wmf");
        using (Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        using (Metafile metafile = new(
            fileName, g.GetHdc(), default, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, description))
        {
            AssertMetafileIsBlank(metafile);
            AssertEmfType(metafile.GetMetafileHeader(), EmfType.EmfOnly);
            Assert.True(File.Exists(fileName));
        }

        File.Delete(fileName);
    }

    [Fact]
    public void Ctor_IntPtrZeroIII_ThrowsArgumentException()
    {
        string fileName = GetPath("newTestImage.wmf");
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, IntPtr.Zero, _rectangleF));
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, IntPtr.Zero, _rectangleF, MetafileFrameUnit.GdiCompatible));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, IntPtr.Zero, _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, IntPtr.Zero, _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, "description"));

        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, IntPtr.Zero, _rectangle));
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, IntPtr.Zero, _rectangle, MetafileFrameUnit.GdiCompatible));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, IntPtr.Zero, _rectangle, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, IntPtr.Zero, _rectangle, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, "description"));
        DeleteFile(fileName);
    }

    [Theory]
    [MemberData(nameof(MetafileFrameUnit_Invalid_TestData))]
    public void Ctor_InvalidFrameUnit_ThrowsArgumentException(MetafileFrameUnit frameUnit)
    {
        string fileName = GetPath("newTestImage.wmf");
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, referenceHdc, _rectangleF, frameUnit));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, referenceHdc, _rectangleF, frameUnit, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, referenceHdc, _rectangleF, frameUnit, EmfType.EmfOnly, "description"));

        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(fileName, referenceHdc, _rectangle, frameUnit));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, referenceHdc, _rectangle, frameUnit, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, referenceHdc, _rectangle, frameUnit, EmfType.EmfOnly, "description"));
        DeleteFile(fileName);
    }

    [Theory]
    [MemberData(nameof(EmfType_Invalid_TestData))]
    public void Ctor_InvalidEmfTypeII_ThrowsArgumentException(EmfType emfType)
    {
        string fileName = GetPath("newTestImage.wmf");
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, emfType));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, emfType, "description"));

        AssertExtensions.Throws<ArgumentException>(null, () =>
           new Metafile(fileName, referenceHdc, _rectangle, MetafileFrameUnit.GdiCompatible, emfType));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(fileName, referenceHdc, _rectangle, MetafileFrameUnit.GdiCompatible, emfType, "description"));
        DeleteFile(fileName);
    }

    [Fact]
    public void Ctor_NullPathI_ThrowsArgumentNullException()
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentNullException>("path", () => new Metafile((string)null, referenceHdc, _rectangleF));
        AssertExtensions.Throws<ArgumentNullException>("path", () =>
            new Metafile((string)null, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible));
        AssertExtensions.Throws<ArgumentNullException>("path", () =>
            new Metafile((string)null, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentNullException>("path", () =>
            new Metafile((string)null, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, "description"));
    }

    [Theory]
    [InlineData("bad\0path")]
    [InlineData("")]
    public void Ctor_InvalidPathII_ThrowsArgumentException(string fileName)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentException, ArgumentException>("path", null, () => new Metafile(fileName, referenceHdc, _rectangleF));
        AssertExtensions.Throws<ArgumentException, ArgumentException>("path", null, () =>
            new Metafile(fileName, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible));
        AssertExtensions.Throws<ArgumentException, ArgumentException>("path", null, () =>
            new Metafile(fileName, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException, ArgumentException>("path", null, () =>
            new Metafile(fileName, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, "description"));
    }

    [Fact]
    public void Ctor_PathTooLongI_ThrowsPathTooLongException()
    {
        string fileName = GetPath(new string('a', 261));
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        Assert.Throws<PathTooLongException>(() => new Metafile(fileName, referenceHdc, _rectangleF));
        Assert.Throws<PathTooLongException>(() =>
            new Metafile(fileName, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible));
        Assert.Throws<PathTooLongException>(() =>
            new Metafile(fileName, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly));
        Assert.Throws<PathTooLongException>(() =>
            new Metafile(fileName, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, "description"));
        DeleteFile(fileName);
    }

    [Fact]
    public void Ctor_StreamIntPtrRectangle_Success()
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using MemoryStream stream = new();
        using Metafile metafile = new(stream, g.GetHdc(), _rectangle);
        AssertMetafileIsBlank(metafile);
    }

    [Theory]
    [MemberData(nameof(MetafileFrameUnit_TestData))]
    public void Ctor_StreamIntPtrRectangleMetafileFrameUnit_Success(MetafileFrameUnit frameUnit)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using MemoryStream stream = new();
        using Metafile metafile = new(stream, g.GetHdc(), _rectangle, frameUnit);
        AssertMetafileIsBlank(metafile);
    }

    [Theory]
    [MemberData(nameof(EmfType_TestData))]
    public void Ctor_StreamIntPtrRectangleMetafileFrameUnitEmfType_Success(EmfType emfType)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using MemoryStream stream = new();
        using Metafile metafile = new(stream, g.GetHdc(), _rectangle, MetafileFrameUnit.GdiCompatible, emfType);
        AssertMetafileIsBlank(metafile);
        AssertEmfType(metafile.GetMetafileHeader(), emfType);
    }

    [Theory]
    [MemberData(nameof(Description_TestData))]
    public void Ctor_StreamIntPtrRectangleMetafileFrameUnitEmfTypeString_Success(string? description)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using MemoryStream stream = new();
        using Metafile metafile = new(
            stream, g.GetHdc(), _rectangle, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, description);
        AssertMetafileIsBlank(metafile);
        AssertEmfType(metafile.GetMetafileHeader(), EmfType.EmfOnly);
    }

    [Theory]
    [MemberData(nameof(Description_TestData))]
    public void Ctor_RectangleEmptyI_Success(string? description)
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        using MemoryStream stream = new();
        using Metafile metafile = new(
            stream, g.GetHdc(), default, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, description);
        AssertMetafileIsBlank(metafile);
        AssertEmfType(metafile.GetMetafileHeader(), EmfType.EmfOnly);
    }

    [Fact]
    public void Ctor_IntPtrZeroIV_ThrowsArgumentException()
    {
        using MemoryStream stream = new();
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(stream, IntPtr.Zero, _rectangle));
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(stream, IntPtr.Zero, _rectangle, MetafileFrameUnit.GdiCompatible));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(stream, IntPtr.Zero, _rectangle, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(stream, IntPtr.Zero, _rectangle, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, "description"));
    }

    [Theory]
    [MemberData(nameof(MetafileFrameUnit_Invalid_TestData))]
    public void Ctor_InvalidFrameUnitIII_ThrowsArgumentException(MetafileFrameUnit frameUnit)
    {
        using MemoryStream stream = new();
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(stream, referenceHdc, _rectangle, frameUnit));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(stream, referenceHdc, _rectangle, frameUnit, EmfType.EmfOnly));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(stream, referenceHdc, _rectangle, frameUnit, EmfType.EmfOnly, "description"));
    }

    [Theory]
    [MemberData(nameof(EmfType_Invalid_TestData))]
    public void Ctor_InvalidEmfTypeIII_ThrowsArgumentException(EmfType emfType)
    {
        using MemoryStream stream = new();
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        AssertExtensions.Throws<ArgumentException>(null, () =>
           new Metafile(stream, referenceHdc, _rectangle, MetafileFrameUnit.GdiCompatible, emfType));
        AssertExtensions.Throws<ArgumentException>(null, () =>
            new Metafile(stream, referenceHdc, _rectangle, MetafileFrameUnit.GdiCompatible, emfType, "description"));
    }

    [Fact]
    public void Ctor_NullStream_ThrowsArgumentNullException()
    {
        using Bitmap bmp = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bmp);
        IntPtr referenceHdc = g.GetHdc();
        Assert.Throws<ArgumentNullException>(() => new Metafile((Stream)null, referenceHdc, _rectangleF));
        Assert.Throws<ArgumentNullException>(() => new Metafile((Stream)null, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible));
        Assert.Throws<ArgumentNullException>(() =>
            new Metafile((Stream)null, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly));
        Assert.Throws<ArgumentNullException>(() =>
            new Metafile((Stream)null, referenceHdc, _rectangleF, MetafileFrameUnit.GdiCompatible, EmfType.EmfOnly, "description"));
    }

    [Fact]
    public void Static_GetMetafileHeader_String_ReturnsExpected()
    {
        MetafileHeader header = Metafile.GetMetafileHeader(GetPath(WmfFile));
        AssertMetafileHeader(header);
    }

    [Fact]
    public void Static_GetMetafileHeader_IntPtr_ThrowsArgumentException()
    {
        AssertExtensions.Throws<ArgumentException>(null, () => Metafile.GetMetafileHeader(IntPtr.Zero));
        using Metafile metafile = new(GetPath(WmfFile));
        AssertExtensions.Throws<ArgumentException>(null, () => Metafile.GetMetafileHeader(metafile.GetHenhmetafile()));
    }

    [Theory]
    [InlineData("bad\0path")]
    [InlineData("")]
    public void Static_GetMetafileHeader_InvalidPath_ThrowsArgumentException(string fileName)
    {
        AssertExtensions.Throws<ArgumentException>("path", null, () => Metafile.GetMetafileHeader(fileName));
    }

    [Fact]
    public void Static_GetMetafileHeader_NullString_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("path", () => Metafile.GetMetafileHeader((string)null));
    }

    [Fact]
    public void Static_GetMetafileHeader_Stream_ReturnsExpected()
    {
        using FileStream stream = File.OpenRead(GetPath(WmfFile));
        MetafileHeader header = Metafile.GetMetafileHeader(stream);
        AssertMetafileHeader(header);
    }

    [Fact]
    public void Static_GetMetafileHeader_NullStream_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => Metafile.GetMetafileHeader((Stream)null));
    }

    [Fact]
    public void Static_GetMetafileHeader_EmptyStream_ArgumentException()
    {
        using MemoryStream stream = new();
        AssertExtensions.Throws<ArgumentException>(null, () => Metafile.GetMetafileHeader(stream));
    }

    [Fact]
    public void GetMetafileHeader_ReturnsExpected()
    {
        using Metafile metafile = new(GetPath(WmfFile));
        MetafileHeader headerA = metafile.GetMetafileHeader();
        MetafileHeader headerB = metafile.GetMetafileHeader();
        AssertMetafileHeader(headerA);
        Assert.NotSame(headerA, headerB);
    }

    [Fact]
    public void GetMetafileHeader_Disposed_ThrowsArgumentException()
    {
        Metafile metafile = new(GetPath(WmfFile));
        metafile.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, metafile.GetMetafileHeader);
    }

    [Theory]
    [MemberData(nameof(EmfType_TestData))]
    public void GetMetafileHeader_RecordedMetafile_ClassifiesFormatThroughEveryEntryPoint(EmfType emfType)
    {
        // A recorded enhanced metafile must keep its format classification and format-specific header fields
        // when the header is read from the live recording, from the saved file and stream through the static
        // overloads, from a reloaded metafile and from its enhanced metafile handle. Only EMF+ data can be
        // device-dependent, so IsDisplay must stay false for plain EMF recorded against the same display-compatible
        // reference device that makes it true for EMF+ data.
        Rectangle frame = new(0, 0, 40, 30);
        bool expectedDisplay = emfType != EmfType.EmfOnly;
        int recordedSize;
        using MemoryStream stream = new();
        using (Bitmap reference = new(10, 10))
        using (Graphics referenceGraphics = Graphics.FromImage(reference))
        {
            nint hdc = referenceGraphics.GetHdc();
            try
            {
                using Metafile recording = new(stream, hdc, frame, MetafileFrameUnit.Pixel, emfType);
                using (Graphics recorder = Graphics.FromImage(recording))
                {
                    recorder.FillRectangle(Brushes.Red, 5, 5, 10, 10);
                }

                MetafileHeader recorded = recording.GetMetafileHeader();
                AssertEmfType(recorded, emfType);
                Assert.Equal(expectedDisplay, recorded.IsDisplay());
                Assert.Equal(frame, recorded.Bounds);
                Assert.True(recorded.MetafileSize > 0);

                // A live recording reports the GDI+ graphics version for every format; its upper 20 bits are the
                // fixed EMF+ signature.
                Assert.Equal(0xDBC01u, (uint)recorded.Version >> 12);
                recordedSize = recorded.MetafileSize;
            }
            finally
            {
                referenceGraphics.ReleaseHdc(hdc);
            }
        }

        byte[] data = stream.ToArray();
        Assert.Equal(recordedSize, data.Length);

        using var file = TempFile.Create(data);
        using MemoryStream headerStream = new(data);
        using MemoryStream reloadStream = new(data);
        using Metafile reloaded = new(reloadStream);
        using MemoryStream handleStream = new(data);
        using Metafile handleSource = new(handleStream);
        nint hemf = handleSource.GetHenhmetafile();
        MetafileHeader fromHandle;
        try
        {
            fromHandle = Metafile.GetMetafileHeader(hemf);
        }
        finally
        {
            PInvokeCore.DeleteEnhMetaFile((HENHMETAFILE)hemf);
        }

        // Saved bounds are scaled by the reference device resolution, so they are not compared here.
        MetafileHeader[] savedHeaders =
        [
            Metafile.GetMetafileHeader(file.Path),
            Metafile.GetMetafileHeader(headerStream),
            reloaded.GetMetafileHeader(),
            fromHandle
        ];

        foreach (MetafileHeader saved in savedHeaders)
        {
            AssertEmfType(saved, emfType);
            Assert.Equal(expectedDisplay, saved.IsDisplay());
            Assert.Equal(recordedSize, saved.MetafileSize);

            // Saved plain EMF reports the EMF format version; EMF+ data reports the GDI+ graphics version, whose
            // upper 20 bits are the fixed EMF+ signature.
            if (emfType == EmfType.EmfOnly)
            {
                Assert.Equal(0x10000, saved.Version);
            }
            else
            {
                Assert.Equal(0xDBC01u, (uint)saved.Version >> 12);
            }
        }
    }

    [Theory]
    [InlineData(EmfType.EmfPlusOnly)]
    [InlineData(EmfType.EmfPlusDual)]
    public void GetMetafileHeader_EmfPlusWithoutDisplayFlag_IsNotDisplay(EmfType emfType)
    {
        // IsDisplay must follow the display flag in the EMF+ header record rather than the format alone: EMF+ data
        // whose header does not mark it as device-dependent must still classify as EMF+ but not as display data.
        using MemoryStream stream = new();
        using (Bitmap reference = new(10, 10))
        using (Graphics referenceGraphics = Graphics.FromImage(reference))
        {
            nint hdc = referenceGraphics.GetHdc();
            try
            {
                using Metafile recording = new(stream, hdc, new Rectangle(0, 0, 40, 30), MetafileFrameUnit.Pixel, emfType);
                using Graphics recorder = Graphics.FromImage(recording);
                recorder.FillRectangle(Brushes.Red, 5, 5, 10, 10);
            }
            finally
            {
                referenceGraphics.ReleaseHdc(hdc);
            }
        }

        byte[] data = stream.ToArray();

        // The EMF+ header record is carried in the comment record that follows the EMF header record: comment
        // type, size, data size and "EMF+" signature, then the EMF+ record type, flags, size, data size, version
        // and EMF+ flags, whose lowest bit marks display data.
        int comment = BitConverter.ToInt32(data, 4);
        Assert.Equal(EmrGdiComment, BitConverter.ToInt32(data, comment));
        Assert.Equal(EmfPlusSignature, BitConverter.ToInt32(data, comment + 12));
        Assert.Equal((int)EmfPlusRecordType.Header, BitConverter.ToUInt16(data, comment + 16));
        int flagsOffset = comment + 32;
        Assert.Equal(EmfPlusDisplayFlag, BitConverter.ToInt32(data, flagsOffset) & EmfPlusDisplayFlag);

        using (MemoryStream displayStream = new(data))
        {
            Assert.True(Metafile.GetMetafileHeader(displayStream).IsDisplay());
        }

        data[flagsOffset] &= unchecked((byte)~EmfPlusDisplayFlag);
        using MemoryStream headerStream = new(data);
        using MemoryStream loadStream = new(data);
        using Metafile metafile = new(loadStream);

        foreach (MetafileHeader header in new[] { Metafile.GetMetafileHeader(headerStream), metafile.GetMetafileHeader() })
        {
            AssertEmfType(header, emfType);
            Assert.False(header.IsDisplay());
        }
    }

    [Fact]
    public void GetMetafileHeader_NonPlaceableWmfStream_ReportsConvertedEnhancedMetafile()
    {
        // GDI+ converts a standard WMF without the placeable header into an enhanced metafile on load, so its
        // header must classify as plain EMF, carry no EMF+ header and no longer expose the WMF-only header.
        byte[] data = File.ReadAllBytes(GetPath(WmfFile))[PlaceableHeaderSize..];
        using MemoryStream headerStream = new(data);
        using MemoryStream loadStream = new(data);
        using Metafile metafile = new(loadStream);

        MetafileHeader staticHeader = Metafile.GetMetafileHeader(headerStream);
        MetafileHeader instanceHeader = metafile.GetMetafileHeader();

        foreach (MetafileHeader header in new[] { staticHeader, instanceHeader })
        {
            AssertEmfType(header, EmfType.EmfOnly);
            Assert.False(header.IsDisplay());
            Assert.Equal(0x10000, header.Version);
            Assert.True(header.MetafileSize > 0);
        }

        Assert.Equal(staticHeader.MetafileSize, instanceHeader.MetafileSize);
    }

    [Fact]
    public void GetMetafileHeader_WmfHandleWithPlaceableHeader_ReturnsPlaceableHeader()
    {
        // A WMF handle described by a valid placeable header must report the same placeable WMF classification,
        // bounds, size and WMF header through the static overload and through a metafile created from the handle
        // as the placeable WMF file it came from.
        byte[] file = File.ReadAllBytes(GetPath(WmfFile));
        WmfPlaceableFileHeader placeableHeader = ReadPlaceableHeader(file);
        nint hmf = CreateWmfHandle(file);
        try
        {
            AssertPlaceableWmfHeader(Metafile.GetMetafileHeader(hmf, placeableHeader));

            using Metafile metafile = new(hmf, placeableHeader);
            AssertPlaceableWmfHeader(metafile.GetMetafileHeader());
        }
        finally
        {
            DeleteMetaFile(hmf);
        }
    }

    [Fact]
    public void GetMetafileHeader_WmfHandleInvalidInput_ThrowsArgumentException()
    {
        // The WMF handle overload must reject a null handle, and must reject a valid handle whose placeable header
        // checksum does not match the header fields instead of reporting a header built from inconsistent data.
        byte[] file = File.ReadAllBytes(GetPath(WmfFile));
        WmfPlaceableFileHeader placeableHeader = ReadPlaceableHeader(file);

        AssertExtensions.Throws<ArgumentException>(null, () => Metafile.GetMetafileHeader(IntPtr.Zero, placeableHeader));

        placeableHeader.Checksum ^= 1;
        nint hmf = CreateWmfHandle(file);
        try
        {
            AssertExtensions.Throws<ArgumentException>(null, () => Metafile.GetMetafileHeader(hmf, placeableHeader));
        }
        finally
        {
            DeleteMetaFile(hmf);
        }
    }

    [Theory]
    [InlineData(200, 0x5169, 6f, 4f)]
    [InlineData(400, 0x5031, 3f, 2f)]
    public void WmfHandle_PlaceableHeader_UsesFileUnitsAndValidatesChecksum(
        short unitsPerInch, short checksum, float widthInches, float heightInches)
    {
        // The same WMF content and bounds describe different physical sizes at different file units per inch.
        // Native header lookup rejects the same otherwise valid header when just the checksum changes.
        WmfPlaceableFileHeader placeableHeader = new()
        {
            BboxLeft = -100,
            BboxTop = -200,
            BboxRight = 1100,
            BboxBottom = 600,
            Inch = unitsPerInch,
            Checksum = checksum
        };

        nint hmf = CreateWmfHandle(File.ReadAllBytes(GetPath(WmfFile)));
        try
        {
            using Metafile metafile = new(hmf, placeableHeader);
            MetafileHeader header = metafile.GetMetafileHeader();
            Assert.True(header.IsWmfPlaceable());
            Assert.Equal(new Rectangle(-100, -200, 1200, 800), header.Bounds);
            Assert.Equal(widthInches, header.Bounds.Width / header.DpiX);
            Assert.Equal(heightInches, header.Bounds.Height / header.DpiY);

            Assert.True(Metafile.GetMetafileHeader(hmf, placeableHeader).IsWmfPlaceable());
            placeableHeader.Checksum ^= 1;
            AssertExtensions.Throws<ArgumentException>(null, () => Metafile.GetMetafileHeader(hmf, placeableHeader));
        }
        finally
        {
            DeleteMetaFile(hmf);
        }
    }

    [Fact]
    public void GetHenhmetafile_ReturnsExpected()
    {
        using Metafile metafile = new(GetPath(WmfFile));
        Assert.NotEqual(IntPtr.Zero, metafile.GetHenhmetafile());
    }

    [Fact]
    public void GetHenhmetafile_Disposed_ThrowsArgumentException()
    {
        Metafile metafile = new(GetPath(WmfFile));
        metafile.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => metafile.GetHenhmetafile());
    }

    [Fact]
    public void PlayRecord_Disposed_ThrowsArgumentException()
    {
        Metafile metafile = new(GetPath(WmfFile));
        metafile.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () =>
            metafile.PlayRecord(EmfPlusRecordType.BeginContainer, 0, 1, new byte[1]));
    }

    public static IEnumerable<TheoryDataRow<string, bool>> EnumerateMetafile_Mapping_TestData()
    {
        string[] mappings =
        [
            "Point", "PointF", "Rectangle", "RectangleF", "Points", "PointsF",
            "SourcePoint", "SourcePointF", "SourceRectangle", "SourceRectangleF", "SourcePoints", "SourcePointsF"
        ];

        foreach (string mapping in mappings)
        {
            yield return new(mapping, false);
            yield return new(mapping, true);
        }
    }

    [Theory]
    [MemberData(nameof(EnumerateMetafile_Mapping_TestData))]
    public void EnumerateMetafile_PlayRecord_MappingsAndCancellation(string mapping, bool cancel)
    {
        // Enumeration alone must not draw; copied records must play at the requested mapping.
        // Stopping at the first drawing record must report an aborted enumeration, suppress later
        // callbacks, and permit a fresh playback.
        using Bitmap reference = new(16, 16);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        using MemoryStream stream = new();
        nint hdc = referenceGraphics.GetHdc();
        try
        {
            using Metafile recording = new(
                stream, hdc, new Rectangle(0, 0, 16, 16), MetafileFrameUnit.Pixel, EmfType.EmfPlusOnly);
            using Graphics recorder = Graphics.FromImage(recording);
            recorder.FillRectangle(Brushes.Red, new RectangleF(0.125f, 0.125f, 7.75f, 15.75f));
            recorder.FillRectangle(Brushes.Blue, new RectangleF(8.125f, 0.125f, 7.75f, 15.75f));
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }

        stream.Position = 0;
        using Metafile metafile = new(stream);
        using Bitmap target = new(48, 32);
        using Bitmap expected = new(48, 32);
        List<(EmfPlusRecordType Type, int Flags, byte[] Data)> records = [];
        Exception? callbackFailure = null;
        using (Graphics graphics = Graphics.FromImage(target))
        using (Graphics expectedGraphics = Graphics.FromImage(expected))
        {
            // Callbacks capture failures and stop enumeration so nothing unwinds through GDI+.
            Graphics.EnumerateMetafileProc collect = (type, flags, size, data, _) =>
            {
                try
                {
                    records.Add((type, flags, CopyRecordData(type, size, data)));
                    return true;
                }
                catch (Exception ex)
                {
                    callbackFailure = ex;
                    return false;
                }
            };
            Exception? collectStatus = Record.Exception(
                () => EnumerateMapped(graphics, metafile, mapping, collect, expectedGraphics));
            GC.KeepAlive(collect);
            Assert.Null(callbackFailure);
            Assert.Null(collectStatus);
        }

        AssertTransparent(target);

        // The EMF+ header holds a signed version, flags, then logical DPI values that are not asserted.
        var header = Assert.Single(records, record => record.Type == EmfPlusRecordType.Header);
        Assert.Equal(0, header.Flags);
        Assert.Equal(16, header.Data.Length);
        Assert.Equal(0xDBC01u, BitConverter.ToUInt32(header.Data, 0) >> 12);
        var end = Assert.Single(records, record => record.Type == EmfPlusRecordType.EndOfFile);
        Assert.Equal(0, end.Flags);
        Assert.Empty(end.Data);
        var fills = records.Where(record => record.Type == EmfPlusRecordType.FillRects).ToArray();
        Assert.Equal(2, fills.Length);
        for (int i = 0; i < fills.Length; i++)
        {
            // Solid-color floating-point rectangles have inline ARGB, count, then four Singles.
            Assert.Equal(0x8000, fills[i].Flags);
            Assert.Equal(24, fills[i].Data.Length);
            Assert.Equal((i == 0 ? Color.Red : Color.Blue).ToArgb(), BitConverter.ToInt32(fills[i].Data, 0));
            Assert.Equal(1, BitConverter.ToInt32(fills[i].Data, 4));
            Assert.Equal(i * 8f + 0.125f, BitConverter.ToSingle(fills[i].Data, 8));
            Assert.Equal(0.125f, BitConverter.ToSingle(fills[i].Data, 12));
            Assert.Equal(7.75f, BitConverter.ToSingle(fills[i].Data, 16));
            Assert.Equal(15.75f, BitConverter.ToSingle(fills[i].Data, 20));
        }

        List<(EmfPlusRecordType Type, int Flags, byte[] Data)> played = [];
        bool stopAtFill = cancel;
        using (Graphics graphics = Graphics.FromImage(target))
        {
            Graphics.EnumerateMetafileProc play = (type, flags, size, data, _) =>
            {
                try
                {
                    byte[] copy = CopyRecordData(type, size, data);
                    played.Add((type, flags, copy));
                    if (stopAtFill && type == EmfPlusRecordType.FillRects)
                    {
                        return false;
                    }

                    metafile.PlayRecord(type, flags, size, copy);
                    return true;
                }
                catch (Exception ex)
                {
                    callbackFailure = ex;
                    return false;
                }
            };

            Exception? Play()
            {
                Exception? status = Record.Exception(() => EnumerateMapped(graphics, metafile, mapping, play));
                Assert.Null(callbackFailure);
                return status;
            }

            if (cancel)
            {
                // GDI+ reports a callback-requested stop as an aborted status.
                ExternalException aborted = Assert.IsType<ExternalException>(Play());
                Assert.Equal(unchecked((int)0x80004004), aborted.ErrorCode);
                AssertRecords(
                    records.Take(records.FindIndex(record => record.Type == EmfPlusRecordType.FillRects) + 1).ToList(),
                    played);
                graphics.Flush();
                AssertTransparent(target);

                // Replay on the same Graphics so stale cancellation state cannot be hidden by recreating it.
                stopAtFill = false;
                played.Clear();
            }

            Assert.Null(Play());
            GC.KeepAlive(play);
        }

        AssertRecords(records, played);
        bool cropped = mapping.StartsWith("Source", StringComparison.Ordinal);
        bool blueOnly = cropped && !mapping.EndsWith('F');
        bool point = mapping is "Point" or "PointF" or "SourcePoint" or "SourcePointF";
        bool parallelogram = mapping.EndsWith("Points", StringComparison.Ordinal)
            || mapping.EndsWith("PointsF", StringComparison.Ordinal);
        if (point)
        {
            // Point overloads use native image size; verify colors and translation, not device-dependent dimensions.
            HashSet<int> colors = [];
            for (int y = 0; y < target.Height; y++)
            {
                for (int x = 0; x < target.Width; x++)
                {
                    Color color = target.GetPixel(x, y);
                    if (color.A > 0)
                    {
                        Assert.True(x >= 4 && y >= 4);
                        colors.Add(color.ToArgb());
                    }
                }
            }

            Assert.Contains(Color.Blue.ToArgb(), colors);
            if (blueOnly)
            {
                Assert.DoesNotContain(Color.Red.ToArgb(), colors);
            }
            else
            {
                Assert.Contains(Color.Red.ToArgb(), colors);
            }
        }
        else
        {
            // Whole-image overloads scale the header bounds, which can extend past the recorded
            // 16-pixel frame on some devices, so locate the stripes from those bounds.
            RectangleF bounds = metafile.GetMetafileHeader().Bounds;
            float originX = mapping.EndsWith('F') ? 4.75f : 4f;
            float rowX = originX + (parallelogram ? 8f * (12 - originX) / 16f : 0f);
            int Column(float contentX) => (int)MathF.Round(rowX + 32f * (contentX - bounds.X) / bounds.Width);
            int redColumn = cropped ? (parallelogram ? 16 : 12) : Column(4);
            int blueColumn = cropped ? (parallelogram ? 32 : 28) : Column(12);
            Assert.Equal((blueOnly ? Color.Blue : Color.Red).ToArgb(), target.GetPixel(redColumn, 12).ToArgb());
            Assert.Equal(Color.Blue.ToArgb(), target.GetPixel(blueColumn, 12).ToArgb());
            if (parallelogram)
            {
                Assert.Equal(0, target.GetPixel(6, 12).A);
                if (cropped)
                {
                    Assert.Equal(
                        (blueOnly ? Color.Blue : Color.Red).ToArgb(),
                        target.GetPixel(blueOnly ? 22 : 21, 12).ToArgb());
                }
            }

            if (cropped)
            {
                Assert.Equal(0, target.GetPixel(2, 12).A);
            }

            Assert.Equal(0, target.GetPixel(42, 12).A);
            Assert.Equal(0, target.GetPixel(12, 24).A);
        }

        // The independent DrawImage entry points supply the full raster oracle, including fractional
        // source and destination edges, without assuming native point dimensions or pixel-center rules.
        // When a whole-image rectangle is scaled by device-dependent header bounds, record playback and
        // DrawImage may round a vertical stripe edge to adjacent columns.
        bool scaledRectangle = mapping is "Rectangle" or "RectangleF";
        int Expected(int x, int y) =>
            x < 0 || y < 0 || x >= expected.Width || y >= expected.Height ? 0 : expected.GetPixel(x, y).ToArgb();
        for (int y = 0; y < target.Height; y++)
        {
            int gaps = 0;
            for (int x = 0; x < target.Width; x++)
            {
                int actual = target.GetPixel(x, y).ToArgb();
                if (actual == Expected(x, y))
                {
                    continue;
                }

                // Only columns where the oracle changes color horizontally may differ, and only to a
                // neighboring color or to a single-column gap between the two painted stripes.
                int left = Expected(x - 1, y);
                int right = Expected(x + 1, y);
                bool stripeGap = actual == 0 && left != 0 && right != 0 && ++gaps == 1;
                Assert.True(
                    scaledRectangle && left != right && (actual == left || actual == right || stripeGap),
                    $"Pixel ({x}, {y}) is {actual:X8}; DrawImage has {Expected(x, y):X8}.");
            }
        }

        Assert.Equal(0, target.GetPixel(0, 0).A);
    }

    private static byte[] CopyRecordData(EmfPlusRecordType type, int size, nint data)
    {
        // Native record data is borrowed only for the duration of the callback; check known payload
        // lengths before reading so a wrong size cannot read past the record.
        int? knownSize = type switch
        {
            EmfPlusRecordType.Header => 16,
            EmfPlusRecordType.FillRects => 24,
            EmfPlusRecordType.EndOfFile => 0,
            _ => null
        };
        if (knownSize is int expectedSize)
        {
            Assert.Equal(expectedSize, size);
        }

        byte[] copy = new byte[size];
        if (size > 0)
        {
            Marshal.Copy(data, copy, 0, size);
        }

        return copy;
    }

    private static void AssertRecords(
        List<(EmfPlusRecordType Type, int Flags, byte[] Data)> expected,
        List<(EmfPlusRecordType Type, int Flags, byte[] Data)> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].Type, actual[i].Type);
            Assert.Equal(expected[i].Flags, actual[i].Flags);
            Assert.Equal(expected[i].Data, actual[i].Data);
        }
    }

    private static void AssertTransparent(Bitmap bitmap)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Assert.Equal(0, bitmap.GetPixel(x, y).A);
            }
        }
    }

    private static void EnumerateMapped(
        Graphics graphics,
        Metafile metafile,
        string mapping,
        Graphics.EnumerateMetafileProc callback,
        Graphics? expected = null)
    {
        Rectangle source = new(8, 0, 8, 16);
        RectangleF sourceF = new(4.75f, 0.5f, 7.5f, 15.5f);
        Rectangle destination = new(4, 4, 32, 16);
        RectangleF destinationF = new(4.75f, 4.75f, 32, 16);
        Point[] points = [new(4, 4), new(36, 4), new(12, 20)];
        PointF[] pointsF = [new(4.75f, 4.75f), new(36.75f, 4.75f), new(12.75f, 20.75f)];
        switch (mapping)
        {
            case "Point":
                graphics.EnumerateMetafile(metafile, new Point(4, 4), callback);
                expected?.DrawImage(metafile, new Point(4, 4));
                break;
            case "PointF":
                graphics.EnumerateMetafile(metafile, new PointF(4.75f, 4.75f), callback);
                expected?.DrawImage(metafile, new PointF(4.75f, 4.75f));
                break;
            case "Rectangle":
                graphics.EnumerateMetafile(metafile, destination, callback);
                expected?.DrawImage(metafile, destination);
                break;
            case "RectangleF":
                graphics.EnumerateMetafile(metafile, destinationF, callback);
                expected?.DrawImage(metafile, destinationF);
                break;
            case "Points":
                graphics.EnumerateMetafile(metafile, points, callback);
                expected?.DrawImage(metafile, points);
                break;
            case "PointsF":
                graphics.EnumerateMetafile(metafile, pointsF, callback);
                expected?.DrawImage(metafile, pointsF);
                break;
            case "SourcePoint":
                graphics.EnumerateMetafile(metafile, new Point(4, 4), source, GraphicsUnit.Pixel, callback);
                expected?.DrawImage(metafile, 4, 4, source, GraphicsUnit.Pixel);
                break;
            case "SourcePointF":
                graphics.EnumerateMetafile(metafile, new PointF(4.75f, 4.75f), sourceF, GraphicsUnit.Pixel, callback);
                expected?.DrawImage(metafile, 4.75f, 4.75f, sourceF, GraphicsUnit.Pixel);
                break;
            case "SourceRectangle":
                graphics.EnumerateMetafile(metafile, destination, source, GraphicsUnit.Pixel, callback);
                expected?.DrawImage(metafile, destination, source, GraphicsUnit.Pixel);
                break;
            case "SourceRectangleF":
                graphics.EnumerateMetafile(metafile, destinationF, sourceF, GraphicsUnit.Pixel, callback);
                expected?.DrawImage(metafile, destinationF, sourceF, GraphicsUnit.Pixel);
                break;
            case "SourcePoints":
                graphics.EnumerateMetafile(metafile, points, source, GraphicsUnit.Pixel, callback);
                expected?.DrawImage(metafile, points, source, GraphicsUnit.Pixel);
                break;
            case "SourcePointsF":
                graphics.EnumerateMetafile(metafile, pointsF, sourceF, GraphicsUnit.Pixel, callback);
                expected?.DrawImage(metafile, pointsF, sourceF, GraphicsUnit.Pixel);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mapping));
        }
    }

    private static void DeleteFile(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static string GetPath(string fileName)
    {
        return Helpers.GetTestBitmapPath(fileName);
    }

    private static WmfPlaceableFileHeader ReadPlaceableHeader(byte[] file) => new()
    {
        Hmf = BitConverter.ToInt16(file, 4),
        BboxLeft = BitConverter.ToInt16(file, 6),
        BboxTop = BitConverter.ToInt16(file, 8),
        BboxRight = BitConverter.ToInt16(file, 10),
        BboxBottom = BitConverter.ToInt16(file, 12),
        Inch = BitConverter.ToInt16(file, 14),
        Reserved = BitConverter.ToInt32(file, 16),
        Checksum = BitConverter.ToInt16(file, 20)
    };

    private static nint CreateWmfHandle(byte[] placeableFile)
    {
        byte[] data = placeableFile[PlaceableHeaderSize..];
        nint hmf = SetMetaFileBitsEx((uint)data.Length, data);
        Assert.NotEqual(0, hmf);
        return hmf;
    }

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern nint SetMetaFileBitsEx(uint cbBuffer, byte[] lpData);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern int DeleteMetaFile(nint hmf);

    private static void AssertEmfType(MetafileHeader metafileHeader, EmfType emfType)
    {
        // Every enhanced format must report exactly its own type through all format predicates, expose the EMF+
        // header size only when EMF+ records are present, and refuse the WMF-only header.
        MetafileType expectedType = emfType switch
        {
            EmfType.EmfOnly => MetafileType.Emf,
            EmfType.EmfPlusOnly => MetafileType.EmfPlusOnly,
            EmfType.EmfPlusDual => MetafileType.EmfPlusDual,
            _ => throw new ArgumentOutOfRangeException(nameof(emfType))
        };

        bool hasEmfPlus = emfType != EmfType.EmfOnly;

        Assert.Equal(expectedType, metafileHeader.Type);
        Assert.False(metafileHeader.IsWmf());
        Assert.False(metafileHeader.IsWmfPlaceable());
        Assert.Equal(emfType == EmfType.EmfOnly, metafileHeader.IsEmf());
        Assert.True(metafileHeader.IsEmfOrEmfPlus());
        Assert.Equal(hasEmfPlus, metafileHeader.IsEmfPlus());
        Assert.Equal(emfType == EmfType.EmfPlusDual, metafileHeader.IsEmfPlusDual());
        Assert.Equal(emfType == EmfType.EmfPlusOnly, metafileHeader.IsEmfPlusOnly());
        Assert.Equal(hasEmfPlus ? EmfPlusHeaderSize : 0, metafileHeader.EmfPlusHeaderSize);
        AssertExtensions.Throws<ArgumentException>(null, () => metafileHeader.WmfHeader);
    }

    private static void AssertPlaceableWmfHeader(MetafileHeader header)
    {
        // Non-resolution fields of the placeable test WMF, including bounds taken from its placeable bounding box.
        Assert.Equal(MetafileType.WmfPlaceable, header.Type);
        Assert.Equal(0x300, header.Version);
        Assert.Equal(new Rectangle(-30, -40, 3096, 4127), header.Bounds);
        Assert.Equal(3474, header.MetafileSize);
        Assert.Equal(0, header.EmfPlusHeaderSize);
        Assert.True(header.IsWmf());
        Assert.True(header.IsWmfPlaceable());
        Assert.False(header.IsEmf());
        Assert.False(header.IsEmfOrEmfPlus());
        Assert.False(header.IsEmfPlus());
        Assert.False(header.IsEmfPlusDual());
        Assert.False(header.IsEmfPlusOnly());
        Assert.False(header.IsDisplay());
        Assert.Equal((int)MetafileType.Wmf, header.WmfHeader.Type);
        Assert.Equal(1737, header.WmfHeader.Size);
        Assert.Equal(0x300, header.WmfHeader.Version);
    }

    private void AssertMetafileIsBlank(Metafile metafile)
    {
        GraphicsUnit graphicsUnit = (GraphicsUnit)int.MaxValue;

        AssertMetafileHeaderIsBlank(metafile.GetMetafileHeader());

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            // This values are incorrect on libgdiplus.
            Assert.Equal(new Rectangle(0, 0, 1, 1), metafile.GetBounds(ref graphicsUnit));
            Assert.Equal(GraphicsUnit.Pixel, graphicsUnit);
        }
    }

    private static void AssertMetafileHeaderIsBlank(MetafileHeader metafileHeader)
    {
        Assert.Equal(new Rectangle(0, 0, 0, 0), metafileHeader.Bounds);
        Assert.Equal(0, metafileHeader.MetafileSize);
    }

    private void AssertMetafile(Metafile metafile)
    {
        GraphicsUnit graphicsUnit = (GraphicsUnit)int.MaxValue;

        AssertMetafileHeader(metafile.GetMetafileHeader());
        Assert.Equal(new Rectangle(-30, -40, 3096, 4127), metafile.GetBounds(ref graphicsUnit));
        Assert.Equal(GraphicsUnit.Pixel, graphicsUnit);
    }

    private static void AssertMetafileHeader(MetafileHeader header)
    {
        Assert.Equal(MetafileType.WmfPlaceable, header.Type);
        Assert.Equal(0x300, header.Version);
        Assert.Equal(new Rectangle(-30, -40, 3096, 4127), header.Bounds);
        Assert.Equal(606, header.DpiX);
        Assert.Equal(606, header.DpiY);
        Assert.Equal(0, header.EmfPlusHeaderSize);
        Assert.Equal(0, header.LogicalDpiX);
        Assert.Equal(0, header.LogicalDpiY);
        Assert.Equal(3474, header.MetafileSize);
        Assert.NotNull(header.WmfHeader);
        Assert.False(header.IsDisplay());
        Assert.False(header.IsEmf());
        Assert.False(header.IsEmfOrEmfPlus());
        Assert.False(header.IsEmfPlus());
        Assert.False(header.IsEmfPlusDual());
        Assert.False(header.IsEmfPlusOnly());
        Assert.True(header.IsWmf());
        Assert.True(header.IsWmfPlaceable());

        Assert.Equal(9, header.WmfHeader.HeaderSize);
        Assert.Equal(98, header.WmfHeader.MaxRecord);
        Assert.Equal(3, header.WmfHeader.NoObjects);
        Assert.Equal(0, header.WmfHeader.NoParameters);
        Assert.Equal(1737, header.WmfHeader.Size);
        Assert.Equal((int)MetafileType.Wmf, header.WmfHeader.Type);
        Assert.Equal(0x300, header.WmfHeader.Version);
    }

    [Fact]
    public unsafe void CreateFromNativeHandle_Success()
    {
        // Create a memory metafile from the screen DC
        HDC hdc = PInvokeCore.CreateEnhMetaFile(HDC.Null, default, null, default(PCWSTR));
        using CreatePenScope pen = new(Color.Blue);
        using CreateBrushScope brush = new(Color.Green);
        using SelectObjectScope penScope = new(hdc, pen);
        using SelectObjectScope brushScope = new(hdc, brush);
        PInvokeCore.Rectangle(hdc, 10, 10, 100, 100);
        HENHMETAFILE hemf = PInvokeCore.CloseEnhMetaFile(hdc);

        Metafile metafile = new(henhmetafile: (nint)hemf.Value, deleteEmf: true);
        metafile.Size.Should().Be(new Size(90, 90));

        List<EmfPlusRecordType> recordTypes = [];
        using Graphics graphics = Graphics.FromHwnd(0);
        graphics.EnumerateMetafile(
            metafile,
            default(Point),
            (recordType, flags, dataSize, data, _) =>
            {
                recordTypes.Add(recordType);
                return true;
            });

        recordTypes.Should().BeEquivalentTo(
            [
                EmfPlusRecordType.EmfHeader,
                EmfPlusRecordType.EmfCreatePen,
                EmfPlusRecordType.EmfSelectObject,
                EmfPlusRecordType.EmfCreateBrushIndirect,
                EmfPlusRecordType.EmfSelectObject,
                EmfPlusRecordType.EmfRectangle,
                EmfPlusRecordType.EmfEof
            ]);
    }

    #region Recording targets

    // A pixel frame twice as wide as the 16x16 drawing, so a recording sized to the drawing instead is detected.
    private static readonly Rectangle s_recordingFrame = new(0, 0, 32, 16);
    private static readonly RectangleF s_recordingFrameF = s_recordingFrame;

    // Overloads without a frame unit use GdiCompatible (0.01 mm) units. Their size in pixels depends on the
    // reference device's resolution, so only the unconverted frame saved in the header is asserted. The
    // floating-point frame has fractional extents that GDI+ rounds rather than truncates.
    private static readonly Rectangle s_gdiCompatibleFrame = new(0, 0, 2000, 1500);
    private static readonly RectangleF s_gdiCompatibleFrameF = new(0, 0, 2000.75f, 1500.25f);

    public static TheoryData<string> RecordingConstructor_TestData() =>
    [
        "Hdc_Rectangle",
        "Hdc_EmfType",
        "Hdc_RectangleF",
        "Hdc_RectangleF_Unit",
        "Hdc_RectangleF_Unit_EmfType",
        "Hdc_RectangleF_Unit_EmfType_Description",
        "Hdc_Rectangle_Unit",
        "Hdc_Rectangle_Unit_EmfType",
        "Hdc_EmfType_Description",
        "Hdc_Rectangle_Unit_EmfType_Description",
        "File_Hdc",
        "File_Hdc_EmfType",
        "File_Hdc_RectangleF",
        "File_Hdc_RectangleF_Unit",
        "File_Hdc_RectangleF_Unit_EmfType",
        "File_Hdc_RectangleF_Unit_Description",
        "File_Hdc_RectangleF_Unit_EmfType_Description",
        "File_Hdc_Rectangle",
        "File_Hdc_Rectangle_Unit",
        "File_Hdc_Rectangle_Unit_EmfType",
        "File_Hdc_Rectangle_Unit_Description",
        "File_Hdc_EmfType_Description",
        "File_Hdc_Rectangle_Unit_EmfType_Description",
        "Stream_Hdc",
        "Stream_Hdc_EmfType",
        "Stream_Hdc_RectangleF",
        "Stream_Hdc_RectangleF_Unit",
        "Stream_Hdc_RectangleF_Unit_EmfType",
        "Stream_Hdc_Rectangle",
        "Stream_Hdc_Rectangle_Unit",
        "Stream_Hdc_Rectangle_Unit_EmfType",
        "Stream_Hdc_EmfType_Description",
        "Stream_Hdc_RectangleF_Unit_EmfType_Description",
        "Stream_Hdc_Rectangle_Unit_EmfType_Description"
    ];

    [Theory]
    [MemberData(nameof(RecordingConstructor_TestData))]
    public void RecordingConstructor_RecordsReplayableGeometry(string overload)
    {
        // Every recording constructor must capture drawing made through Graphics.FromImage, and once that
        // Graphics is disposed the recording must replay the same shapes from its memory, file or stream target.
        // A pixel frame must be kept rather than sizing the recording to the drawing. A frame given without a
        // unit is in 0.01 mm units and is checked in the header, where it is stored unconverted. How a frame is
        // converted and scaled on replay depends on the reference device's resolution, so replays only check
        // the drawing's shape.
        bool pixelFramed = overload.Contains("_Unit", StringComparison.Ordinal);
        bool unitlessFramed = !pixelFramed && overload.Contains("Rectangle", StringComparison.Ordinal);
        string path = GetTempMetafilePath();
        using MemoryStream stream = new();
        try
        {
            EmfType expectedType;
            using (Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb))
            using (Graphics referenceGraphics = Graphics.FromImage(reference))
            {
                nint hdc = referenceGraphics.GetHdc();
                try
                {
                    using Metafile recording = CreateRecording(overload, hdc, path, stream, out expectedType);
                    RecordStripes(recording);
                    if (pixelFramed)
                    {
                        // Until it is reopened, a finished recording reports a pixel frame unchanged.
                        Assert.Equal(s_recordingFrame, recording.GetMetafileHeader().Bounds);
                    }

                    if (overload.StartsWith("Hdc_", StringComparison.Ordinal))
                    {
                        Assert.Equal(ToMetafileType(expectedType), recording.GetMetafileHeader().Type);
                        AssertReplaysStripes(recording);
                        if (unitlessFramed)
                        {
                            AssertSerializedFrame(GetEnhancedMetafileBytes(recording));
                        }
                    }
                }
                finally
                {
                    referenceGraphics.ReleaseHdc(hdc);
                }
            }

            if (overload.StartsWith("File_", StringComparison.Ordinal))
            {
                Assert.Equal(0, stream.Length);
                AssertSerializedFrame(File.ReadAllBytes(path));
                using Metafile loaded = new(path);
                Assert.Equal(ToMetafileType(expectedType), loaded.GetMetafileHeader().Type);
                AssertReplaysStripes(loaded);
            }
            else if (overload.StartsWith("Stream_", StringComparison.Ordinal))
            {
                Assert.False(File.Exists(path));
                AssertSerializedFrame(stream.ToArray());
                stream.Position = 0;
                using Metafile loaded = new(stream);
                Assert.Equal(ToMetafileType(expectedType), loaded.GetMetafileHeader().Type);
                AssertReplaysStripes(loaded);
            }
            else
            {
                Assert.Equal(0, stream.Length);
                Assert.False(File.Exists(path));
            }
        }
        finally
        {
            DeleteFile(path);
        }

        void AssertSerializedFrame(byte[] bytes)
        {
            AssertEnhancedMetafileBytes(bytes);

            // Frames given in GdiCompatible units are stored unconverted in the header, so both axes, and the
            // rounding of fractional extents, can be verified without depending on the reference device.
            if (unitlessFramed)
            {
                Rectangle expected = overload.Contains("RectangleF", StringComparison.Ordinal)
                    ? Rectangle.FromLTRB(0, 0, 2001, 1500)
                    : Rectangle.FromLTRB(0, 0, 2000, 1500);
                Assert.Equal(expected, ReadEmfFrame(bytes));
            }
        }
    }

    private static Metafile CreateRecording(string overload, nint hdc, string path, Stream stream, out EmfType expectedType)
    {
        // Overloads without an EmfType record EmfPlusDual; explicit types use a non-default value so that
        // a constructor dropping its argument would be detected.
        const string Description = "description";
        expectedType = overload.Contains("EmfType", StringComparison.Ordinal) ? EmfType.EmfOnly : EmfType.EmfPlusDual;
        const EmfType Type = EmfType.EmfOnly;
        const MetafileFrameUnit Unit = MetafileFrameUnit.Pixel;
        Rectangle frame = s_recordingFrame;
        RectangleF frameF = s_recordingFrameF;

        Rectangle gdiFrame = s_gdiCompatibleFrame;
        RectangleF gdiFrameF = s_gdiCompatibleFrameF;
        return overload switch
        {
            "Hdc_Rectangle" => new(hdc, gdiFrame),
            "Hdc_EmfType" => new(hdc, Type),
            "Hdc_RectangleF" => new(hdc, gdiFrameF),
            "Hdc_RectangleF_Unit" => new(hdc, frameF, Unit),
            "Hdc_RectangleF_Unit_EmfType" => new(hdc, frameF, Unit, Type),
            "Hdc_RectangleF_Unit_EmfType_Description" => new(hdc, frameF, Unit, Type, Description),
            "Hdc_Rectangle_Unit" => new(hdc, frame, Unit),
            "Hdc_Rectangle_Unit_EmfType" => new(hdc, frame, Unit, Type),
            "Hdc_EmfType_Description" => new(hdc, Type, Description),
            "Hdc_Rectangle_Unit_EmfType_Description" => new(hdc, frame, Unit, Type, Description),
            "File_Hdc" => new(path, hdc),
            "File_Hdc_EmfType" => new(path, hdc, Type),
            "File_Hdc_RectangleF" => new(path, hdc, gdiFrameF),
            "File_Hdc_RectangleF_Unit" => new(path, hdc, frameF, Unit),
            "File_Hdc_RectangleF_Unit_EmfType" => new(path, hdc, frameF, Unit, Type),
            "File_Hdc_RectangleF_Unit_Description" => new(path, hdc, frameF, Unit, Description),
            "File_Hdc_RectangleF_Unit_EmfType_Description" => new(path, hdc, frameF, Unit, Type, Description),
            "File_Hdc_Rectangle" => new(path, hdc, gdiFrame),
            "File_Hdc_Rectangle_Unit" => new(path, hdc, frame, Unit),
            "File_Hdc_Rectangle_Unit_EmfType" => new(path, hdc, frame, Unit, Type),
            "File_Hdc_Rectangle_Unit_Description" => new(path, hdc, frame, Unit, Description),
            "File_Hdc_EmfType_Description" => new(path, hdc, Type, Description),
            "File_Hdc_Rectangle_Unit_EmfType_Description" => new(path, hdc, frame, Unit, Type, Description),
            "Stream_Hdc" => new(stream, hdc),
            "Stream_Hdc_EmfType" => new(stream, hdc, Type),
            "Stream_Hdc_RectangleF" => new(stream, hdc, gdiFrameF),
            "Stream_Hdc_RectangleF_Unit" => new(stream, hdc, frameF, Unit),
            "Stream_Hdc_RectangleF_Unit_EmfType" => new(stream, hdc, frameF, Unit, Type),
            "Stream_Hdc_Rectangle" => new(stream, hdc, gdiFrame),
            "Stream_Hdc_Rectangle_Unit" => new(stream, hdc, frame, Unit),
            "Stream_Hdc_Rectangle_Unit_EmfType" => new(stream, hdc, frame, Unit, Type),
            "Stream_Hdc_EmfType_Description" => new(stream, hdc, Type, Description),
            "Stream_Hdc_RectangleF_Unit_EmfType_Description" => new(stream, hdc, frameF, Unit, Type, Description),
            "Stream_Hdc_Rectangle_Unit_EmfType_Description" => new(stream, hdc, frame, Unit, Type, Description),
            _ => throw new ArgumentOutOfRangeException(nameof(overload))
        };
    }

    public static IEnumerable<TheoryDataRow<EmfType, string>> StreamPrefix_TestData()
    {
        foreach (EmfType emfType in Enum.GetValues<EmfType>())
        {
            yield return new(emfType, "NoFrame");
            yield return new(emfType, "Rectangle");
            yield return new(emfType, "RectangleF");
        }
    }

    [Theory]
    [MemberData(nameof(StreamPrefix_TestData))]
    public void RecordToStream_WritesAfterRecorderDisposed_PreservesCallerStream(EmfType emfType, string frameKind)
    {
        // A recording writes its metafile at the caller's current stream position, not at the end, and only when
        // the recording Graphics is disposed. Bytes before that position are kept, and disposing the Metafile leaves
        // the stream open. Each stream constructor implementation (no frame, integer frame, floating-point frame)
        // is covered.
        byte[] prefix = [1, 2, 3, 4];
        byte[] stale = [9, 9, 9, 9];
        using MemoryStream stream = new();
        stream.Write(prefix);
        stream.Write(stale);
        stream.Position = prefix.Length;
        using (Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb))
        using (Graphics referenceGraphics = Graphics.FromImage(reference))
        {
            nint hdc = referenceGraphics.GetHdc();
            try
            {
                using Metafile recording = frameKind switch
                {
                    "NoFrame" => new(stream, hdc, emfType, "description"),
                    "Rectangle" => new(stream, hdc, s_recordingFrame, MetafileFrameUnit.Pixel, emfType, "description"),
                    _ => new(stream, hdc, s_recordingFrameF, MetafileFrameUnit.Pixel, emfType, "description")
                };
                Graphics recorder = Graphics.FromImage(recording);
                try
                {
                    DrawStripes(recorder);
                    Assert.Equal([.. prefix, .. stale], stream.ToArray());
                }
                finally
                {
                    recorder.Dispose();
                }

                Assert.True(stream.Length > prefix.Length + stale.Length);
                Assert.Equal(stream.Length, stream.Position);
            }
            finally
            {
                referenceGraphics.ReleaseHdc(hdc);
            }
        }

        Assert.True(stream.CanRead);
        Assert.True(stream.CanWrite);
        Assert.True(stream.CanSeek);

        byte[] bytes = stream.ToArray();
        Assert.Equal(prefix, bytes[..prefix.Length]);
        AssertEnhancedMetafileBytes(bytes.AsSpan(prefix.Length));

        using MemoryStream metafileStream = new(bytes, prefix.Length, bytes.Length - prefix.Length);
        using Metafile loaded = new(metafileStream);
        Assert.Equal(ToMetafileType(emfType), loaded.GetMetafileHeader().Type);
        AssertReplaysStripes(loaded);
    }

    [Theory]
    [MemberData(nameof(EmfType_TestData))]
    public void RecordToFile_IsReadableOnlyAfterRecorderDisposed_MatchesStreamRecording(EmfType emfType)
    {
        // The target file is not a readable metafile until the recording Graphics is disposed. The finished
        // file holds the same records as an identical recording written to a stream, and both replay the drawing.
        string path = GetTempMetafilePath();
        using MemoryStream stream = new();
        try
        {
            using (Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb))
            using (Graphics referenceGraphics = Graphics.FromImage(reference))
            {
                nint hdc = referenceGraphics.GetHdc();
                try
                {
                    using (Metafile recording = new(path, hdc, s_recordingFrame, MetafileFrameUnit.Pixel, emfType))
                    {
                        Graphics recorder = Graphics.FromImage(recording);
                        try
                        {
                            DrawStripes(recorder);
                            Assert.Throws<ExternalException>(() => new Metafile(path).Dispose());
                        }
                        finally
                        {
                            recorder.Dispose();
                        }

                        using Metafile finished = new(path);
                        Assert.Equal(ToMetafileType(emfType), finished.GetMetafileHeader().Type);
                    }

                    using Metafile streamRecording = new(stream, hdc, s_recordingFrame, MetafileFrameUnit.Pixel, emfType);
                    RecordStripes(streamRecording);
                }
                finally
                {
                    referenceGraphics.ReleaseHdc(hdc);
                }
            }

            byte[] fileBytes = File.ReadAllBytes(path);
            AssertEnhancedMetafileBytes(fileBytes);
            AssertSameRecords(stream.ToArray(), fileBytes);

            using Metafile loaded = new(path);
            AssertReplaysStripes(loaded);
            stream.Position = 0;
            using Metafile loadedFromStream = new(stream);
            AssertReplaysStripes(loadedFromStream);
        }
        finally
        {
            DeleteFile(path);
        }
    }

    public static TheoryData<string> RecordingDescription_TestData() =>
    [
        string.Empty,
        "description",
        "application\0picture\0",
        new string('d', 300)
    ];

    public static IEnumerable<TheoryDataRow<string, bool>> PixelFrameOrigin_TestData()
    {
        foreach (string target in (string[])["Hdc", "File", "Stream"])
        {
            yield return new(target, false);
            yield return new(target, true);
        }
    }

    [Theory]
    [MemberData(nameof(PixelFrameOrigin_TestData))]
    public void RecordingConstructor_PixelFrameOrigin_IsKept(string target, bool floatingPoint)
    {
        // A pixel frame that does not start at the origin keeps its position and size: a finished recording
        // reports it unchanged before it is reopened, on every target, and saved recordings are complete
        // metafiles. The saved frame is converted to 0.01 mm units using the reference device's resolution, so
        // its value is not asserted.
        string path = GetTempMetafilePath();
        try
        {
            using MemoryStream stream = new();
            using Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb);
            using Graphics referenceGraphics = Graphics.FromImage(reference);
            nint hdc = referenceGraphics.GetHdc();
            try
            {
                Rectangle frame = new(3, 5, 32, 16);
                RectangleF frameF = frame;
                const MetafileFrameUnit Unit = MetafileFrameUnit.Pixel;
                using Metafile recording = (target, floatingPoint) switch
                {
                    ("Hdc", true) => new(hdc, frameF, Unit, EmfType.EmfPlusDual, "description"),
                    ("Hdc", false) => new(hdc, frame, Unit, EmfType.EmfPlusDual, "description"),
                    ("File", true) => new(path, hdc, frameF, Unit, EmfType.EmfPlusDual, "description"),
                    ("File", false) => new(path, hdc, frame, Unit, EmfType.EmfPlusDual, "description"),
                    ("Stream", true) => new(stream, hdc, frameF, Unit, EmfType.EmfPlusDual, "description"),
                    _ => new(stream, hdc, frame, Unit, EmfType.EmfPlusDual, "description")
                };
                using (Graphics recorder = Graphics.FromImage(recording))
                {
                    recorder.FillRectangle(Brushes.Red, 3, 5, 8, 16);
                    recorder.FillRectangle(Brushes.Blue, 11, 5, 8, 16);
                }

                Assert.Equal(frame, recording.GetMetafileHeader().Bounds);
            }
            finally
            {
                referenceGraphics.ReleaseHdc(hdc);
            }

            switch (target)
            {
                case "File":
                    Assert.Equal(0, stream.Length);
                    AssertEnhancedMetafileBytes(File.ReadAllBytes(path));
                    break;
                case "Stream":
                    Assert.False(File.Exists(path));
                    AssertEnhancedMetafileBytes(stream.ToArray());
                    break;
                default:
                    Assert.Equal(0, stream.Length);
                    Assert.False(File.Exists(path));
                    break;
            }
        }
        finally
        {
            DeleteFile(path);
        }
    }

    [Fact]
    public void RecordToFile_RectangleInvalidPath_ThrowsBeforeCreatingFile()
    {
        // The integer-frame file overloads validate their path before recording: null, empty and embedded-NUL
        // paths are rejected, and nothing is created at the valid part of a path with an embedded NUL.
        string validPrefix = GetTempMetafilePath();
        string withNul = validPrefix + "\0.tmp";
        using Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        nint hdc = referenceGraphics.GetHdc();
        try
        {
            const MetafileFrameUnit Unit = MetafileFrameUnit.Pixel;
            Rectangle frame = s_recordingFrame;
            Func<string, Metafile>[] constructors =
            [
                path => new(path, hdc, frame),
                path => new(path, hdc, frame, Unit),
                path => new(path, hdc, frame, Unit, EmfType.EmfOnly),
                path => new(path, hdc, frame, Unit, "description"),
                path => new(path, hdc, frame, Unit, EmfType.EmfOnly, "description")
            ];

            foreach (Func<string, Metafile> create in constructors)
            {
                AssertExtensions.Throws<ArgumentNullException>("path", () => create(null!));
                AssertExtensions.Throws<ArgumentException>("path", null, () => create(string.Empty));
                AssertExtensions.Throws<ArgumentException>("path", null, () => create(withNul));
                Assert.False(File.Exists(validPrefix));
            }
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
            DeleteFile(validPrefix);
        }
    }

    [Theory]
    [MemberData(nameof(RecordingDescription_TestData))]
    public void RecordingDescription_IsAcceptedWithoutChangingRecordedMetafile(string description)
    {
        // GDI+ on Windows accepts a description but does not embed it, so stream and file recordings with
        // any description, including empty, long and multi-part values, have no description in their header,
        // hold the same records as a recording without one and replay the same drawing.
        string path = GetTempMetafilePath();
        try
        {
            using MemoryStream withoutDescription = new();
            using MemoryStream withDescription = new();
            using (Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb))
            using (Graphics referenceGraphics = Graphics.FromImage(reference))
            {
                nint hdc = referenceGraphics.GetHdc();
                try
                {
                    using (Metafile recording = new(
                        withoutDescription, hdc, s_recordingFrame, MetafileFrameUnit.Pixel, EmfType.EmfPlusDual, null))
                    {
                        RecordStripes(recording);
                    }

                    using (Metafile recording = new(
                        withDescription, hdc, s_recordingFrame, MetafileFrameUnit.Pixel, EmfType.EmfPlusDual, description))
                    {
                        RecordStripes(recording);
                    }

                    using (Metafile recording = new(
                        path, hdc, s_recordingFrame, MetafileFrameUnit.Pixel, EmfType.EmfPlusDual, description))
                    {
                        RecordStripes(recording);
                    }
                }
                finally
                {
                    referenceGraphics.ReleaseHdc(hdc);
                }
            }

            byte[] expected = withoutDescription.ToArray();
            AssertEnhancedMetafileBytes(expected);
            foreach (byte[] actual in (byte[][])[withDescription.ToArray(), File.ReadAllBytes(path)])
            {
                AssertEnhancedMetafileBytes(actual);

                // ENHMETAHEADER.nDescription and offDescription are at offsets 60 and 64.
                Assert.Equal(0, BitConverter.ToInt32(actual, 60));
                Assert.Equal(0, BitConverter.ToInt32(actual, 64));
                AssertSameRecords(expected, actual);

                using MemoryStream actualStream = new(actual);
                using Metafile loaded = new(actualStream);
                AssertReplaysStripes(loaded);
            }
        }
        finally
        {
            DeleteFile(path);
        }
    }

    [Fact]
    public void Recording_PreservesCallerReferenceHdc()
    {
        // The reference HDC only describes the recording device: recording to memory, a file or a stream does not
        // draw on it or take ownership of it, so the caller can still draw through it, reuse it for further
        // recordings and release it afterwards.
        string path = GetTempMetafilePath();
        using Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        using MemoryStream stream = new();
        try
        {
            nint hdc = referenceGraphics.GetHdc();
            try
            {
                using (Metafile memory = new(hdc, s_recordingFrame, MetafileFrameUnit.Pixel, EmfType.EmfPlusOnly))
                {
                    RecordStripes(memory);
                    AssertReplaysStripes(memory);
                }

                using (Metafile file = new(path, hdc, s_recordingFrame, MetafileFrameUnit.Pixel, EmfType.EmfOnly))
                {
                    RecordStripes(file);
                }

                using (Metafile toStream = new(stream, hdc, s_recordingFrame, MetafileFrameUnit.Pixel, EmfType.EmfPlusDual))
                {
                    RecordStripes(toStream);
                }

                using (Metafile last = new(hdc, s_recordingFrame, MetafileFrameUnit.Pixel, EmfType.EmfOnly))
                {
                    RecordStripes(last);
                    AssertReplaysStripes(last);
                }

                // The caller's HDC is still live and still targets the reference bitmap after every recording.
                using Graphics viaHdc = Graphics.FromHdc(hdc);
                viaHdc.FillRectangle(Brushes.Green, 8, 8, 2, 2);
            }
            finally
            {
                referenceGraphics.ReleaseHdc(hdc);
            }

            using (Metafile loaded = new(path))
            {
                AssertReplaysStripes(loaded);
            }

            stream.Position = 0;
            using (Metafile loaded = new(stream))
            {
                AssertReplaysStripes(loaded);
            }
        }
        finally
        {
            DeleteFile(path);
        }

        // Only the block drawn through the HDC is painted: the recordings did not draw on the reference bitmap.
        for (int y = 0; y < reference.Height; y++)
        {
            for (int x = 0; x < reference.Width; x++)
            {
                Color pixel = reference.GetPixel(x, y);
                if (x >= 8 && y >= 8)
                {
                    Assert.Equal((Color.Green.R, Color.Green.G, Color.Green.B), (pixel.R, pixel.G, pixel.B));
                }
                else
                {
                    Assert.Equal(0, pixel.A);
                }
            }
        }

        referenceGraphics.FillRectangle(Brushes.Green, 0, 0, 10, 10);
        Assert.Equal(Color.Green.ToArgb(), reference.GetPixel(5, 5).ToArgb());
    }

    [Theory]
    [MemberData(nameof(EmfType_TestData))]
    public void Recording_SaveRequiresDisposedRecorder_AndRecorderIsSingleUse(EmfType emfType)
    {
        // A recording cannot be saved while its Graphics is still open. Once that Graphics is disposed the
        // recording is finished: it saves and replays, and a second recording Graphics cannot be created.
        using Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        nint hdc = referenceGraphics.GetHdc();
        try
        {
            using Metafile recording = new(hdc, s_recordingFrame, MetafileFrameUnit.Pixel, emfType);
            using MemoryStream saved = new();
            using (Graphics recorder = Graphics.FromImage(recording))
            {
                DrawStripes(recorder);
                Assert.Throws<ExternalException>(() => recording.Save(saved, ImageFormat.Png));
            }

            Assert.Throws<ExternalException>(() => Graphics.FromImage(recording).Dispose());

            saved.SetLength(0);
            recording.Save(saved, ImageFormat.Png);
            saved.Position = 0;
            using Bitmap png = new(saved);
            Assert.Equal(ImageFormat.Png, png.RawFormat);

            // The saved image covers the whole pixel frame and holds the drawing.
            Assert.Equal(s_recordingFrame.Size, png.Size);
            AssertStripes(png);
            AssertReplaysStripes(recording);
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }
    }

    public static IEnumerable<TheoryDataRow<float, float, MetafileFrameUnit>> InvalidRecordingFrame_TestData()
    {
        foreach (MetafileFrameUnit unit in Enum.GetValues<MetafileFrameUnit>())
        {
            yield return new(-16, 16, unit);
            yield return new(16, -16, unit);
            if (unit != MetafileFrameUnit.GdiCompatible)
            {
                yield return new(16, 0, unit);
                yield return new(0, 16, unit);
            }
        }

        yield return new(float.NaN, 16, MetafileFrameUnit.Pixel);
        yield return new(16, float.PositiveInfinity, MetafileFrameUnit.Pixel);
    }

    [Theory]
    [MemberData(nameof(InvalidRecordingFrame_TestData))]
    public void RecordingConstructor_InvalidFrame_ThrowsExternalException(float width, float height, MetafileFrameUnit unit)
    {
        // Frames with a negative extent, a non-finite extent, or a zero extent in a measured unit are rejected
        // by every recording target and frame type.
        RectangleF frame = new(0, 0, width, height);
        string path = GetTempMetafilePath();
        try
        {
            using MemoryStream stream = new();
            using Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb);
            using Graphics referenceGraphics = Graphics.FromImage(reference);
            nint hdc = referenceGraphics.GetHdc();
            try
            {
                Assert.Throws<ExternalException>(() => new Metafile(hdc, frame, unit, EmfType.EmfPlusDual));
                Assert.Throws<ExternalException>(() => new Metafile(path, hdc, frame, unit, EmfType.EmfPlusDual));
                Assert.Throws<ExternalException>(() => new Metafile(stream, hdc, frame, unit, EmfType.EmfPlusDual));
                if (float.IsFinite(width) && float.IsFinite(height))
                {
                    Rectangle integerFrame = Rectangle.Truncate(frame);
                    Assert.Throws<ExternalException>(() => new Metafile(hdc, integerFrame, unit, EmfType.EmfPlusDual));
                    Assert.Throws<ExternalException>(() => new Metafile(path, hdc, integerFrame, unit, EmfType.EmfPlusDual));
                    Assert.Throws<ExternalException>(() => new Metafile(stream, hdc, integerFrame, unit, EmfType.EmfPlusDual));
                }
            }
            finally
            {
                referenceGraphics.ReleaseHdc(hdc);
            }
        }
        finally
        {
            DeleteFile(path);
        }
    }

    [Fact]
    public void RecordingConstructor_EmptyFrame_DependsOnFrameType()
    {
        // An empty Rectangle means "no frame" and records the drawing, while an empty RectangleF is passed through
        // as a zero-size frame, which is rejected for measured units. Memory, stream and file targets behave alike.
        // How much of the drawing falls within the bounds of a recording without a frame depends on the reference
        // device's resolution, so only the start of the drawing is checked on replay.
        string path = GetTempMetafilePath();
        using Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        using MemoryStream stream = new();
        nint hdc = referenceGraphics.GetHdc();
        try
        {
            using (Metafile recording = new(hdc, Rectangle.Empty, MetafileFrameUnit.Pixel, EmfType.EmfPlusDual))
            {
                RecordStripes(recording);
                AssertReplaysDrawingStart(recording);
            }

            using (Metafile recording = new(stream, hdc, Rectangle.Empty, MetafileFrameUnit.Pixel, EmfType.EmfPlusDual))
            {
                RecordStripes(recording);
            }

            stream.Position = 0;
            using (Metafile loaded = new(stream))
            {
                AssertReplaysDrawingStart(loaded);
            }

            using (Metafile recording = new(path, hdc, Rectangle.Empty, MetafileFrameUnit.Pixel, EmfType.EmfPlusDual))
            {
                RecordStripes(recording);
            }

            using (Metafile loaded = new(path))
            {
                AssertReplaysDrawingStart(loaded);
            }

            DeleteFile(path);
            Assert.Throws<ExternalException>(() => new Metafile(hdc, RectangleF.Empty, MetafileFrameUnit.Pixel, EmfType.EmfPlusDual));
            Assert.Throws<ExternalException>(() =>
                new Metafile(new MemoryStream(), hdc, RectangleF.Empty, MetafileFrameUnit.Pixel, EmfType.EmfPlusDual));
            Assert.Throws<ExternalException>(() =>
                new Metafile(path, hdc, RectangleF.Empty, MetafileFrameUnit.Pixel, EmfType.EmfPlusDual));
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
            DeleteFile(path);
        }
    }

    [Theory]
    [MemberData(nameof(EmfType_Invalid_TestData))]
    public void RecordToStream_RectangleFInvalidEmfType_ThrowsArgumentException(EmfType emfType)
    {
        // The floating-point frame stream overloads forward the type unchanged, so out-of-range values are rejected.
        using MemoryStream stream = new();
        using Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        nint hdc = referenceGraphics.GetHdc();
        try
        {
            AssertExtensions.Throws<ArgumentException>(null, () =>
                new Metafile(stream, hdc, s_recordingFrameF, MetafileFrameUnit.Pixel, emfType));
            AssertExtensions.Throws<ArgumentException>(null, () =>
                new Metafile(stream, hdc, s_recordingFrameF, MetafileFrameUnit.Pixel, emfType, "description"));
            Assert.Equal(0, stream.Length);
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }
    }

    [Theory]
    [MemberData(nameof(MetafileFrameUnit_Invalid_TestData))]
    public void RecordToStream_RectangleFInvalidFrameUnit_ThrowsArgumentException(MetafileFrameUnit frameUnit)
    {
        // The floating-point frame stream overloads forward the frame unit unchanged, so out-of-range values are rejected.
        using MemoryStream stream = new();
        using Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb);
        using Graphics referenceGraphics = Graphics.FromImage(reference);
        nint hdc = referenceGraphics.GetHdc();
        try
        {
            AssertExtensions.Throws<ArgumentException>(null, () => new Metafile(stream, hdc, s_recordingFrameF, frameUnit));
            AssertExtensions.Throws<ArgumentException>(null, () =>
                new Metafile(stream, hdc, s_recordingFrameF, frameUnit, EmfType.EmfOnly));
            AssertExtensions.Throws<ArgumentException>(null, () =>
                new Metafile(stream, hdc, s_recordingFrameF, frameUnit, EmfType.EmfOnly, "description"));
            Assert.Equal(0, stream.Length);
        }
        finally
        {
            referenceGraphics.ReleaseHdc(hdc);
        }
    }

    private static void AssertEnhancedMetafileBytes(ReadOnlySpan<byte> bytes)
    {
        // ENHMETAHEADER: record type 1 (EMR_HEADER), " EMF" signature at offset 40, and the total byte count
        // at offset 48, which must cover exactly the bytes written.
        Assert.True(bytes.Length > 88);
        Assert.Equal(1, BitConverter.ToInt32(bytes[..4]));
        Assert.Equal(0x464D4520, BitConverter.ToInt32(bytes[40..44]));
        Assert.Equal(bytes.Length, BitConverter.ToInt32(bytes[48..52]));
    }

    private static void AssertSameRecords(byte[] expected, byte[] actual)
    {
        // Compares the type and size of every EMF record, and the full contents of the classic GDI drawing
        // records. The header holds sizes converted with the reference device's resolution, and the comment
        // records that carry EMF+ data start with an EMF+ header holding that resolution, so their contents are
        // not compared; EMF+ drawing is checked by replaying instead.
        const int EmrHeader = 1;
        const int EmrGdiComment = 70;
        List<(int Type, int Offset, int Size)> expectedRecords = GetRecords(expected);
        List<(int Type, int Offset, int Size)> actualRecords = GetRecords(actual);
        Assert.Equal(expected.Length, actual.Length);
        Assert.Equal(
            expectedRecords.Select(record => (record.Type, record.Size)),
            actualRecords.Select(record => (record.Type, record.Size)));

        for (int i = 0; i < expectedRecords.Count; i++)
        {
            (int type, int offset, int size) = expectedRecords[i];
            if (type is not EmrHeader and not EmrGdiComment)
            {
                Assert.Equal(
                    expected.AsSpan(offset, size).ToArray(),
                    actual.AsSpan(actualRecords[i].Offset, size).ToArray());
            }
        }

        static List<(int Type, int Offset, int Size)> GetRecords(byte[] bytes)
        {
            List<(int Type, int Offset, int Size)> records = [];
            for (int offset = 0; offset < bytes.Length;)
            {
                int type = BitConverter.ToInt32(bytes, offset);
                int size = BitConverter.ToInt32(bytes, offset + 4);
                Assert.True(size >= 8 && offset + size <= bytes.Length, $"Record {records.Count} has size {size}.");
                records.Add((type, offset, size));
                offset += size;
            }

            return records;
        }
    }

    private static Rectangle ReadEmfFrame(ReadOnlySpan<byte> bytes)
    {
        // ENHMETAHEADER.rclFrame is an inclusive-exclusive RECTL at offset 24, in 0.01 mm units.
        return Rectangle.FromLTRB(
            BitConverter.ToInt32(bytes[24..28]),
            BitConverter.ToInt32(bytes[28..32]),
            BitConverter.ToInt32(bytes[32..36]),
            BitConverter.ToInt32(bytes[36..40]));
    }

    public static IEnumerable<TheoryDataRow<bool, bool, EmfType>> GdiCompatibleFrame_TestData()
    {
        foreach (EmfType emfType in Enum.GetValues<EmfType>())
        {
            yield return new(false, false, emfType);
            yield return new(false, true, emfType);
            yield return new(true, false, emfType);
            yield return new(true, true, emfType);
        }
    }

    [Theory]
    [MemberData(nameof(GdiCompatibleFrame_TestData))]
    public void RecordingConstructor_GdiCompatibleFrame_IsStoredInHeader(bool toFile, bool floatingPoint, EmfType emfType)
    {
        // A frame given in GdiCompatible units is written unconverted: the origin and both extents are kept,
        // and a floating-point frame is rounded rather than truncated to whole 0.01 mm units.
        string path = GetTempMetafilePath();
        try
        {
            using MemoryStream stream = new();
            using (Bitmap reference = new(10, 10, PixelFormat.Format32bppArgb))
            using (Graphics referenceGraphics = Graphics.FromImage(reference))
            {
                nint hdc = referenceGraphics.GetHdc();
                try
                {
                    RectangleF frameF = new(100.75f, 50.25f, 3999f, 2000.75f);
                    Rectangle frame = new(100, 50, 3999, 2000);
                    const MetafileFrameUnit Unit = MetafileFrameUnit.GdiCompatible;
                    using Metafile recording = (toFile, floatingPoint) switch
                    {
                        (true, true) => new(path, hdc, frameF, Unit, emfType, "description"),
                        (true, false) => new(path, hdc, frame, Unit, emfType, "description"),
                        (false, true) => new(stream, hdc, frameF, Unit, emfType, "description"),
                        (false, false) => new(stream, hdc, frame, Unit, emfType, "description")
                    };
                    RecordStripes(recording);
                }
                finally
                {
                    referenceGraphics.ReleaseHdc(hdc);
                }
            }

            byte[] bytes = toFile ? File.ReadAllBytes(path) : stream.ToArray();
            AssertEnhancedMetafileBytes(bytes);
            Assert.Equal(
                floatingPoint ? Rectangle.FromLTRB(101, 50, 4100, 2051) : Rectangle.FromLTRB(100, 50, 4099, 2050),
                ReadEmfFrame(bytes));
        }
        finally
        {
            DeleteFile(path);
        }
    }

    private static void RecordStripes(Metafile recording)
    {
        using Graphics recorder = Graphics.FromImage(recording);
        DrawStripes(recorder);
    }

    private static void DrawStripes(Graphics graphics)
    {
        // A red stripe beside a blue stripe whose lower half is green, so replays can verify that the bottom of
        // the drawing survived as well as its left-to-right order.
        graphics.FillRectangle(Brushes.Red, 0, 0, 8, 16);
        graphics.FillRectangle(Brushes.Blue, 8, 0, 8, 8);
        graphics.FillRectangle(Brushes.Lime, 8, 8, 8, 8);
    }

    private static void AssertReplaysStripes(Image image)
    {
        // Playback scales the metafile's frame onto the target. How a frame is converted and scaled depends on the
        // reference device and the metafile type, so only the drawing's shape is asserted. The target is never
        // smaller than the metafile, so a large frame cannot shrink the stripes below a pixel.
        using Bitmap target = new(Math.Max(64, image.Width), Math.Max(64, image.Height));
        using (Graphics graphics = Graphics.FromImage(target))
        {
            graphics.DrawImage(image, new Rectangle(0, 0, target.Width, target.Height));
        }

        AssertStripes(target);
    }

    private static void AssertReplaysDrawingStart(Image image)
    {
        // The red stripe at the start of the drawing replays at the target's origin.
        using Bitmap target = new(64, 64);
        using (Graphics graphics = Graphics.FromImage(target))
        {
            graphics.DrawImage(image, new Rectangle(0, 0, target.Width, target.Height));
        }

        Assert.Equal(Color.Red.ToArgb(), target.GetPixel(0, 0).ToArgb());
    }

    private static byte[] GetEnhancedMetafileBytes(Metafile recording)
    {
        // Reads the bytes of a memory recording, so that its unconverted header can be checked like a saved one.
        // Taking the handle invalidates the Metafile, so this must be its last use.
        HENHMETAFILE hemf = (HENHMETAFILE)recording.GetHenhmetafile();
        try
        {
            byte[] bytes = new byte[PInvokeCore.GetEnhMetaFileBits(hemf, Span<byte>.Empty)];
            Assert.Equal((uint)bytes.Length, PInvokeCore.GetEnhMetaFileBits(hemf, bytes));
            return bytes;
        }
        finally
        {
            PInvokeCore.DeleteEnhMetaFile(hemf);
        }
    }

    private static void AssertStripes(Bitmap target)
    {
        // Each axis of a replay may be scaled differently, so the drawing is checked by comparing edges along the
        // same axis only: both stripes start at the top, the red stripe meets the right stripe without overlapping
        // it, the blue and green halves of the right stripe line up and meet, and the green half ends level with
        // the red stripe.
        Rectangle red = Rectangle.Empty;
        Rectangle blue = Rectangle.Empty;
        Rectangle green = Rectangle.Empty;
        for (int y = 0; y < target.Height; y++)
        {
            for (int x = 0; x < target.Width; x++)
            {
                int argb = target.GetPixel(x, y).ToArgb();
                if (argb == Color.Red.ToArgb())
                {
                    red = Include(red, x, y);
                }
                else if (argb == Color.Blue.ToArgb())
                {
                    blue = Include(blue, x, y);
                }
                else if (argb == Color.Lime.ToArgb())
                {
                    green = Include(green, x, y);
                }
            }
        }

        Assert.Equal(Color.Red.ToArgb(), target.GetPixel(0, 0).ToArgb());
        Assert.False(blue.IsEmpty, "The top of the right stripe was not replayed.");
        Assert.False(green.IsEmpty, "The bottom of the right stripe was not replayed.");
        Assert.InRange(blue.Left, red.Right, red.Right + 1);
        Assert.InRange(green.Left, red.Right, red.Right + 1);
        Assert.Equal(0, red.Top);
        Assert.Equal(0, blue.Top);
        Assert.InRange(green.Top, blue.Bottom - 1, blue.Bottom + 1);
        Assert.InRange(green.Left, blue.Left - 1, blue.Left + 1);
        Assert.InRange(green.Right, blue.Right - 1, blue.Right + 1);
        Assert.InRange(green.Bottom, red.Bottom - 1, red.Bottom + 1);

        // Playback can map the frame's edges with a skew of up to one source row or column, so equal parts of the
        // drawing are compared with a tolerance proportional to their replayed size; losing a large part of either
        // still fails.
        int rightStripeHeight = blue.Height + green.Height;
        Assert.True(
            Math.Abs(blue.Height - green.Height) <= Math.Max(1, rightStripeHeight / 8),
            $"Blue spans {blue} but green spans {green}.");
        int stripesWidth = red.Width + blue.Width;
        Assert.True(
            Math.Abs(red.Width - blue.Width) <= Math.Max(1, stripesWidth / 8),
            $"Red spans {red} but blue spans {blue}.");

        static Rectangle Include(Rectangle bounds, int x, int y) => bounds.IsEmpty
            ? new Rectangle(x, y, 1, 1)
            : Rectangle.FromLTRB(
                Math.Min(bounds.Left, x),
                Math.Min(bounds.Top, y),
                Math.Max(bounds.Right, x + 1),
                Math.Max(bounds.Bottom, y + 1));
    }

    private static MetafileType ToMetafileType(EmfType type) => type switch
    {
        EmfType.EmfOnly => MetafileType.Emf,
        EmfType.EmfPlusDual => MetafileType.EmfPlusDual,
        EmfType.EmfPlusOnly => MetafileType.EmfPlusOnly,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private static string GetTempMetafilePath() => Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.emf");

    #endregion
}
