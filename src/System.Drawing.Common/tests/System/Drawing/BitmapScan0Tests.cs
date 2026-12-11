// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace System.Drawing.Tests;

/// <summary>
///  Tests for <see cref="Bitmap(int, int, int, PixelFormat, IntPtr)"/> when the caller supplies the pixel memory.
/// </summary>
public unsafe class BitmapScan0Tests
{
    private const byte Canary = 0xA5;
    private const int GuardSize = 16;

    // Black, red, green, blue and white use only zero or maximum channel values, so 16bpp colors convert exactly.
    private static readonly Color[] s_packed16bppColors =
    [
        Color.FromArgb(0xFF, 0x00, 0x00, 0x00),
        Color.FromArgb(0xFF, 0xFF, 0x00, 0x00),
        Color.FromArgb(0xFF, 0x00, 0xFF, 0x00),
        Color.FromArgb(0xFF, 0x00, 0x00, 0xFF),
        Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF)
    ];

    // A bitmap built over caller memory must read each logical row from scan0 + y * stride, for tight and
    // padded four-byte-aligned strides, for top-down (positive) and bottom-up (negative) strides, and for
    // indexed, packed RGB and alpha pixel formats. Padding bytes must be ignored and left untouched.
    [Theory]
    [InlineData(PixelFormat.Format32bppArgb, 3, 4, 0, false)]
    [InlineData(PixelFormat.Format32bppArgb, 3, 4, 0, true)]
    [InlineData(PixelFormat.Format32bppArgb, 3, 4, 8, false)]
    [InlineData(PixelFormat.Format32bppArgb, 3, 4, 8, true)]
    [InlineData(PixelFormat.Format32bppPArgb, 2, 3, 4, false)]
    [InlineData(PixelFormat.Format32bppPArgb, 2, 3, 4, true)]
    [InlineData(PixelFormat.Format32bppRgb, 2, 3, 0, false)]
    [InlineData(PixelFormat.Format32bppRgb, 2, 3, 0, true)]
    [InlineData(PixelFormat.Format24bppRgb, 1, 1, 0, false)]
    [InlineData(PixelFormat.Format24bppRgb, 3, 4, 0, false)]
    [InlineData(PixelFormat.Format24bppRgb, 3, 4, 0, true)]
    [InlineData(PixelFormat.Format24bppRgb, 3, 4, 4, true)]
    [InlineData(PixelFormat.Format16bppRgb565, 3, 2, 0, false)]
    [InlineData(PixelFormat.Format16bppRgb565, 3, 2, 0, true)]
    [InlineData(PixelFormat.Format16bppRgb555, 2, 2, 0, false)]
    [InlineData(PixelFormat.Format16bppRgb555, 2, 2, 0, true)]
    [InlineData(PixelFormat.Format8bppIndexed, 5, 3, 0, false)]
    [InlineData(PixelFormat.Format8bppIndexed, 5, 3, 0, true)]
    [InlineData(PixelFormat.Format4bppIndexed, 3, 3, 0, false)]
    [InlineData(PixelFormat.Format4bppIndexed, 3, 3, 0, true)]
    [InlineData(PixelFormat.Format1bppIndexed, 1, 1, 0, false)]
    [InlineData(PixelFormat.Format1bppIndexed, 9, 2, 0, false)]
    [InlineData(PixelFormat.Format1bppIndexed, 9, 2, 0, true)]
    public void Ctor_CallerScan0_MapsRowsByStride(PixelFormat format, int width, int height, int extraPadding, bool negativeStride)
    {
        int stride = MinimumStride(width, format) + extraPadding;
        int mappedSize = stride * ReservedRows(height);
        using CallerHeapBlock block = new(mappedSize + 2 * GuardSize);
        Span<byte> all = block.Bytes;

        byte* mapped = block.Pointer + GuardSize;
        int signedStride = negativeStride ? -stride : stride;
        byte* scan0 = mapped + ScanRow(height) * stride;
        WritePattern(scan0, signedStride, width, height, format);
        byte[] expectedBytes = all.ToArray();

        using (Bitmap bitmap = new(width, height, signedStride, format, (nint)scan0))
        {
            block.ShouldStillBeAllocated();
            bitmap.Width.Should().Be(width);
            bitmap.Height.Should().Be(height);
            bitmap.PixelFormat.Should().Be(format);
            bitmap.RawFormat.Should().Be(ImageFormat.MemoryBmp);

            if ((format & PixelFormat.Indexed) != 0)
            {
                ApplyDistinctPalette(bitmap, format);
            }

            block.ShouldStillBeAllocated();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bitmap.GetPixel(x, y).ToArgb().Should().Be(ExpectedColor(format, x, y).ToArgb(), $"pixel ({x}, {y})");
                }
            }
        }

        // Neither reading pixels nor disposing the bitmap may change the caller's pixels, padding or guards.
        block.ShouldStillBeAllocated();
        all.ToArray().Should().Equal(expectedBytes);
    }

    // Drawing on a bitmap built over caller memory must write straight into that memory, row by row at the
    // supplied stride, without touching row padding or anything outside the mapped rows. Clear must reach every
    // logical row; then a mark on the last logical row must land at scan0 + (height - 1) * stride for both stride
    // signs, which fails if rows are drawn in reverse order or with the wrong stride.
    [Theory]
    [InlineData(PixelFormat.Format32bppArgb, 3, 3, 4, false)]
    [InlineData(PixelFormat.Format32bppArgb, 3, 3, 4, true)]
    [InlineData(PixelFormat.Format24bppRgb, 3, 2, 0, false)]
    [InlineData(PixelFormat.Format24bppRgb, 3, 2, 0, true)]
    public void Ctor_CallerScan0_DrawingWritesIntoCallerRows(PixelFormat format, int width, int height, int extraPadding, bool negativeStride)
    {
        int stride = MinimumStride(width, format) + extraPadding;
        using CallerHeapBlock block = new(stride * ReservedRows(height) + 2 * GuardSize);
        Span<byte> all = block.Bytes;

        byte* mapped = block.Pointer + GuardSize;
        int signedStride = negativeStride ? -stride : stride;
        byte* scan0 = mapped + ScanRow(height) * stride;
        int lastRow = height - 1;
        Color fill = Color.FromArgb(0xFF, 0x12, 0x34, 0x56);
        Color mark = Color.FromArgb(0xFF, 0xC8, 0x64, 0x0A);
        byte[] cleared = ExpectedDrawnBytes(block, scan0, signedStride, width, height, format, fill, markedRow: -1, mark);
        byte[] marked = ExpectedDrawnBytes(block, scan0, signedStride, width, height, format, fill, lastRow, mark);

        using (Bitmap bitmap = new(width, height, signedStride, format, (nint)scan0))
        {
            block.ShouldStillBeAllocated();
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                block.ShouldStillBeAllocated();
                graphics.Clear(fill);
                graphics.Flush(FlushIntention.Sync);

                block.ShouldStillBeAllocated();
                all.ToArray().Should().Equal(cleared);

                using SolidBrush brush = new(mark);
                graphics.FillRectangle(brush, 0, lastRow, width, 1);
            }

            // The drawing is already in the caller's rows while the bitmap is alive, not copied back on disposal.
            block.ShouldStillBeAllocated();
            all.ToArray().Should().Equal(marked);
        }

        block.ShouldStillBeAllocated();
        all.ToArray().Should().Equal(marked);
    }

    // The bitmap aliases the caller's allocation for its whole lifetime: caller writes are visible through
    // the live bitmap. Disposing the bitmap must not release or change the allocation, so the process heap
    // still reports it as allocated and its bytes match a snapshot taken before disposal; the caller can map
    // it again and is the one that finally frees it. The heap is queried before memory is read again.
    // Single-row cases pass the exact allocation base as scan0; multi-row cases pass an address inside it.
    [Theory]
    [InlineData(PixelFormat.Format32bppArgb, 1, false)]
    [InlineData(PixelFormat.Format32bppArgb, 1, true)]
    [InlineData(PixelFormat.Format32bppArgb, 2, false)]
    [InlineData(PixelFormat.Format32bppArgb, 2, true)]
    [InlineData(PixelFormat.Format24bppRgb, 2, true)]
    [InlineData(PixelFormat.Format8bppIndexed, 1, false)]
    [InlineData(PixelFormat.Format8bppIndexed, 2, false)]
    public void Ctor_CallerScan0_CallerKeepsOwnershipAfterDispose(PixelFormat format, int height, bool negativeStride)
    {
        const int Width = 2;
        int stride = MinimumStride(Width, format);
        int signedStride = negativeStride ? -stride : stride;
        int lastRow = height - 1;

        using CallerHeapBlock block = new(stride * ReservedRows(height));
        byte* scan0 = block.Pointer + ScanRow(height) * stride;
        WritePattern(scan0, signedStride, Width, height, format);
        byte[] beforeDispose;

        using (Bitmap bitmap = new(Width, height, signedStride, format, (nint)scan0))
        {
            block.ShouldStillBeAllocated();
            if ((format & PixelFormat.Indexed) != 0)
            {
                ApplyDistinctPalette(bitmap, format);
            }

            block.ShouldStillBeAllocated();
            bitmap.GetPixel(1, lastRow).ToArgb().Should().Be(ExpectedColor(format, 1, lastRow).ToArgb());

            // Rewrite the caller's rows while the bitmap is alive; the bitmap must show the new pixels.
            block.ShouldStillBeAllocated();
            WritePattern(scan0, signedStride, Width, height, format, rowShift: 1);
            bitmap.GetPixel(1, lastRow).ToArgb().Should().Be(ExpectedColor(format, 1, lastRow + 1).ToArgb());

            block.ShouldStillBeAllocated();
            beforeDispose = block.Bytes.ToArray();
        }

        block.ShouldStillBeAllocated();
        block.Bytes.ToArray().Should().Equal(beforeDispose);

        // The caller still owns usable memory and can build a new bitmap over the same allocation.
        WritePattern(scan0, signedStride, Width, height, format);
        using (Bitmap again = new(Width, height, signedStride, format, (nint)scan0))
        {
            block.ShouldStillBeAllocated();
            if ((format & PixelFormat.Indexed) != 0)
            {
                ApplyDistinctPalette(again, format);
            }

            block.ShouldStillBeAllocated();
            again.GetPixel(1, lastRow).ToArgb().Should().Be(ExpectedColor(format, 1, lastRow).ToArgb());
        }

        block.ShouldStillBeAllocated();
        block.Free().Should().BeTrue("the caller can release the allocation it still owns");
    }

    // A non-null scan0 requires a non-zero stride that is a multiple of four, and a pixel format GDI+ can map.
    // The storage is large enough for every row even if a bad value were accepted, and any bitmap that
    // was unexpectedly created is disposed before the storage is released.
    [Theory]
    [InlineData(1, 2, 0, PixelFormat.Format32bppArgb)]
    [InlineData(1, 2, 6, PixelFormat.Format32bppArgb)]
    [InlineData(1, 2, -6, PixelFormat.Format32bppArgb)]
    [InlineData(1, 2, 3, PixelFormat.Format24bppRgb)]
    [InlineData(1, 2, 10, PixelFormat.Format16bppRgb565)]
    [InlineData(1, 1, 8, PixelFormat.Indexed)]
    [InlineData(1, 1, 8, PixelFormat.Alpha)]
    public void Ctor_CallerScan0_InvalidStrideOrFormat_ThrowsArgumentException(int width, int height, int stride, PixelFormat format)
    {
        const int Size = 64;
        using CallerHeapBlock block = new(Size);
        nint scan0 = (nint)(block.Pointer + Size / 2);

        Action action = () =>
        {
            using Bitmap bitmap = new(width, height, stride, format, scan0);
        };

        action.Should().Throw<ArgumentException>();
        block.ShouldStillBeAllocated();
        block.Bytes.ToArray().Should().AllBeEquivalentTo(Canary);
    }

    // Canary-filled block with every logical row of 24bpp or 32bpp pixels set to fill, except markedRow.
    private static byte[] ExpectedDrawnBytes(
        CallerHeapBlock block,
        byte* scan0,
        int signedStride,
        int width,
        int height,
        PixelFormat format,
        Color fill,
        int markedRow,
        Color mark)
    {
        int bytesPerPixel = Image.GetPixelFormatSize(format) / 8;
        byte[] expected = new byte[block.Bytes.Length];
        expected.AsSpan().Fill(Canary);
        for (int y = 0; y < height; y++)
        {
            int rowOffset = (int)(scan0 + y * signedStride - block.Pointer);
            Color rowColor = y == markedRow ? mark : fill;
            for (int x = 0; x < width; x++)
            {
                int offset = rowOffset + x * bytesPerPixel;
                expected[offset] = rowColor.B;
                expected[offset + 1] = rowColor.G;
                expected[offset + 2] = rowColor.R;
                if (bytesPerPixel == 4)
                {
                    expected[offset + 3] = rowColor.A;
                }
            }
        }

        return expected;
    }

    private static int MinimumStride(int width, PixelFormat format)
        => (width * Image.GetPixelFormatSize(format) + 31) / 32 * 4;

    // scan0 is placed 2 * (height - 1) rows into storage that has the same number of rows after it. A regression
    // that flipped the stride sign, or moved scan0 to the opposite end of the image and kept stepping by the
    // stride, would then touch canary bytes and fail instead of leaving the allocation. One-row images start at
    // the allocation base.
    private static int ScanRow(int height) => 2 * (height - 1);

    private static int ReservedRows(int height) => 2 * ScanRow(height) + 1;

    // Row y receives the expected colors of row y + rowShift, so the caller can change the image in place.
    private static void WritePattern(byte* scan0, int signedStride, int width, int height, PixelFormat format, int rowShift = 0)
    {
        int bitsPerPixel = Image.GetPixelFormatSize(format);
        int dataBytes = (width * bitsPerPixel + 7) / 8;

        for (int y = 0; y < height; y++)
        {
            byte* row = scan0 + y * signedStride;
            new Span<byte>(row, dataBytes).Clear();

            for (int x = 0; x < width; x++)
            {
                int patternY = y + rowShift;
                Color color = ExpectedColor(format, x, patternY);
                switch (format)
                {
                    case PixelFormat.Format32bppPArgb:
                        // Store premultiplied channels: one third of the straight value at alpha 0x55.
                        row[x * 4] = (byte)(color.B / 3);
                        row[x * 4 + 1] = (byte)(color.G / 3);
                        row[x * 4 + 2] = (byte)(color.R / 3);
                        row[x * 4 + 3] = color.A;
                        break;
                    case PixelFormat.Format32bppArgb:
                    case PixelFormat.Format32bppRgb:
                        row[x * 4] = color.B;
                        row[x * 4 + 1] = color.G;
                        row[x * 4 + 2] = color.R;

                        // The unused byte of 32bppRgb is set to zero to show it is not treated as alpha.
                        row[x * 4 + 3] = format == PixelFormat.Format32bppRgb ? (byte)0 : color.A;
                        break;
                    case PixelFormat.Format24bppRgb:
                        row[x * 3] = color.B;
                        row[x * 3 + 1] = color.G;
                        row[x * 3 + 2] = color.R;
                        break;
                    case PixelFormat.Format16bppRgb565:
                    case PixelFormat.Format16bppRgb555:
                        ushort value = Packed16bppValues(format)[Packed16bppIndex(x, patternY)];
                        row[x * 2] = (byte)value;
                        row[x * 2 + 1] = (byte)(value >> 8);
                        break;
                    case PixelFormat.Format8bppIndexed:
                        row[x] = (byte)PaletteIndex(format, x, patternY);
                        break;
                    case PixelFormat.Format4bppIndexed:
                        int nibble = PaletteIndex(format, x, patternY);
                        row[x / 2] |= (byte)(x % 2 == 0 ? nibble << 4 : nibble);
                        break;
                    case PixelFormat.Format1bppIndexed:
                        if (PaletteIndex(format, x, patternY) != 0)
                        {
                            row[x / 8] |= (byte)(0x80 >> (x % 8));
                        }

                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(format));
                }
            }
        }
    }

    private static Color ExpectedColor(PixelFormat format, int x, int y) => format switch
    {
        PixelFormat.Format32bppArgb => Color.FromArgb(0x40 + 0x20 * y, 0x11 * (x + 1), 0x80 + 0x10 * y, 0xF0 - 0x10 * x),
        // Translucent multiples of 0x33 un-premultiply exactly from alpha 0x55, so the straight color is unambiguous.
        PixelFormat.Format32bppPArgb => Color.FromArgb(0x55, 0x33 * x, 0x33 * y, 0xFF - 0x33 * x),
        PixelFormat.Format32bppRgb or PixelFormat.Format24bppRgb
            => Color.FromArgb(0xFF, 0x11 * (x + 1), 0x80 + 0x10 * y, 0xF0 - 0x10 * x),
        PixelFormat.Format16bppRgb565 or PixelFormat.Format16bppRgb555 => s_packed16bppColors[Packed16bppIndex(x, y)],
        PixelFormat.Format8bppIndexed or PixelFormat.Format4bppIndexed or PixelFormat.Format1bppIndexed
            => PaletteColor(PaletteIndex(format, x, y)),
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };

    private static ushort[] Packed16bppValues(PixelFormat format) => format == PixelFormat.Format16bppRgb565
        ? [0x0000, 0xF800, 0x07E0, 0x001F, 0xFFFF]
        : [0x0000, 0x7C00, 0x03E0, 0x001F, 0x7FFF];

    private static int Packed16bppIndex(int x, int y) => (x + 2 * y) % 5;

    // The x / 8 term makes pixel 8 of a 1bpp row differ from pixel 0, so reading the wrong byte is detected.
    // 8bpp indices step down from 0xFF by 0x35, giving distinct values on both sides of 0x80 whose two nibbles
    // differ, so lost high bits or swapped nibbles are detected.
    private static int PaletteIndex(PixelFormat format, int x, int y)
    {
        int step = x + x / 8 + 3 * y;
        return format == PixelFormat.Format8bppIndexed
            ? (0xFF - 0x35 * step) & 0xFF
            : step % (1 << Image.GetPixelFormatSize(format));
    }

    private static Color PaletteColor(int index) => Color.FromArgb(0xFF, index, (index * 37) & 0xFF, 0xFF - index);

    private static void ApplyDistinctPalette(Bitmap bitmap, PixelFormat format)
    {
        ColorPalette palette = bitmap.Palette;
        palette.Entries.Length.Should().Be(1 << Image.GetPixelFormatSize(format));
        for (int i = 0; i < palette.Entries.Length; i++)
        {
            palette.Entries[i] = PaletteColor(i);
        }

        bitmap.Palette = palette;
    }

    /// <summary>
    ///  Caller-owned memory from the process heap, which also backs the C runtime and LocalFree/GlobalFree, so a
    ///  native release of the block through any of those paths is reported by the heap manager rather than by
    ///  reading freed memory. A release through some other heap is not observable here and may instead corrupt
    ///  or terminate the process before a check runs. The requested size is unusual so that an unrelated
    ///  allocation reusing a released address is very unlikely to be mistaken for this block; that cannot be ruled
    ///  out entirely from inside the process, so the check is best effort. The block is freed only while the heap
    ///  still reports it. All of it, including the unusual extra bytes, starts filled with <see cref="Canary"/> and
    ///  is exposed by <see cref="Bytes"/>, so comparisons cover the whole allocation.
    /// </summary>
    private sealed class CallerHeapBlock : IDisposable
    {
        private const int AllocationSlack = 1237;
        private readonly nint _heap;
        private readonly nuint _allocationSize;

        public CallerHeapBlock(int size)
        {
            _heap = GetProcessHeap();
            _allocationSize = (nuint)(size + AllocationSlack);
            Pointer = (byte*)HeapAlloc(_heap, 0, _allocationSize);
            (Pointer != null).Should().BeTrue();
            Bytes.Fill(Canary);
        }

        public byte* Pointer { get; private set; }

        public Span<byte> Bytes => new(Pointer, (int)_allocationSize);

        private bool IsAllocated
            => HeapValidate(_heap, 0, (nint)Pointer) != 0 && HeapSize(_heap, 0, (nint)Pointer) == _allocationSize;

        // Call before touching the block after native code has used it.
        public void ShouldStillBeAllocated()
            => IsAllocated.Should().BeTrue("native code must not free caller memory");

        // Returns whether this call released the block. If the allocation was already released elsewhere,
        // freeing it again would be a double free, so it is only freed while the heap still reports it.
        public bool Free()
        {
            if (Pointer == null)
            {
                return false;
            }

            bool freed = IsAllocated && HeapFree(_heap, 0, (nint)Pointer) != 0;
            Pointer = null;
            return freed;
        }

        public void Dispose() => Free();
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint GetProcessHeap();

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint HeapAlloc(nint hHeap, uint dwFlags, nuint dwBytes);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern int HeapFree(nint hHeap, uint dwFlags, nint lpMem);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern int HeapValidate(nint hHeap, uint dwFlags, nint lpMem);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nuint HeapSize(nint hHeap, uint dwFlags, nint lpMem);
}
