// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using NativeEncoderParameters = Windows.Win32.Graphics.GdiPlus.EncoderParameters;

namespace System.Drawing.Imaging.Tests;

public class EncoderParametersTests
{
    [Fact]
    public void Ctor_Default()
    {
        using EncoderParameters ep = new();
        Assert.NotNull(ep.Param);
        Assert.Equal(new EncoderParameter[1], ep.Param);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void Ctor_Count_Default(int count)
    {
        // A requested size, including zero, creates that many unassigned slots.
        using EncoderParameters ep = new(count);
        Assert.NotNull(ep.Param);
        Assert.Equal(new EncoderParameter[count], ep.Param);
    }

    [Fact]
    public void Ctor_NegativeCount_ThrowsOverflowException()
    {
        // A negative count cannot create an array.
        Assert.Throws<OverflowException>(() => new EncoderParameters(-1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Param_Success(bool populated)
    {
        // Assigning an array keeps the caller's exact array, even if its slot is unassigned.
        using EncoderParameter? parameter = populated ? new EncoderParameter(Encoder.Quality, 80L) : null;
        EncoderParameter[] entries = [parameter!];
        using EncoderParameters ep = new() { Param = entries };

        Assert.Same(entries, ep.Param);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public unsafe void Dispose_Success(bool populated)
    {
        // Disposal clears the array and releases a populated slot, but tolerates an unassigned slot.
        using EncoderParameter? parameter = populated ? new EncoderParameter(Encoder.Quality, 80L) : null;
        EncoderParameters ep = new() { Param = [parameter!] };
        if (parameter is not null)
        {
            Assert.NotEqual(IntPtr.Zero, (nint)parameter.ToNative().Value);
        }

        ep.Dispose();

        Assert.Null(ep.Param);
        if (parameter is not null)
        {
            Assert.Equal(IntPtr.Zero, (nint)parameter.ToNative().Value);
        }
    }

    [Fact]
    public unsafe void Param_Replace_DisposeOwnsOnlyCurrentArray()
    {
        // The displaced parameter remains the caller's responsibility; disposal releases every current entry.
        using EncoderParameter displaced = new(Encoder.Quality, 80L);
        using EncoderParameter compression = new(Encoder.Compression, (long)EncoderValue.CompressionLZW);
        using EncoderParameter depth = new(Encoder.ColorDepth, 24L);
        nint displacedValue = (nint)displaced.ToNative().Value;
        Assert.NotEqual(IntPtr.Zero, displacedValue);
        Assert.NotEqual(IntPtr.Zero, (nint)compression.ToNative().Value);
        Assert.NotEqual(IntPtr.Zero, (nint)depth.ToNative().Value);

        EncoderParameter[] replacement = [compression, null!, depth];
        using (EncoderParameters ep = new() { Param = [displaced] })
        {
            ep.Param = replacement;
            Assert.Same(replacement, ep.Param);
            Assert.Equal(displacedValue, (nint)displaced.ToNative().Value);
        }

        Assert.Equal(displacedValue, (nint)displaced.ToNative().Value);
        Assert.Equal(IntPtr.Zero, (nint)compression.ToNative().Value);
        Assert.Equal(IntPtr.Zero, (nint)depth.ToNative().Value);
    }

    [Fact]
    public void Dispose_Repeated_ThrowsNullReferenceException()
    {
        // Disposing an empty array works once; the second call sees the cleared property.
        EncoderParameters ep = new(0);

        ep.Dispose();

        Assert.Null(ep.Param);
        Assert.Throws<NullReferenceException>(ep.Dispose);
    }

    [Fact]
    public void Param_NullArray_IsStoredAndCannotBeDisposed()
    {
        // A null array can be assigned, but disposal does not treat it as an empty array.
        EncoderParameters ep = new() { Param = null! };

        Assert.Null(ep.Param);
        Assert.Throws<NullReferenceException>(ep.Dispose);
    }

    [Fact]
    public void Save_ReplacementParameters_CanBeReused()
    {
        // Saving with a replacement array uses both TIFF settings without consuming the caller's parameters.
        ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().Single(c => c.FormatID == ImageFormat.Tiff.Guid);
        using Bitmap bitmap = new(2, 2, PixelFormat.Format32bppArgb);
        using EncoderParameters ep = new()
        {
            Param = [new(Encoder.Compression, (long)EncoderValue.CompressionNone), new(Encoder.ColorDepth, 24L)]
        };

        const int CompressionTag = 0x0103;
        const ushort TiffNoCompression = 1;
        for (int save = 0; save < 2; save++)
        {
            using MemoryStream stream = new();
            bitmap.Save(stream, codec, ep);
            stream.Position = 0;
            using Image decoded = Image.FromStream(stream);

            Assert.Equal(ImageFormat.Tiff.Guid, decoded.RawFormat.Guid);
            Assert.Equal(PixelFormat.Format24bppRgb, decoded.PixelFormat);
            PropertyItem compression = Assert.IsType<PropertyItem>(decoded.GetPropertyItem(CompressionTag));
            Assert.Equal(TiffNoCompression, BitConverter.ToUInt16(compression.Value, 0));
        }
    }

    [Fact]
    public void Save_EmptyParameterArray_ThrowsArgumentException()
    {
        // The JPEG encoder rejects a non-null array with zero entries, but accepts omitting the collection.
        ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().Single(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using Bitmap bitmap = new(2, 2);
        using EncoderParameters ep = new(0);
        using MemoryStream stream = new();

        Assert.Throws<ArgumentException>(() => bitmap.Save(stream, codec, ep));
        Assert.Equal(0, stream.Length);

        bitmap.Save(stream, codec, encoderParams: null);
        stream.Position = 0;
        using Image decoded = Image.FromStream(stream);
        Assert.Equal(ImageFormat.Jpeg.Guid, decoded.RawFormat.Guid);
        Assert.Equal(bitmap.Size, decoded.Size);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public unsafe void Save_NullElement_ThrowsNullReferenceException(int nullIndex)
    {
        // A null slot stops marshaling before encoding, even after an earlier valid entry was marshaled.
        ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().Single(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using Bitmap bitmap = new(2, 2);
        using EncoderParameters ep = new(2);
        EncoderParameter quality = new(Encoder.Quality, 80L);
        ep.Param[1 - nullIndex] = quality;
        nint value = (nint)quality.ToNative().Value;
        Assert.NotEqual(IntPtr.Zero, value);
        using MemoryStream stream = new();

        Assert.Throws<NullReferenceException>(() => bitmap.Save(stream, codec, ep));

        Assert.Equal(0, stream.Length);
        Assert.Equal(value, (nint)quality.ToNative().Value);
    }

    [Fact]
    public unsafe void ConvertFromNative_CopiesValueBuffer()
    {
        // The returned parameter must not share storage with the caller's native value buffer.
        const int Quality = 80;
        nint source = Marshal.AllocHGlobal(sizeof(int));
        try
        {
            Marshal.WriteInt32(source, Quality);
            NativeEncoderParameters native = new() { Count = 1 };
            native.Parameters[0] = new()
            {
                Guid = Encoder.Quality.Guid,
                NumberOfValues = 1,
                Type = (uint)EncoderParameterValueType.ValueTypeLong,
                Value = (void*)source
            };

            using EncoderParameters ep = EncoderParameters.ConvertFromNative(&native);
            EncoderParameter entry = Assert.Single(ep.Param);
            nint value = (nint)entry.ToNative().Value;
            if (value == source)
            {
                // In the failure case, avoid freeing the same allocation twice.
                source = IntPtr.Zero;
                Assert.Fail("The returned parameter borrowed the native value buffer.");
            }

            Assert.NotEqual(IntPtr.Zero, value);
            Marshal.WriteInt32(source, 0);
            Assert.Equal(Quality, Marshal.ReadInt32(value));
        }
        finally
        {
            Marshal.FreeHGlobal(source);
        }
    }

    [Fact]
    public unsafe void GetEncoderParameterList_DisposeOwnsReturnedValues()
    {
        // The TIFF list owns copied values that remain available after disposing the image.
        ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().Single(c => c.FormatID == ImageFormat.Tiff.Guid);
        using Bitmap bitmap = new(1, 1);
        EncoderParameter[] entries;
        using (EncoderParameters ep = Assert.IsType<EncoderParameters>(bitmap.GetEncoderParameterList(codec.Clsid)))
        {
            bitmap.Dispose();
            entries = ep.Param;
            EncoderParameter compression = Assert.Single(entries, p => p.Encoder.Guid == Encoder.Compression.Guid);
            Assert.Equal(EncoderParameterValueType.ValueTypeLong, compression.ValueType);
            void* values = compression.ToNative().Value;
            Assert.NotEqual(IntPtr.Zero, (nint)values);
            Assert.Contains(
                (int)EncoderValue.CompressionLZW,
                new ReadOnlySpan<int>(values, compression.NumberOfValues).ToArray());
            Assert.All(entries, p => Assert.NotEqual(IntPtr.Zero, (nint)p.ToNative().Value));
        }

        Assert.All(entries, p => Assert.Equal(IntPtr.Zero, (nint)p.ToNative().Value));
    }
}
