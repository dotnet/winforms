// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Effects.Tests;

public class ColorLookupTableEffectTests
{
    // Each channel gets a distinct table so that any mix-up between the parameter order (red, green, blue, alpha)
    // and the native storage order (blue, green, red, alpha) is visible through the matching property.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ctor_DistinctTables_EachPropertyReturnsItsOwnTable(bool useArrays)
    {
        byte[] red = CreateTable(i => (byte)(255 - i));
        byte[] green = CreateTable(i => (byte)(i / 2));
        byte[] blue = CreateTable(i => (byte)(i ^ 0x5A));
        byte[] alpha = CreateTable(i => (byte)((i + 64) % 256));

        using ColorLookupTableEffect effect = Create(useArrays, red, green, blue, alpha);

        effect.RedLookupTable.ToArray().Should().Equal(red);
        effect.GreenLookupTable.ToArray().Should().Equal(green);
        effect.BlueLookupTable.ToArray().Should().Equal(blue);
        effect.AlphaLookupTable.ToArray().Should().Equal(alpha);
    }

    // Tables shorter than 256 bytes (including empty ones) are copied as a prefix and the remaining entries are
    // zero-filled. Each channel uses a different length to show the padding is applied per channel.
    [Theory]
    [InlineData(false, 0, 1, 255, 100)]
    [InlineData(true, 0, 1, 255, 100)]
    [InlineData(false, 256, 128, 1, 0)]
    [InlineData(true, 256, 128, 1, 0)]
    public void Ctor_ShortTables_ZeroFillsRemainingEntries(
        bool useArrays,
        int redLength,
        int greenLength,
        int blueLength,
        int alphaLength)
    {
        byte[] red = CreateTable(i => (byte)(i + 1), redLength);
        byte[] green = CreateTable(i => (byte)(i + 2), greenLength);
        byte[] blue = CreateTable(i => (byte)(i + 3), blueLength);
        byte[] alpha = CreateTable(i => (byte)(i + 4), alphaLength);

        using ColorLookupTableEffect effect = Create(useArrays, red, green, blue, alpha);

        VerifyPadded(effect.RedLookupTable, red);
        VerifyPadded(effect.GreenLookupTable, green);
        VerifyPadded(effect.BlueLookupTable, blue);
        VerifyPadded(effect.AlphaLookupTable, alpha);
    }

    // The array constructor forwards to the span constructor, so a null array behaves like an empty table and
    // produces an all-zero channel rather than throwing.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Ctor_NullArray_TreatedAsEmptyTable(int nullChannel)
    {
        byte[] full = CreateTable(i => (byte)(i | 1));
        byte[][] tables = [full, full, full, full];
        tables[nullChannel] = null;

        using ColorLookupTableEffect effect = new(tables[0], tables[1], tables[2], tables[3]);

        ReadOnlyMemory<byte>[] properties =
            [effect.RedLookupTable, effect.GreenLookupTable, effect.BlueLookupTable, effect.AlphaLookupTable];

        for (int channel = 0; channel < 4; channel++)
        {
            if (channel == nullChannel)
            {
                properties[channel].ToArray().Should().AllBeEquivalentTo((byte)0);
            }
            else
            {
                properties[channel].ToArray().Should().Equal(full);
            }
        }
    }

    // The constructor copies the caller's data: changing the source arrays afterwards must not affect the tables
    // the effect exposes.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ctor_CopiesInput_LaterSourceChangesAreNotObserved(bool useArrays)
    {
        byte[] red = CreateTable(i => (byte)i);
        byte[] green = CreateTable(i => (byte)(i + 1));
        byte[] blue = CreateTable(i => (byte)(i + 2));
        byte[] alpha = CreateTable(i => (byte)(i + 3));
        byte[][] originals = [(byte[])red.Clone(), (byte[])green.Clone(), (byte[])blue.Clone(), (byte[])alpha.Clone()];

        using ColorLookupTableEffect effect = Create(useArrays, red, green, blue, alpha);

        Array.Clear(red);
        Array.Fill(green, (byte)0xFF);
        blue[0] = 0xEE;
        alpha[255] = 0xDD;

        effect.RedLookupTable.ToArray().Should().Equal(originals[0]);
        effect.GreenLookupTable.ToArray().Should().Equal(originals[1]);
        effect.BlueLookupTable.ToArray().Should().Equal(originals[2]);
        effect.AlphaLookupTable.ToArray().Should().Equal(originals[3]);
    }

    // Two effects built from the same source never share table storage, for any channel or constructor.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ctor_SameSource_EffectsHaveIndependentTables(bool useArrays)
    {
        byte[] table = CreateTable(i => (byte)i);

        using ColorLookupTableEffect first = Create(useArrays, table, table, table, table);
        table[10] = 0;
        using ColorLookupTableEffect second = Create(useArrays, table, table, table, table);

        foreach (ReadOnlyMemory<byte> memory in
            new[] { first.RedLookupTable, first.GreenLookupTable, first.BlueLookupTable, first.AlphaLookupTable })
        {
            memory.Span[10].Should().Be(10);
        }

        foreach (ReadOnlyMemory<byte> memory in
            new[] { second.RedLookupTable, second.GreenLookupTable, second.BlueLookupTable, second.AlphaLookupTable })
        {
            memory.Span[10].Should().Be(0);
        }
    }

    // A table longer than 256 bytes is rejected with ArgumentOutOfRangeException naming the offending parameter,
    // for each channel and for both constructors.
    [Theory]
    [InlineData(false, 0, "redLookupTable")]
    [InlineData(false, 1, "greenLookupTable")]
    [InlineData(false, 2, "blueLookupTable")]
    [InlineData(false, 3, "alphaLookupTable")]
    [InlineData(true, 0, "redLookupTable")]
    [InlineData(true, 1, "greenLookupTable")]
    [InlineData(true, 2, "blueLookupTable")]
    [InlineData(true, 3, "alphaLookupTable")]
    public void Ctor_TableLongerThan256_ThrowsArgumentOutOfRange(bool useArrays, int channel, string paramName)
    {
        byte[] valid = new byte[256];
        byte[][] tables = [valid, valid, valid, valid];
        tables[channel] = new byte[257];

        Action action = () => Create(useArrays, tables[0], tables[1], tables[2], tables[3]).Dispose();

        action.Should().Throw<ArgumentOutOfRangeException>().WithParameterName(paramName);
    }

    // Applying the effect maps every channel of every pixel through its own table. Distinct tables per channel
    // prove the native effect receives the tables in blue, green, red, alpha order.
    [Fact]
    public void ApplyEffect_DistinctTables_MapsEachColorChannelThroughItsOwnTable()
    {
        byte[] red = CreateTable(i => (byte)(255 - i));
        byte[] green = CreateTable(i => (byte)(i / 2));
        byte[] blue = CreateTable(i => (byte)(i ^ 0x5A));
        byte[] alpha = CreateTable(i => (byte)i);

        Color[] inputs =
        [
            Color.FromArgb(255, 0, 0, 0),
            Color.FromArgb(255, 255, 255, 255),
            Color.FromArgb(255, 10, 200, 90),
            Color.FromArgb(255, 200, 10, 30),
            Color.FromArgb(255, 77, 128, 250),
        ];

        using Bitmap bitmap = CreateBitmap(inputs);
        using ColorLookupTableEffect effect = new(red, green, blue, alpha);
        bitmap.ApplyEffect(effect);

        for (int x = 0; x < inputs.Length; x++)
        {
            Color input = inputs[x];
            bitmap.GetPixel(x, 0).Should().Be(
                Color.FromArgb(255, red[input.R], green[input.G], blue[input.B]),
                $"pixel {x} ({input}) should be mapped per channel");
        }
    }

    // The alpha table is applied to the straight (non-premultiplied) alpha channel only: alpha values are swapped
    // through the table while identity color tables leave the color channels unchanged.
    [Fact]
    public void ApplyEffect_AlphaTable_MapsAlphaChannel()
    {
        byte[] identity = CreateTable(i => (byte)i);
        byte[] alpha = new byte[256];
        alpha[255] = 128;
        alpha[128] = 255;

        Color[] inputs =
        [
            Color.FromArgb(255, 10, 200, 90),
            Color.FromArgb(128, 40, 80, 120),
        ];

        using Bitmap bitmap = CreateBitmap(inputs);
        using ColorLookupTableEffect effect = new(identity, identity, identity, alpha);
        bitmap.ApplyEffect(effect);

        bitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(128, 10, 200, 90));
        bitmap.GetPixel(1, 0).Should().Be(Color.FromArgb(255, 40, 80, 120));
    }

    // Short tables zero-fill when applied as well: entries past the supplied prefix map to zero.
    [Fact]
    public void ApplyEffect_ShortTables_UnsuppliedEntriesMapToZero()
    {
        byte[] identity = CreateTable(i => (byte)i);
        ReadOnlySpan<byte> shortRed = identity.AsSpan(0, 100);
        ReadOnlySpan<byte> emptyGreen = [];

        Color[] inputs =
        [
            Color.FromArgb(255, 99, 50, 60),
            Color.FromArgb(255, 100, 50, 60),
        ];

        using Bitmap bitmap = CreateBitmap(inputs);
        using ColorLookupTableEffect effect = new(shortRed, emptyGreen, identity, identity);
        bitmap.ApplyEffect(effect);

        bitmap.GetPixel(0, 0).Should().Be(Color.FromArgb(255, 99, 0, 60));
        bitmap.GetPixel(1, 0).Should().Be(Color.FromArgb(255, 0, 0, 60));
    }

    private static ColorLookupTableEffect Create(bool useArrays, byte[] red, byte[] green, byte[] blue, byte[] alpha) =>
        useArrays
            ? new ColorLookupTableEffect(red, green, blue, alpha)
            : new ColorLookupTableEffect(red.AsSpan(), green.AsSpan(), blue.AsSpan(), alpha.AsSpan());

    private static byte[] CreateTable(Func<int, byte> value, int length = 256)
    {
        byte[] table = new byte[length];
        for (int i = 0; i < length; i++)
        {
            table[i] = value(i);
        }

        return table;
    }

    private static void VerifyPadded(ReadOnlyMemory<byte> actual, byte[] source)
    {
        actual.Length.Should().Be(256);
        actual.Span[..source.Length].ToArray().Should().Equal(source);
        actual.Span[source.Length..].ToArray().Should().AllBeEquivalentTo((byte)0);
    }

    private static Bitmap CreateBitmap(Color[] pixels)
    {
        Bitmap bitmap = new(pixels.Length, 1, PixelFormat.Format32bppArgb);
        for (int x = 0; x < pixels.Length; x++)
        {
            bitmap.SetPixel(x, 0, pixels[x]);
        }

        return bitmap;
    }
}
