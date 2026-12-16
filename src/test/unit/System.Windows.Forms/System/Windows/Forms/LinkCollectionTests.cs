// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections;
using static System.Windows.Forms.LinkLabel;

namespace System.Windows.Forms.Tests;

public class LinkLabel_LinkCollectionTests : IDisposable
{
    private readonly LinkLabel _linkLabel;
    private readonly LinkCollection _linkCollection;
    private readonly Link _link;

    public LinkLabel_LinkCollectionTests()
    {
        _linkLabel = new();
        _linkCollection = new(_linkLabel);
        _link = new(_linkLabel) { Name = "TestLink" };
    }

    public void Dispose()
    {
        _linkLabel.Dispose();
    }

    [WinFormsFact]
    public void LinkCollection_Index()
    {
        _linkCollection.Add(_link);

        _linkCollection[0].Should().BeSameAs(_link);
    }

    [WinFormsFact]
    public void LinkCollection_Index_Update()
    {
        Link link2 = new(_linkLabel) { Name = "TestLink2" };
        _linkCollection.Add(_link);

        _linkCollection[0] = link2;

        _linkCollection[0].Should().BeSameAs(link2);
    }

    [WinFormsFact]
    public void LinkCollection_Index_ThrowException()
    {
        _linkCollection.Add(_link);

        Action act = () => ((IList)_linkCollection)[0] = "InvalidLink";

        act.Should().Throw<ArgumentException>();
    }

    [WinFormsTheory]
    [InlineData("TestLink", true, 0)]
    [InlineData("InvalidLink", false, -1)]
    [InlineData("", false, -1)]
    [InlineData(null, false, -1)]
    public void LinkCollection_LinkOfKey_IndexOfKey(string key, bool expectedContains, int expectedIndex)
    {
        _linkCollection.Add(_link);

        if (expectedContains)
        {
            _linkCollection[key].Should().BeSameAs(_link);
        }
        else
        {
            _linkCollection[key].Should().BeNull();
        }

        _linkCollection.ContainsKey(key).Should().Be(expectedContains);
        _linkCollection.IndexOfKey(key).Should().Be(expectedIndex);
    }

    [WinFormsTheory]
    [InlineData(0, 0, false)]
    [InlineData(0, 1, true)]
    [InlineData(1, 0, false)]
    [InlineData(2, 3, true)]
    public void LinkCollection_Add(int start, int length, bool expected)
    {
        Link link = _linkCollection.Add(start, length);

        link.Should().NotBeNull();
        link.Start.Should().Be(start);
        link.Length.Should().Be(length);
        _linkCollection.LinksAdded.Should().Be(expected);
        _linkCollection.Contains(link).Should().BeTrue();
    }

    [WinFormsFact]
    public void LinkCollection_IndexOfLink()
    {
        Link validLink = _linkCollection.Add(0, 1);

        _linkCollection.IndexOf(validLink).Should().Be(0);
        _linkCollection.IndexOf(_link).Should().Be(-1);
        _linkCollection.IndexOf(null).Should().Be(-1);
    }

    [WinFormsTheory]
    [InlineData(null, true)]
    [InlineData("InvalidKey", true)]
    [InlineData("TestLink", false)]
    public void LinkCollection_RemoveByKey(string key, bool expected)
    {
        _linkCollection.Add(_link);
        _linkCollection.RemoveByKey(key);

        _linkCollection.Contains(_link).Should().Be(expected);
    }

    [WinFormsTheory]
    [InlineData("Not a link", true)]
    [InlineData(null, true)]
    public void LinkCollection_IList_Remove_Value(object value, bool expected)
    {
        _linkCollection.Add(_link);
        ((IList)_linkCollection).Remove(value);

        _linkCollection.Contains(_link).Should().Be(expected);
    }

    // Adding a range that shares at least one character with an existing link is rejected.
    [WinFormsTheory]
    [InlineData(0, 3)]
    [InlineData(4, 5)]
    [InlineData(2, 3)]
    [InlineData(3, 1)]
    [InlineData(0, 10)]
    public void LinkCollection_Add_OverlappingRange_ThrowsInvalidOperationException(int start, int length)
    {
        _linkLabel.Text = "0123456789";
        _linkLabel.Links.Clear();
        _linkLabel.Links.Add(2, 3);

        Action act = () => _linkLabel.Links.Add(start, length);

        act.Should().Throw<InvalidOperationException>();
    }

    // Ranges that only touch an existing link, and empty ranges, do not overlap; links stay ordered by start.
    [WinFormsTheory]
    [InlineData(0, 2)]
    [InlineData(5, 2)]
    [InlineData(3, 0)]
    public void LinkCollection_Add_AdjacentOrEmptyRange_IsAccepted(int start, int length)
    {
        _linkLabel.Text = "0123456789";
        _linkLabel.Links.Clear();
        Link existing = _linkLabel.Links.Add(2, 3);

        Link added = _linkLabel.Links.Add(start, length);

        _linkLabel.Links.Count.Should().Be(2);
        _linkLabel.Links.Contains(added).Should().BeTrue();
        _linkLabel.Links.IndexOf(existing).Should().Be(start < 2 ? 1 : 0);
    }

    // A link with a negative length is rejected when added.
    [WinFormsFact]
    public void LinkCollection_Add_NegativeLength_ThrowsInvalidOperationException()
    {
        _linkLabel.Text = "0123456789";
        _linkLabel.Links.Clear();

        Action act = () => _linkLabel.Links.Add(1, -2);

        act.Should().Throw<InvalidOperationException>();
    }

    // The first added link replaces the default link that spans the whole text.
    [WinFormsFact]
    public void LinkCollection_Add_FirstLink_ReplacesDefaultLink()
    {
        _linkLabel.Text = "0123456789";
        _linkLabel.Links.Count.Should().Be(1);
        _linkLabel.Links[0].Length.Should().Be(10);
        _linkLabel.Links.LinksAdded.Should().BeFalse();

        Link link = _linkLabel.Links.Add(4, 2, "data");

        _linkLabel.Links.Count.Should().Be(1);
        _linkLabel.Links[0].Should().BeSameAs(link);
        _linkLabel.Links.LinksAdded.Should().BeTrue();
        link.LinkData.Should().Be("data");
        _linkLabel.LinkArea.Should().Be(new LinkArea(4, 2));
    }

    // Links are kept sorted by start position regardless of insertion order, and moving a link's start
    // re-sorts the collection.
    [WinFormsFact]
    public void LinkCollection_Links_AreOrderedByStart()
    {
        _linkLabel.Text = "0123456789";
        _linkLabel.Links.Clear();
        Link late = _linkLabel.Links.Add(6, 2);
        Link early = _linkLabel.Links.Add(0, 2);
        Link middle = _linkLabel.Links.Add(3, 2);

        _linkLabel.Links.Cast<Link>().Should().Equal(early, middle, late);

        early.Start = 9;
        early.Length = 1;

        _linkLabel.Links.Cast<Link>().Should().Equal(middle, late, early);
    }

    // Removing a link that belongs to a different label leaves this label's links unchanged and does not
    // give one of them keyboard focus.
    [WinFormsFact]
    public void LinkCollection_Remove_LinkOfOtherLabel_DoesNothing()
    {
        using LinkLabel otherLabel = new() { Text = "0123456789" };
        Link foreign = otherLabel.Links.Add(0, 2);
        using KeyboardLinkLabel label = new() { Text = "0123456789" };
        label.Links.Clear();
        Link own = label.Links.Add(0, 2);
        int clickCount = 0;
        label.LinkClicked += (sender, e) => clickCount++;

        label.Links.Remove(foreign);

        label.Links.Count.Should().Be(1);
        label.Links[0].Should().BeSameAs(own);
        otherLabel.Links.Contains(foreign).Should().BeTrue();

        label.PressEnter();

        clickCount.Should().Be(0);
    }

    // Removing owned links keeps the remaining links in order, and removing the last one leaves no
    // actionable range.
    [WinFormsFact]
    public void LinkCollection_Remove_OwnedLinks_UpdatesRanges()
    {
        _linkLabel.Text = "0123456789";
        _linkLabel.Links.Clear();
        Link first = _linkLabel.Links.Add(0, 2);
        Link middle = _linkLabel.Links.Add(3, 2);
        Link last = _linkLabel.Links.Add(6, 2);

        _linkLabel.Links.Remove(middle);

        _linkLabel.Links.Cast<Link>().Should().Equal(first, last);
        _linkLabel.TabStop.Should().BeTrue();

        _linkLabel.Links.RemoveAt(0);

        _linkLabel.Links.Cast<Link>().Should().Equal(last);
        _linkLabel.LinkArea.Should().Be(new LinkArea(6, 2));

        _linkLabel.Links.Remove(last);

        _linkLabel.Links.Count.Should().Be(0);
        _linkLabel.LinkArea.Should().Be(new LinkArea(0, 0));
        _linkLabel.TabStop.Should().BeFalse();
    }

    /// <summary>
    ///  Exposes keyboard handling of <see cref="LinkLabel"/> so tests can activate the focused link.
    /// </summary>
    private class KeyboardLinkLabel : LinkLabel
    {
        public void PressEnter() => OnKeyDown(new KeyEventArgs(Keys.Enter));
    }
}
