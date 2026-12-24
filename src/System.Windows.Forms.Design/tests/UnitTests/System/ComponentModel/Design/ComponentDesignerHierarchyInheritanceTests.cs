// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Verifies designer tree relationships and inheritance metadata as resolved through a real designer host.
/// </summary>
public class ComponentDesignerHierarchyInheritanceTests
{
    [StaFact]
    public void TreeDesigner_Parent_ResolvesRootDesignerThroughHost()
    {
        // Every non-root designer reports the root's designer as its parent; the root has no parent.
        using HierarchyFixture fixture = new();
        IComponent first = fixture.Add("first");
        IComponent second = fixture.Add("second");

        ProbeDesigner rootDesigner = fixture.DesignerOf(fixture.Root);
        ProbeDesigner firstDesigner = fixture.DesignerOf(first);
        ProbeDesigner secondDesigner = fixture.DesignerOf(second);

        Assert.Null(((ITreeDesigner)rootDesigner).Parent);
        Assert.Null(rootDesigner.PublicParentComponent);
        Assert.Same(fixture.Root, firstDesigner.PublicParentComponent);
        Assert.Same(rootDesigner, ((ITreeDesigner)firstDesigner).Parent);
        Assert.Same(rootDesigner, ((ITreeDesigner)secondDesigner).Parent);
        Assert.Empty(((ITreeDesigner)firstDesigner).Children);
    }

    [StaFact]
    public void TreeDesigner_Children_MapsAssociatedComponentsToHostDesigners()
    {
        // Children follow association order, skip components the host does not design, and are independent of Parent.
        using HierarchyFixture fixture = new();
        IComponent first = fixture.Add("first");
        IComponent second = fixture.Add("second");
        using Component unsited = new();

        ProbeDesigner rootDesigner = fixture.DesignerOf(fixture.Root);
        ProbeDesigner firstDesigner = fixture.DesignerOf(first);
        ProbeDesigner secondDesigner = fixture.DesignerOf(second);
        rootDesigner.Associated = new object[] { second, unsited, first };
        firstDesigner.Associated = new object[] { second };

        Assert.Equal(new object[] { secondDesigner, firstDesigner }, ((ITreeDesigner)rootDesigner).Children.Cast<object>());
        Assert.Equal(new object[] { secondDesigner }, ((ITreeDesigner)firstDesigner).Children.Cast<object>());

        // Association does not reparent: the associated designer still reports the root as its parent.
        Assert.Same(rootDesigner, ((ITreeDesigner)secondDesigner).Parent);

        // Once the host removes a component, it no longer contributes a child designer.
        fixture.Host.DestroyComponent(second);

        Assert.Equal(new object[] { firstDesigner }, ((ITreeDesigner)rootDesigner).Children.Cast<object>());
        Assert.Empty(((ITreeDesigner)firstDesigner).Children);
    }

    [StaFact]
    public void TreeDesigner_Parent_FollowsOverriddenParentComponent()
    {
        // A designer can nest under a sibling; a parent the host does not design yields no parent designer.
        using HierarchyFixture fixture = new();
        IComponent container = fixture.Add("container");
        IComponent nested = fixture.Add("nested");
        using Component unsited = new();

        ProbeDesigner containerDesigner = fixture.DesignerOf(container);
        ProbeDesigner nestedDesigner = fixture.DesignerOf(nested);
        nestedDesigner.UseParentOverride = true;

        nestedDesigner.ParentOverride = container;
        Assert.Same(containerDesigner, ((ITreeDesigner)nestedDesigner).Parent);

        nestedDesigner.ParentOverride = unsited;
        Assert.Null(((ITreeDesigner)nestedDesigner).Parent);

        nestedDesigner.ParentOverride = null;
        Assert.Null(((ITreeDesigner)nestedDesigner).Parent);
    }

    public static TheoryData<InheritanceLevel?> InheritanceLevels => new()
    {
        InheritanceLevel.Inherited,
        InheritanceLevel.InheritedReadOnly,
        InheritanceLevel.NotInherited,
        (InheritanceLevel?)null
    };

    [StaTheory]
    [MemberData(nameof(InheritanceLevels))]
    public void InheritanceAttribute_FromHostService_IsExposedAndEnforced(InheritanceLevel? level)
    {
        // The designer adopts the host's inheritance answer, publishes it as metadata,
        // and the host refuses to destroy any component marked as inherited.
        using HierarchyFixture fixture = new();
        InheritanceAttribute? expected = level is { } value ? new InheritanceAttribute(value) : null;
        fixture.InheritanceService.Set("item", expected);
        IComponent item = fixture.Add("item");
        ProbeDesigner designer = fixture.DesignerOf(item);
        bool inherited = level is InheritanceLevel.Inherited or InheritanceLevel.InheritedReadOnly;

        Assert.Same(expected, designer.PublicInheritanceAttribute);
        Assert.Equal(inherited, designer.PublicInherited);
        Assert.Same(expected, fixture.DesignerOf(fixture.Root).GetInheritanceOf(designer));

        InheritanceAttribute published = Assert.IsType<InheritanceAttribute>(
            TypeDescriptor.GetAttributes(item)[typeof(InheritanceAttribute)]);
        Assert.Equal(level ?? InheritanceLevel.NotInherited, published.InheritanceLevel);

        if (expected is not null)
        {
            // A non-null answer is cached by the designer instead of being re-queried on every metadata request.
            Assert.Equal(1, fixture.InheritanceService.CallCount(item));
        }

        if (inherited)
        {
            Assert.Throws<InvalidOperationException>(() => fixture.Host.DestroyComponent(item));
            Assert.Same(item, fixture.Host.Container.Components["item"]);
            Assert.Same(designer, fixture.Host.GetDesigner(item));
        }
        else
        {
            fixture.Host.DestroyComponent(item);
            Assert.Null(fixture.Host.Container.Components["item"]);
            Assert.Null(fixture.Host.GetDesigner(item));
        }
    }

    [StaFact]
    public void InheritanceAttribute_ReadOnlyAndEditableInheritedComponents_RemainDistinguishable()
    {
        // Both inherited flavors count as inherited, but their levels stay distinct across designers and metadata,
        // and neither is dropped from the hierarchy.
        using HierarchyFixture fixture = new();
        fixture.InheritanceService.Set("editable", InheritanceAttribute.Inherited);
        fixture.InheritanceService.Set("locked", InheritanceAttribute.InheritedReadOnly);
        IComponent editable = fixture.Add("editable");
        IComponent locked = fixture.Add("locked");
        IComponent local = fixture.Add("local");

        ProbeDesigner editableDesigner = fixture.DesignerOf(editable);
        ProbeDesigner lockedDesigner = fixture.DesignerOf(locked);
        ProbeDesigner localDesigner = fixture.DesignerOf(local);

        Assert.True(editableDesigner.PublicInherited);
        Assert.True(lockedDesigner.PublicInherited);
        Assert.False(localDesigner.PublicInherited);

        Assert.Same(InheritanceAttribute.Inherited, editableDesigner.GetInheritanceOf(editableDesigner));
        Assert.Same(InheritanceAttribute.InheritedReadOnly, editableDesigner.GetInheritanceOf(lockedDesigner));
        Assert.Same(InheritanceAttribute.Inherited, lockedDesigner.GetInheritanceOf(editableDesigner));
        Assert.Same(InheritanceAttribute.NotInherited, lockedDesigner.GetInheritanceOf(localDesigner));
        Assert.Null(lockedDesigner.GetInheritanceOf(null));

        AttributeCollection editableAttributes = TypeDescriptor.GetAttributes(editable);
        AttributeCollection lockedAttributes = TypeDescriptor.GetAttributes(locked);
        Assert.True(editableAttributes.Contains(InheritanceAttribute.Inherited));
        Assert.False(editableAttributes.Contains(InheritanceAttribute.InheritedReadOnly));
        Assert.True(lockedAttributes.Contains(InheritanceAttribute.InheritedReadOnly));
        Assert.False(lockedAttributes.Contains(InheritanceAttribute.Inherited));
        Assert.True(TypeDescriptor.GetAttributes(local).Contains(InheritanceAttribute.NotInherited));

        // Inheritance does not change the designer hierarchy in either direction.
        ProbeDesigner rootDesigner = fixture.DesignerOf(fixture.Root);
        Assert.Same(rootDesigner, ((ITreeDesigner)editableDesigner).Parent);
        Assert.Same(rootDesigner, ((ITreeDesigner)lockedDesigner).Parent);

        rootDesigner.Associated = new object[] { locked, local, editable };
        Assert.Equal(
            new object[] { lockedDesigner, localDesigner, editableDesigner },
            ((ITreeDesigner)rootDesigner).Children.Cast<object>());
    }

    [StaFact]
    public void InheritanceAttribute_ExistingReadOnlyMetadata_OverridesHostAnswer()
    {
        // When metadata already marks a component read-only (as parent designers do for locked children),
        // the designer adopts that level so it agrees with what TypeDescriptor reports.
        using HierarchyFixture fixture = new();
        fixture.InheritanceService.Set("item", InheritanceAttribute.Inherited);
        IComponent item = fixture.Add("item");
        ProbeDesigner designer = fixture.DesignerOf(item);
        Assert.Same(InheritanceAttribute.Inherited, designer.PublicInheritanceAttribute);

        TypeDescriptionProvider provider = TypeDescriptor.AddAttributes(item, InheritanceAttribute.InheritedReadOnly);
        try
        {
            Assert.True(TypeDescriptor.GetAttributes(item).Contains(InheritanceAttribute.InheritedReadOnly));
            Assert.Same(InheritanceAttribute.InheritedReadOnly, designer.PublicInheritanceAttribute);
            Assert.True(designer.PublicInherited);
            Assert.Same(InheritanceAttribute.InheritedReadOnly, fixture.DesignerOf(fixture.Root).GetInheritanceOf(designer));
            Assert.Equal(1, fixture.InheritanceService.CallCount(item));
        }
        finally
        {
            TypeDescriptor.RemoveProvider(provider, item);
        }
    }

    /// <summary>
    ///  Hosts a nonvisual root and named components on a real design surface with a host-supplied inheritance service.
    /// </summary>
    private sealed class HierarchyFixture : IDisposable
    {
        private readonly ServiceContainer _parentServices = new();
        private readonly DesignSurface _surface;

        public HierarchyFixture()
        {
            _parentServices.AddService(typeof(IInheritanceService), InheritanceService);
            _surface = new DesignSurface(_parentServices);
            Host = Assert.IsAssignableFrom<IDesignerHost>(_surface.GetService(typeof(IDesignerHost)));
            Root = Host.CreateComponent(typeof(HierarchyRootComponent), "root");
        }

        public RecordingInheritanceService InheritanceService { get; } = new();

        public IDesignerHost Host { get; }

        public IComponent Root { get; }

        public IComponent Add(string name) => Host.CreateComponent(typeof(HierarchyItemComponent), name);

        public ProbeDesigner DesignerOf(IComponent component)
            => Assert.IsAssignableFrom<ProbeDesigner>(Host.GetDesigner(component));

        public void Dispose()
        {
            _surface.Dispose();
            _parentServices.Dispose();
        }
    }

    /// <summary>
    ///  Answers inheritance by site name and records how often each component is queried.
    /// </summary>
    private sealed class RecordingInheritanceService : IInheritanceService
    {
        private readonly Dictionary<string, InheritanceAttribute?> _levels = [];
        private readonly Dictionary<IComponent, int> _calls = [];

        public void Set(string name, InheritanceAttribute? attribute) => _levels[name] = attribute;

        public int CallCount(IComponent component) => _calls.GetValueOrDefault(component);

        public void AddInheritedComponents(IComponent component, IContainer container) =>
            throw new NotSupportedException();

        public InheritanceAttribute GetInheritanceAttribute(IComponent component)
        {
            _calls[component] = CallCount(component) + 1;
            string? name = component.Site?.Name;

            return name is not null && _levels.TryGetValue(name, out InheritanceAttribute? attribute)
                ? attribute!
                : InheritanceAttribute.NotInherited;
        }
    }

    /// <summary>
    ///  Exposes protected hierarchy and inheritance members and allows associations and parent to be configured.
    /// </summary>
    private class ProbeDesigner : ComponentDesigner
    {
        public ICollection Associated { get; set; } = Array.Empty<IComponent>();

        public bool UseParentOverride { get; set; }

        public IComponent? ParentOverride { get; set; }

        public override ICollection AssociatedComponents => Associated;

        protected override IComponent? ParentComponent => UseParentOverride ? ParentOverride : base.ParentComponent;

        public IComponent? PublicParentComponent => ParentComponent;

        public InheritanceAttribute? PublicInheritanceAttribute => InheritanceAttribute;

        public bool PublicInherited => Inherited;

        public InheritanceAttribute? GetInheritanceOf(ComponentDesigner? other) => InvokeGetInheritanceAttribute(other);
    }

    /// <summary>
    ///  Nonvisual root designer that avoids visual designer services and the system clipboard.
    /// </summary>
    private sealed class ProbeRootDesigner : ProbeDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    [Designer(typeof(ProbeRootDesigner), typeof(IRootDesigner))]
    private sealed class HierarchyRootComponent : Component;

    [Designer(typeof(ProbeDesigner))]
    private sealed class HierarchyItemComponent : Component;
}
