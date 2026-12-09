// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Drawing2D.Tests;

public class AdjustableArrowCapTests
{
    public static IEnumerable<TheoryDataRow<float, float>> Ctor_Float_Float_TestData()
    {
        yield return new(1f, 1f);
        yield return new(50f, 50f);
        yield return new(float.MaxValue, float.MaxValue);
        // Nonsensical values -- but still permitted.
        yield return new(-1f, 1f);
        yield return new(float.PositiveInfinity, 1f);
        yield return new(float.NegativeInfinity, 1f);
        yield return new(float.NaN, 1f);
        yield return new(0f, 1f);
        yield return new(0f, 0f);
        yield return new(1f, -1f);
    }

    [Theory]
    [MemberData(nameof(Ctor_Float_Float_TestData))]
    public void Ctor_Float_Float(float width, float height)
    {
        using AdjustableArrowCap arrowCap = new(width, height);
        Assert.Equal(width, arrowCap.Width);
        Assert.Equal(height, arrowCap.Height);
        Assert.True(arrowCap.Filled);
    }

    public static IEnumerable<TheoryDataRow<float, float, bool>> Ctor_Float_Float_Bool_TestData()
    {
        foreach (TheoryDataRow<float, float> data in Ctor_Float_Float_TestData())
        {
            yield return new(data.Data.Item1, data.Data.Item2, true);
            yield return new(data.Data.Item1, data.Data.Item2, false);
        }
    }

    [Theory]
    [MemberData(nameof(Ctor_Float_Float_Bool_TestData))]
    public void Ctor_Float_Float_Bool(float width, float height, bool filled)
    {
        using AdjustableArrowCap arrowCap = new(width, height, filled);
        Assert.Equal(width, arrowCap.Width);
        Assert.Equal(height, arrowCap.Height);
        Assert.Equal(filled, arrowCap.Filled);
    }

    public static IEnumerable<TheoryDataRow<object>> Properties_TestData()
    {
        yield return new(-1);
        yield return new(0);
        yield return new(10);
        yield return new(5000);
        yield return new(float.MaxValue);
        yield return new(float.PositiveInfinity);
        yield return new(float.NegativeInfinity);
        yield return new(float.NaN);
    }

    [Theory]
    [MemberData(nameof(Properties_TestData))]
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts the integers to float.
    public void Width_Set_GetReturnsExpected(float width)
#pragma warning restore xUnit1039
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        arrowCap.Width = width;
        Assert.Equal(width, arrowCap.Width);
    }

    [Theory]
    [MemberData(nameof(Properties_TestData))]
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts the integers to float.
    public void Height_Set_GetReturnsExpected(float height)
#pragma warning restore xUnit1039
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        arrowCap.Height = height;
        Assert.Equal(height, arrowCap.Height);
    }

    [Theory]
    [MemberData(nameof(Properties_TestData))]
#pragma warning disable xUnit1039 // Preserve boxed integers and floats; xUnit converts the integers to float.
    public void MiddleInset_Set_GetReturnsExpected(float middleInset)
#pragma warning restore xUnit1039
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        arrowCap.MiddleInset = middleInset;
        Assert.Equal(middleInset, arrowCap.MiddleInset);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Filled_Set_GetReturnsExpected(bool filled)
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        arrowCap.Filled = filled;
        Assert.Equal(filled, arrowCap.Filled);
    }

    [Fact]
    public void Clone_Success()
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        using AdjustableArrowCap clone = Assert.IsType<AdjustableArrowCap>(arrowCap.Clone());
        Assert.NotSame(clone, arrowCap);
        Assert.Equal(clone.Width, arrowCap.Width);
        Assert.Equal(clone.Height, arrowCap.Height);
        Assert.Equal(clone.MiddleInset, arrowCap.MiddleInset);
        Assert.Equal(clone.Filled, arrowCap.Filled);
    }

    [Fact]
    public void BaseCap_ReturnsTriangle()
    {
        using AdjustableArrowCap arrowCap = new(1, 1);
        Assert.Equal(LineCap.Triangle, arrowCap.BaseCap);
    }
}
