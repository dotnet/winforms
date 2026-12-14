// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design.Serialization;
using Moq;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Covers which services a <see cref="DesignSurface"/> owns: the host services that cannot be removed or replaced,
///  the built-in services that can be replaced, and which registrations are disposed with the surface.
/// </summary>
public class DesignSurfaceServiceOwnershipTests
{
    public static TheoryData<Type> FixedHostServiceTypes =>
    [
        typeof(IDesignerHost),
        typeof(IContainer),
        typeof(IComponentChangeService),
        typeof(IDesignerLoaderHost2)
    ];

    [WinFormsTheory]
    [MemberData(nameof(FixedHostServiceTypes))]
    public void FixedHostService_ReplacementAttempts_AreRejectedAndHostRemainsResolvable(Type serviceType)
    {
        // Scenario: the host's essential services are fixed. Adding a second registration or removing them is
        // rejected whether it is done through the surface container or through the host itself, and a
        // promoted registration only lands on the parent, so the surface and host keep resolving the host.
        ServiceContainer parent = new();
        using OwnershipDesignSurface surface = new(parent);
        ServiceContainer container = surface.ServiceContainer;
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        IServiceContainer hostContainer = host;

        int callbackCount = 0;
        ServiceCreatorCallback callback = (c, t) =>
        {
            callbackCount++;
            return CreateStandIn(t);
        };

        Assert.Throws<ArgumentException>(() => container.AddService(serviceType, CreateStandIn(serviceType)));
        Assert.Throws<ArgumentException>(() => container.AddService(serviceType, callback));
        Assert.Throws<ArgumentException>(() => hostContainer.AddService(serviceType, CreateStandIn(serviceType)));
        Assert.Throws<ArgumentException>(() => hostContainer.AddService(serviceType, callback, promote: false));

        Assert.Throws<InvalidOperationException>(() => container.RemoveService(serviceType, promote: false));
        Assert.Throws<InvalidOperationException>(() => hostContainer.RemoveService(serviceType));
        Assert.Throws<InvalidOperationException>(() => hostContainer.RemoveService(serviceType, promote: false));

        object parentStandIn = CreateStandIn(serviceType);
        container.AddService(serviceType, parentStandIn, promote: true);
        Assert.Same(parentStandIn, parent.GetService(serviceType));
        parent.RemoveService(serviceType);
        hostContainer.AddService(serviceType, parentStandIn, promote: true);
        Assert.Same(parentStandIn, parent.GetService(serviceType));

        // The fixed check runs before promotion, so even a request aimed at the parent is rejected.
        Assert.Throws<InvalidOperationException>(() => container.RemoveService(serviceType, promote: true));
        Assert.Throws<InvalidOperationException>(() => hostContainer.RemoveService(serviceType, promote: true));
        Assert.Same(parentStandIn, parent.GetService(serviceType));

        Assert.Equal(0, callbackCount);
        Assert.Same(host, surface.GetService(serviceType));
        Assert.Same(host, container.GetService(serviceType));
        Assert.Same(host, ((IServiceProvider)host).GetService(serviceType));

        // Disposing the surface releases its own host registrations but leaves the parent's untouched.
        surface.Dispose();
        Assert.Same(parentStandIn, parent.GetService(serviceType));
    }

    [WinFormsFact]
    public void FixedContainerSelfRegistration_RemovalIsRejected()
    {
        // Scenario: the surface's service container registers itself under its own type and that registration
        // is fixed, so callers cannot unregister the container that backs the surface, not even through a
        // request aimed at the parent.
        ServiceContainer parent = new();
        using OwnershipDesignSurface surface = new(parent);
        ServiceContainer container = surface.ServiceContainer;
        IServiceContainer hostContainer = surface.Host;
        Type containerType = container.GetType();
        ServiceCreatorCallback parentRegistration = (c, t) => null!;
        parent.AddService(containerType, parentRegistration);

        Assert.Throws<InvalidOperationException>(() => container.RemoveService(containerType));
        Assert.Throws<InvalidOperationException>(() => container.RemoveService(containerType, promote: true));
        Assert.Throws<InvalidOperationException>(() => hostContainer.RemoveService(containerType));
        Assert.Throws<InvalidOperationException>(() => hostContainer.RemoveService(containerType, promote: true));
        Assert.Same(container, surface.GetService(containerType));
        Assert.Same(container, ((IServiceProvider)hostContainer).GetService(containerType));

        // The parent's registration for the same type is still present after the rejected promoted requests,
        // so registering the type on the parent again is rejected as a duplicate.
        Assert.Throws<ArgumentException>(() => parent.AddService(containerType, parentRegistration));
    }

    [WinFormsTheory]
    [InlineData(typeof(ISelectionService))]
    [InlineData(typeof(IExtenderProviderService))]
    [InlineData(typeof(IExtenderListService))]
    [InlineData(typeof(ITypeDescriptorFilterService))]
    [InlineData(typeof(IReferenceService))]
    public void ReplaceableBuiltInService_RemovedAndReplaced_ResolvesReplacementThroughSurfaceHostAndSite(Type serviceType)
    {
        // Scenario: built-in surface services are not fixed. A duplicate registration is still rejected, but after
        // removing the built-in one a replacement is what the surface, the host and a sited component resolve.
        using OwnershipDesignSurface surface = new();
        surface.BeginLoad(typeof(OwnershipRootComponent));
        Assert.True(surface.IsLoaded);
        ServiceContainer container = surface.ServiceContainer;
        IServiceProvider host = surface.Host;
        ISite site = surface.Host.RootComponent!.Site!;

        object original = surface.GetService(serviceType)!;
        Assert.NotNull(original);
        object replacement = CreateStandIn(serviceType);

        Assert.Throws<ArgumentException>(() => container.AddService(serviceType, replacement));
        Assert.Same(original, surface.GetService(serviceType));

        container.RemoveService(serviceType);
        container.AddService(serviceType, replacement);

        Assert.Same(replacement, surface.GetService(serviceType));
        Assert.Same(replacement, host.GetService(serviceType));
        Assert.Same(replacement, site.GetService(serviceType));
        Assert.Same(surface.Host, surface.GetService(typeof(IDesignerHost)));
    }

    [WinFormsFact]
    public void Dispose_ServicesRegisteredOnSurface_AreDisposedOnceAfterDisposedEvent()
    {
        // Scenario: services registered on the surface, directly or through the host, and services created on demand
        // by a local callback are owned by the surface. They stay alive while Disposed is raised and are disposed
        // exactly once with the surface, even if the surface is disposed again.
        using OwnershipDesignSurface surface = new();
        TrackingService direct = new();
        TrackingService throughHost = new();
        TrackingService created = new();
        surface.ServiceContainer.AddService(typeof(IOwnedService), direct);
        ((IServiceContainer)surface.Host).AddService(typeof(IHostAddedService), throughHost);
        surface.ServiceContainer.AddService(typeof(ICreatedService), (c, t) => created);
        Assert.Same(created, surface.GetService(typeof(ICreatedService)));

        int disposedDuringEvent = -1;
        surface.Disposed += (sender, e) =>
            disposedDuringEvent = direct.DisposeCount + throughHost.DisposeCount + created.DisposeCount;

        surface.Dispose();

        Assert.Equal(0, disposedDuringEvent);
        Assert.Equal(1, direct.DisposeCount);
        Assert.Equal(1, throughHost.DisposeCount);
        Assert.Equal(1, created.DisposeCount);

        surface.Dispose();

        Assert.Equal(1, direct.DisposeCount);
        Assert.Equal(1, throughHost.DisposeCount);
        Assert.Equal(1, created.DisposeCount);
    }

    [WinFormsFact]
    public void Dispose_ParentAndPromotedServices_AreNotDisposedAndStayOnParent()
    {
        // Scenario: services the surface only borrows from its parent, including ones promoted to the parent
        // through the surface or the host and a promoted callback realized through the surface, belong to the
        // parent. Disposing the surface must not dispose them or remove them from the parent; the parent
        // disposes each of them exactly once when it is disposed itself.
        using ServiceContainer parent = new();
        TrackingService borrowed = new();
        TrackingService promoted = new();
        TrackingService promotedThroughHost = new();
        TrackingService promotedCreated = new();
        parent.AddService(typeof(IBorrowedService), borrowed);

        using OwnershipDesignSurface surface = new(parent);
        surface.ServiceContainer.AddService(typeof(IPromotedService), promoted, promote: true);
        ((IServiceContainer)surface.Host).AddService(typeof(IHostAddedService), promotedThroughHost, promote: true);
        surface.ServiceContainer.AddService(typeof(ICreatedService), (c, t) => promotedCreated, promote: true);
        Assert.Same(borrowed, surface.GetService(typeof(IBorrowedService)));
        Assert.Same(promoted, surface.GetService(typeof(IPromotedService)));
        Assert.Same(promotedThroughHost, surface.GetService(typeof(IHostAddedService)));
        Assert.Same(promotedCreated, surface.GetService(typeof(ICreatedService)));

        surface.Dispose();

        TrackingService[] parentServices = [borrowed, promoted, promotedThroughHost, promotedCreated];
        Assert.All(parentServices, service => Assert.Equal(0, service.DisposeCount));
        Assert.Same(borrowed, parent.GetService(typeof(IBorrowedService)));
        Assert.Same(promoted, parent.GetService(typeof(IPromotedService)));
        Assert.Same(promotedThroughHost, parent.GetService(typeof(IHostAddedService)));
        Assert.Same(promotedCreated, parent.GetService(typeof(ICreatedService)));
        Assert.Null(surface.GetService(typeof(IBorrowedService)));

        parent.Dispose();

        Assert.All(parentServices, service => Assert.Equal(1, service.DisposeCount));
    }

    [WinFormsFact]
    public void Dispose_RemovedAndUnrequestedServices_AreNeitherDisposedNorCreated()
    {
        // Scenario: removing a service hands it back to the caller without disposing it, so a service removed
        // before the surface is disposed is not disposed later; a callback service that was never requested
        // is not created just to be disposed.
        using OwnershipDesignSurface surface = new();
        TrackingService removed = new();
        TrackingService removedThroughHost = new();
        int callbackCount = 0;
        surface.ServiceContainer.AddService(typeof(IOwnedService), removed);
        ((IServiceContainer)surface.Host).AddService(typeof(IHostAddedService), removedThroughHost);
        surface.ServiceContainer.AddService(typeof(ICreatedService), (c, t) =>
        {
            callbackCount++;
            return new TrackingService();
        });

        surface.ServiceContainer.RemoveService(typeof(IOwnedService));
        ((IServiceContainer)surface.Host).RemoveService(typeof(IHostAddedService));
        Assert.Equal(0, removed.DisposeCount);
        Assert.Equal(0, removedThroughHost.DisposeCount);
        Assert.Null(surface.GetService(typeof(IOwnedService)));
        Assert.Null(surface.GetService(typeof(IHostAddedService)));

        surface.Dispose();

        Assert.Equal(0, removed.DisposeCount);
        Assert.Equal(0, removedThroughHost.DisposeCount);
        Assert.Equal(0, callbackCount);
    }

    [WinFormsFact]
    public void Dispose_LoaderThrows_ReportsLoaderExceptionAndStillDisposesOwnedServices()
    {
        // Scenario: if the designer loader throws while the surface is being disposed, that exception reaches the
        // caller unchanged. The host's own registrations are still released, so every other service the surface
        // owns is disposed exactly once while borrowed parent services are left alone.
        using ServiceContainer parent = new();
        TrackingService borrowed = new();
        parent.AddService(typeof(IBorrowedService), borrowed);

        OwnershipDesignSurface surface = new(parent);
        ThrowingDisposeLoader loader = new();
        surface.BeginLoad(loader);
        Assert.Same(surface.Host, loader.LoaderHost);

        TrackingService direct = new();
        TrackingService throughHost = new();
        surface.ServiceContainer.AddService(typeof(IOwnedService), direct);
        ((IServiceContainer)surface.Host).AddService(typeof(IHostAddedService), throughHost);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(surface.Dispose);

        Assert.Same(loader.DisposeException, exception);
        Assert.Equal(1, loader.DisposeCount);
        Assert.Equal(1, direct.DisposeCount);
        Assert.Equal(1, throughHost.DisposeCount);
        Assert.Equal(0, borrowed.DisposeCount);
        Assert.Same(borrowed, parent.GetService(typeof(IBorrowedService)));

        // Disposing the surface again does nothing because the loader and services have already been released.
        surface.Dispose();

        Assert.Equal(1, loader.DisposeCount);
        Assert.Equal(1, direct.DisposeCount);
        Assert.Equal(1, throughHost.DisposeCount);
    }

    [WinFormsFact]
    public void DesignSurfaceManager_DisposingSurface_DoesNotDisposeManagerOrPerSurfaceProviderServices()
    {
        // Scenario: a surface created by a manager borrows services from the manager and from the per-surface
        // provider. Disposing the surface disposes only its own registrations; the manager disposes its own
        // services when it is disposed, and the per-surface provider's services are never disposed by either.
        using OwnershipDesignSurfaceManager manager = new();
        TrackingService managerService = new();
        manager.AddService(typeof(IBorrowedService), managerService);

        ServiceContainer perSurfaceProvider = new();
        TrackingService perSurfaceService = new();
        perSurfaceProvider.AddService(typeof(IPromotedService), perSurfaceService);

        using DesignSurface surface = manager.CreateDesignSurface(perSurfaceProvider);
        TrackingService owned = new();
        ((IServiceContainer)surface.GetService(typeof(IDesignerHost))!).AddService(typeof(IOwnedService), owned);
        Assert.Same(managerService, surface.GetService(typeof(IBorrowedService)));
        Assert.Same(perSurfaceService, surface.GetService(typeof(IPromotedService)));

        surface.Dispose();

        Assert.Equal(1, owned.DisposeCount);
        Assert.Equal(0, managerService.DisposeCount);
        Assert.Equal(0, perSurfaceService.DisposeCount);
        Assert.Same(managerService, manager.GetService(typeof(IBorrowedService)));

        manager.Dispose();

        Assert.Equal(1, managerService.DisposeCount);
        Assert.Equal(0, perSurfaceService.DisposeCount);
        Assert.Same(perSurfaceService, perSurfaceProvider.GetService(typeof(IPromotedService)));
    }

    private static object CreateStandIn(Type serviceType)
        => ((Mock)Activator.CreateInstance(typeof(Mock<>).MakeGenericType(serviceType))!).Object;

    private interface IOwnedService;

    private interface IHostAddedService;

    private interface ICreatedService;

    private interface IBorrowedService;

    private interface IPromotedService;

    private sealed class TrackingService
        : IOwnedService, IHostAddedService, ICreatedService, IBorrowedService, IPromotedService, IDisposable
    {
        public int DisposeCount { get; private set; }

        public void Dispose() => DisposeCount++;
    }

    private sealed class OwnershipDesignSurface : DesignSurface
    {
        public OwnershipDesignSurface() : base()
        {
        }

        public OwnershipDesignSurface(IServiceProvider parentProvider) : base(parentProvider)
        {
        }

        public new ServiceContainer ServiceContainer => base.ServiceContainer;

        public IDesignerLoaderHost2 Host => (IDesignerLoaderHost2)ServiceContainer.GetService(typeof(IDesignerHost))!;
    }

    private sealed class OwnershipDesignSurfaceManager : DesignSurfaceManager
    {
        public void AddService(Type serviceType, object serviceInstance)
            => ServiceContainer.AddService(serviceType, serviceInstance);
    }

    private sealed class ThrowingDisposeLoader : DesignerLoader
    {
        public InvalidOperationException DisposeException { get; } = new();

        public IDesignerLoaderHost? LoaderHost { get; private set; }

        public int DisposeCount { get; private set; }

        public override void BeginLoad(IDesignerLoaderHost host) => LoaderHost = host;

        public override void Dispose()
        {
            DisposeCount++;
            throw DisposeException;
        }
    }

    [Designer(typeof(OwnershipRootDesigner), typeof(IRootDesigner))]
    private sealed class OwnershipRootComponent : Component
    {
    }

    private sealed class OwnershipRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => new();
    }
}
