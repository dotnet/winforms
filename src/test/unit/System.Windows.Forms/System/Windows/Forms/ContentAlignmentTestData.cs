// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

public static class ContentAlignmentTestData
{
    /// <summary>
    ///  Undefined <see cref="ContentAlignment"/> values that lie between the declared members: combinations
    ///  of declared members and unused bits. <see cref="ContentAlignment"/> isn't a [Flags] enum, so
    ///  properties that validate it must reject these.
    /// </summary>
    public static TheoryData<ContentAlignment> UndefinedCombinations =>
    [
        // TopLeft | TopCenter, just past the contiguous 0x001-0x002 range.
        (ContentAlignment)0x003,
        // TopLeft | TopRight.
        (ContentAlignment)0x005,
        // Unused bit between TopRight and MiddleLeft.
        (ContentAlignment)0x008,
        // TopLeft | MiddleLeft.
        (ContentAlignment)0x011,
        // Unused bit between MiddleRight and BottomLeft.
        (ContentAlignment)0x080,
        // All nine declared members combined.
        (ContentAlignment)0x777,
        // Next bit above BottomRight.
        (ContentAlignment)0x800
    ];
}
