// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design.Serialization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Moq;

namespace System.ComponentModel.Design.Tests;

public class InheritanceServiceTests
{
    [Fact]
    public void InheritanceService_Constructor()
    {
        // A new service has no inheritance information for any component.
        using InheritanceService service = new();
        using ChildComponent component = new();

        service.GetInheritanceAttribute(component).Should().BeSameAs(InheritanceAttribute.Default);
    }

    [Fact]
    public void GetInheritanceAttribute_NullComponent_ThrowsArgumentNullException()
    {
        // Lookups require a component key.
        using InheritanceService service = new();

        Action action = () => service.GetInheritanceAttribute(null!);

        action.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AddInheritedComponents_WalksBaseTypes_AddsVisibleFieldsAsInherited()
    {
        // Every non-private component field declared anywhere in the hierarchy is added under its field name
        // and reported as inherited.
        using InheritanceService service = new();
        using Container container = new();
        using DerivedRoot root = new();

        service.AddInheritedComponents(root, container);

        container.Components.Cast<IComponent>().Should().HaveCount(5).And.Contain(
            [root.DerivedField, root.PublicField, root.ProtectedValue, root.ProtectedInternalField, root.PrivateProtectedValue]);

        container.Components[nameof(DerivedRoot.DerivedField)].Should().BeSameAs(root.DerivedField);
        container.Components[nameof(BaseRoot.PublicField)].Should().BeSameAs(root.PublicField);
        container.Components["ProtectedField"].Should().BeSameAs(root.ProtectedValue);
        container.Components[nameof(BaseRoot.ProtectedInternalField)].Should().BeSameAs(root.ProtectedInternalField);
        container.Components["PrivateProtectedField"].Should().BeSameAs(root.PrivateProtectedValue);

        service.GetInheritanceAttribute(root.DerivedField).Should().BeSameAs(InheritanceAttribute.Inherited);
        service.GetInheritanceAttribute(root.PublicField).Should().BeSameAs(InheritanceAttribute.Inherited);
        service.GetInheritanceAttribute(root.ProtectedValue).Should().BeSameAs(InheritanceAttribute.Inherited);
        service.GetInheritanceAttribute(root.ProtectedInternalField).Should().BeSameAs(InheritanceAttribute.Inherited);
        service.GetInheritanceAttribute(root.PrivateProtectedValue).Should().BeSameAs(InheritanceAttribute.Inherited);
    }

    [Fact]
    public void AddInheritedComponents_PrivateAndInternalFields_RecordedAsReadOnlyButNotAdded()
    {
        // Private and internal component fields are hidden from the designer: they stay out of the container but
        // are remembered as read-only inherited in case something else sites them later.
        using InheritanceService service = new();
        using Container container = new();
        using DerivedRoot root = new();

        service.AddInheritedComponents(root, container);

        container.Components.Cast<IComponent>().Should().NotContain(root.PrivateValue);
        container.Components.Cast<IComponent>().Should().NotContain(root.InternalValue);
        root.PrivateValue.Site.Should().BeNull();
        root.InternalValue.Site.Should().BeNull();

        service.GetInheritanceAttribute(root.PrivateValue).Should().BeSameAs(InheritanceAttribute.InheritedReadOnly);
        service.GetInheritanceAttribute(root.InternalValue).Should().BeSameAs(InheritanceAttribute.InheritedReadOnly);
    }

    [Fact]
    public void AddInheritedComponents_IneligibleMembers_AreIgnored()
    {
        // Null component fields, fields not typed as components, static fields and the root itself are not
        // inherited components.
        using InheritanceService service = new();
        using Container container = new();
        using DerivedRoot root = new();

        service.AddInheritedComponents(root, container);

        root.NullValue.Should().BeNull();
        container.Components[nameof(BaseRoot.ObjectTypedField)].Should().BeNull();
        container.Components["NullField"].Should().BeNull();
        container.Components["s_staticField"].Should().BeNull();
        container.Components.Count.Should().Be(5);

        service.GetInheritanceAttribute((IComponent)root.ObjectTypedField).Should().BeSameAs(InheritanceAttribute.Default);
        service.GetInheritanceAttribute(BaseRoot.StaticValue).Should().BeSameAs(InheritanceAttribute.Default);
        service.GetInheritanceAttribute(root).Should().BeSameAs(InheritanceAttribute.Default);
    }

    [Fact]
    public void AddInheritedComponents_CalledTwice_DoesNotAddDuplicates()
    {
        // Rescanning the same component neither re-adds known components nor changes their inheritance level.
        using InheritanceService service = new();
        using RecordingContainer container = new();
        using DerivedRoot root = new();

        service.AddInheritedComponents(root, container);
        container.AddedNames.Should().HaveCount(5);
        container.AddedNames.Clear();

        service.AddInheritedComponents(root, container);

        container.AddedNames.Should().BeEmpty();
        container.Components.Count.Should().Be(5);
        service.GetInheritanceAttribute(root.PublicField).Should().BeSameAs(InheritanceAttribute.Inherited);
        service.GetInheritanceAttribute(root.PrivateValue).Should().BeSameAs(InheritanceAttribute.InheritedReadOnly);
    }

    [Fact]
    public void AddInheritedComponents_ContainerRejectsComponent_ContinuesWithRemainingFields()
    {
        // A container failure for one inherited field (here a duplicate name) is swallowed: the component is still
        // tracked as inherited and the remaining fields are still added.
        using InheritanceService service = new();
        using Container container = new();
        using ChildComponent existing = new();
        container.Add(existing, nameof(BaseRoot.PublicField));
        using DerivedRoot root = new();

        service.AddInheritedComponents(root, container);

        container.Components[nameof(BaseRoot.PublicField)].Should().BeSameAs(existing);
        root.PublicField.Site.Should().BeNull();
        service.GetInheritanceAttribute(root.PublicField).Should().BeSameAs(InheritanceAttribute.Inherited);
        container.Components[nameof(DerivedRoot.DerivedField)].Should().BeSameAs(root.DerivedField);
        container.Components.Count.Should().Be(5);
    }

    [Fact]
    public void AddInheritedComponents_AccessedThroughProperty_UsesPropertyNameAndGetterVisibility()
    {
        // A field marked with AccessedThroughPropertyAttribute is published under the property's name, its
        // visibility comes from the property getter (which is never invoked), and write-only properties are
        // skipped entirely.
        using InheritanceService service = new();
        using Container container = new();
        using PropertyBackedRoot root = new();

        service.AddInheritedComponents(root, container);

        container.Components.Count.Should().Be(1);
        container.Components["Exposed"].Should().BeSameAs(root.ExposedValue);
        container.Components["_exposed"].Should().BeNull();
        service.GetInheritanceAttribute(root.ExposedValue).Should().BeSameAs(InheritanceAttribute.Inherited);

        root.HiddenValue.Site.Should().BeNull();
        service.GetInheritanceAttribute(root.HiddenValue).Should().BeSameAs(InheritanceAttribute.InheritedReadOnly);

        root.WriteOnlyValue.Site.Should().BeNull();
        service.GetInheritanceAttribute(root.WriteOnlyValue).Should().BeSameAs(InheritanceAttribute.Default);
    }

    [Fact]
    public void AddInheritedComponents_PassesComponentTypeToVirtualOverload()
    {
        // The public overload starts the walk at the component's runtime type through the protected virtual overload.
        using TypeRecordingInheritanceService service = new();
        using Container container = new();
        using DerivedRoot root = new();

        service.AddInheritedComponents(root, container);

        service.RecordedTypes.Should().Equal(typeof(DerivedRoot));
        service.RecordedComponents.Should().ContainSingle().Which.Should().BeSameAs(root);
        service.RecordedContainers.Should().ContainSingle().Which.Should().BeSameAs(container);
        container.Components.Count.Should().Be(5);
    }

    [Fact]
    public void AddInheritedComponents_BaseTypeStart_SkipsMoreDerivedFields()
    {
        // Starting the walk at a base type only inspects that type and its ancestors.
        using PublicInheritanceService service = new();
        using Container container = new();
        using DerivedRoot root = new();

        service.AddFromType(typeof(BaseRoot), root, container);

        container.Components[nameof(DerivedRoot.DerivedField)].Should().BeNull();
        service.GetInheritanceAttribute(root.DerivedField).Should().BeSameAs(InheritanceAttribute.Default);
        container.Components[nameof(BaseRoot.PublicField)].Should().BeSameAs(root.PublicField);
        container.Components.Count.Should().Be(4);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(typeof(object))]
    [InlineData(typeof(string))]
    public void AddInheritedComponents_NullOrNonComponentType_DoesNothing(Type? type)
    {
        // The walk only runs for component types; anything else returns without touching the container.
        using PublicInheritanceService service = new();
        using Container container = new();
        using DerivedRoot root = new();

        service.AddFromType(type, root, container);

        container.Components.Count.Should().Be(0);
        service.GetInheritanceAttribute(root.PublicField).Should().BeSameAs(InheritanceAttribute.Default);
        service.GetInheritanceAttribute(root.PrivateValue).Should().BeSameAs(InheritanceAttribute.Default);
    }

    [Fact]
    public void AddInheritedComponents_IgnoreInheritedMemberOverride_ExcludesVisibleMember()
    {
        // A derived service can exclude a visible member: it is not added and is downgraded to read-only.
        using FilteringInheritanceService service = new()
        {
            Filter = (member, _) => member.Name == nameof(BaseRoot.PublicField)
        };

        using Container container = new();
        using DerivedRoot root = new();

        service.AddInheritedComponents(root, container);

        container.Components[nameof(BaseRoot.PublicField)].Should().BeNull();
        root.PublicField.Site.Should().BeNull();
        service.GetInheritanceAttribute(root.PublicField).Should().BeSameAs(InheritanceAttribute.InheritedReadOnly);
        container.Components["ProtectedField"].Should().BeSameAs(root.ProtectedValue);
        service.GetInheritanceAttribute(root.ProtectedValue).Should().BeSameAs(InheritanceAttribute.Inherited);
    }

    [Fact]
    public void AddInheritedComponents_IgnoreInheritedMemberOverride_IncludesPrivateMembersAsReadOnly()
    {
        // A derived service can surface private and internal members; they are added to the container but stay
        // read-only because their declared visibility still applies.
        using FilteringInheritanceService service = new()
        {
            Filter = (_, _) => false
        };

        using Container container = new();
        using DerivedRoot root = new();

        service.AddInheritedComponents(root, container);

        container.Components.Count.Should().Be(7);
        container.Components["_privateField"].Should().BeSameAs(root.PrivateValue);
        container.Components["_internalField"].Should().BeSameAs(root.InternalValue);
        service.GetInheritanceAttribute(root.PrivateValue).Should().BeSameAs(InheritanceAttribute.InheritedReadOnly);
        service.GetInheritanceAttribute(root.InternalValue).Should().BeSameAs(InheritanceAttribute.InheritedReadOnly);
        service.GetInheritanceAttribute(root.PublicField).Should().BeSameAs(InheritanceAttribute.Inherited);
    }

    [Fact]
    public void AddInheritedComponents_IgnoreInheritedMember_ReceivesResolvedMemberAndComponent()
    {
        // The hook sees each eligible member once with the scanned component; property-backed fields are reported
        // as their getter, and write-only or ineligible members never reach the hook.
        using FilteringInheritanceService service = new();
        using Container container = new();
        using PropertyBackedRoot root = new();

        service.AddInheritedComponents(root, container);

        service.Calls.Should().OnlyContain(call => ReferenceEquals(call.Component, root));
        service.Calls.Select(call => call.Member).Should().HaveCount(2).And.Contain(
            [
                typeof(PropertyBackedRoot).GetProperty("Exposed", BindingFlags.Instance | BindingFlags.NonPublic)!.GetGetMethod(nonPublic: true)!,
                typeof(PropertyBackedRoot).GetProperty(nameof(PropertyBackedRoot.Hidden))!.GetGetMethod(nonPublic: true)!
            ]);
    }

    [StaFact]
    public void AddInheritedComponents_SitedRoot_InvalidNameIsTrackedButNotAdded()
    {
        // When the root is sited, the site's name creation service vets each inherited name; rejected names are
        // still tracked as inherited but are not added to the designer container.
        Mock<INameCreationService> nameService = new();
        nameService
            .Setup(s => s.IsValidName(It.IsAny<string>()))
            .Returns((string name) => name != "ProtectedField");
        using ServiceContainer parentServices = new();
        parentServices.AddService(typeof(INameCreationService), nameService.Object);
        using DesignSurface surface = new(parentServices);
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        DesignerDerivedRoot root = (DesignerDerivedRoot)host.CreateComponent(typeof(DesignerDerivedRoot), "root");
        using InheritanceService service = new();

        service.AddInheritedComponents(root, host.Container);

        nameService.Verify(s => s.IsValidName("ProtectedField"), Times.Once());
        host.Container.Components["ProtectedField"].Should().BeNull();
        root.ProtectedValue.Site.Should().BeNull();
        service.GetInheritanceAttribute(root.ProtectedValue).Should().BeSameAs(InheritanceAttribute.Inherited);

        host.Container.Components[nameof(BaseRoot.PublicField)].Should().BeSameAs(root.PublicField);
        root.PublicField.Site!.Container.Should().BeSameAs(host.Container);
        service.GetInheritanceAttribute(root.PublicField).Should().BeSameAs(InheritanceAttribute.Inherited);
    }

    [StaFact]
    public void AddInheritedComponents_ComponentsAddedWhileSiting_InheritLevelFromContainer()
    {
        // Components that an inherited component adds while it is being sited are tracked too: siblings added to
        // the designer container or to another component's nested container are read-only, while children added to
        // its own nested container share its level.
        using DesignSurface surface = new();
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        SelfPopulatingRoot root = (SelfPopulatingRoot)host.CreateComponent(typeof(SelfPopulatingRoot), "root");
        using InheritanceService service = new();

        service.AddInheritedComponents(root, host.Container);

        SelfPopulatingComponent populating = root.PopulatingValue;
        host.Container.Components["Populating"].Should().BeSameAs(populating);
        service.GetInheritanceAttribute(populating).Should().BeSameAs(InheritanceAttribute.Inherited);

        host.Container.Components[SelfPopulatingComponent.SiblingName].Should().BeSameAs(populating.Sibling);
        service.GetInheritanceAttribute(populating.Sibling).Should().BeSameAs(InheritanceAttribute.InheritedReadOnly);

        populating.NestedChild.Site!.Container.Should().BeAssignableTo<INestedContainer>()
            .Which.Owner.Should().BeSameAs(populating);
        service.GetInheritanceAttribute(populating.NestedChild).Should().BeSameAs(InheritanceAttribute.Inherited);

        populating.ForeignNestedChild.Site!.Container.Should().BeAssignableTo<INestedContainer>()
            .Which.Owner.Should().BeSameAs(root);
        service.GetInheritanceAttribute(populating.ForeignNestedChild).Should().BeSameAs(InheritanceAttribute.InheritedReadOnly);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddInheritedComponents_SitedRoot_UnsubscribesFromComponentAdding(bool nameServiceThrows)
    {
        // The scan listens to ComponentAdding only while it runs and always detaches the same handler, even when a
        // site service throws part way through, so a long-lived change service does not keep the scan alive.
        Mock<IComponentChangeService> changeService = new();
        ComponentEventHandler? added = null;
        ComponentEventHandler? removed = null;
        changeService.SetupAdd(c => c.ComponentAdding += It.IsAny<ComponentEventHandler>())
            .Callback<ComponentEventHandler>(handler => added = handler);
        changeService.SetupRemove(c => c.ComponentAdding -= It.IsAny<ComponentEventHandler>())
            .Callback<ComponentEventHandler>(handler => removed = handler);

        Mock<INameCreationService> nameService = new();
        if (nameServiceThrows)
        {
            nameService.Setup(s => s.IsValidName(It.IsAny<string>())).Throws<InvalidOperationException>();
        }
        else
        {
            nameService.Setup(s => s.IsValidName(It.IsAny<string>())).Returns(true);
        }

        Mock<ISite> site = new();
        site.Setup(s => s.GetService(typeof(IComponentChangeService))).Returns(changeService.Object);
        site.Setup(s => s.GetService(typeof(INameCreationService))).Returns(nameService.Object);

        using InheritanceService service = new();
        using Container container = new();
        using DerivedRoot root = new() { Site = site.Object };

        Action action = () => service.AddInheritedComponents(root, container);

        if (nameServiceThrows)
        {
            action.Should().Throw<InvalidOperationException>();
            container.Components.Count.Should().Be(0);
        }
        else
        {
            action.Should().NotThrow();
            container.Components.Count.Should().Be(5);
        }

        changeService.VerifyAdd(c => c.ComponentAdding += It.IsAny<ComponentEventHandler>(), Times.Once());
        changeService.VerifyRemove(c => c.ComponentAdding -= It.IsAny<ComponentEventHandler>(), Times.Once());
        added.Should().NotBeNull();
        removed.Should().Be(added);
    }

    [Fact]
    public void Dispose_ClearsAndReleasesCachedInheritanceState()
    {
        // Disposing empties the cached component map and drops the service's reference to it; a second dispose is
        // harmless.
        InheritanceService service = new();
        using Container container = new();
        using DerivedRoot root = new();
        service.AddInheritedComponents(root, container);
        Dictionary<IComponent, InheritanceAttribute> cache = service.TestAccessor.Dynamic._inheritedComponents;
        cache.Should().HaveCount(7);

        service.Dispose();

        cache.Should().BeEmpty();
        ((object?)service.TestAccessor.Dynamic._inheritedComponents).Should().BeNull();
        service.Invoking(s => s.Dispose()).Should().NotThrow();
    }

    [Fact]
    public void Dispose_RoutesThroughVirtualDisposeAndKeepsStateWhenNotDisposing()
    {
        // Dispose() calls the virtual Dispose(true); a finalizer-style Dispose(false) leaves cached state intact.
        RecordingDisposeInheritanceService service = new();
        using Container container = new();
        using DerivedRoot root = new();
        service.AddInheritedComponents(root, container);

        service.DisposeCore(disposing: false);

        service.DisposingValues.Should().Equal(false);
        service.GetInheritanceAttribute(root.PublicField).Should().BeSameAs(InheritanceAttribute.Inherited);

        service.Dispose();

        service.DisposingValues.Should().Equal(false, true);
        ((object?)service.TestAccessor.Dynamic._inheritedComponents).Should().BeNull();
    }

    private sealed class ChildComponent : Component;

    private sealed class RecordingContainer : Container
    {
        public List<string?> AddedNames { get; } = [];

        public override void Add(IComponent? component, string? name)
        {
            AddedNames.Add(name);
            base.Add(component, name);
        }
    }

    private class BaseRoot : Component
    {
        private static readonly ChildComponent s_staticField = new();

        public ChildComponent PublicField = new();
        protected ChildComponent ProtectedField = new();
        protected internal ChildComponent ProtectedInternalField = new();
        private protected ChildComponent PrivateProtectedField = new();
        internal ChildComponent _internalField = new();
#pragma warning disable CS0649 // Intentionally never assigned so the scan sees a null component field.
        protected ChildComponent? NullField;
#pragma warning restore CS0649
        public object ObjectTypedField = new ChildComponent();
        private readonly ChildComponent _privateField = new();
        protected string TextField = "text";

        public static ChildComponent StaticValue => s_staticField;
        public ChildComponent ProtectedValue => ProtectedField;
        public ChildComponent PrivateProtectedValue => PrivateProtectedField;
        public ChildComponent? NullValue => NullField;
        public ChildComponent PrivateValue => _privateField;
        public ChildComponent InternalValue => _internalField;
        public string Text => TextField;
    }

    private class DerivedRoot : BaseRoot
    {
        public ChildComponent DerivedField = new();
    }

    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class DesignerDerivedRoot : DerivedRoot;

    private class PropertyBackedRoot : Component
    {
        [AccessedThroughProperty(nameof(Exposed))]
        private ChildComponent _exposed = new();

        [AccessedThroughProperty(nameof(Hidden))]
        private ChildComponent _hidden = new();

        [AccessedThroughProperty(nameof(WriteOnly))]
        private ChildComponent _writeOnly = new();

        protected ChildComponent Exposed
        {
            get => throw new InvalidOperationException("Discovery must read the backing field, not call the getter.");
            set => _exposed = value;
        }

        public ChildComponent Hidden
        {
            private get => throw new InvalidOperationException("Discovery must read the backing field, not call the getter.");
            set => _hidden = value;
        }

        public ChildComponent WriteOnly
        {
            set => _writeOnly = value;
        }

        public ChildComponent ExposedValue => _exposed;
        public ChildComponent HiddenValue => _hidden;
        public ChildComponent WriteOnlyValue => _writeOnly;
    }

    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private class SelfPopulatingRoot : Component
    {
        protected SelfPopulatingComponent Populating = new();

        public SelfPopulatingComponent PopulatingValue => Populating;
    }

    /// <summary>
    ///  Adds a sibling to its site's container, a child to its own nested container and a child to the root's
    ///  nested container when it is first sited.
    /// </summary>
    private sealed class SelfPopulatingComponent : Component
    {
        public const string SiblingName = "AddedWhileSiting";

        public ChildComponent Sibling { get; } = new();

        public ChildComponent NestedChild { get; } = new();

        public ChildComponent ForeignNestedChild { get; } = new();

        public override ISite? Site
        {
            get => base.Site;
            set
            {
                base.Site = value;
                if (value is not null && Sibling.Site is null)
                {
                    value.Container!.Add(Sibling, SiblingName);
                    INestedContainer nested = (INestedContainer)value.GetService(typeof(INestedContainer))!;
                    nested.Add(NestedChild, "Nested");

                    IDesignerHost host = (IDesignerHost)value.GetService(typeof(IDesignerHost))!;
                    INestedContainer rootNested = (INestedContainer)host.RootComponent.Site!.GetService(typeof(INestedContainer))!;
                    rootNested.Add(ForeignNestedChild, "ForeignNested");
                }
            }
        }
    }

    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    private sealed class PublicInheritanceService : InheritanceService
    {
        public void AddFromType(Type? type, IComponent component, IContainer container)
            => AddInheritedComponents(type, component, container);
    }

    private sealed class TypeRecordingInheritanceService : InheritanceService
    {
        public List<Type?> RecordedTypes { get; } = [];
        public List<IComponent> RecordedComponents { get; } = [];
        public List<IContainer> RecordedContainers { get; } = [];

        protected override void AddInheritedComponents(Type? type, IComponent component, IContainer container)
        {
            RecordedTypes.Add(type);
            RecordedComponents.Add(component);
            RecordedContainers.Add(container);
            base.AddInheritedComponents(type, component, container);
        }
    }

    private sealed class FilteringInheritanceService : InheritanceService
    {
        public Func<MemberInfo, IComponent?, bool>? Filter { get; init; }

        public List<(MemberInfo Member, IComponent? Component)> Calls { get; } = [];

        protected override bool IgnoreInheritedMember(MemberInfo member, IComponent? component)
        {
            Calls.Add((member, component));
            return Filter?.Invoke(member, component) ?? base.IgnoreInheritedMember(member, component);
        }
    }

    private sealed class RecordingDisposeInheritanceService : InheritanceService
    {
        public List<bool> DisposingValues { get; } = [];

        public void DisposeCore(bool disposing) => Dispose(disposing);

        protected override void Dispose(bool disposing)
        {
            DisposingValues.Add(disposing);
            base.Dispose(disposing);
        }
    }
}
