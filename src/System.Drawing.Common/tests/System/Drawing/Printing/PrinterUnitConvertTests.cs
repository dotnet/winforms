// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// Copyright (C) 2004-2005 Novell, Inc (http://www.novell.com)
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
//
//  Jordi Mas i Hernandez (jordi@ximian.com)
//

namespace System.Drawing.Printing.Tests;

public class PrinterUnitConvertTests
{
    // The same fractional length is preserved across every pair of printer units.
    [Theory]
    [InlineData(12.5, PrinterUnit.Display, PrinterUnit.Display, 12.5)]
    [InlineData(12.5, PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch, 125.0)]
    [InlineData(12.5, PrinterUnit.Display, PrinterUnit.HundredthsOfAMillimeter, 317.5)]
    [InlineData(12.5, PrinterUnit.Display, PrinterUnit.TenthsOfAMillimeter, 31.75)]
    [InlineData(125.0, PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display, 12.5)]
    [InlineData(125.0, PrinterUnit.ThousandthsOfAnInch, PrinterUnit.ThousandthsOfAnInch, 125.0)]
    [InlineData(125.0, PrinterUnit.ThousandthsOfAnInch, PrinterUnit.HundredthsOfAMillimeter, 317.5)]
    [InlineData(125.0, PrinterUnit.ThousandthsOfAnInch, PrinterUnit.TenthsOfAMillimeter, 31.75)]
    [InlineData(317.5, PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.Display, 12.5)]
    [InlineData(317.5, PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 125.0)]
    [InlineData(317.5, PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 317.5)]
    [InlineData(317.5, PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 31.75)]
    [InlineData(31.75, PrinterUnit.TenthsOfAMillimeter, PrinterUnit.Display, 12.5)]
    [InlineData(31.75, PrinterUnit.TenthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 125.0)]
    [InlineData(31.75, PrinterUnit.TenthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 317.5)]
    [InlineData(31.75, PrinterUnit.TenthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 31.75)]
    public void Convert_Double_FractionalLength_ReturnsExpected(
        double value, PrinterUnit fromUnit, PrinterUnit toUnit, double expected)
    {
        Assert.Equal(expected, PrinterUnitConvert.Convert(value, fromUnit, toUnit), precision: 8);
    }

    // Zero and negative fractional lengths retain their sign and scale.
    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(-12.5, -31.75)]
    [InlineData(12.5, 31.75)]
    public void Convert_Double_SignedValues_ReturnsExpected(double value, double expected)
    {
        Assert.Equal(expected, PrinterUnitConvert.Convert(value, PrinterUnit.Display, PrinterUnit.TenthsOfAMillimeter), precision: 8);
    }

    // Integer conversions round midpoint values to the nearest even integer for both signs.
    [Theory]
    [InlineData(-26, -3)]
    [InlineData(-25, -2)]
    [InlineData(-15, -2)]
    [InlineData(-5, 0)]
    [InlineData(-4, 0)]
    [InlineData(0, 0)]
    [InlineData(4, 0)]
    [InlineData(5, 0)]
    [InlineData(15, 2)]
    [InlineData(25, 2)]
    [InlineData(26, 3)]
    public void Convert_Int_Rounding_ReturnsExpected(int value, int expected)
    {
        Assert.Equal(expected, PrinterUnitConvert.Convert(value, PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display));
    }

    // Values at the integer limits and safely scaled near them remain representable.
    [Theory]
    [InlineData(int.MinValue, PrinterUnit.Display, PrinterUnit.Display, int.MinValue)]
    [InlineData(int.MaxValue, PrinterUnit.Display, PrinterUnit.Display, int.MaxValue)]
    [InlineData(-214748364, PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch, -2147483640)]
    [InlineData(214748364, PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch, 2147483640)]
    public void Convert_Int_RepresentableLimits_ReturnsExpected(
        int value, PrinterUnit fromUnit, PrinterUnit toUnit, int expected)
    {
        Assert.Equal(expected, PrinterUnitConvert.Convert(value, fromUnit, toUnit));
    }

    // Each signed geometry component is rounded independently.
    [Fact]
    public void Convert_Geometry_SignedComponents_ReturnsExpected()
    {
        const PrinterUnit FromUnit = PrinterUnit.ThousandthsOfAnInch;
        const PrinterUnit ToUnit = PrinterUnit.Display;

        Assert.Equal(new Point(0, -2), PrinterUnitConvert.Convert(new Point(5, -15), FromUnit, ToUnit));
        Assert.Equal(new Size(2, -4), PrinterUnitConvert.Convert(new Size(25, -35), FromUnit, ToUnit));
        Assert.Equal(new Rectangle(0, -2, 2, -4), PrinterUnitConvert.Convert(new Rectangle(5, -15, 25, -35), FromUnit, ToUnit));
    }

    // Midpoint margins survive a conversion back after their public integer values are rounded.
    [Fact]
    public void Convert_Margins_FractionalRoundTrip_PreservesValues()
    {
        Margins original = new(5, 15, 25, 35);
        Margins converted = PrinterUnitConvert.Convert(original, PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display);

        Assert.Equal(new Margins(0, 2, 2, 4), converted);
        Assert.Equal(original, PrinterUnitConvert.Convert(converted, PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch));
    }

    // Metric conversion retains fractional precision beyond one decimal place on a round trip.
    [Fact]
    public void Convert_Margins_MetricRoundTrip_PreservesValues()
    {
        Margins original = new(11, 22, 33, 44);
        Margins converted = PrinterUnitConvert.Convert(original, PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.Display);

        Assert.Equal(new Margins(0, 1, 1, 2), converted);
        Assert.Equal(original, PrinterUnitConvert.Convert(converted, PrinterUnit.Display, PrinterUnit.HundredthsOfAMillimeter));
    }

    [Theory]
    [InlineData(PrinterUnit.Display, PrinterUnit.Display, 100)]
    [InlineData(PrinterUnit.Display, PrinterUnit.HundredthsOfAMillimeter, 2540)]
    [InlineData(PrinterUnit.Display, PrinterUnit.TenthsOfAMillimeter, 254)]
    [InlineData(PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch, 1000)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.Display, 4)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 100)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 10)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 39)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.Display, 39)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 1000)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 100)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 394)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display, 10)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.HundredthsOfAMillimeter, 254)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.TenthsOfAMillimeter, 25)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.ThousandthsOfAnInch, 100)]
    public void Convert_Int_ReturnsExpected(PrinterUnit fromUnit, PrinterUnit toUnit, int expectedResult)
    {
        int converted = PrinterUnitConvert.Convert(100, fromUnit, toUnit);
        Assert.Equal(expectedResult, converted);
    }

    [Theory]
    [InlineData(PrinterUnit.Display, PrinterUnit.Display, 100, 1000)]
    [InlineData(PrinterUnit.Display, PrinterUnit.HundredthsOfAMillimeter, 2540, 25400)]
    [InlineData(PrinterUnit.Display, PrinterUnit.TenthsOfAMillimeter, 254, 2540)]
    [InlineData(PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch, 1000, 10000)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.Display, 4, 39)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 100, 1000)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 10, 100)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 39, 394)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.Display, 39, 394)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 1000, 10000)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 100, 1000)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 394, 3937)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display, 10, 100)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.HundredthsOfAMillimeter, 254, 2540)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.TenthsOfAMillimeter, 25, 254)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.ThousandthsOfAnInch, 100, 1000)]
    public void Convert_Point_ReturnsExpected(PrinterUnit fromUnit, PrinterUnit toUnit, int expectedX, int expectedY)
    {
        var converted = PrinterUnitConvert.Convert(new Point(100, 1000), fromUnit, toUnit);
        Assert.Equal(new Point(expectedX, expectedY), converted);
    }

    [Theory]
    [InlineData(PrinterUnit.Display, PrinterUnit.Display, 100, 1000)]
    [InlineData(PrinterUnit.Display, PrinterUnit.HundredthsOfAMillimeter, 2540, 25400)]
    [InlineData(PrinterUnit.Display, PrinterUnit.TenthsOfAMillimeter, 254, 2540)]
    [InlineData(PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch, 1000, 10000)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.Display, 4, 39)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 100, 1000)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 10, 100)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 39, 394)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.Display, 39, 394)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 1000, 10000)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 100, 1000)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 394, 3937)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display, 10, 100)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.HundredthsOfAMillimeter, 254, 2540)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.TenthsOfAMillimeter, 25, 254)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.ThousandthsOfAnInch, 100, 1000)]
    public void Convert_Rectangle_ReturnsExpected(PrinterUnit fromUnit, PrinterUnit toUnit, int expectedLeftValue, int expectedRightValue)
    {
        var converted = PrinterUnitConvert.Convert(new Rectangle(100, 1000, 100, 1000), fromUnit, toUnit);
        Assert.Equal(new Rectangle(expectedLeftValue, expectedRightValue, expectedLeftValue, expectedRightValue), converted);
    }

    [Theory]
    [InlineData(PrinterUnit.Display, PrinterUnit.Display, 100, 1000)]
    [InlineData(PrinterUnit.Display, PrinterUnit.HundredthsOfAMillimeter, 2540, 25400)]
    [InlineData(PrinterUnit.Display, PrinterUnit.TenthsOfAMillimeter, 254, 2540)]
    [InlineData(PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch, 1000, 10000)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.Display, 4, 39)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 100, 1000)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 10, 100)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 39, 394)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.Display, 39, 394)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 1000, 10000)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 100, 1000)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 394, 3937)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display, 10, 100)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.HundredthsOfAMillimeter, 254, 2540)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.TenthsOfAMillimeter, 25, 254)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.ThousandthsOfAnInch, 100, 1000)]
    public void Convert_Size_ReturnsExpected(PrinterUnit fromUnit, PrinterUnit toUnit, int expectedX, int expectedY)
    {
        var converted = PrinterUnitConvert.Convert(new Size(100, 1000), fromUnit, toUnit);
        Assert.Equal(new Size(expectedX, expectedY), converted);
    }

    [Theory]
    [InlineData(PrinterUnit.Display, PrinterUnit.Display, 100, 1000, 100, 1000)]
    [InlineData(PrinterUnit.Display, PrinterUnit.HundredthsOfAMillimeter, 2540, 25400, 2540, 25400)]
    [InlineData(PrinterUnit.Display, PrinterUnit.TenthsOfAMillimeter, 254, 2540, 254, 2540)]
    [InlineData(PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch, 1000, 10000, 1000, 10000)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.Display, 4, 39, 4, 39)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 100, 1000, 100, 1000)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 10, 100, 10, 100)]
    [InlineData(PrinterUnit.HundredthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 39, 394, 39, 394)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.Display, 39, 394, 39, 394)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.HundredthsOfAMillimeter, 1000, 10000, 1000, 10000)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.TenthsOfAMillimeter, 100, 1000, 100, 1000)]
    [InlineData(PrinterUnit.TenthsOfAMillimeter, PrinterUnit.ThousandthsOfAnInch, 394, 3937, 394, 3937)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display, 10, 100, 10, 100)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.HundredthsOfAMillimeter, 254, 2540, 254, 2540)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.TenthsOfAMillimeter, 25, 254, 25, 254)]
    [InlineData(PrinterUnit.ThousandthsOfAnInch, PrinterUnit.ThousandthsOfAnInch, 100, 1000, 100, 1000)]
    public void Convert_Margins_ReturnsExpected(PrinterUnit fromUnit, PrinterUnit toUnit, int expectedLeft, int expectedRight, int expectedTop, int expectedBottom)
    {
        var converted = PrinterUnitConvert.Convert(new Margins(100, 1000, 100, 1000), fromUnit, toUnit);
        Assert.Equal(new Margins(expectedLeft, expectedRight, expectedTop, expectedBottom), converted);
    }
}
