// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Reflection;
using Moq;

namespace System.Drawing.Design.Tests;

/// <summary>
///  Tests toolbox component creation in a design surface.
/// </summary>
public class ToolboxItemComponentCreationTests
{
    [StaTheory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(true, "Toolbox default")]
    public void CreateComponents_ResolvesAndInitializesComponentBetweenEvents(bool passDefaults, string? text)
    {
        // The host resolves the toolbox name and the new designer applies defaults before the created event.
        using DesignSurface surface = new(typeof(RootComponent));
        IDesignerHost host = GetHost(surface);
        ToolboxItem item = CreateToolboxItem();
        Mock<ITypeResolutionService> resolver = RegisterResolver(host, item, typeof(ToolboxComponent));
        IDictionary? defaults = text is null ? null : new Hashtable { [nameof(ToolboxComponent.Text)] = text };
        IComponent? notifiedComponent = null;
        List<string> events = [];

        item.ComponentsCreating += (sender, e) =>
        {
            events.Add(nameof(ToolboxItem.ComponentsCreating));
            Assert.Same(item, sender);
            Assert.Same(host, e.DesignerHost);
            Assert.Same(host.RootComponent, Assert.Single(host.Container.Components));
            resolver.Verify(service => service.GetType(item.TypeName), Times.Never);
        };
        item.ComponentsCreated += (sender, e) =>
        {
            events.Add(nameof(ToolboxItem.ComponentsCreated));
            Assert.Same(item, sender);
            var component = Assert.IsType<ToolboxComponent>(Assert.Single(e.Components!));
            Assert.Same(host.Container, component.Site?.Container);
            Assert.Contains(component, host.Container.Components.Cast<IComponent>());
            Assert.Equal(1, component.Initializations);
            Assert.Equal(text, component.Text);
            if (passDefaults)
            {
                Assert.Same(defaults, component.Defaults);
            }
            else
            {
                Assert.Empty(Assert.IsType<Hashtable>(component.Defaults));
            }

            notifiedComponent = component;
        };

        IComponent[]? components = passDefaults ? item.CreateComponents(host, defaults) : item.CreateComponents(host);

        Assert.Equal([nameof(ToolboxItem.ComponentsCreating), nameof(ToolboxItem.ComponentsCreated)], events);
        Assert.Same(notifiedComponent, Assert.Single(components!));
        resolver.Verify(service => service.GetType(item.TypeName), Times.Once);
        resolver.Verify();
    }

    [StaFact]
    public void CreateComponents_UnresolvedType_RaisesOnlyCreatingAndLeavesHostUnchanged()
    {
        // An unresolved toolbox name does not add a component or announce successful creation.
        using DesignSurface surface = new(typeof(RootComponent));
        IDesignerHost host = GetHost(surface);
        ToolboxItem item = CreateToolboxItem();
        Mock<ITypeResolutionService> resolver = RegisterResolver(host, item, resolvedType: null);
        List<string> events = [];

        item.ComponentsCreating += (_, e) =>
        {
            Assert.Same(host, e.DesignerHost);
            events.Add(nameof(ToolboxItem.ComponentsCreating));
        };
        item.ComponentsCreated += (_, _) => events.Add(nameof(ToolboxItem.ComponentsCreated));

        Assert.Empty(item.CreateComponents(host)!);

        Assert.Equal(nameof(ToolboxItem.ComponentsCreating), Assert.Single(events));
        Assert.Same(host.RootComponent, Assert.Single(host.Container.Components));
        resolver.Verify(service => service.GetType(item.TypeName), Times.Once);
    }

    [StaFact]
    public void CreateComponents_InitializerThrows_RollsBackEntireBatch()
    {
        // A failure in the middle removes the initialized, failing, and not-yet-initialized components.
        using DesignSurface surface = new(typeof(RootComponent));
        IDesignerHost host = GetHost(surface);
        IComponent root = host.RootComponent!;
        IComponent existing = host.CreateComponent(typeof(ToolboxComponent));
        InvalidOperationException failure = new("Toolbox initialization failed.");
        BatchToolboxItem item = new(failure);
        Hashtable defaults = new() { [nameof(ToolboxComponent.Text)] = "Batch default" };
        List<string> events = [];
        item.ComponentsCreating += (_, _) => events.Add(nameof(ToolboxItem.ComponentsCreating));
        item.ComponentsCreated += (_, _) => events.Add(nameof(ToolboxItem.ComponentsCreated));

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => item.CreateComponents(host, defaults)));

        Assert.Equal(nameof(ToolboxItem.ComponentsCreating), Assert.Single(events));
        Assert.Collection(
            item.Batch,
            first =>
            {
                Assert.Equal(1, first.Initializations);
                Assert.Equal("Batch default", first.Text);
            },
            second => Assert.Equal(1, second.Initializations),
            third => Assert.Equal(0, third.Initializations));
        Assert.All(item.Batch, component =>
        {
            Assert.Null(component.Site);
            Assert.Null(host.GetDesigner(component));
            Assert.True(component.WasDisposed);
            Assert.True(component.DesignerWasDisposed);
        });
        Assert.Equal(2, host.Container.Components.Count);
        Assert.Contains(root, host.Container.Components.Cast<IComponent>());
        Assert.Contains(existing, host.Container.Components.Cast<IComponent>());
    }

    private static IDesignerHost GetHost(DesignSurface surface)
        => Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));

    private static ToolboxItem CreateToolboxItem() => new()
    {
        AssemblyName = typeof(ToolboxComponent).Assembly.GetName(),
        TypeName = "ToolboxAlias"
    };

    private static Mock<ITypeResolutionService> RegisterResolver(IDesignerHost host, ToolboxItem item, Type? resolvedType)
    {
        string? assemblyName = item.AssemblyName!.FullName;
        Mock<ITypeResolutionService> resolver = new(MockBehavior.Strict);
        resolver
            .Setup(service => service.ReferenceAssembly(It.Is<AssemblyName>(name => name.FullName == assemblyName)))
            .Verifiable(Times.Once());
        resolver.Setup(service => service.GetType(item.TypeName)).Returns(resolvedType!);
        resolver.Setup(service => service.GetType(typeof(ToolboxComponentDesigner).AssemblyQualifiedName!))
            .Returns(typeof(ToolboxComponentDesigner));
        host.AddService(typeof(ITypeResolutionService), resolver.Object);

        return resolver;
    }

    /// <summary>
    ///  Keeps the design surface independent of window and clipboard services.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    /// <summary>
    ///  Provides a root designer for a surface whose view is never shown.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Records toolbox defaults, initialization, and disposal.
    /// </summary>
    [Designer(typeof(ToolboxComponentDesigner))]
    private sealed class ToolboxComponent : Component
    {
        public IDictionary? Defaults { get; set; }
        public string? Text { get; set; }
        public int Initializations { get; set; }
        public InvalidOperationException? InitializationFailure { get; set; }
        public bool WasDisposed { get; private set; }
        public bool DesignerWasDisposed { get; set; }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            WasDisposed |= disposing;
            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///  Applies the supplied text default when initializing a new toolbox component.
    /// </summary>
    private sealed class ToolboxComponentDesigner : ComponentDesigner
    {
        /// <inheritdoc/>
        public override void InitializeNewComponent(IDictionary? defaultValues)
        {
            var component = (ToolboxComponent)Component;
            component.Initializations++;
            if (component.InitializationFailure is { } failure)
            {
                throw failure;
            }

            component.Defaults = defaultValues;
            component.Text = (string?)defaultValues?[nameof(ToolboxComponent.Text)];
        }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ((ToolboxComponent)Component).DesignerWasDisposed = true;
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///  Creates a batch whose middle component fails during initialization.
    /// </summary>
    private sealed class BatchToolboxItem(InvalidOperationException failure) : ToolboxItem
    {
        public ToolboxComponent[] Batch { get; private set; } = [];

        /// <inheritdoc/>
        protected override IComponent[] CreateComponentsCore(IDesignerHost? host)
        {
            ArgumentNullException.ThrowIfNull(host);
            Batch =
            [
                (ToolboxComponent)host.CreateComponent(typeof(ToolboxComponent)),
                (ToolboxComponent)host.CreateComponent(typeof(ToolboxComponent)),
                (ToolboxComponent)host.CreateComponent(typeof(ToolboxComponent))
            ];
            Batch[1].InitializationFailure = failure;

            return Batch;
        }
    }
}
