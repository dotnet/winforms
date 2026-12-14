// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using System.Globalization;

namespace System.Windows.Forms.Tests;

public class BindingNavigatorNavigationTests
{
    // Without a binding source every standard item is disabled and the display shows an empty list.
    [WinFormsFact]
    public void BindingNavigator_NoBindingSource_DisablesItemsAndShowsEmptyDisplay()
    {
        using BindingNavigator navigator = new(addStandardItems: true);

        AssertMoveItemsEnabled(navigator, first: false, next: false);
        navigator.AddNewItem!.Enabled.Should().BeFalse();
        navigator.DeleteItem!.Enabled.Should().BeFalse();
        navigator.PositionItem!.Enabled.Should().BeFalse();
        navigator.CountItem!.Enabled.Should().BeFalse();
        navigator.PositionItem.Text.Should().Be("0");
        navigator.CountItem.Text.Should().Be(FormatCount(0));
    }

    // Clicking each move item moves the binding source and refreshes position text and enabled states.
    [WinFormsFact]
    public void BindingNavigator_MoveItems_Click_NavigateAndUpdateDisplay()
    {
        using BindingSource source = CreateTableSource(5);
        using BindingNavigator navigator = new(source);

        AssertDisplay(navigator, source, position: 0, count: 5);
        AssertMoveItemsEnabled(navigator, first: false, next: true);

        navigator.MoveNextItem!.PerformClick();
        AssertDisplay(navigator, source, position: 1, count: 5);
        AssertMoveItemsEnabled(navigator, first: true, next: true);

        navigator.MoveLastItem!.PerformClick();
        AssertDisplay(navigator, source, position: 4, count: 5);
        AssertMoveItemsEnabled(navigator, first: true, next: false);

        navigator.MovePreviousItem!.PerformClick();
        AssertDisplay(navigator, source, position: 3, count: 5);
        AssertMoveItemsEnabled(navigator, first: true, next: true);

        navigator.MoveFirstItem!.PerformClick();
        AssertDisplay(navigator, source, position: 0, count: 5);
        AssertMoveItemsEnabled(navigator, first: false, next: true);
    }

    // Move items are enabled only when there is a record in that direction.
    [WinFormsTheory]
    [InlineData(1, 0, false, false)]
    [InlineData(3, 0, false, true)]
    [InlineData(3, 1, true, true)]
    [InlineData(3, 2, true, false)]
    public void BindingNavigator_Position_SetsMoveItemEnabledStates(int count, int position, bool firstEnabled, bool nextEnabled)
    {
        using BindingSource source = CreateTableSource(count);
        using BindingNavigator navigator = new(source);

        source.Position = position;

        AssertDisplay(navigator, source, position, count);
        AssertMoveItemsEnabled(navigator, firstEnabled, nextEnabled);
        navigator.PositionItem!.Enabled.Should().BeTrue();
        navigator.CountItem!.Enabled.Should().BeTrue();
        navigator.DeleteItem!.Enabled.Should().BeTrue();
        navigator.AddNewItem!.Enabled.Should().BeTrue();
    }

    // Clicking the add item adds a record, makes it current and updates the count display.
    [WinFormsFact]
    public void BindingNavigator_AddNewItem_Click_AddsRecordAndMovesToIt()
    {
        using BindingSource source = CreateTableSource(2);
        using BindingNavigator navigator = new(source);

        navigator.AddNewItem!.PerformClick();

        AssertDisplay(navigator, source, position: 2, count: 3);
        AssertMoveItemsEnabled(navigator, first: true, next: false);
    }

    // Clicking the delete item removes the current record; deleting the last record disables the display items.
    [WinFormsFact]
    public void BindingNavigator_DeleteItem_Click_RemovesCurrentRecordUntilEmpty()
    {
        using BindingSource source = CreateTableSource(3);
        using BindingNavigator navigator = new(source);
        source.Position = 1;

        navigator.DeleteItem!.PerformClick();

        AssertDisplay(navigator, source, position: 1, count: 2);
        ((DataRowView)source.Current!)["Name"].Should().Be("User2");

        navigator.DeleteItem.PerformClick();
        navigator.DeleteItem.PerformClick();

        source.Count.Should().Be(0);
        navigator.PositionItem!.Text.Should().Be("0");
        navigator.CountItem!.Text.Should().Be(FormatCount(0));
        navigator.DeleteItem.Enabled.Should().BeFalse();
        navigator.PositionItem.Enabled.Should().BeFalse();
        navigator.CountItem.Enabled.Should().BeFalse();
        navigator.AddNewItem!.Enabled.Should().BeTrue();
        AssertMoveItemsEnabled(navigator, first: false, next: false);
    }

    // A fixed-size list does not allow adding or removing, so the add and delete items are disabled.
    [WinFormsFact]
    public void BindingNavigator_FixedSizeList_DisablesAddNewAndDeleteItems()
    {
        using BindingSource source = new() { DataSource = new string[] { "a", "b" } };
        using BindingNavigator navigator = new(source);

        navigator.AddNewItem!.Enabled.Should().BeFalse();
        navigator.DeleteItem!.Enabled.Should().BeFalse();
        AssertDisplay(navigator, source, position: 0, count: 2);
    }

    // Add and delete items disabled by the user stay disabled across refreshes until the user enables them again.
    [WinFormsFact]
    public void BindingNavigator_UserDisabledAddNewAndDeleteItems_StayDisabledAcrossRefresh()
    {
        using BindingSource source = CreateTableSource(3);
        using BindingNavigator navigator = new(source);

        navigator.AddNewItem!.Enabled = false;
        navigator.DeleteItem!.Enabled = false;
        source.Position = 1;

        navigator.AddNewItem.Enabled.Should().BeFalse();
        navigator.DeleteItem.Enabled.Should().BeFalse();

        navigator.AddNewItem.Enabled = true;
        navigator.DeleteItem.Enabled = true;
        source.Position = 2;

        navigator.AddNewItem.Enabled.Should().BeTrue();
        navigator.DeleteItem.Enabled.Should().BeTrue();
    }

    // A disabled custom add item keeps the user's disabled state even when the list allows new records,
    // and once the user enables it again it stays enabled across refreshes and adds records.
    [WinFormsFact]
    public void BindingNavigator_DisabledCustomAddNewItem_RemainsDisabledUntilUserEnablesIt()
    {
        using BindingSource source = CreateTableSource(2);
        using ToolStripButton addNew = new() { Enabled = false };
        using BindingNavigator navigator = new(source);

        navigator.AddNewItem = addNew;
        source.Position = 1;

        navigator.AddNewItem.Should().BeSameAs(addNew);
        addNew.Enabled.Should().BeFalse();

        addNew.Enabled = true;
        source.Position = 0;

        addNew.Enabled.Should().BeTrue();
        addNew.PerformClick();
        source.Count.Should().Be(3);
        source.Position.Should().Be(2);
    }

    // A retired add or delete item no longer affects the navigator: toggling it while its replacement is disabled
    // by a fixed-size list must not stop the replacement from being enabled once the list becomes editable.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BindingNavigator_RetiredAddNewOrDeleteItem_DoesNotAffectReplacement(bool addNewItem)
    {
        using BindingSource source = new() { DataSource = new string[] { "a", "b" } };
        using ToolStripButton replacement = new();
        using BindingNavigator navigator = new(source);
        ToolStripItem retired = addNewItem ? navigator.AddNewItem! : navigator.DeleteItem!;

        if (addNewItem)
        {
            navigator.AddNewItem = replacement;
        }
        else
        {
            navigator.DeleteItem = replacement;
        }

        replacement.Enabled.Should().BeFalse();

        retired.Enabled = true;
        retired.Enabled = false;
        source.DataSource = CreateTable(2);

        replacement.Enabled.Should().BeTrue();
    }

    // Changes made directly on the binding source or its list refresh the display and raise RefreshItems.
    [WinFormsFact]
    public void BindingNavigator_ExternalSourceChanges_RefreshDisplayAndRaiseRefreshItems()
    {
        using BindingSource source = CreateTableSource(3);
        using BindingNavigator navigator = new(source);
        int refreshCount = 0;
        navigator.RefreshItems += (sender, e) =>
        {
            sender.Should().BeSameAs(navigator);
            e.Should().BeSameAs(EventArgs.Empty);
            refreshCount++;
        };

        source.Position = 2;
        AssertDisplay(navigator, source, position: 2, count: 3);
        refreshCount.Should().BePositive();

        refreshCount = 0;
        DataTable table = (DataTable)source.DataSource!;
        table.Rows.Add("User3", 9);
        AssertDisplay(navigator, source, position: 2, count: 4);
        AssertMoveItemsEnabled(navigator, first: true, next: true);
        refreshCount.Should().BePositive();

        refreshCount = 0;
        source.DataSource = CreateTable(1);
        AssertDisplay(navigator, source, position: 0, count: 1);
        AssertMoveItemsEnabled(navigator, first: false, next: false);
        refreshCount.Should().BePositive();
    }

    // Removing a RefreshItems handler stops further notifications.
    [WinFormsFact]
    public void BindingNavigator_RefreshItems_RemovedHandler_IsNotRaised()
    {
        using BindingSource source = CreateTableSource(3);
        using BindingNavigator navigator = new(source);
        int refreshCount = 0;
        EventHandler handler = (sender, e) => refreshCount++;

        navigator.RefreshItems += handler;
        navigator.RefreshItems -= handler;
        source.Position = 1;

        refreshCount.Should().Be(0);
    }

    // Changing CountItemFormat reformats the count display immediately and on later refreshes.
    [WinFormsFact]
    public void BindingNavigator_CountItemFormat_ReformatsCountDisplay()
    {
        using BindingSource source = CreateTableSource(5);
        using BindingNavigator navigator = new(source);
        int refreshCount = 0;
        string? countTextSeenByHandler = null;
        navigator.RefreshItems += (sender, e) =>
        {
            refreshCount++;
            countTextSeenByHandler = navigator.CountItem!.Text;
        };

        navigator.CountItemFormat = "{0} records";

        navigator.CountItemFormat.Should().Be("{0} records");
        navigator.CountItem!.Text.Should().Be("5 records");
        countTextSeenByHandler.Should().Be("5 records");
        refreshCount.Should().Be(1);

        navigator.CountItemFormat = "{0} records";
        refreshCount.Should().Be(1);

        ((DataTable)source.DataSource!).Rows.RemoveAt(0);
        navigator.CountItem.Text.Should().Be("4 records");
    }

    // Item refreshes are suspended between BeginInit and EndInit, and EndInit applies the pending state.
    [WinFormsFact]
    public void BindingNavigator_BeginInit_SuspendsRefreshUntilEndInit()
    {
        using BindingSource source = CreateTableSource(4);
        using BindingNavigator navigator = new(addStandardItems: true);
        int refreshCount = 0;
        navigator.RefreshItems += (sender, e) => refreshCount++;

        navigator.BeginInit();
        navigator.BindingSource = source;
        source.Position = 2;
        navigator.CountItemFormat = "{0} total";

        refreshCount.Should().Be(0);
        navigator.PositionItem!.Text.Should().Be("0");
        navigator.CountItem!.Text.Should().Be(FormatCount(0));

        navigator.EndInit();

        refreshCount.Should().Be(1);
        navigator.PositionItem.Text.Should().Be("3");
        navigator.CountItem.Text.Should().Be("4 total");
        AssertMoveItemsEnabled(navigator, first: true, next: true);
    }

    // Replacing the binding source detaches from the old one, so its changes no longer affect the navigator.
    [WinFormsFact]
    public void BindingNavigator_ReplacingBindingSource_DetachesPreviousSource()
    {
        using BindingSource oldSource = CreateTableSource(3);
        using BindingSource newSource = CreateTableSource(6);
        using BindingNavigator navigator = new(oldSource);
        oldSource.Position = 2;
        int refreshCount = 0;
        navigator.RefreshItems += (sender, e) => refreshCount++;

        navigator.BindingSource = newSource;

        refreshCount.Should().Be(1);
        AssertDisplay(navigator, newSource, position: 0, count: 6);

        refreshCount = 0;
        oldSource.Position = 0;
        ((DataTable)oldSource.DataSource!).Rows.Add("Extra", 1);
        oldSource.DataSource = CreateTable(1);

        refreshCount.Should().Be(0);
        AssertDisplay(navigator, newSource, position: 0, count: 6);

        navigator.MoveLastItem!.PerformClick();

        newSource.Position.Should().Be(5);
        oldSource.Position.Should().Be(0);
        refreshCount.Should().BePositive();
    }

    // Clearing the binding source detaches from it and returns every item to the empty, disabled state.
    [WinFormsFact]
    public void BindingNavigator_SettingBindingSourceToNull_DetachesAndDisablesItems()
    {
        using BindingSource source = CreateTableSource(3);
        using BindingNavigator navigator = new(source);
        source.Position = 1;
        int refreshCount = 0;
        navigator.RefreshItems += (sender, e) => refreshCount++;

        navigator.BindingSource = null;

        navigator.BindingSource.Should().BeNull();
        refreshCount.Should().Be(1);
        navigator.PositionItem!.Text.Should().Be("0");
        navigator.CountItem!.Text.Should().Be(FormatCount(0));
        AssertMoveItemsEnabled(navigator, first: false, next: false);
        navigator.AddNewItem!.Enabled.Should().BeFalse();
        navigator.DeleteItem!.Enabled.Should().BeFalse();

        refreshCount = 0;
        source.Position = 2;
        source.Dispose();

        refreshCount.Should().Be(0);
        navigator.BindingSource.Should().BeNull();
        navigator.PositionItem.Text.Should().Be("0");
    }

    // Disposing the navigator detaches it from its binding source.
    [WinFormsFact]
    public void BindingNavigator_Dispose_DetachesFromBindingSource()
    {
        using BindingSource source = CreateTableSource(3);
        BindingNavigator navigator = new(source);
        int refreshCount = 0;

        navigator.Dispose();
        navigator.RefreshItems += (sender, e) => refreshCount++;
        source.Position = 2;

        navigator.BindingSource.Should().BeNull();
        refreshCount.Should().Be(0);
    }

    // A custom move item owned by another strip drives navigation and enabled state, while the replaced
    // standard item is no longer wired and the custom item stays owned by its own strip.
    [WinFormsFact]
    public void BindingNavigator_CustomMoveNextItem_FromOtherStrip_ReplacesStandardItem()
    {
        using BindingSource source = CreateTableSource(3);
        using ToolStrip otherStrip = new();
        using ToolStripButton customNext = new();
        using BindingNavigator navigator = new(source);
        otherStrip.Items.Add(customNext);
        ToolStripItem standardNext = navigator.MoveNextItem!;

        navigator.MoveNextItem = customNext;

        navigator.MoveNextItem.Should().BeSameAs(customNext);
        customNext.Owner.Should().BeSameAs(otherStrip);
        otherStrip.Items.Contains(customNext).Should().BeTrue();
        navigator.Items.Contains(customNext).Should().BeFalse();
        navigator.Items.Contains(standardNext).Should().BeTrue();
        standardNext.Owner.Should().BeSameAs(navigator);

        standardNext.Enabled.Should().BeTrue();
        standardNext.PerformClick();
        source.Position.Should().Be(0);

        customNext.PerformClick();
        source.Position.Should().Be(1);
        navigator.PositionItem!.Text.Should().Be("2");

        customNext.PerformClick();
        source.Position.Should().Be(2);
        customNext.Enabled.Should().BeFalse();
        standardNext.Enabled.Should().BeTrue();
    }

    // Each standard item can be cleared, after which the navigator stops managing it and still refreshes the rest.
    [WinFormsTheory]
    [InlineData(nameof(BindingNavigator.MoveFirstItem))]
    [InlineData(nameof(BindingNavigator.MovePreviousItem))]
    [InlineData(nameof(BindingNavigator.MoveNextItem))]
    [InlineData(nameof(BindingNavigator.MoveLastItem))]
    [InlineData(nameof(BindingNavigator.AddNewItem))]
    [InlineData(nameof(BindingNavigator.DeleteItem))]
    [InlineData(nameof(BindingNavigator.PositionItem))]
    [InlineData(nameof(BindingNavigator.CountItem))]
    public void BindingNavigator_ClearingItem_StopsManagingIt(string itemName)
    {
        using BindingSource source = CreateTableSource(3);
        using BindingNavigator navigator = new(source);
        source.Position = 1;
        ToolStripItem item = GetItem(navigator, itemName)!;

        SetItem(navigator, itemName, null);

        GetItem(navigator, itemName).Should().BeNull();
        navigator.Items.Contains(item).Should().BeTrue();
        item.Enabled.Should().BeTrue();

        if (item is ToolStripButton)
        {
            item.PerformClick();
            source.Position.Should().Be(1);
            source.Count.Should().Be(3);
        }

        string text = item.Text!;

        // A single-record fixed-size list changes the position and count text and disables the move, add and
        // delete items, so a still-managed item would no longer match its previous state.
        source.DataSource = new string[] { "only" };

        item.Text.Should().Be(text);
        item.Enabled.Should().BeTrue();

        if (itemName != nameof(BindingNavigator.CountItem))
        {
            navigator.CountItem!.Text.Should().Be(FormatCount(1));
        }

        if (itemName != nameof(BindingNavigator.PositionItem))
        {
            navigator.PositionItem!.Text.Should().Be("1");
        }
    }

    // A disposed item is reported as null and later refreshes of the remaining items still work.
    [WinFormsTheory]
    [InlineData(nameof(BindingNavigator.MoveFirstItem))]
    [InlineData(nameof(BindingNavigator.MovePreviousItem))]
    [InlineData(nameof(BindingNavigator.MoveNextItem))]
    [InlineData(nameof(BindingNavigator.MoveLastItem))]
    [InlineData(nameof(BindingNavigator.AddNewItem))]
    [InlineData(nameof(BindingNavigator.DeleteItem))]
    [InlineData(nameof(BindingNavigator.PositionItem))]
    [InlineData(nameof(BindingNavigator.CountItem))]
    public void BindingNavigator_DisposedItem_IsReportedAsNull(string itemName)
    {
        using BindingSource source = CreateTableSource(3);
        using BindingNavigator navigator = new(source);
        ToolStripItem item = GetItem(navigator, itemName)!;

        item.Dispose();
        source.Position = 2;

        GetItem(navigator, itemName).Should().BeNull();
        navigator.Items.Contains(item).Should().BeFalse();
        source.Position.Should().Be(2);

        navigator.PositionItem?.Text.Should().Be("3");
        navigator.CountItem?.Text.Should().Be(FormatCount(3));
        navigator.MoveFirstItem?.Enabled.Should().BeTrue();
        navigator.MovePreviousItem?.Enabled.Should().BeTrue();
        navigator.MoveNextItem?.Enabled.Should().BeFalse();
        navigator.MoveLastItem?.Enabled.Should().BeFalse();
        navigator.DeleteItem?.Enabled.Should().BeTrue();
        navigator.AddNewItem?.Enabled.Should().BeTrue();
    }

    // Typing a position and pressing Enter moves to that record; invalid input resets the display and
    // out-of-range input is clamped by the binding source.
    [WinFormsTheory]
    [InlineData("3", 2, "3")]
    [InlineData("1", 0, "1")]
    [InlineData("99", 4, "5")]
    [InlineData("0", 0, "1")]
    [InlineData("-7", 0, "1")]
    [InlineData("abc", 1, "2")]
    [InlineData("", 1, "2")]
    [InlineData("99999999999", 1, "2")]
    public void BindingNavigator_PositionItem_Enter_AcceptsPosition(string text, int expectedPosition, string expectedText)
    {
        using BindingSource source = CreateTableSource(5);
        using PositionTextBox positionItem = new();
        using BindingNavigator navigator = new(source);
        navigator.PositionItem = positionItem;
        source.Position = 1;

        positionItem.Text = text;
        positionItem.RaiseKeyUp(Keys.Enter);

        source.Position.Should().Be(expectedPosition);
        positionItem.Text.Should().Be(expectedText);
    }

    // Losing focus accepts the typed position, just like pressing Enter.
    [WinFormsFact]
    public void BindingNavigator_PositionItem_LostFocus_AcceptsPosition()
    {
        using BindingSource source = CreateTableSource(5);
        using PositionTextBox positionItem = new();
        using BindingNavigator navigator = new(source);
        navigator.PositionItem = positionItem;

        positionItem.Text = "4";
        positionItem.RaiseLostFocus();

        source.Position.Should().Be(3);
        positionItem.Text.Should().Be("4");
        AssertMoveItemsEnabled(navigator, first: true, next: true);
    }

    // Escape discards the typed position and other keys leave the typed text untouched.
    [WinFormsFact]
    public void BindingNavigator_PositionItem_EscapeCancelsAndOtherKeysAreIgnored()
    {
        using BindingSource source = CreateTableSource(5);
        using PositionTextBox positionItem = new();
        using BindingNavigator navigator = new(source);
        navigator.PositionItem = positionItem;

        positionItem.Text = "4";
        positionItem.RaiseKeyUp(Keys.A);

        source.Position.Should().Be(0);
        positionItem.Text.Should().Be("4");

        positionItem.RaiseKeyUp(Keys.Escape);

        source.Position.Should().Be(0);
        positionItem.Text.Should().Be("1");
    }

    // Replacing the position item unhooks the previous item, so its keys no longer navigate.
    [WinFormsFact]
    public void BindingNavigator_ReplacingPositionItem_UnhooksPreviousItem()
    {
        using BindingSource source = CreateTableSource(5);
        using PositionTextBox oldItem = new();
        using PositionTextBox newItem = new();
        using BindingNavigator navigator = new(source);
        navigator.PositionItem = oldItem;

        navigator.PositionItem = newItem;
        int refreshCount = 0;
        navigator.RefreshItems += (sender, e) => refreshCount++;

        // A stale handler would read the replacement's uncommitted text, so give it a different position.
        newItem.Text = "4";
        oldItem.RaiseKeyUp(Keys.Enter);
        oldItem.RaiseKeyUp(Keys.Escape);
        oldItem.RaiseLostFocus();

        source.Position.Should().Be(0);
        newItem.Text.Should().Be("4");
        refreshCount.Should().Be(0);

        newItem.RaiseKeyUp(Keys.Enter);

        source.Position.Should().Be(3);
        newItem.Text.Should().Be("4");
    }

    // Typing a position without a binding source does nothing beyond leaving the typed text.
    [WinFormsFact]
    public void BindingNavigator_PositionItem_WithoutBindingSource_IgnoresInput()
    {
        using PositionTextBox positionItem = new();
        using BindingNavigator navigator = new(addStandardItems: true);
        navigator.PositionItem = positionItem;

        positionItem.Text = "3";
        positionItem.RaiseKeyUp(Keys.Enter);

        positionItem.Text.Should().Be("3");
        navigator.BindingSource.Should().BeNull();
    }

    // Standard item names follow the casing of the navigator's name.
    [WinFormsTheory]
    [InlineData(null, "bindingNavigator")]
    [InlineData("navigator1", "bindingNavigator")]
    [InlineData("Navigator1", "BindingNavigator")]
    public void BindingNavigator_AddStandardItems_NamesFollowNavigatorNameCasing(string? name, string prefix)
    {
        using BindingNavigator navigator = new() { Name = name };

        navigator.AddStandardItems();

        navigator.MoveFirstItem!.Name.Should().Be($"{prefix}MoveFirstItem");
        navigator.PositionItem!.Name.Should().Be($"{prefix}PositionItem");
        navigator.Items[2].Name.Should().Be($"{prefix}Separator1");
        navigator.DeleteItem!.Name.Should().Be($"{prefix}DeleteItem");
    }

    private static void AssertDisplay(BindingNavigator navigator, BindingSource source, int position, int count)
    {
        source.Position.Should().Be(position);
        source.Count.Should().Be(count);
        navigator.PositionItem!.Text.Should().Be((position + 1).ToString(CultureInfo.CurrentCulture));
        navigator.CountItem!.Text.Should().Be(FormatCount(count));
    }

    private static void AssertMoveItemsEnabled(BindingNavigator navigator, bool first, bool next)
    {
        navigator.MoveFirstItem!.Enabled.Should().Be(first);
        navigator.MovePreviousItem!.Enabled.Should().Be(first);
        navigator.MoveNextItem!.Enabled.Should().Be(next);
        navigator.MoveLastItem!.Enabled.Should().Be(next);
    }

    private static string FormatCount(int count) =>
        string.Format(CultureInfo.CurrentCulture, SR.BindingNavigatorCountItemFormat, count);

    private static ToolStripItem? GetItem(BindingNavigator navigator, string itemName) => itemName switch
    {
        nameof(BindingNavigator.MoveFirstItem) => navigator.MoveFirstItem,
        nameof(BindingNavigator.MovePreviousItem) => navigator.MovePreviousItem,
        nameof(BindingNavigator.MoveNextItem) => navigator.MoveNextItem,
        nameof(BindingNavigator.MoveLastItem) => navigator.MoveLastItem,
        nameof(BindingNavigator.AddNewItem) => navigator.AddNewItem,
        nameof(BindingNavigator.DeleteItem) => navigator.DeleteItem,
        nameof(BindingNavigator.PositionItem) => navigator.PositionItem,
        nameof(BindingNavigator.CountItem) => navigator.CountItem,
        _ => throw new ArgumentOutOfRangeException(nameof(itemName))
    };

    private static void SetItem(BindingNavigator navigator, string itemName, ToolStripItem? item)
    {
        switch (itemName)
        {
            case nameof(BindingNavigator.MoveFirstItem): navigator.MoveFirstItem = item; break;
            case nameof(BindingNavigator.MovePreviousItem): navigator.MovePreviousItem = item; break;
            case nameof(BindingNavigator.MoveNextItem): navigator.MoveNextItem = item; break;
            case nameof(BindingNavigator.MoveLastItem): navigator.MoveLastItem = item; break;
            case nameof(BindingNavigator.AddNewItem): navigator.AddNewItem = item; break;
            case nameof(BindingNavigator.DeleteItem): navigator.DeleteItem = item; break;
            case nameof(BindingNavigator.PositionItem): navigator.PositionItem = item; break;
            case nameof(BindingNavigator.CountItem): navigator.CountItem = item; break;
            default: throw new ArgumentOutOfRangeException(nameof(itemName));
        }
    }

    private static DataTable CreateTable(int rowCount)
    {
        DataTable table = new();
        table.Columns.Add("Name");
        table.Columns.Add("Age", typeof(int));

        for (int i = 0; i < rowCount; i++)
        {
            table.Rows.Add($"User{i}", i * 3);
        }

        return table;
    }

    private static BindingSource CreateTableSource(int rowCount) => new() { DataSource = CreateTable(rowCount) };

    private sealed class PositionTextBox : ToolStripTextBox
    {
        public void RaiseKeyUp(Keys keyCode) => OnKeyUp(new KeyEventArgs(keyCode));

        public void RaiseLostFocus() => OnLostFocus(EventArgs.Empty);
    }
}
