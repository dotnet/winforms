// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the declared codec flags and their storage in managed codec metadata.
/// </summary>
public class ImageCodecFlagsTests
{
    [Fact]
    public void ImageCodecFlags_HasExpectedDeclarationShape()
    {
        // The enum uses a signed 32-bit mask and declares no names beyond the nine tested below.
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(ImageCodecFlags)));
        Assert.True(typeof(ImageCodecFlags).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(9, Enum.GetNames<ImageCodecFlags>().Length);
    }

    [Theory]
    [InlineData(nameof(ImageCodecFlags.Encoder), 0x00000001)]
    [InlineData(nameof(ImageCodecFlags.Decoder), 0x00000002)]
    [InlineData(nameof(ImageCodecFlags.SupportBitmap), 0x00000004)]
    [InlineData(nameof(ImageCodecFlags.SupportVector), 0x00000008)]
    [InlineData(nameof(ImageCodecFlags.SeekableEncode), 0x00000010)]
    [InlineData(nameof(ImageCodecFlags.BlockingDecode), 0x00000020)]
    [InlineData(nameof(ImageCodecFlags.Builtin), 0x00010000)]
    [InlineData(nameof(ImageCodecFlags.System), 0x00020000)]
    [InlineData(nameof(ImageCodecFlags.User), 0x00040000)]
    public void ImageCodecFlags_NamedValue_MatchesAssignedBit(string name, int expected)
    {
        // Each declared name resolves to its assigned bit in the runtime enum.
        Assert.Equal(expected, (int)Enum.Parse<ImageCodecFlags>(name));
    }

    [Theory]
    [InlineData(ImageCodecFlags.Builtin | ImageCodecFlags.Decoder | ImageCodecFlags.SupportBitmap, 0x00010006)]
    [InlineData(ImageCodecFlags.Builtin | ImageCodecFlags.Encoder | ImageCodecFlags.Decoder | ImageCodecFlags.SupportBitmap, 0x00010007)]
    [InlineData(ImageCodecFlags.System | ImageCodecFlags.Encoder | ImageCodecFlags.SupportVector | ImageCodecFlags.SeekableEncode, 0x00020019)]
    [InlineData(ImageCodecFlags.User | ImageCodecFlags.Decoder | ImageCodecFlags.SupportVector | ImageCodecFlags.BlockingDecode, 0x0004002A)]
    public void Flags_SetKnownCombination_PreservesBits(ImageCodecFlags flags, int expected)
    {
        // Metadata stores combined role, capability, and origin bits without interpreting them.
        ImageCodecInfo codec = new() { Flags = flags };

        Assert.Equal(expected, (int)codec.Flags);
    }

    [Theory]
    [InlineData(0x00000040)]
    [InlineData(0x00000042)]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    public void Flags_SetWithUndefinedBits_PreservesBits(int flags)
    {
        // The setter preserves reserved bits, whether alone or mixed with declared bits.
        ImageCodecInfo codec = new() { Flags = (ImageCodecFlags)flags };

        Assert.Equal(flags, (int)codec.Flags);
    }

    [Fact]
    public void Flags_Zero_IsDefaultAndClearsPriorValue()
    {
        // A fresh object has no flags, and assigning zero clears a previously stored flag.
        ImageCodecInfo codec = new();
        Assert.Equal(default, codec.Flags);

        codec.Flags = ImageCodecFlags.Encoder;
        Assert.Equal(ImageCodecFlags.Encoder, codec.Flags);

        codec.Flags = default;
        Assert.Equal(default, codec.Flags);
    }
}
