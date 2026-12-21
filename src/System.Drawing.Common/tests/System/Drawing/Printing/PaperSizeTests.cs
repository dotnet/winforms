// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// Copyright (C) 2009 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//
// Author:
//  Andy Hume <andyhume32@yahoo.co.uk>
//

namespace System.Drawing.Printing.Tests;

public class PaperSizeTests
{
    [Fact]
    public void Ctor_Default()
    {
        PaperSize size = new();
        Assert.Equal(PaperKind.Custom, size.Kind);
        Assert.Equal(0, size.Height);
        Assert.Empty(size.PaperName);
        Assert.Equal(0, size.RawKind);
        Assert.Equal(0, size.Width);
    }

    [Theory]
    [InlineData(null, -1, -2)]
    [InlineData("", 0, 0)]
    [InlineData("name", 100, 200)]
    public void Ctor_String_Int_Int(string? name, int width, int height)
    {
        PaperSize size = new(name, width, height);
        Assert.Equal(PaperKind.Custom, size.Kind);
        Assert.Equal(height, size.Height);
        Assert.Equal(name, size.PaperName);
        Assert.Equal(0, size.RawKind);
        Assert.Equal(width, size.Width);
    }

    [Fact]
    public void Properties_SetOnNamedCustomSize_PreserveExactValues()
    {
        // Resize a named custom sheet to 5.25 by 7.75 inches and give it a new name.
        PaperSize size = new("Original", width: 400, height: 600)
        {
            Width = 525,
            Height = 775,
            PaperName = "Resized"
        };

        Assert.Equal(PaperKind.Custom, size.Kind);
        Assert.Equal(525, size.Width);
        Assert.Equal(775, size.Height);
        Assert.Equal("Resized", size.PaperName);
    }

    public static IEnumerable<object[]> RawKind_TestData()
    {
        yield return new object[] { (int)PaperKind.A4 };
        yield return new object[] { (int)PaperKind.JapaneseEnvelopeKakuNumber3 };
        yield return new object[] { (int)PaperKind.Custom };
        yield return new object[] { 999999 };
        yield return new object[] { int.MaxValue };
        yield return new object[] { -1 };
        yield return new object[] { int.MinValue };
        yield return new object[] { 2 };
        yield return new object[] { 1 + (int)PaperKind.PrcEnvelopeNumber10Rotated };
    }

    public static IEnumerable<TheoryDataRow<int, int>> Height_Set_TestData()
    {
        foreach (object[] testData in RawKind_TestData())
        {
            yield return new((int)testData[0], -1);
            yield return new((int)testData[0], 0);
            yield return new((int)testData[0], 100);
        }
    }

    [Theory]
    [MemberData(nameof(Height_Set_TestData))]
    public void Height_Set_GetReturnsExpected(int rawKind, int value)
    {
        PaperSize size = new()
        {
            RawKind = rawKind,
            Height = value
        };
        Assert.Equal(value, size.Height);

        // Set same.
        size.Height = value;
        Assert.Equal(value, size.Height);
    }

    public static IEnumerable<TheoryDataRow<int>> NonCustomRawKind_TestData()
    {
        yield return new((int)PaperKind.A4);
        yield return new((int)PaperKind.JapaneseEnvelopeKakuNumber3);
        // Reserved codes report Custom without making a named size editable.
        yield return new(48);
        yield return new(49);
        yield return new(999999);
        yield return new(int.MaxValue);
        yield return new(-1);
        yield return new(int.MinValue);
        yield return new(1 + (int)PaperKind.PrcEnvelopeNumber10Rotated);
    }

    [Theory]
    [MemberData(nameof(NonCustomRawKind_TestData))]
    public void Height_SetNonCustomKindConstructor_ThrowsArgumentException(int rawKind)
    {
        // A rejected height change leaves the original height intact.
        PaperSize size = new("name", 100, 200)
        {
            RawKind = rawKind
        };
        AssertExtensions.Throws<ArgumentException>("value", null, () => size.Height = 1);
        Assert.Equal(200, size.Height);
    }

    public static IEnumerable<TheoryDataRow<int, string?>> PaperName_Set_TestData()
    {
        foreach (object[] testData in RawKind_TestData())
        {
            yield return new((int)testData[0], null);
            yield return new((int)testData[0], string.Empty);
            yield return new((int)testData[0], "name");
        }
    }

    [Theory]
    [MemberData(nameof(PaperName_Set_TestData))]
    public void PaperName_Set_GetReturnsExpected(int rawKind, string? value)
    {
        PaperSize size = new()
        {
            RawKind = rawKind,
            PaperName = value
        };
        Assert.Equal(value, size.PaperName);

        // Set same.
        size.PaperName = value;
        Assert.Equal(value, size.PaperName);
    }

    [Theory]
    [MemberData(nameof(NonCustomRawKind_TestData))]
    public void PaperName_SetNonCustomKindConstructor_ThrowsArgumentException(int rawKind)
    {
        // A locked size rejects both reassigning the current name and giving it a new one.
        PaperSize size = new("name", 100, 200)
        {
            RawKind = rawKind
        };
        AssertExtensions.Throws<ArgumentException>("value", null, () => size.PaperName = "name");
        AssertExtensions.Throws<ArgumentException>("value", null, () => size.PaperName = "other");
        Assert.Equal("name", size.PaperName);
    }

    [Theory]
    [InlineData((int)PaperKind.Custom, PaperKind.Custom)]
    [InlineData((int)PaperKind.A4, PaperKind.A4)]
    [InlineData((int)PaperKind.JapaneseEnvelopeKakuNumber3, PaperKind.JapaneseEnvelopeKakuNumber3)]
    [InlineData((int)PaperKind.InviteEnvelope, PaperKind.InviteEnvelope)]
    [InlineData(48, PaperKind.Custom)]
    [InlineData(49, PaperKind.Custom)]
    [InlineData((int)PaperKind.LetterExtra, PaperKind.LetterExtra)]
    [InlineData((int)PaperKind.PrcEnvelopeNumber10Rotated, PaperKind.PrcEnvelopeNumber10Rotated)]
    [InlineData(999999, PaperKind.Custom)]
    [InlineData(int.MaxValue, PaperKind.Custom)]
    [InlineData(1 + (int)PaperKind.PrcEnvelopeNumber10Rotated, PaperKind.Custom)]
    [InlineData(-1, (PaperKind)(-1))]
    [InlineData(int.MinValue, (PaperKind)int.MinValue)]
    public void RawKind_Set_GetReturnsExpected(int value, PaperKind expectedKind)
    {
        // Keep the raw code even when a reserved or oversized code reports Custom.
        PaperSize size = new()
        {
            RawKind = value
        };
        Assert.Equal(value, size.RawKind);
        Assert.Equal(expectedKind, size.Kind);

        // Set same.
        size.RawKind = value;
        Assert.Equal(value, size.RawKind);
        Assert.Equal(expectedKind, size.Kind);
    }

    [Fact]
    public void RawKind_SetCustomOnStandardSize_PreservesValuesAndAllowsChanges()
    {
        // Making Letter paper custom keeps its 8.5-by-11-inch dimensions and unlocks editing.
        PaperSize size = new(PaperKind.Letter, "Letter", width: 850, height: 1100);
        Assert.Equal(PaperKind.Letter, size.Kind);
        Assert.Equal((int)PaperKind.Letter, size.RawKind);
        AssertExtensions.Throws<ArgumentException>("value", null, () => size.Width = 875);

        size.RawKind = (int)PaperKind.Custom;

        Assert.Equal(PaperKind.Custom, size.Kind);
        Assert.Equal("Letter", size.PaperName);
        Assert.Equal(850, size.Width);
        Assert.Equal(1100, size.Height);

        size.Width = 875;
        size.Height = 1125;
        size.PaperName = "Custom Letter";

        Assert.Equal(875, size.Width);
        Assert.Equal(1125, size.Height);
        Assert.Equal("Custom Letter", size.PaperName);
    }

    public static IEnumerable<TheoryDataRow<int, int>> Width_Set_TestData()
    {
        foreach (object[] testData in RawKind_TestData())
        {
            yield return new((int)testData[0], -1);
            yield return new((int)testData[0], 0);
            yield return new((int)testData[0], 100);
        }
    }

    [Theory]
    [MemberData(nameof(Width_Set_TestData))]
    public void Width_Set_GetReturnsExpected(int rawKind, int value)
    {
        PaperSize size = new()
        {
            RawKind = rawKind,
            Width = value
        };
        Assert.Equal(value, size.Width);

        // Set same.
        size.Width = value;
        Assert.Equal(value, size.Width);
    }

    [Theory]
    [MemberData(nameof(NonCustomRawKind_TestData))]
    public void Width_SetNonCustomKindConstructor_ThrowsArgumentException(int rawKind)
    {
        // A rejected width change leaves the original width intact.
        PaperSize size = new("name", 100, 200)
        {
            RawKind = rawKind
        };
        AssertExtensions.Throws<ArgumentException>("value", null, () => size.Width = 1);
        Assert.Equal(100, size.Width);
    }

    public static IEnumerable<TheoryDataRow<PaperSize, string>> ToString_TestData()
    {
        yield return new(new PaperSize(), "[PaperSize  Kind=Custom Height=0 Width=0]");
        yield return new(new PaperSize("name", 1, 2), "[PaperSize name Kind=Custom Height=2 Width=1]");
        yield return new(new PaperSize("name", -1, -2), "[PaperSize name Kind=Custom Height=-2 Width=-1]");
    }

    [Theory]
    [MemberData(nameof(ToString_TestData))]
    public void ToString_Invoke_ReturnsExpected(PaperSize size, string expected)
    {
        Assert.Equal(expected, size.ToString());
    }
}
