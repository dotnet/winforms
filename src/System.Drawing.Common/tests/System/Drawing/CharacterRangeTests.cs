// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

public class CharacterRangeTests
{
    [Fact]
    public void Ctor_Default()
    {
        CharacterRange range = default;
        Assert.Equal(0, range.First);
        Assert.Equal(0, range.Length);
    }

    [Theory]
    [InlineData(-1, -2)]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(int.MinValue, int.MaxValue)]
    [InlineData(int.MaxValue, int.MinValue)]
    [InlineData(int.MinValue, -1)]
    [InlineData(int.MaxValue, 1)]
    public void Ctor_Int_Int(int First, int Length)
    {
        // A range stores both values as supplied, without checking them against text.
        CharacterRange range = new(First, Length);
        Assert.Equal(First, range.First);
        Assert.Equal(Length, range.Length);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void First_Set_GetReturnsExpected(int value)
    {
        // Changing First must leave the existing Length alone.
        const int Length = 2;
        CharacterRange range = new(1, Length) { First = value };
        Assert.Equal(value, range.First);
        Assert.Equal(Length, range.Length);

        // Set same.
        range.First = value;
        Assert.Equal(value, range.First);
        Assert.Equal(Length, range.Length);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Length_Set_GetReturnsExpected(int value)
    {
        // Changing Length must leave the existing First alone.
        const int First = 1;
        CharacterRange range = new(First, 2) { Length = value };
        Assert.Equal(value, range.Length);
        Assert.Equal(First, range.First);

        // Set same.
        range.Length = value;
        Assert.Equal(value, range.Length);
        Assert.Equal(First, range.First);
    }

    public static IEnumerable<TheoryDataRow<CharacterRange, object?, bool>> Equals_TestData()
    {
        yield return new(new CharacterRange(1, 2), new CharacterRange(1, 2), true);
        yield return new(new CharacterRange(1, 2), new CharacterRange(2, 2), false);
        yield return new(new CharacterRange(1, 2), new CharacterRange(1, 1), false);
        yield return new(new CharacterRange(1, 2), new(), false);

        // .NET Framework throws NullReferenceException.
        if (!PlatformDetection.IsNetFramework)
        {
            yield return new(new CharacterRange(1, 2), null, false);
        }
    }

    [Theory]
    [MemberData(nameof(Equals_TestData))]
    public void Equals_Invoke_ReturnsExpected(CharacterRange range, object? obj, bool expected)
    {
        // Both fields determine equality; only equal ranges must have matching hashes.
        Assert.Equal(expected, range.Equals(obj));
        if (obj is CharacterRange otherRange)
        {
            Assert.Equal(expected, range.Equals(otherRange));
            Assert.Equal(expected, range == otherRange);
            Assert.Equal(!expected, range != otherRange);
            if (expected)
            {
                Assert.Equal(range.GetHashCode(), otherRange.GetHashCode());
            }
        }
    }
}
