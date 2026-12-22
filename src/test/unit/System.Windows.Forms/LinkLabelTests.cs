// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;

namespace System.Windows.Forms.Tests;

public class LinkLabelTests : IDisposable
{
    private readonly LinkLabel _linkLabel = new();

    public void Dispose() => _linkLabel.Dispose();

    [WinFormsFact]
    public void LinkLabel_Constructor()
    {
        _linkLabel.Should().NotBeNull();
        _linkLabel.LinkArea.IsEmpty.Should().BeTrue();
        _linkLabel.LinkArea.Start.Should().Be(0);
        _linkLabel.LinkArea.Length.Should().Be(0);
    }

    [WinFormsFact]
    public void LinkLabel_FlatStyle_Get_ReturnsExpected()
    {
        _linkLabel.FlatStyle.Should().Be(FlatStyle.Standard);
    }

    [WinFormsTheory]
    [InlineData(FlatStyle.Flat)]
    [InlineData(FlatStyle.Popup)]
    [InlineData(FlatStyle.System)]
    public void LinkLabel_FlatStyle_Set_ReturnsExpected(FlatStyle flatStyle)
    {
        _linkLabel.FlatStyle = flatStyle;

        _linkLabel.FlatStyle.Should().Be(flatStyle);
    }

    [WinFormsFact]
    public void LinkLabel_LinkArea_Get_ReturnsExpected()
    {
        _linkLabel.LinkArea.Should().Be(new LinkArea(0, 0));
    }

    [WinFormsFact]
    public void LinkLabel_LinkArea_Set_ReturnsExpected()
    {
        LinkArea linkArea1 = new LinkArea(1, 2);
        LinkArea linkArea2 = new LinkArea(3, 4);

        _linkLabel.LinkArea = linkArea1;
        _linkLabel.LinkArea.Should().Be(linkArea1);

        _linkLabel.LinkArea = linkArea2;
        _linkLabel.LinkArea.Should().Be(linkArea2);
    }

    [WinFormsTheory]
    [InlineData(-1, 2)]  // Test with negative Start
    [InlineData(1, -2)]  // Test with negative Length
    public void LinkLabel_LinkArea_Set_InvalidValues_ThrowsArgumentOutOfRangeException(int start, int length)
    {
        Action act = () => _linkLabel.LinkArea = new LinkArea(start, length);
        act.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*LinkArea*");
    }

    [WinFormsFact]
    public void LinkLabel_LinkArea_Set_UpdatesSelectability()
    {
        _linkLabel.Text = "Text";
        _linkLabel.LinkArea = new LinkArea(1, 2);
        _linkLabel.TabStop.Should().BeTrue();

        _linkLabel.LinkArea = new LinkArea(0, 0);
        _linkLabel.TabStop.Should().BeFalse();
    }

    [WinFormsFact]
    public void LinkLabel_LinkBehavior_Get_ReturnsExpected()
    {
        _linkLabel.LinkBehavior.Should().Be(LinkBehavior.SystemDefault);
    }

    [WinFormsTheory]
    [InlineData(LinkBehavior.AlwaysUnderline)]
    [InlineData(LinkBehavior.HoverUnderline)]
    [InlineData(LinkBehavior.NeverUnderline)]
    public void LinkLabel_LinkBehavior_Set_ReturnsExpected(LinkBehavior linkBehavior)
    {
        _linkLabel.LinkBehavior = linkBehavior;
        _linkLabel.LinkBehavior.Should().Be(linkBehavior);
    }

    [WinFormsFact]
    public void LinkLabel_LinkVisited_Get_ReturnsExpected()
    {
        _linkLabel.LinkVisited.Should().BeFalse();
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void LinkLabel_LinkVisited_Set_ReturnsExpected(bool expectedVisited)
    {
        _linkLabel.LinkVisited = expectedVisited;
        _linkLabel.LinkVisited.Should().Be(expectedVisited);
    }

    [WinFormsFact]
    public void LinkLabel_LinkVisited_Set_AddsLinkIfNoneExists()
    {
        _linkLabel.LinkVisited = true;
        _linkLabel.Links.Count.Should().Be(1);
        _linkLabel.Links[0].Visited.Should().BeTrue();
    }

    [WinFormsFact]
    public void LinkLabel_LinkVisited_Set_UpdatesExistingLink()
    {
        _linkLabel.Links.Add(new LinkLabel.Link(_linkLabel) { Visited = false });
        _linkLabel.LinkVisited = true;
        _linkLabel.Links[0].Visited.Should().BeTrue();

        _linkLabel.LinkVisited = false;
        _linkLabel.Links[0].Visited.Should().BeFalse();
    }

    [WinFormsFact]
    public void LinkLabel_TabStop_Get_ReturnsExpected()
    {
        _linkLabel.TabStop.Should().BeFalse();
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void LinkLabel_TabStop_Set_ReturnsExpected(bool expectedTabStop)
    {
        _linkLabel.TabStop = expectedTabStop;
        _linkLabel.TabStop.Should().Be(expectedTabStop);
    }

    [WinFormsFact]
    public void LinkLabel_TabStop_Set_RaisesTabStopChangedEvent()
    {
        bool eventRaised = false;
        _linkLabel.TabStopChanged += (sender, e) => eventRaised = true;

        _linkLabel.TabStop = true;
        eventRaised.Should().BeTrue();

        eventRaised = false;
        _linkLabel.TabStop = false;
        eventRaised.Should().BeTrue();
    }

    [WinFormsFact]
    public void LinkLabel_Padding_Get_ReturnsExpected()
    {
        _linkLabel.Padding.Should().Be(new Padding(0));
    }

    [WinFormsFact]
    public void LinkLabel_Padding_Set_ReturnsExpected()
    {
        Padding padding1 = new(1, 2, 3, 4);
        Padding padding2 = new(5);

        _linkLabel.Padding = padding1;
        _linkLabel.Padding.Should().Be(padding1);

        _linkLabel.Padding = padding2;
        _linkLabel.Padding.Should().Be(padding2);
    }

    [WinFormsFact]
    public void LinkLabel_VisitedLinkColor_Get_ReturnsExpected()
    {
        _linkLabel.VisitedLinkColor.Should().Be(LinkUtilities.GetVisitedLinkColor());
    }

    [WinFormsFact]
    public void LinkLabel_VisitedLinkColor_Set_ReturnsExpected()
    {
        _linkLabel.VisitedLinkColor = Color.Red;
        _linkLabel.VisitedLinkColor.Should().Be(Color.Red);

        _linkLabel.VisitedLinkColor = Color.Blue;
        _linkLabel.VisitedLinkColor.Should().Be(Color.Blue);
    }

    [WinFormsFact]
    public void LinkLabel_VisitedLinkColor_Set_UpdatesLink()
    {
        _linkLabel.Links.Add(new LinkLabel.Link(_linkLabel) { Visited = true });
        _linkLabel.VisitedLinkColor = Color.Red;
        _linkLabel.VisitedLinkColor.Should().Be(Color.Red);
    }

    [WinFormsFact]
    public void LinkLabel_LinkClicked_RaisesEvent()
    {
        using TestLinkLabel label = new();
        bool eventRaised = false;
        label.LinkClicked += (sender, e) => eventRaised = true;

        var link = new LinkLabel.Link(label);
        label.Links.Add(link);
        label.OnLinkClicked(new LinkLabelLinkClickedEventArgs(link));

        eventRaised.Should().BeTrue();
    }

    [WinFormsFact]
    public void LinkLabel_UseCompatibleTextRendering_Get_ReturnsExpected()
    {
        _linkLabel.UseCompatibleTextRendering.Should().BeTrue();
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void LinkLabel_UseCompatibleTextRendering_Set_ReturnsExpected(bool expectedValue)
    {
        _linkLabel.UseCompatibleTextRendering = expectedValue;
        _linkLabel.UseCompatibleTextRendering.Should().Be(expectedValue);
    }

    [WinFormsFact]
    public void LinkLabel_UseCompatibleTextRendering_Set_TriggersLayout()
    {
        bool layoutCalled = false;
        _linkLabel.Layout += (sender, e) => layoutCalled = true;

        _linkLabel.UseCompatibleTextRendering = true;
        _linkLabel.PerformLayout();
        layoutCalled.Should().BeTrue();

        layoutCalled = false;
        _linkLabel.UseCompatibleTextRendering = false;
        _linkLabel.PerformLayout();
        layoutCalled.Should().BeTrue();
    }

    // A link area whose length is -1 extends to the end of the text, counted in text elements so that a
    // surrogate pair is one character, and it follows later text changes.
    [WinFormsFact]
    public void LinkLabel_LinkArea_NegativeOneLength_SpansToEndOfText()
    {
        _linkLabel.Text = "a\U0001F600bc";
        _linkLabel.LinkArea = new LinkArea(1, -1);

        _linkLabel.LinkArea.Should().Be(new LinkArea(1, 3));
        _linkLabel.Links.Count.Should().Be(1);
        _linkLabel.Links[0].Length.Should().Be(3);
        _linkLabel.TabStop.Should().BeTrue();

        _linkLabel.Text = "abcdef";

        _linkLabel.Links[0].Length.Should().Be(5);
    }

    // Setting LinkArea replaces every existing link with a single link, and an empty area removes all links.
    [WinFormsFact]
    public void LinkLabel_LinkArea_Set_ReplacesAllLinks()
    {
        _linkLabel.Text = "One two three";
        _linkLabel.Links.Clear();
        _linkLabel.Links.Add(0, 3);
        _linkLabel.Links.Add(4, 3);
        _linkLabel.Links.Add(8, 5);

        _linkLabel.LinkArea = new LinkArea(4, 3);

        _linkLabel.Links.Count.Should().Be(1);
        _linkLabel.Links[0].Start.Should().Be(4);
        _linkLabel.Links[0].Length.Should().Be(3);

        _linkLabel.LinkArea = new LinkArea(0, 0);

        _linkLabel.Links.Count.Should().Be(0);
        _linkLabel.TabStop.Should().BeFalse();
    }

    // A link that lies outside the text is not actionable, so replacing the default whole-text link with it
    // makes the label unable to take focus.
    [WinFormsTheory]
    [InlineData(4, 2)]
    [InlineData(10, 1)]
    [InlineData(0, 0)]
    public void LinkLabel_Links_RangeOutsideText_IsNotSelectable(int start, int length)
    {
        _linkLabel.Text = "abc";
        _linkLabel.TabStop.Should().BeTrue();
        _linkLabel.CanSelect.Should().BeTrue();

        _linkLabel.Links.Add(start, length);

        _linkLabel.Links.Count.Should().Be(1);
        _linkLabel.TabStop.Should().BeFalse();
        _linkLabel.CanSelect.Should().BeFalse();
    }

    // LinkBehavior only accepts defined values.
    [WinFormsTheory]
    [InlineData((LinkBehavior)(-1))]
    [InlineData((LinkBehavior)4)]
    public void LinkLabel_LinkBehavior_SetInvalid_ThrowsInvalidEnumArgumentException(LinkBehavior value)
    {
        Action act = () => _linkLabel.LinkBehavior = value;

        act.Should().Throw<InvalidEnumArgumentException>().WithParameterName("value");
        _linkLabel.LinkBehavior.Should().Be(LinkBehavior.SystemDefault);
    }

    // Tab moves the focused link forward through the links, Shift+Tab moves back, and Enter activates
    // the focused link with its LinkData and the left mouse button.
    [WinFormsFact]
    public void LinkLabel_Keyboard_TabAndEnter_ActivateFocusedLink()
    {
        using TestLinkLabel label = CreateThreeLinkLabel();
        List<(object? Sender, LinkLabelLinkClickedEventArgs Args)> clicks = [];
        label.LinkClicked += (sender, e) => clicks.Add((sender, e));

        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clicks.Should().ContainSingle();
        clicks[0].Sender.Should().BeSameAs(label);
        clicks[0].Args.Link.Should().BeSameAs(label.Links[0]);
        clicks[0].Args.Link!.LinkData.Should().Be("first");
        clicks[0].Args.Button.Should().Be(MouseButtons.Left);

        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clicks.Should().HaveCount(2);
        clicks[1].Args.Link!.LinkData.Should().Be("third");

        label.ProcessDialogKey(Keys.Shift | Keys.Tab).Should().BeTrue();
        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clicks.Should().HaveCount(3);
        clicks[2].Args.Link!.LinkData.Should().Be("second");
    }

    // Tabbing past the last link leaves the label without a focused link so that focus can move to the
    // next control, after which Enter activates nothing.
    [WinFormsFact]
    public void LinkLabel_Keyboard_TabPastLastLink_ClearsFocusedLink()
    {
        using TestLinkLabel label = CreateThreeLinkLabel();
        int clickCount = 0;
        label.LinkClicked += (sender, e) => clickCount++;

        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.ProcessDialogKey(Keys.Tab).Should().BeFalse();

        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clickCount.Should().Be(0);
    }

    // Arrow keys move between links: Right and Down go forward, Left and Up go back.
    [WinFormsTheory]
    [InlineData(Keys.Right, "third")]
    [InlineData(Keys.Down, "third")]
    [InlineData(Keys.Left, "first")]
    [InlineData(Keys.Up, "first")]
    public void LinkLabel_Keyboard_ArrowKeys_MoveFocusedLink(Keys key, string expectedLinkData)
    {
        using TestLinkLabel label = CreateThreeLinkLabel();
        object? clickedData = null;
        label.LinkClicked += (sender, e) => clickedData = e.Link!.LinkData;

        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();

        label.ProcessDialogKey(key).Should().BeTrue();
        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clickedData.Should().Be(expectedLinkData);
    }

    // Tab only moves between links while TabStop is set, and Alt+arrow is left to the base control,
    // while plain arrow keys still move between links.
    [WinFormsFact]
    public void LinkLabel_Keyboard_TabWithoutTabStopAndAltArrow_AreNotHandled()
    {
        using TestLinkLabel label = CreateThreeLinkLabel();
        label.TabStop = false;
        object? clickedData = null;
        label.LinkClicked += (sender, e) => clickedData = e.Link!.LinkData;

        label.ProcessDialogKey(Keys.Tab).Should().BeFalse();
        label.ProcessDialogKey(Keys.Alt | Keys.Right).Should().BeFalse();
        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clickedData.Should().BeNull();

        label.ProcessDialogKey(Keys.Right).Should().BeTrue();
        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clickedData.Should().Be("first");
    }

    // Keyboard navigation skips disabled links, and a focused link that becomes disabled cannot be
    // activated with Enter.
    [WinFormsFact]
    public void LinkLabel_Keyboard_DisabledLinks_AreSkippedAndNotActivated()
    {
        using TestLinkLabel label = CreateThreeLinkLabel();
        label.Links[1].Enabled = false;
        List<object?> clickedData = [];
        label.LinkClicked += (sender, e) => clickedData.Add(e.Link!.LinkData);

        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clickedData.Should().Equal("third");

        label.Links[2].Enabled = false;
        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clickedData.Should().Equal("third");
    }

    // Only Enter activates a focused link; Space does not, and Enter without a focused link does nothing.
    [WinFormsFact]
    public void LinkLabel_Keyboard_SpaceOrNoFocusedLink_DoesNotActivate()
    {
        using TestLinkLabel label = CreateThreeLinkLabel();
        int clickCount = 0;
        label.LinkClicked += (sender, e) => clickCount++;

        label.OnKeyDown(new KeyEventArgs(Keys.Enter));
        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.OnKeyDown(new KeyEventArgs(Keys.Space));

        clickCount.Should().Be(0);
    }

    // PerformClick activates the focused link, or the first enabled link when none has focus.
    [WinFormsFact]
    public void LinkLabel_PerformClick_ActivatesFocusedOrFirstEnabledLink()
    {
        using TestLinkLabel label = CreateThreeLinkLabel();
        label.Links[0].Enabled = false;
        List<LinkLabelLinkClickedEventArgs> clicks = [];
        label.LinkClicked += (sender, e) => clicks.Add(e);

        ((IButtonControl)label).PerformClick();

        clicks.Should().ContainSingle();
        clicks[0].Link!.LinkData.Should().Be("second");
        clicks[0].Button.Should().Be(MouseButtons.Left);

        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        ((IButtonControl)label).PerformClick();

        clicks.Should().HaveCount(2);
        clicks[1].Link!.LinkData.Should().Be("third");
    }

    // Activating a link does not mark it visited by itself; the LinkClicked handler decides that.
    [WinFormsFact]
    public void LinkLabel_LinkClicked_DoesNotMarkLinkVisitedAutomatically()
    {
        using TestLinkLabel label = CreateThreeLinkLabel();
        bool markVisited = false;
        int clickCount = 0;
        label.LinkClicked += (sender, e) =>
        {
            clickCount++;
            if (markVisited)
            {
                e.Link!.Visited = true;
            }
        };

        label.ProcessDialogKey(Keys.Tab).Should().BeTrue();
        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clickCount.Should().Be(1);
        label.Links[0].Visited.Should().BeFalse();
        label.LinkVisited.Should().BeFalse();

        markVisited = true;
        label.OnKeyDown(new KeyEventArgs(Keys.Enter));

        clickCount.Should().Be(2);
        label.Links[0].Visited.Should().BeTrue();
        label.LinkVisited.Should().BeTrue();
        label.Links[1].Visited.Should().BeFalse();
    }

    // PointInLink returns the link under a point inside its laid-out text, including a disabled link,
    // and null between links or below the text. Points come from the measured link regions so the
    // assertions do not depend on font metrics.
    [WinFormsFact]
    public void LinkLabel_PointInLink_ReturnsLinkUnderPoint()
    {
        using TestLinkLabel label = CreateTwoLinkLabelWithHandle();
        LinkLabel.Link first = label.Links[0];
        LinkLabel.Link second = label.Links[1];
        RectangleF firstBounds = GetLinkBounds(label, first);
        RectangleF secondBounds = GetLinkBounds(label, second);

        label.PointInLink(Center(firstBounds)).Should().BeSameAs(first);
        label.PointInLink(Center(secondBounds)).Should().BeSameAs(second);
        label.PointInLink(Gap(firstBounds, secondBounds)).Should().BeNull();
        Point belowText = Center(firstBounds) with { Y = (int)(firstBounds.Bottom + firstBounds.Height) };
        label.PointInLink(belowText).Should().BeNull();

        second.Enabled = false;

        label.PointInLink(Center(secondBounds)).Should().BeSameAs(second);
    }

    // A single click on a link raises LinkClicked once with that link, its LinkData and the mouse
    // button that was used.
    [WinFormsTheory]
    [InlineData(MouseButtons.Left)]
    [InlineData(MouseButtons.Right)]
    [InlineData(MouseButtons.Middle)]
    public void LinkLabel_MouseClick_OnLink_RaisesLinkClickedWithButton(MouseButtons button)
    {
        using TestLinkLabel label = CreateTwoLinkLabelWithHandle();
        LinkLabel.Link second = label.Links[1];
        Point point = Center(GetLinkBounds(label, second));
        List<LinkLabelLinkClickedEventArgs> clicks = [];
        label.LinkClicked += (sender, e) => clicks.Add(e);

        label.ClickLink(point, button);

        clicks.Should().ContainSingle();
        clicks[0].Link.Should().BeSameAs(second);
        clicks[0].Link!.LinkData.Should().Be("third");
        clicks[0].Button.Should().Be(button);
        second.Visited.Should().BeFalse();
    }

    // A disabled link shows no hand cursor and does not raise LinkClicked when clicked.
    [WinFormsFact]
    public void LinkLabel_MouseClick_OnDisabledLink_DoesNotRaiseLinkClicked()
    {
        using TestLinkLabel label = CreateTwoLinkLabelWithHandle();
        LinkLabel.Link first = label.Links[0];
        Point point = Center(GetLinkBounds(label, first));
        first.Enabled = false;
        int clickCount = 0;
        label.LinkClicked += (sender, e) => clickCount++;

        label.MoveMouse(point);

        label.HoverCursor.Should().BeNull();

        label.ClickLink(point, MouseButtons.Left);

        clickCount.Should().Be(0);
    }

    // A double click raises LinkClicked once for its first click; the second press and its release do not
    // activate the link again, and the next single click does.
    [WinFormsFact]
    public void LinkLabel_MouseDoubleClick_OnLink_ActivatesOnlyOnce()
    {
        using TestLinkLabel label = CreateTwoLinkLabelWithHandle();
        Point point = Center(GetLinkBounds(label, label.Links[0]));
        int clickCount = 0;
        label.LinkClicked += (sender, e) => clickCount++;

        // Windows reports a double click as down, up, double-click down, then an up with a single click count.
        label.ClickLink(point, MouseButtons.Left);
        label.PressMouse(point, MouseButtons.Left, clicks: 2);
        label.ReleaseMouse(point, MouseButtons.Left);

        clickCount.Should().Be(1);

        label.ClickLink(point, MouseButtons.Left);

        clickCount.Should().Be(2);
    }

    // Pressing on one link and releasing over another link or over plain text activates nothing.
    [WinFormsFact]
    public void LinkLabel_MouseClick_ReleasedAwayFromPressedLink_DoesNotRaiseLinkClicked()
    {
        using TestLinkLabel label = CreateTwoLinkLabelWithHandle();
        RectangleF firstBounds = GetLinkBounds(label, label.Links[0]);
        RectangleF secondBounds = GetLinkBounds(label, label.Links[1]);
        Point first = Center(firstBounds);
        int clickCount = 0;
        label.LinkClicked += (sender, e) => clickCount++;

        label.MoveMouse(first);
        label.PressMouse(first, MouseButtons.Left);
        label.ReleaseMouse(Center(secondBounds), MouseButtons.Left);

        label.MoveMouse(first);
        label.PressMouse(first, MouseButtons.Left);
        label.ReleaseMouse(Gap(firstBounds, secondBounds), MouseButtons.Left);

        clickCount.Should().Be(0);
    }

    // Hovering an enabled link shows the hand cursor; moving off the link, leaving the label, or
    // disabling the link or the label restores the normal cursor.
    [WinFormsFact]
    public void LinkLabel_MouseHover_EnabledLink_ShowsHandCursorUntilHoverEnds()
    {
        using TestLinkLabel label = CreateTwoLinkLabelWithHandle();
        LinkLabel.Link first = label.Links[0];
        RectangleF firstBounds = GetLinkBounds(label, first);
        RectangleF secondBounds = GetLinkBounds(label, label.Links[1]);
        Point point = Center(firstBounds);

        label.MoveMouse(point);
        label.HoverCursor.Should().BeSameAs(Cursors.Hand);

        label.MoveMouse(Gap(firstBounds, secondBounds));
        label.HoverCursor.Should().BeNull();

        label.MoveMouse(point);
        label.HoverCursor.Should().BeSameAs(Cursors.Hand);

        label.LeaveMouse();
        label.HoverCursor.Should().BeNull();

        label.MoveMouse(point);
        label.HoverCursor.Should().BeSameAs(Cursors.Hand);

        first.Enabled = false;
        label.HoverCursor.Should().BeNull();

        first.Enabled = true;
        label.MoveMouse(Gap(firstBounds, secondBounds));
        label.MoveMouse(point);
        label.HoverCursor.Should().BeSameAs(Cursors.Hand);

        label.Enabled = false;
        label.HoverCursor.Should().BeNull();

        label.MoveMouse(Gap(firstBounds, secondBounds));
        label.MoveMouse(point);
        label.HoverCursor.Should().BeNull();
    }

    private static TestLinkLabel CreateThreeLinkLabel()
    {
        TestLinkLabel label = new() { Text = "One two three" };
        label.Links.Clear();
        label.Links.Add(0, 3, "first");
        label.Links.Add(4, 3, "second");
        label.Links.Add(8, 5, "third");

        return label;
    }

    private static TestLinkLabel CreateTwoLinkLabelWithHandle()
    {
        TestLinkLabel label = new()
        {
            UseCompatibleTextRendering = true,
            Text = "One two three"
        };

        // Leave room around the text so it lays out on a single line at any font size.
        label.Size = new Size(label.PreferredWidth * 2, label.PreferredHeight * 2);
        label.Links.Clear();
        label.Links.Add(0, 3, "first");
        label.Links.Add(8, 5, "third");
        label.CreateControl();

        return label;
    }

    private static RectangleF GetLinkBounds(TestLinkLabel label, LinkLabel.Link link)
    {
        // Hit testing lays out the text and assigns each link its measured region.
        label.PointInLink(Point.Empty);
        link.VisualRegion.Should().NotBeNull();

        using Graphics graphics = label.CreateGraphics();
        RectangleF bounds = link.VisualRegion!.GetBounds(graphics);
        bounds.IsEmpty.Should().BeFalse();

        return bounds;
    }

    private static Point Center(RectangleF bounds)
        => new((int)(bounds.X + bounds.Width / 2), (int)(bounds.Y + bounds.Height / 2));

    private static Point Gap(RectangleF left, RectangleF right)
        => new((int)((left.Right + right.Left) / 2), (int)(left.Y + left.Height / 2));

    /// <summary>
    ///  Exposes the protected link activation, hit-testing and input members of <see cref="LinkLabel"/>.
    /// </summary>
    private class TestLinkLabel : LinkLabel
    {
        public Cursor? HoverCursor => OverrideCursor;

        public new void OnLinkClicked(LinkLabelLinkClickedEventArgs e) => base.OnLinkClicked(e);

        public new bool ProcessDialogKey(Keys keyData) => base.ProcessDialogKey(keyData);

        public new void OnKeyDown(KeyEventArgs e) => base.OnKeyDown(e);

        public Link? PointInLink(Point point) => PointInLink(point.X, point.Y);

        public void MoveMouse(Point point)
            => OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, point.X, point.Y, 0));

        public void PressMouse(Point point, MouseButtons button, int clicks = 1)
            => OnMouseDown(new MouseEventArgs(button, clicks, point.X, point.Y, 0));

        public void ReleaseMouse(Point point, MouseButtons button, int clicks = 1)
            => OnMouseUp(new MouseEventArgs(button, clicks, point.X, point.Y, 0));

        public void LeaveMouse() => OnMouseLeave(EventArgs.Empty);

        public void ClickLink(Point point, MouseButtons button)
        {
            MoveMouse(point);
            PressMouse(point, button);
            ReleaseMouse(point, button);
        }
    }
}
