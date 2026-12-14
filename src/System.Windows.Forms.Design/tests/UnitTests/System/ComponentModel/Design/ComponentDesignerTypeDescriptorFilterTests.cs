// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Verifies that <see cref="ComponentDesigner"/> filtering hooks shape the descriptors that
///  <see cref="TypeDescriptor"/> reports for a component sited in a real designer host.
/// </summary>
public class ComponentDesignerTypeDescriptorFilterTests
{
    private const string RuntimeDescription = "Runtime description";
    private const string DesignTimeDescription = "Design-time description";

    [StaFact]
    public void FilterHooks_SitedComponent_HostSeesFilteredDescriptors()
    {
        // A designer subclass adds, removes and replaces members; the host's type descriptor
        // filter must surface those edits, running each pre-filter before its post-filter.
        using DesignSurface surface = new();
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        host.CreateComponent(typeof(RootComponent), "root");
        FilteredComponent component = (FilteredComponent)host.CreateComponent(typeof(FilteredComponent), "filtered");
        FilteringDesigner designer = Assert.IsType<FilteringDesigner>(host.GetDesigner(component));
        designer.DesignTimeNote = "note";

        TypeDescriptor.Refresh(component);
        designer.Log.Clear();
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(component);
        Assert.Equal(["PreFilterProperties", "PostFilterProperties:Secret removed"], designer.Log);

        Assert.Null(properties[nameof(FilteredComponent.Secret)]);
        PropertyDescriptor caption = properties[nameof(FilteredComponent.Caption)]!;
        Assert.Equal("Filtered", caption.Category);
        PropertyDescriptor note = properties[nameof(FilteringDesigner.DesignTimeNote)]!;
        Assert.NotNull(note);
        Assert.Equal("note", note.GetValue(component));

        designer.Log.Clear();
        EventDescriptorCollection events = TypeDescriptor.GetEvents(component);
        Assert.Equal(["PreFilterEvents", "PostFilterEvents:Changed removed"], designer.Log);
        Assert.Null(events[nameof(FilteredComponent.Changed)]);

        designer.Log.Clear();
        AttributeCollection attributes = TypeDescriptor.GetAttributes(component);
        Assert.Equal(["PreFilterAttributes", "PostFilterAttributes:Description replaced"], designer.Log);
        Assert.Equal(DesignTimeDescription, ((DescriptionAttribute)attributes[typeof(DescriptionAttribute)]!).Description);
    }

    [StaFact]
    public void FilterHooks_RuntimeDescriptors_AreNotPermanentlyAltered()
    {
        // Filtering is a design-time view only: the component type, other unsited instances and the
        // component itself once removed from the host all expose the unfiltered runtime descriptors.
        using DesignSurface surface = new();
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        host.CreateComponent(typeof(RootComponent), "root");
        using FilteredComponent component = (FilteredComponent)host.CreateComponent(typeof(FilteredComponent), "filtered");
        Assert.Null(TypeDescriptor.GetProperties(component)[nameof(FilteredComponent.Secret)]);
        Assert.Null(TypeDescriptor.GetEvents(component)[nameof(FilteredComponent.Changed)]);
        Assert.Equal(DesignTimeDescription, ((DescriptionAttribute)TypeDescriptor.GetAttributes(component)[typeof(DescriptionAttribute)]!).Description);

        using FilteredComponent unsited = new();
        AssertRuntimeDescriptors(TypeDescriptor.GetProperties(typeof(FilteredComponent)), TypeDescriptor.GetEvents(typeof(FilteredComponent)), TypeDescriptor.GetAttributes(typeof(FilteredComponent)));
        AssertRuntimeDescriptors(TypeDescriptor.GetProperties(unsited), TypeDescriptor.GetEvents(unsited), TypeDescriptor.GetAttributes(unsited));

        host.Container.Remove(component);
        Assert.Null(component.Site);
        AssertRuntimeDescriptors(TypeDescriptor.GetProperties(component), TypeDescriptor.GetEvents(component), TypeDescriptor.GetAttributes(component));

        static void AssertRuntimeDescriptors(PropertyDescriptorCollection properties, EventDescriptorCollection events, AttributeCollection attributes)
        {
            Assert.NotNull(properties[nameof(FilteredComponent.Secret)]);
            Assert.Null(properties[nameof(FilteringDesigner.DesignTimeNote)]);
            Assert.NotEqual("Filtered", properties[nameof(FilteredComponent.Caption)]!.Category);
            Assert.NotNull(events[nameof(FilteredComponent.Changed)]);
            Assert.Equal(RuntimeDescription, ((DescriptionAttribute)attributes[typeof(DescriptionAttribute)]!).Description);
        }
    }

    [StaTheory]
    [InlineData(InheritanceLevel.InheritedReadOnly)]
    [InlineData(InheritanceLevel.Inherited)]
    [InlineData(InheritanceLevel.NotInherited)]
    public void FilterHooks_InheritanceLevel_FiltersDescriptorsSeenByHost(InheritanceLevel level)
    {
        // The host's inheritance service decides how the base designer filters descriptors: private
        // (read-only) inheritance locks every property and event, public inheritance wraps properties to
        // track inherited defaults, and non-inherited components keep their runtime descriptors. In every
        // case a subclass's replacement descriptor is still the one that reads and writes values.
        InheritanceAttribute inheritance = new(level);
        using ServiceContainer parentServices = new();
        parentServices.AddService<IInheritanceService>(new StubInheritanceService("inherited", inheritance));
        using DesignSurface surface = new(parentServices);
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        host.CreateComponent(typeof(RootComponent), "root");
        using InheritableComponent component = (InheritableComponent)host.CreateComponent(typeof(InheritableComponent), "inherited");
        InheritanceDesigner designer = Assert.IsType<InheritanceDesigner>(host.GetDesigner(component));
        bool readOnly = level == InheritanceLevel.InheritedReadOnly;
        bool inherited = level == InheritanceLevel.Inherited;

        // Initialization itself must invalidate cached descriptors so the host sees inherited wrappers
        // without any further refresh.
        Assert.Equal(inherited, TypeDescriptor.GetProperties(component)[nameof(InheritableComponent.Title)] is InheritedPropertyDescriptor);

        // Swap in the designer-owned replacement only after the inherited wrappers were captured, so
        // public inheritance must re-point its existing wrapper at the replacement.
        designer.Caption = "designer caption";
        designer.ReplaceCaption = true;
        TypeDescriptor.Refresh(component);

        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(component);
        EventDescriptorCollection events = TypeDescriptor.GetEvents(component);
        PropertyDescriptor caption = properties[nameof(InheritableComponent.Caption)]!;
        PropertyDescriptor title = properties[nameof(InheritableComponent.Title)]!;
        PropertyDescriptor designOnly = properties[nameof(InheritableComponent.DesignOnlyFlag)]!;
        Assert.Equal(inheritance, TypeDescriptor.GetAttributes(component)[typeof(InheritanceAttribute)]);
        Assert.Equal("designer caption", caption.GetValue(component));

        Assert.Equal(readOnly, caption.IsReadOnly);
        Assert.Equal(readOnly, ReadOnlyAttribute.Yes.Equals(events[nameof(InheritableComponent.Changed)]!.Attributes[typeof(ReadOnlyAttribute)]));
        Assert.Equal(inherited, caption is InheritedPropertyDescriptor);
        Assert.Equal(inherited, title is InheritedPropertyDescriptor);
        Assert.IsNotType<InheritedPropertyDescriptor>(designOnly);

        // Public inheritance treats the value the base component already had as the default.
        Assert.Equal(inherited ? InheritableComponent.BaseTitle : null, ((DefaultValueAttribute)title.Attributes[typeof(DefaultValueAttribute)]!).Value);
        if (!readOnly)
        {
            Assert.Equal(!inherited, title.ShouldSerializeValue(component));
            caption.SetValue(component, "edited");
            Assert.Equal("edited", designer.Caption);
            Assert.Null(component.Caption);
        }
        else
        {
            // Every runtime property and event is still present and locked, including inherited members.
            foreach (PropertyDescriptor runtimeProperty in TypeDescriptor.GetProperties(typeof(InheritableComponent)))
            {
                Assert.True(properties[runtimeProperty.Name]?.IsReadOnly, runtimeProperty.Name);
            }

            foreach (EventDescriptor runtimeEvent in TypeDescriptor.GetEvents(typeof(InheritableComponent)))
            {
                Assert.Equal(ReadOnlyAttribute.Yes, events[runtimeEvent.Name]?.Attributes[typeof(ReadOnlyAttribute)]);
            }
        }

        // Runtime descriptors for the type and for the component outside the host stay writable.
        Assert.False(TypeDescriptor.GetProperties(typeof(InheritableComponent))[nameof(InheritableComponent.Caption)]!.IsReadOnly);
        host.Container.Remove(component);
        PropertyDescriptor runtimeCaption = TypeDescriptor.GetProperties(component)[nameof(InheritableComponent.Caption)]!;
        Assert.False(runtimeCaption.IsReadOnly);
        Assert.IsNotType<InheritedPropertyDescriptor>(runtimeCaption);
        Assert.Null(runtimeCaption.GetValue(component));
        Assert.Null(((DefaultValueAttribute)TypeDescriptor.GetProperties(component)[nameof(InheritableComponent.Title)]!.Attributes[typeof(DefaultValueAttribute)]!).Value);
        Assert.False(ReadOnlyAttribute.Yes.Equals(TypeDescriptor.GetEvents(component)[nameof(InheritableComponent.Changed)]!.Attributes[typeof(ReadOnlyAttribute)]));
        Assert.Equal(InheritanceAttribute.NotInherited, TypeDescriptor.GetAttributes(component)[typeof(InheritanceAttribute)]);
    }

    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    /// <summary>
    ///  Nonvisual root designer that avoids visual designer services and the system clipboard.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    [Description(RuntimeDescription)]
    [Designer(typeof(FilteringDesigner))]
    private sealed class FilteredComponent : Component
    {
        public string? Caption { get; set; }

        public int Secret { get; set; }

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }
    }

    private sealed class FilteringDesigner : ComponentDesigner
    {
        public List<string> Log { get; } = [];

        public string? DesignTimeNote { get; set; }

        protected override void PreFilterProperties(IDictionary properties)
        {
            base.PreFilterProperties(properties);
            Log.Add(nameof(PreFilterProperties));
            properties.Remove(nameof(FilteredComponent.Secret));
            properties[nameof(DesignTimeNote)] = TypeDescriptor.CreateProperty(typeof(FilteringDesigner), nameof(DesignTimeNote), typeof(string));
        }

        protected override void PostFilterProperties(IDictionary properties)
        {
            Log.Add($"{nameof(PostFilterProperties)}:Secret {(properties.Contains(nameof(FilteredComponent.Secret)) ? "present" : "removed")}");
            PropertyDescriptor caption = (PropertyDescriptor)properties[nameof(FilteredComponent.Caption)]!;
            properties[caption.Name] = TypeDescriptor.CreateProperty(caption.ComponentType, caption, new CategoryAttribute("Filtered"));
            base.PostFilterProperties(properties);
        }

        protected override void PreFilterEvents(IDictionary events)
        {
            base.PreFilterEvents(events);
            Log.Add(nameof(PreFilterEvents));
            events.Remove(nameof(FilteredComponent.Changed));
        }

        protected override void PostFilterEvents(IDictionary events)
        {
            Log.Add($"{nameof(PostFilterEvents)}:Changed {(events.Contains(nameof(FilteredComponent.Changed)) ? "present" : "removed")}");
            base.PostFilterEvents(events);
        }

        protected override void PreFilterAttributes(IDictionary attributes)
        {
            base.PreFilterAttributes(attributes);
            Log.Add(nameof(PreFilterAttributes));
            attributes[typeof(DescriptionAttribute)] = new DescriptionAttribute(DesignTimeDescription);
        }

        protected override void PostFilterAttributes(IDictionary attributes)
        {
            bool replaced = attributes[typeof(DescriptionAttribute)] is DescriptionAttribute { Description: DesignTimeDescription };
            Log.Add($"{nameof(PostFilterAttributes)}:Description {(replaced ? "replaced" : "original")}");
            base.PostFilterAttributes(attributes);
        }
    }

    [Designer(typeof(InheritanceDesigner))]
    private sealed class InheritableComponent : Component
    {
        public const string BaseTitle = "Base title";

        public string? Caption { get; set; }

        [DefaultValue(null)]
        public string? Title { get; set; } = BaseTitle;

        [DesignOnly(true)]
        public bool DesignOnlyFlag { get; set; }

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }
    }

    private sealed class InheritanceDesigner : ComponentDesigner
    {
        public bool ReplaceCaption { get; set; }

        public string? Caption { get; set; }

        protected override void PreFilterProperties(IDictionary properties)
        {
            base.PreFilterProperties(properties);
            if (ReplaceCaption)
            {
                properties[nameof(Caption)] = TypeDescriptor.CreateProperty(typeof(InheritanceDesigner), nameof(Caption), typeof(string));
            }
        }
    }

    private sealed class StubInheritanceService(string inheritedName, InheritanceAttribute attribute) : IInheritanceService
    {
        public void AddInheritedComponents(IComponent component, IContainer container)
        {
        }

        public InheritanceAttribute GetInheritanceAttribute(IComponent component)
            => component.Site?.Name == inheritedName ? attribute : InheritanceAttribute.NotInherited;
    }
}
