// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Verifies the managed contract for enhanced metafile recording formats.
/// </summary>
public class EmfTypeTests
{
    [Theory]
    [InlineData(EmfType.EmfOnly, 3, MetafileType.Emf)]
    [InlineData(EmfType.EmfPlusOnly, 4, MetafileType.EmfPlusOnly)]
    [InlineData(EmfType.EmfPlusDual, 5, MetafileType.EmfPlusDual)]
    public void EmfType_ValuesMatchMetafileType(EmfType emfType, int expectedValue, MetafileType metafileType)
    {
        // Each recording format keeps its numeric ID and matches the corresponding metafile format.
        Assert.Equal(expectedValue, (int)emfType);
        Assert.Equal(metafileType, (MetafileType)emfType);
    }

    [Fact]
    public void EmfType_DeclaresOnlyNonFlagsRecordingFormats()
    {
        // The enum declares three distinct recording choices, not a set of combinable flags.
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(EmfType)));
        Assert.False(typeof(EmfType).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(
            [nameof(EmfType.EmfOnly), nameof(EmfType.EmfPlusOnly), nameof(EmfType.EmfPlusDual)],
            Enum.GetNames<EmfType>());
    }
}
