// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design.Serialization;
using System.Reflection;

namespace System.ComponentModel.Design.Tests;

public class DesignerHostComponentSitingTests
{
    private const string RootName = "root";

    [WinFormsFact]
    public void CreateComponent_Named_SitesEachComponentWithItsOwnSiteAndDesigner()
    {
        // Scenario: creating two components of the same type through a loaded host gives each one a distinct
        // design-time site and designer, raises Adding before the component is sited and Added after its designer
        // exists, and keeps the original root in place.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        IComponent root = host.RootComponent!;
        IComponentChangeService changeService = GetChangeService(host);

        List<string> events = [];
        changeService.ComponentAdding += (sender, e) =>
        {
            sender.Should().BeSameAs(host);
            e.Component!.Site.Should().BeNull();
            host.GetDesigner(e.Component).Should().BeNull();
            events.Add("Adding");
        };
        changeService.ComponentAdded += (sender, e) =>
        {
            sender.Should().BeSameAs(host);
            e.Component!.Site!.Container.Should().BeSameAs(host);
            host.GetDesigner(e.Component).Should().BeOfType<SitingDesigner>();
            events.Add($"Added:{e.Component.Site.Name}");
        };

        IComponent first = host.CreateComponent(typeof(SitingComponent), "first");
        IComponent second = host.CreateComponent(typeof(SitingComponent), "second");

        events.Should().Equal("Adding", "Added:first", "Adding", "Added:second");

        first.Should().NotBeSameAs(second);
        first.Site.Should().NotBeNull().And.NotBeSameAs(second.Site);
        AssertSited(host, first, "first");
        AssertSited(host, second, "second");

        IDesigner firstDesigner = host.GetDesigner(first)!;
        IDesigner secondDesigner = host.GetDesigner(second)!;
        firstDesigner.Should().NotBeSameAs(secondDesigner);
        firstDesigner.Component.Should().BeSameAs(first);
        secondDesigner.Component.Should().BeSameAs(second);

        host.RootComponent.Should().BeSameAs(root);
        host.RootComponentClassName.Should().Be(RootName);
        host.GetDesigner(root).Should().BeOfType<SitingRootDesigner>();
        host.Container.Components.Cast<IComponent>().Should().Equal(root, first, second);
    }

    [WinFormsFact]
    public void CreateComponent_WithoutName_UsesNameCreationServiceForUniqueNames()
    {
        // Scenario: when a name creation service is available, components created without a name receive unique
        // fabricated names that can be used to look them up in the container.
        CountingNameCreationService nameService = new();
        using ServiceContainer parentProvider = new();
        parentProvider.AddService(typeof(INameCreationService), nameService);
        using SitingSurface surface = CreateLoadedSurface(parentProvider);
        IDesignerHost host = GetHost(surface);

        IComponent first = host.CreateComponent(typeof(SitingComponent));
        IComponent second = host.CreateComponent(typeof(SitingComponent));

        nameService.CreateNameCallCount.Should().Be(2);
        AssertSited(host, first, "SitingComponent1");
        AssertSited(host, second, "SitingComponent2");
        host.Container.Components.Count.Should().Be(3);
    }

    [WinFormsFact]
    public void CreateComponent_ExplicitEmptyName_KeepsEmptyNameWithoutCreatingOne()
    {
        // Scenario: an explicitly empty name is different from an omitted one; the component is sited with the
        // empty name and the name creation service is not asked to invent a name.
        CountingNameCreationService nameService = new();
        using ServiceContainer parentProvider = new();
        parentProvider.AddService(typeof(INameCreationService), nameService);
        using SitingSurface surface = CreateLoadedSurface(parentProvider);
        IDesignerHost host = GetHost(surface);

        IComponent component = host.CreateComponent(typeof(SitingComponent), string.Empty);

        nameService.CreateNameCallCount.Should().Be(0);
        component.Site.Should().NotBeNull();
        component.Site!.Name.Should().BeEmpty();
        component.Site.Container.Should().BeSameAs(host.Container);
        host.GetDesigner(component).Should().BeOfType<SitingDesigner>();
        host.Container.Components.Cast<IComponent>().Should().Equal(host.RootComponent, component);
    }

    [WinFormsFact]
    public void CreateComponent_NameRejectedByNameCreationService_ThrowsAndLeavesComponentUnsited()
    {
        // Scenario: a name rejected by the name creation service fails the creation without adding the new instance
        // to the container or giving it a site or designer.
        CountingNameCreationService nameService = new() { RejectedName = "bad name" };
        using ServiceContainer parentProvider = new();
        parentProvider.AddService(typeof(INameCreationService), nameService);
        using SitingSurface surface = CreateLoadedSurface(parentProvider);
        IDesignerHost host = GetHost(surface);
        ChangeLog log = new(GetChangeService(host));

        Action act = () => host.CreateComponent(typeof(SitingComponent), "bad name");

        act.Should().Throw<ArgumentException>().WithParameterName("name");
        AssertNotSited(host, surface.LastCreatedComponent);
        log.Added.Should().Be(0);
        log.Removed.Should().Be(0);
        host.Container.Components.Cast<IComponent>().Should().Equal(host.RootComponent);
    }

    [WinFormsFact]
    public void CreateComponent_ComponentThatAddsItselfInConstructor_KeepsRequestedNameAndIsSitedOnce()
    {
        // Scenario: a component whose constructor adds itself to the supplied container is sited once, with the
        // requested name, rather than being added a second time by the host or renamed after Added is announced.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        IComponentChangeService changeService = GetChangeService(host);
        ChangeLog log = new(changeService);
        List<string?> addedNames = [];
        changeService.ComponentAdded += (sender, e) => addedNames.Add(e.Component!.Site?.Name);

        IComponent component = host.CreateComponent(typeof(SelfSitingComponent), "selfSited");

        component.Should().BeOfType<SelfSitingComponent>().Which.ConstructorContainer.Should().BeSameAs(host.Container);
        AssertSited(host, component, "selfSited");
        addedNames.Should().Equal("selfSited");
        log.Adding.Should().Be(1);
        log.Added.Should().Be(1);
        log.Renamed.Should().Be(0);
        host.Container.Components.Count.Should().Be(2);
    }

    public static TheoryData<Type, Type> CreateComponent_UnusableType_TestData() => new()
    {
        { typeof(ComponentWithoutUsableConstructor), typeof(MissingMethodException) },
        { typeof(object), typeof(InvalidOperationException) }
    };

    [WinFormsTheory]
    [MemberData(nameof(CreateComponent_UnusableType_TestData))]
    public void CreateComponent_UnusableType_ThrowsWithoutChangingContainer(Type componentType, Type expectedExceptionType)
    {
        // Scenario: a type with no constructor the surface can call, or a type that is not a component, fails
        // creation before anything is announced or added to the container.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        ChangeLog log = new(GetChangeService(host));

        Exception? exception = Record.Exception(() => host.CreateComponent(componentType, "unusable"));

        exception.Should().BeOfType(expectedExceptionType);
        log.Total.Should().Be(0);
        host.Container.Components.Cast<IComponent>().Should().Equal(host.RootComponent);
        host.Container.Components["unusable"].Should().BeNull();
    }

    [WinFormsTheory]
    [InlineData("first")]
    [InlineData("FIRST")]
    [InlineData(RootName)]
    public void CreateComponent_DuplicateName_ThrowsAndLeavesExistingComponentsIntact(string duplicateName)
    {
        // Scenario: names are unique without regard to case, so creating a component with a name already in use
        // fails without siting the new instance and without disturbing the component that owns the name.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        IComponent root = host.RootComponent!;
        IComponent first = host.CreateComponent(typeof(SitingComponent), "first");
        IDesigner firstDesigner = host.GetDesigner(first)!;
        ChangeLog log = new(GetChangeService(host));

        Action act = () => host.CreateComponent(typeof(SitingComponent), duplicateName);

        act.Should().Throw<ArgumentException>();
        AssertNotSited(host, surface.LastCreatedComponent);
        log.Added.Should().Be(0);
        log.Removing.Should().Be(0);
        log.Removed.Should().Be(0);
        AssertSited(host, first, "first");
        host.GetDesigner(first).Should().BeSameAs(firstDesigner);
        host.RootComponent.Should().BeSameAs(root);
        host.Container.Components.Cast<IComponent>().Should().Equal(root, first);
    }

    public static TheoryData<Type, Type> CreateComponent_DesignerFailure_TestData() => new()
    {
        { typeof(ThrowingInitializeDesignerComponent), typeof(DivideByZeroException) },
        { typeof(ThrowingConstructorDesignerComponent), typeof(TargetInvocationException) },
        { typeof(NonInitializingDesignerComponent), typeof(InvalidOperationException) }
    };

    [WinFormsTheory]
    [MemberData(nameof(CreateComponent_DesignerFailure_TestData))]
    public void CreateComponent_DesignerFailure_RemovesComponentWithoutLeavingSiteOrDesigner(Type componentType, Type expectedExceptionType)
    {
        // Scenario: when the component's designer cannot be constructed or initialized, the host backs the component
        // out again: removal is announced instead of Added, and no site, designer or container entry remains.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        List<string> events = [];
        IComponentChangeService changeService = GetChangeService(host);
        changeService.ComponentAdding += (sender, e) => events.Add("Adding");
        changeService.ComponentAdded += (sender, e) => events.Add("Added");
        changeService.ComponentRemoving += (sender, e) => events.Add("Removing");
        changeService.ComponentRemoved += (sender, e) => events.Add("Removed");

        Exception? exception = Record.Exception(() => host.CreateComponent(componentType, "broken"));

        exception.Should().BeOfType(expectedExceptionType);
        events.Should().Equal("Adding", "Removing", "Removed");
        IComponent component = surface.LastCreatedComponent;
        component.Should().BeOfType(componentType);
        AssertNotSited(host, component);
        host.Container.Components.Cast<IComponent>().Should().Equal(host.RootComponent);
        host.Container.Components["broken"].Should().BeNull();
    }

    [WinFormsFact]
    public void SiteName_Set_RaisesRenameAndUpdatesContainerLookup()
    {
        // Scenario: renaming a sited component announces the old and new names once, keeps the same site and
        // designer, and makes the component reachable only under its new name.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        IComponent component = host.CreateComponent(typeof(SitingComponent), "first");
        ISite site = component.Site!;
        IDesigner designer = host.GetDesigner(component)!;
        List<ComponentRenameEventArgs> renames = [];
        GetChangeService(host).ComponentRename += (sender, e) =>
        {
            sender.Should().BeSameAs(host);
            renames.Add(e);
        };

        site.Name = "renamed";
        site.Name = "renamed";

        renames.Should().ContainSingle();
        renames[0].Component.Should().BeSameAs(component);
        renames[0].OldName.Should().Be("first");
        renames[0].NewName.Should().Be("renamed");
        component.Site.Should().BeSameAs(site);
        host.GetDesigner(component).Should().BeSameAs(designer);
        host.Container.Components["renamed"].Should().BeSameAs(component);
        host.Container.Components["first"].Should().BeNull();
        host.Container.Components.Count.Should().Be(2);
    }

    [WinFormsTheory]
    [InlineData(RootName)]
    [InlineData("ROOT")]
    [InlineData("Second")]
    public void SiteName_SetToNameOfAnotherComponent_ThrowsAndKeepsName(string duplicateName)
    {
        // Scenario: renaming a component to a name owned by another component, in any case, is rejected without
        // a rename notification and without changing either component's name.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        IComponent first = host.CreateComponent(typeof(SitingComponent), "first");
        IComponent second = host.CreateComponent(typeof(SitingComponent), "second");
        int renameCount = 0;
        GetChangeService(host).ComponentRename += (sender, e) => renameCount++;

        Action act = () => first.Site!.Name = duplicateName;

        act.Should().Throw<InvalidOperationException>();
        renameCount.Should().Be(0);
        AssertSited(host, first, "first");
        AssertSited(host, second, "second");
        host.RootComponent!.Site!.Name.Should().Be(RootName);
    }

    [WinFormsFact]
    public void SiteName_SetToNameRejectedByNameCreationService_ThrowsAndKeepsName()
    {
        // Scenario: a unique new name that the name creation service rejects is not applied; the component keeps
        // its old name and container lookup, and no rename is announced.
        CountingNameCreationService nameService = new() { RejectedName = "bad name" };
        using ServiceContainer parentProvider = new();
        parentProvider.AddService(typeof(INameCreationService), nameService);
        using SitingSurface surface = CreateLoadedSurface(parentProvider);
        IDesignerHost host = GetHost(surface);
        IComponent first = host.CreateComponent(typeof(SitingComponent), "first");
        ChangeLog log = new(GetChangeService(host));

        Action act = () => first.Site!.Name = "bad name";

        act.Should().Throw<ArgumentException>().WithParameterName("name");
        log.Renamed.Should().Be(0);
        AssertSited(host, first, "first");
        host.Container.Components["bad name"].Should().BeNull();
    }

    [WinFormsFact]
    public void SiteName_SetCaseOnlyChange_RenamesWithoutAskingNameCreationService()
    {
        // Scenario: changing only the case of a component's own name is not a duplicate; it is applied and
        // announced without consulting the name creation service, which here would reject the new spelling.
        CountingNameCreationService nameService = new() { RejectedName = "FIRST" };
        using ServiceContainer parentProvider = new();
        parentProvider.AddService(typeof(INameCreationService), nameService);
        using SitingSurface surface = CreateLoadedSurface(parentProvider);
        IDesignerHost host = GetHost(surface);
        IComponent first = host.CreateComponent(typeof(SitingComponent), "first");
        List<ComponentRenameEventArgs> renames = [];
        GetChangeService(host).ComponentRename += (sender, e) => renames.Add(e);

        first.Site!.Name = "FIRST";

        renames.Should().ContainSingle();
        renames[0].Component.Should().BeSameAs(first);
        renames[0].OldName.Should().Be("first");
        renames[0].NewName.Should().Be("FIRST");
        AssertSited(host, first, "FIRST");
    }

    [WinFormsFact]
    public void SiteName_SetNull_RenamesToEmptyName()
    {
        // Scenario: clearing a component's name with null stores an empty name and announces that rename, while
        // the component stays sited with its designer.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        IComponent first = host.CreateComponent(typeof(SitingComponent), "first");
        IDesigner designer = host.GetDesigner(first)!;
        List<ComponentRenameEventArgs> renames = [];
        GetChangeService(host).ComponentRename += (sender, e) => renames.Add(e);

        first.Site!.Name = null;

        renames.Should().ContainSingle();
        renames[0].OldName.Should().Be("first");
        renames[0].NewName.Should().BeEmpty();
        first.Site.Name.Should().BeEmpty();
        first.Site.Container.Should().BeSameAs(host.Container);
        host.GetDesigner(first).Should().BeSameAs(designer);
        host.Container.Components["first"].Should().BeNull();
        host.Container.Components.Cast<IComponent>().Should().Contain(first);
    }

    [WinFormsTheory]
    [InlineData(null, "renamedRoot")]
    [InlineData("Sample.Namespace.root", "Sample.Namespace.renamedRoot")]
    [InlineData("Sample.Namespace.Designed", "renamedRoot")]
    public void RootSiteName_Set_KeepsRootAndUpdatesRootClassName(string? rootClassName, string expectedRootClassName)
    {
        // Scenario: renaming the root component keeps it as the root and updates the root class name: a namespace
        // in front of the old name is preserved, otherwise the class name becomes the new name.
        using SitingSurface surface = CreateLoadedSurface(rootClassName: rootClassName);
        IDesignerHost host = GetHost(surface);
        IComponent root = host.RootComponent!;
        IDesigner rootDesigner = host.GetDesigner(root)!;
        host.RootComponentClassName.Should().Be(rootClassName ?? RootName);

        root.Site!.Name = "renamedRoot";

        host.RootComponent.Should().BeSameAs(root);
        host.RootComponentClassName.Should().Be(expectedRootClassName);
        host.GetDesigner(root).Should().BeSameAs(rootDesigner);
        host.Container.Components["renamedRoot"].Should().BeSameAs(root);
        host.Container.Components[RootName].Should().BeNull();
    }

    [WinFormsFact]
    public void DestroyComponent_SitedComponent_AnnouncesRemovalAndDisposesComponentAndDesigner()
    {
        // Scenario: destroying a component announces Removing while it is still fully sited and Removed after its
        // designer and container entry are gone, then leaves it unsited and disposed so its name can be reused.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        IComponent root = host.RootComponent!;
        SitingComponent component = (SitingComponent)host.CreateComponent(typeof(SitingComponent), "first");
        SitingDesigner designer = (SitingDesigner)host.GetDesigner(component)!;
        IComponentChangeService changeService = GetChangeService(host);
        List<string> events = [];
        ComponentEventHandler removingHandler = (sender, e) =>
        {
            sender.Should().BeSameAs(host);
            e.Component.Should().BeSameAs(component);
            component.Site!.Container.Should().BeSameAs(host);
            host.GetDesigner(component).Should().BeSameAs(designer);
            designer.IsDisposed.Should().BeFalse();
            host.Container.Components["first"].Should().BeSameAs(component);
            events.Add("Removing");
        };
        ComponentEventHandler removedHandler = (sender, e) =>
        {
            sender.Should().BeSameAs(host);
            e.Component.Should().BeSameAs(component);
            host.GetDesigner(component).Should().BeNull();
            designer.IsDisposed.Should().BeTrue();
            host.Container.Components["first"].Should().BeNull();
            component.IsDisposed.Should().BeFalse();
            events.Add("Removed");
        };
        changeService.ComponentRemoving += removingHandler;
        changeService.ComponentRemoved += removedHandler;
        try
        {
            host.DestroyComponent(component);
        }
        finally
        {
            changeService.ComponentRemoving -= removingHandler;
            changeService.ComponentRemoved -= removedHandler;
        }

        events.Should().Equal("Removing", "Removed");
        AssertNotSited(host, component);
        component.IsDisposed.Should().BeTrue();
        host.RootComponent.Should().BeSameAs(root);
        host.Container.Components.Cast<IComponent>().Should().Equal(root);

        IComponent replacement = host.CreateComponent(typeof(SitingComponent), "first");
        AssertSited(host, replacement, "first");
    }

    [WinFormsFact]
    public void DestroyComponent_RootComponent_ClearsRootSoNextComponentMustProvideRootDesigner()
    {
        // Scenario: destroying the root clears the host's root state; the next component must then be able to act
        // as a root, and one that cannot is backed out without being left sited.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        SitingRootComponent root = (SitingRootComponent)host.RootComponent!;
        SitingRootDesigner rootDesigner = (SitingRootDesigner)host.GetDesigner(root)!;

        host.DestroyComponent(root);

        host.RootComponent.Should().BeNull();
        host.RootComponentClassName.Should().BeNull();
        rootDesigner.IsDisposed.Should().BeTrue();
        root.IsDisposed.Should().BeTrue();
        AssertNotSited(host, root);
        host.Container.Components.Count.Should().Be(0);

        Action createNonRoot = () => host.CreateComponent(typeof(NoRootDesignerComponent), "notRoot");
        createNonRoot.Should().Throw<InvalidOperationException>();
        surface.LastCreatedComponent.Should().BeOfType<NoRootDesignerComponent>();
        AssertNotSited(host, surface.LastCreatedComponent);
        host.RootComponent.Should().BeNull();
        host.Container.Components.Count.Should().Be(0);

        IComponent newRoot = host.CreateComponent(typeof(SitingRootComponent), "newRoot");
        host.RootComponent.Should().BeSameAs(newRoot);
        host.RootComponentClassName.Should().Be("newRoot");
        host.GetDesigner(newRoot).Should().BeOfType<SitingRootDesigner>();
        AssertSited(host, newRoot, "newRoot");
    }

    [WinFormsFact]
    public void DestroyComponent_RemovingHandlerThrows_LeavesComponentSitedAndUndisposed()
    {
        // Scenario: a Removing listener can veto destruction by throwing; the component then keeps its site,
        // designer and container entry and is neither disposed nor reported as removed.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        SitingComponent component = (SitingComponent)host.CreateComponent(typeof(SitingComponent), "first");
        SitingDesigner designer = (SitingDesigner)host.GetDesigner(component)!;
        IComponentChangeService changeService = GetChangeService(host);
        InvalidOperationException veto = new("Removal vetoed.");
        ComponentEventHandler vetoHandler = (sender, e) => throw veto;
        changeService.ComponentRemoving += vetoHandler;
        int removedCount = 0;
        changeService.ComponentRemoved += (sender, e) => removedCount++;

        Exception? exception;
        try
        {
            exception = Record.Exception(() => host.DestroyComponent(component));
        }
        finally
        {
            changeService.ComponentRemoving -= vetoHandler;
        }

        exception.Should().BeSameAs(veto);
        removedCount.Should().Be(0);
        AssertSited(host, component, "first");
        host.GetDesigner(component).Should().BeSameAs(designer);
        designer.IsDisposed.Should().BeFalse();
        component.IsDisposed.Should().BeFalse();
        host.Container.Components.Count.Should().Be(2);
    }

    [WinFormsTheory]
    [InlineData(InheritanceLevel.Inherited)]
    [InlineData(InheritanceLevel.InheritedReadOnly)]
    public void DestroyComponent_InheritedComponent_ThrowsAndKeepsComponent(InheritanceLevel inheritanceLevel)
    {
        // Scenario: inherited components cannot be destroyed; the attempt is rejected before any removal is
        // announced and the component stays sited with its designer.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        SitingComponent component = (SitingComponent)host.CreateComponent(typeof(SitingComponent), "inherited");
        IDesigner designer = host.GetDesigner(component)!;
        ChangeLog log = new(GetChangeService(host));
        TypeDescriptionProvider provider = TypeDescriptor.AddAttributes(component, new InheritanceAttribute(inheritanceLevel));
        try
        {
            Action act = () => host.DestroyComponent(component);

            act.Should().Throw<InvalidOperationException>();
            log.Total.Should().Be(0);
            AssertSited(host, component, "inherited");
            host.GetDesigner(component).Should().BeSameAs(designer);
            component.IsDisposed.Should().BeFalse();
        }
        finally
        {
            TypeDescriptor.RemoveProvider(provider, component);
        }
    }

    [WinFormsFact]
    public void DestroyComponent_ComponentFromAnotherContainer_DoesNotChangeHost()
    {
        // Scenario: destroying a component that the host never sited raises no host notifications and leaves the
        // host's root and container untouched.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);
        IComponent root = host.RootComponent!;
        IComponent first = host.CreateComponent(typeof(SitingComponent), "first");
        using Container otherContainer = new();
        using SitingComponent foreign = new();
        otherContainer.Add(foreign, "first");
        ChangeLog log = new(GetChangeService(host));

        host.DestroyComponent(foreign);

        foreign.IsDisposed.Should().BeTrue();
        otherContainer.Components.Cast<IComponent>().Should().NotContain(foreign);
        log.Total.Should().Be(0);
        host.RootComponent.Should().BeSameAs(root);
        AssertSited(host, first, "first");
        host.Container.Components.Cast<IComponent>().Should().Equal(root, first);
    }

    [WinFormsFact]
    public void DestroyComponent_NullComponent_ThrowsArgumentNullException()
    {
        // Scenario: destroying a null component is rejected as an argument error.
        using SitingSurface surface = CreateLoadedSurface();
        IDesignerHost host = GetHost(surface);

        Action act = () => host.DestroyComponent(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("component");
        host.Container.Components.Count.Should().Be(1);
    }

    private static SitingSurface CreateLoadedSurface(IServiceProvider? parentProvider = null, string? rootClassName = null)
    {
        SitingSurface surface = parentProvider is null ? new() : new(parentProvider);
        surface.BeginLoad(new NamedRootLoader(rootClassName));
        surface.IsLoaded.Should().BeTrue();
        surface.LoadErrors.Cast<object>().Should().BeEmpty();
        return surface;
    }

    private static IDesignerHost GetHost(DesignSurface surface) =>
        surface.GetService(typeof(IDesignerHost)).Should().BeAssignableTo<IDesignerHost>().Subject;

    private static IComponentChangeService GetChangeService(IDesignerHost host) =>
        host.GetService(typeof(IComponentChangeService)).Should().BeAssignableTo<IComponentChangeService>().Subject;

    private static void AssertSited(IDesignerHost host, IComponent component, string expectedName)
    {
        component.Site.Should().NotBeNull();
        ISite site = component.Site!;
        site.Component.Should().BeSameAs(component);
        site.Container.Should().BeSameAs(host.Container);
        site.DesignMode.Should().BeTrue();
        site.Name.Should().Be(expectedName);
        host.Container.Components[expectedName].Should().BeSameAs(component);
        IDesigner? designer = host.GetDesigner(component);
        designer.Should().NotBeNull();
        designer!.Component.Should().BeSameAs(component);
    }

    private static void AssertNotSited(IDesignerHost host, IComponent component)
    {
        component.Site.Should().BeNull();
        host.GetDesigner(component).Should().BeNull();
        host.Container.Components.Cast<IComponent>().Should().NotContain(component);
    }

    private sealed class SitingSurface : DesignSurface
    {
        public SitingSurface()
        {
        }

        public SitingSurface(IServiceProvider parentProvider) : base(parentProvider)
        {
        }

        public IComponent LastCreatedComponent { get; private set; } = null!;

        protected internal override object? CreateInstance(Type type)
        {
            object? instance = base.CreateInstance(type);
            if (instance is IComponent component)
            {
                LastCreatedComponent = component;
            }

            return instance;
        }
    }

    private sealed class NamedRootLoader(string? rootClassName) : DesignerLoader
    {
        public override void BeginLoad(IDesignerLoaderHost host)
        {
            host.CreateComponent(typeof(SitingRootComponent), RootName);
            host.EndLoad(baseClassName: rootClassName!, successful: true, errorCollection: null);
        }

        public override void Dispose()
        {
        }
    }

    private sealed class ChangeLog
    {
        public ChangeLog(IComponentChangeService changeService)
        {
            changeService.ComponentAdding += (sender, e) => Adding++;
            changeService.ComponentAdded += (sender, e) => Added++;
            changeService.ComponentRemoving += (sender, e) => Removing++;
            changeService.ComponentRemoved += (sender, e) => Removed++;
            changeService.ComponentRename += (sender, e) => Renamed++;
        }

        public int Adding { get; private set; }

        public int Added { get; private set; }

        public int Removing { get; private set; }

        public int Removed { get; private set; }

        public int Renamed { get; private set; }

        public int Total => Adding + Added + Removing + Removed + Renamed;
    }

    private sealed class CountingNameCreationService : INameCreationService
    {
        public int CreateNameCallCount { get; private set; }

        public string? RejectedName { get; init; }

        public string CreateName(IContainer? container, Type dataType)
        {
            CreateNameCallCount++;
            return $"{dataType.Name}{CreateNameCallCount}";
        }

        public bool IsValidName(string name) => name != RejectedName;

        public void ValidateName(string name)
        {
            if (!IsValidName(name))
            {
                throw new ArgumentException($"'{name}' is not a valid name.", nameof(name));
            }
        }
    }

    private class SitingDesigner : IDesigner
    {
        public IComponent Component { get; protected set; } = null!;

        public bool IsDisposed { get; private set; }

        public DesignerVerbCollection Verbs { get; } = [];

        public void DoDefaultAction()
        {
        }

        public void Dispose() => IsDisposed = true;

        public virtual void Initialize(IComponent component) => Component = component;
    }

    private sealed class SitingRootDesigner : SitingDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies { get; } = [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    private sealed class ThrowingInitializeDesigner : SitingDesigner
    {
        public override void Initialize(IComponent component) => throw new DivideByZeroException();
    }

    private sealed class ThrowingConstructorDesigner : SitingDesigner
    {
        public ThrowingConstructorDesigner() => throw new DivideByZeroException();
    }

    private sealed class NonInitializingDesigner : SitingDesigner
    {
        public override void Initialize(IComponent component)
        {
        }
    }

    [Designer(typeof(SitingDesigner))]
    private class SitingComponent : Component
    {
        public SitingComponent() => Disposed += (sender, e) => IsDisposed = true;

        public bool IsDisposed { get; private set; }
    }

    [Designer(typeof(SitingRootDesigner), typeof(IRootDesigner))]
    private sealed class SitingRootComponent : SitingComponent
    {
    }

    // Registers a designer that is not an IRootDesigner as its root designer, so it cannot be a root component.
    [Designer(typeof(SitingDesigner))]
    [Designer(typeof(SitingDesigner), typeof(IRootDesigner))]
    private sealed class NoRootDesignerComponent : Component
    {
    }

    [Designer(typeof(SitingDesigner))]
    private sealed class SelfSitingComponent : Component
    {
        public SelfSitingComponent(IContainer container)
        {
            ConstructorContainer = container;
            container.Add(this);
        }

        public IContainer ConstructorContainer { get; }
    }

    [Designer(typeof(SitingDesigner))]
    private sealed class ComponentWithoutUsableConstructor : Component
    {
        public ComponentWithoutUsableConstructor(int value) => Value = value;

        public int Value { get; }
    }

    [Designer(typeof(ThrowingInitializeDesigner))]
    private sealed class ThrowingInitializeDesignerComponent : Component
    {
    }

    [Designer(typeof(ThrowingConstructorDesigner))]
    private sealed class ThrowingConstructorDesignerComponent : Component
    {
    }

    [Designer(typeof(NonInitializingDesigner))]
    private sealed class NonInitializingDesignerComponent : Component
    {
    }
}
