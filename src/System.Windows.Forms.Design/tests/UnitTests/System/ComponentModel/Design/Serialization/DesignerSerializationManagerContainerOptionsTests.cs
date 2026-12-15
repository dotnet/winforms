// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Tests the container and instance-reuse policy of the serialization manager.
/// </summary>
public class DesignerSerializationManagerContainerOptionsTests
{
    [StaTheory]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    public void ContainerOptions_ActiveSession_RejectsChangesWithoutMutatingConfiguration(
        bool preserveNames,
        bool recycleInstances,
        bool validateRecycledTypes)
    {
        // A live session freezes both changed and unchanged configuration assignments.
        using Container container = new();
        using Container replacement = new();
        DesignerSerializationManager manager = new()
        {
            Container = container,
            PreserveNames = preserveNames,
            RecycleInstances = recycleInstances,
            ValidateRecycledTypes = validateRecycledTypes
        };

        using (manager.CreateSession())
        {
            Assert.Throws<InvalidOperationException>(() => manager.Container = container);
            Assert.Throws<InvalidOperationException>(() => manager.Container = replacement);
            Assert.Throws<InvalidOperationException>(() => manager.Container = null);
            Assert.Throws<InvalidOperationException>(() => manager.PreserveNames = preserveNames);
            Assert.Throws<InvalidOperationException>(() => manager.PreserveNames = !preserveNames);
            Assert.Throws<InvalidOperationException>(() => manager.RecycleInstances = recycleInstances);
            Assert.Throws<InvalidOperationException>(() => manager.RecycleInstances = !recycleInstances);
            Assert.Throws<InvalidOperationException>(() => manager.ValidateRecycledTypes = validateRecycledTypes);
            Assert.Throws<InvalidOperationException>(() => manager.ValidateRecycledTypes = !validateRecycledTypes);
            Assert.Same(container, manager.Container);
            Assert.Equal(preserveNames, manager.PreserveNames);
            Assert.Equal(recycleInstances, manager.RecycleInstances);
            Assert.Equal(validateRecycledTypes, manager.ValidateRecycledTypes);
        }

        manager.Container = replacement;
        manager.PreserveNames = !preserveNames;
        manager.RecycleInstances = !recycleInstances;
        manager.ValidateRecycledTypes = !validateRecycledTypes;
        using IDisposable session = manager.CreateSession();
        Assert.Same(replacement, manager.Container);
        Assert.Equal(!preserveNames, manager.PreserveNames);
        Assert.Equal(!recycleInstances, manager.RecycleInstances);
        Assert.Equal(!validateRecycledTypes, manager.ValidateRecycledTypes);
    }

    [StaTheory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void CreateInstance_AvailableName_RetainsRequestedSiteName(
        bool useDesignerHost,
        bool preserveNames,
        bool recycleInstances)
    {
        // Disabling name preservation only discards a name when the container already uses it.
        using SerializationContext context = new(useDesignerHost);
        using Component original = new();
        context.Container.Add(original, "other");
        context.Manager.PreserveNames = preserveNames;
        context.Manager.RecycleInstances = recycleInstances;
        IDesignerSerializationManager manager = context.Manager;
        using IDisposable session = context.Manager.CreateSession();
        int originalCount = context.Container.Components.Count;

        var created = Assert.IsType<Component>(manager.CreateInstance(typeof(Component), null, "available", true));

        Assert.Equal("available", created.Site!.Name);
        Assert.Same(context.Container, created.Site.Container);
        Assert.Same(created, context.Container.Components["available"]);
        Assert.NotSame(original, created);
        Assert.Same(original, context.Container.Components["other"]);
        Assert.Equal(originalCount + 1, context.Container.Components.Count);
        context.AssertHostCreationCount(1);
        Assert.Empty(context.Manager.Errors);
    }

    [StaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CreateInstance_NameCollision_UsesPreservationPolicy(bool useDesignerHost, bool preserveNames)
    {
        // Copying a named component either rejects its name or creates a separately named copy.
        using SerializationContext context = new(useDesignerHost);
        using Component original = new();
        context.Container.Add(original, "item");
        context.Manager.PreserveNames = preserveNames;
        IDesignerSerializationManager manager = context.Manager;
        using IDisposable session = context.Manager.CreateSession();
        int originalCount = context.Container.Components.Count;

        if (preserveNames)
        {
            Assert.Throws<ArgumentException>(() => manager.CreateInstance(typeof(Component), null, "item", true));
            Assert.Equal(originalCount, context.Container.Components.Count);
            Assert.Same(original, manager.GetInstance("item"));
        }
        else
        {
            var created = Assert.IsType<Component>(manager.CreateInstance(typeof(Component), null, "item", true));
            Assert.NotSame(original, created);
            Assert.Same(context.Container, created.Site!.Container);
            Assert.NotEqual("item", created.Site.Name);
            Assert.Equal(originalCount + 1, context.Container.Components.Count);
            Assert.Same(created, manager.GetInstance("item"));
            Assert.Equal("item", manager.GetName(created));
        }

        Assert.Same(original, context.Container.Components["item"]);
        Assert.Equal("item", original.Site!.Name);
        context.AssertHostCreationCount(1);
        Assert.Empty(context.Manager.Errors);
    }

    [StaTheory]
    [InlineData(false, false, "item")]
    [InlineData(false, false, "ITEM")]
    [InlineData(false, true, "item")]
    [InlineData(false, true, "ITEM")]
    [InlineData(true, false, "item")]
    [InlineData(true, false, "ITEM")]
    [InlineData(true, true, "item")]
    [InlineData(true, true, "ITEM")]
    public void CreateInstance_Recycling_ReusesContainerComponent(
        bool useDesignerHost,
        bool preserveNames,
        string requestedName)
    {
        // Recycling uses the container's name lookup independently of name preservation.
        using SerializationContext context = new(useDesignerHost);
        using Component original = new();
        context.Container.Add(original, "item");
        context.Manager.RecycleInstances = true;
        context.Manager.PreserveNames = preserveNames;
        IDesignerSerializationManager manager = context.Manager;
        using IDisposable session = context.Manager.CreateSession();
        int originalCount = context.Container.Components.Count;

        object created = manager.CreateInstance(typeof(Component), new object[] { new object() }, requestedName, true);

        Assert.Same(original, created);
        Assert.Same(original, manager.CreateInstance(typeof(Component), null, requestedName, true));
        Assert.Same(context.Container, original.Site!.Container);
        Assert.Equal("item", original.Site.Name);
        Assert.Equal(originalCount, context.Container.Components.Count);
        context.AssertHostCreationCount(0);
        Assert.Empty(context.Manager.Errors);
    }

    [StaTheory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void CreateInstance_RecycledDerivedType_UsesExactTypeValidation(
        bool useDesignerHost,
        bool validateRecycledTypes,
        bool preserveNames)
    {
        // Assignability is insufficient when validation is enabled; a rejected instance follows naming policy.
        using SerializationContext context = new(useDesignerHost);
        using RecyclableComponent original = new();
        context.Container.Add(original, "item");
        context.Manager.RecycleInstances = true;
        context.Manager.ValidateRecycledTypes = validateRecycledTypes;
        context.Manager.PreserveNames = preserveNames;
        IDesignerSerializationManager manager = context.Manager;
        using IDisposable session = context.Manager.CreateSession();
        int originalCount = context.Container.Components.Count;

        if (!validateRecycledTypes)
        {
            Assert.Same(original, manager.CreateInstance(typeof(Component), null, "item", true));
            Assert.Equal(originalCount, context.Container.Components.Count);
        }
        else if (preserveNames)
        {
            Assert.Throws<ArgumentException>(() => manager.CreateInstance(typeof(Component), null, "item", true));
            Assert.Equal(originalCount, context.Container.Components.Count);
        }
        else
        {
            var created = Assert.IsType<Component>(manager.CreateInstance(typeof(Component), null, "item", true));
            Assert.NotSame(original, created);
            Assert.Same(context.Container, created.Site!.Container);
            Assert.NotEqual("item", created.Site.Name);
            Assert.Equal(originalCount + 1, context.Container.Components.Count);
            Assert.Null(manager.GetInstance("item"));
        }

        Assert.Same(original, context.Container.Components["item"]);
        Assert.Equal("item", original.Site!.Name);
        context.AssertHostCreationCount(validateRecycledTypes ? 1 : 0);
        Assert.Empty(context.Manager.Errors);
    }

    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CreateInstance_RecyclingWithoutName_CreatesNewComponent(bool useDesignerHost)
    {
        // A null name must not select an arbitrary existing component, including an unnamed one.
        using SerializationContext context = new(useDesignerHost);
        using Component original = new();
        context.Container.Add(original);
        context.Manager.RecycleInstances = true;
        IDesignerSerializationManager manager = context.Manager;
        using IDisposable session = context.Manager.CreateSession();
        int originalCount = context.Container.Components.Count;

        var created = Assert.IsType<Component>(manager.CreateInstance(typeof(Component), null, null, true));

        Assert.NotSame(original, created);
        Assert.Same(context.Container, created.Site!.Container);
        Assert.Equal(originalCount + 1, context.Container.Components.Count);
        context.AssertHostCreationCount(1);
        Assert.Empty(context.Manager.Errors);
    }

    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CreateInstance_RecyclingWithoutSiting_DoesNotSearchContainer(bool useDesignerHost)
    {
        // An unsited creation request must not reuse a named component from the container.
        using SerializationContext context = new(useDesignerHost);
        using Component original = new();
        context.Container.Add(original, "item");
        context.Manager.RecycleInstances = true;
        IDesignerSerializationManager manager = context.Manager;
        using IDisposable session = context.Manager.CreateSession();
        int originalCount = context.Container.Components.Count;

        using var created = Assert.IsType<Component>(manager.CreateInstance(typeof(Component), null, "item", false));

        Assert.NotSame(original, created);
        Assert.Null(created.Site);
        Assert.Same(original, context.Container.Components["item"]);
        Assert.Equal(originalCount, context.Container.Components.Count);
        context.AssertHostCreationCount(0);
        Assert.Empty(context.Manager.Errors);
    }

    [StaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CreateInstance_RecyclingNameTable_ReusesLocalInstanceAndValidatesType(
        bool validateRecycledTypes,
        bool sameType)
    {
        // Protected creation can reuse a session-local instance even when container lookup is disabled.
        using Container container = new();
        using Component containerComponent = new();
        using Component local = sameType ? new Component() : new RecyclableComponent();
        container.Add(containerComponent, "item");
        RecyclingManager manager = new()
        {
            Container = container,
            RecycleInstances = true,
            ValidateRecycledTypes = validateRecycledTypes
        };
        IDesignerSerializationManager serializationManager = manager;
        using IDisposable session = manager.CreateSession();
        serializationManager.SetName(local, "item");

        using var created = Assert.IsAssignableFrom<Component>(
            manager.CreateForRecycling(typeof(Component), "item", addToContainer: false));

        if (sameType || !validateRecycledTypes)
        {
            Assert.Same(local, created);
        }
        else
        {
            Assert.IsType<Component>(created);
            Assert.NotSame(local, created);
            Assert.NotSame(containerComponent, created);
        }

        Assert.Null(created.Site);
        Assert.Same(local, serializationManager.GetInstance("item"));
        Assert.Same(containerComponent, Assert.Single(container.Components.Cast<IComponent>()));
        Assert.Empty(manager.Errors);
    }

    [StaFact]
    public void CreateInstance_RecyclingWithBothNameSources_PrefersSessionInstance()
    {
        // When both lookup sources are eligible, a local instance must win without being sited.
        using Container container = new();
        using Component containerComponent = new();
        using Component local = new();
        container.Add(containerComponent, "item");
        RecyclingManager manager = new() { Container = container, RecycleInstances = true };
        IDesignerSerializationManager serializationManager = manager;
        using IDisposable session = manager.CreateSession();
        serializationManager.SetName(local, "item");

        object created = manager.CreateForRecycling(typeof(Component), "item", addToContainer: true);

        Assert.Same(local, created);
        Assert.Null(local.Site);
        Assert.Same(containerComponent, Assert.Single(container.Components.Cast<IComponent>()));
        Assert.Empty(manager.Errors);
    }

    [StaTheory]
    [InlineData("ITEM")]
    [InlineData(null)]
    public void CreateInstance_RecyclingNameTable_DoesNotMatchDifferentOrNullName(string? requestedName)
    {
        // Unlike container lookup, local serialization names require an exact non-null match.
        using Component original = new();
        RecyclingManager manager = new() { RecycleInstances = true };
        IDesignerSerializationManager serializationManager = manager;
        using IDisposable session = manager.CreateSession();
        serializationManager.SetName(original, "item");

        using var created = Assert.IsType<Component>(
            manager.CreateForRecycling(typeof(Component), requestedName, addToContainer: false));

        Assert.NotSame(original, created);
        Assert.Null(created.Site);
        Assert.Same(original, serializationManager.GetInstance("item"));
        Assert.Empty(manager.Errors);
    }

    /// <summary>
    ///  Exercises either reflection-based creation or a real designer host without a visual root.
    /// </summary>
    private sealed class SerializationContext : IDisposable
    {
        private readonly RecordingDesignSurface? _surface;
        private readonly ServiceContainer? _services;

        public SerializationContext(bool useDesignerHost)
        {
            if (useDesignerHost)
            {
                _surface = new RecordingDesignSurface();
                var host = Assert.IsAssignableFrom<IDesignerHost>(_surface.GetService(typeof(IDesignerHost)));
                host.CreateComponent(typeof(RootComponent), "root");
                _surface.CreationCount = 0;
                Container = host.Container;
                Manager = new DesignerSerializationManager(_surface);
            }
            else
            {
                Container = new Container();
                _services = new ServiceContainer();
                _services.AddService(typeof(IContainer), Container);
                Manager = new DesignerSerializationManager(_services) { Container = Container };
            }
        }

        public IContainer Container { get; }

        public DesignerSerializationManager Manager { get; }

        public void AssertHostCreationCount(int expected)
        {
            if (_surface is not null)
            {
                Assert.Equal(expected, _surface.CreationCount);
            }
        }

        public void Dispose()
        {
            if (_surface is not null)
            {
                _surface.Dispose();
            }
            else
            {
                Container.Dispose();
                _services!.Dispose();
            }
        }
    }

    /// <summary>
    ///  Records host creation so reflection fallback cannot masquerade as the designer-host path.
    /// </summary>
    private sealed class RecordingDesignSurface : DesignSurface
    {
        public int CreationCount { get; set; }

        protected internal override object? CreateInstance(Type type)
        {
            CreationCount++;

            return base.CreateInstance(type);
        }
    }

    /// <summary>
    ///  Exposes the protected recycling hook without the interface's duplicate-name guard.
    /// </summary>
    private sealed class RecyclingManager : DesignerSerializationManager
    {
        public object CreateForRecycling(Type type, string? name, bool addToContainer)
            => base.CreateInstance(type, arguments: null, name, addToContainer);
    }

    /// <summary>
    ///  Supplies a derived runtime type for exact-type recycling checks.
    /// </summary>
    private sealed class RecyclableComponent : Component;

    /// <summary>
    ///  Provides a nonvisual root for the real designer host.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    /// <summary>
    ///  Avoids visual designer services and any system clipboard interaction.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology)
            => throw new NotSupportedException();
    }
}
