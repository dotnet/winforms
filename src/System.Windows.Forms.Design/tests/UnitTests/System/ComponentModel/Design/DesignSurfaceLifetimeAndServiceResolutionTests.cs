// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design.Serialization;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Covers how a loaded <see cref="DesignSurface"/> releases its host, designers and components when disposed,
///  and how services resolve between the surface's own service container and a parent service provider.
/// </summary>
public class DesignSurfaceLifetimeAndServiceResolutionTests
{
    [WinFormsFact]
    public void Dispose_LoadedSurface_ReleasesDesignersAndComponentsInOrder()
    {
        // Scenario: disposing a surface that has a loaded root and a child component raises Disposed first,
        // then unloads by disposing each non-root designer and component before the root ones, and finally
        // leaves the container empty with every site cleared.
        List<string> log = [];
        using SubDesignSurface surface = new(typeof(TrackedRootComponent));
        IDesignerHost host = (IDesignerHost)surface.ComponentContainer;
        TrackedRootComponent root = (TrackedRootComponent)host.RootComponent;
        TrackedChildComponent child = (TrackedChildComponent)host.CreateComponent(typeof(TrackedChildComponent), "child");
        TrackingRootDesigner rootDesigner = (TrackingRootDesigner)host.GetDesigner(root)!;
        TrackingDesigner childDesigner = (TrackingDesigner)host.GetDesigner(child)!;
        root.Log = log;
        child.Log = log;
        rootDesigner.Log = log;
        childDesigner.Log = log;
        surface.Disposed += (sender, e) => log.Add("surface disposed");
        surface.Unloading += (sender, e) => log.Add("unloading");
        surface.Unloaded += (sender, e) => log.Add("unloaded");
        surface.IsLoaded.Should().BeTrue();
        host.Container.Components.Count.Should().Be(2);

        surface.Dispose();

        log.Should().Equal(
            "surface disposed",
            "unloading",
            "child designer disposed",
            "child component disposed",
            "root designer disposed",
            "root component disposed",
            "unloaded");
        root.Site.Should().BeNull();
        child.Site.Should().BeNull();
        host.Container.Components.Count.Should().Be(0);
        host.RootComponent.Should().BeNull();
        surface.IsLoaded.Should().BeFalse();
    }

    [WinFormsFact]
    public void Dispose_LoadedSurfaceWithComponentThatKeepsItsSite_UnsitesItBeforeUnloaded()
    {
        // Scenario: a component whose Dispose does not remove itself from its container is still unsited and
        // removed by the unload, and this has happened by the time Unloaded is raised.
        using SubDesignSurface surface = new(typeof(TrackedRootComponent));
        IDesignerHost host = (IDesignerHost)surface.ComponentContainer;
        SiteKeepingComponent child = (SiteKeepingComponent)host.CreateComponent(typeof(SiteKeepingComponent), "child");
        ISite? siteDuringUnloaded = child.Site;
        int componentCountDuringUnloaded = -1;
        surface.Unloaded += (sender, e) =>
        {
            siteDuringUnloaded = child.Site;
            componentCountDuringUnloaded = host.Container.Components.Count;
        };

        surface.Dispose();

        child.DisposeCount.Should().Be(1);
        siteDuringUnloaded.Should().BeNull();
        componentCountDuringUnloaded.Should().Be(0);
    }

    [WinFormsFact]
    public void Dispose_LoadedSurface_RaisesDisposedWhileHostAndServicesAreStillAvailable()
    {
        // Scenario: Disposed is raised before teardown so listeners can still query the surface's services
        // to detach; at that moment the host, root component and designer are still alive.
        using SubDesignSurface surface = new(typeof(TrackedRootComponent));
        IComponent root = ((IDesignerHost)surface.ComponentContainer).RootComponent;
        bool rootDisposedDuringHandler = true;
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            sender.Should().BeSameAs(surface);
            e.Should().BeSameAs(EventArgs.Empty);
            IDesignerHost hostInHandler = surface.GetService(typeof(IDesignerHost)).Should().BeAssignableTo<IDesignerHost>().Subject;
            hostInHandler.RootComponent.Should().BeSameAs(root);
            hostInHandler.GetDesigner(root).Should().BeOfType<TrackingRootDesigner>();
            surface.GetService(typeof(DesignSurface)).Should().BeSameAs(surface);
            surface.ComponentContainer.Components.Count.Should().Be(1);
            rootDisposedDuringHandler = ((TrackedRootComponent)root).IsDisposed;
            callCount++;
        };
        surface.Disposed += handler;

        surface.Dispose();
        surface.Disposed -= handler;

        callCount.Should().Be(1);
        rootDisposedDuringHandler.Should().BeFalse();
        ((TrackedRootComponent)root).IsDisposed.Should().BeTrue();
    }

    [WinFormsFact]
    public void Dispose_LoadedSurfaceDisposedAgain_DoesNotReleaseComponentsOrUnloadAgain()
    {
        // Scenario: repeated disposal is tolerated. It raises Disposed again (existing contract) but must not
        // dispose components or designers a second time or raise another unload cycle.
        List<string> log = [];
        using SubDesignSurface surface = new(typeof(TrackedRootComponent));
        IDesignerHost host = (IDesignerHost)surface.ComponentContainer;
        TrackedRootComponent root = (TrackedRootComponent)host.RootComponent;
        TrackedChildComponent child = (TrackedChildComponent)host.CreateComponent(typeof(TrackedChildComponent), "child");
        root.Log = log;
        child.Log = log;
        ((TrackingRootDesigner)host.GetDesigner(root)!).Log = log;
        ((TrackingDesigner)host.GetDesigner(child)!).Log = log;
        int disposedCount = 0;
        surface.Disposed += (sender, e) => disposedCount++;
        surface.Unloading += (sender, e) => log.Add("unloading");
        surface.Unloaded += (sender, e) => log.Add("unloaded");
        surface.Dispose();
        List<string> firstDisposeLog = [.. log];

        surface.Dispose();
        surface.Dispose();

        log.Should().Equal(firstDisposeLog);
        root.DisposeCount.Should().Be(1);
        child.DisposeCount.Should().Be(1);
        disposedCount.Should().Be(3);
        surface.IsLoaded.Should().BeFalse();
    }

    [WinFormsFact]
    public void Dispose_LoadedSurface_MembersRequiringHostThrowObjectDisposedException()
    {
        // Scenario: once a loaded surface is disposed, members that need the host or the service container
        // throw ObjectDisposedException rather than operating on released state.
        using SubDesignSurface surface = new(typeof(TrackedRootComponent));
        IComponent root = ((IDesignerHost)surface.ComponentContainer).RootComponent;
        surface.Dispose();

        Action componentContainer = () => _ = surface.ComponentContainer;
        Action serviceContainer = () => _ = surface.ServiceContainer;
        Action view = () => _ = surface.View;
        componentContainer.Should().Throw<ObjectDisposedException>();
        serviceContainer.Should().Throw<ObjectDisposedException>();
        view.Should().Throw<ObjectDisposedException>();
        surface.Invoking(s => s.BeginLoad(typeof(TrackedRootComponent))).Should().Throw<ObjectDisposedException>();
        surface.Invoking(s => s.CreateNestedContainer(root)).Should().Throw<ObjectDisposedException>();
        surface.Invoking(s => s.CreateNestedContainer(root, "nested")).Should().Throw<ObjectDisposedException>();
        surface.Invoking(s => s.CreateDesigner(root, rootDesigner: false)).Should().Throw<ObjectDisposedException>();
    }

    [WinFormsFact]
    public void GetService_AfterDispose_ReturnsNullWithoutConsultingParent()
    {
        // Scenario: a disposed surface no longer resolves any service, including ones its parent can supply,
        // and it stops forwarding requests to the parent provider.
        using CountingServiceProvider parent = new();
        CustomService parentService = new();
        parent.AddService(typeof(ICustomService), parentService);
        using SubDesignSurface surface = new(parent, typeof(TrackedRootComponent));
        ISite rootSite = ((IDesignerHost)surface.ComponentContainer).RootComponent.Site!;
        surface.GetService(typeof(ICustomService)).Should().BeSameAs(parentService);

        surface.Dispose();
        parent.ResetRequests();

        surface.GetService(typeof(ICustomService)).Should().BeNull();
        surface.GetService(typeof(ISelectionService)).Should().BeNull();
        surface.GetService(typeof(IDesignerHost)).Should().BeNull();
        surface.GetService(typeof(DesignSurface)).Should().BeNull();
        rootSite.GetService(typeof(ICustomService)).Should().BeNull();
        parent.Requests.Should().BeEmpty();
    }

    [WinFormsFact]
    public void GetService_ParentServiceNotProvidedLocally_IsDiscoverableFromSurfaceHostAndComponentSites()
    {
        // Scenario: a service registered only on the parent provider is visible through the surface itself,
        // through the designer host, and through the sites of components on the surface.
        using CountingServiceProvider parent = new();
        CustomService parentService = new();
        parent.AddService(typeof(ICustomService), parentService);
        using SubDesignSurface surface = new(parent, typeof(TrackedRootComponent));
        IDesignerHost host = (IDesignerHost)surface.ComponentContainer;
        IComponent child = host.CreateComponent(typeof(TrackedChildComponent), "child");
        parent.ResetRequests();

        surface.GetService(typeof(ICustomService)).Should().BeSameAs(parentService);
        host.GetService(typeof(ICustomService)).Should().BeSameAs(parentService);
        host.RootComponent.Site!.GetService(typeof(ICustomService)).Should().BeSameAs(parentService);
        child.Site!.GetService(typeof(ICustomService)).Should().BeSameAs(parentService);
        parent.Requests.Should().OnlyContain(t => t == typeof(ICustomService));
        parent.Requests.Should().NotBeEmpty();

        // A type known to neither the surface nor the parent is forwarded to the parent and resolves to null.
        surface.GetService(typeof(IUnregisteredService)).Should().BeNull();
        parent.Requests.Should().Contain(typeof(IUnregisteredService));
    }

    public static TheoryData<Type> LocallyProvidedServiceTypes() =>
    [
        typeof(ISelectionService),
        typeof(IExtenderProviderService),
        typeof(IExtenderListService),
        typeof(ITypeDescriptorFilterService),
        typeof(IReferenceService),
        typeof(DesignSurface),
        typeof(IDesignerHost),
        typeof(IContainer),
        typeof(IComponentChangeService),
        typeof(IDesignerLoaderHost2),
        typeof(IServiceContainer),
        typeof(ServiceContainer)
    ];

    [WinFormsTheory]
    [MemberData(nameof(LocallyProvidedServiceTypes))]
    public void GetService_LocalServiceRegisteredOnParent_LocalShadowsParent(Type serviceType)
    {
        // Scenario: services the surface provides itself win over a parent registration for the same type,
        // and the parent's registration is never consulted for them.
        using CountingServiceProvider parent = new();
        int parentCallbackCount = 0;
        parent.AddService(serviceType, (container, type) =>
        {
            parentCallbackCount++;
            return null;
        });
        using SubDesignSurface surface = new(parent, typeof(TrackedRootComponent));
        IDesignerHost host = (IDesignerHost)surface.ComponentContainer;
        parent.ResetRequests();

        object? surfaceService = surface.GetService(serviceType);
        object? siteService = host.RootComponent.Site!.GetService(serviceType);

        surfaceService.Should().NotBeNull().And.BeAssignableTo(serviceType);
        surfaceService.Should().NotBeSameAs(parent);
        siteService.Should().NotBeNull().And.NotBeSameAs(parent);
        if (serviceType != typeof(ServiceContainer))
        {
            // The site's nested container answers a ServiceContainer request with itself; every other
            // request falls through to the surface.
            siteService.Should().BeSameAs(surfaceService);
        }

        parentCallbackCount.Should().Be(0);
        parent.Requests.Should().NotContain(serviceType);
    }

    [WinFormsFact]
    public void GetService_InheritorAddsLocalService_ShadowsParentUntilRemoved()
    {
        // Scenario: an inheritor can shadow a parent service by adding the same type to ServiceContainer;
        // removing the local registration makes the parent's service discoverable again.
        using CountingServiceProvider parent = new();
        CustomService parentService = new();
        CustomService localService = new();
        parent.AddService(typeof(ICustomService), parentService);
        using SubDesignSurface surface = new(parent, typeof(TrackedRootComponent));
        ISite rootSite = ((IDesignerHost)surface.ComponentContainer).RootComponent.Site!;

        surface.ServiceContainer.AddService(typeof(ICustomService), localService);

        surface.GetService(typeof(ICustomService)).Should().BeSameAs(localService);
        rootSite.GetService(typeof(ICustomService)).Should().BeSameAs(localService);
        parent.GetService(typeof(ICustomService)).Should().BeSameAs(parentService);

        surface.ServiceContainer.RemoveService(typeof(ICustomService));

        surface.GetService(typeof(ICustomService)).Should().BeSameAs(parentService);
        rootSite.GetService(typeof(ICustomService)).Should().BeSameAs(parentService);
    }

    [WinFormsFact]
    public void GetService_RemovingDefaultLocalService_RevealsParentService()
    {
        // Scenario: the built-in selection service shadows a parent selection service; removing the
        // non-fixed local service makes the parent implementation the one the surface resolves.
        using CountingServiceProvider parent = new();
        using SubDesignSurface parentSurface = new();
        ISelectionService parentSelection = (ISelectionService)parentSurface.GetService(typeof(ISelectionService))!;
        parent.AddService(typeof(ISelectionService), parentSelection);
        using SubDesignSurface surface = new(parent);
        ISelectionService localSelection = (ISelectionService)surface.GetService(typeof(ISelectionService))!;
        localSelection.Should().NotBeNull().And.NotBeSameAs(parentSelection);

        surface.ServiceContainer.RemoveService(typeof(ISelectionService));

        surface.GetService(typeof(ISelectionService)).Should().BeSameAs(parentSelection);
    }

    [WinFormsFact]
    public void ServiceContainer_AddAndRemoveWithPromote_UpdatesParentContainer()
    {
        // Scenario: adding with promote stores the service only on the parent container, so both the parent and
        // the surface see it and a later local registration can still shadow it; removing with promote removes
        // only the parent registration and leaves the local one in place.
        using CountingServiceProvider parent = new();
        CustomService promoted = new();
        CustomService local = new();
        using SubDesignSurface surface = new(parent);

        surface.ServiceContainer.AddService(typeof(ICustomService), promoted, promote: true);

        parent.GetService(typeof(ICustomService)).Should().BeSameAs(promoted);
        surface.GetService(typeof(ICustomService)).Should().BeSameAs(promoted);

        // A duplicate local add would throw if the promoted add had also registered locally.
        surface.ServiceContainer.AddService(typeof(ICustomService), local);

        surface.GetService(typeof(ICustomService)).Should().BeSameAs(local);
        parent.GetService(typeof(ICustomService)).Should().BeSameAs(promoted);

        surface.ServiceContainer.RemoveService(typeof(ICustomService), promote: true);

        parent.GetService(typeof(ICustomService)).Should().BeNull();
        surface.GetService(typeof(ICustomService)).Should().BeSameAs(local);

        surface.ServiceContainer.RemoveService(typeof(ICustomService));

        surface.GetService(typeof(ICustomService)).Should().BeNull();
    }

    [WinFormsFact]
    public void ServiceContainer_AddWithoutPromote_DoesNotLeakToParentAndRejectsDuplicates()
    {
        // Scenario: a local registration is invisible to the parent, and registering the same type twice
        // locally is rejected without replacing the first registration.
        using CountingServiceProvider parent = new();
        CustomService first = new();
        using SubDesignSurface surface = new(parent);

        surface.ServiceContainer.AddService(typeof(ICustomService), first);

        parent.GetService(typeof(ICustomService)).Should().BeNull();
        surface.Invoking(s => s.ServiceContainer.AddService(typeof(ICustomService), new CustomService()))
            .Should().Throw<ArgumentException>();
        surface.GetService(typeof(ICustomService)).Should().BeSameAs(first);
    }

    private interface ICustomService
    {
    }

    private interface IUnregisteredService
    {
    }

    private sealed class CustomService : ICustomService
    {
    }

    /// <summary>
    ///  A parent service container that records which service types were requested from it.
    /// </summary>
    private sealed class CountingServiceProvider : ServiceContainer
    {
        public List<Type> Requests { get; } = [];

        public void ResetRequests() => Requests.Clear();

        public override object? GetService(Type serviceType)
        {
            Requests.Add(serviceType);
            return base.GetService(serviceType);
        }
    }

    private class SubDesignSurface : DesignSurface
    {
        public SubDesignSurface() : base()
        {
        }

        public SubDesignSurface(IServiceProvider parentProvider) : base(parentProvider)
        {
        }

        public SubDesignSurface(Type rootComponentType) : base(rootComponentType)
        {
        }

        public SubDesignSurface(IServiceProvider parentProvider, Type rootComponentType) : base(parentProvider, rootComponentType)
        {
        }

        public new ServiceContainer ServiceContainer => base.ServiceContainer;

        public new IDesigner? CreateDesigner(IComponent component, bool rootDesigner) => base.CreateDesigner(component, rootDesigner);
    }

    private sealed class TrackingRootDesigner : ComponentDesigner, IRootDesigner
    {
        public List<string>? Log { get; set; }

        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => new();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Log?.Add("root designer disposed");
            }

            base.Dispose(disposing);
        }
    }

    private sealed class TrackingDesigner : ComponentDesigner
    {
        public List<string>? Log { get; set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Log?.Add("child designer disposed");
            }

            base.Dispose(disposing);
        }
    }

    private abstract class TrackedComponent(string name) : Component
    {
        public List<string>? Log { get; set; }

        public int DisposeCount { get; private set; }

        public bool IsDisposed => DisposeCount > 0;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCount++;
                Log?.Add($"{name} component disposed");
            }

            base.Dispose(disposing);
        }
    }

    [Designer(typeof(TrackingRootDesigner), typeof(IRootDesigner))]
    private sealed class TrackedRootComponent : TrackedComponent
    {
        public TrackedRootComponent() : base("root")
        {
        }
    }

    [Designer(typeof(TrackingDesigner))]
    private sealed class TrackedChildComponent : TrackedComponent
    {
        public TrackedChildComponent() : base("child")
        {
        }
    }

    /// <summary>
    ///  A component whose Dispose deliberately skips the base implementation, so it stays sited.
    /// </summary>
    private sealed class SiteKeepingComponent : Component
    {
        public int DisposeCount { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCount++;
            }
        }
    }
}
