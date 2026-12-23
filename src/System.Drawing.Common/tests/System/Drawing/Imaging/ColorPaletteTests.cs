// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers;
using System.ComponentModel;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Drawing.Imaging.Tests;

public class ColorPaletteTests
{
    private static readonly int[] s_extraSystemColors =
    [
        unchecked((int)0xFFC0C0C0),
        unchecked((int)0xFF808080),
        unchecked((int)0xFF800000),
        unchecked((int)0xFF008000),
        unchecked((int)0xFF000080),
        unchecked((int)0xFF808000),
        unchecked((int)0xFF800080),
        unchecked((int)0xFF008080)
    ];

    // Scenario: A custom palette exposes the caller's colors unchanged, in order, and reports no flags.
    [Fact]
    public void Ctor_CustomColors_UsesCallerColors()
    {
        Color[] colors = [Color.Red, Color.FromArgb(0, 10, 20, 30), Color.FromArgb(128, 1, 2, 3), Color.Red];

        ColorPalette palette = new(colors);

        palette.Flags.Should().Be(0);
        palette.Entries.Should().BeSameAs(colors);
        palette.Entries.Should().Equal(colors);

        // The palette does not copy the array, so later changes to it are visible through Entries.
        colors[1] = Color.Blue;
        palette.Entries[1].Should().Be(Color.Blue);
    }

    // Scenario: A custom palette can be created with no colors at all.
    [Fact]
    public void Ctor_CustomColors_Empty()
    {
        ColorPalette palette = new();

        palette.Flags.Should().Be(0);
        palette.Entries.Should().BeEmpty();
    }

    public static TheoryData<PaletteType, byte[], byte[], byte[], bool> FixedPaletteData { get; } = new()
    {
        { PaletteType.FixedHalftone8, [0x00, 0xFF], [0x00, 0xFF], [0x00, 0xFF], true },
        { PaletteType.FixedHalftone27, [0x00, 0x7F, 0xFF], [0x00, 0x7F, 0xFF], [0x00, 0x7F, 0xFF], true },
        { PaletteType.FixedHalftone64, [0x00, 0x55, 0xAA, 0xFF], [0x00, 0x55, 0xAA, 0xFF], [0x00, 0x55, 0xAA, 0xFF], true },
        {
            PaletteType.FixedHalftone125,
            [0x00, 0x3F, 0x7F, 0xBF, 0xFF],
            [0x00, 0x3F, 0x7F, 0xBF, 0xFF],
            [0x00, 0x3F, 0x7F, 0xBF, 0xFF],
            true
        },
        {
            PaletteType.FixedHalftone216,
            [0x00, 0x33, 0x66, 0x99, 0xCC, 0xFF],
            [0x00, 0x33, 0x66, 0x99, 0xCC, 0xFF],
            [0x00, 0x33, 0x66, 0x99, 0xCC, 0xFF],
            true
        },
        {
            PaletteType.FixedHalftone252,
            [0x00, 0x33, 0x66, 0x99, 0xCC, 0xFF],
            [0x00, 0x2A, 0x55, 0x7F, 0xAA, 0xD4, 0xFF],
            [0x00, 0x33, 0x66, 0x99, 0xCC, 0xFF],
            false
        },
        {
            // GDI+ tops out the red and green ramps at 0xFE for this palette.
            PaletteType.FixedHalftone256,
            [0x00, 0x24, 0x48, 0x6D, 0x91, 0xB6, 0xDA, 0xFE],
            [0x00, 0x24, 0x48, 0x6D, 0x91, 0xB6, 0xDA, 0xFE],
            [0x00, 0x55, 0xAA, 0xFF],
            false
        }
    };

    // Scenario: Each standard halftone palette has its documented size and contains the red/green/blue intensity
    // grid (red outermost, blue innermost), followed by the remaining system colors where the palette includes them.
    [Theory]
    [MemberData(nameof(FixedPaletteData))]
    public void Ctor_FixedPaletteType_HalftoneEntries(
        PaletteType paletteType,
        byte[] red,
        byte[] green,
        byte[] blue,
        bool includesSystemColors)
    {
        List<int> expected = [];
        foreach (byte r in red)
        {
            foreach (byte g in green)
            {
                foreach (byte b in blue)
                {
                    expected.Add(Color.FromArgb(r, g, b).ToArgb());
                }
            }
        }

        if (includesSystemColors)
        {
            expected.AddRange(s_extraSystemColors);
        }

        ColorPalette palette = new(paletteType);

        palette.Entries.Select(c => c.ToArgb()).Should().Equal(expected);
        palette.Entries.Should().HaveCount(paletteType switch
        {
            PaletteType.FixedHalftone8 => 16,
            PaletteType.FixedHalftone27 => 35,
            PaletteType.FixedHalftone64 => 72,
            PaletteType.FixedHalftone125 => 133,
            PaletteType.FixedHalftone216 => 224,
            PaletteType.FixedHalftone252 => 252,
            _ => 256
        });

        // Windows GDI+ reports the palette type in the second byte of the flags.
        palette.Flags.Should().Be((int)paletteType << 8);
    }

    // Scenario: The black and white palette contains exactly black followed by white.
    [Fact]
    public void Ctor_FixedPaletteType_BlackAndWhite()
    {
        ColorPalette palette = new(PaletteType.FixedBlackAndWhite);

        palette.Entries.Select(c => c.ToArgb()).Should().Equal(Color.Black.ToArgb(), Color.White.ToArgb());
        palette.Flags.Should().Be((int)PaletteType.FixedBlackAndWhite << 8);
    }

    // Scenario: Asking for the custom type through the standard palette constructor gives a predictable, cleared
    // palette even when the shared buffer pool holds stale data. GDI+ does not fill in custom palettes.
    [Fact]
    public void Ctor_FixedPaletteType_Custom_ReturnsClearedEntries()
    {
        // Leave stale data in the buffer the constructor will rent from the pool on this thread. The pool can
        // occasionally drop cached arrays, so confirm the constructor actually used the stale buffer: it rents the
        // cached array, writes the 256 entry capacity into it, and returns it, after which renting again yields
        // the same instance.
        ColorPalette palette = null!;
        bool reusedStaleBuffer = false;
        uint[] stale = ArrayPool<uint>.Shared.Rent(258);
        for (int attempt = 0; attempt < 10 && !reusedStaleBuffer; attempt++)
        {
            stale.AsSpan().Fill(0xFFFFFFFF);
            ArrayPool<uint>.Shared.Return(stale);

            palette = new(PaletteType.Custom);

            uint[] next = ArrayPool<uint>.Shared.Rent(258);
            reusedStaleBuffer = ReferenceEquals(next, stale) && next[1] == 256;
            stale = next;
        }

        ArrayPool<uint>.Shared.Return(stale);

        reusedStaleBuffer.Should().BeTrue();
        palette.Flags.Should().Be(0);
        palette.Entries.Should().HaveCount(256).And.OnlyContain(c => c.ToArgb() == 0);
    }

    // Scenario: Palette types that are not defined are rejected up front. Native GDI+ does not validate the type:
    // depending on the value it crashes the process, hangs, or silently returns an unrelated palette (as it did for
    // -1 and 10). The native optimal type (1) is only reachable through CreateOptimalPalette, which supplies the
    // bitmap it requires.
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(10)]
    public void Ctor_FixedPaletteType_Invalid_ThrowsInvalidEnumArgumentException(int paletteType)
    {
        Action action = () => _ = new ColorPalette((PaletteType)paletteType);

        action.Should().Throw<InvalidEnumArgumentException>().WithParameterName("fixedPaletteType");
    }

    // Scenario: Undefined palette types that used to crash native GDI+ with an access violation are rejected too.
    // They run in a separate process so that a regression fails this test instead of terminating the test run.
    [Fact]
    public void Ctor_FixedPaletteType_NativeCrashingValues_ThrowsInvalidEnumArgumentException()
    {
        RemoteExecutor.Invoke(static () =>
        {
            foreach (int paletteType in (int[])[int.MinValue, 256, int.MaxValue])
            {
                Action action = () => _ = new ColorPalette((PaletteType)paletteType);
                action.Should().Throw<InvalidEnumArgumentException>().WithParameterName("fixedPaletteType");
            }
        }).Dispose();
    }

    private static Bitmap CreateBitmap(params Color[] pixels)
    {
        Bitmap bitmap = new(pixels.Length, 1);
        for (int x = 0; x < pixels.Length; x++)
        {
            bitmap.SetPixel(x, 0, pixels[x]);
        }

        return bitmap;
    }

    // Scenario: When the bitmap has no more colors than requested, the optimal palette holds exactly those colors,
    // plus a trailing transparent entry when one is requested.
    [Theory]
    [InlineData(4, false)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(16, false)]
    [InlineData(16, true)]
    [InlineData(256, false)]
    [InlineData(256, true)]
    public void CreateOptimalPalette_BitmapColorsFit_ReturnsBitmapColors(int colors, bool useTransparentColor)
    {
        Color[] source = [Color.Red, Color.Lime, Color.Blue, Color.Black];
        using Bitmap bitmap = CreateBitmap([.. source, Color.Lime, Color.Red]);

        ColorPalette palette = ColorPalette.CreateOptimalPalette(colors, useTransparentColor, bitmap);

        palette.Flags.Should().Be(0);
        if (useTransparentColor && colors == source.Length)
        {
            // The transparent entry takes one of the requested slots, so the bitmap colors must be merged.
            palette.Entries.Should().HaveCount(colors);
            palette.Entries[^1].ToArgb().Should().Be(0);
            palette.Entries[..^1].Should().OnlyContain(c => c.A == 255);
            return;
        }

        int[] expected = source.Select(c => c.ToArgb()).ToArray();
        if (useTransparentColor)
        {
            palette.Entries.Should().HaveCount(source.Length + 1);
            palette.Entries[^1].ToArgb().Should().Be(0);
            palette.Entries[..^1].Select(c => c.ToArgb()).Should().BeEquivalentTo(expected);
        }
        else
        {
            palette.Entries.Select(c => c.ToArgb()).Should().BeEquivalentTo(expected);
        }
    }

    // Scenario: A single-color bitmap yields that exact color, with the transparent entry appended on request.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CreateOptimalPalette_SolidBitmap_ReturnsSourceColor(bool useTransparentColor)
    {
        Color color = Color.FromArgb(10, 20, 30);
        using Bitmap bitmap = CreateBitmap(color, color, color);

        ColorPalette palette = ColorPalette.CreateOptimalPalette(16, useTransparentColor, bitmap);

        int[] expected = useTransparentColor ? [color.ToArgb(), 0] : [color.ToArgb()];
        palette.Entries.Select(c => c.ToArgb()).Should().Equal(expected);
    }

    // Scenario: When the bitmap has more colors than requested, the palette is capped at the requested count
    // (including the transparent entry) at both the smallest and largest supported sizes.
    [Theory]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    [InlineData(256, false)]
    [InlineData(256, true)]
    public void CreateOptimalPalette_MoreBitmapColors_CapsEntryCount(int colors, bool useTransparentColor)
    {
        // 300 distinct opaque colors.
        using Bitmap bitmap = new(20, 15);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, Color.FromArgb(x * 12, y * 17, 128));
            }
        }

        ColorPalette palette = ColorPalette.CreateOptimalPalette(colors, useTransparentColor, bitmap);

        palette.Flags.Should().Be(0);
        palette.Entries.Should().HaveCount(colors);
        Color[] opaque = useTransparentColor ? palette.Entries[..^1] : palette.Entries;
        opaque.Should().OnlyContain(c => c.A == 255);
        opaque.Select(c => c.ToArgb()).Should().OnlyHaveUniqueItems();
        if (useTransparentColor)
        {
            palette.Entries[^1].ToArgb().Should().Be(0);
        }
    }

    // Scenario: Requested sizes outside the supported 2 to 256 range are rejected.
    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(257)]
    [InlineData(int.MaxValue)]
    public void CreateOptimalPalette_InvalidColorCount_ThrowsArgumentException(int colors)
    {
        using Bitmap bitmap = CreateBitmap(Color.Red, Color.Blue);

        Action action = () => ColorPalette.CreateOptimalPalette(colors, useTransparentColor: false, bitmap);
        action.Should().Throw<ArgumentException>();
        action = () => ColorPalette.CreateOptimalPalette(colors, useTransparentColor: true, bitmap);
        action.Should().Throw<ArgumentException>();
    }

    // Scenario: An optimal palette needs a live bitmap; a missing or disposed bitmap is rejected.
    [Fact]
    public void CreateOptimalPalette_InvalidBitmap_ThrowsArgumentException()
    {
        Action action = () => ColorPalette.CreateOptimalPalette(16, useTransparentColor: false, null!);
        action.Should().Throw<ArgumentException>();

        Bitmap disposed = CreateBitmap(Color.Red, Color.Blue);
        disposed.Dispose();
        action = () => ColorPalette.CreateOptimalPalette(16, useTransparentColor: false, disposed);
        action.Should().Throw<ArgumentException>();
    }
}
