// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Printing.Tests;

public class PreviewPageInfoTests
{
    // The page retains the caller-owned image and the exact physical size, even for unusual values.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(850, 1100)]
    [InlineData(-1, -2)]
    [InlineData(0, -1)]
    [InlineData(-1, 0)]
    [InlineData(int.MinValue, int.MaxValue)]
    [InlineData(int.MaxValue, int.MinValue)]
    public void Ctor_ImageAndPhysicalSize_RetainsArguments(int width, int height)
    {
        using Bitmap image = new(1, 1);
        Size physicalSize = new(width, height);

        PreviewPageInfo page = new(image, physicalSize);

        Assert.Same(image, page.Image);
        Assert.Equal(1, image.Width);
        Assert.Equal(physicalSize, page.PhysicalSize);
    }

    // A null image is retained rather than rejected or replaced.
    [Fact]
    public void Ctor_NullImage_RetainsNull()
    {
        Size physicalSize = new(850, 1100);

        PreviewPageInfo page = new(null, physicalSize);

        Assert.Null(page.Image);
        Assert.Equal(physicalSize, page.PhysicalSize);
    }
}
