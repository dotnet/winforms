// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design.Serialization;

namespace System.ComponentModel.Design.Tests;

public class DesignSurfaceRootViewTests
{
    private const ViewTechnology PreferredTechnology = (ViewTechnology)100;
    private const ViewTechnology AlternateTechnology = (ViewTechnology)101;

    [WinFormsFact]
    public void DesignSurface_BeginLoadType_CreatesRootDesignerThatSuppliesView()
    {
        // Loading a root type through the surface creates and initializes its root designer,
        // and View asks that designer for the first supported technology each time it is read.
        using DesignSurface surface = new();

        surface.BeginLoad(typeof(RecordingRoot));

        RecordingRootDesigner designer = AssertLoadedWithRootDesigner(surface, typeof(RecordingRoot).FullName);
        Assert.Same(designer.ViewObject, surface.View);
        Assert.Same(designer.ViewObject, surface.View);
        Assert.Equal([PreferredTechnology, PreferredTechnology], designer.RequestedTechnologies);
    }

    [WinFormsFact]
    public void DesignSurface_BeginLoadLoader_CreatesRootDesignerThatSuppliesView()
    {
        // A custom loader that creates the root component gets the same root designer and view
        // as a type-based load, while keeping the class name the loader reported.
        using DesignSurface surface = new();

        surface.BeginLoad(new RootCreatingLoader(typeof(RecordingRoot), "Sample.LoadedRoot"));

        RecordingRootDesigner designer = AssertLoadedWithRootDesigner(surface, "Sample.LoadedRoot");
        Assert.Same(designer.ViewObject, surface.View);
        Assert.Equal([PreferredTechnology], designer.RequestedTechnologies);
    }

    [WinFormsFact]
    public void DesignSurface_BeginLoadType_RootDesignerNotIRootDesigner_ReportsLoadAndViewErrors()
    {
        // A root whose designer for the root role does not implement IRootDesigner cannot be hosted:
        // the load fails with a top-level-designer error and View reports that error.
        using DesignSurface surface = new();

        surface.BeginLoad(typeof(NonRootDesignerRoot));

        AssertNoTopLevelDesignerFailure(surface, typeof(NonRootDesignerRoot));
    }

    [WinFormsFact]
    public void DesignSurface_BeginLoadType_NoRootDesigner_ReportsLoadAndViewErrors()
    {
        // When the surface supplies no designer at all for the root, the load fails the same way.
        using NoDesignerSurface surface = new();

        surface.BeginLoad(typeof(RecordingRoot));

        Assert.Equal(1, surface.RootDesignerRequests);
        AssertNoTopLevelDesignerFailure(surface, typeof(RecordingRoot));
    }

    [WinFormsFact]
    public void DesignSurface_BeginLoadLoader_SuccessWithoutRoot_ReportsLoadAndViewErrors()
    {
        // A loader that reports success without creating a root component is treated as a failed load,
        // and View surfaces the resulting error instead of returning a view.
        using DesignSurface surface = new();

        surface.BeginLoad(new RootCreatingLoader(rootType: null, "Sample.MissingRoot"));

        Assert.False(surface.IsLoaded);
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.ComponentContainer);
        Assert.Null(host.RootComponent);
        Assert.Empty(surface.ComponentContainer.Components);
        InvalidOperationException loadError = Assert.IsType<InvalidOperationException>(Assert.Single(surface.LoadErrors));
        Assert.Equal(SR.DesignerHostNoBaseClass, loadError.Message);
        InvalidOperationException viewError = Assert.Throws<InvalidOperationException>(() => surface.View);
        Assert.Same(loadError, viewError.InnerException);
        Assert.Equal(loadError.Message, viewError.Message);
    }

    [WinFormsFact]
    public void DesignSurface_View_RootRemovedAfterRootDesignerDuringUnload_ThrowsDesignerNotLoaded()
    {
        // When a failed load unloads the surface, the root designer is released before the root component
        // is removed. Reading View while the root is being removed reports that no root designer is loaded
        // rather than returning a stale view.
        using DesignSurface surface = new();
        IComponentChangeService changeService = Assert.IsAssignableFrom<IComponentChangeService>(surface.ComponentContainer);
        List<Exception> viewErrors = [];
        changeService.ComponentRemoving += (sender, e) =>
        {
            if (e.Component is RecordingRoot)
            {
                try
                {
                    _ = surface.View;
                }
                catch (Exception ex)
                {
                    viewErrors.Add(ex);
                }
            }
        };

        surface.BeginLoad(new RootCreatingLoader(typeof(RecordingRoot), "Sample.FailedRoot", successful: false));

        Assert.False(surface.IsLoaded);
        Assert.Empty(surface.ComponentContainer.Components);
        InvalidOperationException viewError = Assert.IsType<InvalidOperationException>(Assert.Single(viewErrors));
        Assert.Equal(SR.DesignSurfaceDesignerNotLoaded, viewError.Message);
    }

    [WinFormsFact]
    public void DesignSurface_View_DuringLoaderLoadAfterRootCreated_ReturnsRootDesignerView()
    {
        // A loader that has created the root can already read View before it ends the load:
        // the view comes from the new root designer even though the surface is not loaded yet.
        using DesignSurface surface = new();
        bool? isLoadedDuringProbe = null;
        object? viewDuringProbe = null;
        ProbingLoader loader = new(typeof(RecordingRoot), successful: true, () =>
        {
            isLoadedDuringProbe = surface.IsLoaded;
            viewDuringProbe = surface.View;
        });

        surface.BeginLoad(loader);

        Assert.Null(loader.CreateError);
        Assert.False(isLoadedDuringProbe);
        RecordingRootDesigner designer = AssertLoadedWithRootDesigner(surface, typeof(RecordingRoot).FullName);
        Assert.Same(designer.ViewObject, viewDuringProbe);
        Assert.Equal([PreferredTechnology], designer.RequestedTechnologies);
    }

    [WinFormsFact]
    public void DesignSurface_View_RootDesignerInitializeCanceled_ThrowsDesignerNotLoaded()
    {
        // If the root designer cancels its initialization, the root component stays in the container
        // without a designer. View then reports that no root designer is loaded, and failing the load
        // removes the root.
        using DesignSurface surface = new();
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.ComponentContainer);
        IComponent? rootDuringProbe = null;
        Exception? viewError = null;
        ProbingLoader loader = new(typeof(CancelingRoot), successful: false, () =>
        {
            rootDuringProbe = host.RootComponent;
            viewError = Record.Exception(() => surface.View);
        });

        surface.BeginLoad(loader);

        Assert.Same(CheckoutException.Canceled, loader.CreateError);
        Assert.IsType<CancelingRoot>(rootDuringProbe);
        InvalidOperationException exception = Assert.IsType<InvalidOperationException>(viewError);
        Assert.Equal(SR.DesignSurfaceDesignerNotLoaded, exception.Message);
        Assert.False(surface.IsLoaded);
        Assert.Null(host.RootComponent);
        Assert.Empty(surface.ComponentContainer.Components);
    }

    private static RecordingRootDesigner AssertLoadedWithRootDesigner(DesignSurface surface, string? expectedClassName)
    {
        Assert.True(surface.IsLoaded);
        Assert.Empty(surface.LoadErrors);
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.ComponentContainer);
        Assert.False(host.Loading);
        RecordingRoot root = Assert.IsType<RecordingRoot>(host.RootComponent);
        Assert.Same(root, Assert.Single(surface.ComponentContainer.Components));
        Assert.Equal(expectedClassName, host.RootComponentClassName);
        RecordingRootDesigner designer = Assert.IsType<RecordingRootDesigner>(host.GetDesigner(root));
        Assert.Same(root, designer.Component);
        return designer;
    }

    private static void AssertNoTopLevelDesignerFailure(DesignSurface surface, Type rootType)
    {
        Assert.False(surface.IsLoaded);
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.ComponentContainer);
        Assert.False(host.Loading);
        Assert.Null(host.RootComponent);
        Assert.Empty(surface.ComponentContainer.Components);
        InvalidOperationException loadError = Assert.IsType<InvalidOperationException>(Assert.Single(surface.LoadErrors));
        Assert.Equal(string.Format(SR.DesignerHostNoTopLevelDesigner, rootType.FullName), loadError.Message);
        InvalidOperationException viewError = Assert.Throws<InvalidOperationException>(() => surface.View);
        Assert.Same(loadError, viewError.InnerException);
        Assert.Equal(loadError.Message, viewError.Message);
    }

    /// <summary>
    ///  Creates an optional root component and completes the load with a fixed class name and outcome.
    /// </summary>
    private sealed class RootCreatingLoader(Type? rootType, string rootClassName, bool successful = true) : DesignerLoader
    {
        /// <inheritdoc/>
        public override void BeginLoad(IDesignerLoaderHost host)
        {
            if (rootType is not null)
            {
                host.CreateComponent(rootType);
            }

            host.EndLoad(rootClassName, successful, errorCollection: null);
        }

        /// <inheritdoc/>
        public override void Dispose()
        {
        }
    }

    /// <summary>
    ///  Creates a root component, runs a probe before ending the load, and records a canceled creation.
    /// </summary>
    private sealed class ProbingLoader(Type rootType, bool successful, Action probe) : DesignerLoader
    {
        public Exception? CreateError { get; private set; }

        /// <inheritdoc/>
        public override void BeginLoad(IDesignerLoaderHost host)
        {
            try
            {
                host.CreateComponent(rootType);
            }
            catch (CheckoutException ex) when (ex == CheckoutException.Canceled)
            {
                CreateError = ex;
            }

            probe();
            host.EndLoad(rootType.FullName!, successful, errorCollection: null);
        }

        /// <inheritdoc/>
        public override void Dispose()
        {
        }
    }

    /// <summary>
    ///  Supplies no designer for any component.
    /// </summary>
    private sealed class NoDesignerSurface : DesignSurface
    {
        public int RootDesignerRequests { get; private set; }

        protected internal override IDesigner? CreateDesigner(IComponent component, bool rootDesigner)
        {
            if (rootDesigner)
            {
                RootDesignerRequests++;
            }

            return null;
        }
    }

    /// <summary>
    ///  Root designer that supports two technologies and records each view request.
    /// </summary>
    private sealed class RecordingRootDesigner : ComponentDesigner, IRootDesigner
    {
        public object ViewObject { get; } = new();

        public List<ViewTechnology> RequestedTechnologies { get; } = [];

        public ViewTechnology[] SupportedTechnologies => [PreferredTechnology, AlternateTechnology];

        public object GetView(ViewTechnology technology)
        {
            RequestedTechnologies.Add(technology);
            return ViewObject;
        }
    }

    [Designer(typeof(RecordingRootDesigner), typeof(IRootDesigner))]
    private sealed class RecordingRoot : Component
    {
    }

    [Designer(typeof(ComponentDesigner), typeof(IRootDesigner))]
    private sealed class NonRootDesignerRoot : Component
    {
    }

    /// <summary>
    ///  Root designer that cancels its own initialization.
    /// </summary>
    private sealed class CancelingRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [PreferredTechnology];

        public object GetView(ViewTechnology technology) => throw new NotImplementedException();

        public override void Initialize(IComponent component) => throw CheckoutException.Canceled;
    }

    [Designer(typeof(CancelingRootDesigner), typeof(IRootDesigner))]
    private sealed class CancelingRoot : Component
    {
    }
}
