// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Hosts a nonvisual root whose designer installs the Name extender providers the same way the WinForms
///  document designer does, with inheritance reported by a deterministic service.
/// </summary>
internal sealed class InheritanceDesignSurface : IDisposable
{
    private readonly ServiceContainer _parent = new();
    private readonly DesignSurface _surface;
    private readonly InheritanceServiceDouble _inheritance;

    public InheritanceDesignSurface(InheritanceAttribute? rootInheritance = null)
    {
        _inheritance = new(rootInheritance ?? InheritanceAttribute.NotInherited);
        _parent.AddService(typeof(IInheritanceService), _inheritance);
        _parent.AddService(typeof(INameCreationService), new NameCreationServiceDouble());
        _surface = new DesignSurface(_parent);
        _surface.BeginLoad(typeof(InheritanceRootComponent));
        _surface.LoadErrors.Cast<object>().Should().BeEmpty();
        Host = (IDesignerHost)_surface.GetService(typeof(IDesignerHost))!;
        ChangeService = (IComponentChangeService)_surface.GetService(typeof(IComponentChangeService))!;
        Host.Loading.Should().BeFalse();
        Host.RootComponent.Site!.Name = "root";
    }

    public IDesignerHost Host { get; }

    public IComponentChangeService ChangeService { get; }

    /// <summary>
    ///  Sites a new component, applying <paramref name="configure"/> first so the values it sets are
    ///  the ones present when the component's designer is initialized.
    /// </summary>
    public InheritanceTestComponent Add(
        string name,
        InheritanceAttribute? inheritance = null,
        Action<InheritanceTestComponent>? configure = null)
    {
        InheritanceTestComponent component = new();
        configure?.Invoke(component);
        if (inheritance is not null)
        {
            _inheritance.Attributes[component] = inheritance;
        }

        Host.Container.Add(component, name);
        return component;
    }

    /// <summary>
    ///  Records component changing, rename and changed notifications in the order they are raised.
    /// </summary>
    public List<string> RecordChanges()
    {
        List<string> events = [];
        ChangeService.ComponentChanging += (sender, e) =>
            events.Add($"Changing:{((IComponent)e.Component!).Site!.Name}:{e.Member?.Name}");
        ChangeService.ComponentRename += (sender, e) =>
            events.Add($"Rename:{((IComponent)e.Component!).Site!.Name}:{e.OldName}->{e.NewName}");
        ChangeService.ComponentChanged += (sender, e) =>
            events.Add($"Changed:{((IComponent)e.Component!).Site!.Name}:{e.Member?.Name}:{e.OldValue}->{e.NewValue}");
        return events;
    }

    public void Dispose()
    {
        _surface.Dispose();
        _parent.Dispose();
    }

    private sealed class InheritanceServiceDouble(InheritanceAttribute rootInheritance) : IInheritanceService
    {
        public Dictionary<IComponent, InheritanceAttribute> Attributes { get; } = [];

        public void AddInheritedComponents(IComponent component, IContainer container)
        {
        }

        public InheritanceAttribute GetInheritanceAttribute(IComponent component)
            => component is InheritanceRootComponent
                ? rootInheritance
                : Attributes.TryGetValue(component, out InheritanceAttribute? attribute)
                    ? attribute
                    : InheritanceAttribute.NotInherited;
    }

    /// <summary>
    ///  Rejects names containing spaces, like the language name creation services used by designers.
    /// </summary>
    private sealed class NameCreationServiceDouble : INameCreationService
    {
        public string CreateName(IContainer? container, Type dataType) => dataType.Name;

        public bool IsValidName(string name) => !name.Contains(' ');

        public void ValidateName(string name)
        {
            if (!IsValidName(name))
            {
                throw new ArgumentException($"'{name}' is not a valid name.", nameof(name));
            }
        }
    }

    /// <summary>
    ///  A root whose <see cref="Text"/> is already changed from its declared default when the designer loads,
    ///  as if set by the base class being designed.
    /// </summary>
    [Designer(typeof(InheritanceRootDesigner), typeof(IRootDesigner))]
    private sealed class InheritanceRootComponent : Component
    {
        [DefaultValue("default")]
        public string Text { get; set; } = "inherited";
    }

    /// <summary>
    ///  Installs the Name extender providers like the document designer, without visual designer services
    ///  or any system clipboard interaction.
    /// </summary>
    private sealed class InheritanceRootDesigner : ComponentDesigner, IRootDesigner
    {
        private DesignerExtenders? _extenders;

        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();

        public override void Initialize(IComponent component)
        {
            _extenders = new DesignerExtenders((IExtenderProviderService)component.Site!.GetService(typeof(IExtenderProviderService))!);
            base.Initialize(component);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _extenders?.Dispose();
                _extenders = null;
            }

            base.Dispose(disposing);
        }
    }
}

/// <summary>
///  A nonvisual component with a property whose declared default differs from values a base class may set.
/// </summary>
internal sealed class InheritanceTestComponent : Component
{
    [DefaultValue("default")]
    public string Text { get; set; } = "default";
}
