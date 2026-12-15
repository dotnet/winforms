// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;

namespace System.Drawing.Imaging.Tests;

public class EncoderTests
{
    [Fact]
    public void Ctor_Guid()
    {
        Guid guid = Guid.NewGuid();
        Encoder encoder = new(guid);
        Assert.Equal(guid, encoder.Guid);
    }

    public static IEnumerable<TheoryDataRow<Guid, Guid>> EncoderTestData
    {
        get
        {
            yield return new(Encoder.Compression.Guid, new Guid(unchecked((int)0xe09d739d), unchecked((short)0xccd4), unchecked(0x44ee), [0x8e, 0xba, 0x3f, 0xbf, 0x8b, 0xe4, 0xfc, 0x58]));
            yield return new(Encoder.ColorDepth.Guid, new Guid(0x66087055, unchecked((short)0xad66), unchecked(0x4c7c), [0x9a, 0x18, 0x38, 0xa2, 0x31, 0x0b, 0x83, 0x37]));
            yield return new(Encoder.ScanMethod.Guid, new Guid(0x3a4e2661, 0x3109, 0x4e56, [0x85, 0x36, 0x42, 0xc1, 0x56, 0xe7, 0xdc, 0xfa]));
            yield return new(Encoder.Version.Guid, new Guid(0x24d18c76, unchecked((short)0x814a), unchecked(0x41a4), [0xbf, 0x53, 0x1c, 0x21, 0x9c, 0xcc, 0xf7, 0x97]));
            yield return new(Encoder.RenderMethod.Guid, new Guid(0x6d42c53a, 0x229a, 0x4825, [0x8b, 0xb7, 0x5c, 0x99, 0xe2, 0xb9, 0xa8, 0xb8]));
            yield return new(Encoder.Quality.Guid, new Guid(0x1d5be4b5, unchecked((short)0xfa4a), unchecked(0x452d), [0x9c, 0xdd, 0x5d, 0xb3, 0x51, 0x05, 0xe7, 0xeb]));
            yield return new(Encoder.Transformation.Guid, new Guid(unchecked((int)0x8d0eb2d1), unchecked((short)0xa58e), unchecked(0x4ea8), [0xaa, 0x14, 0x10, 0x80, 0x74, 0xb7, 0xb6, 0xf9]));
            yield return new(Encoder.LuminanceTable.Guid, new Guid(unchecked((int)0xedb33bce), unchecked(0x0266), unchecked(0x4a77), [0xb9, 0x04, 0x27, 0x21, 0x60, 0x99, 0xe7, 0x17]));
            yield return new(Encoder.ChrominanceTable.Guid, new Guid(unchecked((int)0xf2e455dc), unchecked(0x09b3), unchecked(0x4316), [0x82, 0x60, 0x67, 0x6a, 0xda, 0x32, 0x48, 0x1c]));
            yield return new(Encoder.SaveFlag.Guid, new Guid(unchecked(0x292266fc), unchecked((short)0xac40), unchecked(0x47bf), [0x8c, 0xfc, 0xa8, 0x5b, 0x89, 0xa6, 0x55, 0xde]));

            // Categories added after .NET Framework must match the GDI+ EncoderColorSpace, EncoderImageItems and EncoderSaveAsCMYK identifiers.
            yield return new(Encoder.ColorSpace.Guid, new Guid("ae7a62a0-ee2c-49d8-9d07-1ba8a927596e"));
            yield return new(Encoder.ImageItems.Guid, new Guid("63875e13-1f1d-45ab-9195-a29b6066a650"));
            yield return new(Encoder.SaveAsCmyk.Guid, new Guid("a219bbc9-0a9d-4005-a3ee-3a421b8bb06c"));
        }
    }

    [Theory]
    [MemberData(nameof(EncoderTestData))]
    public void DefinedEncoders_ReturnsExpected(Guid defined, Guid expected)
    {
        Assert.Equal(expected, defined);
    }

    [Fact]
    public void DefinedEncoders_InventoryIsStableAndDistinct()
    {
        // The public category inventory is exactly the known set of read-only static fields, and no two categories
        // share an identifier or use Guid.Empty.
        FieldInfo[] fields = typeof(Encoder).GetFields(BindingFlags.Public | BindingFlags.Static);

        fields.Select(f => f.Name).Should().BeEquivalentTo(
        [
            nameof(Encoder.Compression),
            nameof(Encoder.ColorDepth),
            nameof(Encoder.ScanMethod),
            nameof(Encoder.Version),
            nameof(Encoder.RenderMethod),
            nameof(Encoder.Quality),
            nameof(Encoder.Transformation),
            nameof(Encoder.LuminanceTable),
            nameof(Encoder.ChrominanceTable),
            nameof(Encoder.SaveFlag),
            nameof(Encoder.ColorSpace),
            nameof(Encoder.ImageItems),
            nameof(Encoder.SaveAsCmyk)
        ]);

        foreach (FieldInfo field in fields)
        {
            field.FieldType.Should().Be<Encoder>();
            field.IsInitOnly.Should().BeTrue();
            ((Encoder)field.GetValue(null)!).Guid.Should().NotBe(Guid.Empty);
        }

        fields.Select(f => ((Encoder)f.GetValue(null)!).Guid).Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("ffffffff-ffff-ffff-ffff-ffffffffffff")]
    [InlineData("1d5be4b5-fa4a-452d-9cdd-5db35105e7eb")]
    public void Ctor_Guid_PreservesArbitraryIdentifier(string identifier)
    {
        // Any identifier, including Guid.Empty, all bits set, and one that matches a predefined category, is stored
        // verbatim without validation or normalization.
        Guid guid = new(identifier);
        Encoder encoder = new(guid);

        encoder.Guid.Should().Be(guid);
    }
}
