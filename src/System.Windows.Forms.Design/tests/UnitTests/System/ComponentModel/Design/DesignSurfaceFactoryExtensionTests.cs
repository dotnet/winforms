// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests how a derived <see cref="DesignSurface"/> plugs into the designer host through its protected
///  factory extension points (<c>CreateInstance</c>, <c>CreateDesigner</c> and the obsolete
///  <c>CreateComponent</c>) and how nested containers created by the surface keep resolving host services.
/// </summary>
public class DesignSurfaceFactoryExtensionTests
{
    // Scenario: a derived surface supplies component instances. IDesignerHost.CreateComponent must route
    // creation through the CreateInstance override under a design-time license context that resolves the host's
    // services, restore the original license context afterwards, site the returned instance with the requested
    // name and never call the obsolete CreateComponent entry point.
    [WinFormsFact]
    public void DesignSurface_HostCreateComponent_UsesCreateInstanceOverride()
    {
        using FactorySurface surface = new();
        using PlainComponent supplied = new();
        SurfaceService surfaceService = new();
        surface.ServiceContainer.AddService(surfaceService);
        surface.InstanceFactory = _ => supplied;
        LicenseContext contextBefore = LicenseManager.CurrentContext;

        IComponent created = surface.Host.CreateComponent(typeof(PlainComponent), "root");

        created.Should().BeSameAs(supplied);
        surface.InstanceRequests.Should().Equal(typeof(PlainComponent));
        LicenseContext creationContext = surface.ObservedLicenseContexts.Should().ContainSingle().Subject;
        creationContext.Should().NotBeSameAs(contextBefore);
        creationContext.UsageMode.Should().Be(LicenseUsageMode.Designtime);
        creationContext.GetService(typeof(IDesignerHost)).Should().BeSameAs(surface.Host);
        creationContext.GetService(typeof(SurfaceService)).Should().BeSameAs(surfaceService);
        LicenseManager.CurrentContext.Should().BeSameAs(contextBefore);
        surface.ObsoleteCreateComponentCalls.Should().Be(0);
        supplied.Site.Should().NotBeNull();
        supplied.Site!.Name.Should().Be("root");
        supplied.Site.Container.Should().BeSameAs(surface.ComponentContainer);
        surface.ComponentContainer.Components.Cast<IComponent>().Should().Equal(supplied);
        surface.Host.RootComponent.Should().BeSameAs(supplied);
    }

    // Scenario: when the CreateInstance override produces nothing or a non-component object, the host must
    // reject the creation with InvalidOperationException, add nothing to the container, never ask the
    // surface for a designer and still restore the original license context.
    [WinFormsTheory]
    [InlineData(null)]
    [InlineData("text")]
    [InlineData(42)]
    public void DesignSurface_HostCreateComponent_CreateInstanceOverrideReturnsNonComponent_Throws(object? instance)
    {
        using FactorySurface surface = new();
        surface.InstanceFactory = _ => instance;
        LicenseContext contextBefore = LicenseManager.CurrentContext;

        Action action = () => surface.Host.CreateComponent(typeof(PlainComponent), "root");

        action.Should().Throw<InvalidOperationException>();
        surface.InstanceRequests.Should().Equal(typeof(PlainComponent));
        surface.ComponentContainer.Components.Count.Should().Be(0);
        surface.DesignerRequests.Should().BeEmpty();
        surface.Host.RootComponent.Should().BeNull();
        LicenseManager.CurrentContext.Should().BeSameAs(contextBefore);
    }

    // Scenario: a CreateInstance override may return a component that sites itself into the surface container
    // from its IContainer constructor. The host must apply the name requested from CreateComponent while the
    // constructor sites the component (not by renaming afterwards) and must not add it (or create its designer)
    // a second time.
    [WinFormsFact]
    public void DesignSurface_HostCreateComponent_CreateInstanceOverrideSelfSitedComponent_AppliesRequestedName()
    {
        using FactorySurface surface = new();

        IComponent created = surface.Host.CreateComponent(typeof(ContainerConstructedComponent), "selfSited");

        ContainerConstructedComponent component = created.Should().BeOfType<ContainerConstructedComponent>().Subject;
        component.ConstructedWith.Should().BeSameAs(surface.ComponentContainer);
        component.NameWhenSited.Should().Be("selfSited");
        component.Site!.Name.Should().Be("selfSited");
        surface.ComponentContainer.Components.Cast<IComponent>().Should().Equal(component);
        surface.DesignerRequests.Should().Equal(((IComponent)component, true));
    }

    // Scenario: the derived surface supplies designers. The first component added to the host must be asked
    // for a root designer and later components for ordinary designers; the host must initialize and expose
    // exactly the designers returned by the CreateDesigner override.
    [WinFormsFact]
    public void DesignSurface_HostAdd_UsesCreateDesignerOverrideForRootAndChildComponents()
    {
        using FactorySurface surface = new();
        IDesignerHost host = surface.Host;

        IComponent root = host.CreateComponent(typeof(PlainComponent), "root");
        IComponent child = host.CreateComponent(typeof(PlainComponent), "child");

        surface.DesignerRequests.Should().Equal((root, true), (child, false));
        RecordingRootDesigner rootDesigner = host.GetDesigner(root).Should().BeOfType<RecordingRootDesigner>().Subject;
        RecordingDesigner childDesigner = host.GetDesigner(child).Should().BeOfType<RecordingDesigner>().Subject;
        surface.CreatedDesigners.Should().Equal(rootDesigner, childDesigner);
        rootDesigner.Component.Should().BeSameAs(root);
        childDesigner.Component.Should().BeSameAs(child);
        host.RootComponent.Should().BeSameAs(root);
    }

    // Scenario: a CreateDesigner override that returns a designer which is not an IRootDesigner for the first
    // component must make the host reject that component as root and roll the add back, unsiting it.
    [WinFormsFact]
    public void DesignSurface_HostAdd_CreateDesignerOverrideReturnsNonRootDesignerForRoot_Throws()
    {
        using FactorySurface surface = new();
        surface.DesignerFactory = (_, _) => new RecordingDesigner();

        Action action = () => surface.Host.CreateComponent(typeof(PlainComponent), "root");

        action.Should().Throw<InvalidOperationException>();
        (IComponent rejected, bool rootDesigner) = surface.DesignerRequests.Should().ContainSingle().Subject;
        rootDesigner.Should().BeTrue();
        rejected.Site.Should().BeNull();
        surface.ComponentContainer.Components.Count.Should().Be(0);
        surface.Host.RootComponent.Should().BeNull();
    }

    // Scenario: a CreateDesigner override may decline to provide a designer for a non-root component. The
    // component must still be added and sited, just without a designer.
    [WinFormsFact]
    public void DesignSurface_HostAdd_CreateDesignerOverrideReturnsNullForChild_AddsComponentWithoutDesigner()
    {
        using FactorySurface surface = new();
        surface.DesignerFactory = (_, rootDesigner) => rootDesigner ? new RecordingRootDesigner() : null;
        IDesignerHost host = surface.Host;
        IComponent root = host.CreateComponent(typeof(PlainComponent), "root");

        IComponent child = host.CreateComponent(typeof(PlainComponent), "child");

        surface.DesignerRequests.Should().Equal((root, true), (child, false));
        host.GetDesigner(child).Should().BeNull();
        child.Site!.Name.Should().Be("child");
        surface.ComponentContainer.Components.Cast<IComponent>().Should().Equal(root, child);
    }

    // Scenario: both CreateNestedContainer overloads return a container whose components get designers from
    // the derived surface's CreateDesigner override and whose sites still resolve the designer host and
    // services the derived surface registered, while the components stay out of the surface container.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DesignSurface_CreateNestedContainer_UsesCreateDesignerOverrideAndRetainsHostServices(bool useContainerName)
    {
        using FactorySurface surface = new();
        SurfaceService surfaceService = new();
        surface.ServiceContainer.AddService(surfaceService);
        IDesignerHost host = surface.Host;
        IComponent owner = host.CreateComponent(typeof(PlainComponent), "owner");

        using INestedContainer nested = useContainerName
            ? surface.CreateNestedContainer(owner, "inner")
            : surface.CreateNestedContainer(owner);
        using PlainComponent child = new();
        nested.Add(child, "child");

        nested.Owner.Should().BeSameAs(owner);
        nested.Components.Cast<IComponent>().Should().Equal(child);
        surface.ComponentContainer.Components.Cast<IComponent>().Should().Equal(owner);
        surface.DesignerRequests.Should().Equal((owner, true), ((IComponent)child, false));
        RecordingDesigner childDesigner = host.GetDesigner(child).Should().BeOfType<RecordingDesigner>().Subject;
        childDesigner.Component.Should().BeSameAs(child);
        child.Site.Should().BeAssignableTo<INestedSite>();
        child.Site!.Container.Should().BeSameAs(nested);
        child.Site.GetService(typeof(IDesignerHost)).Should().BeSameAs(host);
        child.Site.GetService(typeof(SurfaceService)).Should().BeSameAs(surfaceService);
        child.Site.GetService(typeof(DesignSurface)).Should().BeSameAs(surface);
    }

    // Scenario: compatibility for the obsolete CreateComponent entry point. It must delegate to the derived
    // surface's CreateInstance override and return the instance when it is a component, or null otherwise.
    [WinFormsFact]
    public void DesignSurface_ObsoleteCreateComponent_DelegatesToCreateInstanceOverride()
    {
        using FactorySurface surface = new();
        using PlainComponent supplied = new();
        surface.InstanceFactory = type => type == typeof(PlainComponent) ? supplied : new object();

        IComponent? component = surface.InvokeObsoleteCreateComponent(typeof(PlainComponent));
        IComponent? nonComponent = surface.InvokeObsoleteCreateComponent(typeof(object));

        component.Should().BeSameAs(supplied);
        nonComponent.Should().BeNull();
        surface.InstanceRequests.Should().Equal(typeof(PlainComponent), typeof(object));
        surface.ObsoleteCreateComponentCalls.Should().Be(2);
        supplied.Site.Should().BeNull();
        surface.ComponentContainer.Components.Count.Should().Be(0);
    }

    private sealed class FactorySurface : DesignSurface
    {
        public Func<Type, object?>? InstanceFactory { get; set; }

        public Func<IComponent, bool, IDesigner?> DesignerFactory { get; set; } =
            (_, rootDesigner) => rootDesigner ? new RecordingRootDesigner() : new RecordingDesigner();

        public List<Type> InstanceRequests { get; } = [];

        public List<LicenseContext> ObservedLicenseContexts { get; } = [];

        public List<(IComponent Component, bool RootDesigner)> DesignerRequests { get; } = [];

        public List<IDesigner> CreatedDesigners { get; } = [];

        public int ObsoleteCreateComponentCalls { get; private set; }

        public IDesignerHost Host => (IDesignerHost)GetService(typeof(IDesignerHost))!;

        public new ServiceContainer ServiceContainer => base.ServiceContainer;

#pragma warning disable CS0618 // Type or member is obsolete
        public IComponent? InvokeObsoleteCreateComponent(Type componentType) => CreateComponent(componentType);
#pragma warning restore CS0618

        [Obsolete("Exercises the obsolete compatibility entry point.")]
        protected internal override IComponent? CreateComponent(Type componentType)
        {
            ObsoleteCreateComponentCalls++;
            return base.CreateComponent(componentType);
        }

        protected internal override object? CreateInstance(Type type)
        {
            InstanceRequests.Add(type);
            ObservedLicenseContexts.Add(LicenseManager.CurrentContext);
            return InstanceFactory is null ? base.CreateInstance(type) : InstanceFactory(type);
        }

        protected internal override IDesigner? CreateDesigner(IComponent component, bool rootDesigner)
        {
            DesignerRequests.Add((component, rootDesigner));
            IDesigner? designer = DesignerFactory(component, rootDesigner);
            if (designer is not null)
            {
                CreatedDesigners.Add(designer);
            }

            return designer;
        }
    }

    private class RecordingDesigner : IDesigner
    {
        public IComponent Component { get; private set; } = null!;

        public DesignerVerbCollection Verbs { get; } = new();

        public void DoDefaultAction()
        {
        }

        public void Initialize(IComponent component) => Component = component;

        public void Dispose()
        {
        }
    }

    private sealed class RecordingRootDesigner : RecordingDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    private sealed class PlainComponent : Component
    {
    }

    private sealed class ContainerConstructedComponent : Component
    {
        public ContainerConstructedComponent(IContainer container)
        {
            ConstructedWith = container;
            container.Add(this);
            NameWhenSited = Site?.Name;
        }

        public IContainer ConstructedWith { get; }

        public string? NameWhenSited { get; }
    }

    private sealed class SurfaceService
    {
    }
}
