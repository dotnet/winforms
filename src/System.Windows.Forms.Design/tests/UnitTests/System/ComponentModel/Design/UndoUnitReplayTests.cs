// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel.Design.Serialization;
using System.Reflection;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests that a closed <see cref="UndoEngine"/> undo unit replays the edits it recorded on a real design surface:
///  undo reverses component additions, removals, renames and property edits, and a second execution redoes them.
/// </summary>
public sealed class UndoUnitReplayTests : IDisposable
{
    private const string ComponentName = "component";

    private readonly ReplayDesignSurface _surface;
    private readonly IDesignerHost _host;
    private readonly TestComponent _component;
    private readonly RecordingUndoEngine _engine;

    public UndoUnitReplayTests()
    {
        _surface = new ReplayDesignSurface();
        _surface.BeginLoad(typeof(RootComponent));
        Assert.True(_surface.IsLoaded);

        _host = (IDesignerHost)_surface.GetService(typeof(IDesignerHost))!;
        _component = (TestComponent)_host.CreateComponent(typeof(TestComponent), ComponentName);
        _component.Value = "original";

        // Created after the fixture component so that only the edits made by each test are recorded.
        _engine = new RecordingUndoEngine(_surface);
    }

    public void Dispose()
    {
        _engine.Dispose();
        _surface.Dispose();
    }

    private IComponent? Find(string name) => _host.Container.Components[name];

    private object RecordInTransaction(Action edit)
    {
        using (DesignerTransaction transaction = _host.CreateTransaction("Recorded edit"))
        {
            edit();
            transaction.Commit();
        }

        object unit = Assert.Single(_engine.Added);
        Assert.False(_engine.IsEmpty(unit));
        return unit;
    }

    private static void SetProperty(object component, string propertyName, object? value) =>
        TypeDescriptor.GetProperties(component)[propertyName]!.SetValue(component, value);

    // Scenario: a closed unit that recorded a component being added destroys (removes and disposes) that component
    // on undo and recreates it with the same name and serialized property values on redo, alternating on every
    // execution.
    [WinFormsFact]
    public void UndoUnit_Undo_RecordedAdd_RemovesAndRestoresComponent()
    {
        object unit = RecordInTransaction(() => _host.Container.Add(new TestComponent { Value = "added value" }, "added"));
        TestComponent current = Assert.IsType<TestComponent>(Find("added"));

        for (int round = 0; round < 2; round++)
        {
            Assert.False(current.IsDisposed);
            _engine.Undo(unit);
            Assert.Null(Find("added"));
            Assert.True(current.IsDisposed);

            _engine.Undo(unit);
            current = Assert.IsType<TestComponent>(Find("added"));
            Assert.Equal("added value", current.Value);
        }

        Assert.Same(Find(ComponentName), _component);
    }

    // Scenario: a closed unit that recorded a component being removed recreates it with its name and
    // serialized property values on undo, and destroys (removes and disposes) the recreated instance on redo.
    [WinFormsFact]
    public void UndoUnit_Undo_RecordedRemove_RestoresAndRemovesComponent()
    {
        _component.Number = 42;
        object unit = RecordInTransaction(() => _host.DestroyComponent(_component));
        Assert.Null(Find(ComponentName));

        for (int round = 0; round < 2; round++)
        {
            _engine.Undo(unit);
            TestComponent restored = Assert.IsType<TestComponent>(Find(ComponentName));
            Assert.Equal("original", restored.Value);
            Assert.Equal(42, restored.Number);
            Assert.False(restored.IsDisposed);

            _engine.Undo(unit);
            Assert.Null(Find(ComponentName));
            Assert.True(restored.IsDisposed);
        }
    }

    // Scenario: a closed unit that recorded a rename gives the same component instance its original name back
    // on undo and re-applies the new name on redo.
    [WinFormsFact]
    public void UndoUnit_Undo_RecordedRename_RestoresAndReappliesName()
    {
        object unit = RecordInTransaction(() => _component.Site!.Name = "renamed");

        for (int round = 0; round < 2; round++)
        {
            _engine.Undo(unit);
            Assert.Equal(ComponentName, _component.Site!.Name);
            Assert.Same(_component, Find(ComponentName));
            Assert.Null(Find("renamed"));

            _engine.Undo(unit);
            Assert.Equal("renamed", _component.Site!.Name);
            Assert.Same(_component, Find("renamed"));
            Assert.Null(Find(ComponentName));
        }
    }

    // Scenario: a closed unit that recorded an edit of one property toggles only that property between its old
    // and new value. A different property changed afterwards, without undo tracking, keeps its value.
    [WinFormsFact]
    public void UndoUnit_Undo_RecordedMemberEdit_TogglesOnlyThatMember()
    {
        object unit = RecordInTransaction(() => SetProperty(_component, nameof(TestComponent.Value), "edited"));

        _engine.Enabled = false;
        SetProperty(_component, nameof(TestComponent.Number), 7);
        _engine.Enabled = true;

        for (int round = 0; round < 2; round++)
        {
            _engine.Undo(unit);
            Assert.Equal("original", _component.Value);
            Assert.Equal(7, _component.Number);

            _engine.Undo(unit);
            Assert.Equal("edited", _component.Value);
            Assert.Equal(7, _component.Number);
        }

        Assert.Single(_engine.Added);
    }

    // Scenario: one closed unit recorded two property edits where restoring the later one (Preset back to its
    // default) also overwrites the earlier one (Value). The unit must capture the redo state of every edit before
    // undoing any of them, so undo restores both original values and redo restores both edited values.
    [WinFormsFact]
    public void UndoUnit_Undo_DependentMemberEdits_CapturesRedoStateBeforeUndoing()
    {
        object unit = RecordInTransaction(() =>
        {
            SetProperty(_component, nameof(TestComponent.Value), "edited");
            SetProperty(_component, nameof(TestComponent.Preset), "custom");
        });

        Assert.Equal("edited", _component.Value);

        for (int round = 0; round < 2; round++)
        {
            _engine.Undo(unit);
            Assert.Equal("original", _component.Value);
            Assert.Equal(TestComponent.DefaultPreset, _component.Preset);

            _engine.Undo(unit);
            Assert.Equal("edited", _component.Value);
            Assert.Equal("custom", _component.Preset);
        }
    }

    // Scenario: a change notification without a member makes the unit snapshot the whole component, so undo
    // restores every serialized property that changed and redo applies them again.
    [WinFormsFact]
    public void UndoUnit_Undo_RecordedChangeWithoutMember_RestoresAllSerializedProperties()
    {
        IComponentChangeService changeService = (IComponentChangeService)_surface.GetService(typeof(IComponentChangeService))!;
        object unit = RecordInTransaction(() =>
        {
            changeService.OnComponentChanging(_component, member: null);
            _component.Value = "edited";
            _component.Number = 9;
            changeService.OnComponentChanged(_component, member: null, oldValue: null, newValue: null);
        });

        _engine.Undo(unit);
        Assert.Equal("original", _component.Value);
        Assert.Equal(0, _component.Number);

        _engine.Undo(unit);
        Assert.Equal("edited", _component.Value);
        Assert.Equal(9, _component.Number);
    }

    // Scenario: one closed unit that recorded an add, a property edit of the new component and then its rename
    // undoes them in reverse order, leaving no trace of the component, and redoes them in recorded order so the
    // component comes back under its final name with the edited value.
    [WinFormsFact]
    public void UndoUnit_Undo_RecordedAddEditRename_ReplaysInRecordedOrder()
    {
        object unit = RecordInTransaction(() =>
        {
            IComponent added = _host.CreateComponent(typeof(TestComponent), "added");
            SetProperty(added, nameof(TestComponent.Value), "edited");
            added.Site!.Name = "final";
        });

        int componentCount = _host.Container.Components.Count;

        _engine.Undo(unit);
        Assert.Null(Find("added"));
        Assert.Null(Find("final"));
        Assert.Equal(componentCount - 1, _host.Container.Components.Count);

        _engine.Undo(unit);
        Assert.Null(Find("added"));
        TestComponent restored = Assert.IsType<TestComponent>(Find("final"));
        Assert.Equal("edited", restored.Value);
        Assert.Equal(componentCount, _host.Container.Components.Count);
    }

    // Scenario: undo restores the selection that was current when the unit started recording, replacing
    // whatever the user selected afterwards.
    [WinFormsFact]
    public void UndoUnit_Undo_RestoresSelectionCapturedWhenUnitStarted()
    {
        ISelectionService selection = (ISelectionService)_surface.GetService(typeof(ISelectionService))!;
        selection.SetSelectedComponents(new[] { _component }, SelectionTypes.Replace);

        object unit = RecordInTransaction(() => SetProperty(_component, nameof(TestComponent.Value), "edited"));
        selection.SetSelectedComponents(new[] { _host.RootComponent }, SelectionTypes.Replace);

        _engine.Undo(unit);

        Assert.Same(_component, Assert.Single(selection.GetSelectedComponents()));
    }

    // Scenario: undoing a recorded rename or add after the target component has disappeared under its recorded
    // name is a harmless no-op rather than an error, and leaves the remaining components untouched.
    [WinFormsTheory]
    [BoolData]
    public void UndoUnit_Undo_RecordedTargetNoLongerPresent_IsNoOp(bool rename)
    {
        object unit = rename
            ? RecordInTransaction(() => _component.Site!.Name = "renamed")
            : RecordInTransaction(() => _host.Container.Add(new TestComponent(), "added"));

        _engine.Enabled = false;
        if (rename)
        {
            _component.Site!.Name = "moved";
        }
        else
        {
            _host.Container.Remove(Find("added"));
        }

        _engine.Enabled = true;
        string[] before = GetComponentNames();

        _engine.Undo(unit);

        Assert.Equal(before, GetComponentNames());
        Assert.False(_engine.UndoInProgress);
        Assert.False(_host.InTransaction);
    }

    // Scenario: a unit that recorded nothing reports IsEmpty before and after it is closed, and executing it
    // changes no components.
    [WinFormsFact]
    public void UndoUnit_EmptyUnit_StaysEmptyAndUndoChangesNothing()
    {
        object unit = _engine.CreateUnit("Empty");
        Assert.True(_engine.IsEmpty(unit));

        _engine.Close(unit);
        Assert.True(_engine.IsEmpty(unit));

        string[] before = GetComponentNames();
        _engine.Undo(unit);

        Assert.True(_engine.IsEmpty(unit));
        Assert.Equal(before, GetComponentNames());
        Assert.Equal("original", _component.Value);
        Assert.Empty(_engine.Added);
    }

    public static TheoryData<Type> RequiredServices() => new()
    {
        typeof(IDesignerHost),
        typeof(IComponentChangeService),
        typeof(ComponentSerializationService)
    };

    // Scenario: an undo engine cannot record anything without the designer host, component change service and
    // serialization service, so a provider missing any of them fails construction with an error naming it.
    [WinFormsTheory]
    [MemberData(nameof(RequiredServices))]
    public void UndoEngine_Ctor_MissingRequiredService_ThrowsInvalidOperationException(Type missingService)
    {
        FilteringServiceProvider provider = new(_surface, missingService);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => new RecordingUndoEngine(provider));

        Assert.Equal(string.Format(SR.UndoEngineMissingService, missingService.Name), exception.Message);
    }

    // Scenario: a null service provider is rejected up front.
    [WinFormsFact]
    public void UndoEngine_Ctor_NullProvider_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("provider", () => new RecordingUndoEngine(null!));
    }

    // Scenario: when the added component cannot be serialized for undo, the serialization error reaches the code
    // that added the component, and the unit records nothing, so it is discarded instead of reaching the undo stack.
    [WinFormsFact]
    public void UndoUnit_ComponentAdded_SerializationFails_PropagatesAndRecordsNothing()
    {
        InvalidOperationException failure = new("serialize failed");
        _surface.Serialization.SerializeFailure = failure;

        using (DesignerTransaction transaction = _host.CreateTransaction("Add"))
        {
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(
                () => _host.Container.Add(new TestComponent(), "added")));
            transaction.Commit();
        }

        Assert.Empty(_engine.Added);
        Assert.True(_engine.IsEmpty(Assert.Single(_engine.Discarded)));
    }

    // Scenario: when a component being removed cannot be serialized for undo, the serialization error reaches the
    // code that removed it and the component is not removed, so no edit is lost without an undo record.
    [WinFormsFact]
    public void UndoUnit_ComponentRemoving_SerializationFails_PropagatesAndKeepsComponent()
    {
        InvalidOperationException failure = new("serialize failed");
        _surface.Serialization.SerializeFailure = failure;

        using (DesignerTransaction transaction = _host.CreateTransaction("Remove"))
        {
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => _host.Container.Remove(_component)));
            transaction.Commit();
        }

        Assert.Same(_component, Find(ComponentName));
        Assert.NotNull(_component.Site);
        Assert.Empty(_engine.Added);
    }

    // Scenario: a TargetInvocationException while serializing a component being removed is tolerated. The removal
    // completes, but the unit has nothing to replay, so it is discarded and the removal cannot be undone.
    [WinFormsFact]
    public void UndoUnit_ComponentRemoving_TargetInvocationException_RemovesWithoutUndoRecord()
    {
        _surface.Serialization.SerializeFailure = new TargetInvocationException(new InvalidOperationException());

        using (DesignerTransaction transaction = _host.CreateTransaction("Remove"))
        {
            _host.Container.Remove(_component);
            transaction.Commit();
        }

        Assert.Null(Find(ComponentName));
        Assert.Null(_component.Site);
        Assert.Empty(_engine.Added);
        Assert.True(_engine.IsEmpty(Assert.Single(_engine.Discarded)));
    }

    // Scenario: if restoring a removed component fails while the unit is replayed, the error reaches the caller,
    // the component stays absent, and the engine is left with no undo or transaction in progress. The unit keeps
    // its direction, so executing it again once deserialization works restores the component.
    [WinFormsFact]
    public void UndoUnit_Undo_DeserializationFails_PropagatesAndCanBeRetried()
    {
        object unit = RecordInTransaction(() => _host.DestroyComponent(_component));
        InvalidOperationException failure = new("deserialize failed");
        _surface.Serialization.DeserializeToFailure = failure;

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => _engine.Undo(unit)));

        Assert.Null(Find(ComponentName));
        Assert.False(_engine.UndoInProgress);
        Assert.False(_host.InTransaction);

        _surface.Serialization.DeserializeToFailure = null;
        _engine.Undo(unit);

        TestComponent restored = Assert.IsType<TestComponent>(Find(ComponentName));
        Assert.Equal("original", restored.Value);
    }

    private string[] GetComponentNames() =>
        [.. _host.Container.Components.Cast<IComponent>().Select(c => c.Site!.Name!).Order()];

    private sealed class RecordingUndoEngine : UndoEngine
    {
        public RecordingUndoEngine(IServiceProvider provider) : base(provider)
        {
        }

        public List<object> Added { get; } = [];

        public List<object> Discarded { get; } = [];

        protected override void AddUndoUnit(UndoUnit unit) => Added.Add(unit);

        protected override void DiscardUndoUnit(UndoUnit unit) => Discarded.Add(unit);

        // UndoUnit is a protected nested type, so tests reach units only through these members.
        public object CreateUnit(string name) => new UndoUnit(this, name);

        public bool IsEmpty(object unit) => ((UndoUnit)unit).IsEmpty;

        public void Close(object unit) => ((UndoUnit)unit).Close();

        public void Undo(object unit) => ((UndoUnit)unit).Undo();
    }

    /// <summary>
    ///  Hides one service of an inner provider to simulate a host that lacks it.
    /// </summary>
    private sealed class FilteringServiceProvider(IServiceProvider inner, Type hiddenService) : IServiceProvider
    {
        public object? GetService(Type serviceType) => serviceType == hiddenService ? null : inner.GetService(serviceType);
    }

    /// <summary>
    ///  Delegates to the CodeDom serialization service, optionally failing serialization or deserialization.
    /// </summary>
    private sealed class FaultingSerializationService(ComponentSerializationService inner) : ComponentSerializationService
    {
        public Exception? SerializeFailure { get; set; }

        public Exception? DeserializeToFailure { get; set; }

        public override SerializationStore CreateStore() => inner.CreateStore();

        public override SerializationStore LoadStore(Stream stream) => inner.LoadStore(stream);

        public override ICollection Deserialize(SerializationStore store) => inner.Deserialize(store);

        public override ICollection Deserialize(SerializationStore store, IContainer container) =>
            inner.Deserialize(store, container);

        public override void DeserializeTo(SerializationStore store, IContainer container, bool validateRecycledTypes, bool applyDefaults)
        {
            if (DeserializeToFailure is not null)
            {
                throw DeserializeToFailure;
            }

            inner.DeserializeTo(store, container, validateRecycledTypes, applyDefaults);
        }

        public override void Serialize(SerializationStore store, object value)
        {
            if (SerializeFailure is not null)
            {
                throw SerializeFailure;
            }

            inner.Serialize(store, value);
        }

        public override void SerializeAbsolute(SerializationStore store, object value) => inner.SerializeAbsolute(store, value);

        public override void SerializeMember(SerializationStore store, object owningObject, MemberDescriptor member) =>
            inner.SerializeMember(store, owningObject, member);

        public override void SerializeMemberAbsolute(SerializationStore store, object owningObject, MemberDescriptor member) =>
            inner.SerializeMemberAbsolute(store, owningObject, member);
    }

    /// <summary>
    ///  Supplies the serialization service that <see cref="UndoEngine"/> requires.
    /// </summary>
    private sealed class ReplayDesignSurface : DesignSurface
    {
        public ReplayDesignSurface()
        {
            Serialization = new FaultingSerializationService(new CodeDomComponentSerializationService(ServiceContainer));
            ServiceContainer.AddService(typeof(ComponentSerializationService), Serialization);
        }

        public FaultingSerializationService Serialization { get; }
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

        public const string DefaultPreset = "default";

        private string _preset = DefaultPreset;

        [DefaultValue(0)]
        public int Number { get; set; }

        /// <summary>
        ///  Switching back to the default preset overwrites <see cref="Value"/>, so this property's edits depend on Value's.
        /// </summary>
        [DefaultValue(DefaultPreset)]
        public string Preset
        {
            get => _preset;
            set
            {
                bool selectsDefault = value == DefaultPreset && _preset != DefaultPreset;
                _preset = value;
                if (selectsDefault)
                {
                    Value = "from preset";
                }
            }
        }

        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }
}
