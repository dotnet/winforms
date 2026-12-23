// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

public class SplitContainer_SplitContainerTypedControlCollectionTests
{
    [WinFormsFact]
    public void SplitContainerTypedControlCollection_Ctor_Control()
    {
        using SplitContainer owner = new();
        SplitContainer.SplitContainerTypedControlCollection collection = new(owner, typeof(SplitterPanel), false);

        Assert.Empty(collection);
        Assert.False(collection.IsReadOnly);
        Assert.Same(owner, collection.Owner);
    }

    [WinFormsFact]
    public void SplitContainerTypedControlCollection_Ctor_NullOwner_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("owner", () => new SplitContainer.SplitContainerTypedControlCollection(null, typeof(SplitterPanel), false));
    }

    [WinFormsFact]
    public void Controls_RejectsChangesToOwnedPanels()
    {
        // The live collection cannot add, remove, clear or reorder the container's built-in panels.
        using SplitContainer container = new();
        using SplitterPanel additionalPanel = new(container);
        SplitterPanel panel1 = container.Panel1;
        SplitterPanel panel2 = container.Panel2;

        Assert.Throws<NotSupportedException>(() => container.Controls.Add(additionalPanel));
        Assert.Throws<NotSupportedException>(() => container.Controls.Remove(panel1));
        Assert.Throws<NotSupportedException>(() => container.Controls.Clear());
        Assert.Throws<NotSupportedException>(() => container.Controls.SetChildIndex(panel2, 0));

        Assert.Null(additionalPanel.Parent);
        Assert.Same(container, panel1.Parent);
        Assert.Same(container, panel2.Parent);
        Assert.Collection(container.Controls.Cast<Control>(), child => Assert.Same(panel1, child), child => Assert.Same(panel2, child));
        Assert.False(container.IsHandleCreated);
    }
}
