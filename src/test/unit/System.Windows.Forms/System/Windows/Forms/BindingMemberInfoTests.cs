// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class BindingMemberInfoTests
{
    [Fact]
    public void Ctor_Default()
    {
        BindingMemberInfo info = default;
        Assert.Empty(info.BindingPath);
        Assert.Empty(info.BindingField);
        Assert.Empty(info.BindingMember);
    }

    [Theory]
    [InlineData(null, "", "", "")]
    [InlineData("", "", "", "")]
    [InlineData("Some", "", "Some", "Some")]
    [InlineData("Some.More.Other", "Some.More", "Other", "Some.More.Other")]
    [InlineData("Some.Other", "Some", "Other", "Some.Other")]
    [InlineData("Some.", "Some", "", "Some.")]
    [InlineData(".Other", "", "Other", "Other")]
    [InlineData(".", "", "", "")]
    public void Ctor_String(string dataMember, string expectedPath, string expectedField, string expectedMember)
    {
        BindingMemberInfo info = new(dataMember);
        Assert.Equal(expectedPath, info.BindingPath);
        Assert.Equal(expectedField, info.BindingField);
        Assert.Equal(expectedMember, info.BindingMember);
    }

    public static IEnumerable<TheoryDataRow<BindingMemberInfo, object, bool>> Equals_TestData()
    {
        yield return new(new BindingMemberInfo("Some.Other"), new BindingMemberInfo("Some.Other"), true);
        yield return new(new BindingMemberInfo("Some.Other"), new BindingMemberInfo("some.other"), true);
        yield return new(new BindingMemberInfo("Some.Other"), new BindingMemberInfo("Some2.Other"), false);
        yield return new(new BindingMemberInfo("Some.Other"), new BindingMemberInfo("Some.Other2"), false);
        yield return new(new BindingMemberInfo("Some.Other"), new BindingMemberInfo("Some"), false);
        yield return new(new BindingMemberInfo("Some.Other"), default(BindingMemberInfo), false);

        yield return new(new BindingMemberInfo("Some"), new BindingMemberInfo("Some"), true);
        yield return new(new BindingMemberInfo("Some"), new BindingMemberInfo("Some2"), false);
        yield return new(new BindingMemberInfo("Some"), new BindingMemberInfo("Some.Other"), false);
        yield return new(new BindingMemberInfo("Some.Other"), default(BindingMemberInfo), false);

        yield return new(default, default(BindingMemberInfo), true);
        yield return new(default, new BindingMemberInfo(""), true);
        yield return new(default, new BindingMemberInfo("Some.Other"), false);

        // Equality compares the normalized BindingMember, so an empty path segment is ignored.
        yield return new(new BindingMemberInfo(".Other"), new BindingMemberInfo("Other"), true);
        yield return new(new BindingMemberInfo("."), default(BindingMemberInfo), true);
        yield return new(new BindingMemberInfo("Some."), new BindingMemberInfo("Some"), false);

        yield return new(new BindingMemberInfo("Some.Other"), new object(), false);
        yield return new(new BindingMemberInfo("Some.Other"), null, false);
    }

    [Theory]
    [MemberData(nameof(Equals_TestData))]
    public void Equals_Invoke_ReturnsExpected(BindingMemberInfo info, object other, bool expected)
    {
        if (other is BindingMemberInfo otherInfo)
        {
            Assert.Equal(expected, info == otherInfo);
            Assert.Equal(!expected, info != otherInfo);
        }

        Assert.Equal(expected, info.Equals(other));
    }

    public static IEnumerable<TheoryDataRow<BindingMemberInfo>> GetHashCode_TestData()
    {
        yield return new(default);
        yield return new(new BindingMemberInfo("Some"));
        yield return new(new BindingMemberInfo("Some.Other"));
    }

    [Theory]
    [MemberData(nameof(GetHashCode_TestData))]
    public void GetHashCode_Invoke_ReturnsExpected(BindingMemberInfo info)
    {
        Assert.Equal(info.GetHashCode(), info.GetHashCode());
    }

    public static IEnumerable<TheoryDataRow<BindingMemberInfo, BindingMemberInfo>> GetHashCode_EqualValues_TestData()
    {
        yield return new(new BindingMemberInfo("Some.Other"), new BindingMemberInfo("Some.Other"));
        yield return new(new BindingMemberInfo("Some.Other"), new BindingMemberInfo("SOME.OTHER"));
        yield return new(new BindingMemberInfo("Some"), new BindingMemberInfo("some"));
        yield return new(new BindingMemberInfo(".Other"), new BindingMemberInfo("Other"));
        yield return new(default, new BindingMemberInfo(""));
        yield return new(default, new BindingMemberInfo(null));
        yield return new(default, new BindingMemberInfo("."));
    }

    [Theory]
    [MemberData(nameof(GetHashCode_EqualValues_TestData))]
    public void GetHashCode_EqualValues_ReturnsSameHashCode(BindingMemberInfo info, BindingMemberInfo other)
    {
        // Values that compare equal (case-insensitively, after normalization) must hash identically
        // so they behave as the same key in hash-based collections.
        Assert.True(info.Equals(other));
        Assert.Equal(info.GetHashCode(), other.GetHashCode());

        HashSet<BindingMemberInfo> set = [info];
        Assert.Contains(other, set);
    }
}
