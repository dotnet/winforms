// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class ToolStripSplitButtonTests : IDisposable
{
    private readonly ToolStripSplitButton _toolStripSplitButton;

    public ToolStripSplitButtonTests()
    {
        _toolStripSplitButton = new();
    }

    public void Dispose() => _toolStripSplitButton.Dispose();

    public static TheoryData<ToolStripItem?> ToolStripItem_Set_TestData() =>
     [
        (ToolStripItem?)null,
        new SubToolStripItem()
     ];

    [WinFormsTheory]
    [MemberData(nameof(ToolStripItem_Set_TestData))]
    public void ToolStripSplitButton_DefaultItem_Set_GetReturnsExpected(ToolStripItem? value)
    {
        _toolStripSplitButton.DefaultItem = value;
        _toolStripSplitButton.DefaultItem.Should().Be(value);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_DefaultItem_SetWithHandler_CallsOnDefaultItemChanged()
    {
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            sender.Should().Be(_toolStripSplitButton);
            e.Should().Be(EventArgs.Empty);
            callCount++;
        };
        _toolStripSplitButton.DefaultItemChanged += handler;

        // Set non-null.
        using SubToolStripItem item1 = new();
        _toolStripSplitButton.DefaultItem = item1;
        _toolStripSplitButton.DefaultItem.Should().Be(item1);
        callCount.Should().Be(1);

        // Set same.
        _toolStripSplitButton.DefaultItem = item1;
        _toolStripSplitButton.DefaultItem.Should().Be(item1);
        callCount.Should().Be(1);

        // Set different.
        using SubToolStripItem item2 = new();
        _toolStripSplitButton.DefaultItem = item2;
        _toolStripSplitButton.DefaultItem.Should().Be(item2);
        callCount.Should().Be(2);

        // Set null.
        _toolStripSplitButton.DefaultItem = null;
        _toolStripSplitButton.DefaultItem.Should().BeNull();
        callCount.Should().Be(3);

        // Remove handler.
        _toolStripSplitButton.DefaultItemChanged -= handler;
        _toolStripSplitButton.DefaultItem = item1;
        _toolStripSplitButton.DefaultItem.Should().Be(item1);
        callCount.Should().Be(3);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_Ctor_Default()
    {
        using ToolStripSplitButton toolStripSplitButton = new();

        _toolStripSplitButton.Text.Should().BeEmpty();
        _toolStripSplitButton.Image.Should().BeNull();
        toolStripSplitButton.DropDownButtonWidth.Should().Be(toolStripSplitButton.TestAccessor.Dynamic.DefaultDropDownButtonWidth);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_Ctor_String()
    {
        using ToolStripSplitButton toolStripSplitButton = new("Test");

        toolStripSplitButton.Text.Should().Be("Test");
        _toolStripSplitButton.Image.Should().BeNull();
        toolStripSplitButton.DropDownButtonWidth.Should().Be(toolStripSplitButton.TestAccessor.Dynamic.DefaultDropDownButtonWidth);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_Ctor_Image()
    {
        using Bitmap image = new(10, 10);
        using ToolStripSplitButton toolStripSplitButton = new(image);

        toolStripSplitButton.Text.Should().BeNull();
        toolStripSplitButton.Image.Should().Be(image);
        toolStripSplitButton.DropDownButtonWidth.Should().Be(toolStripSplitButton.TestAccessor.Dynamic.DefaultDropDownButtonWidth);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_Ctor_String_Image()
    {
        using Bitmap image = new(10, 10);
        using ToolStripSplitButton toolStripSplitButton = new("Test", image);

        toolStripSplitButton.Text.Should().Be("Test");
        toolStripSplitButton.Image.Should().Be(image);
        toolStripSplitButton.DropDownButtonWidth.Should().Be(toolStripSplitButton.TestAccessor.Dynamic.DefaultDropDownButtonWidth);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_Ctor_String_Image_EventHandler()
    {
        bool clickInvoked = false;
        EventHandler onClick = (sender, e) => clickInvoked = true;

        using Bitmap image = new(10, 10);
        using ToolStripSplitButton toolStripSplitButton = new("Test", image, onClick);

        toolStripSplitButton.Text.Should().Be("Test");
        toolStripSplitButton.Image.Should().Be(image);
        toolStripSplitButton.DropDownButtonWidth.Should().Be(toolStripSplitButton.TestAccessor.Dynamic.DefaultDropDownButtonWidth);

        toolStripSplitButton.PerformClick();
        clickInvoked.Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_Ctor_String_Image_EventHandler_Name()
    {
        bool clickInvoked = false;
        EventHandler onClick = (sender, e) => clickInvoked = true;

        using Bitmap image = new(10, 10);
        using ToolStripSplitButton toolStripSplitButton = new("Test", image, onClick, "TestButton");

        toolStripSplitButton.Text.Should().Be("Test");
        toolStripSplitButton.Image.Should().Be(image);
        toolStripSplitButton.Name.Should().Be("TestButton");
        toolStripSplitButton.DropDownButtonWidth.Should().Be(toolStripSplitButton.TestAccessor.Dynamic.DefaultDropDownButtonWidth);

        toolStripSplitButton.PerformClick();
        clickInvoked.Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_Ctor_String_Image_DropDownItems()
    {
        using Bitmap image = new(10, 10);
        using ToolStripMenuItem item1 = new("Item1");
        using ToolStripMenuItem item2 = new("Item2");

        using ToolStripSplitButton toolStripSplitButton = new("Test", image, item1, item2);

        toolStripSplitButton.Text.Should().Be("Test");
        toolStripSplitButton.Image.Should().Be(image);
        toolStripSplitButton.DropDownItems.Cast<ToolStripItem>().Should().ContainInOrder(new[] { item1, item2 });
        toolStripSplitButton.DropDownButtonWidth.Should().Be(toolStripSplitButton.TestAccessor.Dynamic.DefaultDropDownButtonWidth);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_AutoToolTip_DefaultValue()
    {
        _toolStripSplitButton.AutoToolTip.Should().BeTrue();
    }

    [WinFormsTheory]
    [BoolData]
    public void ToolStripSplitButton_AutoToolTip_Set_GetReturnsExpected(bool value)
    {
        _toolStripSplitButton.AutoToolTip.Should().BeTrue();

        _toolStripSplitButton.AutoToolTip = value;
        _toolStripSplitButton.AutoToolTip.Should().Be(value);

        _toolStripSplitButton.AutoToolTip = !value;
        _toolStripSplitButton.AutoToolTip.Should().Be(!value);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ButtonBounds_ReturnsExpected()
    {
        _toolStripSplitButton.ButtonBounds.Should().Be(_toolStripSplitButton.TestAccessor.Dynamic.SplitButtonButton.Bounds);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ButtonPressed_ReturnsExpected()
    {
        _toolStripSplitButton.ButtonPressed.Should().Be(_toolStripSplitButton.TestAccessor.Dynamic.SplitButtonButton.Pressed);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ButtonSelected_ReturnsExpected()
    {
        _toolStripSplitButton.ButtonSelected.Should().Be(_toolStripSplitButton.TestAccessor.Dynamic.SplitButtonButton.Selected);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ButtonClick_EventTriggered()
    {
        bool eventTriggered = false;

        EventHandler handler = (sender, e) =>
        {
            eventTriggered = true;
        };

        _toolStripSplitButton.ButtonClick += handler;

        _toolStripSplitButton.PerformButtonClick();

        eventTriggered.Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ButtonClick_EventHandlerCalledExpectedTimes()
    {
        int callCount = 0;

        EventHandler handler = (sender, e) =>
        {
            callCount++;
        };

        _toolStripSplitButton.ButtonClick += handler;

        _toolStripSplitButton.PerformButtonClick();
        _toolStripSplitButton.PerformButtonClick();

        callCount.Should().Be(2);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ButtonClick_EventHandlerRemoved()
    {
        int callCount = 0;

        EventHandler handler = (sender, e) =>
        {
            callCount++;
        };

        _toolStripSplitButton.ButtonClick += handler;
        _toolStripSplitButton.PerformButtonClick();
        _toolStripSplitButton.ButtonClick -= handler;
        _toolStripSplitButton.PerformButtonClick();

        callCount.Should().Be(1);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ButtonDoubleClick_EventTriggered()
    {
        bool eventTriggered = false;
        _toolStripSplitButton.ButtonDoubleClick += (sender, e) => eventTriggered = true;

        _toolStripSplitButton.OnButtonDoubleClick(EventArgs.Empty);

        eventTriggered.Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ButtonDoubleClick_EventHandlerCalledExpectedTimes()
    {
        int callCount = 0;
        _toolStripSplitButton.ButtonDoubleClick += (sender, e) => callCount++;

        _toolStripSplitButton.OnButtonDoubleClick(EventArgs.Empty);
        _toolStripSplitButton.OnButtonDoubleClick(EventArgs.Empty);

        callCount.Should().Be(2);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ButtonDoubleClick_EventHandlerRemoved()
    {
        int callCount = 0;
        EventHandler handler = (sender, e) => callCount++;
        _toolStripSplitButton.ButtonDoubleClick += handler;
        _toolStripSplitButton.ButtonDoubleClick -= handler;

        _toolStripSplitButton.OnButtonDoubleClick(EventArgs.Empty);

        callCount.Should().Be(0);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_DropDownButtonArea_ReturnsExpected()
    {
        _toolStripSplitButton.DropDownButtonArea.Should().Be(_toolStripSplitButton.DropDownButtonBounds);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_DropDownButtonSelected_DefaultValue()
    {
        _toolStripSplitButton.DropDownButtonSelected.Should().BeFalse();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_DropDownButtonSelected_Selected()
    {
        _toolStripSplitButton.Select();
        _toolStripSplitButton.DropDownButtonSelected.Should().BeTrue();
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(10)]
    public void ToolStripSplitButton_DropDownButtonWidth_Set_GetReturnsExpected(int value)
    {
        _toolStripSplitButton.DropDownButtonWidth = value;
        _toolStripSplitButton.DropDownButtonWidth.Should().Be(value);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_DropDownButtonWidth_SetInvalidValue_ThrowsArgumentOutOfRangeException()
    {
        Action action = () => _toolStripSplitButton.DropDownButtonWidth = -1;
        action.Should().Throw<ArgumentOutOfRangeException>();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_SplitterBounds_DefaultValue()
    {
        _toolStripSplitButton.SplitterBounds.Should().Be(Rectangle.Empty);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_OnButtonClick_TriggersButtonClickEvent()
    {
        bool eventTriggered = false;
        _toolStripSplitButton.ButtonClick += (sender, e) => eventTriggered = true;

        _toolStripSplitButton.TestAccessor.Dynamic.OnButtonClick(EventArgs.Empty);

        eventTriggered.Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_OnButtonClick_RoutesClickToDefaultItem()
    {
        using ToolStripButton defaultItem = new();
        bool eventTriggered = false;
        defaultItem.Click += (sender, e) => eventTriggered = true;
        _toolStripSplitButton.DefaultItem = defaultItem;

        _toolStripSplitButton.TestAccessor.Dynamic.OnButtonClick(EventArgs.Empty);

        eventTriggered.Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_OnButtonDoubleClick_TriggersButtonDoubleClickEvent()
    {
        bool eventTriggered = false;
        _toolStripSplitButton.ButtonDoubleClick += (sender, e) => eventTriggered = true;

        _toolStripSplitButton.OnButtonDoubleClick(EventArgs.Empty);

        eventTriggered.Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_OnButtonDoubleClick_RoutesDoubleClickToDefaultItem()
    {
        using ToolStripButton defaultItem = new();
        bool eventTriggered = false;
        defaultItem.DoubleClick += (sender, e) => eventTriggered = true;
        _toolStripSplitButton.DefaultItem = defaultItem;

        _toolStripSplitButton.OnButtonDoubleClick(EventArgs.Empty);

        eventTriggered.Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_PerformButtonClick_TriggersButtonClickEvent()
    {
        bool eventTriggered = false;
        _toolStripSplitButton.ButtonClick += (sender, e) => eventTriggered = true;

        _toolStripSplitButton.PerformButtonClick();

        eventTriggered.Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_PerformButtonClick_RoutesClickToDefaultItem()
    {
        using ToolStripButton defaultItem = new();
        bool eventTriggered = false;
        defaultItem.Click += (sender, e) => eventTriggered = true;
        _toolStripSplitButton.DefaultItem = defaultItem;

        _toolStripSplitButton.PerformButtonClick();

        eventTriggered.Should().BeTrue();
    }

    [WinFormsTheory]
    [InlineData(20)]
    [InlineData(11)]
    public void ToolStripSplitButton_ResetDropDownButtonWidth_SetsToDefault(int initialWidth)
    {
        _toolStripSplitButton.DropDownButtonWidth = initialWidth;

        _toolStripSplitButton.ResetDropDownButtonWidth();

        _toolStripSplitButton.DropDownButtonWidth.Should().Be(_toolStripSplitButton.TestAccessor.Dynamic.DefaultDropDownWidth);
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ShouldSerializeDropDownButtonWidth_NotDefault_ReturnsTrue()
    {
        _toolStripSplitButton.DropDownButtonWidth = 20;

        _toolStripSplitButton.ShouldSerializeDropDownButtonWidth().Should().BeTrue();
    }

    [WinFormsFact]
    public void ToolStripSplitButton_ShouldSerializeDropDownButtonWidth_Default_ReturnsFalse()
    {
        _toolStripSplitButton.DropDownButtonWidth = 11;

        _toolStripSplitButton.ShouldSerializeDropDownButtonWidth().Should().BeFalse();
    }

    public enum ButtonActivation
    {
        PerformButtonClick,
        EnterKey,
        SpaceKey,
        Mnemonic
    }

    // Scenario: every keyboard or programmatic route to the button portion raises the item Click,
    // then routes the click to the default item, then raises ButtonClick, all without touching the
    // drop-down even though the split button has drop-down items.
    [WinFormsTheory]
    [EnumData<ButtonActivation>]
    public void ToolStripSplitButton_ButtonActivation_RoutesToDefaultItemWithoutOpeningDropDown(ButtonActivation activation)
    {
        using ToolStripSplitButton splitButton = new("Split");
        splitButton.DropDownItems.Add("Item");
        using ToolStripButton defaultItem = new("Default");
        splitButton.DefaultItem = defaultItem;
        List<string> events = TrackActivation(splitButton);
        TrackClick(defaultItem, "DefaultItem.Click", events);

        switch (activation)
        {
            case ButtonActivation.PerformButtonClick:
                splitButton.PerformButtonClick();
                break;
            case ButtonActivation.EnterKey:
                splitButton.ProcessDialogKey(Keys.Enter).Should().BeTrue();
                break;
            case ButtonActivation.SpaceKey:
                splitButton.ProcessDialogKey(Keys.Space).Should().BeTrue();
                break;
            case ButtonActivation.Mnemonic:
                splitButton.ProcessMnemonic('S').Should().BeTrue();
                break;
        }

        events.Should().Equal("Click", "DefaultItem.Click", "ButtonClick");
        splitButton.DefaultItem.Should().BeSameAs(defaultItem);
        splitButton.DropDown.Visible.Should().BeFalse();
        splitButton.DropDownButtonPressed.Should().BeFalse();
        splitButton.ButtonPressed.Should().BeFalse();
        splitButton.Pressed.Should().BeFalse();
    }

    // Scenario: arrow keys target the drop-down portion. The drop-down is asked to open, but canceling
    // Opening keeps it closed and the button portion and default item are never activated.
    [WinFormsTheory]
    [InlineData(Keys.Down)]
    [InlineData(Keys.Up)]
    public void ToolStripSplitButton_ArrowKey_CanceledOpening_DoesNotActivateButton(Keys key)
    {
        using ToolStripSplitButton splitButton = new("Split");
        splitButton.DropDownItems.Add("Item");
        using ToolStripButton defaultItem = new("Default");
        splitButton.DefaultItem = defaultItem;
        List<string> events = TrackActivation(splitButton);
        TrackClick(defaultItem, "DefaultItem.Click", events);

        splitButton.ProcessDialogKey(key).Should().BeTrue();

        events.Should().Equal("DropDownOpening", "Opening");
        splitButton.DropDown.Visible.Should().BeFalse();
        splitButton.DropDownButtonPressed.Should().BeFalse();
        splitButton.ButtonPressed.Should().BeFalse();
        splitButton.DefaultItem.Should().BeSameAs(defaultItem);
    }

    // Scenario: without drop-down items, arrow keys are consumed but neither the drop-down nor the
    // button portion is activated.
    [WinFormsTheory]
    [InlineData(Keys.Down)]
    [InlineData(Keys.Up)]
    public void ToolStripSplitButton_ArrowKey_NoDropDownItems_DoesNotActivate(Keys key)
    {
        using ToolStripSplitButton splitButton = new("Split");
        List<string> events = TrackActivation(splitButton);

        splitButton.ProcessDialogKey(key).Should().BeTrue();

        events.Should().BeEmpty();
        splitButton.DropDown.Visible.Should().BeFalse();
    }

    // Scenario: a disabled split button consumes its activation keys without raising button events
    // or asking the drop-down to open.
    [WinFormsTheory]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Space)]
    [InlineData(Keys.Down)]
    public void ToolStripSplitButton_Disabled_ActivationKey_ConsumedWithoutActivation(Keys key)
    {
        using ToolStripSplitButton splitButton = new("Split") { Enabled = false };
        splitButton.DropDownItems.Add("Item");
        using ToolStripButton defaultItem = new("Default");
        splitButton.DefaultItem = defaultItem;
        List<string> events = TrackActivation(splitButton);
        TrackClick(defaultItem, "DefaultItem.Click", events);

        splitButton.ProcessDialogKey(key).Should().BeTrue();

        events.Should().BeEmpty();
        splitButton.DropDown.Visible.Should().BeFalse();
    }

    // Scenario: replacing or clearing the default item changes where the button portion routes its
    // click: only the current default item is clicked, and ButtonClick is still raised once.
    [WinFormsFact]
    public void ToolStripSplitButton_DefaultItem_Replace_RoutesButtonClickToCurrentItemOnly()
    {
        using ToolStripSplitButton splitButton = new("Split");
        using ToolStripButton firstItem = new("First");
        using ToolStripButton secondItem = new("Second");
        List<string> events = TrackActivation(splitButton);
        TrackClick(firstItem, "First.Click", events);
        TrackClick(secondItem, "Second.Click", events);
        int changedCount = 0;
        splitButton.DefaultItemChanged += (sender, e) =>
        {
            sender.Should().BeSameAs(splitButton);
            changedCount++;
        };

        splitButton.DefaultItem = firstItem;
        splitButton.PerformButtonClick();
        events.Should().Equal("Click", "First.Click", "ButtonClick");

        events.Clear();
        splitButton.DefaultItem = secondItem;
        splitButton.PerformButtonClick();
        events.Should().Equal("Click", "Second.Click", "ButtonClick");

        events.Clear();
        splitButton.DefaultItem = null;
        splitButton.PerformButtonClick();
        events.Should().Equal("Click", "ButtonClick");

        changedCount.Should().Be(3);
        splitButton.DropDown.Visible.Should().BeFalse();
    }

    // Scenario: a mouse press and release on the button portion pushes and releases the button, then
    // raises Click, routes to the default item, and raises ButtonClick, without any drop-down events.
    [WinFormsFact]
    public void ToolStripSplitButton_MouseOnButtonPortion_ActivatesButtonOnly()
    {
        using ToolStrip owner = CreateOwner();
        using ToolStripSplitButton splitButton = CreateParentedSplitButton(owner);
        using ToolStripButton defaultItem = new("Default");
        splitButton.DefaultItem = defaultItem;
        List<string> events = TrackActivation(splitButton);
        TrackClick(defaultItem, "DefaultItem.Click", events);
        Point buttonPoint = new(5, 5);
        splitButton.ButtonBounds.Contains(buttonPoint).Should().BeTrue();
        splitButton.DropDownButtonBounds.Contains(buttonPoint).Should().BeFalse();

        splitButton.FireEvent(new MouseEventArgs(MouseButtons.Left, 1, buttonPoint.X, buttonPoint.Y, 0), ToolStripItemEventType.MouseDown);

        events.Should().BeEmpty();
        splitButton.ButtonPressed.Should().BeTrue();
        splitButton.DropDownButtonPressed.Should().BeFalse();

        splitButton.FireEvent(new MouseEventArgs(MouseButtons.Left, 1, buttonPoint.X, buttonPoint.Y, 0), ToolStripItemEventType.MouseUp);

        events.Should().Equal("Click", "DefaultItem.Click", "ButtonClick");
        splitButton.ButtonPressed.Should().BeFalse();
        splitButton.DropDown.Visible.Should().BeFalse();
    }

    // Scenario: a left mouse press on the drop-down portion asks the drop-down to open without pushing
    // the button portion; canceling Opening keeps it closed, and the release raises only the item Click,
    // not ButtonClick or the default item. Other mouse buttons neither open the drop-down nor click.
    [WinFormsTheory]
    [InlineData(MouseButtons.Left, true)]
    [InlineData(MouseButtons.Right, false)]
    [InlineData(MouseButtons.Middle, false)]
    public void ToolStripSplitButton_MouseOnDropDownPortion_CanceledOpening_DoesNotActivateButton(MouseButtons button, bool isLeftButton)
    {
        using ToolStrip owner = CreateOwner();
        using ToolStripSplitButton splitButton = CreateParentedSplitButton(owner);
        using ToolStripButton defaultItem = new("Default");
        splitButton.DefaultItem = defaultItem;
        List<string> events = TrackActivation(splitButton);
        TrackClick(defaultItem, "DefaultItem.Click", events);
        Point dropDownPoint = new(SplitButtonWidth - (SplitButtonDropDownWidth / 2), 5);
        splitButton.DropDownButtonBounds.Contains(dropDownPoint).Should().BeTrue();
        splitButton.ButtonBounds.Contains(dropDownPoint).Should().BeFalse();

        splitButton.FireEvent(new MouseEventArgs(button, 1, dropDownPoint.X, dropDownPoint.Y, 0), ToolStripItemEventType.MouseDown);

        if (isLeftButton)
        {
            events.Should().Equal("DropDownOpening", "Opening");
        }
        else
        {
            events.Should().BeEmpty();
        }

        splitButton.DropDown.Visible.Should().BeFalse();
        splitButton.DropDownButtonPressed.Should().BeFalse();
        splitButton.ButtonPressed.Should().BeFalse();

        splitButton.FireEvent(new MouseEventArgs(button, 1, dropDownPoint.X, dropDownPoint.Y, 0), ToolStripItemEventType.MouseUp);

        if (isLeftButton)
        {
            events.Should().Equal("DropDownOpening", "Opening", "Click");
        }
        else
        {
            events.Should().BeEmpty();
        }

        splitButton.DropDown.Visible.Should().BeFalse();
        splitButton.ButtonPressed.Should().BeFalse();
        splitButton.DefaultItem.Should().BeSameAs(defaultItem);
    }

    // Scenario: when two split buttons share one drop-down, the drop-down is owned by whichever
    // split button is activating it at the time Opening is raised, even when Opening is canceled.
    [WinFormsFact]
    public void ToolStripSplitButton_SharedDropDown_OwnedByActivatingButtonDuringOpening()
    {
        using ToolStripDropDownMenu dropDown = new();
        dropDown.Items.Add("Item");
        using ToolStripSplitButton first = new("First") { DropDown = dropDown };
        using ToolStripSplitButton second = new("Second") { DropDown = dropDown };
        List<(ToolStripItem? Owner, bool InitiallyCanceled)> openings = [];
        dropDown.Opening += (sender, e) =>
        {
            sender.Should().BeSameAs(dropDown);
            openings.Add((dropDown.OwnerItem, e.Cancel));
            e.Cancel = true;
        };
        int openedCount = 0;
        dropDown.Opened += (sender, e) => openedCount++;

        first.ProcessDialogKey(Keys.Down).Should().BeTrue();
        second.ProcessDialogKey(Keys.Down).Should().BeTrue();

        openings.Should().Equal(((ToolStripItem?)first, false), ((ToolStripItem?)second, false));
        openedCount.Should().Be(0);
        dropDown.Visible.Should().BeFalse();
        first.DropDownButtonPressed.Should().BeFalse();
        second.DropDownButtonPressed.Should().BeFalse();
    }

    private const int SplitButtonWidth = 60;
    private const int SplitButtonDropDownWidth = 12;

    private static ToolStrip CreateOwner()
    {
        ToolStrip owner = new() { AutoSize = false, Size = new Size(200, 40), ShowItemToolTips = false };
        owner.CreateControl();
        return owner;
    }

    private static ToolStripSplitButton CreateParentedSplitButton(ToolStrip owner)
    {
        ToolStripSplitButton splitButton = new("Split")
        {
            AutoSize = false,
            Size = new Size(SplitButtonWidth, 24),
            DropDownButtonWidth = SplitButtonDropDownWidth
        };
        splitButton.DropDownItems.Add("Item");
        owner.Items.Add(splitButton);
        owner.PerformLayout();
        splitButton.Parent.Should().BeSameAs(owner);
        splitButton.Width.Should().Be(SplitButtonWidth);

        // Recompute the button and drop-down portions from the final item bounds.
        splitButton.TestAccessor.Dynamic.InvalidateSplitButtonLayout();
        return splitButton;
    }

    private static void TrackClick(ToolStripItem item, string name, List<string> events)
        => item.Click += (sender, e) =>
        {
            sender.Should().BeSameAs(item);
            events.Add(name);
        };

    private static List<string> TrackActivation(ToolStripSplitButton splitButton)
    {
        List<string> events = [];
        TrackClick(splitButton, "Click", events);
        splitButton.ButtonClick += (sender, e) =>
        {
            sender.Should().BeSameAs(splitButton);
            events.Add("ButtonClick");
        };
        splitButton.DropDownOpening += (sender, e) =>
        {
            sender.Should().BeSameAs(splitButton);
            events.Add("DropDownOpening");
        };
        splitButton.DropDownOpened += (sender, e) => events.Add("DropDownOpened");

        ToolStripDropDown dropDown = splitButton.DropDown;
        dropDown.Opening += (sender, e) =>
        {
            sender.Should().BeSameAs(dropDown);

            // A populated drop-down is not pre-canceled, so the cancellation below is what keeps it closed.
            events.Add(e.Cancel ? "Opening(pre-canceled)" : "Opening");

            // Cancel before the popup window would be shown.
            e.Cancel = true;
        };
        dropDown.Opened += (sender, e) => events.Add("Opened");
        return events;
    }

    private class SubToolStripItem : ToolStripItem
    {
        public SubToolStripItem() : base()
        {
        }
    }
}
