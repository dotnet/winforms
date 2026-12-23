// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class InvalidateEventArgsTests
{
    public static IEnumerable<TheoryDataRow<Rectangle>> Ctor_Rectangle_TestData()
    {
        yield return new(Rectangle.Empty);
        yield return new(new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(-1, -2, -3, -4));
    }

    [Theory]
    [MemberData(nameof(Ctor_Rectangle_TestData))]
    public void Ctor_Rectangle(Rectangle invalidRect)
    {
        InvalidateEventArgs e = new(invalidRect);
        Assert.Equal(invalidRect, e.InvalidRect);
    }
}
