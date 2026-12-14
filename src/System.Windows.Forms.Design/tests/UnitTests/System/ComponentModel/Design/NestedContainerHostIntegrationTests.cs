// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.ComponentModel.Design.Tests;

public class NestedContainerHostIntegrationTests
{
    // A component added to a nested container whose owner is sited in the designer host reports a name
    // qualified by the owner's site name and, when one is supplied, by the nested container name.
    // The nested component stays out of the host container.
    [WinFormsTheory]
    [InlineData(null, "owner.child")]
    [InlineData("", "owner.child")]
    [InlineData("items", "owner.items.child")]
    public void CreateNestedContainer_HostSitedOwner_ChildFullNameIsOwnerQualified(string? containerName, string expectedFullName)
    {
        using DesignSurface surface = new();
        IDesignerHost host = CreateHostWithRoot(surface, out _);
        using Component owner = new();
        host.Container.Add(owner, "owner");
        using INestedContainer nested = surface.CreateNestedContainer(owner, containerName);
        using Component child = new();

        nested.Add(child, "child");

        INestedSite site = Assert.IsAssignableFrom<INestedSite>(child.Site);
        Assert.Equal("child", site.Name);
        Assert.Equal(expectedFullName, site.FullName);
        Assert.Same(nested, site.Container);
        Assert.Same(owner, nested.Owner);
        Assert.Same(child, nested.Components["child"]);
        Assert.Null(host.Container.Components["child"]);
        Assert.Equal(2, host.Container.Components.Count);
    }

    // Qualified names are computed from the owners' current site names: nested containers created from a
    // nested component chain every owner name, and renaming the top-level owner in the host is reflected by
    // existing nested components at every depth.
    [WinFormsFact]
    public void NestedSite_FullName_ChainsNestedOwnersAndTracksOwnerRename()
    {
        using DesignSurface surface = new();
        IDesignerHost host = CreateHostWithRoot(surface, out _);
        using Component owner = new();
        host.Container.Add(owner, "owner");
        using INestedContainer nested = surface.CreateNestedContainer(owner, "items");
        using Component child = new();
        nested.Add(child, "child");
        using INestedContainer childNested = surface.CreateNestedContainer(child, "parts");
        using Component grandchild = new();

        childNested.Add(grandchild, "grandchild");

        INestedSite childSite = Assert.IsAssignableFrom<INestedSite>(child.Site);
        INestedSite grandchildSite = Assert.IsAssignableFrom<INestedSite>(grandchild.Site);
        Assert.Equal("owner.items.child", childSite.FullName);
        Assert.Equal("owner.items.child.parts.grandchild", grandchildSite.FullName);
        Assert.Equal("grandchild", grandchildSite.Name);

        owner.Site!.Name = "renamed";

        Assert.Equal("renamed.items.child", childSite.FullName);
        Assert.Equal("renamed.items.child.parts.grandchild", grandchildSite.FullName);
        Assert.Equal("child", childSite.Name);
    }

    // The owner's design-time site demand-creates a single unnamed nested container for the owner and returns
    // the same instance on every request. It is distinct from containers created by the surface and from the
    // host container, and components added to it are hosted with designers but stay out of the host container.
    [WinFormsFact]
    public void OwnerSite_GetServiceINestedContainer_ReturnsStableContainerSeparateFromHost()
    {
        using DesignSurface surface = new();
        IDesignerHost host = CreateHostWithRoot(surface, out _);
        using Component owner = new();
        host.Container.Add(owner, "owner");
        using INestedContainer surfaceNested = surface.CreateNestedContainer(owner);

        INestedContainer siteNested = Assert.IsAssignableFrom<INestedContainer>(owner.Site!.GetService(typeof(INestedContainer)));

        Assert.Same(siteNested, owner.Site.GetService(typeof(INestedContainer)));
        Assert.Same(owner, siteNested.Owner);
        Assert.NotSame(surfaceNested, siteNested);
        Assert.NotSame(host.Container, siteNested);

        using Component child = new();
        siteNested.Add(child, "child");

        INestedSite site = Assert.IsAssignableFrom<INestedSite>(child.Site);
        Assert.Equal("owner.child", site.FullName);
        Assert.Same(siteNested, site.Container);
        Assert.Same(child, Assert.Single(siteNested.Components));
        Assert.Empty(surfaceNested.Components);
        Assert.Equal(2, host.Container.Components.Count);
        Assert.NotNull(host.GetDesigner(child));
    }

    // A nested component's site resolves design-time services from the host, including services registered on
    // the host after the component was sited, and keeps doing so after the nested component demand-creates its
    // own nested container. Site-level IContainer queries return the host container. The child uses a designer
    // that registers no site services, so the first lookups run before any per-site nested container exists.
    [WinFormsFact]
    public void NestedSite_GetService_DelegatesToHost()
    {
        using DesignSurface surface = new();
        IDesignerHost host = CreateHostWithRoot(surface, out _);
        using Component owner = new();
        host.Container.Add(owner, "owner");
        using INestedContainer nested = surface.CreateNestedContainer(owner, "items");
        using PlainDesignerComponent child = new();
        nested.Add(child, "child");
        ISite site = child.Site!;

        Assert.Same(host, site.GetService(typeof(IDesignerHost)));
        Assert.Same(host.Container, site.GetService(typeof(IContainer)));
        Assert.Same(site, site.GetService(typeof(IDictionaryService)));
        object? changeService = host.GetService(typeof(IComponentChangeService));
        Assert.NotNull(changeService);
        Assert.Same(changeService, site.GetService(typeof(IComponentChangeService)));
        object? selectionService = host.GetService(typeof(ISelectionService));
        Assert.NotNull(selectionService);
        Assert.Same(selectionService, site.GetService(typeof(ISelectionService)));
        Assert.Null(site.GetService(typeof(UnregisteredService)));

        HostService hostService = new();
        host.AddService(typeof(HostService), hostService);
        Assert.Same(hostService, site.GetService(typeof(HostService)));

        INestedContainer childNested = Assert.IsAssignableFrom<INestedContainer>(site.GetService(typeof(INestedContainer)));
        Assert.Same(child, childNested.Owner);
        Assert.NotSame(nested, childNested);
        Assert.Same(host, site.GetService(typeof(IDesignerHost)));
        Assert.Same(host.Container, site.GetService(typeof(IContainer)));
        Assert.Same(hostService, site.GetService(typeof(HostService)));
        Assert.Null(site.GetService(typeof(UnregisteredService)));

        host.RemoveService(typeof(HostService));
        Assert.Null(site.GetService(typeof(HostService)));
        Assert.Throws<ArgumentNullException>("service", () => site.GetService(null!));
    }

    // Services registered through a nested component's site are visible only through that site unless they are
    // promoted, in which case the host and sibling nested components resolve them too. Removal follows the
    // same scoping.
    [WinFormsFact]
    public void NestedSite_IServiceContainer_ScopesServicesToSiteUnlessPromoted()
    {
        using DesignSurface surface = new();
        IDesignerHost host = CreateHostWithRoot(surface, out _);
        using Component owner = new();
        host.Container.Add(owner, "owner");
        using INestedContainer nested = surface.CreateNestedContainer(owner, "items");
        using Component child = new();
        using Component sibling = new();
        nested.Add(child, "child");
        nested.Add(sibling, "sibling");
        IServiceContainer childServices = Assert.IsAssignableFrom<IServiceContainer>(child.Site);

        HostService local = new();
        childServices.AddService(typeof(HostService), local);

        Assert.Same(local, child.Site!.GetService(typeof(HostService)));
        Assert.Null(sibling.Site!.GetService(typeof(HostService)));
        Assert.Null(host.GetService(typeof(HostService)));

        PromotedService promoted = new();
        childServices.AddService(typeof(PromotedService), promoted, promote: true);

        Assert.Same(promoted, host.GetService(typeof(PromotedService)));
        Assert.Same(promoted, sibling.Site.GetService(typeof(PromotedService)));
        Assert.Same(promoted, child.Site.GetService(typeof(PromotedService)));

        childServices.RemoveService(typeof(HostService));
        Assert.Null(child.Site.GetService(typeof(HostService)));

        childServices.RemoveService(typeof(PromotedService), promote: true);
        Assert.Null(host.GetService(typeof(PromotedService)));
        Assert.Null(child.Site.GetService(typeof(PromotedService)));
    }

    // Removing a nested component unsites it, disposes and unregisters its designer and raises the host's removal
    // notifications without touching host entries. Asking a nested container to remove a host component, or null,
    // is ignored.
    [WinFormsFact]
    public void NestedContainer_Remove_UnsitesNestedComponentAndIgnoresHostComponents()
    {
        using DesignSurface surface = new();
        IDesignerHost host = CreateHostWithRoot(surface, out RootComponent root);
        using Component owner = new();
        using Component other = new();
        host.Container.Add(owner, "owner");
        host.Container.Add(other, "other");
        using INestedContainer nested = surface.CreateNestedContainer(owner, "items");
        using PlainDesignerComponent child = new();
        nested.Add(child, "child");
        TrackingDesigner designer = Assert.IsType<TrackingDesigner>(host.GetDesigner(child));
        Assert.Same(child, designer.Component);

        IComponentChangeService changeService = Assert.IsAssignableFrom<IComponentChangeService>(host.GetService(typeof(IComponentChangeService)));
        List<IComponent?> removing = [];
        List<IComponent?> removed = [];
        ComponentEventHandler removingHandler = (sender, e) => removing.Add(e.Component);
        ComponentEventHandler removedHandler = (sender, e) => removed.Add(e.Component);
        changeService.ComponentRemoving += removingHandler;
        changeService.ComponentRemoved += removedHandler;

        try
        {
            nested.Remove(other);
            nested.Remove(null);

            Assert.Same(host.Container, other.Site!.Container);
            Assert.Same(child, Assert.Single(nested.Components));
            Assert.Empty(removing);
            Assert.Empty(removed);
            Assert.Equal(0, designer.DisposeCount);

            nested.Remove(child);

            Assert.Null(child.Site);
            Assert.Empty(nested.Components);
            Assert.Null(host.GetDesigner(child));
            Assert.Equal(1, designer.DisposeCount);
            Assert.Equal([child], removing);
            Assert.Equal([child], removed);
            Assert.Equal([root, owner, other], host.Container.Components.Cast<IComponent>());
            Assert.Same(host.Container, owner.Site!.Container);
            Assert.Same(host.Container, other.Site.Container);
            Assert.NotNull(host.GetDesigner(owner));
            Assert.NotNull(host.GetDesigner(other));
        }
        finally
        {
            changeService.ComponentRemoving -= removingHandler;
            changeService.ComponentRemoved -= removedHandler;
        }
    }

    // Disposing the owner removes it from the host and disposes and unsites every component in its nested
    // containers, both the surface-created container and the owner's own site container. The root, unrelated
    // host components and their nested components keep their sites, names and designers.
    [WinFormsFact]
    public void OwnerDispose_DisposesNestedComponentsAndPreservesUnrelatedHostEntries()
    {
        using DesignSurface surface = new();
        IDesignerHost host = CreateHostWithRoot(surface, out RootComponent root);
        using Component owner = new();
        using Component other = new();
        host.Container.Add(owner, "owner");
        host.Container.Add(other, "other");
        using INestedContainer ownerNested = surface.CreateNestedContainer(owner, "items");
        INestedContainer ownerSiteNested = Assert.IsAssignableFrom<INestedContainer>(owner.Site!.GetService(typeof(INestedContainer)));
        using INestedContainer otherNested = surface.CreateNestedContainer(other, "items");
        using TrackingComponent child = new();
        using TrackingComponent siteChild = new();
        using TrackingComponent otherChild = new();
        ownerNested.Add(child, "child");
        ownerSiteNested.Add(siteChild, "siteChild");
        otherNested.Add(otherChild, "otherChild");

        owner.Dispose();

        Assert.Null(owner.Site);
        Assert.Equal(1, child.DisposeCount);
        Assert.Equal(1, siteChild.DisposeCount);
        Assert.Null(child.Site);
        Assert.Null(siteChild.Site);
        Assert.Empty(ownerNested.Components);
        Assert.Empty(ownerSiteNested.Components);

        Assert.Same(root, host.RootComponent);
        Assert.Equal([root, other], host.Container.Components.Cast<IComponent>());
        Assert.Same(host.Container, other.Site!.Container);
        Assert.Equal("other", other.Site.Name);
        Assert.NotNull(host.GetDesigner(root));
        Assert.NotNull(host.GetDesigner(other));
        Assert.Equal(0, otherChild.DisposeCount);
        Assert.Same(otherChild, Assert.Single(otherNested.Components));
        INestedSite otherChildSite = Assert.IsAssignableFrom<INestedSite>(otherChild.Site);
        Assert.Equal("other.items.otherChild", otherChildSite.FullName);
        Assert.NotNull(host.GetDesigner(otherChild));
    }

    // Disposing a nested container directly disposes its components but leaves the owner sited in the host,
    // and later disposing the owner does not dispose those components a second time.
    [WinFormsFact]
    public void NestedContainer_Dispose_DisposesComponentsAndKeepsOwnerSited()
    {
        using DesignSurface surface = new();
        IDesignerHost host = CreateHostWithRoot(surface, out RootComponent root);
        using TrackingComponent owner = new();
        host.Container.Add(owner, "owner");
        INestedContainer nested = surface.CreateNestedContainer(owner, "items");
        using TrackingComponent child = new();
        nested.Add(child, "child");

        nested.Dispose();

        Assert.Equal(1, child.DisposeCount);
        Assert.Null(child.Site);
        Assert.Empty(nested.Components);
        Assert.Equal(0, owner.DisposeCount);
        Assert.Same(host.Container, owner.Site!.Container);
        Assert.Equal([root, owner], host.Container.Components.Cast<IComponent>());

        owner.Dispose();

        Assert.Equal(1, owner.DisposeCount);
        Assert.Equal(1, child.DisposeCount);
        Assert.Same(root, Assert.Single(host.Container.Components));
    }

    private static IDesignerHost CreateHostWithRoot(DesignSurface surface, out RootComponent root)
    {
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.ComponentContainer);
        root = new();
        host.Container.Add(root, "root");
        Assert.Same(root, host.RootComponent);
        return host;
    }

    private sealed class MinimalRootDesigner : IRootDesigner
    {
        public IComponent Component { get; private set; } = null!;

        public DesignerVerbCollection Verbs { get; } = [];

        public ViewTechnology[] SupportedTechnologies { get; } = [];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();

        public void DoDefaultAction()
        {
        }

        public void Initialize(IComponent component) => Component = component;

        public void Dispose()
        {
        }
    }

    [Designer(typeof(MinimalRootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component
    {
    }

    private sealed class TrackingDesigner : IDesigner
    {
        public IComponent Component { get; private set; } = null!;

        public DesignerVerbCollection Verbs { get; } = [];

        public int DisposeCount { get; private set; }

        public void DoDefaultAction()
        {
        }

        public void Initialize(IComponent component) => Component = component;

        public void Dispose() => DisposeCount++;
    }

    [Designer(typeof(TrackingDesigner))]
    private sealed class PlainDesignerComponent : Component
    {
    }

    private sealed class TrackingComponent : Component
    {
        public int DisposeCount { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCount++;
            }

            base.Dispose(disposing);
        }
    }

    private sealed class HostService
    {
    }

    private sealed class PromotedService
    {
    }

    private sealed class UnregisteredService
    {
    }
}
