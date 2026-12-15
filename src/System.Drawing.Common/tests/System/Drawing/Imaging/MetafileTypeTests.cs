// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using NativeMetafileType = Windows.Win32.Graphics.GdiPlus.MetafileType;

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the metafile format identifiers exposed to callers.
/// </summary>
public class MetafileTypeTests
{
    // Each public format identifier, including the invalid sentinel, preserves its GDI+ value.
    [Theory]
    [InlineData(MetafileType.Invalid, 0, (int)NativeMetafileType.MetafileTypeInvalid)]
    [InlineData(MetafileType.Wmf, 1, (int)NativeMetafileType.MetafileTypeWmf)]
    [InlineData(MetafileType.WmfPlaceable, 2, (int)NativeMetafileType.MetafileTypeWmfPlaceable)]
    [InlineData(MetafileType.Emf, 3, (int)NativeMetafileType.MetafileTypeEmf)]
    [InlineData(MetafileType.EmfPlusOnly, 4, (int)NativeMetafileType.MetafileTypeEmfPlusOnly)]
    [InlineData(MetafileType.EmfPlusDual, 5, (int)NativeMetafileType.MetafileTypeEmfPlusDual)]
    public void MetafileType_ValuesMatchGdiPlus(MetafileType type, int expected, int nativeValue)
    {
        Assert.Equal(expected, (int)type);
        Assert.Equal(expected, nativeValue);
    }

    // The enum contains distinct 32-bit identifiers, not flags or alternate names for the same value.
    [Fact]
    public void MetafileType_DeclaresOnlyNonFlagsFormatIdentifiers()
    {
        string[] expectedNames =
        [
            nameof(MetafileType.Invalid),
            nameof(MetafileType.Wmf),
            nameof(MetafileType.WmfPlaceable),
            nameof(MetafileType.Emf),
            nameof(MetafileType.EmfPlusOnly),
            nameof(MetafileType.EmfPlusDual)
        ];

        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(MetafileType)));
        Assert.False(typeof(MetafileType).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(expectedNames, Enum.GetNames<MetafileType>());
    }
}
