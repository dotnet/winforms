// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the events that distinguish combo-box selection changes from commits.
/// </summary>
public class ComboBoxSelectionCommitTests
{
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ComboBox_SelectionAssignments_NotifyInOrderWithoutCommit(bool createHandle)
    {
        // Selecting a bound item through any setter notifies text, value, and index in order without committing.
        using Form? owner = createHandle ? new() : null;
        using ComboBox control = new();
        if (owner is not null)
        {
            control.Visible = false;
            owner.Controls.Add(control);
            _ = owner.Handle;
            _ = control.Handle;
        }

        SelectionItem[] items = BindItems(control);
        List<string> events = RecordSelectionEvents(control);

        AssertSelection(() => control.SelectedIndex = 1, expectedIndex: 1);
        AssertSelection(() => control.SelectedItem = items[2], expectedIndex: 2);
        AssertSelection(() => control.SelectedValue = items[0].Id, expectedIndex: 0);
        // With a handle, setting matching text also raises TextChanged when it selects the item.
        AssertSelection(() => control.Text = items[1].Label, expectedIndex: 1, extraTextChange: createHandle);

        Assert.Equal(createHandle, control.IsHandleCreated);
        Assert.Throws<ArgumentOutOfRangeException>(() => control.SelectedIndex = items.Length);
        Assert.Equal(1, control.SelectedIndex);
        Assert.Empty(events);

        void AssertSelection(Action select, int expectedIndex, bool extraTextChange = false)
        {
            SelectionItem expected = items[expectedIndex];
            select();

            string[] expectedEvents = extraTextChange
                ? [nameof(ComboBox.TextChanged), nameof(ComboBox.TextChanged), nameof(ComboBox.SelectedValueChanged), nameof(ComboBox.SelectedIndexChanged)]
                : [nameof(ComboBox.TextChanged), nameof(ComboBox.SelectedValueChanged), nameof(ComboBox.SelectedIndexChanged)];
            Assert.Equal(expectedEvents, events);
            Assert.Equal(expectedIndex, control.SelectedIndex);
            Assert.Same(expected, control.SelectedItem);
            Assert.Equal(expected.Id, control.SelectedValue);
            Assert.Equal(expected.Label, control.Text);
            if (createHandle)
            {
                Assert.Equal(expectedIndex, control.BindingContext![items].Position);
            }

            events.Clear();
            select();
            Assert.Empty(events);
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ComboBox_ReflectedDropDownNotifications_DistinguishSelectionFromCommit(bool commit)
    {
        // A selection notification while the list is open does not commit; a commit can precede
        // both closing and the selection notification. Replay notifications without showing the list.
        using Form owner = new();
        using ComboBox control = new() { DropDownStyle = ComboBoxStyle.DropDownList, Visible = false };
        owner.Controls.Add(control);
        _ = owner.Handle;
        _ = control.Handle;
        SelectionItem[] items = BindItems(control);
        List<string> events = RecordSelectionEvents(control);

        Notify(PInvoke.CBN_DROPDOWN);
        Assert.Equal([nameof(ComboBox.DropDown)], events);

        const int NextIndex = 1;
        Assert.Equal(NextIndex, (int)PInvokeCore.SendMessage(control, PInvoke.CB_SETCURSEL, (WPARAM)NextIndex));
        Assert.Equal([nameof(ComboBox.DropDown)], events);

        if (commit)
        {
            Notify(PInvoke.CBN_SELENDOK);
            Assert.Equal([nameof(ComboBox.DropDown), nameof(ComboBox.SelectionChangeCommitted)], events);

            Notify(PInvoke.CBN_CLOSEUP);
            Assert.Equal(
                [
                    nameof(ComboBox.DropDown), nameof(ComboBox.SelectionChangeCommitted),
                    nameof(ComboBox.DropDownClosed), nameof(ComboBox.TextChanged)
                ],
                events);

            Notify(PInvoke.CBN_SELCHANGE);

            Assert.Equal(
                [
                    nameof(ComboBox.DropDown), nameof(ComboBox.SelectionChangeCommitted), nameof(ComboBox.DropDownClosed),
                    nameof(ComboBox.TextChanged), nameof(ComboBox.SelectedValueChanged), nameof(ComboBox.SelectedIndexChanged)
                ],
                events);
        }
        else
        {
            Notify(PInvoke.CBN_SELCHANGE);
            Assert.Equal(
                [nameof(ComboBox.DropDown), nameof(ComboBox.SelectedValueChanged), nameof(ComboBox.SelectedIndexChanged)],
                events);

            Notify(PInvoke.CBN_CLOSEUP);

            Assert.Equal(
                [
                    nameof(ComboBox.DropDown), nameof(ComboBox.SelectedValueChanged), nameof(ComboBox.SelectedIndexChanged),
                    nameof(ComboBox.DropDownClosed), nameof(ComboBox.TextChanged)
                ],
                events);
        }

        Assert.Equal(NextIndex, control.SelectedIndex);
        Assert.Equal(items[NextIndex].Id, control.SelectedValue);
        Assert.Equal(items[NextIndex].Label, control.Text);
        Assert.False(owner.Visible);
        Assert.False(control.Visible);
        Assert.False(control.DroppedDown);

        void Notify(uint notification) =>
            PInvokeCore.SendMessage(owner, PInvokeCore.WM_COMMAND, WPARAM.MAKEWPARAM(0, (int)notification), (LPARAM)control.Handle);
    }

    private static SelectionItem[] BindItems(ComboBox control)
    {
        SelectionItem[] items = [new(10, "First"), new(20, "Second"), new(30, "Third")];
        control.FormattingEnabled = true;
        control.BindingContext = new();
        control.DisplayMember = nameof(SelectionItem.Label);
        control.ValueMember = nameof(SelectionItem.Id);
        control.DataSource = items;
        control.SelectedIndex = 0;

        return items;
    }

    private static List<string> RecordSelectionEvents(ComboBox control)
    {
        List<string> events = [];
        control.TextChanged += (_, _) => events.Add(nameof(ComboBox.TextChanged));
        control.SelectedValueChanged += (_, _) => events.Add(nameof(ComboBox.SelectedValueChanged));
        control.SelectedIndexChanged += (_, _) => events.Add(nameof(ComboBox.SelectedIndexChanged));
        control.SelectionChangeCommitted += (_, _) => events.Add(nameof(ComboBox.SelectionChangeCommitted));
        control.DropDown += (_, _) => events.Add(nameof(ComboBox.DropDown));
        control.DropDownClosed += (_, _) => events.Add(nameof(ComboBox.DropDownClosed));

        return events;
    }

    /// <summary>
    ///  Supplies distinct display labels and bound values.
    /// </summary>
    private sealed record SelectionItem(int Id, string Label);
}
