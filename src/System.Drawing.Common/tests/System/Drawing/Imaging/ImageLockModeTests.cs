// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

public class ImageLockModeTests
{
    [Theory]
    [InlineData(ImageLockMode.ReadOnly, 1)]
    [InlineData(ImageLockMode.WriteOnly, 2)]
    [InlineData(ImageLockMode.ReadWrite, 3)]
    [InlineData(ImageLockMode.UserInputBuffer, 4)]
    public void NamedValues_HaveExpectedNumbers(ImageLockMode mode, int expected)
    {
        // Each declared name retains its independently specified numeric value.
        Assert.Equal(expected, (int)mode);
    }

    [Fact]
    public void ReadWrite_CombinesReadOnlyAndWriteOnly()
    {
        // The read-write alias includes both access bits.
        Assert.Equal(ImageLockMode.ReadWrite, ImageLockMode.ReadOnly | ImageLockMode.WriteOnly);
    }
}
