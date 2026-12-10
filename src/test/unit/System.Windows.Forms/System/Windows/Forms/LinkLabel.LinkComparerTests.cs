// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

public class LinkLabel_LinkComparerTests
{
    public static IEnumerable<TheoryDataRow<object, object, int>> LinkCompare_Return_IsExpected_TestData()
    {
        yield return new(null, null, 0);
        yield return new(null, new LinkLabel.Link(0, 1), -1);
        yield return new(new LinkLabel.Link(0, 1), null, 1);
        yield return new(new LinkLabel.Link(0, 1), new LinkLabel.Link(0, 1), 0);
        yield return new(new LinkLabel.Link(1, 5), new LinkLabel.Link(2, 5), -1);
    }

    [WinFormsTheory]
    [MemberData(nameof(LinkCompare_Return_IsExpected_TestData))]
    public void LinkCompare_Return_IsExpected(object link1, object link2, int expectedValue)
    {
        using LinkLabel linkLabel = new();
        var comparer = linkLabel.TestAccessor.Dynamic.s_linkComparer;
        var compareMethod = comparer.GetType().GetMethod("Compare");
        Assert.Equal(expectedValue, compareMethod.Invoke(comparer, (object[])[link1, link2]));
    }
}
