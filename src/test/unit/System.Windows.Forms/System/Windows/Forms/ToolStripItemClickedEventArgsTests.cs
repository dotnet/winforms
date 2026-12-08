// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

public class ToolStripItemClickedEventArgsTests
{
    public static IEnumerable<TheoryDataRow<ToolStripItem>> Ctor_ToolStripItem_TestData()
    {
        yield return new(null);
        yield return new(new ToolStripButton());
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_ToolStripItem_TestData))]
    public void Ctor_ToolStripItem(ToolStripItem clickedItem)
    {
        ToolStripItemClickedEventArgs e = new(clickedItem);
        Assert.Equal(clickedItem, e.ClickedItem);
    }
}
