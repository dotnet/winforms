// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel.Design.Serialization;

namespace System.ComponentModel.Design.Tests;

public class DesignSurfaceLoadLifecycleTests
{
    [WinFormsFact]
    public void DesignSurface_BeginLoad_Success_RaisesLoadingThenLoadedWithoutUnloading()
    {
        // A successful load announces Loading before the loader runs, then reports success once the root exists.
        List<string> log = [];
        using DesignSurface surface = new();
        List<LoadedEventArgs> results = Track(surface, log);
        ScriptedLoader loader = new(log, LoadOutcome.Success);

        surface.BeginLoad(loader);

        Assert.Equal(
            ["Loading(Errors=0)", "Loader.BeginLoad", "Loaded(Succeeded=True, IsLoaded=True, Components=2)", "LoadComplete"],
            log);
        LoadedEventArgs result = Assert.Single(results);
        Assert.True(result.HasSucceeded);
        Assert.Empty(result.Errors);
        Assert.True(surface.IsLoaded);
        Assert.Empty(surface.LoadErrors);
        Assert.IsType<LifecycleRootComponent>(((IDesignerHost)surface.ComponentContainer).RootComponent);
    }

    [WinFormsFact]
    public void DesignSurface_BeginLoad_Failure_UnloadsCreatedComponentsBeforeReportingErrors()
    {
        // A failed load discards the partially loaded document before Loaded reports the loader's errors.
        List<string> log = [];
        using DesignSurface surface = new();
        List<LoadedEventArgs> results = Track(surface, log);
        ScriptedLoader loader = new(log, LoadOutcome.Failure);

        surface.BeginLoad(loader);

        Assert.Equal(
            [
                "Loading(Errors=0)",
                "Loader.BeginLoad",
                "Unloading(IsLoaded=False)",
                "Unloaded(IsLoaded=False, Components=0)",
                "Loaded(Succeeded=False, IsLoaded=False, Components=0)"
            ],
            log);
        LoadedEventArgs result = Assert.Single(results);
        Assert.False(result.HasSucceeded);
        Assert.Same(loader.ReportedErrors, result.Errors);
        Assert.Same(loader.ReportedErrors, surface.LoadErrors);
        Assert.False(surface.IsLoaded);
        Assert.Equal(2, loader.CreatedComponents.Count);
        Assert.All(loader.CreatedComponents, component => Assert.True(((LifecycleComponent)component).IsDisposed));
        Assert.Empty(surface.ComponentContainer.Components);
        Assert.Null(((IDesignerHost)surface.ComponentContainer).RootComponent);
    }

    [WinFormsFact]
    public void DesignSurface_BeginLoad_SuccessWithoutRootComponent_ReportsFailure()
    {
        // A loader that claims success without creating a root is reported as a failed load with a diagnostic.
        List<string> log = [];
        using DesignSurface surface = new();
        List<LoadedEventArgs> results = Track(surface, log);
        ScriptedLoader loader = new(log, LoadOutcome.SuccessWithoutRoot);

        surface.BeginLoad(loader);

        Assert.Equal(
            [
                "Loading(Errors=0)",
                "Loader.BeginLoad",
                "Unloading(IsLoaded=False)",
                "Unloaded(IsLoaded=False, Components=0)",
                "Loaded(Succeeded=False, IsLoaded=False, Components=0)"
            ],
            log);
        LoadedEventArgs result = Assert.Single(results);
        Assert.False(result.HasSucceeded);
        Assert.IsType<InvalidOperationException>(Assert.Single(result.Errors));
        Assert.Same(result.Errors, surface.LoadErrors);
        Assert.False(surface.IsLoaded);
    }

    [WinFormsFact]
    public void DesignSurface_Flush_FlushesLoaderBeforeRaisingFlushed()
    {
        // Flushed is raised only after the loader has persisted pending changes.
        List<string> log = [];
        using DesignSurface surface = new();
        Track(surface, log);
        ScriptedLoader loader = new(log, LoadOutcome.Success);
        surface.BeginLoad(loader);
        log.Clear();

        surface.Flush();

        Assert.Equal(["Loader.Flush", "Flushed"], log);
        Assert.True(surface.IsLoaded);
    }

    [WinFormsFact]
    public void DesignSurface_Flush_LoaderThrows_PropagatesWithoutRaisingFlushed()
    {
        // A loader flush failure reaches the caller and is not hidden behind a Flushed notification.
        List<string> log = [];
        using DesignSurface surface = new();
        Track(surface, log);
        ScriptedLoader loader = new(log, LoadOutcome.Success);
        surface.BeginLoad(loader);
        log.Clear();
        InvalidOperationException flushError = new("Flush failed.");
        loader.FlushError = flushError;

        InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(surface.Flush);

        Assert.Same(flushError, thrown);
        Assert.Equal(["Loader.Flush"], log);
        Assert.True(surface.IsLoaded);
    }

    [WinFormsFact]
    public void DesignSurface_Reload_FlushesUnloadsAndLoadsWithoutDuplicatingComponents()
    {
        // Reloading through the loader host flushes, unloads the old document and loads a fresh one of the same shape.
        List<string> log = [];
        using DesignSurface surface = new();
        List<LoadedEventArgs> results = Track(surface, log);
        ScriptedLoader loader = new(log, LoadOutcome.Success, LoadOutcome.Success, LoadOutcome.Success);
        surface.BeginLoad(loader);
        IComponent[] original = [.. loader.CreatedComponents];
        loader.CreatedComponents.Clear();
        log.Clear();

        loader.Host!.Reload();

        Assert.Equal(
            [
                "Loader.Flush",
                "Flushed",
                "Unloading(IsLoaded=True)",
                "Unloaded(IsLoaded=False, Components=0)",
                "Loading(Errors=0)",
                "Loader.BeginLoad",
                "Loaded(Succeeded=True, IsLoaded=True, Components=2)",
                "LoadComplete"
            ],
            log);
        Assert.Equal(2, results.Count);
        Assert.True(results[1].HasSucceeded);
        Assert.Empty(results[1].Errors);
        Assert.All(original, component => Assert.True(((LifecycleComponent)component).IsDisposed));
        AssertSingleDocument(surface, loader.CreatedComponents);

        // A second reload still leaves exactly one copy of the document.
        loader.CreatedComponents.Clear();
        loader.Host.Reload();

        Assert.Equal(3, results.Count);
        Assert.True(results[2].HasSucceeded);
        AssertSingleDocument(surface, loader.CreatedComponents);
    }

    [WinFormsFact]
    public void DesignSurface_Reload_Failure_ReportsErrorsAndLeavesNoComponents()
    {
        // A reload that fails reports its errors and does not keep components from either the old or new document.
        List<string> log = [];
        using DesignSurface surface = new();
        List<LoadedEventArgs> results = Track(surface, log);
        ScriptedLoader loader = new(log, LoadOutcome.Success, LoadOutcome.Failure);
        surface.BeginLoad(loader);
        IComponent[] original = [.. loader.CreatedComponents];
        loader.CreatedComponents.Clear();
        log.Clear();

        loader.Host!.Reload();

        Assert.Equal(
            [
                "Loader.Flush",
                "Flushed",
                "Unloading(IsLoaded=True)",
                "Unloaded(IsLoaded=False, Components=0)",
                "Loading(Errors=0)",
                "Loader.BeginLoad",
                "Unloading(IsLoaded=False)",
                "Unloaded(IsLoaded=False, Components=0)",
                "Loaded(Succeeded=False, IsLoaded=False, Components=0)"
            ],
            log);
        Assert.Equal(2, results.Count);
        Assert.False(results[1].HasSucceeded);
        Assert.Same(loader.ReportedErrors, results[1].Errors);
        Assert.Same(loader.ReportedErrors, surface.LoadErrors);
        Assert.False(surface.IsLoaded);
        Assert.Empty(surface.ComponentContainer.Components);
        Assert.All(original, component => Assert.True(((LifecycleComponent)component).IsDisposed));
        Assert.Equal(2, loader.CreatedComponents.Count);
        Assert.All(loader.CreatedComponents, component => Assert.True(((LifecycleComponent)component).IsDisposed));
    }

    [WinFormsFact]
    public void DesignSurface_Reload_FlushThrows_KeepsCurrentDocument()
    {
        // If pending changes cannot be flushed, reload stops before discarding the current document.
        List<string> log = [];
        using DesignSurface surface = new();
        List<LoadedEventArgs> results = Track(surface, log);
        ScriptedLoader loader = new(log, LoadOutcome.Success, LoadOutcome.Success);
        surface.BeginLoad(loader);
        List<IComponent> original = [.. loader.CreatedComponents];
        log.Clear();
        InvalidOperationException flushError = new("Flush failed.");
        loader.FlushError = flushError;

        InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(loader.Host!.Reload);

        Assert.Same(flushError, thrown);
        Assert.Equal(["Loader.Flush"], log);
        Assert.Single(results);
        Assert.True(surface.IsLoaded);
        Assert.Empty(surface.LoadErrors);
        Assert.All(original, component => Assert.False(((LifecycleComponent)component).IsDisposed));
        AssertSingleDocument(surface, original);
    }

    [WinFormsFact]
    public void DesignSurface_BeginLoad_AfterFailure_SucceedsAndClearsErrors()
    {
        // Loading again after a failure replaces the observable errors with a clean, single-copy document;
        // the stale errors are already cleared when Loading is raised.
        List<string> log = [];
        using DesignSurface surface = new();
        List<LoadedEventArgs> results = Track(surface, log);
        ScriptedLoader loader = new(log, LoadOutcome.Failure, LoadOutcome.Success);
        surface.BeginLoad(loader);
        Assert.NotEmpty(surface.LoadErrors);
        loader.CreatedComponents.Clear();
        log.Clear();

        surface.BeginLoad(loader);

        Assert.Equal(
            ["Loading(Errors=0)", "Loader.BeginLoad", "Loaded(Succeeded=True, IsLoaded=True, Components=2)", "LoadComplete"],
            log);
        Assert.Equal(2, results.Count);
        Assert.False(results[0].HasSucceeded);
        Assert.True(results[1].HasSucceeded);
        Assert.Empty(results[1].Errors);
        Assert.Empty(surface.LoadErrors);
        Assert.True(surface.IsLoaded);
        AssertSingleDocument(surface, loader.CreatedComponents);
    }

    private static List<LoadedEventArgs> Track(DesignSurface surface, List<string> log)
    {
        List<LoadedEventArgs> results = [];
        surface.Loading += (sender, e) =>
        {
            Assert.Same(surface, sender);
            log.Add($"Loading(Errors={surface.LoadErrors.Count})");
        };
        surface.Loaded += (sender, e) =>
        {
            Assert.Same(surface, sender);
            results.Add(e);
            log.Add($"Loaded(Succeeded={e.HasSucceeded}, IsLoaded={surface.IsLoaded}, Components={surface.ComponentContainer.Components.Count})");
        };
        surface.Unloading += (sender, e) =>
        {
            Assert.Same(surface, sender);
            log.Add($"Unloading(IsLoaded={surface.IsLoaded})");
        };
        surface.Unloaded += (sender, e) =>
        {
            Assert.Same(surface, sender);
            log.Add($"Unloaded(IsLoaded={surface.IsLoaded}, Components={surface.ComponentContainer.Components.Count})");
        };
        surface.Flushed += (sender, e) =>
        {
            Assert.Same(surface, sender);
            log.Add("Flushed");
        };
        ((IDesignerHost)surface.ComponentContainer).LoadComplete += (sender, e) => log.Add("LoadComplete");
        return results;
    }

    private static void AssertSingleDocument(DesignSurface surface, List<IComponent> created)
    {
        ComponentCollection components = surface.ComponentContainer.Components;
        Assert.Equal(2, components.Count);
        Assert.Equal(created, components.Cast<IComponent>());
        Assert.Same(created[0], ((IDesignerHost)surface.ComponentContainer).RootComponent);
        Assert.Same(created[0], components[ScriptedLoader.RootName]);
        Assert.Same(created[1], components[ScriptedLoader.ChildName]);
    }

    private enum LoadOutcome
    {
        Success,
        Failure,
        SuccessWithoutRoot
    }

    /// <summary>
    ///  Completes each load synchronously with the next scripted outcome and records loader calls.
    /// </summary>
    private sealed class ScriptedLoader(List<string> log, params LoadOutcome[] outcomes) : DesignerLoader
    {
        public const string RootName = "root";
        public const string ChildName = "child";

        private int _loadCount;

        public IDesignerLoaderHost? Host { get; private set; }

        public List<IComponent> CreatedComponents { get; } = [];

        public ICollection ReportedErrors { get; } = new object[] { new InvalidOperationException("Load failed.") };

        public Exception? FlushError { get; set; }

        public override void BeginLoad(IDesignerLoaderHost host)
        {
            log.Add("Loader.BeginLoad");
            Host = host;
            LoadOutcome outcome = outcomes[_loadCount++];
            if (outcome == LoadOutcome.SuccessWithoutRoot)
            {
                host.EndLoad(string.Empty, successful: true, errorCollection: null);
                return;
            }

            CreatedComponents.Add(host.CreateComponent(typeof(LifecycleRootComponent), RootName));
            CreatedComponents.Add(host.CreateComponent(typeof(LifecycleComponent), ChildName));

            bool successful = outcome == LoadOutcome.Success;
            host.EndLoad(typeof(LifecycleRootComponent).FullName!, successful, successful ? null : ReportedErrors);
        }

        public override void Flush()
        {
            log.Add("Loader.Flush");
            if (FlushError is not null)
            {
                throw FlushError;
            }
        }

        public override void Dispose()
        {
        }
    }

    private class LifecycleComponent : Component
    {
        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class LifecycleRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    [Designer(typeof(LifecycleRootDesigner), typeof(IRootDesigner))]
    private sealed class LifecycleRootComponent : LifecycleComponent
    {
    }
}
