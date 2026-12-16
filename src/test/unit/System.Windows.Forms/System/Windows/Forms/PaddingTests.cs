// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing;
using System.Globalization;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class PaddingTests
{
    [Fact]
    public void Padding_Ctor_Default()
    {
        Padding padding = default;
        Assert.Equal(-1, padding.All);
        Assert.Equal(0, padding.Left);
        Assert.Equal(0, padding.Top);
        Assert.Equal(0, padding.Right);
        Assert.Equal(0, padding.Bottom);
        Assert.Equal(0, padding.Horizontal);
        Assert.Equal(0, padding.Vertical);
        Assert.Equal(Size.Empty, padding.Size);
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_Ctor_Int(int all)
    {
        Padding padding = new(all);
        Assert.Equal(all, padding.All);
        Assert.Equal(all, padding.Left);
        Assert.Equal(all, padding.Top);
        Assert.Equal(all, padding.Right);
        Assert.Equal(all, padding.Bottom);
        Assert.Equal(all * 2, padding.Horizontal);
        Assert.Equal(all * 2, padding.Vertical);
        Assert.Equal(new Size(all * 2, all * 2), padding.Size);
    }

    // Constructing a padding from four sides reports All only when every side matches, and reports
    // -1 otherwise, so a uniform -1 padding is indistinguishable from a non-uniform one through All.
    // Horizontal, Vertical and Size use unchecked addition, so extreme sides wrap around instead of
    // throwing; the expected sums are written out explicitly to verify the wrapped results.
    [Theory]
    [InlineData(-1, -2, -3, -4, -1, -4, -6)]
    [InlineData(0, 0, 0, 0, 0, 0, 0)]
    [InlineData(1, 1, 1, 1, 1, 2, 2)]
    [InlineData(2, 1, 1, 1, -1, 3, 2)]
    [InlineData(1, 2, 1, 1, -1, 2, 3)]
    [InlineData(1, 1, 2, 1, -1, 3, 2)]
    [InlineData(1, 1, 1, 2, -1, 2, 3)]
    [InlineData(1, 2, 3, 4, -1, 4, 6)]
    [InlineData(-1, -1, -1, -1, -1, -2, -2)]
    [InlineData(int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue, -2, -2)]
    [InlineData(int.MinValue, int.MinValue, int.MinValue, int.MinValue, int.MinValue, 0, 0)]
    [InlineData(int.MaxValue, 0, 1, 0, -1, int.MinValue, 0)]
    [InlineData(0, int.MinValue, 0, -1, -1, 0, int.MaxValue)]
    [InlineData(int.MinValue, int.MaxValue, int.MaxValue, int.MinValue, -1, -1, -1)]
    public void Padding_Ctor_Int_Int_Int_Int(
        int left,
        int top,
        int right,
        int bottom,
        int expectedAll,
        int expectedHorizontal,
        int expectedVertical)
    {
        Padding padding = new(left, top, right, bottom);
        Assert.Equal(expectedAll, padding.All);
        Assert.Equal(left, padding.Left);
        Assert.Equal(top, padding.Top);
        Assert.Equal(right, padding.Right);
        Assert.Equal(bottom, padding.Bottom);
        Assert.Equal(expectedHorizontal, padding.Horizontal);
        Assert.Equal(expectedVertical, padding.Vertical);
        Assert.Equal(new Size(expectedHorizontal, expectedVertical), padding.Size);
    }

    [Fact]
    public void Padding_Empty_Get_ReturnsExpected()
    {
        Padding padding = Padding.Empty;
        Assert.Equal(0, padding.All);
        Assert.Equal(0, padding.Left);
        Assert.Equal(0, padding.Top);
        Assert.Equal(0, padding.Right);
        Assert.Equal(0, padding.Bottom);
        Assert.Equal(0, padding.Horizontal);
        Assert.Equal(0, padding.Vertical);
        Assert.Equal(Size.Empty, padding.Size);
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_All_Set_GetReturnsExpected(int value)
    {
        Padding padding = new(1, 2, 3, 4)
        {
            All = value
        };
        Assert.Equal(value, padding.All);
        Assert.Equal(value, padding.Left);
        Assert.Equal(value, padding.Top);
        Assert.Equal(value, padding.Right);
        Assert.Equal(value, padding.Bottom);
    }

    [Fact]
    public void Padding_AllPropertyDescriptor_ResetValue_SetsToZero()
    {
        Padding padding = new(1, 2, 3, 4);
        object boxedPadding = padding;
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(padding);
        PropertyDescriptor property = properties[nameof(Padding.All)];
        Assert.False(property.CanResetValue(boxedPadding));
        Assert.False(property.ShouldSerializeValue(boxedPadding));
        property.ResetValue(boxedPadding);

        Assert.Equal(0, ((Padding)boxedPadding).All);
        Assert.Equal(0, ((Padding)boxedPadding).Left);
        Assert.Equal(0, ((Padding)boxedPadding).Top);
        Assert.Equal(0, ((Padding)boxedPadding).Right);
        Assert.Equal(0, ((Padding)boxedPadding).Bottom);
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
    }

    [Fact]
    public void Padding_AllPropertyDescriptor_ResetValueOnAll_SetsToZero()
    {
        Padding padding = new(1);
        object boxedPadding = padding;
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(padding);
        PropertyDescriptor property = properties[nameof(Padding.All)];
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
        property.ResetValue(boxedPadding);

        Assert.Equal(0, ((Padding)boxedPadding).All);
        Assert.Equal(0, ((Padding)boxedPadding).Left);
        Assert.Equal(0, ((Padding)boxedPadding).Top);
        Assert.Equal(0, ((Padding)boxedPadding).Right);
        Assert.Equal(0, ((Padding)boxedPadding).Bottom);
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_All_SetOnAll_GetReturnsExpected(int value)
    {
        Padding padding = new(2)
        {
            All = value
        };
        Assert.Equal(value, padding.All);
        Assert.Equal(value, padding.Left);
        Assert.Equal(value, padding.Top);
        Assert.Equal(value, padding.Right);
        Assert.Equal(value, padding.Bottom);
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_Left_Set_GetReturnsExpected(int value)
    {
        Padding padding = new(1, 2, 3, 4)
        {
            Left = value
        };
        Assert.Equal(-1, padding.All);
        Assert.Equal(value, padding.Left);
        Assert.Equal(2, padding.Top);
        Assert.Equal(3, padding.Right);
        Assert.Equal(4, padding.Bottom);
    }

    [Fact]
    public void Padding_LeftPropertyDescriptor_ResetValue_SetsToZero()
    {
        Padding padding = new(1, 2, 3, 4);
        object boxedPadding = padding;
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(padding);
        PropertyDescriptor property = properties[nameof(Padding.Left)];
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
        property.ResetValue(boxedPadding);

        Assert.Equal(-1, ((Padding)boxedPadding).All);
        Assert.Equal(0, ((Padding)boxedPadding).Left);
        Assert.Equal(2, ((Padding)boxedPadding).Top);
        Assert.Equal(3, ((Padding)boxedPadding).Right);
        Assert.Equal(4, ((Padding)boxedPadding).Bottom);
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_Left_SetOnAll_GetReturnsExpected(int value)
    {
        Padding padding = new(5)
        {
            Left = value
        };
        Assert.Equal(-1, padding.All);
        Assert.Equal(value, padding.Left);
        Assert.Equal(5, padding.Top);
        Assert.Equal(5, padding.Right);
        Assert.Equal(5, padding.Bottom);
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_Top_Set_GetReturnsExpected(int value)
    {
        Padding padding = new(1, 2, 3, 4)
        {
            Top = value
        };
        Assert.Equal(-1, padding.All);
        Assert.Equal(1, padding.Left);
        Assert.Equal(value, padding.Top);
        Assert.Equal(3, padding.Right);
        Assert.Equal(4, padding.Bottom);
    }

    [Fact]
    public void Padding_TopPropertyDescriptor_ResetValue_SetsToZero()
    {
        Padding padding = new(1, 2, 3, 4);
        object boxedPadding = padding;
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(padding);
        PropertyDescriptor property = properties[nameof(Padding.Top)];
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
        property.ResetValue(boxedPadding);

        Assert.Equal(-1, ((Padding)boxedPadding).All);
        Assert.Equal(1, ((Padding)boxedPadding).Left);
        Assert.Equal(0, ((Padding)boxedPadding).Top);
        Assert.Equal(3, ((Padding)boxedPadding).Right);
        Assert.Equal(4, ((Padding)boxedPadding).Bottom);
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_Top_SetOnAll_GetReturnsExpected(int value)
    {
        Padding padding = new(5)
        {
            Top = value
        };
        Assert.Equal(-1, padding.All);
        Assert.Equal(5, padding.Left);
        Assert.Equal(value, padding.Top);
        Assert.Equal(5, padding.Right);
        Assert.Equal(5, padding.Bottom);
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_Right_Set_GetReturnsExpected(int value)
    {
        Padding padding = new(1, 2, 3, 4)
        {
            Right = value
        };
        Assert.Equal(-1, padding.All);
        Assert.Equal(1, padding.Left);
        Assert.Equal(2, padding.Top);
        Assert.Equal(value, padding.Right);
        Assert.Equal(4, padding.Bottom);
    }

    [Fact]
    public void Padding_RightPropertyDescriptor_ResetValue_SetsToZero()
    {
        Padding padding = new(1, 2, 3, 4);
        object boxedPadding = padding;
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(padding);
        PropertyDescriptor property = properties[nameof(Padding.Right)];
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
        property.ResetValue(boxedPadding);

        Assert.Equal(-1, ((Padding)boxedPadding).All);
        Assert.Equal(1, ((Padding)boxedPadding).Left);
        Assert.Equal(2, ((Padding)boxedPadding).Top);
        Assert.Equal(0, ((Padding)boxedPadding).Right);
        Assert.Equal(4, ((Padding)boxedPadding).Bottom);
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_Right_SetOnAll_GetReturnsExpected(int value)
    {
        Padding padding = new(5)
        {
            Right = value
        };
        Assert.Equal(-1, padding.All);
        Assert.Equal(5, padding.Left);
        Assert.Equal(5, padding.Top);
        Assert.Equal(value, padding.Right);
        Assert.Equal(5, padding.Bottom);
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_Bottom_Set_GetReturnsExpected(int value)
    {
        Padding padding = new(1, 2, 3, 4)
        {
            Bottom = value
        };
        Assert.Equal(-1, padding.All);
        Assert.Equal(1, padding.Left);
        Assert.Equal(2, padding.Top);
        Assert.Equal(3, padding.Right);
        Assert.Equal(value, padding.Bottom);
    }

    [Fact]
    public void Padding_BottomPropertyDescriptor_ResetValue_SetsToZero()
    {
        Padding padding = new(1, 2, 3, 4);
        object boxedPadding = padding;
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(padding);
        PropertyDescriptor property = properties[nameof(Padding.Bottom)];
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
        property.ResetValue(boxedPadding);

        Assert.Equal(-1, ((Padding)boxedPadding).All);
        Assert.Equal(1, ((Padding)boxedPadding).Left);
        Assert.Equal(2, ((Padding)boxedPadding).Top);
        Assert.Equal(3, ((Padding)boxedPadding).Right);
        Assert.Equal(0, ((Padding)boxedPadding).Bottom);
        Assert.True(property.CanResetValue(boxedPadding));
        Assert.True(property.ShouldSerializeValue(boxedPadding));
    }

    [Theory]
    [IntegerData<int>]
    public void Padding_Bottom_SetOnAll_GetReturnsExpected(int value)
    {
        Padding padding = new(5)
        {
            Bottom = value
        };
        Assert.Equal(-1, padding.All);
        Assert.Equal(5, padding.Left);
        Assert.Equal(5, padding.Top);
        Assert.Equal(5, padding.Right);
        Assert.Equal(value, padding.Bottom);
    }

    [Theory]
    [InlineData(nameof(Padding.Left))]
    [InlineData(nameof(Padding.Top))]
    [InlineData(nameof(Padding.Right))]
    [InlineData(nameof(Padding.Bottom))]
    public void Padding_Side_SetSameValueOnAll_ClearsAll(string side)
    {
        // Setting even an unchanged side of uniform padding clears its uniform state.
        Padding padding = new(5);

        switch (side)
        {
            case nameof(Padding.Left):
                padding.Left = 5;
                break;
            case nameof(Padding.Top):
                padding.Top = 5;
                break;
            case nameof(Padding.Right):
                padding.Right = 5;
                break;
            case nameof(Padding.Bottom):
                padding.Bottom = 5;
                break;
        }

        Assert.Equal(-1, padding.All);
        Assert.Equal(5, padding.Left);
        Assert.Equal(5, padding.Top);
        Assert.Equal(5, padding.Right);
        Assert.Equal(5, padding.Bottom);
    }

    [Theory]
    [InlineData(nameof(Padding.Left))]
    [InlineData(nameof(Padding.Top))]
    [InlineData(nameof(Padding.Right))]
    [InlineData(nameof(Padding.Bottom))]
    public void Padding_Side_SetToMatchOtherSides_LeavesAllNonuniform(string side)
    {
        // Equal sides reached through an individual setter retain the nonuniform sentinel.
        Padding padding = side switch
        {
            nameof(Padding.Left) => new(4, 5, 5, 5),
            nameof(Padding.Top) => new(5, 4, 5, 5),
            nameof(Padding.Right) => new(5, 5, 4, 5),
            _ => new(5, 5, 5, 4)
        };

        switch (side)
        {
            case nameof(Padding.Left):
                padding.Left = 5;
                break;
            case nameof(Padding.Top):
                padding.Top = 5;
                break;
            case nameof(Padding.Right):
                padding.Right = 5;
                break;
            case nameof(Padding.Bottom):
                padding.Bottom = 5;
                break;
        }

        Assert.Equal(-1, padding.All);
        Assert.Equal(5, padding.Left);
        Assert.Equal(5, padding.Top);
        Assert.Equal(5, padding.Right);
        Assert.Equal(5, padding.Bottom);
        Assert.Equal(new Padding(5), padding);

        padding.All = 5;

        Assert.Equal(5, padding.All);
        Assert.Equal(5, padding.Left);
        Assert.Equal(5, padding.Top);
        Assert.Equal(5, padding.Right);
        Assert.Equal(5, padding.Bottom);
    }

    [Fact]
    public void Padding_MutatedCopies_DoNotChangeOriginalOrBoxedValue()
    {
        // Mutating either value copy leaves the boxed snapshot and original unchanged.
        Padding original = new(1, 2, 3, 4);
        object boxed = original;
        Padding copy = (Padding)boxed;

        original.All = 5;
        copy.Left = 6;

        Assert.Equal(new Padding(5), original);
        Assert.Equal(5, original.All);
        Assert.Equal(new Padding(6, 2, 3, 4), copy);
        Assert.Equal(-1, copy.All);
        Assert.Equal(new Padding(1, 2, 3, 4), (Padding)boxed);
        Assert.Equal(-1, ((Padding)boxed).All);
    }

    public static IEnumerable<TheoryDataRow<Padding, Padding, Padding>> Add_TestData()
    {
        yield return new(new Padding(1, 2, 3, 4), new Padding(2, 3, 4, 5), new Padding(3, 5, 7, 9));

        // Adding Empty or default(Padding) leaves every side unchanged.
        yield return new(new Padding(1, 2, 3, 4), Padding.Empty, new Padding(1, 2, 3, 4));
        yield return new(default, new Padding(1, 2, 3, 4), new Padding(1, 2, 3, 4));

        // Adding two default values (no uniform All) produces a uniform zero result, so All becomes 0.
        yield return new(default, default, new Padding(0));

        // Non-uniform operands whose per-side sums match produce a uniform result with All set.
        yield return new(new Padding(1, 2, 3, 4), new Padding(3, 2, 1, 0), new Padding(4));

        // Negative sides are allowed; each side is summed independently.
        yield return new(new Padding(1, 2, 3, 4), new Padding(-5, -7, -9, -11), new Padding(-4, -5, -6, -7));

        // Sides use unchecked int addition: Left and Bottom wrap past MaxValue, Top wraps past MinValue,
        // and Right does not wrap. Distinct results per side catch any side mix-up.
        yield return new(
            new Padding(int.MaxValue, int.MinValue, -3, int.MaxValue),
            new Padding(1, -1, 5, int.MaxValue),
            new Padding(int.MinValue, int.MaxValue, 2, -2));

        // Right wraps from MinValue + MinValue to zero while the other sides stay in range.
        yield return new(
            new Padding(5, -7, int.MinValue, 0),
            new Padding(-9, 4, int.MinValue, int.MinValue),
            new Padding(-4, -3, 0, int.MinValue));
    }

    [Theory]
    [MemberData(nameof(Add_TestData))]
    public void Padding_Add_Invoke_ReturnsExpected(Padding p1, Padding p2, Padding expected)
    {
        // The operator and the static method must agree side-wise and on whether the result is uniform.
        Padding result = p1 + p2;
        Padding staticResult = Padding.Add(p1, p2);

        Assert.Equal(expected, result);
        Assert.Equal(expected, staticResult);
        AssertSides(expected, result);
        AssertSides(expected, staticResult);

        // Addition is commutative because each side is summed independently.
        Assert.Equal(expected, p2 + p1);
    }

    public static IEnumerable<TheoryDataRow<Padding, Padding, Padding>> Subtract_TestData()
    {
        yield return new(new Padding(2, 3, 4, 5), new Padding(1, 2, 3, 4), new Padding(1, 1, 1, 1));

        // Subtracting a value from itself yields a uniform zero result that matches Padding.Empty.
        yield return new(new Padding(1, 2, 3, 4), new Padding(1, 2, 3, 4), Padding.Empty);

        // Subtracting Empty or default(Padding) leaves every side unchanged.
        yield return new(new Padding(1, 2, 3, 4), Padding.Empty, new Padding(1, 2, 3, 4));
        yield return new(new Padding(1, 2, 3, 4), default, new Padding(1, 2, 3, 4));

        // Results may be negative; each side is subtracted independently.
        yield return new(new Padding(1, 2, 3, 4), new Padding(2, 4, 6, 8), new Padding(-1, -2, -3, -4));

        // A uniform -1 result has All == -1, the same value reported for non-uniform padding;
        // the helper's uniform-flag check distinguishes the two states.
        yield return new(Padding.Empty, new Padding(1), new Padding(-1));

        // Sides use unchecked int subtraction: Left wraps past MinValue, Top and Right wrap past MaxValue,
        // and Bottom does not wrap. Distinct results per side catch any side mix-up.
        yield return new(
            new Padding(int.MinValue, int.MaxValue, 0, 7),
            new Padding(1, -1, int.MinValue, -3),
            new Padding(int.MaxValue, int.MinValue, int.MinValue, 10));
    }

    [Theory]
    [MemberData(nameof(Subtract_TestData))]
    public void Padding_Subtract_Invoke_ReturnsExpected(Padding p1, Padding p2, Padding expected)
    {
        // The operator and the static method must agree side-wise and on whether the result is uniform.
        Padding result = p1 - p2;
        Padding staticResult = Padding.Subtract(p1, p2);

        Assert.Equal(expected, result);
        Assert.Equal(expected, staticResult);
        AssertSides(expected, result);
        AssertSides(expected, staticResult);
    }

    private static void AssertSides(Padding expected, Padding actual)
    {
        Assert.Equal(expected.Left, actual.Left);
        Assert.Equal(expected.Top, actual.Top);
        Assert.Equal(expected.Right, actual.Right);
        Assert.Equal(expected.Bottom, actual.Bottom);
        Assert.Equal(expected.All, actual.All);

        // All alone cannot distinguish uniform -1 from non-uniform padding, so compare the uniform flag too.
        Assert.Equal(expected.ShouldSerializeAll(), actual.ShouldSerializeAll());
    }

    public static IEnumerable<TheoryDataRow<Padding, object, bool>> Equals_TestData()
    {
        yield return new(new Padding(1), new Padding(1), true);
        yield return new(new Padding(1), new Padding(1, 1, 1, 1), true);
        yield return new(new Padding(1), new Padding(1, 2, 1, 1), false);
        yield return new(new Padding(1), new Padding(1, 1, 3, 1), false);
        yield return new(new Padding(1), new Padding(1, 1, 1, 4), false);

        yield return new(new Padding(1, 2, 3, 4), new Padding(1, 2, 3, 4), true);
        yield return new(new Padding(1, 2, 3, 4), new Padding(1, 1, 3, 4), false);
        yield return new(new Padding(1, 2, 3, 4), new Padding(1, 2, 2, 4), false);
        yield return new(new Padding(1, 2, 3, 4), new Padding(1, 2, 3, 3), false);
        yield return new(new Padding(1, 2, 3, 4), new Padding(1), false);

        // A difference in Left alone must make the values unequal.
        yield return new(new Padding(1), new Padding(2, 1, 1, 1), false);
        yield return new(new Padding(1, 2, 3, 4), new Padding(0, 2, 3, 4), false);

        // Padding has no range validation, so negative sides compare by value like any other side.
        yield return new(new Padding(-1), new Padding(-1, -1, -1, -1), true);
        yield return new(new Padding(-1, -2, -3, -4), new Padding(-1, -2, -3, -4), true);
        yield return new(new Padding(-1, -2, -3, -4), new Padding(1, 2, 3, 4), false);

        // Extreme int values compare side-wise; swapping the extremes between sides makes the values unequal.
        yield return new(
            new Padding(int.MinValue, int.MaxValue, int.MinValue, int.MaxValue),
            new Padding(int.MinValue, int.MaxValue, int.MinValue, int.MaxValue),
            true);
        yield return new(
            new Padding(int.MinValue, int.MaxValue, int.MinValue, int.MaxValue),
            new Padding(int.MaxValue, int.MinValue, int.MaxValue, int.MinValue),
            false);

        yield return new(new Padding(1, 2, 3, 4), new(), false);
        yield return new(new Padding(1, 2, 3, 4), null, false);

        // Objects that are not Padding never compare equal, even when their value or text matches.
        yield return new(new Padding(1), 1, false);
        yield return new(new Padding(1), "{Left=1,Top=1,Right=1,Bottom=1}", false);
    }

    [Theory]
    [MemberData(nameof(Equals_TestData))]
    public void Padding_Equals_Invoke_ReturnsExpected(Padding padding, object other, bool expected)
    {
        if (other is Padding otherPadding)
        {
            // The typed, object and operator comparisons must all agree in both directions.
            Assert.Equal(expected, padding.Equals(otherPadding));
            Assert.Equal(expected, otherPadding.Equals(padding));
            Assert.Equal(expected, padding == otherPadding);
            Assert.Equal(expected, otherPadding == padding);
            Assert.Equal(!expected, padding != otherPadding);
            Assert.Equal(!expected, otherPadding != padding);
            if (expected)
            {
                // Only equal values are required to share a hash code; unequal values may collide.
                Assert.Equal(padding.GetHashCode(), otherPadding.GetHashCode());
                Assert.Equal(padding.ToString(), otherPadding.ToString());
            }
        }

        Assert.Equal(expected, padding.Equals(other));
    }

    [Theory]
    [InlineData(1, 2, 3, 4, "{Left=1,Top=2,Right=3,Bottom=4}")]
    [InlineData(-1, -2, -3, -4, "{Left=-1,Top=-2,Right=-3,Bottom=-4}")]
    [InlineData(int.MinValue, int.MaxValue, 0, -1, "{Left=-2147483648,Top=2147483647,Right=0,Bottom=-1}")]
    public void Padding_ToString_Invoke_ReturnsExpected(int left, int top, int right, int bottom, string expected)
    {
        // Each side is formatted in Left, Top, Right, Bottom order, including negative and extreme values.
        using ThreadCultureChange cultureChange = new(CultureInfo.InvariantCulture);
        Padding padding = new(left, top, right, bottom);
        Assert.Equal(expected, padding.ToString());
    }

    [Fact]
    public void Padding_ToString_InvokeAll_ReturnsExpected()
    {
        Padding padding = new(1);
        Assert.Equal("{Left=1,Top=1,Right=1,Bottom=1}", padding.ToString());
    }

    [Fact]
    public void Padding_DefaultAndEmpty_AreEqualButReportDifferentAll()
    {
        // default(Padding) has no uniform "All" value while Padding.Empty is created as All = 0,
        // yet both describe zero on every side and must compare, hash and format identically.
        Padding defaultPadding = default;
        Padding empty = Padding.Empty;

        Assert.Equal(-1, defaultPadding.All);
        Assert.Equal(0, empty.All);

        Assert.True(defaultPadding.Equals(empty));
        Assert.True(empty.Equals((object)defaultPadding));
        Assert.True(defaultPadding == empty);
        Assert.False(defaultPadding != empty);
        Assert.Equal(empty.GetHashCode(), defaultPadding.GetHashCode());
        Assert.Equal("{Left=0,Top=0,Right=0,Bottom=0}", defaultPadding.ToString());
        Assert.Equal(defaultPadding.ToString(), empty.ToString());
    }

    [Fact]
    public void Padding_EqualNonZeroSidesWithDifferentAllState_CompareHashAndFormatIdentically()
    {
        // A value built with All = 5 and one built as non-uniform and then edited to have 5 on every side
        // report different All values, but equality, hashing and formatting depend only on the four sides.
        Padding uniform = new(5);
        Padding edited = new(5, 0, 5, 5)
        {
            Top = 5
        };

        Assert.Equal(5, uniform.All);
        Assert.Equal(-1, edited.All);
        Assert.True(uniform.ShouldSerializeAll());
        Assert.False(edited.ShouldSerializeAll());

        Assert.True(uniform.Equals(edited));
        Assert.True(edited.Equals((object)uniform));
        Assert.True(uniform == edited);
        Assert.False(uniform != edited);
        Assert.Equal(uniform.GetHashCode(), edited.GetHashCode());
        Assert.Equal(uniform.ToString(), edited.ToString());

        // Arithmetic rebuilds the result from its sides, so a uniform result reports All again.
        Assert.Equal(5, (edited + Padding.Empty).All);
        Assert.Equal(5, Padding.Add(edited, default).All);
        Assert.Equal(5, (edited - Padding.Empty).All);
        Assert.Equal(5, Padding.Subtract(edited, default).All);
    }

    [Fact]
    public void Padding_TypeConverter_Get_ReturnsPaddingConverter()
    {
        Padding padding = new(1);
        Assert.IsType<PaddingConverter>(TypeDescriptor.GetConverter(padding));
    }
}
