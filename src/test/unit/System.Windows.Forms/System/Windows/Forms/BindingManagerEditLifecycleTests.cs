// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Windows.Forms.DataBinding.TestUtilities;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the current item and edit lifecycle without creating a window.
/// </summary>
public class BindingManagerEditLifecycleTests
{
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(1, 1)]
    public void CurrencyManager_Position_ClampsAndReportsCurrentItem(int requestedPosition, int expectedPosition)
    {
        // Setting the position commits the edit, but only a move notifies listeners of a new current row.
        EditableItem[] items = [new(), new(), new()];
        BindingContext context = [];
        CurrencyManager manager = Assert.IsType<CurrencyManager>(context[items]);
        Assert.Equal(0, manager.Position);
        Assert.Equal(items.Length, manager.Count);
        Assert.Same(items[0], manager.Current);

        const int StartingPosition = 1;
        manager.Position = StartingPosition;
        EditableItem previous = items[StartingPosition];
        Assert.True(previous.IsEditing);
        previous.Value = 42;
        List<(int Position, object? Current)> currentChanges = [];
        List<object?> currentItemChanges = [];
        List<(int Position, object? Current)> positionChanges = [];
        manager.CurrentChanged += (_, _) => currentChanges.Add((manager.Position, manager.Current));
        manager.CurrentItemChanged += (_, _) => currentItemChanges.Add(manager.Current);
        manager.PositionChanged += (_, _) => positionChanges.Add((manager.Position, manager.Current));

        manager.Position = requestedPosition;

        EditableItem expectedCurrent = items[expectedPosition];
        Assert.Equal(expectedPosition, manager.Position);
        Assert.Same(expectedCurrent, manager.Current);
        Assert.Equal(items.Length, manager.Count);
        Assert.Equal(42, previous.Value);
        Assert.False(previous.IsEditing);
        if (expectedPosition == StartingPosition)
        {
            Assert.Empty(currentChanges);
            Assert.Empty(currentItemChanges);
            Assert.Empty(positionChanges);
        }
        else
        {
            Assert.True(expectedCurrent.IsEditing);
            Assert.Equal((expectedPosition, expectedCurrent), Assert.Single(currentChanges));
            Assert.Same(expectedCurrent, Assert.Single(currentItemChanges));
            Assert.Equal((expectedPosition, expectedCurrent), Assert.Single(positionChanges));
        }
    }

    [Fact]
    public void CurrencyManager_EmptyList_HasNoCurrentItemUntilFirstAdd()
    {
        // Navigation and edits are safe with no rows; adding and removing the only row updates currency.
        BindingList<EditableItem> items = [];
        BindingContext context = [];
        CurrencyManager manager = Assert.IsType<CurrencyManager>(context[items]);
        Assert.Equal(-1, manager.Position);
        Assert.Equal(0, manager.Count);
        Assert.Throws<IndexOutOfRangeException>(() => manager.Current);

        manager.Position = 0;
        manager.EndCurrentEdit();
        manager.CancelCurrentEdit();
        manager.SuspendBinding();
        manager.ResumeBinding();
        Assert.Equal(-1, manager.Position);
        Assert.True(manager.IsBindingSuspended);

        manager.AddNew();

        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Same(Assert.Single(items), manager.Current);
        Assert.False(manager.IsBindingSuspended);

        manager.RemoveAt(manager.Position);

        Assert.Empty(items);
        Assert.Equal(0, manager.Count);
        Assert.Equal(-1, manager.Position);
        Assert.Throws<IndexOutOfRangeException>(() => manager.Current);
        Assert.Throws<ArgumentOutOfRangeException>(() => manager.RemoveAt(0));
    }

    [Fact]
    public void CurrencyManager_MutableList_SupportsRemoveButNotAdd()
    {
        // A mutable list without IBindingList can remove an item but cannot add through the manager.
        EditableItem item = new();
        List<EditableItem> items = [item, new()];
        BindingContext context = [];
        CurrencyManager manager = Assert.IsType<CurrencyManager>(context[items]);

        Assert.Throws<NotSupportedException>(manager.AddNew);
        Assert.Equal(2, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Same(item, manager.Current);

        manager.RemoveAt(1);

        Assert.Same(item, Assert.Single(items));
        Assert.Equal(1, manager.Count);
        Assert.Same(item, manager.Current);
    }

    [Fact]
    public void CurrencyManager_SuspendAndResumeBinding_RebindsToFirstItem()
    {
        // Suspending disconnects an active binding; resuming reads the latest value from the first row.
        EditableItem first = new() { Value = 10 };
        EditableItem second = new() { Value = 20 };
        BindingList<EditableItem> items = [first, second];
        using BindableTarget target = new();
        CurrencyManager manager = Assert.IsType<CurrencyManager>(target.BindingContext[items]);
        Binding binding = target.DataBindings.Add(nameof(target.Value), items, nameof(EditableItem.Value));
        manager.Position = 1;
        Assert.True(binding.IsBinding);
        Assert.Equal(20, target.Value);

        manager.SuspendBinding();

        Assert.True(manager.IsBindingSuspended);
        Assert.False(binding.IsBinding);
        Assert.Equal(-1, manager.Position);
        Assert.Equal(2, manager.Count);
        Assert.Equal(0, target.Value);
        first.Value = 30;
        second.Value = 40;
        items.ResetItem(1);
        Assert.Equal(0, target.Value);

        manager.ResumeBinding();

        Assert.False(manager.IsBindingSuspended);
        Assert.True(binding.IsBinding);
        Assert.Equal(0, manager.Position);
        Assert.Same(first, manager.Current);
        Assert.Equal(first.Value, target.Value);
    }

    [Fact]
    public void CurrencyManager_CancelCurrentEdit_RestoresAndNotifiesCurrentItem()
    {
        // Canceling an existing row restores the edit and refreshes the binding without moving currency.
        EditableItem first = new() { Value = 10 };
        EditableItem second = new() { Value = 20 };
        List<EditableItem> items = [first, second];
        using BindableTarget target = new();
        CurrencyManager manager = Assert.IsType<CurrencyManager>(target.BindingContext[items]);
        target.DataBindings.Add(nameof(target.Value), items, nameof(EditableItem.Value));
        manager.Position = 1;
        Assert.True(second.IsEditing);
        Assert.Equal(20, target.Value);
        second.Value = target.Value = 42;
        List<int> changedIndices = [];
        manager.ItemChanged += (_, e) => changedIndices.Add(e.Index);

        manager.CancelCurrentEdit();

        Assert.False(second.IsEditing);
        Assert.Equal(20, second.Value);
        Assert.Equal(20, target.Value);
        Assert.Equal(10, first.Value);
        Assert.Equal(2, manager.Count);
        Assert.Equal(1, manager.Position);
        Assert.Same(second, manager.Current);
        Assert.Equal(1, Assert.Single(changedIndices));
    }

    [Fact]
    public void CurrencyManager_CancelCurrentEdit_RemovesPendingNewItem()
    {
        // Canceling an added row rolls back its values and removes it from the underlying list.
        EditableItem existing = new();
        EditableItem pending = new() { Value = 10 };
        BindingList<EditableItem> items = [existing];
        items.AddingNew += (_, e) => e.NewObject = pending;
        BindingContext context = [];
        CurrencyManager manager = Assert.IsType<CurrencyManager>(context[items]);

        manager.AddNew();

        Assert.Equal(2, manager.Count);
        Assert.Equal(1, manager.Position);
        Assert.Same(pending, manager.Current);
        Assert.True(pending.IsEditing);
        pending.Value = 42;

        manager.CancelCurrentEdit();

        Assert.False(pending.IsEditing);
        Assert.Equal(10, pending.Value);
        Assert.Same(existing, Assert.Single(items));
        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Same(existing, manager.Current);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EndCurrentEdit_CommitsOnlyWhenBindingAcceptsUpdate(bool useList, bool cancel)
    {
        // The manager must not finalize the item or a pending addition when the binding rejects the update.
        EditableItem item = new() { Value = 10 };
        BindingList<EditableItem> items = [];
        object source = useList ? items : item;
        using BindableTarget target = new();
        BindingManagerBase manager = target.BindingContext[source];
        if (useList)
        {
            items.AddingNew += (_, e) => e.NewObject = item;
            manager.AddNew();
        }
        else
        {
            item.BeginEdit();
        }

        Binding binding = target.DataBindings.Add(nameof(target.Value), source, nameof(EditableItem.Value), formattingEnabled: true);
        Assert.True(binding.IsBinding);
        Assert.Same(item, manager.Current);
        Assert.True(item.IsEditing);
        Assert.Equal(10, target.Value);
        List<BindingCompleteState> completedUpdates = [];
        binding.BindingComplete += (_, e) =>
        {
            if (e.BindingCompleteContext == BindingCompleteContext.DataSourceUpdate)
            {
                completedUpdates.Add(e.BindingCompleteState);
                e.Cancel = cancel;
            }
        };
        target.Value = 42;

        manager.EndCurrentEdit();

        Assert.Equal(BindingCompleteState.Success, Assert.Single(completedUpdates));
        Assert.Equal(cancel, item.IsEditing);
        if (!cancel)
        {
            Assert.Equal(42, item.Value);
        }

        if (useList)
        {
            Assert.Same(item, Assert.Single(items));
            Assert.Equal(0, manager.Position);
            Assert.Same(item, manager.Current);

            ((ICancelAddNew)items).CancelNew(0);
            Assert.Equal(cancel ? 0 : 1, manager.Count);
        }
    }

    [Fact]
    public void PropertyManager_SourcePropertyChanged_ReportsNewCurrentItem()
    {
        // Replacing a bound property changes the current object but cannot change the property's position.
        EditableItem original = new();
        EditableItem replacement = new();
        replacement.BeginEdit();
        replacement.Value = 42;
        PropertySource source = new(original);
        BindingContext context = [];
        PropertyManager manager = Assert.IsAssignableFrom<PropertyManager>(context[source, nameof(source.Item)]);
        Assert.Same(original, manager.Current);
        List<object?> currentChanges = [];
        List<object?> itemChanges = [];
        int positionChanges = 0;
        manager.CurrentChanged += (_, _) => currentChanges.Add(manager.Current);
        manager.CurrentItemChanged += (_, _) => itemChanges.Add(manager.Current);
        manager.PositionChanged += (_, _) => positionChanges++;

        source.Item = replacement;
        manager.Position = 1;

        Assert.Same(replacement, manager.Current);
        Assert.False(replacement.IsEditing);
        Assert.Equal(42, replacement.Value);
        Assert.Equal(1, manager.Count);
        Assert.Equal(0, manager.Position);
        Assert.Same(replacement, Assert.Single(currentChanges));
        Assert.Same(replacement, Assert.Single(itemChanges));
        Assert.Equal(0, positionChanges);
    }

    /// <summary>
    ///  A data item that can commit or roll back an edit to its value.
    /// </summary>
    private sealed class EditableItem : IEditableObject
    {
        private int? _originalValue;

        public int Value { get; set; }

        public bool IsEditing => _originalValue.HasValue;

        public void BeginEdit() => _originalValue ??= Value;

        public void EndEdit() => _originalValue = null;

        public void CancelEdit()
        {
            if (_originalValue is int value)
            {
                Value = value;
                _originalValue = null;
            }
        }
    }

    /// <summary>
    ///  A windowless binding target with a writable value.
    /// </summary>
    private sealed class BindableTarget : Component, IBindableComponent
    {
        public BindableTarget() => DataBindings = new ControlBindingsCollection(this);

        public ControlBindingsCollection DataBindings { get; }

        public BindingContext BindingContext { get; set; } = [];

        BindingContext? IBindableComponent.BindingContext
        {
            get => BindingContext;
            set => BindingContext = value ?? throw new ArgumentNullException(nameof(value));
        }

        public int Value { get; set; }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DataBindings.Clear();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///  A data source that notifies bindings when its item is replaced.
    /// </summary>
    private sealed class PropertySource(EditableItem item) : ViewModelBase
    {
        private EditableItem _item = item;

        public EditableItem Item
        {
            get => _item;
            set => SetProperty(ref _item, value);
        }
    }
}
