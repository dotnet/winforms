// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design.Serialization;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests how <see cref="UndoEngine"/> turns component change notifications and designer host transactions
///  into undo units, and how executing an undo unit is reported and kept out of the recorded history.
/// </summary>
public sealed class UndoEngineUnitTrackingTests : IDisposable
{
    private const string ComponentName = "component";

    private readonly DesignSurface _surface;
    private readonly IDesignerHost _host;
    private readonly IComponentChangeService _changeService;
    private readonly RecordingUndoEngine _engine;
    private readonly TestComponent _component;

    public UndoEngineUnitTrackingTests()
    {
        _surface = new UndoDesignSurface();
        _surface.BeginLoad(typeof(RootComponent));
        Assert.True(_surface.IsLoaded);

        _host = (IDesignerHost)_surface.GetService(typeof(IDesignerHost))!;
        _changeService = (IComponentChangeService)_surface.GetService(typeof(IComponentChangeService))!;
        _component = (TestComponent)_host.CreateComponent(typeof(TestComponent), ComponentName);

        // Created after the fixture component so that only the edits made by each test are recorded.
        _engine = new RecordingUndoEngine(_surface);
    }

    public void Dispose()
    {
        _engine.Dispose();
        _surface.Dispose();
    }

    public enum UserEdit
    {
        Add,
        Change,
        Rename,
        Remove
    }

    public static TheoryData<UserEdit, string> UserEdit_TestData() => new()
    {
        { UserEdit.Add, string.Format(SR.UndoEngineComponentAdd1, nameof(TestComponent)) },
        { UserEdit.Change, string.Format(SR.UndoEngineComponentChange2, ComponentName, nameof(TestComponent.Value)) },
        { UserEdit.Remove, string.Format(SR.UndoEngineComponentRemove1, ComponentName) }
    };

    // Scenario: a single add, property change or removal made outside a transaction is a complete user edit.
    // The engine must create exactly one named primary unit for it and hand that unit to AddUndoUnit as soon
    // as the edit finishes, without discarding it.
    [WinFormsTheory]
    [MemberData(nameof(UserEdit_TestData))]
    public void UndoEngine_ComponentEdit_OutsideTransaction_AddsOneNamedPrimaryUnit(UserEdit edit, string expectedName)
    {
        Assert.True(_engine.Enabled);

        PerformEdit(edit);

        CreatedUnit created = Assert.Single(_engine.Created);
        Assert.Equal(expectedName, created.Name);
        Assert.True(created.Primary);
        Assert.Equal(expectedName, _engine.GetUnitName(created.Unit));
        Assert.False(_engine.IsUnitEmpty(created.Unit));
        Assert.Same(created.Unit, Assert.Single(_engine.Added));
        Assert.Empty(_engine.Discarded);
    }

    // Scenario: a rename outside a transaction has no completion notification of its own. The engine opens a
    // primary rename unit immediately, records the rename in it, keeps it pending, and closes it on the next
    // completed edit, which is recorded in that same unit rather than in a second one.
    [WinFormsFact]
    public void UndoEngine_Rename_OutsideTransaction_StaysOpenUntilNextCompletedEdit()
    {
        PerformEdit(UserEdit.Rename);

        CreatedUnit created = Assert.Single(_engine.Created);
        Assert.Equal(string.Format(SR.UndoEngineComponentRename, ComponentName, "renamed"), created.Name);
        Assert.True(created.Primary);
        Assert.False(_engine.IsUnitEmpty(created.Unit));
        Assert.Empty(_engine.Added);

        PerformEdit(UserEdit.Change, "after rename");

        Assert.Single(_engine.Created);
        Assert.Same(created.Unit, Assert.Single(_engine.Added));
        Assert.Empty(_engine.Discarded);
    }

    // Scenario: undo is disabled. Neither component edits nor host transactions may create, add or
    // discard undo units, so nothing reaches the undo stack.
    [WinFormsTheory]
    [InlineData(UserEdit.Add)]
    [InlineData(UserEdit.Change)]
    [InlineData(UserEdit.Rename)]
    [InlineData(UserEdit.Remove)]
    public void UndoEngine_ComponentEdit_Disabled_CreatesNoUnits(UserEdit edit)
    {
        _engine.Enabled = false;

        PerformEdit(edit);
        using (DesignerTransaction transaction = _host.CreateTransaction("Disabled transaction"))
        {
            PerformEdit(UserEdit.Change, "inside transaction");
            transaction.Commit();
        }

        Assert.Empty(_engine.Created);
        Assert.Empty(_engine.Added);
        Assert.Empty(_engine.Discarded);
    }

    // Scenario: re-enabling undo after it was disabled resumes tracking for subsequent edits only.
    [WinFormsFact]
    public void UndoEngine_Enabled_ReEnabled_TracksOnlySubsequentEdits()
    {
        _engine.Enabled = false;
        PerformEdit(UserEdit.Change, "ignored");
        Assert.Empty(_engine.Created);

        _engine.Enabled = true;
        PerformEdit(UserEdit.Change, "tracked");

        Assert.Single(_engine.Created);
        Assert.Single(_engine.Added);
        Assert.Empty(_engine.Discarded);
    }

    // Scenario: several edits made inside one committed host transaction form a single primary unit named
    // after the transaction. The unit is only added when the transaction commits, not after each edit.
    [WinFormsFact]
    public void UndoEngine_CommittedTransaction_GroupsEditsIntoOneUnitAddedOnCommit()
    {
        const string Description = "Grouped edit";
        DesignerTransaction transaction = _host.CreateTransaction(Description);

        PerformEdit(UserEdit.Change, "first");
        PerformEdit(UserEdit.Change, "second");
        PerformEdit(UserEdit.Add);

        CreatedUnit created = Assert.Single(_engine.Created);
        Assert.Equal(Description, created.Name);
        Assert.True(created.Primary);
        Assert.Empty(_engine.Added);

        transaction.Commit();

        Assert.Single(_engine.Created);
        Assert.Same(created.Unit, Assert.Single(_engine.Added));
        Assert.False(_engine.IsUnitEmpty(created.Unit));
        Assert.Empty(_engine.Discarded);
    }

    // Scenario: a transaction that recorded nothing produces an empty unit, whether it is committed or canceled.
    // The engine must pass it to DiscardUndoUnit rather than AddUndoUnit, so no no-op entry reaches the undo
    // stack, and must not execute it as an undo.
    [WinFormsTheory]
    [BoolData]
    public void UndoEngine_EmptyTransaction_DiscardsUnitWithoutUndo(bool commit)
    {
        using (DesignerTransaction transaction = _host.CreateTransaction("Empty"))
        {
            if (commit)
            {
                transaction.Commit();
            }
            else
            {
                transaction.Cancel();
            }
        }

        CreatedUnit created = Assert.Single(_engine.Created);
        Assert.True(_engine.IsUnitEmpty(created.Unit));
        Assert.Empty(_engine.Added);
        Assert.Same(created.Unit, Assert.Single(_engine.Discarded));
        _engine.Log.Should().Equal("Discard");
    }

    // Scenario: a canceled transaction that recorded edits is rolled back. The engine must execute its unit
    // as an undo (raising one Undoing/Undone pair) and then discard it, never adding it to the undo stack.
    [WinFormsFact]
    public void UndoEngine_CanceledTransaction_UndoesThenDiscardsUnit()
    {
        DesignerTransaction transaction = _host.CreateTransaction("Canceled edit");
        PerformEdit(UserEdit.Change, "canceled");
        CreatedUnit created = Assert.Single(_engine.Created);

        transaction.Cancel();

        _engine.Log.Should().Equal("Undoing:True", "Undone:False", "Discard");
        Assert.Single(_engine.Created);
        Assert.Empty(_engine.Added);
        Assert.Same(created.Unit, Assert.Single(_engine.Discarded));
    }

    // Scenario: transactions nested inside an outer transaction get their own non-primary units. Only the
    // outer primary unit is ever passed to AddUndoUnit; nested units are never added or discarded.
    [WinFormsFact]
    public void UndoEngine_NestedCommittedTransactions_AddOnlyOuterPrimaryUnit()
    {
        DesignerTransaction outer = _host.CreateTransaction("Outer");
        DesignerTransaction inner = _host.CreateTransaction("Inner");
        PerformEdit(UserEdit.Change, "nested");

        inner.Commit();
        Assert.Empty(_engine.Added);
        Assert.Empty(_engine.Discarded);

        outer.Commit();

        Assert.Equal(2, _engine.Created.Count);
        Assert.Equal("Outer", _engine.Created[0].Name);
        Assert.True(_engine.Created[0].Primary);
        Assert.Equal("Inner", _engine.Created[1].Name);
        Assert.False(_engine.Created[1].Primary);
        Assert.Same(_engine.Created[0].Unit, Assert.Single(_engine.Added));
        Assert.Empty(_engine.Discarded);
    }

    // Scenario: disabling undo while a transaction unit is already open only ignores new units. Edits made
    // before the transaction closes still finish recording in the open unit, which is added on commit.
    [WinFormsFact]
    public void UndoEngine_DisabledDuringOpenTransaction_FinishesRecordingOpenUnit()
    {
        DesignerTransaction transaction = _host.CreateTransaction("Open when disabled");
        _engine.Enabled = false;

        PerformEdit(UserEdit.Change, "still recorded");
        transaction.Commit();

        CreatedUnit created = Assert.Single(_engine.Created);
        Assert.False(_engine.IsUnitEmpty(created.Unit));
        Assert.Same(created.Unit, Assert.Single(_engine.Added));
        Assert.Empty(_engine.Discarded);
    }

    // Scenario: undoing and then redoing a recorded edit replays component changes through the change service.
    // Each execution must raise Undoing (with UndoInProgress set) before its replayed changes and Undone after
    // them, with the engine as sender, and must not record the replayed changes as new units.
    [WinFormsFact]
    public void UndoEngine_UndoAndRedo_RaisesPairedEventsAndRecordsNoNewUnits()
    {
        PerformEdit(UserEdit.Change, "edited");
        object unit = Assert.Single(_engine.Added);
        _engine.Log.Clear();

        _changeService.ComponentChanged += (sender, e) => _engine.Log.Add("Changed");
        Assert.False(_engine.UndoInProgress);

        for (int execution = 0; execution < 2; execution++)
        {
            _engine.Undo(unit);

            Assert.True(_engine.Log.Count > 2);
            Assert.Equal("Undoing:True", _engine.Log[0]);
            Assert.All(_engine.Log[1..^1], entry => Assert.Equal("Changed", entry));
            Assert.Equal("Undone:False", _engine.Log[^1]);
            Assert.False(_engine.UndoInProgress);
            _engine.Log.Clear();
        }

        Assert.Equal(4, _engine.EventSenders.Count);
        Assert.All(_engine.EventSenders, sender => Assert.Same(_engine, sender));
        Assert.Single(_engine.Created);
        Assert.Same(unit, Assert.Single(_engine.Added));
        Assert.Empty(_engine.Discarded);
    }

    // Scenario: any edit (add, change, rename or removal) performed by a unit while it executes, together with the
    // host transaction that Undo opens, runs with UndoInProgress set and is not recorded. Once the undo completes,
    // ordinary user edits are tracked again.
    [WinFormsTheory]
    [InlineData(UserEdit.Add)]
    [InlineData(UserEdit.Change)]
    [InlineData(UserEdit.Rename)]
    [InlineData(UserEdit.Remove)]
    public void UndoEngine_Undo_EditsDuringExecutionAreNotRecorded(UserEdit edit)
    {
        int notifications = 0;
        _changeService.ComponentAdded += (sender, e) => notifications++;
        _changeService.ComponentChanged += (sender, e) => notifications++;
        _changeService.ComponentRename += (sender, e) => notifications++;
        _changeService.ComponentRemoved += (sender, e) => notifications++;
        object unit = _engine.CreateProbeUnit(() => PerformEdit(edit, "replayed"));

        _engine.Undo(unit);

        _engine.GetProbeStates(unit).Should().Equal(true);
        Assert.True(notifications > 0);
        Assert.Empty(_engine.Created);
        Assert.Empty(_engine.Added);
        Assert.Empty(_engine.Discarded);

        PerformEdit(UserEdit.Add);

        Assert.Single(_engine.Created);
        Assert.Single(_engine.Added);
    }

    // Scenario: an undo executes while a user transaction is still recording. The host transaction that Undo
    // opens and closes must not close the pending user unit early; it is added exactly once, on the user's commit.
    [WinFormsFact]
    public void UndoEngine_UndoDuringOpenTransaction_DoesNotClosePendingUnit()
    {
        DesignerTransaction transaction = _host.CreateTransaction("Pending user edit");
        PerformEdit(UserEdit.Change, "pending");
        CreatedUnit created = Assert.Single(_engine.Created);

        _engine.Undo(_engine.CreateProbeUnit());

        Assert.Empty(_engine.Added);
        Assert.Empty(_engine.Discarded);
        Assert.True(_host.InTransaction);

        transaction.Commit();

        Assert.Single(_engine.Created);
        Assert.Same(created.Unit, Assert.Single(_engine.Added));
        Assert.Empty(_engine.Discarded);
    }

    // Scenario: one unit executes another during its undo. Undoing/Undone must be raised only once, for the
    // outermost execution, and UndoInProgress stays set until that outermost execution ends, including after
    // the inner execution returns.
    [WinFormsFact]
    public void UndoEngine_NestedUndo_RaisesOnlyOuterEventPair()
    {
        bool? inProgressAfterInner = null;
        object inner = _engine.CreateProbeUnit();
        object outer = _engine.CreateProbeUnit(() =>
        {
            _engine.Undo(inner);
            inProgressAfterInner = _engine.UndoInProgress;
        });

        _engine.Undo(outer);

        _engine.Log.Should().Equal("Undoing:True", "Undone:False");
        _engine.GetProbeStates(outer).Should().Equal(true);
        _engine.GetProbeStates(inner).Should().Equal(true);
        Assert.True(inProgressAfterInner);
        Assert.False(_engine.UndoInProgress);
    }

    // Scenario: the undo work throws. Undone must still be raised after Undoing, UndoInProgress must be cleared,
    // the exception must propagate, and later user edits must be tracked normally.
    [WinFormsFact]
    public void UndoEngine_UndoThrows_StillRaisesUndoneAndClearsUndoInProgress()
    {
        object unit = _engine.CreateProbeUnit(() => throw new InvalidOperationException("undo failed"));

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => _engine.Undo(unit));

        Assert.Equal("undo failed", exception.Message);
        _engine.Log.Should().Equal("Undoing:True", "Undone:False");
        Assert.False(_engine.UndoInProgress);
        Assert.Empty(_engine.Created);

        PerformEdit(UserEdit.Change, "after failure");
        Assert.Single(_engine.Added);
    }

    // Scenario: the undo work is rejected with a CheckoutException. The engine cancels the transaction it opened
    // for the undo, rethrows, still raises Undone, and does not record or discard any unit for the canceled work.
    [WinFormsFact]
    public void UndoEngine_UndoThrowsCheckoutException_CancelsTransactionAndRaisesUndone()
    {
        bool? committed = null;
        _host.TransactionClosed += (sender, e) => committed = e.TransactionCommitted;
        object unit = _engine.CreateProbeUnit(() =>
        {
            PerformEdit(UserEdit.Change, "checked out");
            throw CheckoutException.Canceled;
        });

        Assert.Same(CheckoutException.Canceled, Assert.Throws<CheckoutException>(() => _engine.Undo(unit)));

        Assert.False(committed);
        Assert.False(_host.InTransaction);
        _engine.Log.Should().Equal("Undoing:True", "Undone:False");
        Assert.False(_engine.UndoInProgress);
        Assert.Empty(_engine.Created);
        Assert.Empty(_engine.Added);
        Assert.Empty(_engine.Discarded);
    }

    private void PerformEdit(UserEdit edit, string value = "changed")
    {
        switch (edit)
        {
            case UserEdit.Add:
                _host.Container.Add(new TestComponent(), $"added{_host.Container.Components.Count}");
                break;
            case UserEdit.Change:
                TypeDescriptor.GetProperties(_component)[nameof(TestComponent.Value)]!.SetValue(_component, value);
                break;
            case UserEdit.Rename:
                _component.Site!.Name = "renamed";
                break;
            case UserEdit.Remove:
                _host.Container.Remove(_component);
                break;
        }
    }

    private readonly record struct CreatedUnit(string? Name, bool Primary, object Unit);

    private sealed class RecordingUndoEngine : UndoEngine
    {
        public RecordingUndoEngine(IServiceProvider provider) : base(provider)
        {
            Undoing += (sender, e) =>
            {
                EventSenders.Add(sender);
                Log.Add($"Undoing:{UndoInProgress}");
            };
            Undone += (sender, e) =>
            {
                EventSenders.Add(sender);
                Log.Add($"Undone:{UndoInProgress}");
            };
        }

        public List<CreatedUnit> Created { get; } = [];

        public List<object> Added { get; } = [];

        public List<object> Discarded { get; } = [];

        public List<string> Log { get; } = [];

        public List<object?> EventSenders { get; } = [];

        protected override UndoUnit CreateUndoUnit(string? name, bool primary)
        {
            UndoUnit unit = base.CreateUndoUnit(name, primary);
            Created.Add(new CreatedUnit(name, primary, unit));
            return unit;
        }

        protected override void AddUndoUnit(UndoUnit unit) => Added.Add(unit);

        protected override void DiscardUndoUnit(UndoUnit unit)
        {
            Discarded.Add(unit);
            Log.Add("Discard");
            base.DiscardUndoUnit(unit);
        }

        // UndoUnit is a protected nested type, so tests reach units only through these members.
        public string GetUnitName(object unit) => ((UndoUnit)unit).Name;

        public bool IsUnitEmpty(object unit) => ((UndoUnit)unit).IsEmpty;

        public void Undo(object unit) => ((UndoUnit)unit).Undo();

        public object CreateProbeUnit(Action? undoWork = null) => new ProbeUndoUnit(this, undoWork);

        public IReadOnlyList<bool> GetProbeStates(object unit) => ((ProbeUndoUnit)unit).UndoInProgressDuringUndoCore;

        /// <summary>
        ///  An undo unit whose undo work is supplied by the test and that records the engine state while it runs.
        /// </summary>
        private sealed class ProbeUndoUnit(UndoEngine engine, Action? undoWork) : UndoUnit(engine, "Probe")
        {
            public List<bool> UndoInProgressDuringUndoCore { get; } = [];

            protected override void UndoCore()
            {
                UndoInProgressDuringUndoCore.Add(UndoEngine.UndoInProgress);
                undoWork?.Invoke();
            }
        }
    }

    /// <summary>
    ///  Supplies the serialization service that <see cref="UndoEngine"/> requires.
    /// </summary>
    private sealed class UndoDesignSurface : DesignSurface
    {
        public UndoDesignSurface()
        {
            ServiceContainer.AddService(
                typeof(ComponentSerializationService),
                new CodeDomComponentSerializationService(ServiceContainer));
        }
    }

    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component
    {
    }

    private sealed class TestComponent : Component
    {
        public string? Value { get; set; }
    }
}
