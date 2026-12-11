// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Reflection;
using Moq;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Tests how <see cref="BasicDesignerLoader"/> begins and ends a load against its loader host.
/// </summary>
public class BasicDesignerLoaderLoadContractTests
{
    private const string RootClassName = "Test.Root";

    [WinFormsFact]
    public void BeginLoad_NullHost_ThrowsArgumentNullException()
    {
        // The loader rejects a missing host before touching any state.
        TrackingLoader loader = new();

        Assert.Throws<ArgumentNullException>("host", () => loader.BeginLoad(null!));
        Assert.Empty(loader.Log);
        Assert.Throws<InvalidOperationException>(loader.GetLoaderHost);
    }

    [WinFormsFact]
    public void LoaderHost_BeforeBeginLoad_ThrowsInvalidOperationException()
    {
        // Host-dependent members are unusable until BeginLoad has bound a host.
        TrackingLoader loader = new();

        Assert.Throws<InvalidOperationException>(loader.GetLoaderHost);
        Assert.Throws<InvalidOperationException>(() => loader.GetPropertyProvider());
        Assert.Throws<InvalidOperationException>(() => loader.SetPropertyProvider(new object()));
        Assert.False(loader.Loading);
    }

    [WinFormsFact]
    public void LoaderHost_AfterDispose_ThrowsObjectDisposedException()
    {
        // Once a bound host has been released, the loader reports disposal rather than missing initialization.
        HostFixture fixture = new();
        TrackingLoader loader = new() { Log = fixture.Log };
        loader.BeginLoad(fixture.Host);
        Assert.Same(fixture.Host, loader.GetLoaderHost());

        loader.Dispose();

        Assert.Throws<ObjectDisposedException>(loader.GetLoaderHost);
    }

    [WinFormsFact]
    public void LoaderService_BeforeBeginLoad_RejectsDependencyCalls()
    {
        // Dependency tracking needs an initialized loader, and completion needs a matching dependency.
        TrackingLoader loader = new();
        IDesignerLoaderService loaderService = loader;

        Assert.Throws<InvalidOperationException>(loaderService.AddLoadDependency);
        Assert.Throws<InvalidOperationException>(() => loaderService.DependentLoadComplete(successful: true, errorCollection: null));
        Assert.Empty(loader.Log);
        Assert.False(loader.Loading);
    }

    [WinFormsFact]
    public void BeginLoad_Successful_BindsServicesBeforeLoadAndReportsSuccessToHost()
    {
        // A first load registers the loader and serialization services, loads, then reports success once.
        HostFixture fixture = new();
        TrackingLoader loader = new() { Log = fixture.Log };

        loader.BeginLoad(fixture.Host);

        Assert.Equal(["Initialize", "OnBeginLoad", "PerformLoad", "OnEndLoad:True", "EndLoad"], fixture.Log);
        Assert.Same(loader, fixture.Services.GetService(typeof(IDesignerLoaderService)));
        DesignerSerializationManager manager = Assert.IsType<DesignerSerializationManager>(
            fixture.Services.GetService(typeof(IDesignerSerializationManager)));
        Assert.Same(manager, loader.LoadManager);
        Assert.Same(manager, loader.PublishedManagerDuringPerformLoad);
        Assert.True(loader.LoadingDuringPerformLoad);
        Assert.False(loader.Loading);
        Assert.Same(fixture.Host, loader.GetLoaderHost());
        Assert.Null(loader.GetPropertyProvider());

        EndLoadCall call = Assert.Single(fixture.EndLoadCalls);
        Assert.Equal(RootClassName, call.RootClassName);
        Assert.True(call.Successful);
        Assert.Empty(call.Errors);
    }

    [WinFormsFact]
    public void BeginLoad_PendingDependency_DefersEndLoadUntilDependencyCompletes()
    {
        // A dependency added during PerformLoad keeps the load open until that dependency reports completion.
        HostFixture fixture = new();
        IDesignerLoaderService? dependency = null;
        TrackingLoader loader = new()
        {
            Log = fixture.Log,
            LoadAction = manager =>
            {
                dependency = (IDesignerLoaderService)manager.GetService(typeof(IDesignerLoaderService))!;
                dependency.AddLoadDependency();
            }
        };

        loader.BeginLoad(fixture.Host);

        Assert.Same(loader, dependency);
        Assert.Equal(["Initialize", "OnBeginLoad", "PerformLoad"], fixture.Log);
        Assert.Empty(fixture.EndLoadCalls);
        Assert.True(loader.Loading);
        Assert.False(dependency!.Reload());

        dependency.DependentLoadComplete(successful: true, errorCollection: null);

        Assert.Equal(["Initialize", "OnBeginLoad", "PerformLoad", "OnEndLoad:True", "EndLoad"], fixture.Log);
        EndLoadCall call = Assert.Single(fixture.EndLoadCalls);
        Assert.Equal(RootClassName, call.RootClassName);
        Assert.True(call.Successful);
        Assert.Empty(call.Errors);
        Assert.False(loader.Loading);
        Assert.True(dependency.Reload());
        Assert.Throws<InvalidOperationException>(() => dependency.DependentLoadComplete(successful: true, errorCollection: null));
        Assert.Single(fixture.EndLoadCalls);
    }

    [WinFormsFact]
    public void DependentLoadComplete_FailedDependency_AggregatesErrorsAndReportsFailureOnce()
    {
        // Errors from every dependency reach the host in completion order, and an earlier failure is not
        // overridden by a later dependency that claims success.
        HostFixture fixture = new();
        IDesignerLoaderService? loaderService = null;
        TrackingLoader loader = new()
        {
            Log = fixture.Log,
            LoadAction = manager =>
            {
                loaderService = (IDesignerLoaderService)manager.GetService(typeof(IDesignerLoaderService))!;
                loaderService.AddLoadDependency();
                loaderService.AddLoadDependency();
            }
        };
        InvalidOperationException firstError = new("First dependency failed.");
        InvalidOperationException secondError = new("Second dependency warning.");

        loader.BeginLoad(fixture.Host);
        loaderService!.DependentLoadComplete(successful: false, new object[] { firstError });

        Assert.Empty(fixture.EndLoadCalls);
        Assert.True(loader.Loading);

        loaderService.DependentLoadComplete(successful: true, new object[] { secondError });

        Assert.Equal(1, fixture.Log.Count(entry => entry == "OnBeginLoad"));
        Assert.Equal(
            ["Initialize", "OnBeginLoad", "PerformLoad", "OnEndLoad:False", "OnBeginUnload", "EndLoad"],
            fixture.Log);
        EndLoadCall call = Assert.Single(fixture.EndLoadCalls);
        Assert.Null(call.RootClassName);
        Assert.False(call.Successful);
        Assert.Equal([firstError, secondError], call.Errors);
        Assert.False(loader.Loading);
    }

    [WinFormsFact]
    public void DependentLoadComplete_SuccessfulDependencyWithErrors_ReportsFailure()
    {
        // A dependency that reports success but supplies errors still fails the load.
        HostFixture fixture = new();
        IDesignerLoaderService? loaderService = null;
        TrackingLoader loader = new()
        {
            Log = fixture.Log,
            LoadAction = manager =>
            {
                loaderService = (IDesignerLoaderService)manager.GetService(typeof(IDesignerLoaderService))!;
                loaderService.AddLoadDependency();
            }
        };
        const string error = "Dependency reported a non-exception error.";

        loader.BeginLoad(fixture.Host);
        loaderService!.DependentLoadComplete(successful: true, new object[] { error });

        EndLoadCall call = Assert.Single(fixture.EndLoadCalls);
        Assert.False(call.Successful);
        Assert.Equal([error], call.Errors);
        Assert.Contains("OnBeginUnload", fixture.Log);
    }

    [WinFormsFact]
    public void PerformLoad_ReportsErrorWithoutThrowing_EndsLoadUnsuccessfully()
    {
        // Errors recorded on the serialization manager during load prevent the loader from claiming success.
        HostFixture fixture = new();
        InvalidOperationException error = new("Serializer reported an error.");
        TrackingLoader loader = new() { Log = fixture.Log, LoadAction = manager => manager.ReportError(error) };

        loader.BeginLoad(fixture.Host);

        Assert.Equal(["Initialize", "OnBeginLoad", "PerformLoad", "OnEndLoad:True", "OnBeginUnload", "EndLoad"], fixture.Log);
        EndLoadCall call = Assert.Single(fixture.EndLoadCalls);
        Assert.Null(call.RootClassName);
        Assert.False(call.Successful);
        Assert.Equal([error], call.Errors);
    }

    [WinFormsFact]
    public void PerformLoad_ThrowsTargetInvocationException_ReportsInnermostError()
    {
        // Reflection wrappers are removed so the host sees the error that actually stopped the load.
        HostFixture fixture = new();
        InvalidOperationException inner = new("Load failed.");
        TrackingLoader loader = new()
        {
            Log = fixture.Log,
            LoadAction = _ => throw new TargetInvocationException(new TargetInvocationException(inner))
        };

        loader.BeginLoad(fixture.Host);

        Assert.Equal(["Initialize", "OnBeginLoad", "PerformLoad", "OnEndLoad:False", "OnBeginUnload", "EndLoad"], fixture.Log);
        EndLoadCall call = Assert.Single(fixture.EndLoadCalls);
        Assert.Null(call.RootClassName);
        Assert.False(call.Successful);
        Assert.Same(inner, Assert.Single(call.Errors));
        Assert.False(loader.Loading);
    }

    [WinFormsFact]
    public void PerformLoad_ThrowsWithPendingDependency_ReportsFailureOnlyAfterDependencyCompletes()
    {
        // A load that throws after registering a dependency keeps its error until that dependency finishes,
        // and the later successful completion cannot turn the load into a success.
        HostFixture fixture = new();
        InvalidOperationException error = new("Load failed.");
        IDesignerLoaderService? loaderService = null;
        TrackingLoader loader = new()
        {
            Log = fixture.Log,
            LoadAction = manager =>
            {
                loaderService = (IDesignerLoaderService)manager.GetService(typeof(IDesignerLoaderService))!;
                loaderService.AddLoadDependency();
                throw error;
            }
        };

        loader.BeginLoad(fixture.Host);

        Assert.Empty(fixture.EndLoadCalls);
        Assert.True(loader.Loading);

        loaderService!.DependentLoadComplete(successful: true, errorCollection: null);

        Assert.Equal(["Initialize", "OnBeginLoad", "PerformLoad", "OnEndLoad:False", "OnBeginUnload", "EndLoad"], fixture.Log);
        EndLoadCall call = Assert.Single(fixture.EndLoadCalls);
        Assert.Null(call.RootClassName);
        Assert.False(call.Successful);
        Assert.Same(error, Assert.Single(call.Errors));
        Assert.False(loader.Loading);
    }

    [WinFormsFact]
    public void BeginLoad_AfterSuccessfulLoad_ThrowsInvalidOperationException()
    {
        // A loaded document cannot be loaded a second time.
        HostFixture fixture = new();
        TrackingLoader loader = new() { Log = fixture.Log };
        loader.BeginLoad(fixture.Host);
        string[] logAfterLoad = [.. fixture.Log];

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => loader.BeginLoad(fixture.Host));

        Assert.Equal(exception.Message, exception.HelpLink);
        Assert.Equal(logAfterLoad, fixture.Log);
        Assert.Single(fixture.EndLoadCalls);
        Assert.False(loader.Loading);
    }

    [WinFormsFact]
    public void BeginLoad_AfterFailedLoad_SameHostReloadsWithoutReinitializing()
    {
        // A failed load can be retried on the same host, and the earlier failure does not leak into the retry.
        HostFixture fixture = new();
        bool fail = true;
        TrackingLoader loader = new()
        {
            Log = fixture.Log,
            LoadAction = _ =>
            {
                if (fail)
                {
                    throw new InvalidOperationException("Load failed.");
                }
            }
        };
        loader.BeginLoad(fixture.Host);
        fail = false;
        fixture.Log.Clear();

        loader.BeginLoad(fixture.Host);

        Assert.Equal(["OnBeginLoad", "PerformLoad", "OnEndLoad:True", "EndLoad"], fixture.Log);
        Assert.Equal(2, fixture.EndLoadCalls.Count);
        Assert.False(fixture.EndLoadCalls[0].Successful);
        EndLoadCall retry = fixture.EndLoadCalls[1];
        Assert.Equal(RootClassName, retry.RootClassName);
        Assert.True(retry.Successful);
        Assert.Empty(retry.Errors);
    }

    [WinFormsFact]
    public void BeginLoad_AfterFailedLoad_DifferentHost_ThrowsInvalidOperationException()
    {
        // A loader stays bound to the host it was first given, even after a failed load.
        HostFixture fixture = new();
        HostFixture otherFixture = new();
        TrackingLoader loader = new()
        {
            Log = fixture.Log,
            LoadAction = _ => throw new InvalidOperationException("Load failed.")
        };
        loader.BeginLoad(fixture.Host);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => loader.BeginLoad(otherFixture.Host));

        Assert.Equal(exception.Message, exception.HelpLink);
        Assert.Same(fixture.Host, loader.GetLoaderHost());
        Assert.Single(fixture.EndLoadCalls);
        Assert.Empty(otherFixture.EndLoadCalls);
        Assert.Null(otherFixture.Services.GetService(typeof(IDesignerLoaderService)));
    }

    [WinFormsTheory]
    [BoolData]
    public void BeginLoad_FailureWithLoaderHost2_SetsCanReloadWithErrorsFromRootComponent(bool hasRootComponent)
    {
        // When errors are not ignored, the host learns whether a partially loaded root allows reloading with errors.
        HostFixture fixture = new() { RootComponent = hasRootComponent ? new Component() : null };
        fixture.RegisterLoaderHost2();
        fixture.Host.CanReloadWithErrors = !hasRootComponent;
        InvalidOperationException error = new("Load failed.");
        TrackingLoader loader = new() { Log = fixture.Log, LoadAction = _ => throw error };

        loader.BeginLoad(fixture.Host);

        Assert.Equal(hasRootComponent, fixture.Host.CanReloadWithErrors);
        Assert.Contains("OnBeginUnload", fixture.Log);
        EndLoadCall call = Assert.Single(fixture.EndLoadCalls);
        Assert.Null(call.RootClassName);
        Assert.False(call.Successful);
        Assert.Same(error, Assert.Single(call.Errors));
    }

    [WinFormsFact]
    public void BeginLoad_FailureWhileIgnoringErrors_ReportsSuccessWithErrors()
    {
        // A host that ignores reload errors keeps the document loaded but still receives the errors.
        HostFixture fixture = new();
        fixture.RegisterLoaderHost2();
        fixture.Host.CanReloadWithErrors = true;
        fixture.Host.IgnoreErrorsDuringReload = true;
        InvalidOperationException error = new("Load failed.");
        TrackingLoader loader = new() { Log = fixture.Log, LoadAction = _ => throw error };

        loader.BeginLoad(fixture.Host);

        Assert.DoesNotContain("OnBeginUnload", fixture.Log);
        Assert.True(fixture.Host.CanReloadWithErrors);
        EndLoadCall call = Assert.Single(fixture.EndLoadCalls);
        Assert.Equal(RootClassName, call.RootClassName);
        Assert.True(call.Successful);
        Assert.Same(error, Assert.Single(call.Errors));
    }

    [WinFormsTheory]
    [BoolData]
    public void BeginLoad_WithoutLoaderService_CallsBeginAndEndLoadDirectly(bool successful)
    {
        // A loader that does not publish a loader service still brackets PerformLoad with begin and end load.
        HostFixture fixture = new();
        TrackingLoader loader = new()
        {
            Log = fixture.Log,
            RegisterLoaderService = false,
            LoadAction = _ =>
            {
                if (!successful)
                {
                    throw new InvalidOperationException("Load failed.");
                }
            }
        };

        loader.BeginLoad(fixture.Host);

        Assert.Null(fixture.Services.GetService(typeof(IDesignerLoaderService)));
        Assert.NotNull(fixture.Services.GetService(typeof(IDesignerSerializationManager)));
        Assert.True(loader.LoadingDuringPerformLoad);
        Assert.False(loader.Loading);
        Assert.Equal(["Initialize", "OnBeginLoad", "PerformLoad", $"OnEndLoad:{successful}"], fixture.Log.Take(4));
        EndLoadCall call = Assert.Single(fixture.EndLoadCalls);
        Assert.Equal(successful, call.Successful);
        Assert.Equal(successful ? 0 : 1, call.Errors.Length);
    }

    [WinFormsTheory]
    [BoolData]
    public void BeginLoad_HostSuppliedLoaderService_RoutesLoadThroughThatService(bool successful)
    {
        // When the host already offers a loader service, the load is bracketed by that service, not by the loader itself.
        HostFixture fixture = new();
        InvalidOperationException error = new("Load failed.");
        List<object>? reportedErrors = null;
        Mock<IDesignerLoaderService> loaderService = new(MockBehavior.Strict);
        loaderService.Setup(s => s.AddLoadDependency()).Callback(() => fixture.Log.Add("AddLoadDependency"));
        loaderService.Setup(s => s.DependentLoadComplete(It.IsAny<bool>(), It.IsAny<ICollection>()))
            .Callback((bool result, ICollection errors) =>
            {
                fixture.Log.Add($"DependentLoadComplete:{result}");
                reportedErrors = errors?.Cast<object>().ToList();
            });
        fixture.Services.AddService(typeof(IDesignerLoaderService), loaderService.Object);
        TrackingLoader loader = new()
        {
            Log = fixture.Log,
            RegisterLoaderService = false,
            LoadAction = _ =>
            {
                if (!successful)
                {
                    throw error;
                }
            }
        };

        loader.BeginLoad(fixture.Host);

        Assert.Equal(["Initialize", "AddLoadDependency", "PerformLoad", $"DependentLoadComplete:{successful}"], fixture.Log);
        Assert.False(loader.LoadingDuringPerformLoad);
        Assert.Empty(fixture.EndLoadCalls);
        if (successful)
        {
            Assert.Null(reportedErrors);
        }
        else
        {
            Assert.Same(error, Assert.Single(reportedErrors!));
        }

        loaderService.Verify(s => s.AddLoadDependency(), Times.Once());
        loaderService.Verify(s => s.DependentLoadComplete(It.IsAny<bool>(), It.IsAny<ICollection>()), Times.Once());
    }

    [WinFormsFact]
    public void BeginLoad_HostWithoutServiceContainer_ThrowsBeforeInitializing()
    {
        // The serialization manager must be published, so a host without a service container cannot load.
        Mock<IDesignerLoaderHost2> host = new();
        TrackingLoader loader = new();

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => loader.BeginLoad(host.Object));

        Assert.Contains(nameof(IServiceContainer), exception.Message);
        Assert.Empty(loader.Log);
        host.Verify(h => h.EndLoad(It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<ICollection>()), Times.Never());
    }

    [WinFormsFact]
    public void DesignSurface_BeginLoad_Successful_PublishesFixedSerializationManagerAndLoadsRoot()
    {
        // With a real design surface, the serialization manager is a fixed service and the root becomes available.
        using DesignSurface surface = new();
        IDesignerLoaderHost2 host = (IDesignerLoaderHost2)surface.GetService(typeof(IDesignerHost))!;
        TrackingLoader loader = new()
        {
            LoadAction = _ => host.CreateComponent(typeof(RootDesignerComponent))
        };

        surface.BeginLoad(loader);

        Assert.True(surface.IsLoaded);
        Assert.Empty(surface.LoadErrors);
        Assert.IsType<RootDesignerComponent>(host.RootComponent);
        Assert.Equal(RootClassName, host.RootComponentClassName);
        Assert.False(host.Loading);
        Assert.Same(loader.LoadManager, surface.GetService(typeof(IDesignerSerializationManager)));
        Assert.Same(loader.LoadManager, loader.PublishedManagerDuringPerformLoad);
        Assert.Same(loader, surface.GetService(typeof(IDesignerLoaderService)));
        Assert.Throws<InvalidOperationException>(() => host.RemoveService(typeof(IDesignerSerializationManager)));
        Assert.Same(loader.LoadManager, surface.GetService(typeof(IDesignerSerializationManager)));
    }

    [WinFormsFact]
    public void DesignSurface_BeginLoad_FailedDependency_ReportsAggregatedErrorsAndStaysUnloaded()
    {
        // A real design surface stays unloaded until dependencies finish, then exposes every dependency error.
        using DesignSurface surface = new();
        IDesignerLoaderHost2 host = (IDesignerLoaderHost2)surface.GetService(typeof(IDesignerHost))!;
        IDesignerLoaderService? loaderService = null;
        TrackingLoader loader = new()
        {
            LoadAction = manager =>
            {
                host.CreateComponent(typeof(RootDesignerComponent));
                loaderService = (IDesignerLoaderService)manager.GetService(typeof(IDesignerLoaderService))!;
                loaderService.AddLoadDependency();
                loaderService.AddLoadDependency();
            }
        };
        InvalidOperationException firstError = new("First dependency failed.");
        InvalidOperationException secondError = new("Second dependency failed.");
        int loadedCount = 0;
        surface.Loaded += (sender, e) => loadedCount++;

        surface.BeginLoad(loader);

        Assert.True(host.Loading);
        Assert.False(surface.IsLoaded);
        Assert.Equal(0, loadedCount);

        loaderService!.DependentLoadComplete(successful: false, new object[] { firstError });
        Assert.Equal(0, loadedCount);
        loaderService.DependentLoadComplete(successful: false, new object[] { secondError });

        Assert.Equal(1, loadedCount);
        Assert.False(host.Loading);
        Assert.False(surface.IsLoaded);
        Assert.Equal([firstError, secondError], surface.LoadErrors.Cast<object>());
        Assert.Null(host.RootComponent);
        Assert.Empty(surface.ComponentContainer.Components);
        Assert.True(host.CanReloadWithErrors);
    }

    private sealed record EndLoadCall(string? RootClassName, bool Successful, object[] Errors);

    /// <summary>
    ///  Provides a loader host backed by a real service container that records each EndLoad call.
    /// </summary>
    private sealed class HostFixture
    {
        private readonly Mock<IDesignerLoaderHost2> _host = new();

        public HostFixture()
        {
            _host.Setup(h => h.GetService(It.IsAny<Type>())).Returns((Type type) => Services.GetService(type));
            _host.Setup(h => h.AddService(It.IsAny<Type>(), It.IsAny<object>()))
                .Callback((Type type, object instance) => Services.AddService(type, instance));
            _host.Setup(h => h.RemoveService(It.IsAny<Type>()))
                .Callback((Type type) => Services.RemoveService(type));
            _host.SetupGet(h => h.RootComponent).Returns(() => RootComponent!);
            _host.SetupProperty(h => h.CanReloadWithErrors);
            _host.SetupProperty(h => h.IgnoreErrorsDuringReload);
            _host.Setup(h => h.EndLoad(It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<ICollection>()))
                .Callback((string rootClassName, bool successful, ICollection errors) =>
                {
                    Log.Add("EndLoad");
                    EndLoadCalls.Add(new(rootClassName, successful, errors?.Cast<object>().ToArray() ?? []));
                });
        }

        public IDesignerLoaderHost2 Host => _host.Object;

        public ServiceContainer Services { get; } = new();

        public List<string> Log { get; } = [];

        public List<EndLoadCall> EndLoadCalls { get; } = [];

        public IComponent? RootComponent { get; set; }

        public void RegisterLoaderHost2() => Services.AddService(typeof(IDesignerLoaderHost2), Host);
    }

    /// <summary>
    ///  Records the loader's lifecycle callbacks and runs a configurable load.
    /// </summary>
    private sealed class TrackingLoader : BasicDesignerLoader
    {
        public List<string> Log { get; init; } = [];

        public bool RegisterLoaderService { get; init; } = true;

        public Action<IDesignerSerializationManager>? LoadAction { get; init; }

        public IDesignerSerializationManager? LoadManager { get; private set; }

        public object? PublishedManagerDuringPerformLoad { get; private set; }

        public bool LoadingDuringPerformLoad { get; private set; }

        public IDesignerLoaderHost GetLoaderHost() => LoaderHost;

        public object? GetPropertyProvider() => PropertyProvider;

        public void SetPropertyProvider(object? value) => PropertyProvider = value;

        protected override void Initialize()
        {
            Log.Add("Initialize");
            if (RegisterLoaderService)
            {
                base.Initialize();
            }
        }

        protected override void OnBeginLoad()
        {
            Log.Add("OnBeginLoad");
            base.OnBeginLoad();
        }

        protected override void OnEndLoad(bool successful, ICollection? errors)
        {
            Log.Add($"OnEndLoad:{successful}");
            base.OnEndLoad(successful, errors);
        }

        protected override void OnBeginUnload() => Log.Add("OnBeginUnload");

        protected override void PerformLoad(IDesignerSerializationManager serializationManager)
        {
            Log.Add("PerformLoad");
            LoadManager = serializationManager;
            PublishedManagerDuringPerformLoad = GetService(typeof(IDesignerSerializationManager));
            LoadingDuringPerformLoad = Loading;
            SetBaseComponentClassName(RootClassName);
            LoadAction?.Invoke(serializationManager);
        }

        protected override void PerformFlush(IDesignerSerializationManager serializationManager)
            => throw new InvalidOperationException("Unexpected flush.");
    }

    private sealed class RootComponentDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    [Designer(typeof(RootComponentDesigner), typeof(IRootDesigner))]
    private sealed class RootDesignerComponent : Component
    {
    }
}
