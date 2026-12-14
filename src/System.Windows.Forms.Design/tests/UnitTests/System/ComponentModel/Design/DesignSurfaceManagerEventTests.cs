// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.ComponentModel.Design.Tests;

public class DesignSurfaceManagerEventTests
{
    // A manager that overrides the surface factory gets its derived surface back from CreateDesignSurface,
    // the factory receives the manager itself as the parent provider, and the creation notification carries
    // the manager as sender and that exact derived surface as its payload.
    [WinFormsFact]
    public void DesignSurfaceManager_CreateDesignSurface_DerivedFactory_ReturnsFactorySurfaceAndRaisesCreated()
    {
        using FactoryDesignSurfaceManager manager = new();
        List<(object? Sender, DesignSurface Surface)> created = [];
        manager.DesignSurfaceCreated += (sender, e) => created.Add((sender, e.Surface));

        using DesignSurface surface = manager.CreateDesignSurface();

        TestDesignSurface factorySurface = Assert.IsType<TestDesignSurface>(surface);
        Assert.Same(factorySurface, Assert.Single(manager.CreatedSurfaces));
        Assert.Same(manager, Assert.Single(manager.FactoryProviders));
        (object? sender, DesignSurface payload) = Assert.Single(created);
        Assert.Same(manager, sender);
        Assert.Same(factorySurface, payload);
    }

    // When a per-surface provider is supplied, the factory receives a merged provider rather than either
    // original: services resolve from the supplied provider first and fall back to the manager. The creation
    // notification still reports the factory's surface.
    [WinFormsFact]
    public void DesignSurfaceManager_CreateDesignSurface_WithProvider_FactoryReceivesMergedProvider()
    {
        using FactoryDesignSurfaceManager manager = new();
        ManagerOnlyService managerService = new();
        SharedService managerShared = new();
        manager.AddManagerService(typeof(ManagerOnlyService), managerService);
        manager.AddManagerService(typeof(SharedService), managerShared);

        using ServiceContainer surfaceProvider = new();
        SharedService surfaceShared = new();
        surfaceProvider.AddService(typeof(SharedService), surfaceShared);

        List<DesignSurface> created = [];
        manager.DesignSurfaceCreated += (sender, e) => created.Add(e.Surface);

        using DesignSurface surface = manager.CreateDesignSurface(surfaceProvider);

        IServiceProvider merged = Assert.Single(manager.FactoryProviders);
        Assert.NotSame(manager, merged);
        Assert.NotSame(surfaceProvider, merged);
        Assert.Same(surfaceShared, merged.GetService(typeof(SharedService)));
        Assert.Same(managerService, merged.GetService(typeof(ManagerOnlyService)));
        Assert.Same(surfaceShared, surface.GetService(typeof(SharedService)));
        Assert.Same(managerService, surface.GetService(typeof(ManagerOnlyService)));
        Assert.Throws<ArgumentNullException>("serviceType", () => merged.GetService(null!));
        Assert.Same(surface, Assert.Single(manager.CreatedSurfaces));
        Assert.Same(surface, Assert.Single(created));
    }

    // A null per-surface provider is rejected before the factory runs, so no surface is created and no
    // creation notification is raised.
    [WinFormsFact]
    public void DesignSurfaceManager_CreateDesignSurface_NullProvider_ThrowsWithoutCallingFactory()
    {
        using FactoryDesignSurfaceManager manager = new();
        int createdCount = 0;
        manager.DesignSurfaceCreated += (sender, e) => createdCount++;

        Assert.Throws<ArgumentNullException>("parentProvider", () => manager.CreateDesignSurface(null!));

        Assert.Empty(manager.FactoryProviders);
        Assert.Equal(0, createdCount);
    }

    // Activation notifications carry the previously active surface and the newly active surface in order:
    // nothing to A, A to B, then B to nothing. Re-activating the already active surface raises nothing.
    [WinFormsFact]
    public void DesignSurfaceManager_ActiveDesignSurfaceChanged_ReportsOldAndNewSurfaces()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface first = manager.CreateDesignSurface();
        using DesignSurface second = manager.CreateDesignSurface();
        List<(object? Sender, DesignSurface? Old, DesignSurface? New)> changes = [];
        manager.ActiveDesignSurfaceChanged += (sender, e) => changes.Add((sender, e.OldSurface, e.NewSurface));

        manager.ActiveDesignSurface = first;
        manager.ActiveDesignSurface = first;
        manager.ActiveDesignSurface = second;
        manager.ActiveDesignSurface = null;

        Assert.Equal(3, changes.Count);
        Assert.All(changes, change => Assert.Same(manager, change.Sender));
        Assert.Null(changes[0].Old);
        Assert.Same(first, changes[0].New);
        Assert.Same(first, changes[1].Old);
        Assert.Same(second, changes[1].New);
        Assert.Same(second, changes[2].Old);
        Assert.Null(changes[2].New);
    }

    // Activating a surface that the manager did not create first reports it as created and only then reports
    // the activation, with the same surface in both payloads.
    [WinFormsFact]
    public void DesignSurfaceManager_ActiveDesignSurface_UnregisteredSurface_RaisesCreatedBeforeActiveChanged()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface surface = new();
        List<string> events = [];
        manager.DesignSurfaceCreated += (sender, e) =>
        {
            Assert.Same(surface, e.Surface);
            events.Add("Created");
        };

        manager.ActiveDesignSurfaceChanged += (sender, e) =>
        {
            Assert.Null(e.OldSurface);
            Assert.Same(surface, e.NewSurface);
            events.Add("ActiveChanged");
        };

        manager.ActiveDesignSurface = surface;

        Assert.Equal<string>(["Created", "ActiveChanged"], events);
    }

    // Disposing a managed, inactive surface raises the disposal notification with the manager as sender and that
    // surface as payload. The manager's event service listens to the surface's Disposed event only until the
    // surface is disposed, so the surface no longer references it and a second Dispose does not repeat the
    // notification.
    [WinFormsFact]
    public void DesignSurfaceManager_DesignSurfaceDisposed_ReportsSurfaceOnceAndDetachesFromSurface()
    {
        using FactoryDesignSurfaceManager manager = new();
        object eventService = manager.GetService(typeof(IDesignerEventService))!;
        List<(object? Sender, DesignSurface Surface)> disposed = [];
        manager.DesignSurfaceDisposed += (sender, e) => disposed.Add((sender, e.Surface));
        DesignSurface surface = manager.CreateDesignSurface();
        Assert.Equal(1, CountDisposedHandlersTargeting(surface, eventService));

        surface.Dispose();

        Assert.Equal(0, CountDisposedHandlersTargeting(surface, eventService));
        surface.Dispose();

        (object? sender, DesignSurface payload) = Assert.Single(disposed);
        Assert.Same(manager, sender);
        Assert.Same(surface, payload);
        Assert.IsType<TestDesignSurface>(payload);
    }

    // Changing the active surface and changing the active surface's selection both raise the manager's
    // selection notification, with the manager as sender and an empty payload.
    [WinFormsFact]
    public void DesignSurfaceManager_SelectionChanged_RaisedForActivationAndActiveSelection()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        surface.BeginLoad(typeof(RootComponent));
        Assert.True(surface.IsLoaded);
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        ISelectionService selectionService = (ISelectionService)surface.GetService(typeof(ISelectionService))!;
        List<(object? Sender, EventArgs Args)> selectionChanges = [];
        manager.SelectionChanged += (sender, e) => selectionChanges.Add((sender, e));

        manager.ActiveDesignSurface = surface;
        Assert.Single(selectionChanges);

        selectionService.SetSelectedComponents(new[] { host.RootComponent });

        Assert.Equal(2, selectionChanges.Count);
        Assert.All(selectionChanges, change =>
        {
            Assert.Same(manager, change.Sender);
            Assert.Same(EventArgs.Empty, change.Args);
        });
    }

    // While a surface is active, the manager relays its selection service's notifications. Disposing that
    // surface removes the manager's subscription from the surface's selection service, so later notifications
    // from the same selection service no longer reach the manager.
    [WinFormsFact]
    public void DesignSurfaceManager_DisposeActiveSurface_DetachesSelectionSubscription()
    {
        using FactoryDesignSurfaceManager manager = new();
        TestDesignSurface surface = Assert.IsType<TestDesignSurface>(manager.CreateDesignSurface());
        TestSelectionService selectionService = surface.SelectionService;
        manager.ActiveDesignSurface = surface;
        Assert.Equal(1, selectionService.SubscriberCount);

        int selectionChanges = 0;
        manager.SelectionChanged += (sender, e) => selectionChanges++;
        selectionService.RaiseSelectionChanged();
        Assert.Equal(1, selectionChanges);

        surface.Dispose();

        Assert.Equal(0, selectionService.SubscriberCount);
        int changesAfterDispose = selectionChanges;
        selectionService.RaiseSelectionChanged();
        Assert.Equal(changesAfterDispose, selectionChanges);
    }

    // The manager also relays component changes to a selected component on the active surface. Disposal
    // detaches the manager before the surface unloads, so a component change or a selection change made
    // while the disposed surface is unloading (when its services are still available) no longer reaches the
    // manager.
    [WinFormsFact]
    public void DesignSurfaceManager_DisposeActiveSurface_DetachesComponentChangeAndSelectionBeforeUnload()
    {
        using DesignSurfaceManager manager = new();
        DesignSurface surface = manager.CreateDesignSurface();
        surface.BeginLoad(typeof(RootComponent));
        Assert.True(surface.IsLoaded);
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        IComponentChangeService changeService = (IComponentChangeService)surface.GetService(typeof(IComponentChangeService))!;
        ISelectionService selectionService = (ISelectionService)surface.GetService(typeof(ISelectionService))!;
        IComponent root = host.RootComponent;
        manager.ActiveDesignSurface = surface;
        selectionService.SetSelectedComponents(new[] { root });

        int selectionChanges = 0;
        manager.SelectionChanged += (sender, e) => selectionChanges++;
        changeService.OnComponentChanged(root, member: null, oldValue: null, newValue: null);
        Assert.Equal(1, selectionChanges);

        bool unloadingRaised = false;
        bool rootSelectedDuringUnload = false;
        bool rootSelectedAfterProbe = true;
        int changesBeforeProbe = -1;
        int changesAfterProbe = -1;
        surface.Unloading += (sender, e) =>
        {
            unloadingRaised = true;
            changesBeforeProbe = selectionChanges;
            rootSelectedDuringUnload = selectionService.GetComponentSelected(root);
            changeService.OnComponentChanged(root, member: null, oldValue: null, newValue: null);
            selectionService.SetSelectedComponents(Array.Empty<object>(), SelectionTypes.Replace);
            rootSelectedAfterProbe = selectionService.GetComponentSelected(root);
            changesAfterProbe = selectionChanges;
        };

        surface.Dispose();

        Assert.True(unloadingRaised);
        Assert.True(rootSelectedDuringUnload);
        Assert.False(rootSelectedAfterProbe);
        Assert.Equal(changesBeforeProbe, changesAfterProbe);
    }

    // While a surface is active, the manager listens to its designer host's component added, removed and
    // changed notifications and its transaction and load-complete notifications, so it can relay or hold back
    // selection notifications. Those subscriptions exist only while the surface is active, and disposing the
    // active surface removes all of them before the host unloads.
    [WinFormsFact]
    public void DesignSurfaceManager_DisposeActiveSurface_DetachesHostSubscriptionsBeforeUnload()
    {
        using DesignSurfaceManager manager = new();
        object eventService = manager.GetService(typeof(IDesignerEventService))!;
        DesignSurface surface = manager.CreateDesignSurface();
        surface.BeginLoad(typeof(RootComponent));
        Assert.True(surface.IsLoaded);
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        Assert.Same(host, surface.GetService(typeof(IComponentChangeService)));
        Assert.Equal(new HostHandlerCounts(0, 0, 0, 0, 0, 0), CountHostHandlersTargeting(host, eventService));

        manager.ActiveDesignSurface = surface;
        Assert.Equal(new HostHandlerCounts(1, 1, 1, 1, 1, 1), CountHostHandlersTargeting(host, eventService));

        HostHandlerCounts? handlersDuringUnload = null;
        surface.Unloading += (sender, e) => handlersDuringUnload = CountHostHandlersTargeting(host, eventService);

        surface.Dispose();

        Assert.Equal(new HostHandlerCounts(0, 0, 0, 0, 0, 0), handlersDuringUnload);
    }

    // An open transaction on the active surface makes the manager hold back the selection notification it raises
    // when a selected component changes. Disposing that surface mid-transaction makes the manager stop waiting
    // for the transaction: the held-back notification is released as the manager detaches, before the surface
    // starts unloading, and closing the transaction afterwards does not raise it again.
    [WinFormsFact]
    public void DesignSurfaceManager_DisposeActiveSurfaceInTransaction_ReleasesDeferredSelectionChange()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        surface.BeginLoad(typeof(RootComponent));
        Assert.True(surface.IsLoaded);
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        IComponentChangeService changeService = (IComponentChangeService)surface.GetService(typeof(IComponentChangeService))!;
        ISelectionService selectionService = (ISelectionService)surface.GetService(typeof(ISelectionService))!;
        IComponent root = host.RootComponent;
        manager.ActiveDesignSurface = surface;
        selectionService.SetSelectedComponents(new[] { root });
        int selectionChanges = 0;
        manager.SelectionChanged += (sender, e) => selectionChanges++;

        using DesignerTransaction transaction = host.CreateTransaction("Deferred selection");
        changeService.OnComponentChanged(root, member: null, oldValue: null, newValue: null);
        Assert.Equal(0, selectionChanges);

        int changesAtUnloading = -1;
        bool transactionOpenAtUnloading = false;
        surface.Unloading += (sender, e) =>
        {
            changesAtUnloading = selectionChanges;
            transactionOpenAtUnloading = host.InTransaction && !transaction.Committed && !transaction.Canceled;

            // Close the transaction while the host is still alive; the host expects none open when it unloads.
            transaction.Commit();
        };

        surface.Dispose();

        Assert.True(transactionOpenAtUnloading);
        Assert.True(transaction.Committed);
        Assert.Equal(1, changesAtUnloading);
        Assert.Equal(1, selectionChanges);
    }

    // Each manager event stays connected while any handler remains, stops delivering once its last handler
    // is removed, and delivers again after a handler is re-added.
    [WinFormsFact]
    public void DesignSurfaceManager_Events_RemovingLastHandlerStopsDeliveryAndResubscribingRestoresIt()
    {
        using DesignSurfaceManager manager = new();
        int created1 = 0, created2 = 0, disposed1 = 0, disposed2 = 0;
        int active1 = 0, active2 = 0, selection1 = 0, selection2 = 0;
        DesignSurfaceEventHandler createdHandler1 = (sender, e) => created1++;
        DesignSurfaceEventHandler createdHandler2 = (sender, e) => created2++;
        DesignSurfaceEventHandler disposedHandler1 = (sender, e) => disposed1++;
        DesignSurfaceEventHandler disposedHandler2 = (sender, e) => disposed2++;
        ActiveDesignSurfaceChangedEventHandler activeHandler1 = (sender, e) => active1++;
        ActiveDesignSurfaceChangedEventHandler activeHandler2 = (sender, e) => active2++;
        EventHandler selectionHandler1 = (sender, e) => selection1++;
        EventHandler selectionHandler2 = (sender, e) => selection2++;

        manager.DesignSurfaceCreated += createdHandler1;
        manager.DesignSurfaceCreated += createdHandler2;
        manager.DesignSurfaceDisposed += disposedHandler1;
        manager.DesignSurfaceDisposed += disposedHandler2;
        manager.ActiveDesignSurfaceChanged += activeHandler1;
        manager.ActiveDesignSurfaceChanged += activeHandler2;
        manager.SelectionChanged += selectionHandler1;
        manager.SelectionChanged += selectionHandler2;

        manager.DesignSurfaceCreated -= createdHandler1;
        manager.DesignSurfaceDisposed -= disposedHandler1;
        manager.ActiveDesignSurfaceChanged -= activeHandler1;
        manager.SelectionChanged -= selectionHandler1;
        DesignSurface first = manager.CreateDesignSurface();
        manager.ActiveDesignSurface = first;
        manager.ActiveDesignSurface = null;
        first.Dispose();

        Assert.Equal((0, 1), (created1, created2));
        Assert.Equal((0, 1), (disposed1, disposed2));
        Assert.Equal((0, 2), (active1, active2));
        Assert.Equal((0, 2), (selection1, selection2));

        manager.DesignSurfaceCreated -= createdHandler2;
        manager.DesignSurfaceDisposed -= disposedHandler2;
        manager.ActiveDesignSurfaceChanged -= activeHandler2;
        manager.SelectionChanged -= selectionHandler2;
        DesignSurface second = manager.CreateDesignSurface();
        manager.ActiveDesignSurface = second;
        manager.ActiveDesignSurface = null;
        second.Dispose();

        Assert.Equal((0, 1), (created1, created2));
        Assert.Equal((0, 1), (disposed1, disposed2));
        Assert.Equal((0, 2), (active1, active2));
        Assert.Equal((0, 2), (selection1, selection2));

        manager.DesignSurfaceCreated += createdHandler1;
        manager.DesignSurfaceDisposed += disposedHandler1;
        manager.ActiveDesignSurfaceChanged += activeHandler1;
        manager.SelectionChanged += selectionHandler1;
        DesignSurface third = manager.CreateDesignSurface();
        manager.ActiveDesignSurface = third;
        manager.ActiveDesignSurface = null;
        third.Dispose();

        Assert.Equal((1, 1), (created1, created2));
        Assert.Equal((1, 1), (disposed1, disposed2));
        Assert.Equal((2, 2), (active1, active2));
        Assert.Equal((2, 2), (selection1, selection2));
    }

    // After the manager is disposed, the derived factory is still used to create surfaces, but the manager no
    // longer provides its event service, so no creation notification is raised.
    [WinFormsFact]
    public void DesignSurfaceManager_Dispose_FactoryStillUsedButCreationIsNotReported()
    {
        FactoryDesignSurfaceManager manager = new();
        int createdCount = 0;
        manager.DesignSurfaceCreated += (sender, e) => createdCount++;

        manager.Dispose();
        using DesignSurface surface = manager.CreateDesignSurface();

        Assert.IsType<TestDesignSurface>(surface);
        Assert.Same(surface, Assert.Single(manager.CreatedSurfaces));
        Assert.Null(manager.GetService(typeof(IDesignerEventService)));
        Assert.Equal(0, createdCount);
    }

    private static int CountDisposedHandlersTargeting(DesignSurface surface, object target)
    {
        EventHandler? handlers = surface.TestAccessor.Dynamic.Disposed;
        return CountTargeting(handlers, target);
    }

    // The designer host keeps its event handlers in a private list that it clears when it is disposed, so this
    // must be read while the host is still alive.
    private static HostHandlerCounts CountHostHandlersTargeting(IDesignerHost host, object target)
    {
        dynamic accessor = host.TestAccessor.Dynamic;
        EventHandlerList events = accessor._events;
        object addedKey = accessor.s_eventComponentAdded;
        object removedKey = accessor.s_eventComponentRemoved;
        object changedKey = accessor.s_eventComponentChanged;
        object openedKey = accessor.s_eventTransactionOpened;
        object closedKey = accessor.s_eventTransactionClosed;
        object loadCompleteKey = accessor.s_eventLoadComplete;
        return new HostHandlerCounts(
            CountTargeting(events[addedKey], target),
            CountTargeting(events[removedKey], target),
            CountTargeting(events[changedKey], target),
            CountTargeting(events[openedKey], target),
            CountTargeting(events[closedKey], target),
            CountTargeting(events[loadCompleteKey], target));
    }

    private static int CountTargeting(Delegate? handlers, object target) =>
        handlers?.GetInvocationList().Count(handler => ReferenceEquals(handler.Target, target)) ?? 0;

    private readonly record struct HostHandlerCounts(
        int ComponentAdded,
        int ComponentRemoved,
        int ComponentChanged,
        int TransactionOpened,
        int TransactionClosed,
        int LoadComplete);

    private sealed class FactoryDesignSurfaceManager : DesignSurfaceManager
    {
        public List<IServiceProvider> FactoryProviders { get; } = [];

        public List<TestDesignSurface> CreatedSurfaces { get; } = [];

        public void AddManagerService(Type serviceType, object service) => ServiceContainer.AddService(serviceType, service);

        protected override DesignSurface CreateDesignSurfaceCore(IServiceProvider parentProvider)
        {
            FactoryProviders.Add(parentProvider);
            TestDesignSurface surface = new(parentProvider);
            CreatedSurfaces.Add(surface);
            return surface;
        }
    }

    // A derived surface that replaces its demand-created selection service with an observable double.
    private sealed class TestDesignSurface : DesignSurface
    {
        public TestDesignSurface(IServiceProvider parentProvider) : base(parentProvider)
        {
            ServiceContainer.RemoveService(typeof(ISelectionService));
            ServiceContainer.AddService(typeof(ISelectionService), SelectionService);
        }

        public TestSelectionService SelectionService { get; } = new();
    }

    private sealed class TestSelectionService : ISelectionService
    {
        private EventHandler? _selectionChanged;

        public int SubscriberCount => _selectionChanged?.GetInvocationList().Length ?? 0;

        public object? PrimarySelection => null;

        public int SelectionCount => 0;

        public event EventHandler? SelectionChanged
        {
            add => _selectionChanged += value;
            remove => _selectionChanged -= value;
        }

        public event EventHandler? SelectionChanging
        {
            add { }
            remove { }
        }

        public void RaiseSelectionChanged() => _selectionChanged?.Invoke(this, EventArgs.Empty);

        public bool GetComponentSelected(object component) => false;

        public ICollection GetSelectedComponents() => Array.Empty<object>();

        public void SetSelectedComponents(ICollection? components)
        {
        }

        public void SetSelectedComponents(ICollection? components, SelectionTypes selectionType)
        {
        }
    }

    private sealed class ManagerOnlyService;

    private sealed class SharedService;

    // A designable root with a minimal root designer. Unlike the Form designer, it installs no menu commands,
    // so activating the designer never queries the system clipboard to update paste status.
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
