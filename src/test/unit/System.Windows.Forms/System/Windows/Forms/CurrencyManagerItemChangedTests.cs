// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class CurrencyManagerItemChangedTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CurrencyManager_ItemChanged_ItemPropertyChange_ReportsAffectedIndex(int index)
    {
        // A property change on one item is reported with that item's list index, and only a change to the
        // current item also raises CurrentItemChanged. The position never moves.
        BindingList<Item> list = CreateList(3);
        CurrencyManager manager = GetManager(list);
        manager.Position = 1;
        List<string> log = RecordEvents(manager);

        list[index].Name = "changed";

        List<string> expected = index == 1 ? ["CurrentItem"] : [];
        expected.Add($"Item:{index}");
        expected.Add($"List:ItemChanged:{index}");
        Assert.Equal(expected, log);
        Assert.Equal(1, manager.Position);
        Assert.Same(list[1], manager.Current);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_ResetItem_ReportsAffectedIndex()
    {
        // BindingList.ResetItem is an item-specific notification, not a list-wide reset.
        BindingList<Item> list = CreateList(3);
        CurrencyManager manager = GetManager(list);
        List<string> log = RecordEvents(manager);

        list.ResetItem(2);

        Assert.Equal(["Item:2", "List:ItemChanged:2"], log);
        Assert.Equal(0, manager.Position);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CurrencyManager_ItemChanged_ListReset_ReportsMinusOneAndKeepsPosition(bool useRefresh)
    {
        // A list-wide reset, either from the source list or from CurrencyManager.Refresh, is reported with
        // index -1 and keeps a still-valid position, re-announcing the current item.
        BindingList<Item> list = CreateList(3);
        CurrencyManager manager = GetManager(list);
        manager.Position = 2;
        List<string> log = RecordEvents(manager);

        if (useRefresh)
        {
            manager.Refresh();
        }
        else
        {
            list.ResetBindings();
        }

        Assert.Equal(["Current", "CurrentItem", "Item:-1", "List:Reset:-1"], log);
        Assert.Equal(2, manager.Position);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_ResetAfterSilentShrink_ClampsPosition()
    {
        // When the list shrinks without notifications, the next reset clamps the stale position to the last
        // item, raises PositionChanged, and only then reports the reset with index -1.
        BindingList<Item> list = CreateList(3);
        CurrencyManager manager = GetManager(list);
        manager.Position = 2;
        list.RaiseListChangedEvents = false;
        list.RemoveAt(2);
        list.RemoveAt(1);
        list.RaiseListChangedEvents = true;
        List<string> log = RecordEvents(manager);

        list.ResetBindings();

        Assert.Equal(["Current", "CurrentItem", "Position", "Item:-1", "List:Reset:-1"], log);
        Assert.Equal(0, manager.Position);
        Assert.Same(list[0], manager.Current);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_ResetOnEmptyList_ReportsMinusOne()
    {
        // A reset of an empty list still reports index -1 while the position stays at -1.
        BindingList<Item> list = [];
        CurrencyManager manager = GetManager(list);
        List<string> log = RecordEvents(manager);

        list.ResetBindings();

        Assert.Equal(["Item:-1", "List:Reset:-1"], log);
        Assert.Equal(-1, manager.Position);
    }

    [Theory]
    [InlineData(1, new[] { "Current", "CurrentItem", "Position", "Item:-1", "List:ItemAdded:0" })]
    [InlineData(2, new[] { "Current", "CurrentItem", "Item:-1", "Position", "List:ItemAdded:0" })]
    public void CurrencyManager_ItemChanged_InsertBeforeCurrent_ShiftsPositionAndReportsMinusOne(
        int position,
        string[] expectedLog)
    {
        // Inserting before the current item keeps the same current item by moving the position down,
        // and the insertion is reported as a reset (-1) rather than as the inserted index. When the current
        // item was last and stays last, PositionChanged is deferred until after the reset, and the reset
        // handler already observes the updated position.
        BindingList<Item> list = CreateList(3);
        CurrencyManager manager = GetManager(list);
        manager.Position = position;
        Item current = list[position];
        List<string> log = RecordEvents(manager);
        List<int> positionsSeenByItemChanged = [];
        manager.ItemChanged += (sender, e) => positionsSeenByItemChanged.Add(manager.Position);

        list.Insert(0, new Item("inserted"));

        Assert.Equal(expectedLog, log);
        Assert.Equal(position + 1, manager.Position);
        Assert.Equal([position + 1], positionsSeenByItemChanged);
        Assert.Same(current, manager.Current);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_AddAfterCurrent_ReportsMinusOneWithoutCurrencyChange()
    {
        // Appending after the current item reports a reset (-1) but does not move or re-announce the current item.
        BindingList<Item> list = CreateList(3);
        CurrencyManager manager = GetManager(list);
        List<string> log = RecordEvents(manager);

        list.Add(new Item("added"));

        Assert.Equal(["Item:-1", "List:ItemAdded:3"], log);
        Assert.Equal(0, manager.Position);
    }

    [Theory]
    [InlineData(1, 1, 1, new[] { "Current", "CurrentItem", "Item:-1", "List:ItemDeleted:1" })]
    [InlineData(2, 2, 1, new[] { "Current", "CurrentItem", "Position", "Item:-1", "List:ItemDeleted:2" })]
    [InlineData(2, 0, 1, new[] { "Current", "CurrentItem", "Position", "Item:-1", "List:ItemDeleted:0" })]
    [InlineData(0, 2, 0, new[] { "Item:-1", "List:ItemDeleted:2" })]
    public void CurrencyManager_ItemChanged_Delete_ReportsMinusOneAndAdjustsPosition(
        int position,
        int removeIndex,
        int expectedPosition,
        string[] expectedLog)
    {
        // Deleting the current item (in the middle or at the end), an item before it, or an item after it is
        // always reported as a reset (-1). The current item changes only when the current item itself is deleted.
        BindingList<Item> list = CreateList(3);
        CurrencyManager manager = GetManager(list);
        manager.Position = position;
        List<string> log = RecordEvents(manager);

        list.RemoveAt(removeIndex);

        Assert.Equal(expectedLog, log);
        Assert.Equal(expectedPosition, manager.Position);
        Assert.Same(list[expectedPosition], manager.Current);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_DeleteLastRemainingItem_ClearsCurrency()
    {
        // Removing the only item unbinds the manager: the position becomes -1 and every item notification
        // is a reset (-1), never a stale item index.
        BindingList<Item> list = CreateList(1);
        CurrencyManager manager = GetManager(list);
        List<string> log = RecordEvents(manager);

        list.RemoveAt(0);

        Assert.Equal(
            ["Position", "Item:-1", "Position", "Current", "CurrentItem", "Item:-1", "List:ItemDeleted:0"],
            log);
        Assert.Equal(-1, manager.Position);
        Assert.Equal(0, manager.Count);
    }

    [Theory]
    [InlineData(0, 0, 2, 2, true)]
    [InlineData(1, 0, 1, 0, true)]
    [InlineData(0, 1, 2, 0, false)]
    public void CurrencyManager_ItemChanged_ItemMoved_ReportsMinusOneAndFollowsCurrent(
        int position,
        int oldIndex,
        int newIndex,
        int expectedPosition,
        bool currencyChanges)
    {
        // A move is reported as a reset (-1). When the current item is moved, or an adjacent item is moved into
        // the current position, the position follows the current item and it is re-announced; an unrelated move
        // leaves the position unchanged. In every case the same item stays current.
        MovableBindingList list = new(CreateList(3));
        CurrencyManager manager = GetManager(list);
        manager.Position = position;
        Item current = list[position];
        List<string> log = RecordEvents(manager);

        list.Move(oldIndex, newIndex);

        List<string> expected = currencyChanges ? ["Current", "CurrentItem", "Position"] : [];
        expected.Add("Item:-1");
        expected.Add($"List:ItemMoved:{newIndex}");
        Assert.Equal(expected, log);
        Assert.Equal(expectedPosition, manager.Position);
        Assert.Same(current, manager.Current);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_MoveFromNegativeIndex_IsReportedAsAdd()
    {
        // A move whose old index is negative is translated into an ItemAdded notification for listeners.
        MovableBindingList list = new(CreateList(3));
        CurrencyManager manager = GetManager(list);
        list.RaiseListChangedEvents = false;
        list.Add(new Item("added"));
        list.RaiseListChangedEvents = true;
        List<string> log = RecordEvents(manager);

        list.RaiseMoved(newIndex: 3, oldIndex: -1);

        Assert.Equal(["Item:-1", "List:ItemAdded:3"], log);
        Assert.Equal(0, manager.Position);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_MoveToNegativeIndex_IsReportedAsDelete()
    {
        // A move whose new index is negative is translated into an ItemDeleted notification for the old index.
        MovableBindingList list = new(CreateList(3));
        CurrencyManager manager = GetManager(list);
        list.RaiseListChangedEvents = false;
        list.RemoveAt(2);
        list.RaiseListChangedEvents = true;
        List<string> log = RecordEvents(manager);

        list.RaiseMoved(newIndex: -1, oldIndex: 2);

        Assert.Equal(["Item:-1", "List:ItemDeleted:2"], log);
        Assert.Equal(0, manager.Position);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_CancelCurrentEdit_ReportsCurrentIndex()
    {
        // Cancelling an edit refreshes only the current item, reported with the current position.
        BindingList<Item> list = CreateList(3);
        CurrencyManager manager = GetManager(list);
        manager.Position = 1;
        List<string> log = RecordEvents(manager);

        manager.CancelCurrentEdit();

        Assert.Equal(["Item:1", "List:ItemChanged:1"], log);
        Assert.Equal(1, manager.Position);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_CancelCurrentEditOnEmptyList_RaisesNothing()
    {
        // With no items there is no current item to refresh, so no notification is raised.
        CurrencyManager manager = GetManager(new BindingList<Item>());
        List<string> log = RecordEvents(manager);

        manager.CancelCurrentEdit();

        Assert.Empty(log);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_NonNotifyingList_ReportsOnlyManagerInitiatedChanges()
    {
        // A plain array has no change notification, so mutating it is silent; only operations initiated through
        // the manager produce item-specific (CancelCurrentEdit) or reset (Refresh) notifications.
        Item[] array = [new("0"), new("1"), new("2")];
        CurrencyManager manager = GetManager(array);
        manager.Position = 1;
        List<string> log = RecordEvents(manager);

        array[1] = new Item("replaced");
        array[2].Name = "changed";
        Assert.Empty(log);

        manager.CancelCurrentEdit();
        Assert.Equal(["Item:1", "List:ItemChanged:1"], log);

        log.Clear();
        manager.Refresh();
        Assert.Equal(["Current", "CurrentItem", "Item:-1", "List:Reset:-1"], log);
        Assert.Same(array[1], manager.Current);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_RemoveHandler_StopsOnlyThatHandler()
    {
        // Removing one ItemChanged handler stops its notifications while other handlers and ListChanged continue.
        BindingList<Item> list = CreateList(3);
        CurrencyManager manager = GetManager(list);
        List<int> removedIndexes = [];
        List<int> keptIndexes = [];
        int listChangedCount = 0;
        ItemChangedEventHandler removed = (sender, e) =>
        {
            Assert.Same(manager, sender);
            removedIndexes.Add(e.Index);
        };

        manager.ItemChanged += removed;
        manager.ItemChanged += (sender, e) => keptIndexes.Add(e.Index);
        manager.ListChanged += (sender, e) => listChangedCount++;

        list.ResetItem(1);
        manager.ItemChanged -= removed;
        list.ResetItem(2);
        list.ResetBindings();

        Assert.Equal([1], removedIndexes);
        Assert.Equal([1, 2, -1], keptIndexes);
        Assert.Equal(3, listChangedCount);

        // Removing a handler that is no longer subscribed is a no-op.
        manager.ItemChanged -= removed;
        list.ResetItem(0);
        Assert.Equal([1], removedIndexes);
        Assert.Equal([1, 2, -1, 0], keptIndexes);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_HandlerThrows_RoutesToDataError()
    {
        // An exception thrown by an ItemChanged handler is reported through DataError instead of escaping,
        // and the ListChanged notification for the same change is still delivered.
        BindingList<Item> list = CreateList(3);
        CurrencyManager manager = GetManager(list);
        InvalidOperationException exception = new();
        List<Exception> dataErrors = [];
        List<string> log = [];
        manager.ItemChanged += (sender, e) =>
        {
            log.Add(FormattableString.Invariant($"Item:{e.Index}"));
            throw exception;
        };

        manager.DataError += (sender, e) => dataErrors.Add(e.Exception);
        manager.ListChanged += (sender, e) => log.Add(FormattableString.Invariant($"List:{e.ListChangedType}:{e.NewIndex}"));

        list.ResetItem(1);

        Assert.Equal([exception], dataErrors);
        Assert.Equal(["Item:1", "List:ItemChanged:1"], log);
        Assert.Equal(0, manager.Position);
    }

    [Fact]
    public void CurrencyManager_ItemChanged_RelatedListReplaced_ReportsResetAndIgnoresStaleList()
    {
        // A child manager bound through a parent's list property replaces its list when the parent position
        // changes. The replacement is reported as a reset (-1), and later changes to the replaced list are
        // no longer reported while changes to the new list are.
        Parent first = new(CreateList(2));
        Parent second = new(CreateList(1));
        BindingList<Parent> parents = [first, second];
        BindingContext context = [];
        BindingManagerBase parentManager = context[parents];
        CurrencyManager childManager = Assert.IsAssignableFrom<CurrencyManager>(context[parents, nameof(Parent.Children)]);
        Assert.Same(first.Children, childManager.List);
        List<string> log = RecordEvents(childManager);

        parentManager.Position = 1;

        Assert.Same(second.Children, childManager.List);
        // CurrentItemChanged is raised twice: once with CurrentChanged and once explicitly for the new list.
        Assert.Equal(["Item:-1", "List:Reset:-1", "Current", "CurrentItem", "CurrentItem"], log);
        Assert.Equal(0, childManager.Position);
        Assert.Same(second.Children[0], childManager.Current);

        log.Clear();
        first.Children.ResetItem(1);
        first.Children[0].Name = "stale";
        first.Children.Add(new Item("stale"));
        first.Children.ResetBindings();
        Assert.Empty(log);

        second.Children[0].Name = "changed";
        Assert.Equal(["CurrentItem", "Item:0", "List:ItemChanged:0"], log);
    }

    private static BindingList<Item> CreateList(int count)
    {
        BindingList<Item> list = [];
        for (int i = 0; i < count; i++)
        {
            list.Add(new Item(i.ToString()));
        }

        return list;
    }

    private static CurrencyManager GetManager(object dataSource) =>
        Assert.IsAssignableFrom<CurrencyManager>(new BindingContext()[dataSource]);

    private static List<string> RecordEvents(CurrencyManager manager)
    {
        List<string> log = [];
        manager.PositionChanged += (sender, e) => log.Add("Position");
        manager.CurrentChanged += (sender, e) => log.Add("Current");
        manager.CurrentItemChanged += (sender, e) => log.Add("CurrentItem");
        manager.ItemChanged += (sender, e) =>
        {
            Assert.Same(manager, sender);
            log.Add(FormattableString.Invariant($"Item:{e.Index}"));
        };

        manager.ListChanged += (sender, e) =>
        {
            Assert.Same(manager, sender);
            log.Add(FormattableString.Invariant($"List:{e.ListChangedType}:{e.NewIndex}"));
        };

        return log;
    }

    private class Item : INotifyPropertyChanged
    {
        private string _name;

        public Item(string name) => _name = name;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Name
        {
            get => _name;
            set
            {
                _name = value;
                OnPropertyChanged();
            }
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private class Parent
    {
        public Parent(BindingList<Item> children) => Children = children;

        public BindingList<Item> Children { get; }
    }

    private class MovableBindingList : BindingList<Item>
    {
        public MovableBindingList(IList<Item> items) : base(items)
        {
        }

        public void Move(int oldIndex, int newIndex)
        {
            RaiseListChangedEvents = false;
            Item item = this[oldIndex];
            RemoveAt(oldIndex);
            Insert(newIndex, item);
            RaiseListChangedEvents = true;
            RaiseMoved(newIndex, oldIndex);
        }

        public void RaiseMoved(int newIndex, int oldIndex) =>
            OnListChanged(new ListChangedEventArgs(ListChangedType.ItemMoved, newIndex, oldIndex));
    }
}
