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
}
