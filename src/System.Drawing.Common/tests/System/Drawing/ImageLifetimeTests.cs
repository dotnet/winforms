// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace System.Drawing.Tests;

public unsafe class ImageLifetimeTests
{
    private static readonly Color s_markerColor = Color.FromArgb(255, 200, 30, 60);

    [Theory]
    [InlineData(nameof(Bitmap))]
    [InlineData("BitmapFromStream")]
    [InlineData(nameof(Metafile))]
    public void Dispose_CalledRepeatedly_IsNoOpAfterFirstCall(string kind)
    {
        // Disposing an image more than once must be harmless: the first call releases the GDI+ image and
        // later calls must neither throw nor touch the already released native handle.
        Image image = kind switch
        {
            nameof(Bitmap) => new Bitmap(4, 4),
            "BitmapFromStream" => new Bitmap(new MemoryStream(CreatePngBytes())),
            _ => new Metafile(new MemoryStream(GetEnhancedMetafileBytes()))
        };

        image.Dispose();
        image.Dispose();
        image.Dispose();

        Action action = () => _ = image.Width;
        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("Bitmap")]
    [InlineData("BitmapUseIcm")]
    [InlineData("ImageFromStream")]
    [InlineData("ImageFromStreamUseIcm")]
    [InlineData("ImageFromStreamWithoutValidation")]
    [InlineData("Metafile")]
    public void Dispose_ImageLoadedFromStream_DoesNotCloseCallerStream(string kind)
    {
        // The caller owns the stream passed to an image constructor or Image.FromStream overload; disposing the
        // image must release the native image without disposing the caller's stream.
        byte[] data = kind == "Metafile" ? GetEnhancedMetafileBytes() : CreatePngBytes();
        using TrackingMemoryStream stream = new(data);

        Image image = kind switch
        {
            "Bitmap" => new Bitmap(stream),
            "BitmapUseIcm" => new Bitmap(stream, useIcm: true),
            "ImageFromStream" => Image.FromStream(stream),
            "ImageFromStreamUseIcm" => Image.FromStream(stream, useEmbeddedColorManagement: true),
            "ImageFromStreamWithoutValidation" => Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false),
            _ => new Metafile(stream)
        };

        image.Width.Should().BeGreaterThan(0);
        image.Dispose();

        stream.DisposeCount.Should().Be(0);
        stream.CanRead.Should().BeTrue();
        stream.Position = 0;
        stream.ReadByte().Should().Be(data[0]);
    }

    [Fact]
    public void Dispose_RecordingMetafile_LeavesCallerStreamOpenWithRecordedData()
    {
        // A metafile recorded into a caller supplied stream writes the complete recording to that stream;
        // disposing the metafile (even repeatedly) must leave the stream open so the caller can read it back.
        using TrackingMemoryStream stream = new();
        using (Bitmap reference = new(10, 10))
        using (Graphics referenceGraphics = Graphics.FromImage(reference))
        {
            nint hdc = referenceGraphics.GetHdc();
            try
            {
                Metafile recording = new(stream, hdc, EmfType.EmfPlusOnly);
                using (Graphics graphics = Graphics.FromImage(recording))
                {
                    graphics.FillRectangle(Brushes.Red, 0, 0, 5, 5);
                }

                recording.Dispose();
                recording.Dispose();
            }
            finally
            {
                referenceGraphics.ReleaseHdc(hdc);
            }
        }

        stream.DisposeCount.Should().Be(0);
        stream.Length.Should().BeGreaterThan(0);

        stream.Position = 0;
        using Metafile playback = new(stream);
        MetafileHeader header = playback.GetMetafileHeader();
        header.Type.Should().Be(MetafileType.EmfPlusOnly);
        header.EmfPlusHeaderSize.Should().BeGreaterThan(0);
        header.MetafileSize.Should().Be((int)stream.Length);

        // The drawing itself must be in the caller's stream, not just a readable header.
        GetFilledRectangles(stream.ToArray()).Should().Equal(new RectangleF(0, 0, 5, 5));
    }

    [Fact]
    public void FromStream_NonSeekableStream_ImageOutlivesSourceStream()
    {
        // Non-seekable input is buffered when the image is created, so the image must stay fully usable
        // after the caller closes the original stream.
        TrackingMemoryStream inner = new(CreatePngBytes());
        ImageTests.NonSeekableStreamWrapper stream = new(inner);

        using Image image = Image.FromStream(stream);
        stream.Dispose();
        inner.DisposeCount.Should().Be(1);

        Bitmap bitmap = image.Should().BeOfType<Bitmap>().Subject;
        bitmap.GetPixel(1, 1).Should().Be(s_markerColor);
        bitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(255, Color.White));

        using Bitmap clone = (Bitmap)image.Clone();
        clone.GetPixel(1, 1).Should().Be(s_markerColor);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Clone_DisposeEitherInstance_OtherRemainsUsable(bool disposeOriginal)
    {
        // A clone owns an independent native image, so disposing either the original or the clone must
        // not invalidate the other instance.
        Bitmap original = CreateMarkedBitmap();
        Bitmap clone = (Bitmap)original.Clone();

        Bitmap disposed = disposeOriginal ? original : clone;
        Bitmap survivor = disposeOriginal ? clone : original;

        disposed.Dispose();

        try
        {
            Action action = () => disposed.GetPixel(1, 1);
            action.Should().Throw<ArgumentException>();

            survivor.GetPixel(1, 1).Should().Be(s_markerColor);
            survivor.Size.Should().Be(new Size(4, 4));
        }
        finally
        {
            survivor.Dispose();
        }
    }

    [Fact]
    public void GetThumbnailImage_DisposeSource_ThumbnailRemainsUsable()
    {
        // A thumbnail is a new image with its own native lifetime and must survive disposal of its source.
        Bitmap source = new(8, 8);
        using (Graphics graphics = Graphics.FromImage(source))
        {
            graphics.Clear(s_markerColor);
        }

        using Image thumbnail = source.GetThumbnailImage(2, 2, null, 0);
        source.Dispose();

        thumbnail.Size.Should().Be(new Size(2, 2));
        ((Bitmap)thumbnail).GetPixel(0, 0).Should().Be(s_markerColor);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dispose_MetafileFromEmfHandle_HonorsDeleteEmf(bool deleteEmf)
    {
        // Disposing a metafile created from an enhanced metafile handle deletes that handle only when the
        // metafile was given ownership through deleteEmf; otherwise the caller still owns the handle. Repeated
        // disposal must not touch the handle again.
        HENHMETAFILE hemf = CreateEnhancedMetafile();
        Metafile? metafile = null;

        try
        {
            metafile = new((nint)hemf.Value, deleteEmf);
            metafile.Size.Should().Be(new Size(90, 90));
            IsValidEnhancedMetafile(hemf).Should().BeTrue();

            metafile.Dispose();
            IsValidEnhancedMetafile(hemf).Should().Be(!deleteEmf);

            metafile.Dispose();
            IsValidEnhancedMetafile(hemf).Should().Be(!deleteEmf);
        }
        finally
        {
            metafile?.Dispose();

            // The metafile is released at this point, so delete the handle only if it is still live.
            if (IsValidEnhancedMetafile(hemf))
            {
                PInvokeCore.DeleteEnhMetaFile(hemf);
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Finalizer_UndisposedMetafileFromEmfHandle_HonorsDeleteEmf(bool deleteEmf)
    {
        // When a metafile created from an enhanced metafile handle is never disposed, finalization must release
        // the native image and delete the handle only if the metafile owns it.
        HENHMETAFILE hemf = CreateEnhancedMetafile();
        bool reclaimed = false;

        try
        {
            CollectUntilReclaimed(CreateAndAbandonMetafile(hemf, deleteEmf));
            reclaimed = true;
            IsValidEnhancedMetafile(hemf).Should().Be(!deleteEmf);
        }
        finally
        {
            // An owning metafile that was not reclaimed may still be finalized later and delete the handle, so
            // only delete a handle that is still live after the metafile is gone (or that it never owned).
            if ((reclaimed || !deleteEmf) && IsValidEnhancedMetafile(hemf))
            {
                PInvokeCore.DeleteEnhMetaFile(hemf);
            }
        }
    }

    [Theory]
    [InlineData(nameof(Bitmap))]
    [InlineData(nameof(Metafile))]
    public void Finalizer_UndisposedImageFromStream_LeavesCallerStreamOpen(string kind)
    {
        // Finalizing an image loaded from a caller owned stream must not dispose that stream.
        bool isMetafile = kind == nameof(Metafile);
        byte[] data = isMetafile ? GetEnhancedMetafileBytes() : CreatePngBytes();
        using TrackingMemoryStream stream = new(data);

        WeakReference image = CreateAndAbandonStreamImage(stream, isMetafile);
        CollectUntilReclaimed(image);

        stream.DisposeCount.Should().Be(0);
        stream.Position = 0;
        stream.ReadByte().Should().Be(data[0]);
    }

    [Theory]
    [InlineData(nameof(Bitmap), false)]
    [InlineData(nameof(Bitmap), true)]
    [InlineData(nameof(Metafile), false)]
    [InlineData(nameof(Metafile), true)]
    public void Release_ImageFromStream_ReleasesNativeStreamReference(string kind, bool finalize)
    {
        // GDI+ may keep a native reference to the source stream while the image is alive (bitmaps decode lazily
        // from it); once the image is released through disposal or finalization, no native reference may remain,
        // so the caller's stream must become collectable.
        (WeakReference stream, Image? disposedImage) = CreateReleasedStreamImage(kind == nameof(Metafile), finalize);

        // A disposed image that the caller still references must not keep the stream alive either.
        CollectUntilReclaimed(stream);
        GC.KeepAlive(disposedImage);
    }

    [Theory]
    [InlineData(nameof(Bitmap), false)]
    [InlineData(nameof(Bitmap), true)]
    [InlineData(nameof(Metafile), false)]
    [InlineData(nameof(Metafile), true)]
    public void Release_ImageFromFile_UnlocksSourceFile(string kind, bool finalize)
    {
        // GDI+ keeps the source file of a file-backed image open until the native image is released, so the
        // file lock is a direct observable of native release through both disposal and finalization.
        bool isMetafile = kind == nameof(Metafile);
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}{(isMetafile ? ".emf" : ".png")}");
        File.WriteAllBytes(path, isMetafile ? GetEnhancedMetafileBytes() : CreatePngBytes());

        try
        {
            if (finalize)
            {
                CollectUntilReclaimed(CreateAndAbandonFileImage(path, isMetafile));
                AssertFileUnlocked(path);
            }
            else
            {
                Image image = isMetafile ? new Metafile(path) : new Bitmap(path);
                AssertFileLocked(path);

                // The first disposal alone must release the file; later disposals must be harmless no-ops.
                image.Dispose();
                AssertFileUnlocked(path);
                image.Dispose();
                AssertFileUnlocked(path);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void FromFile_Dispose_UnlocksSourceFile(bool? useEmbeddedColorManagement)
    {
        // An image returned by Image.FromFile keeps its source file locked against exclusive access while it is
        // alive, with or without embedded color management; disposing the image must release the file.
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.png");
        File.WriteAllBytes(path, CreatePngBytes());

        Image? image = null;
        try
        {
            image = useEmbeddedColorManagement is { } useIcm ? Image.FromFile(path, useIcm) : Image.FromFile(path);
            image.Should().BeOfType<Bitmap>().Which.GetPixel(1, 1).Should().Be(s_markerColor);
            AssertFileLocked(path);

            image.Dispose();
            AssertFileUnlocked(path);
        }
        finally
        {
            image?.Dispose();
            File.Delete(path);
        }
    }

    [Fact]
    public void Dispose_AfterGetHenhmetafile_LeavesReturnedHandleOwnedByCaller()
    {
        // GetHenhmetafile transfers ownership of the enhanced metafile handle to the caller, so disposing
        // the metafile afterwards must not delete the returned handle.
        Metafile metafile = new((nint)CreateEnhancedMetafile().Value, deleteEmf: true);
        HENHMETAFILE hemf = (HENHMETAFILE)metafile.GetHenhmetafile();

        try
        {
            metafile.Dispose();
            metafile.Dispose();

            IsValidEnhancedMetafile(hemf).Should().BeTrue();
        }
        finally
        {
            metafile.Dispose();
            if (IsValidEnhancedMetafile(hemf))
            {
                PInvokeCore.DeleteEnhMetaFile(hemf);
            }
        }
    }

    [Fact]
    public void GetObjectData_Bitmap_DataRoundTripsThroughSerializationConstructor()
    {
        // Legacy metadata contains only a byte-array payload that recreates the bitmap after the source is disposed.
        SerializationInfo info = CreateSerializationInfo();
        using (Bitmap source = CreateMarkedBitmap())
        {
            GetObjectData(source, info);
        }

        byte[] data = GetImageData(info);
        data.Should().NotBeEmpty();

        using Bitmap roundTripped = InvokeSerializationConstructor<Bitmap>(info);
        roundTripped.Size.Should().Be(new Size(4, 4));
        roundTripped.GetPixel(1, 1).Should().Be(s_markerColor);
        roundTripped.GetPixel(0, 0).Should().Be(Color.FromArgb(255, Color.White));
    }

    [Fact]
    public void GetObjectData_DisposedBitmap_ThrowsArgumentException()
    {
        // Serializing a disposed bitmap must fail with the same exception as other disposed image access.
        Bitmap bitmap = new(1, 1);
        bitmap.Dispose();

        SerializationInfo info = CreateSerializationInfo();
        Action action = () => GetObjectData(bitmap, info);
        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SerializationConstructor_InvalidData_CreatesImageWithoutNativeHandle()
    {
        // Deserializing corrupt image data is tolerated for compatibility; the resulting object has no native
        // image, so member access fails like a disposed image and disposal (including repeated) is a no-op.
        SerializationInfo info = CreateSerializationInfo();
        info.AddValue("Data", new byte[] { 1, 2, 3, 4 }, typeof(byte[]));

        Bitmap bitmap = InvokeSerializationConstructor<Bitmap>(info);

        Action action = () => _ = bitmap.Width;
        action.Should().Throw<ArgumentException>();

        bitmap.Dispose();
        bitmap.Dispose();
    }

    [Fact]
    public void SerializationConstructor_MissingData_ThrowsSerializationException()
    {
        // Missing metadata is rejected before the fallback for unreadable image bytes.
        SerializationInfo info = CreateSerializationInfo();

        var exception = Assert.Throws<TargetInvocationException>(() =>
        {
            using Bitmap bitmap = InvokeSerializationConstructor<Bitmap>(info);
        });
        Assert.IsType<SerializationException>(exception.InnerException);
    }

    [Theory]
    [InlineData("bitmap_173x183_indexed_8bit.bmp")]
    [InlineData("16x16_nonindexed_24bit.png")]
    [InlineData("81773-interlaced.gif")]
    public void SerializationConstructor_ExistingImageFileData_LoadsBitmap(string fileName)
    {
        // Serialized payloads contain encoded image bytes, so the serialization constructor must load data
        // produced independently of the current writer, such as existing image files.
        string path = Helpers.GetTestBitmapPath(fileName);
        SerializationInfo info = CreateSerializationInfo();
        info.AddValue("Data", File.ReadAllBytes(path), typeof(byte[]));

        using Bitmap expected = new(path);
        using Bitmap bitmap = InvokeSerializationConstructor<Bitmap>(info);

        bitmap.Size.Should().Be(expected.Size);
        bitmap.RawFormat.Should().Be(expected.RawFormat);
        bitmap.GetPixel(0, 0).Should().Be(expected.GetPixel(0, 0));
        bitmap.GetPixel(expected.Width / 2, expected.Height / 2)
            .Should().Be(expected.GetPixel(expected.Width / 2, expected.Height / 2));
    }

    [Fact]
    public void GetObjectData_Metafile_WritesDecodableImageData()
    {
        // Serializing a metafile writes one byte-array field containing a raster image that can be decoded
        // by both Bitmap and the metafile serialization constructor after the source is disposed.
        SerializationInfo info = CreateSerializationInfo();
        using (Metafile source = new((nint)CreateEnhancedMetafile().Value, deleteEmf: true))
        {
            GetObjectData(source, info);
        }

        byte[] data = GetImageData(info);
        using Bitmap decoded = new(new MemoryStream(data));
        decoded.RawFormat.Should().Be(ImageFormat.Png);
        decoded.Width.Should().BeGreaterThan(0);
        decoded.Height.Should().BeGreaterThan(0);

        // The metafile's rectangle is filled with the marker color inside a thin border, so the drawing must
        // survive serialization at the center of the raster regardless of the rendered size.
        decoded.GetPixel(decoded.Width / 2, decoded.Height / 2).Should().Be(s_markerColor);

        using Metafile deserialized = InvokeSerializationConstructor<Metafile>(info);
        deserialized.Size.Should().Be(decoded.Size);
        deserialized.RawFormat.Should().Be(ImageFormat.Png);
    }

    [Fact]
    public void SerializationConstructor_EnhancedMetafileData_LoadsMetafile()
    {
        // The metafile serialization constructor must recreate a metafile from serialized enhanced metafile bytes.
        SerializationInfo info = CreateSerializationInfo();
        info.AddValue("Data", GetEnhancedMetafileBytes(), typeof(byte[]));

        using Metafile metafile = InvokeSerializationConstructor<Metafile>(info);

        metafile.Size.Should().Be(new Size(90, 90));
        metafile.RawFormat.Should().Be(ImageFormat.Emf);
        metafile.GetMetafileHeader().IsEmf().Should().BeTrue();
    }

    private static Bitmap CreateMarkedBitmap()
    {
        Bitmap bitmap = new(4, 4, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
        }

        bitmap.SetPixel(1, 1, s_markerColor);
        return bitmap;
    }

    private static byte[] CreatePngBytes()
    {
        using Bitmap bitmap = CreateMarkedBitmap();
        using MemoryStream stream = new();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static HENHMETAFILE CreateEnhancedMetafile()
    {
        HDC hdc = PInvokeCore.CreateEnhMetaFile(HDC.Null, default, null, default(PCWSTR));
        using (CreatePenScope pen = new(Color.Red))
        using (SelectObjectScope penScope = new(hdc, pen))
        using (CreateBrushScope brush = new(s_markerColor))
        using (SelectObjectScope brushScope = new(hdc, brush))
        {
            PInvokeCore.Rectangle(hdc, 10, 10, 100, 100);
        }

        return PInvokeCore.CloseEnhMetaFile(hdc);
    }

    private static byte[] GetEnhancedMetafileBytes()
    {
        HENHMETAFILE hemf = CreateEnhancedMetafile();
        try
        {
            uint length = PInvokeCore.GetEnhMetaFileBits(hemf, 0, null);
            byte[] buffer = new byte[length];
            PInvokeCore.GetEnhMetaFileBits(hemf, buffer);
            return buffer;
        }
        finally
        {
            PInvokeCore.DeleteEnhMetaFile(hemf);
        }
    }

    private static List<RectangleF> GetFilledRectangles(byte[] emf)
    {
        // EMF+ records are embedded in EMR_GDICOMMENT records whose comment data starts with the "EMF+"
        // signature. Each EMF+ record has a 16-bit type, 16-bit flags, 32-bit total size and 32-bit data size.
        // A FillRects payload is a brush id and a rectangle count followed by the rectangles, stored as 16-bit
        // integers when the compressed flag is set and as floats otherwise.
        const uint EmrGdiComment = 70;
        const uint EmfPlusSignature = 0x2B464D45;
        const ushort CompressedFlag = 0x4000;

        List<RectangleF> rectangles = [];
        long offset = 0;
        while (offset + 8 <= emf.Length)
        {
            uint recordType = BitConverter.ToUInt32(emf, (int)offset);
            long recordSize = BitConverter.ToUInt32(emf, (int)offset + 4);
            if (recordSize < 8 || offset + recordSize > emf.Length)
            {
                break;
            }

            if (recordType == EmrGdiComment && recordSize >= 16 && BitConverter.ToUInt32(emf, (int)offset + 12) == EmfPlusSignature)
            {
                long commentEnd = Math.Min(offset + 12 + BitConverter.ToUInt32(emf, (int)offset + 8), offset + recordSize);
                long plusOffset = offset + 16;
                while (plusOffset + 12 <= commentEnd)
                {
                    EmfPlusRecordType plusType = (EmfPlusRecordType)BitConverter.ToUInt16(emf, (int)plusOffset);
                    ushort plusFlags = BitConverter.ToUInt16(emf, (int)plusOffset + 2);
                    long plusSize = BitConverter.ToUInt32(emf, (int)plusOffset + 4);
                    long plusDataSize = BitConverter.ToUInt32(emf, (int)plusOffset + 8);
                    if (plusSize < 12 || plusDataSize > plusSize - 12 || plusOffset + plusSize > commentEnd)
                    {
                        break;
                    }

                    if (plusType == EmfPlusRecordType.FillRects && plusDataSize >= 8)
                    {
                        int data = (int)plusOffset + 12;
                        long count = BitConverter.ToUInt32(emf, data + 4);
                        bool compressed = (plusFlags & CompressedFlag) != 0;
                        long rectangleSize = compressed ? 8 : 16;
                        if (count <= (plusDataSize - 8) / rectangleSize)
                        {
                            for (int i = 0; i < count; i++)
                            {
                                int rectangle = data + 8 + (int)(i * rectangleSize);
                                rectangles.Add(compressed
                                    ? new RectangleF(
                                        BitConverter.ToInt16(emf, rectangle),
                                        BitConverter.ToInt16(emf, rectangle + 2),
                                        BitConverter.ToInt16(emf, rectangle + 4),
                                        BitConverter.ToInt16(emf, rectangle + 6))
                                    : new RectangleF(
                                        BitConverter.ToSingle(emf, rectangle),
                                        BitConverter.ToSingle(emf, rectangle + 4),
                                        BitConverter.ToSingle(emf, rectangle + 8),
                                        BitConverter.ToSingle(emf, rectangle + 12)));
                            }
                        }
                    }

                    plusOffset += plusSize;
                }
            }

            offset += recordSize;
        }

        return rectangles;
    }

    // GetObjectType can keep reporting a deleted enhanced metafile handle for a while, whereas
    // GetEnhMetaFileBits fails as soon as the handle is deleted.
    private static bool IsValidEnhancedMetafile(HENHMETAFILE hemf) => PInvokeCore.GetEnhMetaFileBits(hemf, 0, null) != 0;

    private static void CollectUntilReclaimed(WeakReference reference)
    {
        for (int i = 0; i < 10 && reference.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        reference.IsAlive.Should().BeFalse();
        GC.WaitForPendingFinalizers();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndAbandonMetafile(HENHMETAFILE hemf, bool deleteEmf)
    {
        Metafile metafile = new((nint)hemf.Value, deleteEmf);
        metafile.Size.Should().Be(new Size(90, 90));
        return new WeakReference(metafile);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Stream, Image? DisposedImage) CreateReleasedStreamImage(bool isMetafile, bool finalize)
    {
        MemoryStream stream = new(isMetafile ? GetEnhancedMetafileBytes() : CreatePngBytes());
        Image image = isMetafile ? new Metafile(stream) : new Bitmap(stream);
        image.Width.Should().BeGreaterThan(0);

        if (finalize)
        {
            return (new WeakReference(stream), null);
        }

        image.Dispose();
        return (new WeakReference(stream), image);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndAbandonFileImage(string path, bool isMetafile)
    {
        Image image = isMetafile ? new Metafile(path) : new Bitmap(path);
        AssertFileLocked(path);
        return new WeakReference(image);
    }

    private static void AssertFileLocked(string path)
    {
        Action action = () => new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
        action.Should().Throw<IOException>();
    }

    private static void AssertFileUnlocked(string path)
    {
        using FileStream exclusive = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        exclusive.Length.Should().BeGreaterThan(0);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndAbandonStreamImage(Stream stream, bool isMetafile)
    {
        Image image = isMetafile ? new Metafile(stream) : new Bitmap(stream);
        image.Width.Should().BeGreaterThan(0);
        return new WeakReference(image);
    }

#pragma warning disable SYSLIB0050 // Type or member is obsolete
    private static SerializationInfo CreateSerializationInfo() => new(typeof(Image), new FormatterConverter());

    private static void GetObjectData(Image image, SerializationInfo info) =>
        ((ISerializable)image).GetObjectData(info, default);
#pragma warning restore SYSLIB0050

    private static byte[] GetImageData(SerializationInfo info)
    {
        Assert.Equal(1, info.MemberCount);
        SerializationInfoEnumerator entries = info.GetEnumerator();
        Assert.True(entries.MoveNext());
        Assert.Equal("Data", entries.Name);
        Assert.Equal(typeof(byte[]), entries.ObjectType);

        return Assert.IsType<byte[]>(entries.Value);
    }

    private static T InvokeSerializationConstructor<T>(SerializationInfo info) where T : Image
    {
        ConstructorInfo? constructor = typeof(T).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            [typeof(SerializationInfo), typeof(StreamingContext)]);

        constructor.Should().NotBeNull();
        return (T)constructor!.Invoke([info, default(StreamingContext)]);
    }

    private sealed class TrackingMemoryStream : MemoryStream
    {
        public TrackingMemoryStream()
        {
        }

        public TrackingMemoryStream(byte[] buffer) : base(buffer)
        {
        }

        public int DisposeCount { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCount++;
            }

            base.Dispose(disposing);
        }
    }
}
