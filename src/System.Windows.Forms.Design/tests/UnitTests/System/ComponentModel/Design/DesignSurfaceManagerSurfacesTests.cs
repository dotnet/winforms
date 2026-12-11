// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.ComponentModel.Design.Tests;

public class DesignSurfaceManagerSurfacesTests
{
    // A new manager provides the designer event service but has not created or activated any surface yet.
    [WinFormsFact]
    public void DesignSurfaceManager_Ctor_Default_HasNoSurfacesAndNoActiveSurface()
    {
        using DesignSurfaceManager manager = new();

        IDesignerEventService eventService = GetEventService(manager);
        Assert.Same(eventService, manager.GetService(typeof(IDesignerEventService)));
        Assert.Null(eventService.ActiveDesigner);
        Assert.Empty(eventService.Designers);
        Assert.Null(manager.ActiveDesignSurface);
        Assert.Equal(0, manager.DesignSurfaces.Count);
        Assert.Empty(manager.DesignSurfaces);
    }

    // Each created surface gets its own designer host, container, selection service and root component, is
    // registered in creation order, and creating it does not make it the active surface.
    [WinFormsFact]
    public void DesignSurfaceManager_CreateDesignSurface_MultipleSurfaces_AreIndependentlyHostedAndRegisteredInOrder()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface first = manager.CreateDesignSurface();
        using DesignSurface second = manager.CreateDesignSurface();
        LoadSurface(first);
        LoadSurface(second);
        IComponent firstChild = GetHost(first).CreateComponent(typeof(Component), "firstChild");

        IDesignerEventService eventService = GetEventService(manager);
        Assert.NotSame(first, second);
        Assert.NotSame(GetHost(first), GetHost(second));
        Assert.NotSame(first.ComponentContainer, second.ComponentContainer);
        Assert.NotSame(GetHost(first).RootComponent, GetHost(second).RootComponent);
        Assert.NotSame(GetSelectionService(first), GetSelectionService(second));
        Assert.Contains(firstChild, first.ComponentContainer.Components.Cast<IComponent>());
        Assert.DoesNotContain(firstChild, second.ComponentContainer.Components.Cast<IComponent>());

        // The surfaces resolve the manager's single event service through their parent provider.
        Assert.Same(eventService, first.GetService(typeof(IDesignerEventService)));
        Assert.Same(eventService, second.GetService(typeof(IDesignerEventService)));

        Assert.Equal(new[] { first, second }, manager.DesignSurfaces.Cast<DesignSurface>());
        Assert.Same(first, manager.DesignSurfaces[0]);
        Assert.Same(second, manager.DesignSurfaces[1]);
        Assert.Equal(new[] { GetHost(first), GetHost(second) }, eventService.Designers.Cast<IDesignerHost>());
        Assert.Null(manager.ActiveDesignSurface);
        Assert.Null(eventService.ActiveDesigner);

        // Selecting in one surface does not change the other surface's selection.
        Select(first, firstChild);
        Assert.Same(firstChild, GetSelectionService(first).PrimarySelection);
        Assert.False(GetSelectionService(second).GetComponentSelected(firstChild));
    }

    // The surface collection is a read-only view over the registered surfaces: it supports indexed, enumerated
    // and copied access to the same surface instances, and rejects indexes outside the registered range.
    [WinFormsFact]
    public void DesignSurfaceManager_DesignSurfaces_ExposesSameSurfaceIdentitiesThroughCollectionMembers()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface first = manager.CreateDesignSurface();
        using DesignSurface second = manager.CreateDesignSurface();

        DesignSurfaceCollection surfaces = manager.DesignSurfaces;
        ICollection collection = surfaces;

        Assert.Equal(2, surfaces.Count);
        Assert.Equal(2, collection.Count);
        Assert.False(collection.IsSynchronized);
        Assert.Null(collection.SyncRoot);
        Assert.Throws<ArgumentOutOfRangeException>(() => surfaces[-1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => surfaces[2]);

        IEnumerator enumerator = surfaces.GetEnumerator();
        Assert.True(enumerator.MoveNext());
        Assert.Same(first, enumerator.Current);
        Assert.True(enumerator.MoveNext());
        Assert.Same(second, enumerator.Current);
        Assert.False(enumerator.MoveNext());
        enumerator.Reset();
        Assert.True(enumerator.MoveNext());
        Assert.Same(first, enumerator.Current);

        DesignSurface?[] typedArray = new DesignSurface?[3];
        surfaces.CopyTo(typedArray!, 1);
        Assert.Equal(new[] { null, first, second }, typedArray);

        object?[] objectArray = new object?[4];
        collection.CopyTo(objectArray, 2);
        Assert.Equal(new object?[] { null, null, first, second }, objectArray);
    }

    // Creating a surface with a null per-surface service provider is rejected before any surface is registered.
    [WinFormsFact]
    public void DesignSurfaceManager_CreateDesignSurface_NullServiceProvider_ThrowsArgumentNullException()
    {
        using DesignSurfaceManager manager = new();

        Assert.Throws<ArgumentNullException>("parentProvider", () => manager.CreateDesignSurface(null!));
        Assert.Equal(0, manager.DesignSurfaces.Count);
    }

    // A surface created with its own service provider sees that provider's services first and falls back to the
    // manager's services; other surfaces never see services that belong to a different surface's provider.
    [WinFormsFact]
    public void DesignSurfaceManager_CreateDesignSurface_WithServiceProvider_IsolatesSurfaceServicesAndFallsBackToManager()
    {
        SharedService managerShared = new();
        ManagerOnlyService managerOnly = new();
        using ServiceContainer managerParent = new();
        managerParent.AddService(managerShared);
        managerParent.AddService(managerOnly);

        SharedService firstShared = new();
        SurfaceOnlyService firstOnly = new();
        using ServiceContainer firstProvider = new();
        firstProvider.AddService(firstShared);
        firstProvider.AddService(firstOnly);

        SurfaceOnlyService secondOnly = new();
        using ServiceContainer secondProvider = new();
        secondProvider.AddService(secondOnly);

        using DesignSurfaceManager manager = new(managerParent);
        using DesignSurface first = manager.CreateDesignSurface(firstProvider);
        using DesignSurface second = manager.CreateDesignSurface(secondProvider);
        using DesignSurface third = manager.CreateDesignSurface();

        Assert.Same(firstShared, first.GetService(typeof(SharedService)));
        Assert.Same(firstOnly, first.GetService(typeof(SurfaceOnlyService)));
        Assert.Same(managerOnly, first.GetService(typeof(ManagerOnlyService)));

        Assert.Same(managerShared, second.GetService(typeof(SharedService)));
        Assert.Same(secondOnly, second.GetService(typeof(SurfaceOnlyService)));
        Assert.Same(managerOnly, second.GetService(typeof(ManagerOnlyService)));

        Assert.Same(managerShared, third.GetService(typeof(SharedService)));
        Assert.Null(third.GetService(typeof(SurfaceOnlyService)));
        Assert.Same(managerOnly, third.GetService(typeof(ManagerOnlyService)));

        IDesignerEventService eventService = GetEventService(manager);
        Assert.Same(eventService, first.GetService(typeof(IDesignerEventService)));
        Assert.Same(eventService, second.GetService(typeof(IDesignerEventService)));
        Assert.Equal(new[] { first, second, third }, manager.DesignSurfaces.Cast<DesignSurface>());
    }

    // Switching the active surface back and forth makes the event service report the matching designer host and
    // selection service, returns the same surface instances, and never registers a surface twice.
    [WinFormsFact]
    public void DesignSurfaceManager_ActiveDesignSurface_Switching_ChangesActiveDesignerAndKeepsSurfaceIdentities()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface first = manager.CreateDesignSurface();
        using DesignSurface second = manager.CreateDesignSurface();
        LoadSurface(first);
        LoadSurface(second);
        IDesignerEventService eventService = GetEventService(manager);

        manager.ActiveDesignSurface = first;
        AssertActive(manager, first);

        manager.ActiveDesignSurface = second;
        AssertActive(manager, second);

        manager.ActiveDesignSurface = first;
        AssertActive(manager, first);

        manager.ActiveDesignSurface = null;
        Assert.Null(manager.ActiveDesignSurface);
        Assert.Null(eventService.ActiveDesigner);
        Assert.Equal(new[] { first, second }, manager.DesignSurfaces.Cast<DesignSurface>());

        static void AssertActive(DesignSurfaceManager manager, DesignSurface expected)
        {
            IDesignerEventService eventService = GetEventService(manager);
            Assert.Same(expected, manager.ActiveDesignSurface);
            Assert.Same(GetHost(expected), eventService.ActiveDesigner);
            Assert.Same(GetSelectionService(expected), eventService.ActiveDesigner!.GetService(typeof(ISelectionService)));
            Assert.Equal(2, manager.DesignSurfaces.Count);
        }
    }

    // Only the active surface is the global selection source: activation itself publishes a selection change,
    // re-activating the same surface does not, and selection changes in inactive surfaces are never reported.
    [WinFormsFact]
    public void DesignSurfaceManager_ActiveDesignSurface_OnlyActiveSurfaceRaisesGlobalSelectionChanged()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface first = manager.CreateDesignSurface();
        using DesignSurface second = manager.CreateDesignSurface();
        LoadSurface(first);
        LoadSurface(second);
        IComponent firstChild = GetHost(first).CreateComponent(typeof(Component), "firstChild");
        IComponent secondChild = GetHost(second).CreateComponent(typeof(Component), "secondChild");

        int serviceCount = 0;
        int managerCount = 0;
        IDesignerEventService eventService = GetEventService(manager);
        eventService.SelectionChanged += (sender, e) =>
        {
            Assert.Same(eventService, sender);
            serviceCount++;
        };
        EventHandler managerHandler = (sender, e) =>
        {
            Assert.Same(manager, sender);
            managerCount++;
        };
        manager.SelectionChanged += managerHandler;

        manager.ActiveDesignSurface = first;
        AssertCounts(1);

        manager.ActiveDesignSurface = first;
        AssertCounts(1);

        Select(second, secondChild);
        AssertCounts(1);

        Select(first, firstChild);
        AssertCounts(2);

        manager.ActiveDesignSurface = second;
        AssertCounts(3);

        Select(first, GetHost(first).RootComponent);
        AssertCounts(3);

        Select(second, GetHost(second).RootComponent);
        AssertCounts(4);

        manager.ActiveDesignSurface = null;
        AssertCounts(5);

        Select(first, firstChild);
        Select(second, secondChild);
        AssertCounts(5);

        // After unsubscribing, the manager no longer relays selection changes while the service still does.
        manager.SelectionChanged -= managerHandler;
        manager.ActiveDesignSurface = first;
        Assert.Equal(6, serviceCount);
        Assert.Equal(5, managerCount);

        void AssertCounts(int expected)
        {
            Assert.Equal(expected, serviceCount);
            Assert.Equal(expected, managerCount);
        }
    }

    // Besides selection changes, adding a component to the active surface or changing a selected component in it
    // is a global selection change; the same edits in an inactive surface, or to unselected components, are not.
    [WinFormsFact]
    public void DesignSurfaceManager_ActiveDesignSurface_ComponentEditsOnlyFromActiveSurfaceRaiseGlobalSelectionChanged()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface first = manager.CreateDesignSurface();
        using DesignSurface second = manager.CreateDesignSurface();
        LoadSurface(first);
        LoadSurface(second);
        IComponent selected = GetHost(first).CreateComponent(typeof(Component), "selected");
        IComponent unselected = GetHost(first).CreateComponent(typeof(Component), "unselected");
        IComponent inactiveSelected = GetHost(second).CreateComponent(typeof(Component), "inactiveSelected");
        Select(first, selected);
        Select(second, inactiveSelected);

        manager.ActiveDesignSurface = first;
        int count = 0;
        GetEventService(manager).SelectionChanged += (sender, e) => count++;

        GetHost(second).CreateComponent(typeof(Component), "inactiveAdded");
        GetComponentChangeService(second).OnComponentChanged(inactiveSelected, member: null, oldValue: null, newValue: null);
        Assert.Equal(0, count);

        GetComponentChangeService(first).OnComponentChanged(unselected, member: null, oldValue: null, newValue: null);
        Assert.Equal(0, count);

        GetComponentChangeService(first).OnComponentChanged(selected, member: null, oldValue: null, newValue: null);
        Assert.Equal(1, count);

        IComponent added = GetHost(first).CreateComponent(typeof(Component), "activeAdded");
        Assert.Equal(2, count);

        GetHost(first).DestroyComponent(added);
        Assert.Equal(3, count);
    }

    // While the active surface is in a designer transaction, its selection changes are deferred and published as a
    // single global notification when the outermost transaction closes. The surface already has a selection before
    // activation, as a running designer would, so its selection service flushes its own deferred change while the
    // event service is still deferring and both are coalesced into one notification.
    [WinFormsFact]
    public void DesignSurfaceManager_ActiveDesignSurface_TransactionDefersGlobalSelectionChangedUntilLastTransactionCloses()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadSurface(surface);
        IDesignerHost host = GetHost(surface);
        IComponent child = host.CreateComponent(typeof(Component), "child");
        Select(surface, host.RootComponent);
        manager.ActiveDesignSurface = surface;
        int count = 0;
        GetEventService(manager).SelectionChanged += (sender, e) => count++;

        DesignerTransaction outer = host.CreateTransaction("outer");
        DesignerTransaction inner = host.CreateTransaction("inner");
        Select(surface, child);
        host.CreateComponent(typeof(Component), "addedInTransaction");
        Select(surface, host.RootComponent);
        Assert.Equal(0, count);

        inner.Commit();
        Assert.Equal(0, count);

        outer.Commit();
        Assert.Equal(1, count);

        Select(surface, child);
        Assert.Equal(2, count);
    }

    // Activating a surface that the manager did not create registers it, so it is returned by the surface
    // collection until it is disposed.
    [WinFormsFact]
    public void DesignSurfaceManager_ActiveDesignSurface_SetUnregisteredSurface_RegistersAndUnregistersOnDispose()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface created = manager.CreateDesignSurface();
        DesignSurface external = new();
        try
        {
            manager.ActiveDesignSurface = external;

            Assert.Same(external, manager.ActiveDesignSurface);
            Assert.Equal(new[] { created, external }, manager.DesignSurfaces.Cast<DesignSurface>());

            manager.ActiveDesignSurface = created;
            manager.ActiveDesignSurface = external;
            Assert.Equal(2, manager.DesignSurfaces.Count);
        }
        finally
        {
            external.Dispose();
        }

        Assert.Same(created, Assert.Single(manager.DesignSurfaces.Cast<DesignSurface>()));
        Assert.Null(manager.ActiveDesignSurface);
        Assert.Null(GetEventService(manager).ActiveDesigner);
    }

    // Disposing the active surface removes it from every view of the registered surfaces (including a collection
    // obtained earlier) and clears the active designer without raising an activation change during teardown, so no
    // stale host is reported as active. Clearing the active surface afterwards still tells listeners that the
    // disposed designer is no longer active, exactly once, and the next activation starts from no previous designer.
    [WinFormsFact]
    public void DesignSurfaceManager_DisposeActiveSurface_RemovesSurfaceAndClearsActiveDesigner()
    {
        using DesignSurfaceManager manager = new();
        DesignSurface first = manager.CreateDesignSurface();
        using DesignSurface second = manager.CreateDesignSurface();
        LoadSurface(first);
        LoadSurface(second);
        IDesignerHost firstHost = GetHost(first);
        IDesignerHost secondHost = GetHost(second);
        IDesignerEventService eventService = GetEventService(manager);
        DesignSurfaceCollection earlierCollection = manager.DesignSurfaces;
        manager.ActiveDesignSurface = first;
        int selectionCount = 0;
        eventService.SelectionChanged += (sender, e) => selectionCount++;
        List<ActiveDesignerEventArgs> activeChanges = [];
        eventService.ActiveDesignerChanged += (sender, e) => activeChanges.Add(e);
        int deactivatedCount = 0;
        firstHost.Deactivated += (sender, e) => deactivatedCount++;

        first.Dispose();

        Assert.Null(eventService.ActiveDesigner);
        Assert.Null(manager.ActiveDesignSurface);
        Assert.Empty(activeChanges);
        Assert.Equal(0, deactivatedCount);
        Assert.Equal(0, selectionCount);
        Assert.Same(second, Assert.Single(manager.DesignSurfaces.Cast<DesignSurface>()));
        Assert.Same(second, Assert.Single(earlierCollection.Cast<DesignSurface>()));
        Assert.DoesNotContain(firstHost, eventService.Designers.Cast<IDesignerHost>());

        // Disposing again does not change the registered surfaces or the active designer.
        first.Dispose();
        Assert.Same(second, Assert.Single(manager.DesignSurfaces.Cast<DesignSurface>()));
        Assert.Null(eventService.ActiveDesigner);
        Assert.Empty(activeChanges);

        manager.ActiveDesignSurface = null;
        ActiveDesignerEventArgs cleared = Assert.Single(activeChanges);
        Assert.Same(firstHost, cleared.OldDesigner);
        Assert.Null(cleared.NewDesigner);
        Assert.Null(eventService.ActiveDesigner);
        Assert.Equal(0, deactivatedCount);
        Assert.Equal(1, selectionCount);

        manager.ActiveDesignSurface = null;
        Assert.Single(activeChanges);
        Assert.Equal(1, selectionCount);

        manager.ActiveDesignSurface = second;
        Assert.Same(second, manager.ActiveDesignSurface);
        Assert.Same(secondHost, eventService.ActiveDesigner);
        Assert.Equal(2, activeChanges.Count);
        Assert.Null(activeChanges[1].OldDesigner);
        Assert.Same(secondHost, activeChanges[1].NewDesigner);
        Assert.Equal(2, selectionCount);

        Select(second, secondHost.RootComponent);
        Assert.Equal(3, selectionCount);
    }

    // After the active surface is disposed, activating another surface reports the disposed designer as the old
    // one, so listeners can release it, and the new surface becomes the only active selection source.
    [WinFormsFact]
    public void DesignSurfaceManager_DisposeActiveSurface_NextActivationReportsDisposedDesignerAsOld()
    {
        using DesignSurfaceManager manager = new();
        DesignSurface first = manager.CreateDesignSurface();
        using DesignSurface second = manager.CreateDesignSurface();
        LoadSurface(first);
        LoadSurface(second);
        IDesignerHost firstHost = GetHost(first);
        IDesignerHost secondHost = GetHost(second);
        IDesignerEventService eventService = GetEventService(manager);
        manager.ActiveDesignSurface = first;
        first.Dispose();
        int selectionCount = 0;
        eventService.SelectionChanged += (sender, e) => selectionCount++;
        List<ActiveDesignerEventArgs> activeChanges = [];
        eventService.ActiveDesignerChanged += (sender, e) => activeChanges.Add(e);

        manager.ActiveDesignSurface = second;

        ActiveDesignerEventArgs activation = Assert.Single(activeChanges);
        Assert.Same(firstHost, activation.OldDesigner);
        Assert.Same(secondHost, activation.NewDesigner);
        Assert.Same(second, manager.ActiveDesignSurface);
        Assert.Same(secondHost, eventService.ActiveDesigner);
        Assert.Equal(1, selectionCount);

        // Re-activating the same surface is a no-op once the disposed designer has been reported.
        manager.ActiveDesignSurface = second;
        Assert.Single(activeChanges);
        Assert.Equal(1, selectionCount);

        Select(second, secondHost.RootComponent);
        Assert.Equal(2, selectionCount);
    }

    // Disposing an inactive surface removes only that surface and leaves the active surface and its selection
    // source unchanged.
    [WinFormsFact]
    public void DesignSurfaceManager_DisposeInactiveSurface_RemovesOnlyThatSurface()
    {
        using DesignSurfaceManager manager = new();
        using DesignSurface first = manager.CreateDesignSurface();
        DesignSurface second = manager.CreateDesignSurface();
        using DesignSurface third = manager.CreateDesignSurface();
        LoadSurface(first);
        LoadSurface(second);
        LoadSurface(third);
        manager.ActiveDesignSurface = first;
        int count = 0;
        GetEventService(manager).SelectionChanged += (sender, e) => count++;

        second.Dispose();

        Assert.Same(first, manager.ActiveDesignSurface);
        Assert.Same(GetHost(first), GetEventService(manager).ActiveDesigner);
        Assert.Equal(new[] { first, third }, manager.DesignSurfaces.Cast<DesignSurface>());
        Assert.Equal(0, count);

        Select(first, GetHost(first).RootComponent);
        Assert.Equal(1, count);
    }

    // Disposing the manager releases its event service, so it no longer reports registered or active surfaces
    // and ignores later activation requests; disposing it again is harmless.
    [WinFormsFact]
    public void DesignSurfaceManager_Dispose_ClearsRegisteredAndActiveSurfaces()
    {
        DesignSurfaceManager manager = new();
        using DesignSurface first = manager.CreateDesignSurface();
        using DesignSurface second = manager.CreateDesignSurface();
        LoadSurface(first);
        manager.ActiveDesignSurface = first;

        manager.Dispose();

        Assert.Null(manager.GetService(typeof(IDesignerEventService)));
        Assert.Null(manager.ActiveDesignSurface);
        Assert.Equal(0, manager.DesignSurfaces.Count);

        manager.ActiveDesignSurface = second;
        Assert.Null(manager.ActiveDesignSurface);
        Assert.Equal(0, manager.DesignSurfaces.Count);

        manager.Dispose();
        Assert.Null(manager.GetService(typeof(IDesignerEventService)));
    }

    private static void LoadSurface(DesignSurface surface)
    {
        surface.BeginLoad(typeof(TestRootComponent));
        Assert.True(surface.IsLoaded);
        Assert.Empty(surface.LoadErrors);
    }

    private static void Select(DesignSurface surface, IComponent component) =>
        GetSelectionService(surface).SetSelectedComponents(new[] { component }, SelectionTypes.Replace);

    private static IDesignerEventService GetEventService(DesignSurfaceManager manager) =>
        Assert.IsAssignableFrom<IDesignerEventService>(manager.GetService(typeof(IDesignerEventService)));

    private static IDesignerHost GetHost(DesignSurface surface) =>
        Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));

    private static ISelectionService GetSelectionService(DesignSurface surface) =>
        Assert.IsAssignableFrom<ISelectionService>(surface.GetService(typeof(ISelectionService)));

    private static IComponentChangeService GetComponentChangeService(DesignSurface surface) =>
        Assert.IsAssignableFrom<IComponentChangeService>(surface.GetService(typeof(IComponentChangeService)));

    private sealed class SharedService { }

    private sealed class ManagerOnlyService { }

    private sealed class SurfaceOnlyService { }

    // A designable root with a minimal root designer. Unlike the Form designer, it installs no menu commands,
    // so activating the designer never queries the system clipboard to update paste status.
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component
    {
    }

    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
